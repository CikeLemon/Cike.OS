<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { Plus, Search } from '@lucide/vue'
import { toast } from 'vue-sonner'
import type { UserToolPackageItemDto } from '@/api'
import { deleteApiV1UserToolPackagesById, getApiV1UserToolPackagesPagedList } from '@/api'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import DeleteConfirmDialog from '@/components/shared/DeleteConfirmDialog.vue'
import ListPagination from '@/components/shared/ListPagination.vue'
import TextInput from '@/components/shared/TextInput.vue'
import InstallPackageDialog from '@/components/user-tools/InstallPackageDialog.vue'
import UserToolPackageCard from '@/components/user-tools/UserToolPackageCard.vue'
import { getErrorMessage } from '@/lib/errors'

const PAGE_SIZE = 12

const router = useRouter()

const items = ref<UserToolPackageItemDto[]>([])
const total = ref(0)
const page = ref(1)
const loading = ref(false)
const keyword = reactive({ input: '', active: '' })

const installOpen = ref(false)
const uninstalling = ref<UserToolPackageItemDto | null>(null)
const uninstallOpen = ref(false)
const uninstallLoading = ref(false)

async function load() {
  loading.value = true
  const { data, error } = await getApiV1UserToolPackagesPagedList({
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

function openDetail(item: UserToolPackageItemDto) {
  if (item.id) router.push(`/user-tools/${item.id}`)
}

function askUninstall(item: UserToolPackageItemDto) {
  uninstalling.value = item
  uninstallOpen.value = true
}

async function confirmUninstall() {
  const id = uninstalling.value?.id
  if (!id) return
  uninstallLoading.value = true
  const { error } = await deleteApiV1UserToolPackagesById({ path: { id } })
  uninstallLoading.value = false
  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }
  toast.success('已卸载')
  uninstallOpen.value = false
  uninstalling.value = null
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
        <TextInput v-model="keyword.input" placeholder="按名称或编码检索" class="pl-8" @keydown.enter="search" />
      </div>
      <Button variant="outline" @click="search">检索</Button>
      <Button class="ml-auto" @click="installOpen = true">
        <Plus />
        安装工具包
      </Button>
    </div>

    <div v-if="loading" class="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
      <Skeleton v-for="i in 6" :key="i" class="h-40" />
    </div>
    <div
      v-else-if="items.length === 0"
      class="text-muted-foreground grid gap-3 rounded-lg border border-dashed px-6 py-16 text-center text-sm"
    >
      <span>{{ keyword.active ? '没有匹配的工具包' : '还没安装工具包' }}</span>
      <Button v-if="!keyword.active" variant="outline" class="mx-auto" @click="installOpen = true">安装工具包</Button>
    </div>
    <div v-else class="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
      <UserToolPackageCard
        v-for="item in items"
        :key="item.id"
        :tool-package="item"
        :busy="uninstallLoading && uninstalling?.id === item.id"
        @open="openDetail"
        @uninstall="askUninstall"
      />
    </div>

    <ListPagination v-model:page="page" :page-size="PAGE_SIZE" :total="total" @update:page="load" />

    <InstallPackageDialog v-model:open="installOpen" @installed="load" />
    <DeleteConfirmDialog
      v-model:open="uninstallOpen"
      title="卸载工具包"
      confirm-text="卸载"
      :description="`确定卸载「${uninstalling?.name ?? ''}」吗？你为包内工具填的参数值会一起清掉。`"
      :loading="uninstallLoading"
      @confirm="confirmUninstall"
    />
  </div>
</template>
