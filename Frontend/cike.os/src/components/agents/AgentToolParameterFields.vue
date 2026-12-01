<script setup lang="ts">
import type { ToolParameterDefinition } from '@/api'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

/** 按工具的参数定义生成的配置字段：Name 标签、Description 提示、Required 星号、Sensitive 密码框。值以「参数 code → 值」字典整体 v-model */
const props = defineProps<{
  parameters: Array<ToolParameterDefinition> | null | undefined
  values: Record<string, string>
  /** 嵌在表单里时用于关联 label 与输入框 */
  idPrefix: string
  disabled?: boolean
}>()

const emit = defineEmits<{
  'update:values': [value: Record<string, string>]
}>()

/** 不改 props 里的字典：发一个新字典出去，由父组件写回状态 */
function onInput(code: string, value: string | number) {
  emit('update:values', { ...props.values, [code]: String(value) })
}
</script>

<template>
  <div class="grid gap-2">
    <div v-for="parameter in parameters ?? []" :key="parameter.code ?? ''" class="grid gap-1">
      <Label :for="`${idPrefix}-${parameter.code}`" class="text-xs font-normal">
        {{ parameter.name || parameter.code }}
        <span v-if="parameter.required" class="text-destructive">*</span>
      </Label>
      <Input
        :id="`${idPrefix}-${parameter.code}`"
        :model-value="values[parameter.code ?? ''] ?? ''"
        :type="parameter.sensitive ? 'password' : 'text'"
        :autocomplete="parameter.sensitive ? 'new-password' : 'off'"
        :disabled="disabled"
        class="h-8 text-sm"
        @update:model-value="onInput(parameter.code ?? '', $event)"
      />
      <p v-if="parameter.description" class="text-muted-foreground text-xs">{{ parameter.description }}</p>
    </div>
  </div>
</template>
