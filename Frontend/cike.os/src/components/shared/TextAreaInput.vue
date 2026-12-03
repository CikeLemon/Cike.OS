<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { Textarea } from '@/components/ui/textarea'

const props = defineProps<{
  class?: HTMLAttributes['class']
  placeholder?: string
  disabled?: boolean
}>()

const model = defineModel<string>({ default: '' })
</script>

<template>
  <Textarea
    :model-value="model"
    :class="props.class"
    :placeholder="props.placeholder"
    :disabled="props.disabled"
    @update:model-value="model = String($event)"
  />
</template>
