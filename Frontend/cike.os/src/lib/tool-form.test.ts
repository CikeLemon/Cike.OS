import { describe, expect, it } from 'vitest'
import { HTTP_TRANSPORT_MODE } from './http-transport-mode'
import { TOOL_TYPE } from './tool-type'
import { createEmptyToolForm, formToSetting, newParameterRow, textToArguments, toolDetailToForm, toolFormToUpdateDto, validateToolForm } from './tool-form'
import { dictionaryToRows, rowsToDictionary, type ToolValueRow } from './tool-value'

describe('validateToolForm', () => {
  it('技能未上传、参数编码重复、引用了不存在的参数都会报错', () => {
    const skill = createEmptyToolForm(TOOL_TYPE.Skill)
    skill.name = 'x'
    expect(validateToolForm(skill)).toEqual({ skill: '请先上传技能压缩包' })

    skill.skillDirectory = 'skills/0/p/s'
    skill.parameters = [newParameterRow(), newParameterRow()]
    skill.parameters[0].code = 'a'
    skill.parameters[0].name = 'A'
    skill.parameters[1].code = 'a'
    skill.parameters[1].name = 'B'
    expect(validateToolForm(skill)).toEqual({ parameters: '参数编码不能重复' })

    skill.parameters.pop()
    skill.httpHeaders = [{ key: 1, name: 'X', valueType: 2, value: 'missing' }]
    expect(validateToolForm(skill)).toEqual({ values: '引用参数的值必须选择一个已定义的参数编码' })
  })

  it('HTTP MCP 校验服务名与地址，STDIO MCP 校验服务名与命令', () => {
    const http = createEmptyToolForm(TOOL_TYPE.HttpMcp)
    http.name = 'x'
    expect(validateToolForm(http)).toEqual({ httpName: '请填写服务名', httpEndpoint: '请填写服务地址' })
    http.httpName = 'm'
    http.httpEndpoint = 'mcp.example.com'
    expect(validateToolForm(http)).toEqual({ httpEndpoint: '服务地址必须以 http:// 或 https:// 开头' })

    const stdio = createEmptyToolForm(TOOL_TYPE.StdioMcp)
    stdio.name = 'x'
    expect(validateToolForm(stdio)).toEqual({ stdioName: '请填写服务名', command: '请填写命令' })
  })
})

describe('toolFormToUpdateDto', () => {
  it('只带可变字段，设置按类型生成', () => {
    const http = createEmptyToolForm(TOOL_TYPE.HttpMcp)
    http.code = 'search'
    http.name = '搜索'
    http.httpName = 'm'
    http.httpEndpoint = 'https://example.com'
    http.requiresApproval = true
    http.httpHeaders = [
      { key: 1, name: 'X-Token', valueType: 1, value: 'abc' },
      { key: 2, name: 'X-Region', valueType: 2, value: 'region' },
      { key: 3, name: '', valueType: 1, value: 'ignored' },
    ]

    expect(toolFormToUpdateDto(http)).toEqual({
      type: TOOL_TYPE.HttpMcp,
      name: '搜索',
      description: '',
      requiresApproval: true,
      parameters: [],
      setting: {
        type: TOOL_TYPE.HttpMcp,
        name: 'm',
        endpoint: 'https://example.com',
        transportMode: HTTP_TRANSPORT_MODE.AutoDetect,
        credentialKey: null,
        additionalHeaders: {
          'X-Token': { type: 1, value: 'abc' },
          'X-Region': { type: 2, value: 'region' },
        },
      },
    })
  })

  it('STDIO MCP 的参数一行一个', () => {
    const stdio = createEmptyToolForm(TOOL_TYPE.StdioMcp)
    stdio.argumentsText = ' -y \n\n server '

    expect(textToArguments(stdio.argumentsText)).toEqual(['-y', 'server'])
    expect(formToSetting(stdio)).toMatchObject({ type: TOOL_TYPE.StdioMcp, arguments: ['-y', 'server'], environmentVariables: null })
  })
})

describe('toolValue 行与字典互转', () => {
  it('字典转行保留类型，行转字典丢弃空键', () => {
    const rows = dictionaryToRows({ B: { type: 2, value: 'p' }, A: { type: 1, value: 'v' } })

    expect(rows.map((row: ToolValueRow) => [row.name, row.valueType, row.value])).toEqual([
      ['A', 1, 'v'],
      ['B', 2, 'p'],
    ])
    expect(rowsToDictionary([...rows, { key: 99, name: '', valueType: 1, value: '' }])).toEqual({
      A: { type: 1, value: 'v' },
      B: { type: 2, value: 'p' },
    })
    expect(rowsToDictionary([])).toBeUndefined()
  })

  it('详情回填时按设置类型落到对应字段', () => {
    const stdio = toolDetailToForm({
      id: '1',
      type: TOOL_TYPE.StdioMcp,
      code: 'fs',
      name: '文件',
      setting: { type: TOOL_TYPE.StdioMcp, name: 'fs', command: 'npx', arguments: ['-y'], environmentVariables: { ROOT: { type: 1, value: '/tmp' } } },
    })

    expect(stdio).toMatchObject({
      code: 'fs',
      name: '文件',
      skillDirectory: '',
      stdioName: 'fs',
      command: 'npx',
      argumentsText: '-y',
      environmentVariables: [{ name: 'ROOT', valueType: 1, value: '/tmp' }],
    })
  })
})
