<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ArrowLeft } from '@lucide/vue'
import { toast } from 'vue-sonner'
import type { UserToolItemDto, UserToolPackageDetailDto } from '@/api'
import { deleteApiV1UserToolPackagesById, getApiV1UserToolPackagesById, putApiV1UserToolsById } from '@/api'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Skeleton } from '@/components/ui/skeleton'
import DeleteConfirmDialog from '@/components/shared/DeleteConfirmDialog.vue'
import ToolPackageIcon from '@/components/tool-packages/ToolPackageIcon.vue'
import ToolParameterDialog from '@/components/user-tools/ToolParameterDialog.vue'
import UserToolRow from '@/components/user-tools/UserToolRow.vue'
import { getErrorMessage } from '@/lib/errors'
import { formatDateTime } from '@/lib/format'
import { filterTools, hasMissingRequired, toUpdateDto, TOOL_FILTERS, type ToolFilter } from '@/lib/user-tool'

const route = useRoute()
const router = useRouter()

const detail = ref<UserToolPackageDetailDto | null>(null)
const loading = ref(false)
const filter = ref<ToolFilter>('all')
const busyToolId = ref<string | null>(null)

const parameterOpen = ref(false)
const parameterTool = ref<UserToolItemDto | null>(null)
const parameterTargetEnabled = ref<boolean | null>(null)

const uninstallOpen = ref(false)
const uninstallLoading = ref(false)

const installId = () => String(route.params.id ?? '')

const tools = computed(() => detail.value?.tools ?? [])
const visibleTools = computed(() => filterTools(tools.value, filter.value))
const enabledCount = computed(() => tools.value.filter(tool => tool.enabled === true).length)

async function load() {
  loading.value = true
  const { data, error } = await getApiV1UserToolPackagesById({ path: { id: installId() } })
  loading.value = false
  if (error || !data) {
    toast.error(await getErrorMessage(error))
    detail.value = null
    return
  }
  detail.value = data
  document.title = `${data.name ?? ''} · Cike.OS`
}

/** 打开开关时若必填参数还没值，先弹参数窗；填完保存才真正启用（取消则开关弹回） */
async function onToggle(tool: UserToolItemDto, enabled: boolean) {
  if (enabled && hasMissingRequired(tool.parameters, tool.values)) {
    openParameters(tool, true)
    return
  }
  await save(tool.toolId!, toUpdateDto(enabled, tool.values ?? {}), enabled ? '已启用' : '已停用')
}

function openParameters(tool: UserToolItemDto, targetEnabled: boolean | null) {
  parameterTool.value = tool
  parameterTargetEnabled.value = targetEnabled
  parameterOpen.value = true
}

async function save(toolId: string, body: ReturnType<typeof toUpdateDto>, successText: string) {
  busyToolId.value = toolId
  const { error } = await putApiV1UserToolsById({ path: { id: toolId }, body })
  busyToolId.value = null
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }
  toast.success(successText)
  load()
}

async function confirmUninstall() {
  uninstallLoading.value = true
  const { error } = await deleteApiV1UserToolPackagesById({ path: { id: installId() } })
  uninstallLoading.value = false
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }
  toast.success('已卸载')
  uninstallOpen.value = false
  router.push('/user-tools')
}

watch(() => route.params.id, () => {
  if (installId()) load()
})

onMounted(load)
</script>

<template>
  <div class="grid gap-4 p-6">
    <div v-if="loading">
      <Skeleton class="h-16 w-full" />
    </div>
    <template v-else-if="detail">
      <div class="flex items-start gap-3">
        <Button
          variant="ghost"
          size="icon-sm"
          class="text-muted-foreground mt-1 shrink-0"
          title="返回我的工具"
          @click="router.push('/user-tools')"
        >
          <ArrowLeft />
          <span class="sr-only">返回我的工具</span>
        </Button>
        <ToolPackageIcon :name="detail.icon" class="text-muted-foreground mt-1 size-6" />
        <div class="grid min-w-0 flex-1 gap-1">
          <div class="flex min-w-0 flex-wrap items-center gap-2">
            <h2 class="truncate text-lg font-semibold">{{ detail.name }}</h2>
            <Badge variant="secondary" class="shrink-0 font-mono">{{ detail.code }}</Badge>
          </div>
          <p class="text-muted-foreground text-sm">{{ detail.description || '暂无描述' }}</p>
          <p class="text-muted-foreground text-xs">安装于 {{ formatDateTime(detail.createdAt) }}</p>
        </div>
        <Button variant="outline" size="sm" class="text-muted-foreground shrink-0" @click="uninstallOpen = true">卸载</Button>
      </div>

      <div class="flex flex-wrap items-center justify-between gap-2">
        <div class="text-sm font-medium">
          工具 <span class="text-muted-foreground">（{{ tools.length }}）</span>
          <span class="text-muted-foreground ml-2 text-xs">已启用 {{ enabledCount }}</span>
        </div>
        <Select :model-value="filter" @update:model-value="filter = String($event) as ToolFilter">
          <SelectTrigger class="w-32" size="sm">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem v-for="option in TOOL_FILTERS" :key="option.value" :value="option.value">
              {{ option.label }}
            </SelectItem>
          </SelectContent>
        </Select>
      </div>

      <p v-if="tools.length === 0" class="text-muted-foreground rounded-lg border border-dashed px-6 py-16 text-center text-sm">
        这个工具包下还没有工具
      </p>
      <p
        v-else-if="visibleTools.length === 0"
        class="text-muted-foreground rounded-lg border border-dashed px-6 py-10 text-center text-sm"
      >
        没有符合筛选条件的工具
      </p>
      <div v-else class="grid gap-3">
        <UserToolRow
          v-for="tool in visibleTools"
          :key="tool.toolId"
          :tool="tool"
          :busy="busyToolId === tool.toolId"
          @toggle="onToggle"
          @edit="openParameters($event, null)"
        />
      </div>
    </template>
    <p v-else class="text-muted-foreground py-10 text-center text-sm">安装记录不存在</p>

    <ToolParameterDialog
      v-model:open="parameterOpen"
      :tool="parameterTool"
      :target-enabled="parameterTargetEnabled"
      @saved="load"
    />
    <DeleteConfirmDialog
      v-model:open="uninstallOpen"
      title="卸载工具包"
      confirm-text="卸载"
      :description="`确定卸载「${detail?.name ?? ''}」吗？你为包内工具填的参数值会一起清掉。`"
      :loading="uninstallLoading"
      @confirm="confirmUninstall"
    />
  </div>
</template>
