interface ErrorShape {
  response?: Response
  error?: unknown
}

export interface ErrorDetails {
  message: string
  errors: Record<string, string[]>
}

function problemDetails(payload: unknown): Pick<ErrorDetails, 'message'> & { errors?: Record<string, string[]> } | null {
  if (!payload || typeof payload !== 'object') return null
  const record = payload as Record<string, unknown>
  if (record.errors && typeof record.errors === 'object') {
    const groups = record.errors as Record<string, unknown>
    const normalized: Record<string, string[]> = {}
    for (const [key, group] of Object.entries(groups)) {
      normalized[key] = Array.isArray(group) ? group.map(String) : [String(group)]
    }
    const messages = Object.values(normalized).flat()
    if (messages.length > 0) return { message: messages.join('；'), errors: normalized }
  }
  if (typeof record.title === 'string' && record.title) return { message: record.title }
  return null
}

export async function getErrorDetails(error: unknown): Promise<ErrorDetails> {
  if (error && typeof error === 'object') {
    const shape = error as ErrorShape
    const fromBody = problemDetails(shape.error)
    if (fromBody) return { message: fromBody.message, errors: fromBody.errors ?? {} }

    if (shape.response) {
      const fallback = `请求失败（${shape.response.status}）`
      try {
        const text = (await shape.response.text()).trim()
        const parsed = problemDetails(safeJsonParse(text))
        if (parsed) return { message: parsed.message, errors: parsed.errors ?? {} }
        return { message: text || fallback, errors: {} }
      } catch {
        return { message: fallback, errors: {} }
      }
    }
  }
  return { message: error instanceof Error && error.message ? error.message : String(error), errors: {} }
}

export async function getErrorMessage(error: unknown): Promise<string> {
  return (await getErrorDetails(error)).message
}

function safeJsonParse(text: string): unknown {
  if (!text) return null
  try {
    return JSON.parse(text)
  } catch {
    return null
  }
}
