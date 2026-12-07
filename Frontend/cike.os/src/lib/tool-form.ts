import type {
  CreateToolDto,
  HttpMcpToolSetting,
  HttpTransportMode,
  SkillToolSetting,
  StdioMcpToolSetting,
  ToolDetailDto,
  ToolParameterDefinition,
  ToolType,
  UpdateToolDto,
} from '@/api'
import { HTTP_TRANSPORT_MODE } from './http-transport-mode'
import { TOOL_TYPE } from './tool-type'
import { TOOL_VALUE_TYPE, dictionaryToRows, rowsToDictionary, type ToolValueRow } from './tool-value'

export type ToolSettingDto = SkillToolSetting | HttpMcpToolSetting | StdioMcpToolSetting

export interface ParameterRow {
  key: number
  code: string
  name: string
  description: string
  required: boolean
  sensitive: boolean
}

export interface ToolForm {
  type: ToolType
  code: string
  name: string
  description: string
  /** 调用前是否需要用户确认。只对 MCP 工具有意义。 */
  requiresApproval: boolean
  skillDirectory: string
  parameters: ParameterRow[]
  httpName: string
  httpEndpoint: string
  transportMode: HttpTransportMode
  credentialKey: string
  httpHeaders: ToolValueRow[]
  stdioName: string
  command: string
  argumentsText: string
  workingDirectory: string
  environmentVariables: ToolValueRow[]
}

let nextParameterKey = 1

export function newParameterRow(): ParameterRow {
  return { key: nextParameterKey++, code: '', name: '', description: '', required: false, sensitive: false }
}

export function createEmptyToolForm(type: ToolType): ToolForm {
  return {
    type,
    code: '',
    name: '',
    description: '',
    requiresApproval: false,
    skillDirectory: '',
    parameters: [],
    httpName: '',
    httpEndpoint: '',
    transportMode: HTTP_TRANSPORT_MODE.AutoDetect,
    credentialKey: '',
    httpHeaders: [],
    stdioName: '',
    command: '',
    argumentsText: '',
    workingDirectory: '',
    environmentVariables: [],
  }
}

export function toolDetailToForm(detail: ToolDetailDto): ToolForm {
  const setting = detail.setting
  const http = setting?.type === TOOL_TYPE.HttpMcp ? setting : null
  const stdio = setting?.type === TOOL_TYPE.StdioMcp ? setting : null
  return {
    type: detail.type ?? TOOL_TYPE.Skill,
    code: detail.code ?? '',
    name: detail.name ?? '',
    description: detail.description ?? '',
    requiresApproval: detail.requiresApproval ?? false,
    skillDirectory: setting?.type === TOOL_TYPE.Skill ? setting.directory ?? '' : '',
    parameters: (detail.parameters ?? []).map(parameter => ({
      key: nextParameterKey++,
      code: parameter.code ?? '',
      name: parameter.name ?? '',
      description: parameter.description ?? '',
      required: parameter.required ?? false,
      sensitive: parameter.sensitive ?? false,
    })),
    httpName: http?.name ?? '',
    httpEndpoint: http?.endpoint ?? '',
    transportMode: http?.transportMode ?? HTTP_TRANSPORT_MODE.AutoDetect,
    credentialKey: http?.credentialKey ?? '',
    httpHeaders: dictionaryToRows(http?.additionalHeaders ?? undefined),
    stdioName: stdio?.name ?? '',
    command: stdio?.command ?? '',
    argumentsText: argumentsToText(stdio?.arguments),
    workingDirectory: stdio?.workingDirectory ?? '',
    environmentVariables: dictionaryToRows(stdio?.environmentVariables ?? undefined),
  }
}

export function argumentsToText(argumentsList?: Array<string> | null): string {
  return (argumentsList ?? []).join('\n')
}

export function textToArguments(text: string): string[] {
  return text
    .split('\n')
    .map(line => line.trim())
    .filter(line => line.length > 0)
}

export function validateToolForm(form: ToolForm): Record<string, string> {
  const errors: Record<string, string> = {}
  if (!form.name) errors.name = '请填写名称'

  if (form.type === TOOL_TYPE.Skill && !form.skillDirectory) {
    errors.skill = '请先上传技能压缩包'
  }

  if (form.type === TOOL_TYPE.HttpMcp) {
    if (!form.httpName) errors.httpName = '请填写服务名'
    if (!form.httpEndpoint) errors.httpEndpoint = '请填写服务地址'
    else if (!/^https?:\/\//i.test(form.httpEndpoint)) errors.httpEndpoint = '服务地址必须以 http:// 或 https:// 开头'
  }

  if (form.type === TOOL_TYPE.StdioMcp) {
    if (!form.stdioName) errors.stdioName = '请填写服务名'
    if (!form.command) errors.command = '请填写命令'
  }

  const codes = form.parameters.map(parameter => parameter.code)
  if (codes.some(code => !code) || form.parameters.some(parameter => !parameter.name)) {
    errors.parameters = '参数编码和名称不能为空'
  } else if (new Set(codes).size !== codes.length) {
    errors.parameters = '参数编码不能重复'
  }

  const parameterCodes = new Set(codes.filter(Boolean))
  const hasInvalidReference = [...form.httpHeaders, ...form.environmentVariables]
    .some(row => row.valueType === TOOL_VALUE_TYPE.ParameterReference && !parameterCodes.has(row.value))
  if (hasInvalidReference) {
    errors.values = '引用参数的值必须选择一个已定义的参数编码'
  }
  return errors
}

export function toolFormToCreateDto(form: ToolForm, toolPackageId: string): CreateToolDto {
  return {
    toolPackageId,
    code: form.code,
    name: form.name,
    description: form.description,
    requiresApproval: form.requiresApproval,
    type: form.type,
    parameters: formToParameters(form),
    setting: formToSetting(form),
  }
}

export function toolFormToUpdateDto(form: ToolForm): UpdateToolDto {
  return {
    type: form.type,
    name: form.name,
    description: form.description,
    requiresApproval: form.requiresApproval,
    parameters: formToParameters(form),
    setting: formToSetting(form),
  }
}

function formToParameters(form: ToolForm): ToolParameterDefinition[] {
  return form.parameters.map(parameter => ({
    code: parameter.code,
    name: parameter.name,
    description: parameter.description,
    required: parameter.required,
    sensitive: parameter.sensitive,
  }))
}

export function formToSetting(form: ToolForm): ToolSettingDto {
  if (form.type === TOOL_TYPE.Skill) {
    return { type: TOOL_TYPE.Skill, directory: form.skillDirectory }
  }
  if (form.type === TOOL_TYPE.StdioMcp) {
    return {
      type: TOOL_TYPE.StdioMcp,
      name: form.stdioName,
      command: form.command,
      arguments: textToArguments(form.argumentsText),
      workingDirectory: form.workingDirectory || null,
      environmentVariables: rowsToDictionary(form.environmentVariables) ?? null,
    }
  }
  return {
    type: TOOL_TYPE.HttpMcp,
    name: form.httpName,
    endpoint: form.httpEndpoint,
    transportMode: form.transportMode,
    credentialKey: form.credentialKey || null,
    additionalHeaders: rowsToDictionary(form.httpHeaders) ?? null,
  }
}

export function skillSettingFromDirectory(directory: string): SkillToolSetting {
  return { type: TOOL_TYPE.Skill, directory }
}
