<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import type { ToolPackageDetailDto } from '@/api'
import { postApiV1ToolPackages, putApiV1ToolPackagesById } from '@/api'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import FormField from '@/components/shared/FormField.vue'
import TextAreaInput from '@/components/shared/TextAreaInput.vue'
import TextInput from '@/components/shared/TextInput.vue'
import IconPicker from './IconPicker.vue'
import { getErrorDetails } from '@/lib/errors'
import {
  createEmptyPackageForm,
  packageDetailToForm,
  packageFormToCreateDto,
  packageFormToUpdateDto,
  validatePackageForm,
  type ToolPackageForm,
} from '@/lib/tool-package-form'

const open = defineModel<boolean>('open', { default: false })

const props = defineProps<{
  toolPackage?: ToolPackageDetailDto | null
}>()

const emit = defineEmits<{
  (e: 'saved', id?: string): void
}>()

const form = reactive<ToolPackageForm>(createEmptyPackageForm())
const showErrors = ref(false)
const serverErrors = ref<Record<string, string>>({})
const saving = ref(false)
const allErrors = computed(() => ({ ...validatePackageForm(form, !props.toolPackage), ...serverErrors.value }))
const errors = computed<Record<string, string>>(() => (showErrors.value ? allErrors.value : {}))

watch(open, (value) => {
  if (!value) return
  Object.assign(form, props.toolPackage ? packageDetailToForm(props.toolPackage) : createEmptyPackageForm())
  showErrors.value = false
  serverErrors.value = {}
})

async function save() {
  showErrors.value = true
  serverErrors.value = {}
  if (Object.keys(errors.value).length > 0) return

  saving.value = true
  const result = props.toolPackage
    ? await putApiV1ToolPackagesById({ path: { id: props.toolPackage.id! }, body: packageFormToUpdateDto(form) })
    : await postApiV1ToolPackages({ body: packageFormToCreateDto(form) })
  saving.value = false

  if (result.error) {
    const details = await getErrorDetails(result.error)
    serverErrors.value = Object.fromEntries(Object.entries(details.errors).map(([key, messages]) => [key, messages[0]]))
    toast.error(details.message)
    return
  }

  toast.success(props.toolPackage ? '已保存' : '已新建')
  open.value = false
  emit('saved', props.toolPackage?.id ?? String(result.data))
}
</script>

<template>
  <Dialog v-model:open="open">
    <DialogContent class="sm:max-w-lg">
      <DialogHeader>
        <DialogTitle>{{ toolPackage ? '编辑工具包' : '新建工具包' }}</DialogTitle>
        <DialogDescription v-if="!toolPackage">编码创建后不可修改，技能文件按编码分目录存放。</DialogDescription>
      </DialogHeader>

      <form id="tool-package-form" class="grid gap-4 content-start" @submit.prevent="save">
        <FormField label="编码" for="package-code" :error="errors.code" :hint="toolPackage ? '创建后不可修改' : undefined">
          <TextInput id="package-code" v-model="form.code" :disabled="!!toolPackage" placeholder="如：office" />
        </FormField>
        <FormField label="名称" for="package-name" :error="errors.name">
          <TextInput id="package-name" v-model="form.name" placeholder="如：办公工具" />
        </FormField>
        <FormField label="图标" for="package-icon" :error="errors.icon">
          <IconPicker v-model="form.icon" />
        </FormField>
        <FormField label="描述" for="package-description" :error="errors.description">
          <TextAreaInput id="package-description" v-model="form.description" placeholder="可选" />
        </FormField>
      </form>

      <DialogFooter>
        <Button type="button" variant="outline" :disabled="saving" @click="open = false">取消</Button>
        <Button type="submit" form="tool-package-form" :disabled="saving">保存</Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
