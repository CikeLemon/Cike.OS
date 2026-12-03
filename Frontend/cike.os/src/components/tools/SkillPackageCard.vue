<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { FileArchive, Lock, RefreshCw } from '@lucide/vue'
import { toast } from 'vue-sonner'
import { postApiV1ToolsUploadSkillPackage } from '@/api'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import FormField from '@/components/shared/FormField.vue'
import TextInput from '@/components/shared/TextInput.vue'
import { getErrorMessage } from '@/lib/errors'

const props = defineProps<{
  session: number
  toolPackageId: string
  excludeToolId?: string
  initialCode: string
  initialDirectory: string
}>()

const code = defineModel<string>('code', { default: '' })
const directory = defineModel<string>('directory', { default: '' })
const replacing = defineModel<boolean>('replacing', { default: true })

const uploading = ref(false)
const error = ref('')
const fileInput = ref<HTMLInputElement | null>(null)
const uploadedFileName = ref('')

const canPick = computed(() => code.value.trim().length > 0 && !uploading.value)

watch(
  () => props.session,
  () => {
    code.value = props.initialCode
    directory.value = props.initialDirectory
    replacing.value = !props.initialDirectory
    error.value = ''
    uploadedFileName.value = ''
  },
  { immediate: true },
)

function pick() {
  fileInput.value?.click()
}

async function onFile(event: Event) {
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  input.value = ''
  if (!file) return

  uploading.value = true
  error.value = ''
  const { data, error: uploadError } = await postApiV1ToolsUploadSkillPackage({
    body: { file },
    query: {
      toolPackageId: props.toolPackageId,
      toolCode: code.value.trim(),
      excludeToolId: props.excludeToolId,
    },
  })
  uploading.value = false

  if (uploadError || !data) {
    error.value = await getErrorMessage(uploadError)
    return
  }

  directory.value = data.directory ?? ''
  replacing.value = false
  uploadedFileName.value = file.name
  toast.success('压缩包已上传')
}

function startReplace() {
  error.value = ''
  replacing.value = true
}

function cancelReplace() {
  code.value = props.initialCode
  replacing.value = false
  error.value = ''
}
</script>

<template>
  <Card>
    <CardHeader class="pb-3">
      <CardTitle class="flex items-center gap-2 text-sm">
        <FileArchive class="size-4" />
        压缩包
      </CardTitle>
    </CardHeader>
    <CardContent class="grid gap-3">
      <template v-if="!replacing">
        <div class="text-muted-foreground grid gap-1 text-sm">
          <p class="text-foreground flex items-center gap-1.5">
            <span class="bg-primary text-primary-foreground inline-flex size-4 items-center justify-center rounded-full text-[10px]">✓</span>
            已上传
            <span v-if="uploadedFileName" class="truncate">{{ uploadedFileName }}</span>
          </p>
          <p class="font-mono text-xs break-all">{{ directory }}</p>
        </div>
        <div class="flex items-center gap-2">
          <p class="flex flex-1 items-center gap-1.5 text-sm">
            <Lock class="text-muted-foreground size-3.5" />
            <span class="font-mono">{{ code }}</span>
          </p>
          <Button type="button" variant="outline" size="sm" @click="startReplace">
            <RefreshCw />
            更换
          </Button>
        </div>
      </template>

      <template v-else>
        <FormField label="编码" for="skill-code" hint="编码是目录名的一部分，上传成功后锁定">
          <TextInput id="skill-code" v-model="code" :disabled="uploading" placeholder="如：pdf-tool" />
        </FormField>
        <div class="flex items-center gap-2">
          <input ref="fileInput" type="file" accept=".zip" class="hidden" @change="onFile" />
          <Button type="button" variant="outline" :disabled="!canPick" @click="pick">
            <FileArchive />
            {{ uploading ? '上传中…' : '选择 zip' }}
          </Button>
          <span class="text-muted-foreground text-xs">未上传</span>
          <Button v-if="initialDirectory" type="button" variant="link" size="sm" class="ml-auto px-0" :disabled="uploading" @click="cancelReplace">
            取消更换
          </Button>
        </div>
      </template>

      <p v-if="error" class="text-destructive text-xs">{{ error }}</p>
    </CardContent>
  </Card>
</template>
