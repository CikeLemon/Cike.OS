<script setup lang="ts">
import { ref, watch } from 'vue'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import FormField from '@/components/shared/FormField.vue'
import TextInput from '@/components/shared/TextInput.vue'

const open = defineModel<boolean>('open', { default: false })

const props = defineProps<{
  title: string
  saving: boolean
}>()

const emit = defineEmits<{
  (e: 'confirm', title: string): void
}>()

const draft = ref('')
const error = ref('')

watch(open, (value) => {
  if (!value) return
  draft.value = props.title
  error.value = ''
})

function submit() {
  const title = draft.value.trim()
  if (!title) {
    error.value = '请填写名称'
    return
  }

  emit('confirm', title)
}
</script>

<template>
  <Dialog v-model:open="open">
    <DialogContent class="sm:max-w-sm">
      <DialogHeader>
        <DialogTitle>重命名会话</DialogTitle>
        <DialogDescription>名称只用于在会话列表里辨认，不影响对话内容。</DialogDescription>
      </DialogHeader>

      <form id="conversation-rename-form" class="grid gap-2" @submit.prevent="submit">
        <FormField label="名称" for="conversation-title" :error="error">
          <TextInput id="conversation-title" v-model="draft" />
        </FormField>
      </form>

      <DialogFooter>
        <Button type="button" variant="outline" :disabled="saving" @click="open = false">取消</Button>
        <Button type="submit" form="conversation-rename-form" :disabled="saving">保存</Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
