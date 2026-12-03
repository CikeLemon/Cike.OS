<script setup lang="ts">
import { Label } from '@/components/ui/label'

defineProps<{
  label: string
  for?: string
  error?: string
  hint?: string
}>()
</script>

<template>
  <div class="grid gap-1.5">
    <Label :for="for">{{ label }}</Label>
    <slot />
    <p v-if="error" class="text-destructive text-xs">{{ error }}</p>
    <p v-else-if="hint" class="text-muted-foreground text-xs">{{ hint }}</p>
  </div>
</template>
