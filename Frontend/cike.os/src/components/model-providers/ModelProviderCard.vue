<script setup lang="ts">
import type { ModelProviderItemDto } from '@/api'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import { formatDateTime } from '@/lib/format'
import { protocolLabel } from '@/lib/model-provider-protocol'

const props = defineProps<{
  provider: ModelProviderItemDto
  busy?: boolean
}>()

const emit = defineEmits<{
  (e: 'edit', provider: ModelProviderItemDto): void
  (e: 'delete', provider: ModelProviderItemDto): void
}>()
</script>

<template>
  <Card>
    <CardHeader>
      <CardTitle class="truncate text-base">{{ provider.name }}</CardTitle>
      <CardAction>
        <Badge variant="secondary">{{ protocolLabel(provider.protocol) }}</Badge>
      </CardAction>
    </CardHeader>
    <CardContent class="grid gap-1">
      <p class="text-muted-foreground truncate font-mono text-xs" :title="provider.baseUrl || undefined">{{ provider.baseUrl }}</p>
      <p class="text-muted-foreground text-xs">{{ provider.modelCount ?? 0 }} 个模型</p>
    </CardContent>
    <CardFooter class="mt-auto justify-between border-t pt-4">
      <span class="text-muted-foreground text-xs">更新于 {{ formatDateTime(provider.updatedAt) }}</span>
      <span class="flex items-center gap-1">
        <Button variant="ghost" size="sm" :disabled="busy" @click="emit('edit', props.provider)">编辑</Button>
        <Button variant="ghost" size="sm" class="text-muted-foreground" @click="emit('delete', props.provider)">删除</Button>
      </span>
    </CardFooter>
  </Card>
</template>
