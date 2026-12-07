<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ChevronRight, CircleCheck, CircleX, LoaderCircle } from '@lucide/vue'
import { Button } from '@/components/ui/button'
import { formatDuration, type ToolCallView } from '@/lib/conversation'

const props = defineProps<{
  call: ToolCallView
  /** 这次调用正在等用户决定：展开显示，并给出「同意 / 拒绝」。 */
  pending: boolean
  deciding: boolean
}>()

const emit = defineEmits<{
  (e: 'decide', approved: boolean): void
}>()

const open = ref(props.pending)

watch(
  () => props.pending,
  (value) => {
    open.value = value
  },
)

const status = computed(() => {
  if (props.pending) return { label: '等待你确认', icon: LoaderCircle, spinning: false }
  if (!props.call.hasResult) return { label: '执行中', icon: LoaderCircle, spinning: true }
  return { label: '已完成', icon: CircleCheck, spinning: false }
})

const durationText = computed(() => (props.call.hasResult ? formatDuration(props.call.duration) : ''))

const argumentsText = computed(() => JSON.stringify(props.call.arguments, null, 2))
const resultText = computed(() => {
  const result = props.call.result
  if (result === undefined || result === null) return ''
  return typeof result === 'string' ? result : JSON.stringify(result, null, 2)
})
</script>

<template>
  <div class="rounded-md border text-sm">
    <button
      type="button"
      class="flex w-full items-center gap-2 px-3 py-2 text-left"
      :aria-expanded="open"
      @click="open = !open"
    >
      <ChevronRight :class="['text-muted-foreground size-4 shrink-0 transition-transform', open && 'rotate-90']" />
      <span class="min-w-0 flex-1 truncate" :title="call.name">{{ call.name }}</span>
      <span class="text-muted-foreground flex shrink-0 items-center gap-1 text-xs">
        <component :is="status.icon" :class="['size-3.5', status.spinning && 'animate-spin']" />
        {{ status.label }}<template v-if="durationText"> · {{ durationText }}</template>
      </span>
    </button>

    <div v-if="open" class="grid gap-2 border-t px-3 py-2">
      <pre class="text-muted-foreground overflow-x-auto text-xs whitespace-pre-wrap">{{ argumentsText }}</pre>
      <pre v-if="call.hasResult" class="overflow-x-auto text-xs whitespace-pre-wrap">{{ resultText }}</pre>

      <div v-if="pending" class="flex items-center gap-2">
        <Button type="button" size="sm" :disabled="deciding" @click="emit('decide', true)">
          <CircleCheck />
          同意
        </Button>
        <Button type="button" variant="outline" size="sm" :disabled="deciding" @click="emit('decide', false)">
          <CircleX />
          拒绝
        </Button>
        <span class="text-muted-foreground text-xs">同意后才会执行这次调用</span>
      </div>
    </div>
  </div>
</template>
