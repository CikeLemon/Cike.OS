import { describe, expect, it } from 'vitest'
import { defineComponent, type Component } from 'vue'
import { pageRoutes } from '@/router/routes'
import { deriveNavItems } from './nav-items'

const iconA = defineComponent({ name: 'IconA' })
const iconB = defineComponent({ name: 'IconB' })

describe('deriveNavItems', () => {
  it('只收录带 nav 标志的路由，按声明顺序输出，title / icon 透传自 meta', () => {
    const routes = [
      { path: '/a', meta: { title: '甲', nav: true, icon: iconA as Component } },
      { path: '/', redirect: '/a' },
      { path: '/:pathMatch(.*)*', meta: { title: '页面未找到' } },
      { path: '/b', meta: { title: '乙', nav: true, icon: iconB as Component } },
      { path: '/c', meta: { title: '丙' } },
    ]

    expect(deriveNavItems(routes)).toEqual([
      { label: '甲', path: '/a', icon: iconA },
      { label: '乙', path: '/b', icon: iconB },
    ])
  })

  it('真实路由表推导出五个模块，顺序为对话 / 记忆 / 模型提供方 / 我的工具 / 工具包，每个都带图标，详情页不进侧栏', () => {
    const items = deriveNavItems(pageRoutes)

    expect(items.map(({ label, path }) => ({ label, path }))).toEqual([
      { label: '对话', path: '/conversations' },
      { label: '记忆', path: '/memories' },
      { label: '模型提供方', path: '/model-providers' },
      { label: '我的工具', path: '/user-tools' },
      { label: '工具包', path: '/tool-packages' },
    ])
    expect(items.every(item => item.icon != null)).toBe(true)
  })

  it('带路径参数的路由用 meta.navPath 作为导航地址，不会把参数占位符当成链接', () => {
    const items = deriveNavItems([
      { path: '/orders/:id?', meta: { title: '订单', nav: true, navPath: '/orders' } },
      { path: '/plain', meta: { title: '简单', nav: true } },
    ])

    expect(items.map(item => item.path)).toEqual(['/orders', '/plain'])
  })
})
