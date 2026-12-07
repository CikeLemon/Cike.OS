<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import type { ToolDetailDto, ToolType } from '@/api'
import { postApiV1Tools, putApiV1ToolsById } from '@/api'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Separator } from '@/components/ui/separator'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { Switch } from '@/components/ui/switch'
import FormField from '@/components/shared/FormField.vue'
import TextAreaInput from '@/components/shared/TextAreaInput.vue'
import TextInput from '@/components/shared/TextInput.vue'
import ParameterTable from './ParameterTable.vue'
import SkillPackageCard from './SkillPackageCard.vue'
import ToolValueRows from './ToolValueRows.vue'
import { getErrorDetails } from '@/lib/errors'
import { HTTP_TRANSPORT_MODE_OPTIONS } from '@/lib/http-transport-mode'
import {
  createEmptyToolForm,
  toolDetailToForm,
  toolFormToCreateDto,
  toolFormToUpdateDto,
  validateToolForm,
  type ToolForm,
} from '@/lib/tool-form'
import { TOOL_TYPE, toolTypeLabel } from '@/lib/tool-type'

const open = defineModel<boolean>('open', { default: false })

const props = defineProps<{
  toolPackageId: string
  tool?: ToolDetailDto | null
  createType?: ToolType | null
}>()

const emit = defineEmits<{
  (e: 'saved'): void
}>()

const form = reactive<ToolForm>(createEmptyToolForm(TOOL_TYPE.Skill))
const showErrors = ref(false)
const serverErrors = ref<Record<string, string>>({})
const saving = ref(false)
const session = ref(0)
const skillReplacing = ref(false)

const isSkill = computed(() => form.type === TOOL_TYPE.Skill)
const isHttp = computed(() => form.type === TOOL_TYPE.HttpMcp)
const isStdio = computed(() => form.type === TOOL_TYPE.StdioMcp)
const errors = computed(() => ({ ...validateToolForm(form), ...serverErrors.value }))
const canSave = computed(() => !saving.value && !(isSkill.value && skillReplacing.value))

const transportModeValue = computed({
  get: () => String(form.transportMode),
  set: (value: unknown) => {
    form.transportMode = Number(value) as ToolForm['transportMode']
  },
})

watch(open, (value) => {
  if (!value) return
  Object.assign(form, props.tool
    ? toolDetailToForm(props.tool)
    : createEmptyToolForm(props.createType ?? TOOL_TYPE.Skill))
  showErrors.value = false
  serverErrors.value = {}
  session.value += 1
})

watch(isSkill, (value) => {
  if (value) session.value += 1
})

async function save() {
  showErrors.value = true
  serverErrors.value = {}
  if (Object.keys(errors.value).length > 0) return

  saving.value = true
  const result = props.tool
    ? await putApiV1ToolsById({ path: { id: props.tool.id! }, body: toolFormToUpdateDto(form) })
    : await postApiV1Tools({ body: toolFormToCreateDto(form, props.toolPackageId) })
  saving.value = false

  if (result.error) {
    const details = await getErrorDetails(result.error)
    serverErrors.value = Object.fromEntries(Object.entries(details.errors).map(([key, messages]) => [key, messages[0]]))
    toast.error(details.message)
    return
  }

  toast.success(props.tool ? '已保存' : '已新建')
  open.value = false
  emit('saved')
}
</script>

<template>
  <Sheet v-model:open="open">
    <SheetContent side="right" class="gap-0 p-0 sm:max-w-xl">
      <SheetHeader class="border-b px-6 py-4">
        <SheetTitle>{{ tool ? '编辑工具' : '新建工具' }}</SheetTitle>
        <SheetDescription>类型为 {{ toolTypeLabel(form.type) }}，创建后不可修改。</SheetDescription>
      </SheetHeader>

      <form id="tool-form" class="grid flex-1 content-start gap-6 overflow-y-auto px-6 py-4" @submit.prevent="save">
        <div class="grid gap-4 sm:grid-cols-2 sm:items-start">
          <FormField label="类型">
            <Badge variant="secondary" class="h-9 items-center">{{ toolTypeLabel(form.type) }}</Badge>
          </FormField>
          <FormField v-if="!isSkill" label="编码" for="tool-code" :error="showErrors ? errors.code : undefined" hint="同租户内唯一，创建后不可修改">
            <TextInput id="tool-code" v-model="form.code" :disabled="!!tool" placeholder="如：search" />
          </FormField>
          <FormField label="名称" for="tool-name" :error="showErrors ? errors.name : undefined">
            <TextInput id="tool-name" v-model="form.name" placeholder="如：联网搜索" />
          </FormField>
          <FormField label="描述" for="tool-description" :error="showErrors ? errors.description : undefined">
            <TextInput id="tool-description" v-model="form.description" placeholder="可选" />
          </FormField>
          <FormField v-if="!isSkill" label="调用前需确认" for="tool-requires-approval" hint="开启后，模型每次调用这个工具都要先得到你的同意">
            <Switch id="tool-requires-approval" v-model="form.requiresApproval" />
          </FormField>
        </div>

        <Separator />

        <FormField label="参数定义" :error="showErrors ? errors.parameters : undefined" hint="运行时由用户填写参数值">
          <ParameterTable v-model="form.parameters" />
        </FormField>

        <template v-if="isSkill">
          <Separator />
          <SkillPackageCard
            v-model:code="form.code"
            v-model:directory="form.skillDirectory"
            v-model:replacing="skillReplacing"
            :session="session"
            :tool-package-id="toolPackageId"
            :exclude-tool-id="tool?.id"
            :initial-code="form.code"
            :initial-directory="form.skillDirectory"
          />
          <p v-if="showErrors && errors.skill" class="text-destructive -mt-4 text-xs">{{ errors.skill }}</p>
        </template>

        <template v-else-if="isHttp">
          <Separator />
          <div class="grid gap-4 sm:grid-cols-2 sm:items-start">
            <FormField label="服务名" for="http-name" :error="showErrors ? errors.httpName : undefined">
              <TextInput id="http-name" v-model="form.httpName" placeholder="MCP 服务器名称" />
            </FormField>
            <FormField label="服务地址" for="http-endpoint" :error="showErrors ? errors.httpEndpoint : undefined">
              <TextInput id="http-endpoint" v-model="form.httpEndpoint" placeholder="https://mcp.example.com/mcp" />
            </FormField>
            <FormField label="传输模式" for="http-transport" hint="自动：先试 Streamable HTTP，失败回退 SSE">
              <Select v-model="transportModeValue">
                <SelectTrigger id="http-transport" class="w-full">
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem v-for="option in HTTP_TRANSPORT_MODE_OPTIONS" :key="option.value" :value="String(option.value)">
                    {{ option.label }}
                  </SelectItem>
                </SelectContent>
              </Select>
            </FormField>
            <FormField label="凭证键（可选）" for="http-credential">
              <TextInput id="http-credential" v-model="form.credentialKey" />
            </FormField>
          </div>
          <FormField label="附加请求头" :error="showErrors ? errors.values : undefined">
            <ToolValueRows v-model="form.httpHeaders" :parameters="form.parameters" key-placeholder="如：X-Api-Key" />
          </FormField>
        </template>

        <template v-else-if="isStdio">
          <Separator />
          <div class="grid gap-4 sm:grid-cols-2 sm:items-start">
            <FormField label="服务名" for="stdio-name" :error="showErrors ? errors.stdioName : undefined">
              <TextInput id="stdio-name" v-model="form.stdioName" placeholder="MCP 服务器名称" />
            </FormField>
            <FormField label="命令" for="stdio-command" :error="showErrors ? errors.command : undefined">
              <TextInput id="stdio-command" v-model="form.command" placeholder="如：npx" />
            </FormField>
            <FormField label="工作目录（可选）" for="stdio-working-directory">
              <TextInput id="stdio-working-directory" v-model="form.workingDirectory" />
            </FormField>
            <FormField label="参数" for="stdio-arguments" hint="一行一个">
              <TextAreaInput id="stdio-arguments" v-model="form.argumentsText" class="min-h-12" placeholder="-y&#10;@modelcontextprotocol/server-filesystem" />
            </FormField>
          </div>
          <FormField label="环境变量" :error="showErrors ? errors.values : undefined">
            <ToolValueRows v-model="form.environmentVariables" :parameters="form.parameters" key-placeholder="如：ROOT" />
          </FormField>
        </template>
      </form>

      <SheetFooter class="border-t px-6 py-4">
        <Button type="button" variant="outline" :disabled="saving" @click="open = false">取消</Button>
        <Button type="submit" form="tool-form" :disabled="!canSave">保存</Button>
      </SheetFooter>
    </SheetContent>
  </Sheet>
</template>
