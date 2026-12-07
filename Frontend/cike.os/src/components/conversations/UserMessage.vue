<script setup lang="ts">
import { computed } from 'vue'
import { Copy } from '@lucide/vue'
import { Button } from '@/components/ui/button'
import { filesOf, textOf, userContents, type ChatMessage } from '@/lib/conversation'
import MessageFiles from './MessageFiles.vue'

const props = defineProps<{
  /** 一条助手消息。它同时包含用户这一轮的输入，这里只显示用户发出去的内容。 */
  message: ChatMessage
}>()

const emit = defineEmits<{
  (e: 'copy', text: string): void
}>()

const contents = computed(() => userContents(props.message))
const text = computed(() => textOf(contents.value))
const files = computed(() => filesOf(contents.value))
</script>

<template>
  <div class="group flex flex-col items-end gap-2">
    <MessageFiles :files="files" />

    <div
      v-if="text"
      class="bg-primary text-primary-foreground max-w-[85%] rounded-lg px-3.5 py-2.5 text-sm whitespace-pre-wrap break-words"
    >
      {{ text }}
    </div>

    <div v-if="text" class="flex items-center gap-1 opacity-0 transition-opacity group-hover:opacity-100">
      <Button variant="ghost" size="icon-xs" title="复制" @click="emit('copy', text)">
        <Copy />
        <span class="sr-only">复制</span>
      </Button>
    </div>
  </div>
</template>
