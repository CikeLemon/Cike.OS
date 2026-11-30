<script setup lang="ts">
import type { AgentItemDto } from '@/api'
import { Bot, ChevronsUpDown } from '@lucide/vue'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Command, CommandEmpty, CommandGroup, CommandInput, CommandItem, CommandList } from '@/components/ui/command'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import { computed, ref } from 'vue'
import { splitAgentCards } from '@/lib/conversation'
import { cn } from '@/lib/utils'

/**
 * 新建会话时选 Agent：问候语下方、输入框上方一排卡片（前 5 个）+「更多」（可搜索的全部 Agent）。
 * 点卡片即选中；会话创建后这一行消失，Agent 不可更换。
 */
const props = defineProps<{ agents: AgentItemDto[]; modelValue: string | null }>()
const emit = defineEmits<{ 'update:modelValue': [value: string | null] }>()

const split = computed(() => splitAgentCards(props.agents))
const visible = computed(() => split.value.visible)
const more = computed(() => split.value.more)
const open = ref(false)

function pick(agent: AgentItemDto) {
  emit('update:modelValue', agent.id ?? null)
  open.value = false
}

// 卡片是可点击的 div：补上按钮语义与 Enter / 空格，键盘能选
function onKeydown(event: KeyboardEvent, agent: AgentItemDto) {
  if (event.key === 'Enter' || event.key === ' ') {
    event.preventDefault()
    pick(agent)
  }
}
</script>

<template>
  <div class="flex flex-wrap items-center gap-2">
    <Card
      v-for="agent in visible"
      :key="agent.id"
      :class="cn('cursor-pointer px-3 py-2 transition-colors', agent.id === modelValue ? 'border-primary' : 'hover:border-primary/50')"
      role="button"
      tabindex="0"
      :aria-pressed="agent.id === modelValue"
      @click="pick(agent)"
      @keydown="onKeydown($event, agent)"
    >
      <div class="flex items-center gap-2">
        <Bot class="text-muted-foreground size-4 shrink-0" />
        <div class="min-w-0">
          <p class="truncate text-sm font-medium">{{ agent.name }}</p>
          <p class="text-muted-foreground truncate text-xs">{{ agent.description || '—' }}</p>
        </div>
      </div>
    </Card>
    <Popover v-if="more.length > 0" v-model:open="open">
      <PopoverTrigger as-child>
        <Button variant="outline" size="sm" class="h-full">
          更多
          <ChevronsUpDown />
        </Button>
      </PopoverTrigger>
      <PopoverContent align="start" class="w-72 p-0">
        <Command>
          <CommandInput placeholder="搜索 Agent" />
          <CommandList>
            <CommandEmpty>没有匹配的 Agent</CommandEmpty>
            <CommandGroup>
              <CommandItem v-for="agent in agents" :key="agent.id" :value="agent.id ?? ''" @select="pick(agent)">
                <Bot class="text-muted-foreground size-4" />
                <span class="truncate">{{ agent.name }}</span>
                <span class="text-muted-foreground ml-auto truncate text-xs">{{ agent.description }}</span>
              </CommandItem>
            </CommandGroup>
          </CommandList>
        </Command>
      </PopoverContent>
    </Popover>
  </div>
</template>
