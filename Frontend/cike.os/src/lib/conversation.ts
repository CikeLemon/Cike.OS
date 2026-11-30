import type { ConversationMessageEventItemDto, ConversationMessageItemDto, FunctionCallContent, FunctionResultContent, SendConversationMessageDto, TextReasoningContent } from '@/api'
import { REASONING_EFFORT } from '@/lib/agent-options'

/** 轮次状态：数值与后端 ConversationMessageStatus 一致（进行中 / 完成 / 失败 / 已取消） */
const TURN_STATUS = {
  InProgress: 1,
  Completed: 2,
  Failed: 3,
  Cancelled: 4,
} as const

/** 思考强度四档：跟随 Agent（不传）/ 低 / 中 / 高，数值与 M.E.AI ReasoningEffort 一致 */
const EFFORT_PICK_OPTIONS = [
  { value: undefined, label: '跟随 Agent' },
  { value: REASONING_EFFORT.Low, label: '低' },
  { value: REASONING_EFFORT.Medium, label: '中' },
  { value: REASONING_EFFORT.High, label: '高' },
] as const

type EffortValue = (typeof REASONING_EFFORT)[keyof typeof REASONING_EFFORT]

/** 一帧 SSE：event 名 + 原始 data 文本 */
interface SseFrame {
  event: string
  data: string
}

/**
 * 解析 text/event-stream 字节流：按空行分帧，`event:` 取事件名，多行 `data:` 以换行拼接，半包留在缓冲区等下一块。
 * 这是 SSE 客户端唯一的协议知识，其余归并逻辑见 applyRunEvent。
 */
async function* parseSseStream(stream: ReadableStream<Uint8Array>): AsyncGenerator<SseFrame> {
  const reader = stream.getReader()
  const decoder = new TextDecoder()
  let buffer = ''

  const framesOf = (text: string): SseFrame[] =>
    text
      .split('\n\n')
      .filter(block => block.trim().length > 0)
      .map(block => {
        let event = 'message'
        const data: string[] = []
        for (const line of block.split('\n')) {
          if (line.startsWith('event:')) event = line.slice(6).trim()
          else if (line.startsWith('data:')) data.push(line.slice(5).replace(/^ /, ''))
        }
        return { event, data: data.join('\n') }
      })

  try {
    while (true) {
      const { value, done } = await reader.read()
      if (done) break
      buffer += decoder.decode(value, { stream: true })
      const cut = buffer.lastIndexOf('\n\n')
      if (cut < 0) continue
      const complete = buffer.slice(0, cut + 2)
      buffer = buffer.slice(cut + 2)
      for (const frame of framesOf(complete)) yield frame
    }
    buffer += decoder.decode()
    for (const frame of framesOf(buffer)) yield frame
  } finally {
    reader.releaseLock()
  }
}

/** 一次工具调用：流式期间先有调用、后有结果（带耗时） */
interface ToolCallView {
  callId: string
  name: string
  arguments: string
  durationMs?: number
}

interface FileCard {
  fileId: string
  name: string
  mimeType: string
  size: string
}

/** 正在流式接收的一轮：事件逐帧归并到这里，界面直接渲染 */
interface LiveTurn {
  messageId: string
  text: string
  reasoning: string
  toolCalls: ToolCallView[]
  notices: string[]
  status: 'streaming' | 'completed' | 'failed' | 'cancelled'
  error?: string
}

function createLiveTurn(messageId = ''): LiveTurn {
  return { messageId, text: '', reasoning: '', toolCalls: [], notices: [], status: 'streaming' }
}

/** 把一帧 SSE 归并进当前轮（纯函数，返回新对象）；未知事件忽略 */
function applyRunEvent(turn: LiveTurn, frame: SseFrame): LiveTurn {
  let payload: Record<string, unknown> = {}
  try {
    payload = frame.data ? (JSON.parse(frame.data) as Record<string, unknown>) : {}
  } catch {
    payload = {}
  }

  switch (frame.event) {
    case 'started':
      return { ...turn, messageId: String(payload.messageId ?? turn.messageId) }
    case 'text':
      return { ...turn, text: turn.text + String(payload.delta ?? '') }
    case 'reasoning':
      return { ...turn, reasoning: turn.reasoning + String(payload.delta ?? '') }
    case 'tool_call':
      return {
        ...turn,
        toolCalls: [...turn.toolCalls, { callId: String(payload.callId ?? ''), name: String(payload.name ?? ''), arguments: String(payload.arguments ?? '') }],
      }
    case 'tool_result':
      return {
        ...turn,
        toolCalls: turn.toolCalls.map(call => (call.callId === payload.callId ? { ...call, durationMs: Number(payload.durationMs ?? 0) } : call)),
      }
    case 'notice':
      return { ...turn, notices: [...turn.notices, String(payload.message ?? '')] }
    case 'done':
      return { ...turn, status: 'completed' }
    case 'error':
      return { ...turn, status: 'failed', error: String(payload.message ?? '模型调用失败') }
    default:
      return turn
  }
}

/** 历史接口里的一轮 → 渲染模型：用户文本 / 附件、助手正文、思考、工具调用（调用与结果按 callId 配对） */
interface HistoryTurnView {
  id: string
  sequence: string
  status: number
  error: string | null
  modelName: string
  reasoningEffort: number | null
  userText: string
  files: FileCard[]
  assistantText: string
  reasoning: string
  toolCalls: ToolCallView[]
}

type EventContent = NonNullable<ConversationMessageEventItemDto['contents']>[number]

function isText(content: EventContent): content is EventContent & { $type: 'text'; text?: string | null } {
  return content.$type === 'text'
}

/** 角色在生成层是 `{ value }` 对象（按 swagger 形状），运行时后端实际下发字符串；两种都认 */
function roleValue(role: unknown): string {
  if (typeof role === 'string') return role
  if (role && typeof role === 'object' && typeof (role as { value?: unknown }).value === 'string') return (role as { value: string }).value
  return ''
}

function toHistoryTurnView(turn: ConversationMessageItemDto): HistoryTurnView {
  const events = turn.events ?? []
  const roleOf = (x: ConversationMessageEventItemDto) => roleValue(x.role)
  const userEvents = events.filter(x => roleOf(x) === 'user')
  const assistantEvents = events.filter(x => roleOf(x) === 'assistant')
  const toolEvents = events.filter(x => roleOf(x) === 'tool')

  const contentsOf = (items: ConversationMessageEventItemDto[]): EventContent[] => items.flatMap(x => x.contents ?? [])
  const assistantContents = contentsOf(assistantEvents)

  const calls = new Map<string, ToolCallView>()
  for (const content of assistantContents) {
    if (content.$type === 'functionCall') {
      const call = content as FunctionCallContent
      const callId = String(call.callId ?? '')
      calls.set(callId, { callId, name: String(call.name ?? ''), arguments: JSON.stringify(call.arguments ?? {}) })
    }
  }
  for (const event of toolEvents) {
    for (const content of event.contents ?? []) {
      if (content.$type === 'functionResult') {
        const callId = String((content as FunctionResultContent).callId ?? '')
        const existing = calls.get(callId)
        if (existing) existing.durationMs = event.duration ?? undefined
        else calls.set(callId, { callId, name: '', arguments: '', durationMs: event.duration ?? undefined })
      }
    }
  }

  return {
    id: turn.id ?? '',
    sequence: turn.sequence ?? '',
    status: turn.status ?? TURN_STATUS.InProgress,
    error: turn.errorMessage ?? null,
    modelName: turn.modelName ?? '',
    reasoningEffort: turn.reasoningEffort ?? null,
    // 用户气泡只显示用户输入的那段文本：后端会把文档正文以附加 TextContent 形式拼进同一条消息供模型读取，不是用户打的字
    userText: contentsOf(userEvents)
      .find(isText)?.text ?? '',
    files: (userEvents[0]?.files ?? []).map(file => ({
      fileId: file.fileId ?? '',
      name: file.name ?? '',
      mimeType: file.mimeType ?? '',
      size: file.size ?? '',
    })),
    assistantText: assistantContents.filter(isText).map(x => x.text ?? '').join(''),
    reasoning: assistantContents.flatMap(x => (x.$type === 'reasoning' ? [(x as TextReasoningContent).text ?? ''] : [])).join(''),
    toolCalls: [...calls.values()],
  }
}

/** 状态徽标文案：进行中分两种——正在流式接收的轮次不显示，历史里残留的进行中显示「已中断」 */
function turnStatusLabel(status: number, isLive: boolean, error?: string | null): string | null {
  if (status === TURN_STATUS.Failed) return `失败：${error ?? '模型调用失败'}`
  if (status === TURN_STATUS.Cancelled) return '已停止'
  if (status === TURN_STATUS.InProgress && !isLive) return '已中断'
  return null
}

/** 发送请求体：文本 / 文件为空时不下发；思考强度跟随 Agent 时不下发 */
function buildSendBody(input: {
  text: string
  fileIds: string[]
  modelProviderId: string
  modelName: string
  effort: EffortValue | undefined
}): SendConversationMessageDto {
  const body: SendConversationMessageDto = {
    modelProviderId: input.modelProviderId,
    modelName: input.modelName,
  }
  const text = input.text.trim()
  if (text) body.text = text
  if (input.fileIds.length > 0) body.fileIds = [...input.fileIds]
  if (input.effort !== undefined) body.reasoningEffort = input.effort
  return body
}

/** Agent 卡片「前 N 个 + 更多」切分 */
function splitAgentCards<T>(agents: T[], limit = 5): { visible: T[]; more: T[] } {
  return { visible: agents.slice(0, limit), more: agents.slice(limit) }
}

interface ModelChoice {
  providerId: string
  modelName: string
}

/** 默认模型：第一个提供方的第一个模型 */
function pickDefaultModel(providers: Array<{ id?: string; modelNames?: Array<string> | null }>): ModelChoice | null {
  const provider = providers.find(x => x.id && x.modelNames && x.modelNames.length > 0)
  if (!provider?.id) return null
  return { providerId: provider.id, modelName: provider.modelNames![0]! }
}

const MODEL_STORAGE_KEY = 'cike-os.conversation.model'

function loadModelChoice(): ModelChoice | null {
  try {
    const raw = typeof localStorage === 'undefined' ? null : localStorage.getItem(MODEL_STORAGE_KEY)
    if (!raw) return null
    const parsed = JSON.parse(raw) as Partial<ModelChoice>
    return parsed.providerId && parsed.modelName ? { providerId: parsed.providerId, modelName: parsed.modelName } : null
  } catch {
    return null
  }
}

function saveModelChoice(choice: ModelChoice | null) {
  if (typeof localStorage === 'undefined') return
  if (choice) localStorage.setItem(MODEL_STORAGE_KEY, JSON.stringify(choice))
  else localStorage.removeItem(MODEL_STORAGE_KEY)
}

/** 附件大小展示：KB / MB 一位小数 */
function formatSize(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`
  return `${(bytes / 1024 / 1024).toFixed(1)} MB`
}

const MAX_FILES_PER_MESSAGE = 19
const MAX_UPLOAD_BYTES = 30 * 1024 * 1024

export {
  EFFORT_PICK_OPTIONS,
  MAX_FILES_PER_MESSAGE,
  MAX_UPLOAD_BYTES,
  MODEL_STORAGE_KEY,
  TURN_STATUS,
  applyRunEvent,
  buildSendBody,
  createLiveTurn,
  formatSize,
  loadModelChoice,
  parseSseStream,
  pickDefaultModel,
  saveModelChoice,
  splitAgentCards,
  toHistoryTurnView,
  turnStatusLabel,
  type EffortValue,
  type FileCard,
  type HistoryTurnView,
  type LiveTurn,
  type ModelChoice,
  type SseFrame,
  type ToolCallView,
}
