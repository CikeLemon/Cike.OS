<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import type { UserToolItemDto } from '@/api'
import { putApiV1UserToolsById } from '@/api'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import ToolParameterFields from './ToolParameterFields.vue'
import { getErrorMessage } from '@/lib/errors'
import { toParameterForm, toUpdateDto, validateParameterForm, type ParameterValues } from '@/lib/user-tool'

const open = defineModel<boolean>('open', { default: false })

const props = defineProps<{
  tool?: UserToolItemDto | null
  /** 保存后要落到的启用状态；不传表示沿用当前状态（详情页「编辑」入口） */
  targetEnabled?: boolean | null
}>()

const emit = defineEmits<{
  (e: 'saved'): void
}>()

const form = ref<ParameterValues>({})
const saving = ref(false)
const errors = computed(() => validateParameterForm(props.tool?.parameters, form.value))
const invalid = computed(() => Object.keys(errors.value).length > 0)

watch(open, (value) => {
  if (!value) return
  form.value = toParameterForm(props.tool?.parameters, props.tool?.values)
})

async function save() {
  const toolId = props.tool?.toolId
  if (!toolId || invalid.value) return

  saving.value = true
  const { error } = await putApiV1UserToolsById({
    path: { id: toolId },
    body: toUpdateDto(props.targetEnabled ?? props.tool?.enabled ?? false, form.value),
  })
  saving.value = false

  if (error) {
    toast.error(await getErrorMessage(error))
    return
  }

  toast.success('已保存')
  open.value = false
  emit('saved')
}
</script>

<template>
  <Dialog v-model:open="open">
    <DialogContent class="sm:max-w-lg">
      <DialogHeader>
        <DialogTitle>配置参数 · {{ tool?.name }}</DialogTitle>
        <DialogDescription>参数值只对你自己生效，必填项填完才能保存。</DialogDescription>
      </DialogHeader>

      <form id="user-tool-parameter-form" class="grid content-start gap-4" @submit.prevent="save">
        <ToolParameterFields v-model="form" :parameters="tool?.parameters" :errors="errors" />
      </form>

      <DialogFooter>
        <Button type="button" variant="outline" :disabled="saving" @click="open = false">取消</Button>
        <Button type="submit" form="user-tool-parameter-form" :disabled="saving || invalid">保存</Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
