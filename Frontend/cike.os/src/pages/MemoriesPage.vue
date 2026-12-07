<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { Pencil, Pin, PinOff, Search, Trash2 } from '@lucide/vue'
import { toast } from 'vue-sonner'
import type { MemoryEntryItemDto, MemoryType, UpdateMemoryEntryDto } from '@/api'
import { deleteApiV1MemoriesById, getApiV1MemoriesPagedList, putApiV1MemoriesById } from '@/api'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import MemoryEditDialog from '@/components/memories/MemoryEditDialog.vue'
import DeleteConfirmDialog from '@/components/shared/DeleteConfirmDialog.vue'
import ListPagination from '@/components/shared/ListPagination.vue'
import TextInput from '@/components/shared/TextInput.vue'
import {
  MEMORY_TYPE_OPTIONS,
  memoryStatusLabel,
  memoryTypeLabel,
} from '@/lib/conversation'
import { getErrorMessage } from '@/lib/errors'
import { formatDateTime } from '@/lib/format'

const PAGE_SIZE = 10

// 「全部类型」在接口里是不传 type，用一个下拉里不会出现的值表示
const ALL_TYPES = '0'

const items = ref<MemoryEntryItemDto[]>([])
const total = ref(0)
const page = ref(1)
const loading = ref(false)
const keyword = reactive({ input: '', active: '' })
const type = ref(ALL_TYPES)

const editOpen = ref(false)
const editing = ref<MemoryEntryItemDto | null>(null)
const saving = ref(false)
const pinningId = ref<string | null>(null)
const deleting = ref<MemoryEntryItemDto | null>(null)
const deleteOpen = ref(false)
const deleteLoading = ref(false)

async function load() {
  loading.value = true
  const { data, error } = await getApiV1MemoriesPagedList({
    query: {
      type: type.value === ALL_TYPES ? undefined : (Number(type.value) as MemoryType),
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

function selectType(value: string) {
  type.value = value
  page.value = 1
  load()
}

function openEdit(entry: MemoryEntryItemDto) {
  editing.value = entry
  editOpen.value = true
}

async function saveEdit(value: UpdateMemoryEntryDto) {
  const entry = editing.value
  if (!entry?.id) return

  saving.value = true
  const { error } = await putApiV1MemoriesById({ path: { id: entry.id }, body: value })
  saving.value = false
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }

  editOpen.value = false
  toast.success('已保存')
  load()
}

async function togglePin(entry: MemoryEntryItemDto) {
  if (!entry.id) return

  pinningId.value = entry.id
  const { error } = await putApiV1MemoriesById({
    path: { id: entry.id },
    body: { type: entry.type, content: entry.content, isPinned: !entry.isPinned },
  })
  pinningId.value = null
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }

  load()
}

function openDelete(entry: MemoryEntryItemDto) {
  deleting.value = entry
  deleteOpen.value = true
}

async function confirmDelete() {
  const entry = deleting.value
  if (!entry?.id) return

  deleteLoading.value = true
  const { error } = await deleteApiV1MemoriesById({ path: { id: entry.id } })
  deleteLoading.value = false
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }

  deleteOpen.value = false
  deleting.value = null
  load()
}

onMounted(load)
</script>

<template>
  <div class="mx-auto grid max-w-5xl gap-4 p-6">
    <div class="grid gap-4">
      <div class="flex flex-wrap items-center gap-2">
        <TextInput v-model="keyword.input" placeholder="搜索记忆内容" class="w-64" @keydown.enter="search" />
        <Button variant="outline" @click="search">
          <Search />
          搜索
        </Button>

        <Select :model-value="type" @update:model-value="selectType(String($event))">
          <SelectTrigger class="w-36" aria-label="类型">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem :value="ALL_TYPES">全部类型</SelectItem>
            <SelectItem v-for="option in MEMORY_TYPE_OPTIONS" :key="option.value" :value="String(option.value)">
              {{ option.label }}
            </SelectItem>
          </SelectContent>
        </Select>
      </div>

      <p class="text-muted-foreground text-sm">
        助手会从对话里记下以后仍然有用的事实；密钥、密码不会记住。沉睡的记忆仍保留，必要时会重新被想起。
      </p>
    </div>

    <div class="grid gap-3">
      <div v-if="loading" class="grid gap-2">
        <Skeleton v-for="i in 3" :key="i" class="h-10 w-full" />
      </div>

      <Table v-else-if="items.length > 0">
        <TableHeader>
          <TableRow>
            <TableHead class="w-24">类型</TableHead>
            <TableHead>内容</TableHead>
            <TableHead class="w-20">状态</TableHead>
            <TableHead class="w-40">最近使用</TableHead>
            <TableHead class="w-40">更新时间</TableHead>
            <TableHead class="w-28" />
          </TableRow>
        </TableHeader>
        <TableBody>
          <TableRow v-for="entry in items" :key="entry.id">
            <TableCell>
              <Badge variant="secondary">{{ memoryTypeLabel(entry.type) }}</Badge>
            </TableCell>
            <TableCell class="max-w-md whitespace-pre-wrap break-words">{{ entry.content }}</TableCell>
            <TableCell>
              <span class="flex items-center gap-1.5 text-sm">
                {{ memoryStatusLabel(entry.status) }}
                <Pin v-if="entry.isPinned" class="size-3.5" aria-label="已置顶" />
              </span>
            </TableCell>
            <TableCell class="text-muted-foreground text-sm">{{ formatDateTime(entry.lastUsedAt) || '还没用过' }}</TableCell>
            <TableCell class="text-muted-foreground text-sm">{{ formatDateTime(entry.updatedAt) }}</TableCell>
            <TableCell>
              <div class="flex items-center justify-end gap-1">
                <Button
                  variant="ghost"
                  size="icon-xs"
                  :title="entry.isPinned ? '取消置顶' : '置顶'"
                  :disabled="pinningId === entry.id"
                  @click="togglePin(entry)"
                >
                  <PinOff v-if="entry.isPinned" />
                  <Pin v-else />
                  <span class="sr-only">{{ entry.isPinned ? '取消置顶' : '置顶' }}</span>
                </Button>
                <Button variant="ghost" size="icon-xs" title="编辑" @click="openEdit(entry)">
                  <Pencil />
                  <span class="sr-only">编辑</span>
                </Button>
                <Button variant="ghost" size="icon-xs" title="删除" @click="openDelete(entry)">
                  <Trash2 class="text-muted-foreground" />
                  <span class="sr-only">删除</span>
                </Button>
              </div>
            </TableCell>
          </TableRow>
        </TableBody>
      </Table>

      <p v-else class="text-muted-foreground rounded-md border border-dashed px-3 py-10 text-center text-sm">
        没有符合条件的记忆
      </p>
    </div>

    <ListPagination v-model:page="page" :page-size="PAGE_SIZE" :total="total" />

    <MemoryEditDialog v-model:open="editOpen" :entry="editing" :saving="saving" @confirm="saveEdit" />

    <DeleteConfirmDialog
      v-model:open="deleteOpen"
      title="删除记忆"
      description="删除后助手不会再记得这件事，确定删除吗？"
      confirm-text="删除"
      :loading="deleteLoading"
      @confirm="confirmDelete"
    />
  </div>
</template>
