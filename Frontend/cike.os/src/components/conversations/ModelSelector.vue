<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { Check, ChevronDown, ChevronLeft } from '@lucide/vue'
import { useRouter } from 'vue-router'
import type { ModelOptionItemDto, ModelProviderOptionItemDto } from '@/api'
import { Button } from '@/components/ui/button'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import { checkedProviderId, pickModel, type SelectedModel } from '@/lib/model-selector'

const props = defineProps<{
  options: ModelProviderOptionItemDto[]
}>()

const model = defineModel<SelectedModel | null>({ default: null })

const router = useRouter()
const open = ref(false)
// 提供商列表是否展开：展开时并排在模型面板左侧
const showProviders = ref(false)
// 模型面板当前展示的提供方
const browsedId = ref<string | null>(null)

const PROTOCOL_CHIP: Record<number, string> = { 1: 'OpenAI', 2: 'Anthropic', 3: 'Responses' }

const checkedId = computed(() => checkedProviderId(props.options, model.value))
const browsed = computed(() => props.options.find(option => option.id === browsedId.value) ?? null)

// 打开弹层默认展示带勾提供方的模型面板，提供商列表收起
watch(open, (value) => {
  if (value) {
    browsedId.value = checkedId.value
    showProviders.value = false
  }
})

function choose(group: ModelProviderOptionItemDto, item: ModelOptionItemDto) {
  model.value = pickModel(group, item)
  open.value = false
}

function manageModels() {
  open.value = false
  router.push('/model-providers')
}

function isSelected(group: ModelProviderOptionItemDto, item: ModelOptionItemDto): boolean {
  return model.value?.modelProviderId === group.id && model.value?.modelName === item.name
}
</script>

<template>
  <Popover v-model:open="open">
    <PopoverTrigger as-child>
      <Button
        type="button"
        variant="ghost"
        size="sm"
        class="ml-auto w-auto max-w-64 gap-1 border-0 px-2 text-xs shadow-none"
      >
        <span class="truncate">{{ model?.modelName || '选择模型' }}</span>
        <ChevronDown class="size-3.5 shrink-0" />
      </Button>
    </PopoverTrigger>
    <!-- w-auto 盖掉 PopoverContent 默认的 w-72：两列展开时容器随内容变宽，避免右列溢出视口 -->
    <PopoverContent align="end" class="flex w-auto p-0">
      <!-- 左列：提供商列表，点模型面板头部行后并排展开；点行只切换右列展示 -->
      <div v-if="showProviders" class="w-60 shrink-0 border-r p-1.5">
        <button
          v-for="option in options"
          :key="option.id ?? ''"
          type="button"
          class="hover:bg-accent flex w-full items-center gap-2 rounded-md px-2 py-2 text-left text-sm"
          @click="browsedId = option.id ?? null"
        >
          <span class="bg-muted flex size-5 shrink-0 items-center justify-center rounded text-xs">{{ (option.name ?? '').charAt(0) }}</span>
          <span class="min-w-0 flex-1 truncate">{{ option.name }}</span>
          <span class="bg-muted text-muted-foreground rounded px-1.5 py-0.5 text-[10px]">{{ PROTOCOL_CHIP[option.protocol ?? 0] ?? '' }}</span>
          <Check v-if="option.id === checkedId" class="size-4 shrink-0" />
        </button>
        <div class="mt-1 border-t pt-1">
          <button
            type="button"
            class="text-muted-foreground hover:bg-accent hover:text-foreground w-full rounded-md px-2 py-1.5 text-left text-xs"
            @click="manageModels"
          >
            管理模型
          </button>
        </div>
      </div>

      <!-- 右列：模型面板，弹层打开时的默认视图 -->
      <div v-if="browsed" class="w-72 shrink-0 p-1.5">
        <button
          type="button"
          class="hover:bg-accent flex w-full items-center gap-2 rounded-md px-2 py-2 text-left text-sm"
          @click="showProviders = !showProviders"
        >
          <span class="bg-muted flex size-5 shrink-0 items-center justify-center rounded text-xs">{{ (browsed.name ?? '').charAt(0) }}</span>
          <span class="min-w-0 flex-1 truncate">{{ browsed.name }}</span>
          <span class="bg-muted text-muted-foreground rounded px-1.5 py-0.5 text-[10px]">{{ PROTOCOL_CHIP[browsed.protocol ?? 0] ?? '' }}</span>
          <ChevronLeft class="text-muted-foreground size-3.5 shrink-0" />
        </button>
        <p class="text-muted-foreground px-2 pb-1 pt-2 text-xs">模型</p>
        <div class="max-h-96 overflow-y-auto">
          <button
            v-for="item in browsed.models ?? []"
            :key="item.name ?? ''"
            type="button"
            class="hover:bg-accent flex w-full items-center gap-2 rounded-md px-2 py-2 text-left text-sm"
            @click="choose(browsed, item)"
          >
            <span class="min-w-0 flex-1 truncate">{{ item.name }}</span>
            <span v-if="item.supportsImages" class="bg-muted text-muted-foreground rounded px-1.5 py-0.5 text-[10px]">视觉</span>
            <Check v-if="isSelected(browsed, item)" class="size-4 shrink-0" />
          </button>
        </div>
      </div>
    </PopoverContent>
  </Popover>
</template>
