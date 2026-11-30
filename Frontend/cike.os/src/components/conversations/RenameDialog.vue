<script setup lang="ts">
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { ref, watch } from 'vue'

/** 会话重命名的小对话框：标题非空、≤128 */
const props = defineProps<{ open: boolean; title: string; loading?: boolean }>()
const emit = defineEmits<{ 'update:open': [value: boolean]; confirm: [title: string] }>()

const draft = ref('')

watch(
  () => props.open,
  open => {
    if (open) draft.value = props.title
  },
)

function submit() {
  const title = draft.value.trim()
  if (!title || title.length > 128) return
  emit('confirm', title)
}
</script>

<template>
  <Dialog :open="open" @update:open="emit('update:open', $event)">
    <DialogContent class="sm:max-w-sm">
      <DialogHeader>
        <DialogTitle>重命名会话</DialogTitle>
        <DialogDescription class="sr-only">修改会话标题，保存后列表与头部同步更新。</DialogDescription>
      </DialogHeader>
      <Input v-model="draft" maxlength="128" placeholder="会话标题" @keydown.enter.prevent="submit" />
      <DialogFooter>
        <Button variant="outline" :disabled="loading" @click="emit('update:open', false)">取消</Button>
        <Button :disabled="loading || !draft.trim()" @click="submit">保存</Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
