<script setup lang="ts">
import type { AgentDetailDto, AgentToolPackageOptionItemDto } from '@/api'
import { postApiV1Agents, putApiV1AgentsById } from '@/api'
import { ArrowLeft, ArrowRight, LoaderCircle, Plus, Trash } from '@lucide/vue'
import { computed, nextTick, reactive, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import AgentSliderField from '@/components/agents/AgentSliderField.vue'
import AgentToolPicker from '@/components/agents/AgentToolPicker.vue'
import {
  AGENT_FORM_STEP,
  AGENT_FORM_STEPS,
  SLIDER_FIELDS,
  agentFormFromDto,
  agentFormToBody,
  emptyAgentForm,
  fromSelectValue,
  missingRequiredTools,
  toSelectValue,
  validateAgentForm,
  validateAgentStep,
  type AgentFormState,
  type AgentFormStep,
} from '@/components/agents/agent-form'
import { AlertDialog, AlertDialogCancel, AlertDialogContent, AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle } from '@/components/ui/alert-dialog'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectGroup, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { Stepper, StepperIndicator, StepperItem, StepperSeparator, StepperTitle, StepperTrigger } from '@/components/ui/stepper'
import { Textarea } from '@/components/ui/textarea'
import { cn } from '@/lib/utils'
import { getErrorMessage } from '@/lib/errors'
import {
  REASONING_EFFORT_OPTIONS,
  REASONING_OUTPUT_OPTIONS,
  RESPONSE_FORMAT_OPTIONS,
  RESPONSE_FORMAT_TYPE,
  SELECT_UNSET,
  TOOL_MODE_OPTIONS,
  TRI_STATE_OPTIONS,
  type ReasoningEffortValue,
  type ReasoningOutputValue,
  type ResponseFormatTypeValue,
  type ToolModeValue,
} from '@/lib/agent-options'

/** 保存成功后交给页面刷新列表 */
interface AgentSavedPayload {
  created: boolean
  name: string
}

const props = defineProps<{
  open: boolean
  /** 传入为编辑（列表页先按 Id 取到的详情），null 为新建 */
  agent?: AgentDetailDto | null
  /** 工具包 → 工具 的选择列表（第二步用） */
  toolOptions: AgentToolPackageOptionItemDto[]
}>()

const emit = defineEmits<{
  'update:open': [value: boolean]
  saved: [payload: AgentSavedPayload]
}>()

const STEP_ITEMS: ReadonlyArray<{ step: AgentFormStep; title: string }> = [
  { step: AGENT_FORM_STEP.Basic, title: '基本信息' },
  { step: AGENT_FORM_STEP.Tools, title: '绑定工具' },
]

const form = reactive<AgentFormState>(emptyAgentForm())
const formEl = ref<HTMLFormElement | null>(null)
/** 点过「下一步」/「保存」之后才显示校验错误；显示的永远是此刻仍不合法的字段，改对了标红随之消失 */
const errorsArmed = ref(false)
const saving = ref(false)
const step = ref<AgentFormStep>(AGENT_FORM_STEP.Basic)
/** 已走过的步骤（步骤头只能回到这些步）：新建只有 ①，编辑两步全开 */
const visitedSteps = ref<ReadonlySet<AgentFormStep>>(new Set([AGENT_FORM_STEP.Basic]))
/** 缺必填参数的工具：行内标红 + 保存前确认 */
const missingRequired = computed(() => missingRequiredTools(form, props.toolOptions))
/** 保存前的确认框：「N 个工具缺少必填参数，仍要保存？」 */
const confirmOpen = ref(false)

const isEdit = computed(() => Boolean(props.agent))

// 可空枚举 ↔ 下拉的字符串值：null 用哨兵表示「不设置」（SelectItem 不允许空串 value）
const reasoningEffortModel = computed({
  get: () => toSelectValue(form.reasoningEffort),
  set: (raw: string) => {
    form.reasoningEffort = raw === SELECT_UNSET ? null : (Number(raw) as ReasoningEffortValue)
  },
})
const toolModeModel = computed({
  get: () => toSelectValue(form.toolMode),
  set: (raw: string) => {
    form.toolMode = fromSelectValue(raw) as ToolModeValue | null
  },
})
const reasoningOutputModel = computed({
  get: () => toSelectValue(form.reasoningOutput),
  set: (raw: string) => {
    form.reasoningOutput = raw === SELECT_UNSET ? null : (Number(raw) as ReasoningOutputValue)
  },
})
const responseFormatModel = computed({
  get: () => toSelectValue(form.responseFormatType),
  set: (raw: string) => {
    form.responseFormatType = raw === SELECT_UNSET ? null : (Number(raw) as ResponseFormatTypeValue)
  },
})

/** 当前步此刻仍不合法的字段 → 错误文案（未点过下一步 / 保存时为空） */
const errors = computed<Record<string, string>>(() => (errorsArmed.value ? validateAgentStep(form, step.value) : {}))

watch(
  () => props.open,
  open => {
    if (!open) return
    errorsArmed.value = false
    step.value = AGENT_FORM_STEP.Basic
    visitedSteps.value = isEdit.value ? new Set(AGENT_FORM_STEPS) : new Set([AGENT_FORM_STEP.Basic])
    Object.assign(form, props.agent ? agentFormFromDto(props.agent) : emptyAgentForm())
  },
)

// 切步后滚回顶部，不让上一步的滚动位置带到下一步
watch(step, () => formEl.value?.scrollTo({ top: 0 }))

/** 某一步此刻是否有不合法的字段（只在点过下一步 / 保存后算数） */
function stepHasErrors(target: AgentFormStep): boolean {
  return errorsArmed.value && Object.keys(validateAgentStep(form, target)).length > 0
}

/** 把第一个不合法的字段滚到滚动区中间（连它下方的红字一起露出来） */
async function scrollToFirstError() {
  await nextTick()
  formEl.value?.querySelector('[aria-invalid="true"]')?.scrollIntoView({ block: 'center' })
}

function goNext() {
  errorsArmed.value = true
  if (stepHasErrors(step.value)) {
    scrollToFirstError()
    return
  }
  const next = STEP_ITEMS.find(item => item.step === step.value + 1)
  if (!next) return
  step.value = next.step
  visitedSteps.value = new Set([...visitedSteps.value, next.step])
}

function goPrev() {
  const prev = STEP_ITEMS.find(item => item.step === step.value - 1)
  if (prev) step.value = prev.step
}

/** 点步骤头：只能回到已走过的步，保存中不切 */
function onStepperChange(target: number | undefined) {
  if (saving.value || target === undefined || !visitedSteps.value.has(target as AgentFormStep)) return
  step.value = target as AgentFormStep
}

function addStopSequence() {
  if (form.stopSequences.length >= 16) return
  form.stopSequences.push('')
}

function removeStopSequence(index: number) {
  form.stopSequences.splice(index, 1)
}

async function submit() {
  errorsArmed.value = true
  const allErrors = validateAgentForm(form)
  if (Object.keys(allErrors).length > 0) {
    // 哪一步有错就跳回那一步（编号最小的），步骤条上标红
    const first = AGENT_FORM_STEPS.find(stepHasErrors)
    if (first) {
      step.value = first
      visitedSteps.value = new Set([...visitedSteps.value, first])
    }
    scrollToFirstError()
    return
  }

  // 带必填参数没填的工具允许保存（运行时不挂载），但要先确认
  if (missingRequired.value.length > 0) {
    confirmOpen.value = true
    return
  }

  await save()
}

async function save() {
  confirmOpen.value = false
  saving.value = true
  try {
    // 新建与更新的请求体同形：全部字段 + 期望的完整工具条目与配置列表
    const body = agentFormToBody(form, props.toolOptions)
    const result = props.agent
      ? await putApiV1AgentsById({ path: { id: props.agent.id ?? '' }, body })
      : await postApiV1Agents({ body })

    if (result.error) {
      toast.error(getErrorMessage(result))
      return
    }

    toast.success(isEdit.value ? 'Agent 已更新。' : 'Agent 已创建。')
    emit('saved', { created: !props.agent, name: body.name ?? '' })
    emit('update:open', false)
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <Sheet :open="open" @update:open="emit('update:open', $event)">
    <SheetContent class="flex w-full flex-col gap-0 p-0 sm:max-w-3xl">
      <SheetHeader class="border-b px-6 py-4">
        <SheetTitle>{{ isEdit ? '编辑 Agent' : '新建 Agent' }}</SheetTitle>
        <SheetDescription>Agent = 指令 + 模型选项（默认值，运行时可调整）+ 绑定的工具。不绑定模型，模型在运行时选择。</SheetDescription>
      </SheetHeader>

      <!-- 步骤条固定在滚动区外：只能回到已走过的步，有校验错误的步标红 -->
      <div class="border-b px-6 py-3">
        <Stepper :model-value="step" :linear="false" class="mx-auto w-full max-w-sm gap-0" @update:model-value="onStepperChange">
          <StepperItem
            v-for="(item, index) in STEP_ITEMS"
            :key="item.step"
            :step="item.step"
            :disabled="saving || !visitedSteps.has(item.step)"
            class="relative flex-1 flex-col items-center gap-1.5"
          >
            <StepperSeparator v-if="index < STEP_ITEMS.length - 1" class="absolute top-5 left-[calc(50%+20px)] h-px w-[calc(100%-40px)]" />
            <StepperTrigger class="w-full">
              <StepperIndicator :class="stepHasErrors(item.step) ? 'ring-1 ring-destructive' : undefined">
                <span class="text-xs font-medium">{{ item.step }}</span>
              </StepperIndicator>
              <StepperTitle :class="cn('text-sm group-data-[disabled]:text-muted-foreground', stepHasErrors(item.step) && 'text-destructive')">{{ item.title }}</StepperTitle>
            </StepperTrigger>
          </StepperItem>
        </Stepper>
      </div>

      <form id="agent-form" ref="formEl" class="grid flex-1 content-start gap-6 overflow-y-auto px-6 py-4" @submit.prevent="submit">
        <!-- 第一步：基本信息 + 模型选项 -->
        <template v-if="step === AGENT_FORM_STEP.Basic">
          <section class="grid gap-3">
            <h3 class="text-sm font-semibold">基本信息</h3>
            <div class="grid gap-3 sm:grid-cols-2 sm:items-start">
              <div class="grid gap-1.5">
                <Label for="agent-name">名称 <span class="text-destructive">*</span></Label>
                <Input id="agent-name" v-model="form.name" placeholder="如：客服助手" :aria-invalid="Boolean(errors.name)" autocomplete="off" />
                <p v-if="errors.name" class="text-destructive text-sm">{{ errors.name }}</p>
              </div>
              <div class="grid gap-1.5">
                <Label for="agent-description">描述</Label>
                <Input id="agent-description" v-model="form.description" placeholder="可选，一句话说明它做什么" :aria-invalid="Boolean(errors.description)" autocomplete="off" />
                <p v-if="errors.description" class="text-destructive text-sm">{{ errors.description }}</p>
              </div>
            </div>
            <div class="grid gap-1.5">
              <Label for="agent-instructions">指令 <span class="text-destructive">*</span></Label>
              <Textarea id="agent-instructions" v-model="form.instructions" rows="8" placeholder="Agent 的自我介绍与提示词，不限长度" :aria-invalid="Boolean(errors.instructions)" />
              <p v-if="errors.instructions" class="text-destructive text-sm">{{ errors.instructions }}</p>
            </div>
          </section>

          <!-- 模型选项：全部可空，留空 = 不设置、由模型决定 -->
          <section class="grid gap-5">
            <div class="grid gap-1">
              <h3 class="text-sm font-semibold">模型选项</h3>
              <p class="text-muted-foreground text-xs">只是默认值，运行时可调整；留空表示不设置、由模型决定。</p>
            </div>

            <!-- 有界参数：滚动块单独一行 -->
            <div class="grid gap-4 sm:grid-cols-4 sm:items-start">
              <AgentSliderField
                v-for="item in SLIDER_FIELDS"
                :key="item.field"
                :id="`agent-${item.field}`"
                v-model="form[item.field]"
                :label="item.label"
                :field="item.field"
                :error="errors[item.field]"
              />
            </div>

            <div class="grid gap-3">
              <h4 class="text-muted-foreground text-xs font-medium">长度与采样</h4>
              <div class="grid gap-3 sm:grid-cols-3 sm:items-start">
                <div class="grid gap-1.5">
                  <Label for="agent-max-output-tokens">输出上限</Label>
                  <Input id="agent-max-output-tokens" v-model="form.maxOutputTokens" type="number" step="1" min="1" placeholder="token 数" :aria-invalid="Boolean(errors.maxOutputTokens)" />
                  <p v-if="errors.maxOutputTokens" class="text-destructive text-sm">{{ errors.maxOutputTokens }}</p>
                </div>
                <div class="grid gap-1.5">
                  <Label for="agent-top-k">TopK</Label>
                  <Input id="agent-top-k" v-model="form.topK" type="number" step="1" min="1" placeholder="≥ 1" :aria-invalid="Boolean(errors.topK)" />
                  <p v-if="errors.topK" class="text-destructive text-sm">{{ errors.topK }}</p>
                </div>
                <div class="grid gap-1.5">
                  <Label for="agent-seed">Seed</Label>
                  <Input id="agent-seed" v-model="form.seed" type="number" step="1" min="0" placeholder="≥ 0" :aria-invalid="Boolean(errors.seed)" />
                  <p v-if="errors.seed" class="text-destructive text-sm">{{ errors.seed }}</p>
                </div>
              </div>
            </div>

            <div class="grid gap-3">
              <h4 class="text-muted-foreground text-xs font-medium">推理</h4>
              <div class="grid gap-3 sm:grid-cols-3 sm:items-start">
                <div class="grid gap-1.5">
                  <Label for="agent-reasoning-effort">推理力度</Label>
                  <Select v-model="reasoningEffortModel">
                    <SelectTrigger id="agent-reasoning-effort" class="w-full">
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectGroup>
                        <SelectItem :value="SELECT_UNSET">不设置</SelectItem>
                        <SelectItem v-for="option in REASONING_EFFORT_OPTIONS" :key="option.value" :value="String(option.value)">{{ option.label }}</SelectItem>
                      </SelectGroup>
                    </SelectContent>
                  </Select>
                </div>
                <div class="grid gap-1.5">
                  <Label for="agent-reasoning-output">推理输出</Label>
                  <Select v-model="reasoningOutputModel">
                    <SelectTrigger id="agent-reasoning-output" class="w-full">
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectGroup>
                        <SelectItem :value="SELECT_UNSET">不设置</SelectItem>
                        <SelectItem v-for="option in REASONING_OUTPUT_OPTIONS" :key="option.value" :value="String(option.value)">{{ option.label }}</SelectItem>
                      </SelectGroup>
                    </SelectContent>
                  </Select>
                </div>
              </div>
            </div>

            <div class="grid gap-3">
              <h4 class="text-muted-foreground text-xs font-medium">工具行为</h4>
              <div class="grid gap-3 sm:grid-cols-3 sm:items-start">
                <div class="grid gap-1.5">
                  <Label for="agent-tool-mode">工具模式</Label>
                  <Select v-model="toolModeModel">
                    <SelectTrigger id="agent-tool-mode" class="w-full">
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectGroup>
                        <SelectItem :value="SELECT_UNSET">不设置</SelectItem>
                        <SelectItem v-for="option in TOOL_MODE_OPTIONS" :key="option.value" :value="option.value">{{ option.label }}</SelectItem>
                      </SelectGroup>
                    </SelectContent>
                  </Select>
                </div>
                <div class="grid gap-1.5">
                  <Label for="agent-allow-multiple-tool-calls">允许多次工具调用</Label>
                  <Select v-model="form.allowMultipleToolCalls">
                    <SelectTrigger id="agent-allow-multiple-tool-calls" class="w-full">
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectGroup>
                        <SelectItem v-for="option in TRI_STATE_OPTIONS" :key="option.value" :value="option.value">{{ option.label }}</SelectItem>
                      </SelectGroup>
                    </SelectContent>
                  </Select>
                </div>
                <div class="grid gap-1.5">
                  <Label for="agent-allow-background-responses">允许后台响应</Label>
                  <Select v-model="form.allowBackgroundResponses">
                    <SelectTrigger id="agent-allow-background-responses" class="w-full">
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectGroup>
                        <SelectItem v-for="option in TRI_STATE_OPTIONS" :key="option.value" :value="option.value">{{ option.label }}</SelectItem>
                      </SelectGroup>
                    </SelectContent>
                  </Select>
                </div>
              </div>
            </div>

            <div class="grid gap-3">
              <h4 class="text-muted-foreground text-xs font-medium">输出格式</h4>
              <div class="grid gap-3 sm:grid-cols-3 sm:items-start">
                <div class="grid gap-1.5">
                  <Label for="agent-response-format">响应格式</Label>
                  <Select v-model="responseFormatModel">
                    <SelectTrigger id="agent-response-format" class="w-full">
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectGroup>
                        <SelectItem :value="SELECT_UNSET">不设置</SelectItem>
                        <SelectItem v-for="option in RESPONSE_FORMAT_OPTIONS" :key="option.value" :value="String(option.value)">{{ option.label }}</SelectItem>
                      </SelectGroup>
                    </SelectContent>
                  </Select>
                </div>
              </div>

              <!-- JSON Schema：只在响应格式为 JSON 时出现 -->
              <div v-if="form.responseFormatType === RESPONSE_FORMAT_TYPE.Json" class="grid gap-3">
                <div class="grid gap-1.5">
                  <Label for="agent-json-schema-name">Schema 名称</Label>
                  <Input id="agent-json-schema-name" v-model="form.jsonSchemaName" placeholder="可选" autocomplete="off" />
                </div>
                <div class="grid gap-1.5">
                  <Label for="agent-json-schema-descriptor">JSON Schema <span class="text-destructive">*</span></Label>
                  <Textarea id="agent-json-schema-descriptor" v-model="form.jsonSchemaDescriptor" rows="6" class="font-mono text-xs" placeholder='{"type":"object","properties":{}}' :aria-invalid="Boolean(errors.jsonSchemaDescriptor)" />
                  <p v-if="errors.jsonSchemaDescriptor" class="text-destructive text-sm">{{ errors.jsonSchemaDescriptor }}</p>
                </div>
              </div>

              <!-- 停止词：逐条输入 -->
              <div class="grid gap-1.5">
                <div class="flex items-center justify-between">
                  <Label>停止词</Label>
                  <Button type="button" size="sm" variant="outline" :disabled="form.stopSequences.length >= 16" @click="addStopSequence">
                    <Plus />
                    添加停止词
                  </Button>
                </div>
                <div v-for="(_, index) in form.stopSequences" :key="index" class="flex gap-2">
                  <Input v-model="form.stopSequences[index]" placeholder="如：END" class="max-w-xs" autocomplete="off" />
                  <Button type="button" size="icon-sm" variant="ghost" aria-label="移除停止词" @click="removeStopSequence(index)">
                    <Trash />
                  </Button>
                </div>
                <p v-if="errors.stopSequences" class="text-destructive text-sm">{{ errors.stopSequences }}</p>
              </div>
            </div>
          </section>
        </template>

        <!-- 第二步：绑定工具（可选，不选也能保存）；带参数的工具行内填值 -->
        <section v-else class="grid gap-3">
          <p v-if="toolOptions.length === 0" class="text-muted-foreground rounded-lg border border-dashed p-6 text-center text-sm">还没有可选的工具，先去「工具包」里建工具。</p>
          <AgentToolPicker
            v-else
            v-model:whole-packages="form.wholePackages"
            v-model:tool-ids="form.toolIds"
            v-model:tool-configurations="form.toolConfigurations"
            :options="toolOptions"
            :missing-required="missingRequired"
            :disabled="saving"
          />
        </section>
      </form>

      <!-- 页脚放在滚动区外：上一步 / 下一步，保存只在最后一步；提交按钮用 form 属性挂到上面的表单 -->
      <SheetFooter class="border-t px-6 py-4">
        <p v-if="stepHasErrors(step)" class="text-destructive text-sm sm:mr-auto">请检查标红的字段。</p>
        <Button v-if="step !== AGENT_FORM_STEP.Basic" type="button" variant="outline" :disabled="saving" @click="goPrev">
          <ArrowLeft />
          上一步
        </Button>
        <Button type="button" variant="outline" :disabled="saving" @click="emit('update:open', false)">取消</Button>
        <Button v-if="step !== AGENT_FORM_STEP.Tools" type="button" :disabled="saving" @click="goNext">
          下一步
          <ArrowRight />
        </Button>
        <Button v-else type="submit" form="agent-form" :disabled="saving">
          <LoaderCircle v-if="saving" class="animate-spin" />
          保存
        </Button>
      </SheetFooter>

    <!-- 缺必填参数的工具：允许保存（运行时不挂载），先确认 -->
    <AlertDialog :open="confirmOpen" @update:open="confirmOpen = $event">
      <AlertDialogContent>
        <AlertDialogHeader>
          <AlertDialogTitle>有 {{ missingRequired.length }} 个工具缺少必填参数</AlertDialogTitle>
          <AlertDialogDescription>这些工具保存后不会被挂载，等 Agent 配置了全部必填值才会生效。仍要保存？</AlertDialogDescription>
        </AlertDialogHeader>
        <AlertDialogFooter>
          <AlertDialogCancel @click="confirmOpen = false">回去填写</AlertDialogCancel>
          <!-- 确认用普通按钮：AlertDialogAction 会先关闭再触发，不能承载保存逻辑 -->
          <Button :disabled="saving" @click="save">
            <LoaderCircle v-if="saving" class="animate-spin" />
            仍要保存
          </Button>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
    </SheetContent>
  </Sheet>
</template>
