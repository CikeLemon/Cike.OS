<script setup lang="ts">
import type { ModelProviderItemDto } from '@/api'
import { postApiV1ConversationsFilesUpload } from '@/api'
import { FileText, Paperclip, Square, X, LoaderCircle } from '@lucide/vue'
import { Button } from '@/components/ui/button'
import { Textarea } from '@/components/ui/textarea'
import { toast } from 'vue-sonner'
import { computed, reactive, ref } from 'vue'
import type { EffortValue } from '@/lib/conversation'
import { MAX_FILES_PER_MESSAGE, MAX_UPLOAD_BYTES } from '@/lib/conversation'
import { getErrorMessage } from '@/lib/errors'
import ModelPicker from './ModelPicker.vue'

/** 待发送的附件：上传成功才有 fileId，失败标红可重试 */
interface PendingFile {
  key: string
  file: File
  previewUrl: string
  status: 'uploading' | 'ready' | 'failed'
  fileId?: string
}

/**
 * 输入框：多行文本（Enter 发送 / Shift+Enter 换行）、左下「+」选文件（任意类型）+ 拖拽 + 粘贴图片、
 * 右下模型弹层 + 发送键（生成中变「停止」）；附件缩略图芯片排在输入框上方。
 */
const props = defineProps<{
  providers: ModelProviderItemDto[]
  providerId: string | null
  modelName: string | null
  effort: EffortValue | undefined
  streaming: boolean
  /** 新建态未选 Agent 时禁用发送 */
  disabled: boolean
}>()
const emit = defineEmits<{
  send: [payload: { text: string; fileIds: string[] }]
  stop: []
  'update:providerId': [value: string]
  'update:modelName': [value: string]
  'update:effort': [value: EffortValue | undefined]
}>()

const text = ref('')
const files = ref<PendingFile[]>([])
const fileInput = ref<HTMLInputElement | null>(null)
const dragging = ref(false)

const canSend = computed(() => !props.streaming && !props.disabled && (text.value.trim().length > 0 || files.value.some(x => x.status === 'ready')))

function onKeydown(event: KeyboardEvent) {
  if (event.key === 'Enter' && !event.shiftKey && !event.isComposing) {
    event.preventDefault()
    submit()
  }
}

function submit() {
  if (!canSend.value) return
  emit('send', { text: text.value, fileIds: files.value.filter(x => x.status === 'ready').map(x => x.fileId!) })
  text.value = ''
  for (const item of files.value) URL.revokeObjectURL(item.previewUrl)
  files.value = []
}

function pickFiles() {
  fileInput.value?.click()
}

function onDrop(event: DragEvent) {
  dragging.value = false
  addFiles(Array.from(event.dataTransfer?.files ?? []))
}

function onPaste(event: ClipboardEvent) {
  addFiles(Array.from(event.clipboardData?.files ?? []))
}

function addFiles(incoming: File[]) {
  for (const file of incoming) {
    if (files.value.length >= MAX_FILES_PER_MESSAGE) {
      toast.error(`每条消息最多 ${MAX_FILES_PER_MESSAGE} 个文件`)
      break
    }
    if (file.size > MAX_UPLOAD_BYTES) {
      toast.error(`「${file.name}」超过 30 MB`)
      continue
    }
    // 必须是响应式对象：后面直接改它的 status 要触发芯片重渲染
    const item = reactive<PendingFile>({ key: `${file.name}-${Date.now()}-${files.value.length}`, file, previewUrl: URL.createObjectURL(file), status: 'uploading' })
    files.value.push(item)
    void upload(item)
  }
}

async function upload(item: PendingFile) {
  item.status = 'uploading'
  const result = await postApiV1ConversationsFilesUpload({ body: { file: item.file } })
  if (result.error || !result.data?.fileId) {
    item.status = 'failed'
    toast.error(getErrorMessage(result))
    return
  }
  item.status = 'ready'
  item.fileId = result.data.fileId
}

function remove(item: PendingFile) {
  URL.revokeObjectURL(item.previewUrl)
  files.value = files.value.filter(x => x.key !== item.key)
}

function isImage(file: PendingFile) {
  return file.file.type.startsWith('image/')
}

defineExpose({ addFiles })
</script>

<template>
  <div
    class="bg-background rounded-xl border"
    @dragover.prevent="dragging = true"
    @dragleave="dragging = false"
    @drop.prevent="onDrop"
  >
    <div v-if="files.length > 0" class="flex flex-wrap gap-2 px-3 pt-3">
      <div
        v-for="item in files"
        :key="item.key"
        class="group relative flex items-center gap-2 rounded-md border px-2 py-1 text-xs"
        :class="item.status === 'failed' ? 'border-destructive' : ''"
      >
        <img v-if="isImage(item)" :src="item.previewUrl" class="size-8 rounded object-cover" alt="" />
        <FileText v-else class="text-muted-foreground size-4" />
        <span class="max-w-32 truncate">{{ item.file.name }}</span>
        <LoaderCircle v-if="item.status === 'uploading'" class="text-muted-foreground size-3.5 animate-spin" />
        <button v-else type="button" class="text-muted-foreground hover:text-foreground" :aria-label="item.status === 'failed' ? '重试上传' : '移除附件'" @click="item.status === 'failed' ? upload(item) : remove(item)">
          <X class="size-3.5" />
        </button>
      </div>
    </div>

    <Textarea
      v-model="text"
      :placeholder="disabled ? '先在上方选择一个 Agent' : '输入消息，Enter 发送、Shift+Enter 换行'"
      class="min-h-20 resize-none border-0 shadow-none focus-visible:ring-0"
      @keydown="onKeydown"
      @paste="onPaste"
    />

    <div class="flex items-center gap-1 px-2 pb-2">
      <input ref="fileInput" type="file" multiple class="hidden" @change="(e) => { addFiles(Array.from((e.target as HTMLInputElement).files ?? [])); (e.target as HTMLInputElement).value = '' }" />
      <Button variant="ghost" size="icon" class="size-8" title="添加附件" @click="pickFiles">
        <Paperclip />
      </Button>
      <span class="text-muted-foreground text-xs">拖拽 / 粘贴文件也可以</span>
      <div class="ml-auto flex items-center gap-1">
        <ModelPicker
          :providers="providers"
          :provider-id="providerId"
          :model-name="modelName"
          :effort="effort"
          @update:provider-id="emit('update:providerId', $event)"
          @update:model-name="emit('update:modelName', $event)"
          @update:effort="emit('update:effort', $event)"
        />
        <Button v-if="streaming" variant="outline" size="sm" @click="emit('stop')">
          <Square />
          停止
        </Button>
        <Button v-else size="sm" :disabled="!canSend" @click="submit">
          发送
        </Button>
      </div>
    </div>
  </div>
</template>
