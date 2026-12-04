<script setup lang="ts">
import { computed, ref } from 'vue'
import { Eye, EyeOff } from '@lucide/vue'
import type { ToolParameterDefinition } from '@/api'
import { Button } from '@/components/ui/button'
import FormField from '@/components/shared/FormField.vue'
import TextInput from '@/components/shared/TextInput.vue'
import type { ParameterValues } from '@/lib/user-tool'

const props = defineProps<{
  parameters?: ToolParameterDefinition[] | null
  errors?: Record<string, string>
}>()

const model = defineModel<ParameterValues>({ default: () => ({}) })

const revealed = ref<Record<string, boolean>>({})

/** 参数定义里的字段都是可空的，先规范成组件要的必填形状，模板里不再处理 null */
const fields = computed(() =>
  (props.parameters ?? []).map(parameter => ({
    code: parameter.code ?? '',
    label: parameter.required ? `${parameter.name ?? parameter.code ?? ''} *` : (parameter.name ?? parameter.code ?? ''),
    description: parameter.description ?? '',
    sensitive: parameter.sensitive === true,
  })),
)

function setValue(code: string, value: string) {
  model.value = { ...model.value, [code]: value }
}

function toggleRevealed(code: string) {
  revealed.value = { ...revealed.value, [code]: !revealed.value[code] }
}
</script>

<template>
  <div class="grid gap-4">
    <FormField
      v-for="field in fields"
      :key="field.code"
      :label="field.label"
      :error="errors?.[field.code]"
      :hint="field.description || undefined"
    >
      <div class="relative">
        <TextInput
          :model-value="model[field.code] ?? ''"
          :type="field.sensitive && !revealed[field.code] ? 'password' : 'text'"
          :class="field.sensitive ? 'pr-9' : undefined"
          @update:model-value="setValue(field.code, $event)"
        />
        <Button
          v-if="field.sensitive"
          variant="ghost"
          size="icon-sm"
          class="text-muted-foreground absolute top-1/2 right-1 -translate-y-1/2"
          type="button"
          @click="toggleRevealed(field.code)"
        >
          <EyeOff v-if="revealed[field.code]" />
          <Eye v-else />
          <span class="sr-only">显示明文</span>
        </Button>
      </div>
    </FormField>
  </div>
</template>
