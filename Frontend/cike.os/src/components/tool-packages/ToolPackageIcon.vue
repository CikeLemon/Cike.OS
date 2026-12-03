<script setup lang="ts">
import { packageIcon } from '@/lib/package-icons'

const props = defineProps<{
  name?: string | null
  class?: string
}>()
</script>

<template>
  <component :is="packageIcon(props.name)" :class="props.class" />
</template>
