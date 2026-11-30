<script setup lang="ts">
import MarkdownIt from 'markdown-it'
import { computed } from 'vue'

/** 助手正文按 Markdown 渲染（不做代码高亮）；流式期间整体重渲染，消息长度有限 */
const props = defineProps<{ source: string }>()

const renderer = new MarkdownIt({ html: false, linkify: true, breaks: true })
const html = computed(() => renderer.render(props.source ?? ''))
</script>

<template>
  <!-- markdown-it 已关闭原始 HTML，渲染结果只含它生成的标签 -->
  <div class="prose-chat" v-html="html" />
</template>

<style>
.prose-chat > :first-child { margin-top: 0; }
.prose-chat > :last-child { margin-bottom: 0; }
.prose-chat p { margin: 0.5rem 0; line-height: 1.6; }
.prose-chat h1, .prose-chat h2, .prose-chat h3, .prose-chat h4 { margin: 0.9rem 0 0.4rem; font-weight: 600; line-height: 1.3; }
.prose-chat h1 { font-size: 1.15rem; }
.prose-chat h2 { font-size: 1.08rem; }
.prose-chat h3, .prose-chat h4 { font-size: 1rem; }
.prose-chat ul, .prose-chat ol { margin: 0.4rem 0; padding-left: 1.4rem; }
.prose-chat ul { list-style: disc; }
.prose-chat ol { list-style: decimal; }
.prose-chat li { margin: 0.15rem 0; }
.prose-chat a { color: inherit; text-decoration: underline; }
.prose-chat code { background: var(--muted); border-radius: 0.25rem; padding: 0.1rem 0.3rem; font-size: 0.9em; font-family: var(--font-mono); }
.prose-chat pre { background: var(--muted); border: 1px solid var(--border); border-radius: 0.5rem; padding: 0.75rem 1rem; overflow-x: auto; margin: 0.6rem 0; }
.prose-chat pre code { background: transparent; padding: 0; }
.prose-chat table { border-collapse: collapse; margin: 0.6rem 0; font-size: 0.9em; }
.prose-chat th, .prose-chat td { border: 1px solid var(--border); padding: 0.3rem 0.6rem; }
.prose-chat th { background: var(--muted); font-weight: 600; }
.prose-chat blockquote { border-left: 3px solid var(--border); margin: 0.6rem 0; padding-left: 0.8rem; color: var(--muted-foreground); }
</style>
