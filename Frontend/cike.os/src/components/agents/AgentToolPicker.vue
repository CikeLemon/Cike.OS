<script setup lang="ts">
import type { AgentToolPackageOptionItemDto, AgentToolOptionItemDto } from '@/api'
import { AlertCircle, Search } from '@lucide/vue'
import { computed, ref } from 'vue'
import AgentToolParameterFields from '@/components/agents/AgentToolParameterFields.vue'
import { selectWholePackage, toggleTool, unselectToolUnderWholePackage, unselectWholePackage } from '@/components/agents/agent-form'
import { Badge } from '@/components/ui/badge'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { TOOL_TYPE_LABELS, type ToolTypeValue } from '@/lib/tool-type'

const props = defineProps<{
  /** 工具包 → 工具 的选择列表（每个工具包带它下面的工具，工具带参数定义） */
  options: AgentToolPackageOptionItemDto[]
  /** 整包勾选的工具包 Id */
  wholePackages: string[]
  /** 单选的工具 Id */
  toolIds: string[]
  /** 工具参数配置值：工具 Id → 参数 code → 值 */
  toolConfigurations: Record<string, Record<string, string>>
  /** 缺必填参数的工具 Id（行内标红） */
  missingRequired: string[]
  disabled?: boolean
}>()

const emit = defineEmits<{
  'update:wholePackages': [value: string[]]
  'update:toolIds': [value: string[]]
  'update:toolConfigurations': [value: Record<string, Record<string, string>>]
}>()

const keyword = ref('')

/** 搜索只过滤工具行；工具包名命中时显示它全部的工具；空包跟随隐藏 */
const visible = computed(() => {
  const text = keyword.value.trim().toLowerCase()
  return (props.options ?? [])
    .map(pkg => {
      const tools = pkg.tools ?? []
      const packageHit = Boolean(text) && (pkg.name ?? '').toLowerCase().includes(text)
      return { ...pkg, tools: packageHit || !text ? tools : tools.filter(tool => (tool.name ?? '').toLowerCase().includes(text)) }
    })
    .filter(pkg => pkg.tools.length > 0)
})

const selectedCount = computed(() => props.wholePackages.length + props.toolIds.length)

/** 某个工具此刻是否生效（勾了）：整包下全部生效，否则看单选 */
function isEffective(toolPackageId: string, toolId: string): boolean {
  return props.wholePackages.includes(toolPackageId) || props.toolIds.includes(toolId)
}

/** 工具行下要展开的参数字段：被勾选且声明了参数 */
function showParameters(toolPackageId: string, tool: AgentToolOptionItemDto): boolean {
  return isEffective(toolPackageId, tool.toolId ?? '') && (tool.parameters?.length ?? 0) > 0
}

/** 这个工具的值字典（勾选时已建好；万一没有，给空字典而不是临时对象，避免输入写进被丢弃的对象） */
function valuesOf(toolId: string): Record<string, string> {
  return props.toolConfigurations[toolId] ?? {}
}

/** 某个工具改一个参数值：写回整个配置字典（不改 props 里的对象） */
function onValueChange(toolId: string, values: Record<string, string>): void {
  emit('update:toolConfigurations', { ...props.toolConfigurations, [toolId]: values })
}

/** 为此刻生效且声明了参数的工具建好空值字典（已存在的不动），一次 emit */
function ensureValueDictionaries(wholePackages: string[], toolIds: string[]): void {
  const missing: Record<string, Record<string, string>> = {}
  let changed = false
  for (const pkg of props.options) {
    for (const tool of pkg.tools ?? []) {
      const id = tool.toolId ?? ''
      const effective = wholePackages.includes(pkg.toolPackageId ?? '') || toolIds.includes(id)
      if (effective && (tool.parameters?.length ?? 0) > 0 && !props.toolConfigurations[id]) {
        missing[id] = {}
        changed = true
      }
    }
  }

  if (changed) emit('update:toolConfigurations', { ...props.toolConfigurations, ...missing })
}

function typeLabel(type: ToolTypeValue | undefined): string {
  return type ? TOOL_TYPE_LABELS[type] : ''
}

function onPackageChange(toolPackageId: string, toolIds: string[], value: boolean | 'indeterminate') {
  const next = { wholePackages: [...props.wholePackages], toolIds: [...props.toolIds] }
  if (value === true) selectWholePackage(next, toolPackageId, toolIds)
  else unselectWholePackage(next, toolPackageId)
  emit('update:wholePackages', next.wholePackages)
  emit('update:toolIds', next.toolIds)
  ensureValueDictionaries(next.wholePackages, next.toolIds)
}

function onToolChange(toolPackageId: string, toolIds: string[], toolId: string, value: boolean | 'indeterminate') {
  const next = { wholePackages: [...props.wholePackages], toolIds: [...props.toolIds] }
  // 整包状态下取消其中一个：整包自动取消，包内其余工具转为单选保留
  if (props.wholePackages.includes(toolPackageId) && value !== true) unselectToolUnderWholePackage(next, toolPackageId, toolIds, toolId)
  else toggleTool(next, toolId, value === true)
  emit('update:wholePackages', next.wholePackages)
  emit('update:toolIds', next.toolIds)
  ensureValueDictionaries(next.wholePackages, next.toolIds)
}
</script>

<template>
  <div class="grid gap-3">
    <div class="relative w-64">
      <Search class="text-muted-foreground pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2" />
      <Input v-model="keyword" placeholder="搜索工具" class="h-9 pl-8" autocomplete="off" />
    </div>
    <p class="text-muted-foreground text-xs">勾「整包」= 包内全部工具（含之后新增的）都生效，取消其中一个即改为只绑定剩下的；勾单个工具 = 只用选中的。已选 {{ selectedCount }} 项。声明了参数的工具在被勾选的行下方填值。</p>

    <p v-if="visible.length === 0" class="text-muted-foreground rounded-lg border border-dashed p-6 text-center text-sm">没有可选的工具。</p>

    <div v-for="pkg in visible" :key="pkg.toolPackageId" class="rounded-lg border px-4 py-2.5">
      <label class="flex cursor-pointer items-center gap-2 text-sm">
        <Checkbox
          :model-value="wholePackages.includes(pkg.toolPackageId ?? '')"
          :disabled="disabled"
          @update:model-value="onPackageChange(pkg.toolPackageId ?? '', (pkg.tools ?? []).map(t => t.toolId ?? ''), $event)"
        />
        <span class="font-semibold">{{ pkg.name }}</span>
        <span class="text-muted-foreground text-xs">（整包）</span>
      </label>
      <div class="mt-2 grid gap-1.5 pl-6">
        <div v-for="tool in pkg.tools" :key="tool.toolId" class="grid gap-1.5">
          <label class="flex cursor-pointer items-center gap-2 text-sm" :class="missingRequired.includes(tool.toolId ?? '') && 'text-destructive'">
            <Checkbox
              :model-value="isEffective(pkg.toolPackageId ?? '', tool.toolId ?? '')"
              :disabled="disabled"
              @update:model-value="onToolChange(pkg.toolPackageId ?? '', (pkg.tools ?? []).map(t => t.toolId ?? ''), tool.toolId ?? '', $event)"
            />
            <span>{{ tool.name }}</span>
            <Badge v-if="tool.type" variant="secondary">{{ typeLabel(tool.type) }}</Badge>
            <span v-if="missingRequired.includes(tool.toolId ?? '')" class="text-muted-foreground inline-flex items-center gap-1 text-xs">
              <AlertCircle class="size-3.5" />
              缺少必填参数，保存后不会被挂载
            </span>
          </label>
          <!-- 勾选带参数的工具：行下方展开参数字段（整包绑定时包内全部带参数工具都展开） -->
          <AgentToolParameterFields
            v-if="showParameters(pkg.toolPackageId ?? '', tool)"
            :parameters="tool.parameters"
            :values="valuesOf(tool.toolId ?? '')"
            :id-prefix="`agent-tool-${tool.toolId}`"
            :disabled="disabled"
            class="pl-6"
            @update:values="onValueChange(tool.toolId ?? '', $event)"
          />
        </div>
      </div>
    </div>
  </div>
</template>
