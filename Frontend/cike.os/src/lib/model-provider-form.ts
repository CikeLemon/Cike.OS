import type {
  AnthropicModelProviderSetting,
  CreateModelProviderDto,
  ModelItemDto,
  ModelProviderDetailDto,
  ModelProviderProtocol,
  OpenAiChatCompletionModelProviderSetting,
  OpenAiResponseModelProviderSetting,
  PullModelsDto,
  UpdateModelProviderDto,
} from '@/api'
import { MODEL_PROVIDER_PROTOCOL } from './model-provider-protocol'

export type ModelProviderSettingDto =
  | OpenAiChatCompletionModelProviderSetting
  | OpenAiResponseModelProviderSetting
  | AnthropicModelProviderSetting

export interface ModelRow {
  key: number
  name: string
  description: string
  /** 这个模型能不能看图。不支持时对话里不能给它发图片。 */
  supportsImages: boolean
}

export interface ModelProviderForm {
  name: string
  protocol: ModelProviderProtocol
  baseUrl: string
  apiKey: string
  organization: string
  version: string
  models: ModelRow[]
}

let nextRowKey = 1

export function newModelRow(name = '', description = '', supportsImages = false): ModelRow {
  return { key: nextRowKey++, name, description, supportsImages }
}

export function createEmptyProviderForm(): ModelProviderForm {
  return {
    name: '',
    protocol: MODEL_PROVIDER_PROTOCOL.OpenAIChatCompletion,
    baseUrl: '',
    apiKey: '',
    organization: '',
    version: '',
    models: [],
  }
}

export function providerDetailToForm(detail: ModelProviderDetailDto): ModelProviderForm {
  const settingType = detail.setting?.type
  return {
    name: detail.name ?? '',
    protocol: detail.protocol ?? MODEL_PROVIDER_PROTOCOL.OpenAIChatCompletion,
    baseUrl: detail.baseUrl ?? '',
    apiKey: detail.apiKey ?? '',
    organization: settingType === MODEL_PROVIDER_PROTOCOL.OpenAIChatCompletion || settingType === MODEL_PROVIDER_PROTOCOL.OpenAIResponse
      ? detail.setting?.organization ?? ''
      : '',
    version: settingType === MODEL_PROVIDER_PROTOCOL.Anthropic ? detail.setting?.version ?? '' : '',
    models: (detail.models ?? []).map(model => newModelRow(model.name ?? '', model.description ?? '', model.supportsImages ?? false)),
  }
}

export function validateProviderForm(form: ModelProviderForm): Record<string, string> {
  const errors: Record<string, string> = {}
  if (!form.name) errors.name = '请填写名称'
  if (!form.baseUrl) errors.baseUrl = '请填写接入地址'
  else if (!/^https?:\/\//i.test(form.baseUrl)) errors.baseUrl = '接入地址必须以 http:// 或 https:// 开头'
  if (!form.apiKey) errors.apiKey = '请填写密钥'

  const names = form.models.map(model => model.name)
  if (names.some(name => !name)) errors.models = '模型名称不能为空'
  else if (new Set(names).size !== names.length) errors.models = '模型名称不能重复'
  return errors
}

export function formToSetting(form: ModelProviderForm): ModelProviderSettingDto {
  switch (form.protocol) {
    case MODEL_PROVIDER_PROTOCOL.Anthropic:
      return { type: MODEL_PROVIDER_PROTOCOL.Anthropic, version: form.version || null }
    case MODEL_PROVIDER_PROTOCOL.OpenAIResponse:
      return { type: MODEL_PROVIDER_PROTOCOL.OpenAIResponse, organization: form.organization || null }
    default:
      return { type: MODEL_PROVIDER_PROTOCOL.OpenAIChatCompletion, organization: form.organization || null }
  }
}

function formToModels(form: ModelProviderForm): ModelItemDto[] {
  return form.models.map(model => ({ name: model.name, description: model.description, supportsImages: model.supportsImages }))
}

export function providerFormToCreateDto(form: ModelProviderForm): CreateModelProviderDto {
  return {
    name: form.name,
    protocol: form.protocol,
    baseUrl: form.baseUrl,
    apiKey: form.apiKey,
    setting: formToSetting(form),
    models: formToModels(form),
  }
}

export function providerFormToUpdateDto(form: ModelProviderForm): UpdateModelProviderDto {
  return { ...providerFormToCreateDto(form) }
}

export function providerFormToPullDto(form: ModelProviderForm): PullModelsDto {
  return {
    protocol: form.protocol,
    baseUrl: form.baseUrl,
    apiKey: form.apiKey,
    setting: formToSetting(form),
  }
}

export function mergePulledModels(models: ModelRow[], pulled: string[], removedNames: Set<string>): ModelRow[] {
  const existing = new Set(models.map(model => model.name))
  const additions = pulled
    .filter(name => !existing.has(name) && !removedNames.has(name))
    .map(name => newModelRow(name))
  return [...models, ...additions]
}
