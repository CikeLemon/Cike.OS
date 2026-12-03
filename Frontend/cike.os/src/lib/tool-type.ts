export const TOOL_TYPE = { Skill: 1, HttpMcp: 2, StdioMcp: 3 } as const

export const TOOL_TYPE_OPTIONS = [
  { value: TOOL_TYPE.Skill, label: '技能' },
  { value: TOOL_TYPE.HttpMcp, label: 'HTTP MCP' },
  { value: TOOL_TYPE.StdioMcp, label: 'STDIO MCP' },
] as const

export function toolTypeLabel(type?: number | null): string {
  return TOOL_TYPE_OPTIONS.find(option => option.value === type)?.label ?? ''
}
