<script setup lang="ts">
import type { ConversationItemDto, ConversationMessageItemDto, ModelProviderItemDto, AgentItemDto } from '@/api'
import {
  deleteApiV1ConversationsById,
  getApiV1AgentsPagedList,
  getApiV1ConversationsByIdMessages,
  getApiV1ConversationsPagedList,
  getApiV1ModelProvidersList,
  putApiV1ConversationsById,
} from '@/api'
import { Bot, Ellipsis, Pencil, Trash } from '@lucide/vue'
import { toast } from 'vue-sonner'
import { useRoute, useRouter } from 'vue-router'
import { computed, onMounted, ref, watch } from 'vue'
import AgentPickerCards from '@/components/conversations/AgentPickerCards.vue'
import ChatComposer from '@/components/conversations/ChatComposer.vue'
import ConversationList from '@/components/conversations/ConversationList.vue'
import MessageList from '@/components/conversations/MessageList.vue'
import RenameDialog from '@/components/conversations/RenameDialog.vue'
import DeleteConfirmDialog from '@/components/shared/DeleteConfirmDialog.vue'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import {
  applyRunEvent,
  buildSendBody,
  createLiveTurn,
  loadModelChoice,
  pickDefaultModel,
  saveModelChoice,
  type EffortValue,
  type LiveTurn,
  type ModelChoice,
} from '@/lib/conversation'
import { streamConversation } from '@/lib/conversation-stream'
import { getErrorMessage } from '@/lib/errors'

/**
 * 对话页：左侧会话列表 + 右侧聊天区。
 * `/conversations?agentId=` 是新建态（Agent 在输入框上方卡片里选、发首条消息才真正创建会话），`/conversations/:id` 是已有会话。
 * 三条 SSE 走手写客户端；首条 started 到达后地址栏替换为 /{id}；生成中发送键变停止，必须停止才能再发。
 */
const route = useRoute()
const router = useRouter()

const PAGE_SIZE = 30

const list = ref<ConversationItemDto[]>([])
const listLoading = ref(false)
const listPage = ref(1)
const listTotal = ref(0)

const turns = ref<ConversationMessageItemDto[]>([])
const historyLoading = ref(false)
const hasMore = ref(false)

const agents = ref<AgentItemDto[]>([])
const providers = ref<ModelProviderItemDto[]>([])
const selectedAgentId = ref<string | null>(null)
const model = ref<ModelChoice | null>(null)
const effort = ref<EffortValue | undefined>(undefined)

const live = ref<LiveTurn | null>(null)
const streaming = computed(() => live.value?.status === 'streaming')
let controller: AbortController | null = null

const conversationId = computed<string | null>(() => (typeof route.params.id === 'string' ? route.params.id : null))
const isNew = computed(() => conversationId.value === null)
const current = computed(() => list.value.find(x => x.id === conversationId.value) ?? null)

const canSend = computed(() => (isNew.value ? Boolean(selectedAgentId.value) : current.value !== null && current.value.agentName !== 'Agent 已删除') && Boolean(model.value))

// ── 列表 ──
async function loadList(reset = false) {
  listLoading.value = true
  try {
    const result = await getApiV1ConversationsPagedList({
      query: { Page: reset ? 1 : listPage.value, PageSize: PAGE_SIZE, Sorting: 'UpdatedAt desc' },
    })
    if (result.error) {
      toast.error(getErrorMessage(result))
      return
    }
    const items = result.data?.items ?? []
    list.value = reset ? items : [...list.value, ...items]
    listTotal.value = Number(result.data?.total ?? 0)
    hasMore.value = list.value.length < listTotal.value
  } finally {
    listLoading.value = false
  }
}

function onLoadMore() {
  if (!hasMore.value || listLoading.value) return
  listPage.value += 1
  void loadList()
}

// ── 历史 ──
async function loadHistory(id: string, before?: string) {
  historyLoading.value = true
  try {
    const result = await getApiV1ConversationsByIdMessages({ query: { before, pageSize: 20 }, path: { id } })
    if (result.error) {
      if (result.response?.status !== 404) toast.error(getErrorMessage(result))
      if (!before) {
        turns.value = []
        hasMore.value = false
      }
      return
    }
    const items = result.data ?? []
    hasMore.value = items.length >= 20
    turns.value = before ? [...items, ...turns.value] : items
  } finally {
    historyLoading.value = false
  }
}

function loadEarlier() {
  const first = turns.value[0]
  if (!first) return
  void loadHistory(conversationId.value!, first.sequence)
}

// ── 发送 / 停止 / 重新生成 ──
async function run(url: string, body: unknown) {
  live.value = createLiveTurn()
  controller = new AbortController()
  try {
    await streamConversation(url, body, frame => {
      live.value = applyRunEvent(live.value!, frame)
      if (frame.event === 'started') {
        const payload = JSON.parse(frame.data) as { conversationId?: string }
        if (payload.conversationId && isNew.value) router.replace(`/conversations/${payload.conversationId}`)
      }
    }, controller.signal)
  } catch (error) {
    const message = error instanceof Error ? error.message : '请求失败，请稍后重试。'
    live.value = { ...(live.value ?? createLiveTurn()), status: controller.signal.aborted ? 'cancelled' : 'failed', error: controller.signal.aborted ? undefined : message }
    if (!controller.signal.aborted) toast.error(message)
  } finally {
    controller = null
  }
}

function onSend(payload: { text: string; fileIds: string[] }) {
  if (!model.value || streaming.value) return
  const base = buildSendBody({ text: payload.text, fileIds: payload.fileIds, modelProviderId: model.value.providerId, modelName: model.value.modelName, effort: effort.value })
  if (isNew.value) {
    if (!selectedAgentId.value) return
    void run('/api/v1/Conversations', { ...base, agentId: selectedAgentId.value })
    return
  }
  void run(`/api/v1/Conversations/${conversationId.value}/Messages`, base)
}

function onStop() {
  controller?.abort()
}

function onRegenerate(turn: ConversationMessageItemDto) {
  if (streaming.value) return
  // 重新生成复用轮次：界面上先移除该轮，流式结束后由历史接口带回完整内容
  turns.value = turns.value.filter(x => x.id !== turn.id)
  void run(`/api/v1/Conversations/${conversationId.value}/Messages/${turn.id}/Regenerate`, null)
}

// 流结束（完成 / 失败 / 停止）：用历史接口对齐最终落库内容并刷新列表标题 / 时间
watch(streaming, async (now, before) => {
  if (now || !before) return
  const id = conversationId.value
  if (id) await loadHistory(id)
  await loadList(true)
  live.value = null
})

// ── 模型选择 ──
function onProviderChange(providerId: string) {
  const provider = providers.value.find(x => x.id === providerId)
  model.value = { providerId, modelName: provider?.modelNames?.[0] ?? '' }
  saveModelChoice(model.value)
}

function onModelNameChange(modelName: string) {
  if (!model.value) return
  model.value = { ...model.value, modelName }
  saveModelChoice(model.value)
}

// ── 重命名 / 删除 ──
const renaming = ref<ConversationItemDto | null>(null)
const renameBusy = ref(false)
const deleting = ref<ConversationItemDto | null>(null)
const deleteBusy = ref(false)

async function onRename(title: string) {
  const target = renaming.value
  if (!target?.id) return
  renameBusy.value = true
  try {
    const result = await putApiV1ConversationsById({ path: { id: target.id }, body: { title } })
    if (result.error) {
      toast.error(getErrorMessage(result))
      return
    }
    toast.success('已重命名')
    renaming.value = null
    await loadList(true)
  } finally {
    renameBusy.value = false
  }
}

async function onDelete() {
  const target = deleting.value
  if (!target?.id || deleteBusy.value) return
  deleteBusy.value = true
  try {
    const result = await deleteApiV1ConversationsById({ path: { id: target.id } })
    if (result.error) {
      toast.error(getErrorMessage(result))
      return
    }
    toast.success('会话已删除')
    deleting.value = null
    if (conversationId.value === target.id) router.replace('/conversations')
    await loadList(true)
  } finally {
    deleteBusy.value = false
  }
}

// ── 路由 ──
watch(
  () => route.fullPath,
  async () => {
    if (isNew.value) {
      turns.value = []
      hasMore.value = false
      selectedAgentId.value = typeof route.query.agentId === 'string' ? route.query.agentId : null
      return
    }
    await loadHistory(conversationId.value!)
  },
  { immediate: true },
)

onMounted(async () => {
  await loadList(true)
  const [agentsResult, providersResult] = await Promise.all([
    getApiV1AgentsPagedList({ query: { Page: 1, PageSize: 100, Sorting: 'Name asc' } }),
    getApiV1ModelProvidersList(),
  ])
  if (agentsResult.data?.items) agents.value = agentsResult.data.items
  if (providersResult.data) providers.value = providersResult.data

  // 模型：localStorage 记住的 → 第一个提供方的第一个模型
  const saved = loadModelChoice()
  const savedStillExists = saved && providers.value.some(x => x.id === saved.providerId && x.modelNames?.includes(saved.modelName))
  model.value = savedStillExists ? saved : pickDefaultModel(providers.value)
  if (route.query.agentId && !agents.value.some(x => x.id === route.query.agentId)) {
    // 预选的 Agent 已不存在：回到纯空态
    await router.replace('/conversations')
  }
})
</script>

<template>
  <div class="bg-background flex h-full min-h-0 overflow-hidden">
    <ConversationList
      :items="list"
      :active-id="conversationId"
      :loading="listLoading"
      :composing-new="isNew"
      @create="router.push('/conversations')"
      @select="router.push(`/conversations/${$event.id}`)"
      @rename="renaming = $event"
      @remove="deleting = $event"
      @load-more="onLoadMore"
    />

    <div class="flex min-w-0 flex-1 flex-col">
      <!-- 头部：会话标题 + Agent 徽标（锁定）+ ⋯ -->
      <header v-if="!isNew" class="flex h-12 items-center gap-2 border-b px-4">
        <span class="truncate text-sm font-medium">{{ current?.title || '新对话' }}</span>
        <Badge variant="secondary" class="gap-1"><Bot class="size-3" />{{ current?.agentName || '…' }}</Badge>
        <DropdownMenu v-if="current">
          <DropdownMenuTrigger as-child>
            <Button variant="ghost" size="icon" class="ml-auto size-7"><Ellipsis /></Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end">
            <DropdownMenuItem @click="renaming = current"><Pencil />重命名</DropdownMenuItem>
            <DropdownMenuItem class="text-destructive" @click="deleting = current"><Trash />删除</DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>
      </header>

      <MessageList
        v-if="!isNew"
        :turns="turns"
        :live="live"
        :loading="historyLoading"
        :has-more="hasMore"
        @load-more="loadEarlier"
        @regenerate="onRegenerate"
      />

      <!-- 空态：问候 + Agent 卡片（选了才能发） -->
      <div v-else class="flex flex-1 flex-col items-center justify-center gap-5 px-6">
        <p class="text-2xl font-semibold">开始新对话</p>
        <p class="text-muted-foreground text-sm">选一个 Agent 开始；首条消息发出时才会创建会话</p>
        <AgentPickerCards v-if="isNew" v-model="selectedAgentId" :agents="agents" class="justify-center" />
      </div>

      <div class="px-6 pb-4">
        <div class="mx-auto w-full max-w-3xl">
          <ChatComposer
            :providers="providers"
            :provider-id="model?.providerId ?? null"
            :model-name="model?.modelName ?? null"
            :effort="effort"
            :streaming="streaming"
            :disabled="!canSend"
            @send="onSend"
            @stop="onStop"
            @update:provider-id="onProviderChange"
            @update:model-name="onModelNameChange"
            @update:effort="effort = $event"
          />
        </div>
      </div>
    </div>

    <RenameDialog :open="renaming !== null" :title="renaming?.title ?? ''" :loading="renameBusy" @update:open="renaming = null" @confirm="onRename" />
    <DeleteConfirmDialog
      :open="deleting !== null"
      title="删除会话"
      :description="`确定删除会话「${deleting?.title ?? ''}」？其消息、附件将一并删除。`"
      :loading="deleteBusy"
      @update:open="deleting = null"
      @confirm="onDelete"
    />
  </div>
</template>
