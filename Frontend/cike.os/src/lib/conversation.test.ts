import { describe, expect, it } from 'vitest'
import type { ConversationMessageEventItemDto, ModelOptionItemDto } from '@/api'
import {
  MESSAGE_STATUS,
  applyStreamMessage,
  assistantEvents,
  chatMessageFromDto,
  composerToSendDto,
  elapsedOf,
  filesOf,
  formatDuration,
  hasAssistantPart,
  hasUserPart,
  mergeEvent,
  parseSseChunk,
  pendingApprovalCalls,
  pickFiles,
  resolveFileUrl,
  statusFromName,
  textOf,
  toolCallsOf,
  userContents,
  validateComposer,
  type ChatMessage,
} from './conversation'

const visionModel: ModelOptionItemDto = { modelProviderId: '1', providerName: '智谱', modelName: 'glm-4v', supportsImages: true }
const textModel: ModelOptionItemDto = { modelProviderId: '1', providerName: '智谱', modelName: 'glm-4', supportsImages: false }

function event(sequence: number, role: string, contents: ConversationMessageEventItemDto['contents']): ConversationMessageEventItemDto {
  return { sequence, role, contents }
}

describe('内容解析', () => {
  it('文字与文件分别取自 text 与 uri 内容，文件名取附加属性', () => {
    const contents = [
      { $type: 'text', text: '看看这个文件' } as const,
      { $type: 'uri', uri: '/files/0/a.png', mediaType: 'image/png', additionalProperties: { filename: '截图.png' } } as const,
    ]

    expect(textOf(contents)).toBe('看看这个文件')
    expect(filesOf(contents)).toEqual([
      { uri: '/files/0/a.png', mediaType: 'image/png', filename: '截图.png', isImage: true },
    ])
  })

  it('工具调用与结果按调用 Id 配对，顺序按调用发生的先后', () => {
    const events = [
      event(1, 'assistant', [{ $type: 'functionCall', callId: 'c1', name: 'search', arguments: { q: 'a' } }]),
      event(2, 'tool', [{ $type: 'functionResult', callId: 'c1', result: 'ok' }]),
      event(3, 'assistant', [{ $type: 'functionCall', callId: 'c2', name: 'search', arguments: { q: 'b' } }]),
    ]

    expect(toolCallsOf(events)).toEqual([
      { callId: 'c1', name: 'search', arguments: { q: 'a' }, result: 'ok', hasResult: true },
      { callId: 'c2', name: 'search', arguments: { q: 'b' }, hasResult: false },
    ])
  })

  it('工具结果带来的耗时随调用配对；没有耗时的调用不带这个字段', () => {
    const events = [
      event(1, 'assistant', [{ $type: 'functionCall', callId: 'c1', name: 'search', arguments: {} }]),
      { ...event(2, 'tool', [{ $type: 'functionResult', callId: 'c1', result: 'ok' }]), duration: 820 },
    ]

    expect(toolCallsOf(events)[0].duration).toBe(820)
    expect(formatDuration(toolCallsOf(events)[0].duration)).toBe('820 毫秒')
  })

  it('耗时不足一秒写毫秒，否则保留一位小数写秒；没有耗时不显示', () => {
    expect(formatDuration(undefined)).toBe('')
    expect(formatDuration(null)).toBe('')
    expect(formatDuration(0)).toBe('')
    expect(formatDuration(999)).toBe('999 毫秒')
    expect(formatDuration(1234)).toBe('1.2 秒')
  })

  it('消息的耗时是各次模型与工具调用耗时之和，没有记录时为 null', () => {
    expect(elapsedOf([event(1, 'user', []), event(2, 'assistant', [])])).toBeNull()
    expect(elapsedOf([{ ...event(2, 'assistant', []), duration: 1500 }, { ...event(3, 'tool', []), duration: 500 }])).toBe(2000)
  })

  it('相对地址拼上接口根地址，完整地址原样返回', () => {
    expect(resolveFileUrl('/files/0/a.txt', 'https://api.example.com/')).toBe('https://api.example.com/files/0/a.txt')
    expect(resolveFileUrl('https://cdn.example.com/a.txt', 'https://api.example.com')).toBe('https://cdn.example.com/a.txt')
  })
})

describe('实时推送应用到消息', () => {
  const base = chatMessageFromDto({ id: '9', sequence: '1', status: MESSAGE_STATUS.InProgress, events: [event(1, 'user', [{ $type: 'text', text: '你好' }])] })

  it('文字增量追加到正在生成的文字上', () => {
    const next = applyStreamMessage(base, { event: 'update', data: '你' })

    expect(next.streaming).toBe('你')
    expect(next).not.toBe(base)
    expect(base.streaming).toBe('')
  })

  it('助手消息保存成事件后以事件为准，正在生成的文字清空', () => {
    const streaming = applyStreamMessage(base, { event: 'update', data: '你好呀' })
    const next = applyStreamMessage(streaming, {
      event: 'event',
      data: JSON.stringify(event(2, 'assistant', [{ $type: 'text', text: '你好呀，很高兴见到你。' }])),
    })

    expect(next.streaming).toBe('')
    expect(next.events.map(item => item.sequence)).toEqual([1, 2])
    expect(textOf(next.events[1]?.contents)).toBe('你好呀，很高兴见到你。')
  })

  it('同一序号的事件只保留最新的一条；状态按名称转换', () => {
    const replaced = applyStreamMessage(base, {
      event: 'event',
      data: JSON.stringify(event(1, 'user', [{ $type: 'text', text: '改过了' }])),
    })

    expect(replaced.events).toHaveLength(1)
    expect(textOf(replaced.events[0]?.contents)).toBe('改过了')
    expect(applyStreamMessage(base, { event: 'status', data: 'WaitingApproval' }).status).toBe(MESSAGE_STATUS.WaitingApproval)
    expect(statusFromName('unknown')).toBeUndefined()
  })

  it('等待确认时，没有结果的工具调用才是待决定的', () => {
    const waiting = {
      ...base,
      status: MESSAGE_STATUS.WaitingApproval,
      events: [
        ...base.events,
        event(2, 'assistant', [{ $type: 'functionCall', callId: 'c1', name: 'search', arguments: {} }]),
      ],
    }

    expect(pendingApprovalCalls(waiting).map(call => call.callId)).toEqual(['c1'])
    expect(pendingApprovalCalls({ ...waiting, status: MESSAGE_STATUS.InProgress })).toEqual([])
  })

  it('mergeEvent 保持按序号排序', () => {
    const merged = mergeEvent(
      [event(2, 'assistant', []), event(3, 'tool', [])],
      event(1, 'user', []),
    )

    expect(merged.map(item => item.sequence)).toEqual([1, 2, 3])
  })

  it('一条消息同时包含用户输入与助手回复：用户部分只取 user 事件，助手部分取其余事件', () => {
    const turn: ChatMessage = {
      ...base,
      status: MESSAGE_STATUS.Completed,
      events: [
        event(1, 'user', [{ $type: 'text', text: '你好' }]),
        event(2, 'assistant', [{ $type: 'text', text: '你好呀' }]),
      ],
    }

    expect(hasUserPart(turn)).toBe(true)
    expect(hasAssistantPart(turn)).toBe(true)
    expect(textOf(userContents(turn))).toBe('你好')
    expect(assistantEvents(turn).map(item => item.sequence)).toEqual([2])
  })

  it('刚发出、还没有任何事件的消息：助手一侧要显示处理中；只有用户输入且已完成的消息不显示助手区域', () => {
    const pending: ChatMessage = { ...base, events: [] }

    expect(hasUserPart(pending)).toBe(false)
    expect(hasAssistantPart(pending)).toBe(true)
    expect(hasAssistantPart({ ...pending, status: MESSAGE_STATUS.Failed })).toBe(true)
    expect(hasAssistantPart({ ...pending, status: MESSAGE_STATUS.Completed })).toBe(false)
  })
})

describe('SSE 分帧', () => {
  it('按空行切出完整的消息，多行 data 用换行拼接，没收全的部分留到下一次', () => {
    const first = parseSseChunk('event: event\r\ndata: {"sequence":1}\r\n\r\nevent: update\ndata: 第一行\ndata: 第二行\r\n\r\nevent: status\r\nda')

    expect(first.messages).toEqual([
      { event: 'event', data: '{"sequence":1}' },
      { event: 'update', data: '第一行\n第二行' },
    ])
    expect(first.rest).toBe('event: status\nda')

    const second = parseSseChunk(first.rest + 'ta: Completed\n\n')
    expect(second.messages).toEqual([{ event: 'status', data: 'Completed' }])
    expect(second.rest).toBe('')
  })
})

describe('输入区', () => {
  it('没有内容或没有模型时不能发送', () => {
    const empty = { text: '  ', files: [], model: textModel }
    expect(validateComposer(empty)).toEqual({ message: '消息内容不能为空' })
    expect(validateComposer({ ...empty, text: '你好', model: null })).toEqual({ model: '请先选择模型' })
    expect(validateComposer({ ...empty, text: '你好' })).toEqual({})
  })

  it('模型不支持图片时不能带图片', () => {
    const files = [{ name: 'a.png', mediaType: 'image/png', base64: 'AA==' }]
    const state = { text: '看看', files, model: textModel }

    expect(validateComposer(state)).toEqual({ files: '所选的模型不支持图片，请换一个模型或去掉图片' })
    expect(validateComposer({ ...state, model: visionModel })).toEqual({})
  })

  it('选文件时按模型能力拒收图片', () => {
    const picked = [
      { name: 'a.png', mediaType: 'image/png' },
      { name: 'b.txt', mediaType: 'text/plain' },
    ]

    expect(pickFiles(picked, textModel)).toEqual({ accepted: [picked[1]], rejectedImages: 1 })
    expect(pickFiles(picked, visionModel)).toEqual({ accepted: picked, rejectedImages: 0 })
  })

  it('请求体：文字是 text，文件是 data URI，重新生成时带上被取代的消息 Id', () => {
    const dto = composerToSendDto(
      {
        text: ' 你好 ',
        files: [{ name: 'a.txt', mediaType: 'text/plain', base64: '5YaF5aW9' }],
        model: visionModel,
      },
      '77',
    )

    expect(dto).toEqual({
      contents: [
        { $type: 'text', text: '你好' },
        { $type: 'data', uri: 'data:text/plain;base64,5YaF5aW9', name: 'a.txt' },
      ],
      modelProviderId: '1',
      modelName: 'glm-4v',
      regenerateMessageId: '77',
    })
    expect(composerToSendDto({ text: '你好', files: [], model: visionModel }).regenerateMessageId).toBeUndefined()
  })
})
