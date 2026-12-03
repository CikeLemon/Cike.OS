<script setup lang="ts">
import { Plus, Trash2 } from '@lucide/vue'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import TextInput from '@/components/shared/TextInput.vue'
import { newParameterRow, type ParameterRow } from '@/lib/tool-form'

const rows = defineModel<ParameterRow[]>({ default: () => [] })

function addRow() {
  rows.value = [...rows.value, newParameterRow()]
}

function removeRow(row: ParameterRow) {
  rows.value = rows.value.filter(item => item.key !== row.key)
}
</script>

<template>
  <div class="grid gap-2">
    <Table v-if="rows.length > 0">
      <TableHeader>
        <TableRow>
          <TableHead class="w-1/5">编码</TableHead>
          <TableHead class="w-1/5">名称</TableHead>
          <TableHead>描述</TableHead>
          <TableHead class="w-16 text-center">必填</TableHead>
          <TableHead class="w-16 text-center">敏感</TableHead>
          <TableHead class="w-12" />
        </TableRow>
      </TableHeader>
      <TableBody>
        <TableRow v-for="row in rows" :key="row.key">
          <TableCell class="py-1.5">
            <TextInput v-model="row.code" placeholder="如：api_key" class="font-mono text-xs" />
          </TableCell>
          <TableCell class="py-1.5">
            <TextInput v-model="row.name" placeholder="如：密钥" />
          </TableCell>
          <TableCell class="py-1.5">
            <TextInput v-model="row.description" placeholder="可选" />
          </TableCell>
          <TableCell class="py-1.5 text-center">
            <Checkbox :model-value="row.required" @update:model-value="row.required = Boolean($event)" />
          </TableCell>
          <TableCell class="py-1.5 text-center">
            <Checkbox :model-value="row.sensitive" @update:model-value="row.sensitive = Boolean($event)" />
          </TableCell>
          <TableCell class="py-1.5 text-right">
            <Button type="button" variant="ghost" size="icon-sm" @click="removeRow(row)">
              <Trash2 class="text-muted-foreground" />
              <span class="sr-only">删除</span>
            </Button>
          </TableCell>
        </TableRow>
      </TableBody>
    </Table>
    <p v-else class="text-muted-foreground text-xs">暂无参数，运行时由用户填写参数值</p>
    <div>
      <Button type="button" variant="outline" size="sm" @click="addRow">
        <Plus />
        添加参数
      </Button>
    </div>
  </div>
</template>
