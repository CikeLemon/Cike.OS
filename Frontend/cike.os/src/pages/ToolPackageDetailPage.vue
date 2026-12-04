<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ArrowLeft, Pencil, Plus, Trash2 } from '@lucide/vue'
import { toast } from 'vue-sonner'
import type { ToolDetailDto, ToolItemDto, ToolPackageDetailDto, ToolType } from '@/api'
import { deleteApiV1ToolsById, getApiV1ToolPackagesById, getApiV1ToolsById, getApiV1ToolsList } from '@/api'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import ToolPackageIcon from '@/components/tool-packages/ToolPackageIcon.vue'
import ToolEditSheet from '@/components/tools/ToolEditSheet.vue'
import ToolTypePickerDialog from '@/components/tools/ToolTypePickerDialog.vue'
import DeleteConfirmDialog from '@/components/shared/DeleteConfirmDialog.vue'
import { getErrorMessage } from '@/lib/errors'
import { formatDateTime } from '@/lib/format'
import { toolTypeLabel } from '@/lib/tool-type'

const route = useRoute()
const router = useRouter()

const toolPackage = ref<ToolPackageDetailDto | null>(null)
const tools = ref<ToolItemDto[]>([])
const loading = ref(false)
const packageLoading = ref(false)

const sheetOpen = ref(false)
const typePickerOpen = ref(false)
const createType = ref<ToolType | null>(null)
const editing = ref<ToolDetailDto | null>(null)
const openingId = ref<string | null>(null)

const deleteOpen = ref(false)
const deleting = ref<ToolItemDto | null>(null)
const deleteLoading = ref(false)

const packageId = () => String(route.params.id ?? '')

async function loadPackage() {
  packageLoading.value = true
  const { data, error } = await getApiV1ToolPackagesById({ path: { id: packageId() } })
  packageLoading.value = false
  if (error || !data) {
    toast.error(await getErrorMessage(error))
    toolPackage.value = null
    return
  }
  toolPackage.value = data
  document.title = `${data.name ?? ''} · Cike.OS`
}

async function loadTools() {
  loading.value = true
  const { data, error } = await getApiV1ToolsList({ query: { toolPackageId: packageId() } })
  loading.value = false
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }
  tools.value = data ?? []
}

function openCreate() {
  typePickerOpen.value = true
}

function startCreate(type: ToolType) {
  editing.value = null
  createType.value = type
  sheetOpen.value = true
}

async function openEdit(item: ToolItemDto) {
  const id = item.id
  if (!id) return
  openingId.value = id
  const { data, error } = await getApiV1ToolsById({ path: { id } })
  openingId.value = null
  if (error || !data) {
    toast.error(await getErrorMessage(error))
    return
  }
  editing.value = data
  sheetOpen.value = true
}

function askDelete(item: ToolItemDto) {
  deleting.value = item
  deleteOpen.value = true
}

async function confirmDelete() {
  if (!deleting.value?.id) return
  deleteLoading.value = true
  const { error } = await deleteApiV1ToolsById({ path: { id: deleting.value.id } })
  deleteLoading.value = false
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }
  toast.success('已删除')
  loadTools()
  loadPackage()
}

function onSaved() {
  loadTools()
  loadPackage()
}

watch(() => route.params.id, () => {
  if (packageId()) {
    loadPackage()
    loadTools()
  }
})

onMounted(() => {
  loadPackage()
  loadTools()
})
</script>

<template>
  <div class="grid gap-4 p-6">
    <div v-if="packageLoading">
      <Skeleton class="h-16 w-full" />
    </div>
    <template v-else-if="toolPackage">
      <div class="flex items-start gap-3">
        <Button
          variant="ghost"
          size="icon-sm"
          class="text-muted-foreground mt-1 shrink-0"
          title="返回工具包"
          @click="router.push('/tool-packages')"
        >
          <ArrowLeft />
          <span class="sr-only">返回工具包</span>
        </Button>
        <ToolPackageIcon :name="toolPackage.icon" class="text-muted-foreground mt-1 size-6" />
        <div class="grid flex-1 gap-1">
          <div class="flex flex-wrap items-center gap-2">
            <h2 class="text-lg font-semibold">{{ toolPackage.name }}</h2>
            <Badge variant="secondary" class="font-mono">{{ toolPackage.code }}</Badge>
          </div>
          <p class="text-muted-foreground text-sm">{{ toolPackage.description || '暂无描述' }}</p>
        </div>
      </div>

      <div class="flex items-center justify-between">
        <div class="text-sm font-medium">工具 <span class="text-muted-foreground">（{{ toolPackage.toolCount ?? 0 }}）</span></div>
        <Button size="sm" @click="openCreate">
          <Plus />
          新建工具
        </Button>
      </div>

      <div class="rounded-md border">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>编码</TableHead>
              <TableHead>名称</TableHead>
              <TableHead>类型</TableHead>
              <TableHead>描述</TableHead>
              <TableHead class="w-44">创建时间</TableHead>
              <TableHead class="w-44">更新时间</TableHead>
              <TableHead class="w-24" />
            </TableRow>
          </TableHeader>
          <TableBody>
            <TableRow v-if="loading">
              <TableCell colspan="7">
                <div class="grid gap-2">
                  <Skeleton v-for="i in 3" :key="i" class="h-6 w-full" />
                </div>
              </TableCell>
            </TableRow>
            <TableRow v-else-if="tools.length === 0">
              <TableCell colspan="7" class="text-muted-foreground py-10 text-center text-sm">
                这个工具包下还没有工具
              </TableCell>
            </TableRow>
            <TableRow v-else v-for="item in tools" :key="item.id">
              <TableCell class="font-mono text-xs">{{ item.code }}</TableCell>
              <TableCell class="font-medium">{{ item.name }}</TableCell>
              <TableCell><Badge variant="outline">{{ toolTypeLabel(item.type) }}</Badge></TableCell>
              <TableCell class="text-muted-foreground max-w-72 truncate">{{ item.description }}</TableCell>
              <TableCell class="text-muted-foreground">{{ formatDateTime(item.createdAt) }}</TableCell>
              <TableCell class="text-muted-foreground">{{ formatDateTime(item.updatedAt) }}</TableCell>
              <TableCell class="text-right">
                <Button variant="ghost" size="icon-sm" :disabled="openingId === item.id" @click="openEdit(item)">
                  <Pencil />
                  <span class="sr-only">编辑</span>
                </Button>
                <Button variant="ghost" size="icon-sm" @click="askDelete(item)">
                  <Trash2 class="text-muted-foreground" />
                  <span class="sr-only">删除</span>
                </Button>
              </TableCell>
            </TableRow>
          </TableBody>
        </Table>
      </div>
    </template>
    <p v-else class="text-muted-foreground py-10 text-center text-sm">工具包不存在</p>

    <ToolTypePickerDialog v-model:open="typePickerOpen" @select="startCreate" />
    <ToolEditSheet v-model:open="sheetOpen" :tool-package-id="packageId()" :tool="editing" :create-type="createType" @saved="onSaved" />
    <DeleteConfirmDialog
      v-model:open="deleteOpen"
      title="删除工具"
      :description="`确定删除「${deleting?.name ?? ''}」吗？技能工具的目录会一并删除。`"
      :loading="deleteLoading"
      @confirm="confirmDelete"
    />
  </div>
</template>
