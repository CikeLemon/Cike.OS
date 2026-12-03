<script setup lang="ts">
import { FileArchive, Globe, Terminal } from '@lucide/vue'
import type { ToolType } from '@/api'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { TOOL_TYPE } from '@/lib/tool-type'

const open = defineModel<boolean>('open', { default: false })

const emit = defineEmits<{
  (e: 'select', type: ToolType): void
}>()

const options: { value: ToolType; label: string; hint: string; icon: typeof FileArchive }[] = [
  { value: TOOL_TYPE.Skill, label: '技能', hint: '上传一个技能压缩包，Agent 按 SKILL.md 使用', icon: FileArchive },
  { value: TOOL_TYPE.HttpMcp, label: 'HTTP MCP', hint: '连接一个远程 MCP 服务（HTTP / SSE）', icon: Globe },
  { value: TOOL_TYPE.StdioMcp, label: 'STDIO MCP', hint: '在服务器上以本地进程方式启动 MCP 服务', icon: Terminal },
]

function select(type: ToolType) {
  open.value = false
  emit('select', type)
}
</script>

<template>
  <Dialog v-model:open="open">
    <DialogContent class="sm:max-w-lg">
      <DialogHeader>
        <DialogTitle>选择工具类型</DialogTitle>
        <DialogDescription>类型创建后不可修改，选好后再填写表单。</DialogDescription>
      </DialogHeader>
      <div class="grid gap-2">
        <Button
          v-for="option in options"
          :key="option.value"
          type="button"
          variant="outline"
          class="h-auto justify-start gap-3 px-4 py-3 text-left"
          @click="select(option.value)"
        >
          <component :is="option.icon" class="text-muted-foreground size-5 shrink-0" />
          <span class="grid gap-0.5">
            <span class="text-sm font-medium">{{ option.label }}</span>
            <span class="text-muted-foreground text-xs font-normal">{{ option.hint }}</span>
          </span>
        </Button>
      </div>
    </DialogContent>
  </Dialog>
</template>
