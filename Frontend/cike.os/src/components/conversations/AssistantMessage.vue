<script setup lang="ts">
import { computed } from 'vue'
import { Copy, LoaderCircle, RefreshCw } from '@lucide/vue'
import { Button } from '@/components/ui/button'
import {
  MESSAGE_STATUS,
  assistantEvents,
  elapsedOf,
  formatDuration,
  pendingApprovalCalls,
  textOf,
  toolCallsOf,
  type ChatMessage,
} from '@/lib/conversation'
import ToolCallItem from './ToolCallItem.vue'

const props = defineProps<{
  /** 一条助手消息。它同时包含用户这一轮的输入，这里只显示助手这一侧的内容。 */
  message: ChatMessage
  /** 是这条消息的最后一次处理结果，且已经结束：这时才允许重新生成。 */
  canRegenerate: boolean
  /** 正在提交决定的工具调用 Id。 */
  decidingCallId: string | null
}>()

const emit = defineEmits<{
  (e: 'copy', text: string): void
  (e: 'regenerate'): void
  (e: 'decide', callId: string, approved: boolean): void
}>()

// 一条消息里第一个事件是用户的输入，其余才是助手的回复与工具调用
const events = computed(() => assistantEvents(props.message))
const text = computed(() => textOf(events.value.flatMap(event => event.contents ?? [])))
const toolCalls = computed(() => toolCallsOf(events.value))
const elapsed = computed(() => (props.message.status === MESSAGE_STATUS.Completed ? formatDuration(elapsedOf(events.value)) : ''))
const pendingIds = computed(() => new Set(pendingApprovalCalls(props.message).map(call => call.callId)))

const isBusy = computed(() => props.message.status === MESSAGE_STATUS.InProgress)
// 模型还没有给出任何文字或工具调用：显示「思考中」
const isThinking = computed(() => isBusy.value && !text.value && !props.message.streaming && toolCalls.value.length === 0)
</script>

<template>
  <div class="group flex flex-col gap-2">
    <div v-if="text || message.streaming" class="max-w-[85%] text-sm whitespace-pre-wrap break-words">
      {{ text }}{{ message.streaming }}<span v-if="message.streaming" class="ml-0.5 inline-block h-4 w-px animate-pulse bg-current align-text-bottom" />
    </div>

    <div v-if="isThinking" class="text-muted-foreground flex items-center gap-2 text-sm">
      <LoaderCircle class="size-3.5 animate-spin" />
      思考中…
    </div>

    <div v-if="toolCalls.length > 0" class="grid max-w-[85%] gap-1.5">
      <ToolCallItem
        v-for="call in toolCalls"
        :key="call.callId"
        :call="call"
        :pending="pendingIds.has(call.callId)"
        :deciding="decidingCallId === call.callId"
        @decide="emit('decide', call.callId, $event)"
      />
    </div>

    <p v-if="message.status === MESSAGE_STATUS.WaitingApproval" class="text-muted-foreground text-xs">
      助手想调用上面的工具，需要你确认后才会继续。
    </p>
    <p v-else-if="message.status === MESSAGE_STATUS.Failed" class="text-destructive text-xs">
      这次回复失败了{{ message.errorMessage ? `：${message.errorMessage}` : '。' }}
    </p>
    <p v-else-if="message.status === MESSAGE_STATUS.Cancelled" class="text-muted-foreground text-xs">已停止生成。</p>
    <p v-else-if="elapsed" class="text-muted-foreground text-xs">耗时 {{ elapsed }}</p>

    <!-- 失败或已停止的回复没有文字可复制，但可以重新生成 -->
    <div v-if="(message.status === MESSAGE_STATUS.Completed && text) || canRegenerate" class="flex items-center gap-1 opacity-0 transition-opacity group-hover:opacity-100">
      <Button v-if="message.status === MESSAGE_STATUS.Completed && text" variant="ghost" size="icon-xs" title="复制" @click="emit('copy', text)">
        <Copy />
        <span class="sr-only">复制</span>
      </Button>
      <Button v-if="canRegenerate" variant="ghost" size="icon-xs" title="重新生成" @click="emit('regenerate')">
        <RefreshCw />
        <span class="sr-only">重新生成</span>
      </Button>
    </div>
  </div>
</template>
