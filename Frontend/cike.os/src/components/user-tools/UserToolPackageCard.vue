<script setup lang="ts">
import type { UserToolPackageItemDto } from '@/api'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import ToolPackageIcon from '@/components/tool-packages/ToolPackageIcon.vue'
import { formatDateTime } from '@/lib/format'

const props = defineProps<{
  toolPackage: UserToolPackageItemDto
  busy?: boolean
}>()

const emit = defineEmits<{
  (e: 'open', toolPackage: UserToolPackageItemDto): void
  (e: 'uninstall', toolPackage: UserToolPackageItemDto): void
}>()
</script>

<template>
  <Card class="cursor-pointer" @click="emit('open', props.toolPackage)">
    <CardHeader>
      <CardTitle class="flex min-w-0 items-center gap-2 text-base">
        <ToolPackageIcon :name="toolPackage.icon" class="text-muted-foreground size-4 shrink-0" />
        <span class="truncate">{{ toolPackage.name }}</span>
      </CardTitle>
      <CardAction>
        <span class="text-muted-foreground font-mono text-xs">{{ toolPackage.code }}</span>
      </CardAction>
    </CardHeader>
    <CardContent class="grid gap-1">
      <p class="text-muted-foreground line-clamp-2 text-sm">{{ toolPackage.description || '暂无描述' }}</p>
      <p class="text-muted-foreground text-xs">
        {{ toolPackage.toolCount ?? 0 }} 个工具 · 已启用 {{ toolPackage.enabledCount ?? 0 }}
      </p>
    </CardContent>
    <CardFooter class="mt-auto justify-between border-t pt-4" @click.stop>
      <span class="text-muted-foreground text-xs">更新于 {{ formatDateTime(toolPackage.updatedAt) }}</span>
      <Button variant="ghost" size="sm" class="text-muted-foreground" :disabled="busy" @click="emit('uninstall', props.toolPackage)">
        卸载
      </Button>
    </CardFooter>
  </Card>
</template>
