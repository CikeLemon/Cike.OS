<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { MemoryEntryItemDto, MemoryType } from '@/api'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Switch } from '@/components/ui/switch'
import FormField from '@/components/shared/FormField.vue'
import TextAreaInput from '@/components/shared/TextAreaInput.vue'
import { MEMORY_TYPE, MEMORY_TYPE_OPTIONS } from '@/lib/conversation'

const open = defineModel<boolean>('open', { default: false })

const props = defineProps<{
  entry: MemoryEntryItemDto | null
  saving: boolean
}>()

const emit = defineEmits<{
  (e: 'confirm', value: { type: MemoryType; content: string; isPinned: boolean }): void
}>()

const type = ref<MemoryType>(MEMORY_TYPE.User)
const content = ref('')
const isPinned = ref(false)
const error = ref('')

watch(open, (value) => {
  if (!value) return
  type.value = props.entry?.type ?? MEMORY_TYPE.User
  content.value = props.entry?.content ?? ''
  isPinned.value = props.entry?.isPinned ?? false
  error.value = ''
})

const typeValue = computed({
  get: () => String(type.value),
  set: (value: string) => {
    type.value = Number(value) as MemoryType
  },
})

function submit() {
  const text = content.value.trim()
  if (!text) {
    error.value = '内容不能为空'
    return
  }

  emit('confirm', { type: type.value, content: text, isPinned: isPinned.value })
}
</script>

<template>
  <Dialog v-model:open="open">
    <DialogContent class="sm:max-w-lg">
      <DialogHeader>
        <DialogTitle>编辑记忆</DialogTitle>
        <DialogDescription>记忆会在以后的对话里提供给助手作为背景。</DialogDescription>
      </DialogHeader>

      <form id="memory-edit-form" class="grid gap-4" @submit.prevent="submit">
        <FormField label="类型" for="memory-type">
          <Select v-model="typeValue">
            <SelectTrigger id="memory-type" class="w-full">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem v-for="option in MEMORY_TYPE_OPTIONS" :key="option.value" :value="String(option.value)">
                {{ option.label }}
              </SelectItem>
            </SelectContent>
          </Select>
        </FormField>

        <FormField label="内容" for="memory-content" :error="error">
          <TextAreaInput id="memory-content" v-model="content" class="min-h-28" />
        </FormField>

        <FormField label="置顶" for="memory-pinned" hint="置顶的记忆优先提供给助手作为背景">
          <Switch id="memory-pinned" v-model="isPinned" />
        </FormField>
      </form>

      <DialogFooter>
        <Button type="button" variant="outline" :disabled="saving" @click="open = false">取消</Button>
        <Button type="submit" form="memory-edit-form" :disabled="saving">保存</Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
