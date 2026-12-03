import type { ToolValue } from '@/api'

export const TOOL_VALUE_TYPE = { Literal: 1, ParameterReference: 2 } as const

export type ToolValueType = (typeof TOOL_VALUE_TYPE)[keyof typeof TOOL_VALUE_TYPE]

export interface ToolValueRow {
  key: number
  name: string
  valueType: ToolValueType
  value: string
}

let nextKey = 1

export function newRowKey(): number {
  return nextKey++
}

export function emptyToolValueRow(): ToolValueRow {
  return { key: newRowKey(), name: '', valueType: TOOL_VALUE_TYPE.Literal, value: '' }
}

export function isParameterReference(value?: ToolValue | null): boolean {
  return value?.type === TOOL_VALUE_TYPE.ParameterReference
}

export function dictionaryToRows(dictionary?: Record<string, ToolValue> | null): ToolValueRow[] {
  if (!dictionary) return []
  return Object.entries(dictionary)
    .sort(([a], [b]) => a.localeCompare(b))
    .map(([name, value]) => ({
      key: newRowKey(),
      name,
      valueType: isParameterReference(value) ? TOOL_VALUE_TYPE.ParameterReference : TOOL_VALUE_TYPE.Literal,
      value: value.value ?? '',
    }))
}

export function rowsToDictionary(rows: ToolValueRow[]): Record<string, ToolValue> | undefined {
  const dictionary: Record<string, ToolValue> = {}
  for (const row of rows) {
    if (!row.name) continue
    dictionary[row.name] = { type: row.valueType, value: row.value }
  }
  return Object.keys(dictionary).length > 0 ? dictionary : undefined
}
