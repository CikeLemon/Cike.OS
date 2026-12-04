<script setup lang="ts">
import { computed, ref } from 'vue'
import { Eye, EyeOff, Settings2 } from '@lucide/vue'
import type { ToolParameterDefinition, UserToolItemDto } from '@/api'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Switch } from '@/components/ui/switch'
import { toolTypeLabel } from '@/lib/tool-type'
import { parameterDisplay } from '@/lib/user-tool'

const props = defineProps<{
  tool: UserToolItemDto
  busy?: boolean
}>()

const emit = defineEmits<{
  (e: 'toggle', tool: UserToolItemDto, enabled: boolean): void
  (e: 'edit', tool: UserToolItemDto): void
}>()

const revealed = ref<Record<string, boolean>>({})

/** 参数定义字段可空，先规范成模板要的形状 */
const parameters = computed(() =>
  (props.tool.parameters ?? []).map(parameter => ({
    code: parameter.code ?? '',
    name: parameter.name ?? parameter.code ?? '',
    sensitive: parameter.sensitive === true,
    definition: parameter,
  })),
)

function display(code: string, definition: ToolParameterDefinition) {
  return parameterDisplay(definition, props.tool.values, revealed.value[code] === true)
}

function toggleRevealed(code: string) {
  revealed.value = { ...revealed.value, [code]: !revealed.value[code] }
}

function onToggle(enabled: boolean) {
  emit('toggle', props.tool, enabled)
}
</script>

<template>
  <div class="rounded-md border px-4 py-3">
    <div class="flex items-center gap-2">
      <span class="min-w-0 truncate font-medium" :title="tool.name ?? ''">{{ tool.name }}</span>
      <span class="text-muted-foreground max-w-[10rem] shrink-0 truncate font-mono text-xs" :title="tool.code ?? ''">
        {{ tool.code }}
      </span>
      <span class="ml-auto flex shrink-0 items-center gap-2">
        <Badge variant="outline">{{ toolTypeLabel(tool.type) }}</Badge>
        <Button v-if="parameters.length > 0" variant="ghost" size="sm" :disabled="busy" @click="emit('edit', props.tool)">
          <Settings2 />
          配置
        </Button>
        <Switch :model-value="tool.enabled === true" :disabled="busy" :aria-label="`启用 ${tool.name}`" @update:model-value="onToggle" />
      </span>
    </div>

    <p class="text-muted-foreground mt-1 line-clamp-1 text-sm" :title="tool.description ?? ''">
      {{ tool.description || '暂无描述' }}
    </p>

    <div v-if="parameters.length > 0" class="mt-2 flex flex-wrap gap-x-6 gap-y-1">
      <span v-for="parameter in parameters" :key="parameter.code" class="text-xs">
        <span class="text-muted-foreground">{{ parameter.name }}</span>
        <span
          class="ml-1.5 font-mono"
          :class="display(parameter.code, parameter.definition).filled ? '' : 'text-muted-foreground'"
        >
          {{ display(parameter.code, parameter.definition).text }}
        </span>
        <button
          v-if="parameter.sensitive && display(parameter.code, parameter.definition).filled"
          type="button"
          class="text-muted-foreground hover:text-foreground ml-1 inline-flex align-middle"
          @click="toggleRevealed(parameter.code)"
        >
          <EyeOff v-if="revealed[parameter.code]" class="size-3" />
          <Eye v-else class="size-3" />
          <span class="sr-only">显示明文</span>
        </button>
      </span>
    </div>
  </div>
</template>
