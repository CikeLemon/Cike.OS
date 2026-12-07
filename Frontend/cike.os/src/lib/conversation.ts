import type {
  ConversationMessageEventItemDto,
  ConversationMessageItemDto,
  ConversationMessageStatus,
  DataContent,
  ErrorContent,
  FunctionCallContent,
  FunctionResultContent,
  MemoryEntryStatus,
  MemoryType,
  ModelOptionItemDto,
  SendMessageDto,
  TextContent,
  ToolApprovalRequestContent,
  ToolApprovalResponseContent,
  UriContent,
} from '@/api'

/** 助手消息的状态，与后端 ConversationMessageStatus 对齐。 */
export const MESSAGE_STATUS = {
  InProgress: 1,
  Completed: 2,
  Failed: 3,
  Cancelled: 4,
  WaitingApproval: 5,
} as const

export const MESSAGE_STATUS_LABELS: Record<number, string> = {
  [MESSAGE_STATUS.InProgress]: '生成中',
  [MESSAGE_STATUS.Completed]: '已完成',
  [MESSAGE_STATUS.Failed]: '失败',
  [MESSAGE_STATUS.Cancelled]: '已停止',
  [MESSAGE_STATUS.WaitingApproval]: '等待确认',
}

/** 实时推送的事件类型（服务端 SSE 的 event 字段，已转成小写）。 */
export const STREAM_EVENT = {
  Update: 'update',
  Event: 'event',
  Status: 'status',
} as const

const STATUS_BY_NAME: Record<string, number> = {
  InProgress: MESSAGE_STATUS.InProgress,
  Completed: MESSAGE_STATUS.Completed,
  Failed: MESSAGE_STATUS.Failed,
  Cancelled: MESSAGE_STATUS.Cancelled,
  WaitingApproval: MESSAGE_STATUS.WaitingApproval,
}

export function statusFromName(name: string): number | undefined {
  return STATUS_BY_NAME[name.trim()]
}

/** 记忆的类型与状态，与后端枚举对齐。 */
export const MEMORY_TYPE = { User: 1, Feedback: 2, Project: 3, Reference: 4 } as const

export const MEMORY_TYPE_OPTIONS = [
  { value: MEMORY_TYPE.User, label: '用户' },
  { value: MEMORY_TYPE.Feedback, label: '反馈' },
  { value: MEMORY_TYPE.Project, label: '项目' },
  { value: MEMORY_TYPE.Reference, label: '参考' },
] as const

export function memoryTypeLabel(type?: number | null): string {
  return MEMORY_TYPE_OPTIONS.find(option => option.value === type)?.label ?? ''
}

export const MEMORY_STATUS = { Active: 1, Sleeping: 2 } as const

export function memoryStatusLabel(status?: number | null): string {
  if (status === MEMORY_STATUS.Sleeping) return '沉睡'
  return status === MEMORY_STATUS.Active ? '活跃' : ''
}

/** 生成层给出的事件内容类型（包含一个开放的基本类型 AiContent）。 */
export type RawContent = NonNullable<ConversationMessageEventItemDto['contents']>[number]

/** 服务端会保存的内容类型。生成层的基本类型 AiContent 的 $type 是任意字符串，无法按它收窄，所以单独列出用到的具体类型。 */
export type EventContent =
  | TextContent
  | DataContent
  | UriContent
  | FunctionCallContent
  | FunctionResultContent
  | ToolApprovalRequestContent
  | ToolApprovalResponseContent
  | ErrorContent

// 生成的联合类型里有一个 $type 为任意字符串的基本类型，按 $type 判断无法自动收窄；服务端只会保存具体类型，这里统一收窄一次
function asKnown(content: RawContent): EventContent {
  return content as EventContent
}

function asKnownAll(contents: RawContent[] | null | undefined): EventContent[] {
  return (contents ?? []).map(asKnown)
}

export interface FileView {
  uri: string
  mediaType: string
  filename: string
  isImage: boolean
}

export interface ToolCallView {
  callId: string
  name: string
  arguments: Record<string, unknown>
  /** 工具结果；还没有结果时为 undefined。 */
  result?: unknown
  hasResult: boolean
  /** 这次工具调用的耗时（毫秒），随结果一起保存；还没有结果时没有。 */
  duration?: number | null
}

export function textOf(contents: RawContent[] | null | undefined): string {
  return asKnownAll(contents)
    .filter(content => content.$type === 'text')
    .map(content => content.text ?? '')
    .join('\n')
    .trim()
}

export function filesOf(contents: RawContent[] | null | undefined): FileView[] {
  return asKnownAll(contents)
    .filter(content => content.$type === 'uri')
    .map(content => ({
      uri: content.uri ?? '',
      mediaType: content.mediaType ?? 'application/octet-stream',
      filename: filenameOf(content.additionalProperties),
      isImage: (content.mediaType ?? '').startsWith('image/'),
    }))
    .filter(file => file.uri)
}

function filenameOf(properties: Record<string, unknown> | null | undefined): string {
  const name = properties?.filename
  return typeof name === 'string' && name ? name : '文件'
}

/** 把一条消息的事件里的工具调用与结果按调用 Id 配对，按发生顺序排列。 */
export function toolCallsOf(events: ConversationMessageEventItemDto[]): ToolCallView[] {
  const calls: ToolCallView[] = []
  for (const event of events) {
    for (const raw of event.contents ?? []) {
      const content = asKnown(raw)
      if (content.$type === 'functionCall' && content.callId) {
        calls.push({
          callId: content.callId,
          name: content.name ?? '',
          arguments: content.arguments ?? {},
          hasResult: false,
        })
      }
    }
  }

  for (const event of events) {
    for (const raw of event.contents ?? []) {
      const content = asKnown(raw)
      if (content.$type === 'functionResult' && content.callId) {
        const call = calls.find(item => item.callId === content.callId)
        if (call) {
          call.result = content.result
          call.hasResult = true
          call.duration = event.duration
        }
      }
    }
  }

  return calls
}

/** 把毫秒写成给人看的耗时：不足一秒写毫秒，否则保留一位小数写秒；没有耗时时返回空串。 */
export function formatDuration(milliseconds?: number | null): string {
  if (typeof milliseconds !== 'number' || milliseconds <= 0) return ''
  return milliseconds < 1000 ? `${milliseconds} 毫秒` : `${(milliseconds / 1000).toFixed(1)} 秒`
}

/** 一条消息里模型与工具各次调用的耗时合计（毫秒）；一次都没记到时为 null。 */
export function elapsedOf(events: ConversationMessageEventItemDto[]): number | null {
  const durations = events.map(event => event.duration).filter((duration): duration is number => typeof duration === 'number')
  return durations.length === 0 ? null : durations.reduce((sum, duration) => sum + duration, 0)
}

/** 页面里的一条助手消息：已保存的事件加上正在生成的文字。 */
export interface ChatMessage {
  id: string
  sequence: string
  status: number
  errorMessage: string | null
  events: ConversationMessageEventItemDto[]
  /** 模型正在生成、还没有保存成事件的文字。 */
  streaming: string
}

export function chatMessageFromDto(dto: ConversationMessageItemDto): ChatMessage {
  return {
    id: dto.id ?? '',
    sequence: dto.sequence ?? '',
    status: dto.status ?? MESSAGE_STATUS.InProgress,
    errorMessage: dto.errorMessage ?? null,
    events: [...(dto.events ?? [])].sort((a, b) => (a.sequence ?? 0) - (b.sequence ?? 0)),
    streaming: '',
  }
}

/** 合并一条实时推送过来的事件：同一序号只保留最新的一条。 */
export function mergeEvent(
  events: ConversationMessageEventItemDto[],
  incoming: ConversationMessageEventItemDto,
): ConversationMessageEventItemDto[] {
  const rest = events.filter(event => event.sequence !== incoming.sequence)
  return [...rest, incoming].sort((a, b) => (a.sequence ?? 0) - (b.sequence ?? 0))
}

/** 把一条实时推送应用到消息上，返回新的消息对象。 */
export function applyStreamMessage(message: ChatMessage, stream: StreamMessage): ChatMessage {
  switch (stream.event) {
    case STREAM_EVENT.Update:
      return { ...message, streaming: message.streaming + stream.data }
    case STREAM_EVENT.Status: {
      const status = statusFromName(stream.data)
      return status === undefined ? message : { ...message, status }
    }
    case STREAM_EVENT.Event: {
      const event = parseStreamEvent(stream.data)
      if (!event) return message
      // 已保存的助手消息就是这段文字的最终版本，正在生成的片段不再需要
      const streaming = event.role === 'assistant' ? '' : message.streaming
      return { ...message, events: mergeEvent(message.events, event), streaming }
    }
    default:
      return message
  }
}

function parseStreamEvent(json: string): ConversationMessageEventItemDto | null {
  try {
    const parsed: unknown = JSON.parse(json)
    if (!parsed || typeof parsed !== 'object') return null
    const record = parsed as Partial<ConversationMessageEventItemDto>
    return typeof record.sequence === 'number' ? record as ConversationMessageEventItemDto : null
  } catch {
    return null
  }
}

/** 消息是否还在等模型或等用户：这时会话里不能再发新消息。 */
export function isMessageBusy(message: ChatMessage): boolean {
  return message.status === MESSAGE_STATUS.InProgress || message.status === MESSAGE_STATUS.WaitingApproval
}

/** 一条助手消息里，用户这一轮输入的那部分（第一个事件）。 */
export function userContents(message: ChatMessage): RawContent[] {
  return message.events.filter(event => event.role === 'user').flatMap(event => event.contents ?? [])
}

/** 消息里除用户输入以外的内容：模型的回复、工具调用与结果。 */
export function assistantEvents(message: ChatMessage): ConversationMessageEventItemDto[] {
  return message.events.filter(event => event.role !== 'user')
}

export function hasUserPart(message: ChatMessage): boolean {
  return userContents(message).length > 0
}

/** 助手这一侧是否有东西要显示：还在处理、出了状况，或者已经有回复或工具调用。 */
export function hasAssistantPart(message: ChatMessage): boolean {
  return message.status !== MESSAGE_STATUS.Completed || assistantEvents(message).length > 0
}

/** 需要用户决定的工具调用：消息在等待确认，且这些调用还没有结果。 */
export function pendingApprovalCalls(message: ChatMessage): ToolCallView[] {
  if (message.status !== MESSAGE_STATUS.WaitingApproval) return []
  return toolCallsOf(assistantEvents(message)).filter(call => !call.hasResult)
}

/** 文件的访问地址可能是带域名的完整地址，也可能是相对接口根地址的路径。 */
export function resolveFileUrl(uri: string, apiBaseUrl: string): string {
  if (/^https?:\/\//i.test(uri)) return uri
  return `${apiBaseUrl.replace(/\/$/, '')}${uri.startsWith('/') ? '' : '/'}${uri}`
}

export interface ComposerFile {
  name: string
  mediaType: string
  /** 文件内容的 base64，不带 data URI 前缀。 */
  base64: string
}

export interface ComposerState {
  text: string
  files: ComposerFile[]
  model: ModelOptionItemDto | null
}

export function validateComposer(state: ComposerState): Record<string, string> {
  const errors: Record<string, string> = {}
  if (!state.model) errors.model = '请先选择模型'
  const hasImage = state.files.some(file => file.mediaType.startsWith('image/'))
  if (!state.text.trim() && state.files.length === 0) errors.message = '消息内容不能为空'
  if (hasImage && state.model?.supportsImages !== true) errors.files = '所选的模型不支持图片，请换一个模型或去掉图片'
  return errors
}

/** 用户选了文件：按当前模型能不能看图来分流，不支持的图片直接拒收。 */
export function pickFiles<T extends { mediaType: string }>(
  picked: T[],
  model: ModelOptionItemDto | null,
): { accepted: T[]; rejectedImages: number } {
  const accepted: T[] = []
  let rejectedImages = 0
  for (const file of picked) {
    if (file.mediaType.startsWith('image/') && model?.supportsImages !== true) {
      rejectedImages += 1
    } else {
      accepted.push(file)
    }
  }
  return { accepted, rejectedImages }
}

export function dataUriOf(file: { mediaType: string; base64: string }): string {
  return `data:${file.mediaType || 'application/octet-stream'};base64,${file.base64}`
}

/** 发送消息的请求体：文字是 TextContent，文件是 DataContent（内容放在 data URI 里）。 */
export function composerToSendDto(state: ComposerState, regenerateMessageId?: string | null): SendMessageDto {
  const contents: NonNullable<SendMessageDto['contents']> = []
  if (state.text.trim()) {
    contents.push({ $type: 'text', text: state.text.trim() })
  }
  for (const file of state.files) {
    contents.push({
      $type: 'data',
      uri: dataUriOf(file),
      name: file.name,
    })
  }
  return {
    contents,
    modelProviderId: state.model?.modelProviderId ?? '',
    modelName: state.model?.modelName ?? '',
    regenerateMessageId: regenerateMessageId ?? undefined,
  }
}

/** 读一个文件为 base64（不带前缀）。 */
export function fileToComposerFile(file: Blob, name: string): Promise<ComposerFile> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader()
    reader.onerror = () => reject(reader.error)
    reader.onload = () => {
      const result = typeof reader.result === 'string' ? reader.result : ''
      resolve({ name, mediaType: file.type || 'application/octet-stream', base64: result.split(',')[1] ?? '' })
    }
    reader.readAsDataURL(file)
  })
}

export interface StreamMessage {
  event: string
  data: string
}

/**
 * 从接收缓冲里切出完整的服务端推送消息（以空行分隔），没收全的部分留在 rest 里等下一批数据。
 * 一条消息里多行 data 按约定用换行拼接。
 */
export function parseSseChunk(buffer: string): { messages: StreamMessage[]; rest: string } {
  const normalized = buffer.replace(/\r\n/g, '\n')
  const messages: StreamMessage[] = []
  let start = 0
  let separator = normalized.indexOf('\n\n', start)

  while (separator >= 0) {
    const message = parseSseBlock(normalized.slice(start, separator))
    if (message) messages.push(message)
    start = separator + 2
    separator = normalized.indexOf('\n\n', start)
  }

  return { messages, rest: normalized.slice(start) }
}

function parseSseBlock(block: string): StreamMessage | null {
  let event = 'message'
  const data: string[] = []
  for (const line of block.split('\n')) {
    if (line.startsWith('event:')) {
      event = line.slice(6).trim()
    } else if (line.startsWith('data:')) {
      data.push(line.slice(5).replace(/^ /, ''))
    }
  }

  // 只有事件名没有数据的块（例如用来保活的空行）不产生消息
  return data.length > 0 ? { event, data: data.join('\n') } : null
}

export type { ConversationMessageStatus, MemoryEntryStatus, MemoryType }
