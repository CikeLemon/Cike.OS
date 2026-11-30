<script setup lang="ts">
import { Brain, ChevronDown, Wrench } from '@lucide/vue'
import { Collapsible, CollapsibleContent, CollapsibleTrigger } from '@/components/ui/collapsible'
import type { ToolCallView } from '@/lib/conversation'

/** 思考 / 工具调用的折叠单行：「思考了 N 秒」「调用了 X · N 秒」，流式中默认展开，结束后默认折叠 */
defineProps<{
  reasoning: string
  toolCalls: ToolCallView[]
  streaming?: boolean
}>()

function durationLabel(ms?: number) {
  if (ms == null) return ''
  return ms < 1000 ? `${ms} ms` : `${(ms / 1000).toFixed(1)} 秒`
}
</script>

<template>
  <Collapsible v-if="reasoning" class="text-muted-foreground text-xs" :default-open="streaming">
    <CollapsibleTrigger class="hover:bg-accent flex w-full items-center gap-2 rounded-md px-2 py-1 text-left">
      <Brain class="size-3.5" />
      <span>思考了{{ streaming ? '…' : '一会儿' }}</span>
      <ChevronDown class="ml-auto size-3.5" />
    </CollapsibleTrigger>
    <CollapsibleContent>
      <p class="text-muted-foreground mt-1 border-l pl-3 text-xs whitespace-pre-wrap">{{ reasoning }}</p>
    </CollapsibleContent>
  </Collapsible>

  <Collapsible v-for="(call, index) in toolCalls" :key="call.callId || index" class="text-muted-foreground text-xs" :default-open="false">
    <CollapsibleTrigger class="hover:bg-accent flex w-full items-center gap-2 rounded-md px-2 py-1 text-left">
      <Wrench class="size-3.5" />
      <span>调用了 {{ call.name || '工具' }}<template v-if="call.durationMs != null"> · {{ durationLabel(call.durationMs) }}</template><template v-else-if="streaming"> · 进行中</template></span>
      <ChevronDown class="ml-auto size-3.5" />
    </CollapsibleTrigger>
    <CollapsibleContent>
      <pre class="bg-muted mt-1 overflow-x-auto rounded-md p-2 text-xs whitespace-pre-wrap">{{ call.arguments }}</pre>
    </CollapsibleContent>
  </Collapsible>
</template>
