<script setup lang="ts">
import { X } from '@lucide/vue'
import { computed } from 'vue'
import { SLIDER_RANGES, SLIDER_STEP, fromSliderValue, toSliderValue, type SliderField } from '@/components/agents/agent-form'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Slider } from '@/components/ui/slider'

const props = defineProps<{
  id: string
  label: string
  field: SliderField
  error?: string
}>()

/** 表单里该字段的值：空串 = 未设置 */
const model = defineModel<string>({ required: true })

const [min, max] = SLIDER_RANGES[props.field]
const rangeText = `${min} – ${max}`

const isUnset = computed(() => String(model.value ?? '').trim() === '')

/** 滑块位置：空 / 非数字 / 越界为 null → 滑块停在最小值、不跟随输入框，越界交给校验标红 */
const sliderValue = computed(() => toSliderValue(model.value, props.field))

function onSliderUpdate(value: number[] | undefined) {
  if (value && value.length > 0) model.value = fromSliderValue(value[0]!)
}

/** `Input type="number"` 的 v-model 会把值转成 number，这里统一回写成字符串，表单状态始终保持 string */
function onInput(value: string | number) {
  model.value = String(value)
}
</script>

<template>
  <div class="grid gap-2">
    <div class="flex items-center justify-between gap-2">
      <Label :for="id">{{ label }}</Label>
      <div class="relative">
        <Input :id :model-value="model" type="number" :step="SLIDER_STEP" :min="min" :max="max" :placeholder="rangeText" class="h-8 w-24 pr-7 text-right" :aria-invalid="Boolean(error)" @update:model-value="onInput" />
        <Button v-if="!isUnset" type="button" size="icon-xs" variant="ghost" :aria-label="`清除${label}`" class="absolute top-1/2 right-1 -translate-y-1/2" @click="model = ''">
          <X />
        </Button>
      </div>
    </div>
    <Slider :aria-label="label" :model-value="sliderValue === null ? [min] : [sliderValue]" :min="min" :max="max" :step="SLIDER_STEP" @update:model-value="onSliderUpdate" />
    <p v-if="error" class="text-destructive text-xs">{{ error }}</p>
    <p v-else class="text-muted-foreground text-xs">{{ isUnset ? '未设置' : rangeText }}</p>
  </div>
</template>
