<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { Plus, Search } from '@lucide/vue'
import { toast } from 'vue-sonner'
import type { ModelProviderDetailDto, ModelProviderItemDto } from '@/api'
import { deleteApiV1ModelProvidersById, getApiV1ModelProvidersById, getApiV1ModelProvidersPagedList } from '@/api'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import ModelProviderCard from '@/components/model-providers/ModelProviderCard.vue'
import ModelProviderFormDialog from '@/components/model-providers/ModelProviderFormDialog.vue'
import DeleteConfirmDialog from '@/components/shared/DeleteConfirmDialog.vue'
import ListPagination from '@/components/shared/ListPagination.vue'
import TextInput from '@/components/shared/TextInput.vue'
import { getErrorMessage } from '@/lib/errors'

const PAGE_SIZE = 12

const items = ref<ModelProviderItemDto[]>([])
const total = ref(0)
const page = ref(1)
const loading = ref(false)
const keyword = reactive({ input: '', active: '' })

const dialogOpen = ref(false)
const editing = ref<ModelProviderDetailDto | null>(null)
const openingId = ref<string | null>(null)

const deleteOpen = ref(false)
const deleting = ref<ModelProviderItemDto | null>(null)
const deleteLoading = ref(false)

async function load() {
  loading.value = true
  const { data, error } = await getApiV1ModelProvidersPagedList({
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

function openCreate() {
  editing.value = null
  dialogOpen.value = true
}

async function openEdit(item: ModelProviderItemDto) {
  const id = item.id
  if (!id) return
  openingId.value = id
  const { data, error } = await getApiV1ModelProvidersById({ path: { id } })
  openingId.value = null
  if (error || !data) {
    toast.error(await getErrorMessage(error))
    return
  }
  editing.value = data
  dialogOpen.value = true
}

function askDelete(item: ModelProviderItemDto) {
  deleting.value = item
  deleteOpen.value = true
}

async function confirmDelete() {
  if (!deleting.value?.id) return
  deleteLoading.value = true
  const { error } = await deleteApiV1ModelProvidersById({ path: { id: deleting.value.id } })
  deleteLoading.value = false
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }
  toast.success('已删除')
  if (items.value.length === 1 && page.value > 1) page.value -= 1
  load()
}

onMounted(load)
</script>

<template>
  <div class="grid gap-4 p-6">
    <div class="flex flex-wrap items-center gap-2">
      <div class="relative w-full max-w-xs">
        <Search class="text-muted-foreground absolute top-1/2 left-2.5 size-4 -translate-y-1/2" />
        <TextInput v-model="keyword.input" placeholder="按名称检索" class="pl-8" @keydown.enter="search" />
      </div>
      <Button variant="outline" @click="search">检索</Button>
      <Button class="ml-auto" @click="openCreate">
        <Plus />
        新建提供方
      </Button>
    </div>

    <div v-if="loading" class="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
      <Skeleton v-for="i in 6" :key="i" class="h-40" />
    </div>
    <div v-else-if="items.length === 0" class="text-muted-foreground rounded-lg border border-dashed px-6 py-16 text-center text-sm">
      暂无模型提供方
    </div>
    <div v-else class="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
      <ModelProviderCard
        v-for="item in items"
        :key="item.id"
        :provider="item"
        :busy="openingId === item.id"
        @edit="openEdit"
        @delete="askDelete"
      />
    </div>

    <ListPagination v-model:page="page" :page-size="PAGE_SIZE" :total="total" @update:page="load" />

    <ModelProviderFormDialog v-model:open="dialogOpen" :provider="editing" @saved="load" />
    <DeleteConfirmDialog
      v-model:open="deleteOpen"
      title="删除模型提供方"
      :description="`「${deleting?.name ?? ''}」及其下的模型将一并删除，确定继续吗？`"
      :loading="deleteLoading"
      @confirm="confirmDelete"
    />
  </div>
</template>
