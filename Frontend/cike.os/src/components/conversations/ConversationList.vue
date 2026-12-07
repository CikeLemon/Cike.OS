<script setup lang="ts">
import { Ellipsis, MessageSquare } from '@lucide/vue'
import type { ConversationItemDto } from '@/api'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { formatDateTime } from '@/lib/format'

defineProps<{
  items: ConversationItemDto[]
  activeId: string | null
}>()

const emit = defineEmits<{
  (e: 'select', id: string): void
  (e: 'rename', item: ConversationItemDto): void
  (e: 'delete', item: ConversationItemDto): void
}>()
</script>

<template>
  <nav class="grid gap-1 px-2" aria-label="会话列表">
    <div
      v-for="item in items"
      :key="item.id"
      class="group hover:bg-accent flex items-center gap-1 rounded-md pr-1"
      :class="item.id === activeId ? 'bg-accent' : ''"
    >
      <button
        type="button"
        class="flex min-w-0 flex-1 flex-col items-start gap-0.5 px-2 py-2 text-left"
        :title="item.title || '新对话'"
        @click="item.id && emit('select', item.id)"
      >
        <span class="flex w-full items-center gap-1.5">
          <MessageSquare class="text-muted-foreground size-4 shrink-0" />
          <span class="min-w-0 flex-1 truncate text-sm">{{ item.title || '新对话' }}</span>
        </span>
        <span class="text-muted-foreground flex items-center gap-1.5 text-xs">
          <span>{{ formatDateTime(item.updatedAt) }}</span>
          <Badge v-if="item.hasPendingApproval" variant="outline" class="px-1 py-0 text-[10px]">等待确认</Badge>
        </span>
      </button>

      <DropdownMenu>
        <DropdownMenuTrigger as-child>
          <Button variant="ghost" size="icon-xs" class="opacity-0 group-hover:opacity-100 focus-visible:opacity-100" title="更多操作">
            <Ellipsis />
            <span class="sr-only">更多操作</span>
          </Button>
        </DropdownMenuTrigger>
        <DropdownMenuContent align="start">
          <DropdownMenuItem @click="emit('rename', item)">重命名</DropdownMenuItem>
          <DropdownMenuItem variant="destructive" @click="emit('delete', item)">删除</DropdownMenuItem>
        </DropdownMenuContent>
      </DropdownMenu>
    </div>
  </nav>
</template>
