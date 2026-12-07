import { onBeforeUnmount } from 'vue'
import { getApiV1ConversationMessagesStreamById } from '@/api'
import { parseSseChunk, type StreamMessage } from '@/lib/conversation'

/**
 * 订阅一条助手消息的实时推送：先收到它已经保存的事件，再收到处理过程中产生的通知。
 * 推送连接由服务端在处理结束时关闭；无论怎样结束都会调用一次 onEnd（页面据此重新读取最终结果）。
 */
export function useConversationStream() {
  let controller: AbortController | undefined

  async function subscribe(
    messageId: string,
    from: number,
    onMessage: (message: StreamMessage) => void,
    onEnd: () => void,
  ) {
    stop()
    const current = new AbortController()
    controller = current

    try {
      const { data, error } = await getApiV1ConversationMessagesStreamById({
        path: { id: messageId },
        query: { from },
        parseAs: 'stream',
        signal: current.signal,
      })
      if (error || !(data instanceof ReadableStream)) return

      const reader = data.getReader()
      const decoder = new TextDecoder()
      let buffer = ''
      while (true) {
        const { value, done } = await reader.read()
        if (done) break
        buffer += decoder.decode(value, { stream: true })
        const parsed = parseSseChunk(buffer)
        buffer = parsed.rest
        for (const message of parsed.messages) onMessage(message)
      }
    } finally {
      // 被主动停掉（切换会话、重新订阅）时不算结束，不通知页面
      if (controller === current) onEnd()
    }
  }

  function stop() {
    controller?.abort()
    controller = undefined
  }

  onBeforeUnmount(stop)

  return { subscribe, stop }
}
