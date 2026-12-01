import { describe, expect, it } from 'vitest'
import type { AgentDetailDto, AgentToolPackageOptionItemDto } from '@/api'
import { AGENT_TOOL_TYPE, TOOL_MODE } from '@/lib/agent-options'
import {
  AGENT_FORM_STEP,
  agentFormFromDto,
  agentFormToBody,
  effectiveToolIds,
  emptyAgentForm,
  fromSliderValue,
  inputToNumber,
  missingRequiredTools,
  selectWholePackage,
  toggleTool,
  toSliderValue,
  toolSelectionFromRows,
  toolSelectionToRows,
  unselectToolUnderWholePackage,
  unselectWholePackage,
  validateAgentForm,
  validateAgentStep,
} from './agent-form'

function validForm() {
  const form = emptyAgentForm()
  form.name = '客服助手'
  form.instructions = '你是一名客服。'
  return form
}

const options: AgentToolPackageOptionItemDto[] = [
  {
    toolPackageId: '100',
    name: '天气插件',
    tools: [
      { toolId: '1001', name: '天气查询', type: 2, parameterCount: 1, parameters: [{ code: 'ak', name: 'Access key', required: true, sensitive: true }] },
      { toolId: '1002', name: '空气质量', type: 2, parameterCount: 0, parameters: [] },
    ],
  },
  {
    toolPackageId: '101',
    name: '搜索套件',
    tools: [{ toolId: '1011', name: '网页搜索', type: 2, parameterCount: 2, parameters: [{ code: 'k', name: 'k' }, { code: 'opt', name: 'opt' }] }],
  },
]

describe('agent-form', () => {
  it('数值输入同时接受字符串与 number（type=number 的 v-model 会转成 number）', () => {
    expect(inputToNumber('')).toBeNull()
    expect(inputToNumber(null)).toBeNull()
    expect(inputToNumber(' 2048 ')).toBe(2048)
    expect(inputToNumber(0.7)).toBe(0.7)
    expect(Number.isNaN(inputToNumber('abc'))).toBe(true)
  })
  it('表单 → 请求体：全部模型参数留空 = 不设置，工具按类型、目标排序', () => {
    const form = validForm()
    form.wholePackages = ['101']
    form.toolIds = ['1002']

    expect(agentFormToBody(form)).toEqual({
      name: '客服助手',
      description: null,
      instructions: '你是一名客服。',
      options: {
        temperature: null,
        maxOutputTokens: null,
        topP: null,
        topK: null,
        frequencyPenalty: null,
        presencePenalty: null,
        seed: null,
        reasoning: undefined,
        responseFormat: undefined,
        stopSequences: null,
        allowMultipleToolCalls: null,
        toolMode: null,
        allowBackgroundResponses: null,
      },
      tools: [
        { type: AGENT_TOOL_TYPE.ToolPackage, targetId: '101' },
        { type: AGENT_TOOL_TYPE.Tool, targetId: '1002' },
      ],
      toolConfigurations: [],
    })
  })

  it('表单 → 请求体：数值、工具模式（$type 多态）、推理、响应格式、三态布尔', () => {
    const form = validForm()
    form.temperature = '0.7'
    form.maxOutputTokens = ' 2048 '
    form.toolMode = TOOL_MODE.Required
    form.reasoningEffort = 3
    form.reasoningOutput = 1
    form.responseFormatType = 2
    form.jsonSchemaName = 'answer'
    form.jsonSchemaDescriptor = '{"type":"object"}'
    form.stopSequences = ['END', 'STOP']
    form.allowMultipleToolCalls = 'false'
    form.allowBackgroundResponses = 'true'

    const body = agentFormToBody(form)
    expect(body.options).toEqual({
      temperature: 0.7,
      maxOutputTokens: 2048,
      topP: null,
      topK: null,
      frequencyPenalty: null,
      presencePenalty: null,
      seed: null,
      reasoning: { effort: 3, output: 1 },
      responseFormat: { type: 2, jsonSchemaName: 'answer', jsonSchemaDescriptor: '{"type":"object"}' },
      stopSequences: ['END', 'STOP'],
      allowMultipleToolCalls: false,
      toolMode: { $type: 'required' },
      allowBackgroundResponses: true,
    })
  })

  it('详情 → 表单：模型选项与工具勾选状态两个方向都能回填', () => {
    const dto: AgentDetailDto = {
      id: '1',
      name: '客服助手',
      description: '描述',
      instructions: '指令',
      options: {
        temperature: 0.3,
        topP: 1,
        seed: '42',
        reasoning: { effort: 2, output: 0 },
        responseFormat: { type: 1, jsonSchemaName: null, jsonSchemaDescriptor: null },
        toolMode: { $type: 'auto' },
        allowBackgroundResponses: false,
        stopSequences: ['A'],
      },
      tools: [
        { type: 2, targetId: '1002' },
        { type: 1, targetId: '100' },
      ],
      toolConfigurations: [{ toolId: '1001', values: { ak: 'sk-1' } }],
    }

    expect(agentFormFromDto(dto)).toMatchObject({
      name: '客服助手',
      description: '描述',
      instructions: '指令',
      temperature: '0.3',
      topP: '1',
      seed: '42',
      reasoningEffort: 2,
      reasoningOutput: 0,
      responseFormatType: 1,
      toolMode: 'auto',
      allowBackgroundResponses: 'false',
      stopSequences: ['A'],
      wholePackages: ['100'],
      toolIds: ['1002'],
      toolConfigurations: { '1001': { ak: 'sk-1' } },
    })

    // 再提交回去：与详情的工具条目一致（按类型、目标排序）；配置只留生效工具的
    const again = agentFormToBody(agentFormFromDto(dto), options)
    expect(again.tools).toEqual([
      { type: 1, targetId: '100' },
      { type: 2, targetId: '1002' },
    ])
    expect(again.toolConfigurations).toEqual([{ toolId: '1001', values: { ak: 'sk-1' } }])
    expect(again.options?.toolMode).toEqual({ $type: 'auto' })
  })

  it('工具模式只认三种预定义模式，其它情况视为未设置', () => {
    expect(agentFormFromDto({ options: { toolMode: { $type: 'whatever' } } })).toMatchObject({ toolMode: null })
    expect(agentFormFromDto({ options: { toolMode: { $type: 'none' } } })).toMatchObject({ toolMode: 'none' })
  })

  it('勾选互斥：勾整包后包内工具从单选移除；取消整包只去标记；整包下的工具不能单选', () => {
    const selection = { wholePackages: [], toolIds: ['1001'] }

    selectWholePackage(selection, '100', ['1001', '1002'])
    expect(selection).toEqual({ wholePackages: ['100'], toolIds: [] })

    unselectWholePackage(selection, '100')
    expect(selection).toEqual({ wholePackages: [], toolIds: [] })

    toggleTool(selection, '1002', true)
    toggleTool(selection, '1002', true)
    toggleTool(selection, '1001', true)
    expect(selection.toolIds).toEqual(['1002', '1001'])
    toggleTool(selection, '1002', false)
    expect(selection.toolIds).toEqual(['1001'])
  })

  it('整包状态下取消其中一个工具：整包自动取消，包内其余工具转为单选保留', () => {
    const selection = { wholePackages: ['100'], toolIds: ['1011'] }
    unselectToolUnderWholePackage(selection, '100', ['1001', '1002', '1003'], '1002')
    expect(selection).toEqual({ wholePackages: [], toolIds: ['1011', '1001', '1003'] })
  })

  it('勾选状态 ↔ 条目：按类型、目标排序，两个方向互逆', () => {
    const rows = toolSelectionToRows({ wholePackages: ['101', '100'], toolIds: ['1011', '1002'] })
    expect(rows.map(x => `${x.type}:${x.targetId}`)).toEqual(['1:100', '1:101', '2:1002', '2:1011'])
    expect(toolSelectionFromRows(rows)).toEqual({ wholePackages: ['100', '101'], toolIds: ['1002', '1011'] })
  })

  it('生效工具集：单选行本身 + 整包行展开成包内全部工具', () => {
    expect(effectiveToolIds(toolSelectionToRows({ wholePackages: ['100'], toolIds: ['1002'] }), options)).toEqual(['1001', '1002'])
    expect(effectiveToolIds(toolSelectionToRows({ wholePackages: [], toolIds: ['1011'] }), options)).toEqual(['1011'])
    expect(effectiveToolIds([], options)).toEqual([])
  })

  it('请求体里的工具配置：只留仍生效工具的条目且值字典非空；取消勾选的残留值不输出', () => {
    const form = validForm()
    form.wholePackages = ['100']
    form.toolIds = []
    // 1011 已被取消勾选（残留值）、9999 不在选项里（残留值）、1001 整包包内生效且生效顺序在 1002 前
    form.toolConfigurations = { '1001': { ak: 'sk-1' }, '1002': {}, '1011': { k: 'v' }, '9999': { z: 'w' } }
    expect(agentFormToBody(form, options).toolConfigurations).toEqual([{ toolId: '1001', values: { ak: 'sk-1' } }])

    // 没有任何配置 → 空数组（显式清空 Agent 的配置）
    expect(agentFormToBody(validForm(), options).toolConfigurations).toEqual([])
  })

  it('缺必填的工具：生效工具里有必填参数但值为空 / 空白；非必填缺值不算', () => {
    const form = validForm()
    form.wholePackages = ['100']
    form.toolIds = ['1011']
    form.toolConfigurations = { '1001': { ak: '' } }
    expect(missingRequiredTools(form, options)).toEqual(['1001'])

    form.toolConfigurations['1001'].ak = '  '
    expect(missingRequiredTools(form, options)).toEqual(['1001'])

    form.toolConfigurations['1001'].ak = 'sk'
    // 1011 的两个参数都不是必填：不填也不算缺
    expect(missingRequiredTools(form, options)).toEqual([])

    // 已取消勾选的工具即使缺必填也不算（不在生效集内）
    form.wholePackages = []
    form.toolConfigurations = { '1001': { ak: '' }, '1011': { k: '' } }
    expect(missingRequiredTools(form, options)).toEqual([])
  })

  it('校验：名称 / 指令必填，长度上限，数值范围，停止词，JSON Schema', () => {
    expect(validateAgentForm(validForm())).toEqual({})

    const form = validForm()
    form.name = ''
    form.instructions = ' '
    form.description = '描'.repeat(513)
    form.temperature = '3'
    form.topP = '-0.1'
    form.topK = '0'
    form.maxOutputTokens = 'abc'
    form.frequencyPenalty = '-2.5'
    form.presencePenalty = '2.1'
    form.seed = '-1'
    form.stopSequences = ['', 'x'.repeat(65)]
    form.responseFormatType = 2
    form.jsonSchemaDescriptor = '{not json'
    expect(Object.keys(validateAgentForm(form)).sort()).toEqual(
      ['description', 'frequencyPenalty', 'instructions', 'jsonSchemaDescriptor', 'maxOutputTokens', 'name', 'presencePenalty', 'seed', 'stopSequences', 'temperature', 'topK', 'topP'].sort(),
    )

    // 文本格式不要求 Schema；边界值放行
    const ok = validForm()
    ok.temperature = '2'
    ok.topP = '1'
    ok.topK = '1'
    ok.frequencyPenalty = '-2'
    ok.seed = '0'
    ok.stopSequences = Array.from({ length: 16 }, () => 'END')
    ok.responseFormatType = 1
    expect(validateAgentForm(ok)).toEqual({})
  })

  it('按步校验：① 报基本信息与模型选项的全部规则，② 工具可选没有规则；全量 = 各步合并', () => {
    expect(validateAgentStep(validForm(), AGENT_FORM_STEP.Tools)).toEqual({})
    // 第 ② 步对一个全空的表单也不报错：工具不是必填
    expect(validateAgentStep(emptyAgentForm(), AGENT_FORM_STEP.Tools)).toEqual({})

    const form = validForm()
    form.name = ''
    form.instructions = ' '
    form.description = '描'.repeat(513)
    form.temperature = '3'
    form.topP = '-0.1'
    form.topK = '0'
    form.maxOutputTokens = 'abc'
    form.frequencyPenalty = '-2.5'
    form.presencePenalty = '2.1'
    form.seed = '-1'
    form.stopSequences = ['', 'x'.repeat(65)]
    form.responseFormatType = 2
    form.jsonSchemaDescriptor = '{not json'
    expect(Object.keys(validateAgentStep(form, AGENT_FORM_STEP.Basic)).sort()).toEqual(
      ['description', 'frequencyPenalty', 'instructions', 'jsonSchemaDescriptor', 'maxOutputTokens', 'name', 'presencePenalty', 'seed', 'stopSequences', 'temperature', 'topK', 'topP'].sort(),
    )

    // 全量 = 各步合并
    const merged = { ...validateAgentStep(form, AGENT_FORM_STEP.Basic), ...validateAgentStep(form, AGENT_FORM_STEP.Tools) }
    expect(validateAgentForm(form)).toEqual(merged)
  })

  it('滑块 ↔ 表单值：空 / 非数字 / 越界不产生滑块位置；拖动得到的值按步进取整到一位小数', () => {
    expect(toSliderValue('', 'temperature')).toBeNull()
    expect(toSliderValue(null, 'temperature')).toBeNull()
    expect(toSliderValue('abc', 'temperature')).toBeNull()
    expect(toSliderValue('3', 'temperature')).toBeNull()
    expect(toSliderValue('2', 'temperature')).toBe(2)
    expect(toSliderValue(0.37, 'topP')).toBe(0.37)
    expect(toSliderValue('-2', 'presencePenalty')).toBe(-2)
    expect(toSliderValue('1.01', 'topP')).toBeNull()

    expect(fromSliderValue(0.30000000000000004)).toBe('0.3')
    expect(fromSliderValue(1)).toBe('1')
    expect(fromSliderValue(-1.5)).toBe('-1.5')
    // 两个方向互逆：拖动得到的字符串回到滑块位置不变
    expect(toSliderValue(fromSliderValue(0.7), 'topP')).toBe(0.7)
  })
})
