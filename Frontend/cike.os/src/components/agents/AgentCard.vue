<script setup lang="ts">
import type { AgentItemDto } from '@/api'
import { MessageSquare, Pencil, Trash } from '@lucide/vue'
import { Button } from '@/components/ui/button'
import { Card, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import { formatDateTime } from '@/lib/format'

/** Agent 列表的一张卡片：名称 + 两行以内的描述，底部一行是更新时间与对话 / 编辑 / 删除 */
defineProps<{
  item: AgentItemDto
  /** 详情请求进行中：编辑按钮禁用，防重入 */
  editBusy?: boolean
}>()

const emit = defineEmits<{
  edit: [item: AgentItemDto]
  remove: [item: AgentItemDto]
  chat: [item: AgentItemDto]
}>()
</script>

<template>
  <Card>
    <CardHeader>
      <CardTitle class="text-base">{{ item.name }}</CardTitle>
      <p class="text-muted-foreground line-clamp-2 text-sm">{{ item.description || '—' }}</p>
    </CardHeader>
    <!-- mt-auto：同行卡片等高时 footer 贴底，标题 / 描述留在顶部 -->
    <CardFooter class="mt-auto justify-between gap-2">
      <span class="text-muted-foreground text-xs">更新于 {{ formatDateTime(item.updatedAt) }}</span>
      <div class="flex gap-1">
        <Button size="sm" variant="ghost" @click="emit('chat', item)">
          <MessageSquare />
          对话
        </Button>
        <Button size="sm" variant="ghost" :disabled="editBusy" @click="emit('edit', item)">
          <Pencil />
          编辑
        </Button>
        <Button size="sm" variant="ghost" @click="emit('remove', item)">
          <Trash />
          删除
        </Button>
      </div>
    </CardFooter>
  </Card>
</template>
