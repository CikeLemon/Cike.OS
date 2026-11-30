import { client } from '@/api/client.gen'
import { parseSseStream, type SseFrame } from '@/lib/conversation'

/**
 * 三条 SSE 端点的手写客户端（gen:api 不覆盖流式，这是「禁止手写请求」的全部例外）：
 * 基地址与请求头来自生成 client 的配置，不硬编码；非 2xx 按 ProblemDetails / JSON 消息 / 纯文本提取中文文案。
 */
async function streamConversation(url: string, body: unknown, onFrame: (frame: SseFrame) => void, signal: AbortSignal): Promise<void> {
  const config = client.getConfig()
  const baseUrl = (config.baseUrl ?? '').replace(/\/$/, '')
  const response = await fetch(`${baseUrl}${url}`, {
    method: 'POST',
    headers: buildHeaders(config.headers),
    body: body === null ? undefined : JSON.stringify(body),
    signal,
  })

  if (!response.ok) throw new Error(await readErrorMessage(response))

  if (!response.body) throw new Error('服务器没有返回事件流。')
  for await (const frame of parseSseStream(response.body)) onFrame(frame)
}

function buildHeaders(raw: unknown): Headers {
  const headers = new Headers(raw as HeadersInit | undefined)
  headers.set('Content-Type', 'application/json')
  return headers
}

/** 非 2xx：ProblemDetails.errors → message / title → 纯文本；都不是就按状态码给通用文案 */
async function readErrorMessage(response: Response): Promise<string> {
  const text = await response.text().catch(() => '')
  try {
    const parsed = JSON.parse(text) as { errors?: Record<string, string[] | string>; message?: string; title?: string }
    const errors = parsed.errors
    if (errors) {
      const messages = Object.values(errors).flatMap(value => (Array.isArray(value) ? value : [value])).filter(value => typeof value === 'string')
      if (messages.length > 0) return messages.join('；')
    }
    if (parsed.message) return parsed.message
    if (parsed.title) return parsed.title
  } catch {
    // 纯文本响应
  }
  if (text) return text
  if (response.status === 404) return '请求的资源不存在。'
  if (response.status === 413) return '文件超过大小上限。'
  return '请求失败，请稍后重试。'
}

export { readErrorMessage, streamConversation }
