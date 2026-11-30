<script setup lang="ts">
import { getApiV1ConversationsFilesByFileId, type ConversationMessageItemDto } from '@/api'
import { FileText, RefreshCw } from '@lucide/vue'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogTitle } from '@/components/ui/dialog'
import { Skeleton } from '@/components/ui/skeleton'
import { toHistoryTurnView, turnStatusLabel, type FileCard, type LiveTurn } from '@/lib/conversation'
import { computed, nextTick, ref, watch } from 'vue'
import MarkdownText from './MarkdownText.vue'
import ToolRows from './ToolRows.vue'

/**
 * 消息区：历史轮次（按序号升序）+ 正在流式接收的轮次。用户消息右侧气泡（文本 + 附件卡片），助手消息左侧无气泡；
 * 思考 / 工具调用是可折叠的单行；底部模型名小字；状态徽标（失败 / 已停止 / 已中断）；悬停最后一轮助手消息出现「重新生成」。
 * 滚到顶部触发加载更早的轮次。
 */
const props = defineProps<{
  turns: ConversationMessageItemDto[]
  live: LiveTurn | null
  loading: boolean
  /** 历史里最上面还有更早的轮次 */
  hasMore: boolean
}>()
const emit = defineEmits<{ 'load-more': []; regenerate: [turn: ConversationMessageItemDto] }>()

const TURN_COMPLETED = 2
const TURN_IN_PROGRESS = 1
const TURN_FAILED = 3

const container = ref<HTMLElement | null>(null)
const views = computed(() => props.turns.map(toHistoryTurnView))
const lastTurnId = computed(() => props.turns.at(-1)?.id ?? null)

// 新轮次 / 流式增量时滚到底部
watch(
  () => [props.turns.length, props.live?.text, props.live?.reasoning, props.live?.toolCalls.length],
  async () => {
    await nextTick()
    container.value?.scrollTo({ top: container.value.scrollHeight })
  },
  { immediate: true },
)

function onScroll() {
  const element = container.value
  if (element && element.scrollTop <= 40 && props.hasMore && !props.loading) emit('load-more')
}

/** 附件展示：经生成 client 以 blob 拉取后 objectURL（不依赖直链认证）；图片点开大图，其他类型点卡片下载 */
const imageUrls = ref<Record<string, string>>({})
const preview = ref<{ url: string; name: string } | null>(null)

function isImage(file: FileCard) {
  return file.mimeType.startsWith('image/')
}

async function fetchBlob(file: FileCard) {
  const result = await getApiV1ConversationsFilesByFileId({ path: { fileId: file.fileId }, parseAs: 'blob' })
  return result.data ? (result.data as Blob) : null
}

async function ensureUrl(file: FileCard) {
  if (imageUrls.value[file.fileId]) return
  const blob = await fetchBlob(file)
  if (blob) imageUrls.value = { ...imageUrls.value, [file.fileId]: URL.createObjectURL(blob) }
}

async function onFileClick(file: FileCard) {
  const blob = await fetchBlob(file)
  if (!blob) return
  const url = URL.createObjectURL(blob)
  if (isImage(file)) {
    preview.value = { url, name: file.name }
    return
  }
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = file.name
  anchor.click()
  URL.revokeObjectURL(url)
}

watch(
  () => views.value.flatMap(x => x.files).filter(isImage),
  images => images.forEach(ensureUrl),
  { immediate: true },
)
</script>

<template>
  <div ref="container" class="flex-1 overflow-y-auto px-6 py-4" @scroll="onScroll">
    <div v-if="loading" class="mx-auto flex w-full max-w-3xl flex-col gap-3">
      <Skeleton v-for="i in 3" :key="i" class="h-16 rounded-lg" />
    </div>

    <div v-else class="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <button v-if="hasMore" type="button" class="text-muted-foreground mx-auto text-xs hover:text-foreground" @click="emit('load-more')">⋯ 加载更早</button>

      <div v-for="view in views" :key="view.id" class="group flex flex-col gap-3">
        <div v-if="view.userText" class="flex justify-end">
          <div class="bg-muted max-w-[80%] rounded-2xl px-4 py-2 text-sm whitespace-pre-wrap">{{ view.userText }}</div>
        </div>
        <div v-if="view.files.length" class="flex justify-end">
          <div class="flex max-w-[80%] flex-wrap justify-end gap-2">
            <button v-for="file in view.files" :key="file.fileId" type="button" class="rounded-md border px-2 py-1 text-xs" @click="onFileClick(file)">
              <img v-if="isImage(file) && imageUrls[file.fileId]" :src="imageUrls[file.fileId]" class="mb-1 size-20 rounded object-cover" alt="" />
              <span v-else class="text-muted-foreground flex items-center gap-1"><FileText class="size-3.5" />{{ file.mimeType }}</span>
              <span class="block max-w-40 truncate">{{ file.name }}</span>
            </button>
          </div>
        </div>

        <div v-if="view.reasoning || view.toolCalls.length || view.assistantText || view.status !== TURN_COMPLETED" class="flex flex-col gap-2">
          <ToolRows :reasoning="view.reasoning" :tool-calls="view.toolCalls" />
          <MarkdownText v-if="view.assistantText" :source="view.assistantText" />
          <p v-if="view.status === TURN_FAILED" class="text-destructive rounded-md border border-destructive/40 bg-destructive/5 px-3 py-2 text-sm">{{ turnStatusLabel(view.status, false, view.error) }}</p>
          <Badge v-else-if="turnStatusLabel(view.status, false)" variant="outline" class="w-fit">{{ turnStatusLabel(view.status, false) }}</Badge>
          <div v-if="view.assistantText || view.status !== TURN_COMPLETED" class="text-muted-foreground flex items-center gap-2 text-xs">
            <span>{{ view.modelName }}</span>
            <Button
              v-if="view.id === lastTurnId && view.status !== TURN_IN_PROGRESS && !live"
              variant="ghost"
              size="sm"
              class="h-6 gap-1 px-1 text-xs opacity-0 group-hover:opacity-100"
              @click="emit('regenerate', turns.find(x => x.id === view.id)!)"
            >
              <RefreshCw class="size-3" />
              重新生成
            </Button>
          </div>
        </div>
      </div>

      <div v-if="live" class="flex flex-col gap-2">
        <p v-for="notice in live.notices" :key="notice" class="text-muted-foreground text-xs">{{ notice }}</p>
        <ToolRows :reasoning="live.reasoning" :tool-calls="live.toolCalls" :streaming="live.status === 'streaming'" />
        <MarkdownText v-if="live.text" :source="live.text" />
        <p v-else-if="live.status === 'streaming'" class="text-muted-foreground text-sm">正在思考…</p>
        <p v-if="live.status === 'failed'" class="text-destructive rounded-md border border-destructive/40 bg-destructive/5 px-3 py-2 text-sm">失败：{{ live.error }}</p>
        <Badge v-else-if="live.status === 'cancelled'" variant="outline" class="w-fit">已停止</Badge>
      </div>
    </div>

    <Dialog :open="preview !== null" @update:open="preview = null">
      <DialogContent class="max-w-4xl">
        <DialogTitle class="sr-only">{{ preview?.name }}</DialogTitle>
        <img v-if="preview" :src="preview.url" :alt="preview.name" class="max-h-[80vh] w-full rounded object-contain" />
      </DialogContent>
    </Dialog>
  </div>
</template>
