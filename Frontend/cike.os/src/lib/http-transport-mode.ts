export const HTTP_TRANSPORT_MODE = { AutoDetect: 0, StreamableHttp: 1, Sse: 2 } as const

export const HTTP_TRANSPORT_MODE_OPTIONS = [
  { value: HTTP_TRANSPORT_MODE.AutoDetect, label: '自动' },
  { value: HTTP_TRANSPORT_MODE.StreamableHttp, label: 'Streamable HTTP' },
  { value: HTTP_TRANSPORT_MODE.Sse, label: 'SSE' },
] as const
