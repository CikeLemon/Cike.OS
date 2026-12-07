<script setup lang="ts">
import { computed } from 'vue'
import { client } from '@/api/client.gen'
import { resolveFileUrl, type FileView } from '@/lib/conversation'

defineProps<{
  files: FileView[]
}>()

const apiBaseUrl = computed(() => client.getConfig()?.baseUrl ?? '')
</script>

<template>
  <div v-if="files.length > 0" class="flex flex-wrap justify-end gap-2">
    <template v-for="file in files" :key="file.uri">
      <a
        v-if="file.isImage"
        :href="resolveFileUrl(file.uri, apiBaseUrl)"
        target="_blank"
        rel="noopener"
        class="bg-muted overflow-hidden rounded-md border"
      >
        <img
          :src="resolveFileUrl(file.uri, apiBaseUrl)"
          :alt="file.filename"
          class="max-h-60 max-w-xs object-cover"
          loading="lazy"
        >
      </a>
      <a
        v-else
        :href="resolveFileUrl(file.uri, apiBaseUrl)"
        target="_blank"
        rel="noopener"
        :title="file.filename"
        class="bg-background flex max-w-xs items-center gap-1.5 rounded-md border px-2.5 py-1.5 text-xs no-underline"
      >
        <span class="truncate">{{ file.filename }}</span>
      </a>
    </template>
  </div>
</template>
