<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { LoaderCircle, Paperclip, Square, X } from '@lucide/vue'
import { toast } from 'vue-sonner'
import { type ModelOptionItemDto, postApiV1ConversationsUploadConversationFile } from '@/api'
import { Button } from '@/components/ui/button'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import {
  pickFiles,
  validateComposer,
  type ComposerFile,
} from '@/lib/conversation'
import { getErrorMessage } from '@/lib/errors'

const props = defineProps<{
  model: ModelOptionItemDto | null
  models: ModelOptionItemDto[]
  /** 当前会话里有一条消息正在处理：输入框照常可填，但发送按钮变成「停止」。 */
  busy: boolean
  placeholder?: string
}>()

const model = defineModel<ModelOptionItemDto | null>('model', { default: null })

const emit = defineEmits<{
  (e: 'send', text: string, files: ComposerFile[]): void
  (e: 'stop'): void
}>()

const text = ref('')
const files = ref<ComposerFile[]>([])
const showErrors = ref(false)
const uploading = ref(false)
const fileInput = ref<HTMLInputElement | null>(null)

const errors = computed(() => (showErrors.value ? validateComposer({ text: text.value, files: files.value, model: model.value }) : {}))
// 有文字或有文件都能发送（上传中不能发）
const canSend = computed(() => !props.busy && !uploading.value && (text.value.trim().length > 0 || files.value.length > 0))

function modelKey(item: ModelOptionItemDto): string {
  return `${item.modelProviderId ?? ''}|${item.modelName ?? ''}`
}

const modelValue = computed({
  get: () => (model.value ? modelKey(model.value) : ''),
  set: (value: string) => {
    model.value = props.models.find(item => modelKey(item) === value) ?? null
  },
})

// 进入页面时默认选中第一个模型
watch(
  () => props.models,
  (items) => {
    if (!model.value && items.length > 0) model.value = items[0] ?? null
  },
  { immediate: true },
)

function submit() {
  if (props.busy) return
  showErrors.value = true
  if (Object.keys(errors.value).length > 0) return

  emit('send', text.value, files.value)
  text.value = ''
  files.value = []
  showErrors.value = false
}

function onKeydown(event: KeyboardEvent) {
  if (event.key === 'Enter' && !event.shiftKey && !event.isComposing) {
    event.preventDefault()
    submit()
  }
}

async function onFilesPicked(event: Event) {
  const input = event.target as HTMLInputElement
  const picked = Array.from(input.files ?? []).map(file => ({ file, name: file.name, mediaType: file.type }))
  input.value = ''

  const { accepted, rejectedImages } = pickFiles(picked, model.value)
  if (rejectedImages > 0) {
    toast.warning(`所选的模型不支持图片，已忽略 ${rejectedImages} 个图片文件`)
  }
  if (accepted.length === 0) return

  // 选完即上传：拿到会话文件 Id，发送时只带引用，不再把文件字节塞进请求体
  uploading.value = true
  try {
    const { data, error } = await postApiV1ConversationsUploadConversationFile({
      body: { files: accepted.map(item => item.file) },
    })
    if (error || !data) {
      toast.error(await getErrorMessage(error))
      return
    }

    const uploaded: ComposerFile[] = data.map(file => ({
      name: file.name ?? '文件',
      mediaType: file.mimeType ?? 'application/octet-stream',
      fileId: String(file.id ?? ''),
      storagePath: file.storagePath ?? '',
    }))
    files.value = [...files.value, ...uploaded]
  } finally {
    uploading.value = false
  }
}

function removeFile(index: number) {
  files.value.splice(index, 1)
}
</script>

<template>
  <div class="grid gap-2">
    <div v-if="files.length > 0" class="flex flex-wrap gap-2">
      <span
        v-for="(file, index) in files"
        :key="`${file.name}-${index}`"
        class="bg-background flex items-center gap-1.5 rounded-md border px-2.5 py-1.5 text-xs"
      >
        <span class="max-w-48 truncate">{{ file.name }}</span>
        <button type="button" class="text-muted-foreground hover:text-foreground" title="移除" @click="removeFile(index)">
          <X class="size-3.5" />
          <span class="sr-only">移除</span>
        </button>
      </span>
    </div>

    <div class="rounded-lg border">
      <Textarea
        :model-value="text"
        rows="3"
        class="min-h-20 resize-none border-0 shadow-none focus-visible:ring-0"
        :placeholder="placeholder ?? '输入消息，Enter 发送，Shift + Enter 换行'"
        @update:model-value="text = String($event)"
        @keydown="onKeydown"
      />

      <div class="flex items-center gap-2 p-2">
        <input ref="fileInput" type="file" multiple class="hidden" @change="onFilesPicked" />
        <Button type="button" variant="ghost" size="icon-sm" title="添加文件" :disabled="uploading" @click="fileInput?.click()">
          <Paperclip />
          <span class="sr-only">添加文件</span>
        </Button>
        <span v-if="uploading" class="text-muted-foreground flex items-center gap-1 text-xs">
          <LoaderCircle class="size-3.5 animate-spin" />
          上传中…
        </span>

        <Select v-if="models.length > 0" v-model="modelValue">
          <SelectTrigger size="sm" class="ml-auto w-auto max-w-64 gap-1 border-0 px-2 text-xs shadow-none" aria-label="模型">
            <SelectValue placeholder="选择模型" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem v-for="item in models" :key="modelKey(item)" :value="modelKey(item)">
              {{ item.providerName }} / {{ item.modelName }}
            </SelectItem>
          </SelectContent>
        </Select>
        <span v-else class="text-muted-foreground ml-auto px-2 text-xs">还没有可用的模型，请先到「模型提供方」里添加</span>

        <Button v-if="busy" type="button" variant="outline" size="sm" @click="emit('stop')">
          <Square />
          停止
        </Button>
        <Button v-else type="button" size="sm" :disabled="!canSend || models.length === 0" @click="submit">
          发送
        </Button>
      </div>
    </div>

    <p v-if="errors.message" class="text-destructive text-xs">{{ errors.message }}</p>
    <p v-else-if="errors.files" class="text-destructive text-xs">{{ errors.files }}</p>
    <p v-else-if="errors.model" class="text-destructive text-xs">{{ errors.model }}</p>
  </div>
</template>
