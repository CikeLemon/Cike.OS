<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { RefreshCw, Trash2 } from '@lucide/vue'
import { toast } from 'vue-sonner'
import type { ModelProviderDetailDto, ModelProviderProtocol } from '@/api'
import { postApiV1ModelProviders, postApiV1ModelProvidersPullModels, putApiV1ModelProvidersById } from '@/api'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Separator } from '@/components/ui/separator'
import { Switch } from '@/components/ui/switch'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import FormField from '@/components/shared/FormField.vue'
import TextInput from '@/components/shared/TextInput.vue'
import { getErrorDetails, getErrorMessage } from '@/lib/errors'
import { MODEL_PROVIDER_PROTOCOL, MODEL_PROVIDER_PROTOCOL_OPTIONS } from '@/lib/model-provider-protocol'
import {
  createEmptyProviderForm,
  mergePulledModels,
  newModelRow,
  providerDetailToForm,
  providerFormToCreateDto,
  providerFormToPullDto,
  providerFormToUpdateDto,
  validateProviderForm,
  type ModelProviderForm,
} from '@/lib/model-provider-form'

const open = defineModel<boolean>('open', { default: false })

const props = defineProps<{
  provider?: ModelProviderDetailDto | null
}>()

const emit = defineEmits<{
  (e: 'saved'): void
}>()

const form = reactive<ModelProviderForm>(createEmptyProviderForm())
const showErrors = ref(false)
const serverErrors = ref<Record<string, string>>({})
const saving = ref(false)
const pulling = ref(false)
const removedModelNames = ref<Set<string>>(new Set())

const allErrors = computed(() => ({ ...validateProviderForm(form), ...serverErrors.value }))
const errors = computed<Record<string, string>>(() => (showErrors.value ? allErrors.value : {}))

const protocolValue = computed({
  get: () => String(form.protocol),
  set: (value: string) => {
    form.protocol = Number(value) as ModelProviderProtocol
  },
})

const isOpenAiOrganization = computed(() =>
  form.protocol === MODEL_PROVIDER_PROTOCOL.OpenAIChatCompletion || form.protocol === MODEL_PROVIDER_PROTOCOL.OpenAIResponse,
)

watch(open, (value) => {
  if (!value) return
  Object.assign(form, props.provider ? providerDetailToForm(props.provider) : createEmptyProviderForm())
  removedModelNames.value = new Set()
  showErrors.value = false
  serverErrors.value = {}
})

function addModel() {
  form.models.push(newModelRow())
}

function removeModel(index: number) {
  const [removed] = form.models.splice(index, 1)
  if (removed?.name) removedModelNames.value.add(removed.name)
}

async function pullModels() {
  pulling.value = true
  const { data, error } = await postApiV1ModelProvidersPullModels({ body: providerFormToPullDto(form) })
  pulling.value = false
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }
  form.models = mergePulledModels(form.models, data ?? [], removedModelNames.value)
}

async function save() {
  showErrors.value = true
  serverErrors.value = {}
  if (Object.keys(errors.value).length > 0) return

  saving.value = true
  const body = providerFormToCreateDto(form)
  const result = props.provider
    ? await putApiV1ModelProvidersById({ path: { id: props.provider.id! }, body: providerFormToUpdateDto(form) })
    : await postApiV1ModelProviders({ body })
  saving.value = false

  if (result.error) {
    const details = await getErrorDetails(result.error)
    serverErrors.value = Object.fromEntries(Object.entries(details.errors).map(([key, messages]) => [key, messages[0]]))
    toast.error(details.message)
    return
  }

  toast.success(props.provider ? '已保存' : '已新建')
  open.value = false
  emit('saved')
}
</script>

<template>
  <Dialog v-model:open="open">
    <DialogContent class="sm:max-w-3xl">
      <DialogHeader>
        <DialogTitle>{{ provider ? '编辑模型提供方' : '新建模型提供方' }}</DialogTitle>
        <DialogDescription>接入地址与密钥用于调用提供方的模型服务，模型以名称标识、随提供方一起维护。</DialogDescription>
      </DialogHeader>

      <form id="model-provider-form" class="grid gap-4 content-start overflow-y-auto" @submit.prevent="save">
        <div class="grid gap-4 sm:grid-cols-2 sm:items-start">
          <FormField label="名称" for="provider-name" :error="errors.name">
            <TextInput id="provider-name" v-model="form.name" placeholder="如：智谱" />
          </FormField>
          <FormField label="协议" for="provider-protocol" :error="errors.protocol">
            <Select v-model="protocolValue">
              <SelectTrigger id="provider-protocol" class="w-full">
                <SelectValue placeholder="选择协议" />
              </SelectTrigger>
              <SelectContent>
                <SelectItem v-for="option in MODEL_PROVIDER_PROTOCOL_OPTIONS" :key="option.value" :value="String(option.value)">
                  {{ option.label }}
                </SelectItem>
              </SelectContent>
            </Select>
          </FormField>
          <FormField label="接入地址" for="provider-base-url" :error="errors.baseUrl">
            <TextInput id="provider-base-url" v-model="form.baseUrl" placeholder="https://api.example.com/v1" />
          </FormField>
          <FormField label="密钥" for="provider-api-key" :error="errors.apiKey">
            <TextInput id="provider-api-key" v-model="form.apiKey" placeholder="API Key" />
          </FormField>
          <FormField v-if="isOpenAiOrganization" label="组织标识（可选）" for="provider-organization" :error="errors.organization" hint="请求头 OpenAI-Organization">
            <TextInput id="provider-organization" v-model="form.organization" />
          </FormField>
          <FormField v-else label="API 版本（可选）" for="provider-version" :error="errors.version" hint="请求头 anthropic-version，留空用默认值">
            <TextInput id="provider-version" v-model="form.version" placeholder="2023-06-01" />
          </FormField>
        </div>

        <Separator />

        <div class="grid gap-2">
          <div class="flex items-center justify-between gap-2">
            <div class="text-sm font-medium">模型</div>
            <div class="flex items-center gap-2">
              <Button type="button" variant="outline" size="sm" :disabled="pulling" @click="pullModels">
                <RefreshCw :class="['size-4', pulling && 'animate-spin']" />
                拉取模型
              </Button>
              <Button type="button" variant="outline" size="sm" @click="addModel">添加模型</Button>
            </div>
          </div>
          <Table v-if="form.models.length > 0">
            <TableHeader>
              <TableRow>
                <TableHead class="w-1/2">名称</TableHead>
                <TableHead>描述</TableHead>
                <TableHead class="w-28">支持图片</TableHead>
                <TableHead class="w-12" />
              </TableRow>
            </TableHeader>
            <TableBody>
              <TableRow v-for="(model, index) in form.models" :key="model.key">
                <TableCell class="align-top py-1.5">
                  <TextInput v-model="model.name" placeholder="如：glm-4" />
                </TableCell>
                <TableCell class="align-top py-1.5">
                  <TextInput v-model="model.description" placeholder="可选" />
                </TableCell>
                <TableCell class="align-top py-1.5">
                  <Switch v-model="model.supportsImages" :aria-label="`${model.name || '模型'}支持图片`" />
                </TableCell>
                <TableCell class="align-top py-1.5">
                  <Button type="button" variant="ghost" size="icon-sm" @click="removeModel(index)">
                    <Trash2 class="text-muted-foreground" />
                    <span class="sr-only">删除模型</span>
                  </Button>
                </TableCell>
              </TableRow>
            </TableBody>
          </Table>
          <p v-else class="text-muted-foreground rounded-md border border-dashed px-3 py-6 text-center text-sm">
            还没有模型，点「拉取模型」或「添加模型」
          </p>
          <p v-if="errors.models" class="text-destructive text-xs">{{ errors.models }}</p>
        </div>
      </form>

      <DialogFooter>
        <Button type="button" variant="outline" :disabled="saving" @click="open = false">取消</Button>
        <Button type="submit" form="model-provider-form" :disabled="saving || pulling">保存</Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
