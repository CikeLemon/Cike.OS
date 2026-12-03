import type { CreateToolPackageDto, ToolPackageDetailDto, UpdateToolPackageDto } from '@/api'

export interface ToolPackageForm {
  code: string
  name: string
  description: string
  icon: string
}

export function createEmptyPackageForm(): ToolPackageForm {
  return { code: '', name: '', description: '', icon: '' }
}

export function packageDetailToForm(detail: ToolPackageDetailDto): ToolPackageForm {
  return {
    code: detail.code ?? '',
    name: detail.name ?? '',
    description: detail.description ?? '',
    icon: detail.icon ?? '',
  }
}

export function validatePackageForm(form: ToolPackageForm, codeEditable: boolean): Record<string, string> {
  const errors: Record<string, string> = {}
  if (codeEditable && !form.code) errors.code = '请填写编码'
  if (codeEditable && form.code.includes('..')) errors.code = '编码不能包含 ..'
  if (!form.name) errors.name = '请填写名称'
  return errors
}

export function packageFormToCreateDto(form: ToolPackageForm): CreateToolPackageDto {
  return { code: form.code, name: form.name, description: form.description, icon: form.icon }
}

export function packageFormToUpdateDto(form: ToolPackageForm): UpdateToolPackageDto {
  return { name: form.name, description: form.description, icon: form.icon }
}
