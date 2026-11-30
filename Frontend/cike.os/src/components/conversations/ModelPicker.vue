<script setup lang="ts">
import type { ModelProviderItemDto } from '@/api'
import { Check, ChevronsUpDown, Cpu, Sparkles } from '@lucide/vue'
import { Label } from '@/components/ui/label'
import { Command, CommandEmpty, CommandGroup, CommandInput, CommandItem, CommandList } from '@/components/ui/command'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import { RadioGroup, RadioGroupItem } from '@/components/ui/radio-group'
import { computed, ref } from 'vue'
import { EFFORT_PICK_OPTIONS, type EffortValue } from '@/lib/conversation'

/**
 * 输入框右下角的「提供方 · 模型」按钮：弹层两栏（左提供方、右模型，当前项打勾）+ 底部思考强度四选一。
 * 会话内随时切换，选择由父级记到 localStorage。
 */
const props = defineProps<{
  providers: ModelProviderItemDto[]
  providerId: string | null
  modelName: string | null
  effort: EffortValue | undefined
}>()
const emit = defineEmits<{
  'update:providerId': [value: string]
  'update:modelName': [value: string]
  'update:effort': [value: EffortValue | undefined]
}>()

const open = ref(false)
const activeProvider = computed(() => props.providers.find(x => x.id === props.providerId) ?? null)
const buttonLabel = computed(() => {
  if (!activeProvider.value) return '选择模型'
  return `${activeProvider.value.name ?? ''} · ${props.modelName ?? ''}`
})

function pickProvider(provider: ModelProviderItemDto) {
  if (!provider.id) return
  emit('update:providerId', provider.id)
  const first = provider.modelNames?.[0]
  if (first) emit('update:modelName', first)
}

function onEffortChange(value: unknown) {
  const text = String(value ?? '')
  emit('update:effort', text === '' ? undefined : (Number(text) as EffortValue))
}
</script>

<template>
  <Popover v-model:open="open">
    <PopoverTrigger as-child>
      <button type="button" class="text-muted-foreground hover:bg-accent inline-flex max-w-56 items-center gap-1 rounded-md px-2 py-1 text-xs">
        <Cpu class="size-3.5 shrink-0" />
        <span class="truncate">{{ buttonLabel }}</span>
        <ChevronsUpDown class="size-3.5 shrink-0" />
      </button>
    </PopoverTrigger>
    <PopoverContent align="end" side="top" class="w-[26rem] p-0">
      <div class="flex">
        <Command class="w-36 border-r">
          <CommandList>
            <CommandEmpty>没有提供方</CommandEmpty>
            <CommandGroup>
              <CommandItem
                v-for="provider in providers"
                :key="provider.id"
                :value="provider.id ?? ''"
                :class="provider.id === providerId && 'bg-accent'"
                @select="pickProvider(provider)"
              >
                <span class="truncate">{{ provider.name }}</span>
              </CommandItem>
            </CommandGroup>
          </CommandList>
        </Command>
        <Command v-if="activeProvider" class="flex-1">
          <CommandInput placeholder="搜索模型" />
          <CommandList>
            <CommandEmpty>该提供方下没有匹配的模型</CommandEmpty>
            <CommandGroup>
              <CommandItem v-for="name in activeProvider.modelNames ?? []" :key="name" :value="name" @select="emit('update:modelName', name)">
                <span class="truncate">{{ name }}</span>
                <Check v-if="name === modelName" class="ml-auto size-4" />
              </CommandItem>
            </CommandGroup>
          </CommandList>
        </Command>
      </div>
      <div class="border-t px-3 py-2">
        <Label class="text-muted-foreground mb-2 flex items-center gap-1 text-xs"><Sparkles class="size-3" />思考强度</Label>
        <RadioGroup
          :model-value="String(effort ?? '')"
          class="flex gap-3"
          @update:model-value="onEffortChange"
        >
          <label v-for="option in EFFORT_PICK_OPTIONS" :key="String(option.value ?? '')" class="flex items-center gap-1 text-xs">
            <RadioGroupItem :value="String(option.value ?? '')" />
            {{ option.label }}
          </label>
        </RadioGroup>
      </div>
    </PopoverContent>
  </Popover>
</template>
