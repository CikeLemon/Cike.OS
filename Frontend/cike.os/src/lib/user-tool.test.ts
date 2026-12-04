import { describe, expect, it } from 'vitest'
import type { ToolParameterDefinition, UserToolItemDto } from '@/api'
import {
  SENSITIVE_MASK,
  compactValues,
  filterTools,
  hasMissingRequired,
  missingRequiredCodes,
  parameterDisplay,
  toInstallDto,
  toParameterForm,
  toUpdateDto,
  validateParameterForm,
} from './user-tool'

const required: ToolParameterDefinition = { code: 'api_key', name: '密钥', required: true, sensitive: true }
const optional: ToolParameterDefinition = { code: 'city', name: '城市' }

function tool(toolId: string, enabled: boolean): UserToolItemDto {
  return { toolId, code: `code-${toolId}`, name: `工具${toolId}`, enabled }
}

describe('filterTools', () => {
  const tools = [tool('1', true), tool('2', false), { toolId: '3', code: 'c3', name: '没有记录' } as UserToolItemDto]

  it('全部原样返回，已启用只留 enabled，未启用把没有记录的工具也算进来', () => {
    expect(filterTools(tools, 'all')).toHaveLength(3)
    expect(filterTools(tools, 'enabled').map(t => t.toolId)).toEqual(['1'])
    expect(filterTools(tools, 'disabled').map(t => t.toolId)).toEqual(['2', '3'])
  })
})

describe('toParameterForm', () => {
  it('以参数定义为准建键，已有值回填，没有的值留空串', () => {
    expect(toParameterForm([required, optional], { api_key: 'sk-1' })).toEqual({ api_key: 'sk-1', city: '' })
  })

  it('参数定义为空时返回空表单，已存的多余值不保留', () => {
    expect(toParameterForm([], { api_key: 'sk-1' })).toEqual({})
    expect(toParameterForm(null, null)).toEqual({})
  })
})

describe('missingRequiredCodes / hasMissingRequired', () => {
  it('只关心必填参数：可选参数空着不算缺', () => {
    expect(missingRequiredCodes([required, optional], { city: '北京' })).toEqual(['api_key'])
    expect(hasMissingRequired([required, optional], { city: '北京' })).toBe(true)
  })

  it('必填有值就不缺，没有参数定义时也不缺', () => {
    expect(hasMissingRequired([required, optional], { api_key: 'sk-1' })).toBe(false)
    expect(hasMissingRequired([], null)).toBe(false)
    expect(hasMissingRequired(null, undefined)).toBe(false)
  })
})

describe('validateParameterForm', () => {
  it('缺必填时按参数编码给出文案，填完就没有错误', () => {
    expect(validateParameterForm([required, optional], {})).toEqual({ api_key: '请填写必填参数' })
    expect(validateParameterForm([required, optional], { api_key: 'sk-1' })).toEqual({})
  })
})

describe('compactValues', () => {
  it('空串不提交，后端整体替换字典时等于清掉该参数', () => {
    expect(compactValues({ api_key: 'sk-1', city: '' })).toEqual({ api_key: 'sk-1' })
  })
})

describe('toInstallDto', () => {
  it('只提交填了值的工具，全空的工具不进请求体', () => {
    expect(toInstallDto('7', { '1': { api_key: 'sk-1', city: '' }, '2': { api_key: '' } })).toEqual({
      toolPackageId: '7',
      tools: [{ toolId: '1', values: { api_key: 'sk-1' } }],
    })
  })

  it('没有任何参数需要填时 tools 为空数组', () => {
    expect(toInstallDto('7', {})).toEqual({ toolPackageId: '7', tools: [] })
  })
})

describe('toUpdateDto', () => {
  it('开关与参数值一起提交', () => {
    expect(toUpdateDto(true, { api_key: 'sk-1', city: '' })).toEqual({ enabled: true, values: { api_key: 'sk-1' } })
    expect(toUpdateDto(false, {})).toEqual({ enabled: false, values: {} })
  })
})

describe('parameterDisplay', () => {
  it('敏感值遮罩，点眼睛后显示明文', () => {
    expect(parameterDisplay(required, { api_key: 'sk-1' })).toEqual({ text: SENSITIVE_MASK, filled: true })
    expect(parameterDisplay(required, { api_key: 'sk-1' }, true)).toEqual({ text: 'sk-1', filled: true })
  })

  it('非敏感值直接显示，空值显示未填写', () => {
    expect(parameterDisplay(optional, { city: '北京' })).toEqual({ text: '北京', filled: true })
    expect(parameterDisplay(optional, {})).toEqual({ text: '未填写', filled: false })
    expect(parameterDisplay(required, null)).toEqual({ text: '未填写', filled: false })
  })
})
