import type { ModelOptionItemDto, ModelProviderOptionItemDto } from '@/api'

/** 对话页选中的模型：由「提供方组 + 模型行」拼出，字段与发送载荷一一对应。 */
export interface SelectedModel {
  modelProviderId: string
  modelName: string
  supportsImages: boolean
}

/** 提供商列表的勾位：选中模型归属的提供方；没选模型时是第一个提供方。 */
export function checkedProviderId(options: ModelProviderOptionItemDto[], selected: SelectedModel | null): string | null {
  if (selected) return selected.modelProviderId
  return options[0]?.id ?? null
}

/** 点模型行：由它归属的提供方组与该行拼出选中态。 */
export function pickModel(group: ModelProviderOptionItemDto, model: ModelOptionItemDto): SelectedModel | null {
  if (!group.id || !model.name) return null
  return { modelProviderId: group.id, modelName: model.name, supportsImages: model.supportsImages === true }
}

/** 选项刷新后若选中模型已不存在（提供方被删、模型被改），清空选择。 */
export function resolveSelection(options: ModelProviderOptionItemDto[], selected: SelectedModel | null): SelectedModel | null {
  if (!selected) return null
  const group = options.find(option => option.id === selected.modelProviderId)
  const model = group?.models?.find(item => item.name === selected.modelName)
  if (!model) return null
  return { ...selected, supportsImages: model.supportsImages === true }
}
