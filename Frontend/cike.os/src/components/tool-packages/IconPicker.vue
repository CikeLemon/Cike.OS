<script setup lang="ts">
import { ref } from 'vue'
import { ChevronDown } from '@lucide/vue'
import { Button } from '@/components/ui/button'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import ToolPackageIcon from './ToolPackageIcon.vue'
import { PACKAGE_ICON_NAMES } from '@/lib/package-icons'

const model = defineModel<string>({ default: '' })
const open = ref(false)

function select(name: string) {
  model.value = name
  open.value = false
}
</script>

<template>
  <Popover v-model:open="open">
    <PopoverTrigger as-child>
      <Button type="button" variant="outline" class="w-full justify-between">
        <span class="flex items-center gap-2">
          <ToolPackageIcon :name="model" class="size-4" />
          <span class="text-muted-foreground">{{ model || '选择图标' }}</span>
        </span>
        <ChevronDown class="size-4 opacity-50" />
      </Button>
    </PopoverTrigger>
    <PopoverContent align="start" class="grid w-72 grid-cols-8 gap-1 p-2">
      <button
        v-for="name in PACKAGE_ICON_NAMES"
        :key="name"
        type="button"
        class="hover:bg-accent flex size-8 items-center justify-center rounded-sm"
        :class="name === model && 'bg-accent'"
        :title="name"
        @click="select(name)"
      >
        <ToolPackageIcon :name="name" class="size-4" />
      </button>
    </PopoverContent>
  </Popover>
</template>
