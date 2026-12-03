<script setup lang="ts">
import type { ToolPackageItemDto } from '@/api'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import ToolPackageIcon from './ToolPackageIcon.vue'
import { formatDateTime } from '@/lib/format'

const props = defineProps<{
  toolPackage: ToolPackageItemDto
  busy?: boolean
}>()

const emit = defineEmits<{
  (e: 'open', toolPackage: ToolPackageItemDto): void
  (e: 'edit', toolPackage: ToolPackageItemDto): void
  (e: 'delete', toolPackage: ToolPackageItemDto): void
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
      <p class="text-muted-foreground text-xs">{{ toolPackage.toolCount ?? 0 }} 个工具</p>
    </CardContent>
    <CardFooter class="mt-auto justify-between border-t pt-4" @click.stop>
      <span class="text-muted-foreground text-xs">更新于 {{ formatDateTime(toolPackage.updatedAt) }}</span>
      <span class="flex items-center gap-1">
        <Button variant="ghost" size="sm" :disabled="busy" @click="emit('edit', props.toolPackage)">编辑</Button>
        <Button variant="ghost" size="sm" class="text-muted-foreground" @click="emit('delete', props.toolPackage)">删除</Button>
      </span>
    </CardFooter>
  </Card>
</template>
