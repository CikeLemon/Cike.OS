export const MODEL_PROVIDER_PROTOCOL = { OpenAIChatCompletion: 1, Anthropic: 2, OpenAIResponse: 3 } as const

export const MODEL_PROVIDER_PROTOCOL_OPTIONS = [
  { value: MODEL_PROVIDER_PROTOCOL.OpenAIChatCompletion, label: 'OpenAI Chat Completion' },
  { value: MODEL_PROVIDER_PROTOCOL.Anthropic, label: 'Anthropic' },
  { value: MODEL_PROVIDER_PROTOCOL.OpenAIResponse, label: 'OpenAI Response' },
] as const

export function protocolLabel(protocol?: number | null): string {
  return MODEL_PROVIDER_PROTOCOL_OPTIONS.find(option => option.value === protocol)?.label ?? ''
}
