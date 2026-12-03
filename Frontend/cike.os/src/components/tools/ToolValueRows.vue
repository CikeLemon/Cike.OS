<script setup lang="ts">
import { Braces, Plus, Trash2, Type } from '@lucide/vue'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import TextInput from '@/components/shared/TextInput.vue'
import type { ParameterRow } from '@/lib/tool-form'
import { TOOL_VALUE_TYPE, emptyToolValueRow, type ToolValueRow } from '@/lib/tool-value'

defineProps<{
  parameters: ParameterRow[]
  keyPlaceholder?: string
}>()

const rows = defineModel<ToolValueRow[]>({ default: () => [] })

function addRow() {
  rows.value = [...rows.value, emptyToolValueRow()]
}

function removeRow(row: ToolValueRow) {
  rows.value = rows.value.filter(item => item.key !== row.key)
}

function setType(row: ToolValueRow, type: ToolValueRow['valueType']) {
  row.valueType = type
  row.value = ''
}
</script>

<template>
  <div class="grid gap-2">
    <Table v-if="rows.length > 0">
      <TableHeader>
        <TableRow>
          <TableHead class="w-2/5">键</TableHead>
          <TableHead>值</TableHead>
          <TableHead class="w-12" />
        </TableRow>
      </TableHeader>
      <TableBody>
        <TableRow v-for="row in rows" :key="row.key">
          <TableCell class="py-1.5">
            <TextInput v-model="row.name" :placeholder="keyPlaceholder" />
          </TableCell>
          <TableCell class="py-1.5">
            <div class="flex items-center gap-1">
              <Select
                v-if="row.valueType === TOOL_VALUE_TYPE.ParameterReference"
                :model-value="row.value"
                @update:model-value="row.value = String($event)"
              >
                <SelectTrigger class="w-full" size="sm">
                  <SelectValue placeholder="选择参数" />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem v-for="parameter in parameters" :key="parameter.key" :value="parameter.code">
                    {{ parameter.code }}
                  </SelectItem>
                </SelectContent>
              </Select>
              <TextInput v-else v-model="row.value" placeholder="值" />
              <DropdownMenu>
                <DropdownMenuTrigger as-child>
                  <Button type="button" variant="ghost" size="icon-sm">
                    <Braces v-if="row.valueType === TOOL_VALUE_TYPE.ParameterReference" class="text-muted-foreground" />
                    <Type v-else class="text-muted-foreground" />
                    <span class="sr-only">切换值类型</span>
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end">
                  <DropdownMenuItem @click="setType(row, TOOL_VALUE_TYPE.Literal)">
                    <Type />
                    字面量
                  </DropdownMenuItem>
                  <DropdownMenuItem @click="setType(row, TOOL_VALUE_TYPE.ParameterReference)">
                    <Braces />
                    引用参数
                  </DropdownMenuItem>
                </DropdownMenuContent>
              </DropdownMenu>
            </div>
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
    <p v-else class="text-muted-foreground text-xs">暂无条目</p>
    <div>
      <Button type="button" variant="outline" size="sm" @click="addRow">
        <Plus />
        添加
      </Button>
    </div>
  </div>
</template>
