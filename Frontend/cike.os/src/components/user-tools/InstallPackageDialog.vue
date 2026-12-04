<script setup lang="ts">
import { reactive, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import { ArrowLeft, Search } from '@lucide/vue'
import type { InstallableToolPackageDetailDto, InstallableToolPackageItemDto } from '@/api'
import {
  getApiV1UserToolPackagesInstallableDetail,
  getApiV1UserToolPackagesInstallablePagedList,
  postApiV1UserToolPackagesInstall,
} from '@/api'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Skeleton } from '@/components/ui/skeleton'
import ListPagination from '@/components/shared/ListPagination.vue'
import TextInput from '@/components/shared/TextInput.vue'
import ToolPackageIcon from '@/components/tool-packages/ToolPackageIcon.vue'
import ToolParameterFields from './ToolParameterFields.vue'
import { getErrorMessage } from '@/lib/errors'
import { toolTypeLabel } from '@/lib/tool-type'
import { toInstallDto, toParameterForm, type ParameterValues } from '@/lib/user-tool'

const PAGE_SIZE = 8

const open = defineModel<boolean>('open', { default: false })

const emit = defineEmits<{
  (e: 'installed'): void
}>()

const step = ref<'pick' | 'configure'>('pick')
const keyword = reactive({ input: '', active: '' })
const items = ref<InstallableToolPackageItemDto[]>([])
const total = ref(0)
const page = ref(1)
const loading = ref(false)
const selected = ref<InstallableToolPackageDetailDto | null>(null)
const forms = ref<Record<string, ParameterValues>>({})
const busyId = ref<string | null>(null)

watch(open, (value) => {
  if (!value) return
  step.value = 'pick'
  keyword.input = ''
  keyword.active = ''
  page.value = 1
  selected.value = null
  forms.value = {}
  busyId.value = null
  load()
})

async function load() {
  loading.value = true
  const { data, error } = await getApiV1UserToolPackagesInstallablePagedList({
    query: {
      keyword: keyword.active || undefined,
      Page: page.value,
      PageSize: PAGE_SIZE,
      Sorting: 'UpdatedAt desc',
    },
  })
  loading.value = false
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }
  items.value = data?.items ?? []
  total.value = Number(data?.total ?? 0)
}

function search() {
  keyword.active = keyword.input
  page.value = 1
  load()
}

/** 点某一行的「安装」：包内有声明参数的工具就进第二步，否则直接装完 */
async function pick(item: InstallableToolPackageItemDto) {
  const toolPackageId = item.toolPackageId
  if (!toolPackageId) return

  busyId.value = toolPackageId
  const { data, error } = await getApiV1UserToolPackagesInstallableDetail({ query: { toolPackageId } })
  busyId.value = null
  if (error || !data) {
    toast.error(await getErrorMessage(error))
    return
  }

  const configurable = data.tools ?? []
  if (configurable.length === 0) {
    await install(toolPackageId, {})
    return
  }

  selected.value = data
  forms.value = Object.fromEntries(configurable.map(tool => [tool.toolId ?? '', toParameterForm(tool.parameters, null)]))
  step.value = 'configure'
}

async function submitConfigure() {
  const toolPackageId = selected.value?.toolPackageId
  if (!toolPackageId) return
  await install(toolPackageId, forms.value)
}

async function install(toolPackageId: string, values: Record<string, ParameterValues>) {
  busyId.value = toolPackageId
  const { error } = await postApiV1UserToolPackagesInstall({ body: toInstallDto(toolPackageId, values) })
  busyId.value = null
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }

  toast.success('已安装')
  emit('installed')
  items.value = items.value.filter(item => item.toolPackageId !== toolPackageId)
  total.value = Math.max(0, total.value - 1)
  step.value = 'pick'
  selected.value = null
  forms.value = {}
}

function back() {
  step.value = 'pick'
  selected.value = null
  forms.value = {}
}
</script>

<template>
  <Dialog v-model:open="open">
    <DialogContent class="sm:max-w-xl">
      <DialogHeader>
        <DialogTitle class="flex items-center gap-2">
          <Button v-if="step === 'configure'" variant="ghost" size="icon-sm" type="button" @click="back">
            <ArrowLeft />
            <span class="sr-only">返回</span>
          </Button>
          {{ step === 'pick' ? '安装工具包' : `安装 · ${selected?.name ?? ''}` }}
        </DialogTitle>
        <DialogDescription>
          {{
            step === 'pick'
              ? '只列出还没安装的工具包，一次安装一个包，包内工具整包启用。'
              : `将启用 ${selected?.toolCount ?? 0} 个工具，下面这些工具需要填参数；必填项没填的工具装完是未启用状态。`
          }}
        </DialogDescription>
      </DialogHeader>

      <div v-if="step === 'pick'" class="grid content-start gap-3">
        <div class="flex items-center gap-2">
          <div class="relative w-full max-w-xs">
            <Search class="text-muted-foreground absolute top-1/2 left-2.5 size-4 -translate-y-1/2" />
            <TextInput v-model="keyword.input" placeholder="按名称或编码检索" class="pl-8" @keydown.enter="search" />
          </div>
          <Button variant="outline" type="button" @click="search">检索</Button>
        </div>

        <div class="max-h-[50vh] overflow-y-auto">
          <div v-if="loading" class="grid gap-3">
            <Skeleton v-for="i in 3" :key="i" class="h-16 w-full" />
          </div>
          <p v-else-if="items.length === 0" class="text-muted-foreground rounded-md border border-dashed px-6 py-10 text-center text-sm">
            {{ keyword.active ? '没有匹配的工具包' : '没有可安装的工具包' }}
          </p>
          <div v-else class="grid gap-3">
            <div
              v-for="item in items"
              :key="item.toolPackageId"
              class="flex items-start gap-3 rounded-md border px-4 py-3"
            >
              <ToolPackageIcon :name="item.icon" class="text-muted-foreground mt-1 size-5 shrink-0" />
              <div class="grid min-w-0 flex-1 gap-0.5">
                <div class="flex min-w-0 items-center gap-2">
                  <span class="min-w-0 truncate font-medium" :title="item.name ?? ''">{{ item.name }}</span>
                  <span class="text-muted-foreground max-w-[10rem] shrink-0 truncate font-mono text-xs" :title="item.code ?? ''">
                    {{ item.code }}
                  </span>
                </div>
                <p class="text-muted-foreground line-clamp-1 text-sm" :title="item.description ?? ''">
                  {{ item.description || '暂无描述' }}
                </p>
                <p class="text-muted-foreground text-xs">{{ item.toolCount ?? 0 }} 个工具</p>
              </div>
              <Button class="shrink-0" size="sm" :disabled="busyId !== null" @click="pick(item)">
                {{ busyId === item.toolPackageId ? '安装中…' : '安装' }}
              </Button>
            </div>
          </div>
        </div>

        <ListPagination v-model:page="page" :page-size="PAGE_SIZE" :total="total" @update:page="load" />
      </div>

      <div v-else class="max-h-[55vh] grid content-start gap-5 overflow-y-auto">
        <div v-for="tool in selected?.tools ?? []" :key="tool.toolId" class="grid content-start gap-3">
          <div class="flex items-center gap-2">
            <span class="min-w-0 truncate font-medium" :title="tool.name ?? ''">{{ tool.name }}</span>
            <span class="text-muted-foreground max-w-[10rem] shrink-0 truncate font-mono text-xs">{{ tool.code }}</span>
            <Badge variant="outline" class="ml-auto shrink-0">{{ toolTypeLabel(tool.type) }}</Badge>
          </div>
          <ToolParameterFields
            v-model="forms[tool.toolId ?? '']"
            :parameters="tool.parameters"
          />
        </div>
      </div>

      <DialogFooter>
        <Button type="button" variant="outline" :disabled="busyId !== null" @click="open = false">关闭</Button>
        <Button v-if="step === 'configure'" type="button" :disabled="busyId !== null" @click="submitConfigure">安装</Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
