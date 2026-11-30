import { describe, expect, it } from 'vitest'
import type { ChatRole, ConversationMessageItemDto } from '@/api'
import {
  MAX_FILES_PER_MESSAGE,
  TURN_STATUS,
  applyRunEvent,
  buildSendBody,
  createLiveTurn,
  parseSseStream,
  pickDefaultModel,
  splitAgentCards,
  toHistoryTurnView,
  turnStatusLabel,
} from './conversation'
import { REASONING_EFFORT } from './agent-options'

function streamOf(...chunks: string[]): ReadableStream<Uint8Array> {
  const encoder = new TextEncoder()
  return new ReadableStream<Uint8Array>({
    start(controller) {
      for (const chunk of chunks) controller.enqueue(encoder.encode(chunk))
      controller.close()
    },
  })
}

async function collect(stream: ReadableStream<Uint8Array>) {
  const frames = []
  for await (const frame of parseSseStream(stream)) frames.push(frame)
  return frames
}

describe('parseSseStream', () => {
  it('按空行分帧，解析 event 与 data；多行 data 以换行拼接', async () => {
    const frames = await collect(streamOf('event: started\ndata: {"a":1}\n\nevent: text\ndata: {"delta":"你"}\n\n'))
    expect(frames).toEqual([
      { event: 'started', data: '{"a":1}' },
      { event: 'text', data: '{"delta":"你"}' },
    ])
  })

  it('半包留在缓冲区，等下一块拼成完整帧；结尾没有空行的残帧也要吐出', async () => {
    const frames = await collect(streamOf('event: text\nda', 'ta: {"delta":"a"}\n\nevent: done\ndata: {}'))
    expect(frames).toEqual([
      { event: 'text', data: '{"delta":"a"}' },
      { event: 'done', data: '{}' },
    ])
  })

  it('无 data 的帧 data 为空串，注释行忽略', async () => {
    const frames = await collect(streamOf(': ping\nevent: notice\n\n'))
    expect(frames).toEqual([{ event: 'notice', data: '' }])
  })
})

describe('applyRunEvent', () => {
  it('逐帧归并：started 取轮次 Id，文本 / 思考追加，工具调用与结果按 callId 配对并带耗时', () => {
    let turn = createLiveTurn()
    turn = applyRunEvent(turn, { event: 'started', data: '{"messageId":"42"}' })
    turn = applyRunEvent(turn, { event: 'reasoning', data: '{"delta":"想"}' })
    turn = applyRunEvent(turn, { event: 'text', data: '{"delta":"回"}' })
    turn = applyRunEvent(turn, { event: 'text', data: '{"delta":"复"}' })
    turn = applyRunEvent(turn, { event: 'tool_call', data: '{"callId":"c1","name":"weather","arguments":"{}"}' })
    turn = applyRunEvent(turn, { event: 'tool_result', data: '{"callId":"c1","durationMs":12}' })
    turn = applyRunEvent(turn, { event: 'notice', data: '{"message":"工具 X 未配置参数"}' })
    turn = applyRunEvent(turn, { event: 'done', data: '{}' })

    expect(turn).toEqual({
      messageId: '42',
      text: '回复',
      reasoning: '想',
      toolCalls: [{ callId: 'c1', name: 'weather', arguments: '{}', durationMs: 12 }],
      notices: ['工具 X 未配置参数'],
      status: 'completed',
      error: undefined,
    })
  })

  it('error 帧标失败并带原因；未知事件忽略；坏 JSON 不抛', () => {
    let turn = createLiveTurn()
    turn = applyRunEvent(turn, { event: 'whatever', data: '{bad' })
    expect(turn.status).toBe('streaming')
    turn = applyRunEvent(turn, { event: 'error', data: 'not json' })
    expect(turn.status).toBe('failed')
    expect(turn.error).toBe('模型调用失败')
  })
})

describe('turnStatusLabel', () => {
  it('失败 / 已停止 / 进行中（非流式 → 已中断）/ 完成无文案', () => {
    expect(turnStatusLabel(TURN_STATUS.Failed, false, 'boom')).toBe('失败：boom')
    expect(turnStatusLabel(TURN_STATUS.Cancelled, false)).toBe('已停止')
    expect(turnStatusLabel(TURN_STATUS.InProgress, false)).toBe('已中断')
    expect(turnStatusLabel(TURN_STATUS.InProgress, true)).toBeNull()
    expect(turnStatusLabel(TURN_STATUS.Completed, false)).toBeNull()
  })
})

describe('buildSendBody', () => {
  it('文本 / 文件为空不下发，思考强度跟随 Agent 时不下发', () => {
    expect(buildSendBody({ text: '  hi  ', fileIds: [], modelProviderId: '1', modelName: 'm', effort: undefined })).toEqual({
      modelProviderId: '1',
      modelName: 'm',
      text: 'hi',
    })
    expect(
      buildSendBody({ text: '   ', fileIds: ['9'], modelProviderId: '1', modelName: 'm', effort: REASONING_EFFORT.High }),
    ).toEqual({ modelProviderId: '1', modelName: 'm', fileIds: ['9'], reasoningEffort: REASONING_EFFORT.High })
  })
})

describe('splitAgentCards / pickDefaultModel', () => {
  it('前 5 个直接展示，其余进「更多」', () => {
    const { visible, more } = splitAgentCards([1, 2, 3, 4, 5, 6, 7])
    expect(visible).toEqual([1, 2, 3, 4, 5])
    expect(more).toEqual([6, 7])
    expect(splitAgentCards([1]).more).toEqual([])
    expect(MAX_FILES_PER_MESSAGE).toBe(19)
  })

  it('默认模型取第一个有模型的提供方的第一个模型；没有则 null', () => {
    expect(pickDefaultModel([{ id: '1', modelNames: [] }, { id: '2', modelNames: ['a', 'b'] }])).toEqual({ providerId: '2', modelName: 'a' })
    expect(pickDefaultModel([{ id: '1', modelNames: null }])).toBeNull()
  })
})

describe('toHistoryTurnView', () => {
  it('把用户 / 助手 / 工具事件归并成渲染模型：工具调用按 callId 配对并取 tool 事件的 耗时；角色既认字符串也认 { value } 对象', () => {
    const turn: ConversationMessageItemDto = {
      id: '7',
      sequence: '3',
      status: TURN_STATUS.Completed,
      modelName: 'gpt-4o',
      reasoningEffort: REASONING_EFFORT.Low,
      events: [
        {
          id: 'e1',
          sequence: 1,
          // 运行时后端下发的是字符串（生成层类型按 swagger 是对象，这里故意绕过类型）
          role: 'user' as unknown as ChatRole,
          contents: [{ $type: 'text', text: '看看' }],
          files: [{ fileId: '5', name: 'a.png', mimeType: 'image/png', size: '3' }],
        },
        {
          id: 'e2',
          sequence: 2,
          role: { value: 'assistant' },
          contents: [{ $type: 'reasoning', text: '想一想' }, { $type: 'functionCall', callId: 'c1', name: 'lookup', arguments: { q: 'x' } }],
        },
        { id: 'e3', sequence: 3, role: { value: 'tool' }, contents: [{ $type: 'functionResult', callId: 'c1', result: 'ok' }], duration: 120 },
        { id: 'e4', sequence: 4, role: { value: 'assistant' }, contents: [{ $type: 'text', text: '答案' }] },
      ],
    }

    expect(toHistoryTurnView(turn)).toEqual({
      id: '7',
      sequence: '3',
      status: TURN_STATUS.Completed,
      error: null,
      modelName: 'gpt-4o',
      reasoningEffort: REASONING_EFFORT.Low,
      userText: '看看',
      files: [{ fileId: '5', name: 'a.png', mimeType: 'image/png', size: '3' }],
      assistantText: '答案',
      reasoning: '想一想',
      toolCalls: [{ callId: 'c1', name: 'lookup', arguments: '{"q":"x"}', durationMs: 120 }],
    })
  })
})
