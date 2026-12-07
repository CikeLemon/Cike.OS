import { describe, expect, it } from 'vitest'
import { MODEL_PROVIDER_PROTOCOL } from './model-provider-protocol'
import { createEmptyProviderForm, mergePulledModels, newModelRow, providerFormToCreateDto, providerFormToUpdateDto, validateProviderForm } from './model-provider-form'

function validForm() {
  const form = createEmptyProviderForm()
  form.name = '智谱'
  form.baseUrl = 'https://open.bigmodel.cn/api'
  form.apiKey = 'sk'
  return form
}

describe('validateProviderForm', () => {
  it('名称 / 地址 / 密钥必填，地址必须是 http(s)', () => {
    const form = createEmptyProviderForm()
    expect(validateProviderForm(form)).toEqual({ name: '请填写名称', baseUrl: '请填写接入地址', apiKey: '请填写密钥' })

    form.baseUrl = 'ftp://x'
    expect(validateProviderForm(form).baseUrl).toContain('http')
  })

  it('模型名称为空或重复时报错', () => {
    const form = validForm()
    form.models = [newModelRow('a'), newModelRow('a')]
    expect(validateProviderForm(form)).toEqual({ models: '模型名称不能重复' })

    form.models = [newModelRow(''), newModelRow('b')]
    expect(validateProviderForm(form)).toEqual({ models: '模型名称不能为空' })
  })
})

describe('providerFormToCreateDto', () => {
  it('按协议生成专属设置，模型只带名称与描述', () => {
    const form = validForm()
    form.protocol = MODEL_PROVIDER_PROTOCOL.Anthropic
    form.version = '2023-06-01'
    form.models = [newModelRow('claude-3', 'x', true)]

    expect(providerFormToCreateDto(form)).toEqual({
      name: '智谱',
      protocol: MODEL_PROVIDER_PROTOCOL.Anthropic,
      baseUrl: 'https://open.bigmodel.cn/api',
      apiKey: 'sk',
      setting: { type: MODEL_PROVIDER_PROTOCOL.Anthropic, version: '2023-06-01' },
      models: [{ name: 'claude-3', description: 'x', supportsImages: true }],
    })
    expect(providerFormToUpdateDto(form)).not.toHaveProperty('id')
  })
})

describe('mergePulledModels', () => {
  it('保留已有模型的描述，追加新名称，跳过本次已删除的名称', () => {
    const current = [newModelRow('a', '已有描述')]
    const merged = mergePulledModels(current, ['a', 'b', 'deleted'], new Set(['deleted']))

    expect(merged.map(model => [model.name, model.description])).toEqual([
      ['a', '已有描述'],
      ['b', ''],
    ])
    expect(merged[0]).toBe(current[0])
  })
})
