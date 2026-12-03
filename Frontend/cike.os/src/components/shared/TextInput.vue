<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { Input } from '@/components/ui/input'

const props = defineProps<{
  class?: HTMLAttributes['class']
  type?: string
  placeholder?: string
  disabled?: boolean
}>()

const model = defineModel<string>({ default: '' })
</script>

<template>
  <Input
    :model-value="model"
    :class="props.class"
    :type="props.type"
    :placeholder="props.placeholder"
    :disabled="props.disabled"
    @update:model-value="model = String($event)"
  />
</template>
