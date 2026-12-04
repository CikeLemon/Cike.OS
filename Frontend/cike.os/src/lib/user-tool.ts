import type { InstallUserToolPackageDto, ToolParameterDefinition, UpdateUserToolDto, UserToolItemDto } from '@/api'

/** 敏感参数未点开眼睛时的遮罩 */
export const SENSITIVE_MASK = '••••••'

/** 详情页的启用状态筛选 */
export const TOOL_FILTERS = [
  { value: 'all', label: '全部' },
  { value: 'enabled', label: '已启用' },
  { value: 'disabled', label: '未启用' },
] as const

export type ToolFilter = (typeof TOOL_FILTERS)[number]['value']

export type ParameterValues = Record<string, string>

export function filterTools(tools: UserToolItemDto[], filter: ToolFilter): UserToolItemDto[] {
  if (filter === 'enabled') return tools.filter(tool => tool.enabled === true)
  if (filter === 'disabled') return tools.filter(tool => tool.enabled !== true)
  return tools
}

/** 以参数定义为准建表单模型并回填已有值：安装第二步与参数弹窗共用 */
export function toParameterForm(
  parameters: ToolParameterDefinition[] | null | undefined,
  values?: ParameterValues | null,
): ParameterValues {
  const form: ParameterValues = {}
  for (const parameter of parameters ?? []) {
    const code = parameter.code ?? ''
    form[code] = values?.[code] ?? ''
  }
  return form
}

/** 必填参数里还没有值的那些编码：决定安装后的默认启用状态，也决定打开开关时要不要先弹参数窗 */
export function missingRequiredCodes(
  parameters: ToolParameterDefinition[] | null | undefined,
  values?: ParameterValues | null,
): string[] {
  return (parameters ?? [])
    .filter(parameter => parameter.required === true && !values?.[parameter.code ?? ''])
    .map(parameter => parameter.code ?? '')
}

export function hasMissingRequired(
  parameters: ToolParameterDefinition[] | null | undefined,
  values?: ParameterValues | null,
): boolean {
  return missingRequiredCodes(parameters, values).length > 0
}

/** 必填校验的错误文案，按参数编码索引；没有错误时返回空对象 */
export function validateParameterForm(
  parameters: ToolParameterDefinition[] | null | undefined,
  form: ParameterValues,
): Record<string, string> {
  const errors: Record<string, string> = {}
  for (const code of missingRequiredCodes(parameters, form)) {
    errors[code] = '请填写必填参数'
  }
  return errors
}

/** 空值不提交：后端的参数值是整体替换，剔除空串等于清掉该参数 */
export function compactValues(form: ParameterValues): ParameterValues {
  const values: ParameterValues = {}
  for (const [code, value] of Object.entries(form)) {
    if (value) values[code] = value
  }
  return values
}

/** 安装请求体：forms 以工具 Id 为键，只提交确实填了值的工具 */
export function toInstallDto(toolPackageId: string, forms: Record<string, ParameterValues>): InstallUserToolPackageDto {
  const tools = Object.entries(forms)
    .map(([toolId, form]) => ({ toolId, values: compactValues(form) }))
    .filter(tool => Object.keys(tool.values).length > 0)
  return { toolPackageId, tools }
}

export function toUpdateDto(enabled: boolean, form: ParameterValues): UpdateUserToolDto {
  return { enabled, values: compactValues(form) }
}

export interface ParameterDisplay {
  /** 行内展示的文本：敏感值遮罩、空值显示「未填写」 */
  text: string
  filled: boolean
}

export function parameterDisplay(
  parameter: ToolParameterDefinition,
  values?: ParameterValues | null,
  revealed = false,
): ParameterDisplay {
  const value = values?.[parameter.code ?? ''] ?? ''
  if (!value) return { text: '未填写', filled: false }
  return { text: parameter.sensitive === true && !revealed ? SENSITIVE_MASK : value, filled: true }
}
