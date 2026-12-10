import { describe, expect, it } from 'vitest'
import type { ModelProviderOptionItemDto } from '@/api'
import { checkedProviderId, pickModel, resolveSelection, type SelectedModel } from './model-selector'

const options: ModelProviderOptionItemDto[] = [
  { id: '1', name: '阿里云百炼', protocol: 1, models: [{ name: 'qwen-max', supportsImages: true }, { name: 'qwen-flash' }] },
  { id: '2', name: '智谱', protocol: 1, models: [{ name: 'glm-4' }] },
]

const selected: SelectedModel = { modelProviderId: '2', modelName: 'glm-4', supportsImages: false }

describe('checkedProviderId', () => {
  it('没选模型时勾第一个提供方', () => {
    expect(checkedProviderId(options, null)).toBe('1')
  })

  it('选了模型时勾它归属的提供方', () => {
    expect(checkedProviderId(options, selected)).toBe('2')
  })

  it('没有选项时没有勾位', () => {
    expect(checkedProviderId([], null)).toBeNull()
  })
})

describe('pickModel', () => {
  it('由提供方组与模型行拼出选中态', () => {
    expect(pickModel(options[0]!, options[0]!.models![1]!)).toEqual({
      modelProviderId: '1',
      modelName: 'qwen-flash',
      supportsImages: false,
    })
  })

  it('组或行缺关键字段时不拼', () => {
    expect(pickModel({ ...options[0]!, id: undefined }, options[0]!.models![0]!)).toBeNull()
    expect(pickModel(options[0]!, { name: undefined })).toBeNull()
  })
})

describe('resolveSelection', () => {
  it('选中模型仍在选项里时保留', () => {
    expect(resolveSelection(options, selected)).toEqual(selected)
  })

  it('提供方被删后清空', () => {
    expect(resolveSelection([options[0]!], selected)).toBeNull()
  })

  it('模型被改后清空', () => {
    expect(resolveSelection(options, { ...selected, modelName: 'glm-5' })).toBeNull()
  })

  it('没选模型时仍是没选', () => {
    expect(resolveSelection(options, null)).toBeNull()
  })

  it('supportsImages 以选项为准刷新', () => {
    const stale = { ...selected, supportsImages: true }
    expect(resolveSelection(options, stale)).toEqual(selected)
  })
})
