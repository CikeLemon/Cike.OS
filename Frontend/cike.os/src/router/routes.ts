import type { Component } from 'vue'
import type { RouteRecordRaw } from 'vue-router'
import { Blocks, Brain, MessageSquare, Package, Server } from '@lucide/vue'

declare module 'vue-router' {
  interface RouteMeta {
    /** 页面标题：内容头部与浏览器标签页共用的单一来源 */
    title?: string
    /** 是否出现在侧栏一级导航 */
    nav?: boolean
    /** 侧栏导航指向的地址。路由带路径参数时必须指定，否则参数占位符会被当成真实地址 */
    navPath?: string
    /** 侧栏导航图标（仅 nav 路由需要） */
    icon?: Component
    /** 页面使用的布局组件；未指定走默认布局 */
    layout?: Component
  }
}

/** 页面路由（未包裹布局）；导航、标题与图标的单一来源 */
const pageRoutes: RouteRecordRaw[] = [
  // 会话 Id 可选：不带 Id 是新对话的空状态，发出第一条消息后切到带 Id 的同一个页面
  {
    path: '/conversations/:id?',
    component: () => import('@/pages/ConversationsPage.vue'),
    meta: { title: '对话', nav: true, navPath: '/conversations', icon: MessageSquare },
  },
  {
    path: '/memories',
    component: () => import('@/pages/MemoriesPage.vue'),
    meta: { title: '记忆', nav: true, icon: Brain },
  },
  {
    path: '/model-providers',
    component: () => import('@/pages/ModelProvidersPage.vue'),
    meta: { title: '模型提供方', nav: true, icon: Server },
  },
  {
    path: '/user-tools',
    component: () => import('@/pages/UserToolsPage.vue'),
    meta: { title: '我的工具', nav: true, icon: Blocks },
  },
  {
    path: '/user-tools/:id',
    component: () => import('@/pages/UserToolPackageDetailPage.vue'),
    meta: { title: '已安装工具包' },
  },
  {
    path: '/tool-packages',
    component: () => import('@/pages/ToolPackagesPage.vue'),
    meta: { title: '工具包', nav: true, icon: Package },
  },
  {
    path: '/tool-packages/:id',
    component: () => import('@/pages/ToolPackageDetailPage.vue'),
    meta: { title: '工具包详情' },
  },
  {
    path: '/:pathMatch(.*)*',
    component: () => import('@/pages/NotFoundPage.vue'),
    meta: { title: '页面未找到' },
  },
]

/** 按布局注册体系装配路由：相邻且同布局的页面归入同一布局父路由 */
function buildRoutes(pages: RouteRecordRaw[], defaultLayout: Component): RouteRecordRaw[] {
  const routes: RouteRecordRaw[] = [{ path: '/', redirect: '/conversations' }]
  let current: { layout: Component; children: RouteRecordRaw[] } | undefined
  for (const page of pages) {
    const layout = page.meta?.layout ?? defaultLayout
    if (!current || current.layout !== layout) {
      current = { layout, children: [] }
      routes.push({ path: '/', component: layout, children: current.children })
    }
    current.children.push(page)
  }
  return routes
}

export { buildRoutes, pageRoutes }
