<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { Plus } from '@lucide/vue'
import { toast } from 'vue-sonner'
import type { ConversationDetailDto, ConversationItemDto, ModelOptionItemDto, SendMessageDto } from '@/api'
import {
  deleteApiV1ConversationsById,
  getApiV1ConversationsById,
  getApiV1ConversationsPagedList,
  getApiV1ModelProvidersModelOptionList,
  postApiV1ConversationMessagesByIdCancel,
  postApiV1ConversationMessagesByIdDecideToolCall,
  postApiV1Conversations,
  postApiV1ConversationsByIdSendMessage,
  putApiV1ConversationsById,
} from '@/api'
import { Button } from '@/components/ui/button'
import DeleteConfirmDialog from '@/components/shared/DeleteConfirmDialog.vue'
import { useConversationStream } from '@/composables/useConversationStream'
import {
  MESSAGE_STATUS,
  applyStreamMessage,
  chatMessageFromDto,
  composerToSendDto,
  hasAssistantPart,
  hasUserPart,
  isMessageBusy,
  userContents,
  type ChatMessage,
  type ComposerFile,
} from '@/lib/conversation'
import { getErrorMessage } from '@/lib/errors'
import AssistantMessage from '@/components/conversations/AssistantMessage.vue'
import ChatComposer from '@/components/conversations/ChatComposer.vue'
import ConversationList from '@/components/conversations/ConversationList.vue'
import ConversationRenameDialog from '@/components/conversations/ConversationRenameDialog.vue'
import UserMessage from '@/components/conversations/UserMessage.vue'

const PAGE_SIZE = 50

const route = useRoute()
const router = useRouter()
const stream = useConversationStream()

const conversations = ref<ConversationItemDto[]>([])
const conversation = ref<ConversationDetailDto | null>(null)
const messages = ref<ChatMessage[]>([])
const loading = ref(false)
const sending = ref(false)
const models = ref<ModelOptionItemDto[]>([])
const model = ref<ModelOptionItemDto | null>(null)
const decidingCallId = ref<string | null>(null)
const scroller = ref<HTMLElement | null>(null)

const renameOpen = ref(false)
const renameTarget = ref<ConversationItemDto | null>(null)
const renameSaving = ref(false)
const deleteOpen = ref(false)
const deleteTarget = ref<ConversationItemDto | null>(null)
const deleteLoading = ref(false)

// 页面加载后已经跟进过推送的消息：避免连接结束后反复重新订阅
const followed = new Set<string>()

const conversationId = computed(() => (typeof route.params.id === 'string' ? route.params.id : null))
const busy = computed(() => messages.value.some(isMessageBusy))

onMounted(() => {
  loadConversations()
  loadModels()
})

async function loadConversations() {
  const { data, error } = await getApiV1ConversationsPagedList({
    query: { Page: 1, PageSize: PAGE_SIZE, Sorting: 'UpdatedAt desc' },
  })
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }

  conversations.value = data?.items ?? []
}

async function loadModels() {
  const { data, error } = await getApiV1ModelProvidersModelOptionList()
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }

  models.value = data ?? []
}

async function loadConversation(id: string) {
  stream.stop()
  loading.value = true
  const { data, error } = await getApiV1ConversationsById({ path: { id } })
  loading.value = false
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }
  // 请求期间已经切到别的会话：丢弃这次结果
  if (conversationId.value !== id) return

  conversation.value = data ?? null
  messages.value = (data?.messages ?? []).map(chatMessageFromDto)

  const last = messages.value.at(-1)
  if (last && last.status === MESSAGE_STATUS.InProgress && !followed.has(last.id)) {
    follow(last.id)
  }
}

/** 跟进一条消息的实时推送，结束后重新读取会话拿到最终结果。 */
function follow(messageId: string) {
  const id = conversationId.value
  if (id === null) return

  followed.add(messageId)
  stream.subscribe(
    messageId,
    0,
    (notification) => {
      messages.value = messages.value.map(message =>
        message.id === messageId ? applyStreamMessage(message, notification) : message,
      )
    },
    () => {
      if (conversationId.value === id) {
        loadConversation(id)
        loadConversations()
      }
    },
  )
}

async function send(text: string, files: ComposerFile[]) {
  const dto = composerToSendDto({ text, files, model: model.value })

  sending.value = true
  if (!conversationId.value) {
    // 新对话：发出第一条消息后才创建会话，随后由路由变化加载会话并跟进推送
    const { data, error } = await postApiV1Conversations({ body: dto })
    sending.value = false
    if (error) {
      toast.error(await getErrorMessage(error))
      return
    }

    await router.replace(`/conversations/${data?.conversationId ?? ''}`)
    return
  }

  const { data, error } = await postApiV1ConversationsByIdSendMessage({ path: { id: conversationId.value }, body: dto })
  sending.value = false
  if (error || !data?.messageId) {
    toast.error(await getErrorMessage(error))
    return
  }

  messages.value.push({ id: data.messageId, sequence: '', status: MESSAGE_STATUS.InProgress, errorMessage: null, events: [], streaming: '' })
  follow(data.messageId)
  loadConversations()
}

async function regenerate(message: ChatMessage) {
  if (!model.value) return

  // 重新生成：把这条回复对应的用户输入原样再发一遍，旧的回复被新的取代。用户输入就在同一条消息里，找不到时再往前找
  const index = messages.value.indexOf(message)
  let userMessage: ChatMessage | undefined = message
  for (let i = index - 1; i >= 0 && !hasUserPart(userMessage); i--) {
    userMessage = messages.value[i]
  }
  if (!userMessage || !hasUserPart(userMessage)) return

  const contents = userContents(userMessage)
  const dto: SendMessageDto = {
    contents,
    modelProviderId: model.value.modelProviderId ?? '',
    modelName: model.value.modelName ?? '',
    regenerateMessageId: message.id,
  }

  sending.value = true
  const { data, error } = await postApiV1ConversationsByIdSendMessage({ path: { id: conversationId.value ?? '' }, body: dto })
  sending.value = false
  if (error || !data?.messageId) {
    toast.error(await getErrorMessage(error))
    return
  }

  const placeholder: ChatMessage = { id: data.messageId, sequence: '', status: MESSAGE_STATUS.InProgress, errorMessage: null, events: [], streaming: '' }
  messages.value = messages.value.map(item => (item.id === message.id ? placeholder : item))
  follow(data.messageId)
}

async function stop() {
  const running = messages.value.find(message => message.status === MESSAGE_STATUS.InProgress)
  if (!running) return

  const { error } = await postApiV1ConversationMessagesByIdCancel({ path: { id: running.id } })
  if (error) toast.error(await getErrorMessage(error))
}

async function decide(callId: string, approved: boolean) {
  const waiting = messages.value.find(message => message.status === MESSAGE_STATUS.WaitingApproval)
  if (!waiting) return

  decidingCallId.value = callId
  const { error } = await postApiV1ConversationMessagesByIdDecideToolCall({ path: { id: waiting.id }, body: { callId, approved } })
  decidingCallId.value = null
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }

  messages.value = messages.value.map(message =>
    message.id === waiting.id ? { ...message, status: MESSAGE_STATUS.InProgress } : message,
  )
  followed.delete(waiting.id)
  follow(waiting.id)
}

async function copy(text: string) {
  await navigator.clipboard.writeText(text)
  toast.success('已复制')
}

function newConversation() {
  if (conversationId.value) router.replace('/conversations')
}

function openRename(item: ConversationItemDto) {
  renameTarget.value = item
  renameOpen.value = true
}

async function confirmRename(title: string) {
  const target = renameTarget.value
  if (!target?.id) return

  renameSaving.value = true
  const { error } = await putApiV1ConversationsById({ path: { id: target.id }, body: { title } })
  renameSaving.value = false
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }

  renameOpen.value = false
  if (conversation.value?.id === target.id) conversation.value = { ...conversation.value, title }
  loadConversations()
}

function openDelete(item: ConversationItemDto) {
  deleteTarget.value = item
  deleteOpen.value = true
}

async function confirmDelete() {
  const target = deleteTarget.value
  if (!target?.id) return

  deleteLoading.value = true
  const { error } = await deleteApiV1ConversationsById({ path: { id: target.id } })
  deleteLoading.value = false
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }

  deleteOpen.value = false
  deleteTarget.value = null
  if (conversationId.value === target.id) {
    // 先离开这个会话再刷新列表，否则路由变化又会把它加载回来
    await router.replace('/conversations')
  }

  loadConversations()
}

watch(
  conversationId,
  (id) => {
    if (id) {
      loadConversation(id)
    } else {
      stream.stop()
      conversation.value = null
      messages.value = []
    }
  },
  { immediate: true },
)

// 内容变化后滚到底部，最新的回复始终在视野里
watch(
  () => messages.value.map(message => `${message.id}:${message.events.length}:${message.streaming.length}:${message.status}`).join('|'),
  async () => {
    await nextTick()
    const element = scroller.value
    if (element) element.scrollTop = element.scrollHeight
  },
)
</script>

<template>
  <div class="flex h-full min-h-0">
    <aside class="bg-sidebar flex w-64 shrink-0 flex-col border-r">
      <div class="p-2">
        <Button class="w-full" :disabled="!conversationId" @click="newConversation">
          <Plus />
          新对话
        </Button>
      </div>
      <div class="min-h-0 flex-1 overflow-y-auto pb-2">
        <ConversationList
          :items="conversations"
          :active-id="conversationId"
          @select="router.push(`/conversations/${$event}`)"
          @rename="openRename"
          @delete="openDelete"
        />
        <p v-if="conversations.length === 0" class="text-muted-foreground px-4 py-6 text-center text-sm">还没有会话，发一条消息开始吧</p>
      </div>
    </aside>

    <section class="flex min-w-0 flex-1 flex-col">
      <div class="flex h-12 shrink-0 items-center gap-2 border-b px-4">
        <h2 class="min-w-0 truncate text-sm font-medium" :title="conversation?.title ?? ''">{{ conversation?.title || '新对话' }}</h2>
      </div>

      <div v-if="conversationId" ref="scroller" class="min-h-0 flex-1 overflow-y-auto">
        <div class="mx-auto flex max-w-3xl flex-col gap-6 px-4 py-6">
          <p v-if="loading && messages.length === 0" class="text-muted-foreground text-sm">加载中…</p>
          <p v-else-if="!loading && messages.length === 0" class="text-muted-foreground text-sm">这个会话还没有消息</p>

          <!-- 一条助手消息里既有用户这一轮的输入，也有助手的回复：分成上下两块显示 -->
          <div v-for="(message, index) in messages" :key="message.id" class="grid gap-3">
            <UserMessage v-if="hasUserPart(message)" :message="message" @copy="copy" />
            <AssistantMessage
              v-if="hasAssistantPart(message)"
              :message="message"
              :can-regenerate="index === messages.length - 1 && !busy"
              :deciding-call-id="decidingCallId"
              @copy="copy"
              @regenerate="regenerate(message)"
              @decide="decide"
            />
          </div>
        </div>
      </div>

      <div v-else class="flex min-h-0 flex-1 flex-col items-center justify-center gap-6 px-4">
        <h2 class="text-2xl font-semibold">有什么可以帮你？</h2>
        <div class="w-full max-w-3xl">
          <ChatComposer v-model:model="model" :models="models" :busy="false" @send="send" />
        </div>
      </div>

      <div v-if="conversationId" class="shrink-0 border-t px-4 py-3">
        <div class="mx-auto max-w-3xl">
          <ChatComposer
            v-model:model="model"
            :models="models"
            :busy="busy"
            :placeholder="busy ? '上一条回复处理中，可以先写好内容' : undefined"
            @send="send"
            @stop="stop"
          />
          <p v-if="sending" class="text-muted-foreground mt-1 text-xs">发送中…</p>
        </div>
      </div>
    </section>

    <ConversationRenameDialog
      v-model:open="renameOpen"
      :title="renameTarget?.title ?? ''"
      :saving="renameSaving"
      @confirm="confirmRename"
    />

    <DeleteConfirmDialog
      v-model:open="deleteOpen"
      title="删除会话"
      :description="`确定删除「${deleteTarget?.title || '新对话'}」吗？会话里的消息和文件都会一起删除，无法恢复。`"
      confirm-text="删除"
      :loading="deleteLoading"
      @confirm="confirmDelete"
    />
  </div>
</template>
