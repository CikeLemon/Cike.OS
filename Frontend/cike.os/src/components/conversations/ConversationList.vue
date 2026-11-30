<script setup lang="ts">
import { Ellipsis, MessageSquarePlus, Pencil, Trash } from '@lucide/vue'
import type { ConversationItemDto } from '@/api'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'

/** 左侧会话列表：「+ 新对话」回到空态，下面「历史对话」小标题 + 会话列表（按更新时间倒序、滚到底加载下一页）；项上的 ⋯ 只有重命名 / 删除 */
defineProps<{
  items: ConversationItemDto[]
  activeId: string | null
  loading: boolean
  /** 空态（新建）时高亮「新对话」入口 */
  composingNew: boolean
}>()

const emit = defineEmits<{
  create: []
  select: [item: ConversationItemDto]
  rename: [item: ConversationItemDto]
  remove: [item: ConversationItemDto]
  'load-more': []
}>()

function onScroll(event: Event) {
  const element = event.target as HTMLElement
  if (element.scrollTop + element.clientHeight >= element.scrollHeight - 40) emit('load-more')
}
</script>

<template>
  <aside class="bg-background flex w-60 shrink-0 flex-col border-r">
    <div class="p-2">
      <Button :variant="composingNew ? 'secondary' : 'ghost'" class="w-full justify-start" @click="emit('create')">
        <MessageSquarePlus />
        新对话
      </Button>
    </div>
    <div class="flex-1 overflow-y-auto px-2 pb-2" @scroll="onScroll">
      <p class="text-muted-foreground px-2 pt-1 pb-1 text-xs font-medium">历史对话</p>
      <div v-if="loading" class="flex flex-col gap-1">
        <Skeleton v-for="i in 4" :key="i" class="h-9 rounded-md" />
      </div>
      <p v-else-if="items.length === 0" class="text-muted-foreground px-2 py-4 text-center text-xs">还没有会话，从右边开始吧</p>
      <ul v-else class="flex flex-col gap-0.5">
        <li v-for="item in items" :key="item.id" class="group relative">
          <button
            type="button"
            :class="cn('hover:bg-accent w-full rounded-md px-2 py-1.5 text-left text-sm', item.id === activeId && 'bg-accent')"
            @click="emit('select', item)"
          >
            <span class="block truncate">{{ item.title || '新对话' }}</span>
            <span class="text-muted-foreground block truncate text-xs">{{ item.agentName }}</span>
          </button>
          <DropdownMenu>
            <DropdownMenuTrigger as-child>
              <Button variant="ghost" size="icon" class="absolute top-1 right-1 size-7 opacity-0 group-hover:opacity-100">
                <Ellipsis />
              </Button>
            </DropdownMenuTrigger>
            <DropdownMenuContent align="start">
              <DropdownMenuItem @click="emit('rename', item)"><Pencil />重命名</DropdownMenuItem>
              <DropdownMenuItem class="text-destructive" @click="emit('remove', item)"><Trash />删除</DropdownMenuItem>
            </DropdownMenuContent>
          </DropdownMenu>
        </li>
      </ul>
    </div>
  </aside>
</template>
