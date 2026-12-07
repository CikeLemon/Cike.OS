## 技术栈

| 维度 | 选型 |
|---|---|
| 框架 | Vue 3.5（`<script setup lang="ts">` 单文件组件） |
| 语言 | TypeScript ~6.0（严格，见下） |
| 构建 | Vite 8 |
| 样式 | Tailwind CSS v4（`@tailwindcss/vite`，**CSS-first，无 `tailwind.config.js`**） + `tw-animate-css` |
| 组件库 | shadcn-vue（style `new-york`，baseColor `zinc`，font `geist-sans`，CSS 变量），生成到 `src/components/ui/` |
| 图标 | lucide（`@lucide/vue`） |
| 包管理器 | **pnpm**（非 npm/yarn） |
| 类型检查 | `vue-tsc`（随 `pnpm build` 运行） |

## 常用命令

均在本目录（`Frontend/cike.os`）执行：

```bash
pnpm install          # 安装依赖
pnpm dev              # 开发服务器（Vite，默认 http://localhost:5173）
pnpm build            # 类型检查 + 生产构建（vue-tsc -b && vite build）
pnpm preview          # 预览构建产物
pnpm exec vue-tsc -b  # 只跑类型检查（不构建）
pnpm test            # vitest：只跑抽出的纯函数接缝（nav-items 推导、工具 / 模型提供方表单校验与请求体、我的工具的参数表单 / 必填判定 / 启用筛选）

pnpm gen:api           # 从后端 swagger 重新生成 API 层（配置见 openapi-ts.config.ts；来源按 .env.[mode] 解析，见下）
# 按环境生成：OPENAPI_MODE=production pnpm gen:api（从生产 swagger 生成）或 OPENAPI_INPUT=https://.../swagger/v1/swagger.json pnpm gen:api
```

新增依赖用 `pnpm add` / `pnpm add -D`；新增 shadcn-vue 组件见下方专节。**目前没有 `lint` 脚本。**

## 目录结构

```
src/
├─ main.ts              # 应用入口（createApp + mount；含生成 client 的 baseUrl 配置）
├─ App.vue              # 根组件（RouterView + Toaster）
├─ style.css            # Tailwind v4 入口 + 主题变量（@theme / @layer base）
├─ api/                 # API 层生成物（@hey-api/openapi-ts，pnpm gen:api 重新生成）——勿手改：
│                       #   sdk.gen.ts（每个端点一个类型化函数，从 '@/api' 导入）/ types.gen.ts（DTO 类型，枚举为数字字面量、long 为 string）
│                       #   client.gen.ts（`client` 实例，从 '@/api/client.gen' 导入）
├─ components/          # 业务组件（自己写）
│  ├─ shared/           # 跨模块复用的业务包装（DeleteConfirmDialog、ListPagination、FormField、TextInput、TextAreaInput）
│  ├─ conversations/ memories/   # 对话（会话列表、消息、输入框、工具调用）与记忆（编辑对话框）
│  ├─ tool-packages/ tools/ model-providers/ user-tools/   # 按模块分目录；*.test.ts 旁边放纯函数测试
│  └─ ui/               # shadcn-vue 生成物——勿手改，见专节
├─ lib/
│  ├─ errors.ts         # getErrorMessage / getErrorDetails：从生成 client 的失败结果提取中文文案与 ProblemDetails 的 errors 字典（字串 / errors / title / 404 / 5xx）
│  ├─ format.ts         # formatDateTime
│  ├─ tool-type.ts http-transport-mode.ts model-provider-protocol.ts tool-value.ts package-icons.ts   # 与后端枚举对齐的 const 对象 + 标签映射 + 工具包图标候选
│  ├─ model-provider-form.ts tool-form.ts tool-package-form.ts   # 各模块表单模型与纯函数（回填 / 校验 / 转 Dto）
│  ├─ conversation.ts   # 对话：消息状态、事件内容解析、实时推送的应用、输入校验与请求体、SSE 分帧（纯函数）
│                       # 类名合并用 `cn` 包（ui 生成物自带导入），仓库内没有 src/lib/utils.ts
├─ assets/              # 图片等静态资源
└─ composables/         # 组合式函数（约定目录，按需惰性创建）
```

### API 调用约定

组件**禁止手写 URL 直调 HTTP 客户端**，一律从 `@/api` 导入生成函数：

```ts
import { getApiV1AppSystemsPagedList } from '@/api'
import type { AppSystemDto } from '@/api'
import { getErrorMessage } from '@/lib/errors'

const { data, error } = await getApiV1AppSystemsPagedList({
  query: { keyword, page, pageSize },
})
if (error) toast.error(getErrorMessage(error))
```

- **后端契约变更后跑 `pnpm gen:api` 重新生成，不手改 `src/api/` 生成物。生成类型的命名与后端一一对应：`XxxDetailDto` 详情、`XxxItemDto` 列表行、`Xxx<功能>ItemDto` 选项 / 候选、`CreateXxxDto` / `UpdateXxxDto` / `SaveXxxDto` 输入；看到类型名就知道它该用在哪里。
- **编辑一律调详情接口，禁止拿列表行回填表单**（2026-11-28 用户点名「代码就烂透了」）：列表行（`XxxItemDto`）只有列表显示的字段，点「编辑」要按 Id 调详情接口（`getXxxById`），成功后才打开表单、失败 toast 不打开，请求期间编辑按钮禁用防重入；先例 `ModelProvidersPage.openEdit`、`ToolPackagesPage.openEdit`、`ToolPackageDetailPage.openEdit`。
- 函数名由后端路由拼接而来（后端 swagger 无 operationId），如 `putApiV1PermissionsById`。
- **SSE 推送流也走生成函数**：给请求传 `parseAs: 'stream'`，`data` 就是 `ReadableStream`，自己按 UTF-8 解码并用 `lib/conversation.ts` 的 `parseSseChunk` 分帧；不要手拼地址用 `EventSource`。封装在 `composables/useConversationStream.ts`（被主动停掉时不会触发结束回调）。
- 生成的内容类型（`AIContent` 一族）的联合里有一个 `$type` 为任意字符串的基本类型，按 `$type` 判断无法自动收窄：需要按具体类型取字段时，按 `lib/conversation.ts` 的做法先统一收窄成它列出的具体类型联合，不要到处写 `as`。
- 后端 API 地址一律来自 `.env.[mode]`，**禁止在代码或配置里硬编码**；只有 `development` / `production` 两套环境，没有测试环境：
  - `VITE_API_BASE_URL`：浏览器直连的基地址（`main.ts` 里 `client.setConfig`）；开发态留空 = 同源，由 Vite 代理 `/api`
  - `VITE_API_PROXY_TARGET`：仅开发态，Vite 代理目标（`vite.config.ts` 用 `loadEnv` 读取）；也是 `gen:api` 默认的 swagger 来源
  - `.env.development`（`pnpm dev`）/ `.env.production`（`pnpm build`，Vite 构建默认就是 production 模式，产物直接指向生产地址）入库；本机覆盖用 `.env.local` / `.env.[mode].local`（已 gitignore）
  - `gen:api` 选环境：默认读 `.env.development`；`OPENAPI_MODE=production pnpm gen:api` 从生产 swagger 生成；`OPENAPI_INPUT=<完整地址>` 临时指定

`components.json` 里的路径别名：`@/components`、`@/components/ui`、`@/lib`、`@/lib/utils`、`@/composables`。

## 编码约定

以下为当前配置确立的硬性约定，新代码必须遵循：

- **导入用 `@` 别名**：`@` → `src`（`vite.config.ts` + `tsconfig`）。统一 `@/lib/utils`、`@/components/...`，不要写 `../../` 多级相对路径。
- **`<script setup lang="ts">`**：所有组件用组合式 API + `<script setup>`，不写 Options API。
- **TypeScript 严格**（`tsconfig.app.json` + 基座 `@vue/tsconfig/tsconfig.dom.json`）：
  - `noUnusedLocals` / `noUnusedParameters`：不留未使用的变量、参数。
  - `erasableSyntaxOnly`：**禁用需要运行时代码的 TS 语法**——不能用 `enum`、`namespace`、构造函数参数属性（`constructor(private x)`）。枚举语义改用 `const` 对象 + 字面量联合类型（`type X = 'a' | 'b'`）表达。
  - `verbatimModuleSyntax`：仅类型导入必须写 `import type { ... }`。
  - `noFallthroughCasesInSwitch`：`switch` 每个 case 必须 break/return。
  - 避免 `any` 和无谓的 `as` 断言，优先补全真实类型。
- **样式用 Tailwind v4**：主题令牌（颜色/字体等）在 `style.css` 的 `@theme` 中以 CSS 变量定义，**没有 `tailwind.config.js`**，改主题去改 `style.css`。多来源类名合并统一走 `cn()`。暗色模式基于 `.dark` 类（`@custom-variant dark`）。
- **组件优先 shadcn-vue**：需要通用 UI（按钮/表格/对话框等）先 `add` 官方组件再在业务层组合，不重复造轮子。图标统一用 lucide。

## 组件约定

- **基础组件靠 CLI 生成**：`src/components/ui/` 下的组件一律用 `pnpm dlx shadcn-vue@latest add <component>` 引入（见下节），禁止从零手写基础组件；CLI 的 style / baseColor / 路径别名以 `components.json` 为准。
- **`ui/` 与业务组件分层**：业务组件放 `src/components/`（`ui/` 之外），文件名 PascalCase 且与组件名一致；对 `ui/` 组件的定制若被多处复用，封装成业务包装组件，不在 `ui/` 生成物上反复打补丁。
- **组件命名模式**：表单类独立成 `*Form.vue`，对话框类独立成 `*Dialog.vue` / `*Modal.vue`（确认框用 shadcn-vue 的 `AlertDialog`），不内联在页面或其它组件里。
- **列表页的排序与时间列**：
  - 分页列表默认传 `Sorting: 'UpdatedAt desc'`（最近更新的在最前），由前端传、不烤进后端；表单里用来挑条目的下拉 / 选择器不在此列，按名称排。
  - 实体列表页的时间显示按形态区分（2026-11-29 Agent 列表改卡片时定稿）：**表格列表**同时显示「创建时间」「更新时间」两列，放在操作列前（现为工具包详情页里的工具表）；**卡片列表**只显示更新时间，放卡片底部小字「更新于 …」（模型提供方、工具包、Agent 已落实）。都用 `lib/format.ts` 的 `formatDateTime`。聚合内子项表（提供方表单里的模型、工具包详情里的工具）不加——它们随父级一起维护，不是独立的实体列表页。
  - 卡片列表沿 Agent 列表先例：`grid gap-4 md:grid-cols-2 xl:grid-cols-3`、每页 12、骨架 6 张 `h-40`、空态虚线框；卡片是独立业务组件（`components/<模块>/XxxCard.vue`），页面只管网格 / 骨架 / 空态 / 分页（`components/shared/ListPagination.vue`，`total <= pageSize` 时只渲染「共 N 条」）；操作按钮放 `CardFooter` 右侧、ghost 带文字；**卡片等高贴底用 `CardFooter` 的 `mt-auto`，不要给 `CardHeader` 加 `flex-1`**（后者会让描述下飘）。
- **图标只用 `@lucide/vue`**：本项目依赖的是 `@lucide/vue`，禁止引入 `lucide-vue-next` 或其它图标库（两者包名 / API 不同，混用会重复打包）。
- **shadcn-vue `Select` 的两条硬规则**（2026-11-27 Agent 表单走查实测）：① `SelectItem` 的 `value` 不能是空串（reka-ui 把空串保留给清除选择，传空串整组下拉卡死）——可空字段用一个哨兵值表示「不设置」，表单状态 ↔ 下拉值用互转函数处理；② `SelectItem` 的 `value` 与 `v-model` 的类型必须一致（数字枚举选项要 `String(option.value)`，否则选中后触发器回显空白）；`Select` / `Checkbox` 这类 `modelValue` 宽于 `string | boolean` 的控件，业务层用 `:model-value` + `@update:model-value="v => field = String(v)"` 收窄（已封装为 `shared/TextInput.vue` / `TextAreaInput.vue`）。
- **`Input type="number"` 的 `v-model` 会把值转成 number**：表单状态即使声明为 `string`，运行时也是 number，转换函数要同时接受两种（先例 `agent-form.ts` 的 `inputToNumber`），直接 `.trim()` 会炸；封装成子组件时若 `defineModel<string>`，内部要用 `:model-value` + `@update:model-value="v => model = String(v)"` 回写成字符串，否则出 `[Vue warn]: Invalid prop type`（2026-11-28 `AgentSliderField` 走查实测）。
- **受控输入走组件声明的 `v-model` / `:model-value` + `@update:model-value`**：不要给 shadcn `Input` 传 `:value` + `@input`，它的内部 `v-model` 会与透传的 `value` 打架，表单状态拿不到输入。
- **多步 / 长表单用右侧抽屉**（2026-11-28 用户点名「我要的是步骤条，不是 tab 页签」，随后又要求居中对话框改抽屉、三步并为两步）：容器用 `Sheet`（结构同 `ToolEditSheet`：Header / `grid flex-1 content-start overflow-y-auto` 表单 / `SheetFooter`），不用居中 `Dialog`；需要分步时用 shadcn-vue `Stepper` 向导式（先例 `AgentFormSheet` 的两步），步数尽量少；底部「上一步 / 下一步」，「保存」只在最后一步；步骤头只能回到已走过的步（新建只解锁 ①，编辑态全开），用 `:linear="false"` + 每项 `:disabled` 控制；「下一步」触发当前步的必填校验，「保存」全量校验并跳回编号最小的出错步、步骤条标红（可选步骤如「绑定工具」没有必填项、不选也能保存）。**创建时先选不可变的类型再进表单**（先例：工具抽屉前的 `ToolTypePickerDialog`，选定后类型在表单里是只读徽标）。
- **可选步骤里「缺值不阻断、但要确认」的交互**（2026-12-01 Agent 工具配置定稿）：带必填参数的工具勾选后在行下方展开参数字段，缺必填的行标红并提示「保存后不会被挂载」；保存**不禁用**，有缺值时先弹 `AlertDialog` 确认「仍要保存？」，确认走普通 `Button`（不用 `AlertDialogAction`，见下文坑）。判定与过滤都走纯函数，组件只接线；勾选时为带参数的生效工具建好空值字典，**不要在渲染期 emit** 补建字典（会触发渲染中更新父状态的 Vue 警告）。
- **校验红字实时算，不要存快照**（2026-12-03 走查抓到「改对了红字还在」）：`const errors = computed(() => showErrors.value ? validateForm(form) : {})`，`showErrors` 在首次点「保存」时置 true、弹窗打开时重置；服务端返回的 ProblemDetails `errors` 字典另存一份 `serverErrors` 合并进同一个 computed。
- **shadcn-vue `Stepper` 生成物的三个坑**：① `StepperSeparator` 自身没有高度，业务层必须传 `h-px`（可加 `absolute top-5 left-[calc(50%+20px)] w-[calc(100%-40px)]` 画在两个序号之间），否则分隔线高度 0 不可见；② 未到达的步只有序号减淡，标题要自己加 `group-data-[disabled]:text-muted-foreground`；③ reka 的 `linear` 默认 true，不关掉就不能从 ① 直接点 ③。
- **shadcn-vue `Slider` 的 `v-model` 是 `number[]`**：业务层用计算属性 / `toSliderValue` 互转单值，不要把数组漏进表单状态；「未设置」用数字框为空表达、滑块停在最小值，**不要用 `disabled` 表达未设置**（否则没法从空状态拖起来）；拖动写入的值用 `toFixed(1)` 归一，`Math.round(x/0.1)*0.1` 会得到 0.30000000000000004；reka 的单值滑块 thumb 没有 `aria-label`，`ui/slider/Slider.vue` 生成物已加一个 `ariaLabel` 透传（唯一的生成物微调），业务层传 `:aria-label="字段名"`。
- **flex 行里要截断的子项必须带 `min-w-0`**：flex item 默认 `min-width: auto`，不加 `min-w-0` 时 `truncate` 不生效，长文本会把整行撑破、把右侧动作挤出容器。一行里有多个可截断元素时要定收缩优先级：主名称 `min-w-0 truncate` 先让位，次要标识（编码）`shrink-0 max-w-[10rem] truncate` 限宽自截，右侧动作组 `ml-auto shrink-0` 永不收缩（先例 `user-tools/UserToolRow.vue`）；被截断的元素挂 `:title` 原文供 hover 查看。
- **确认框的「待操作对象」不要兼作 busy 标志**（2026-12-03 走查抓到）：列表行按钮的 `:disabled` 如果绑「当前待删除/待卸载的那一项」，点「取消」关掉确认框后该标志不会复位（取消走的是 `v-model:open`，不进确认回调），按钮会永久置灰、必须刷新页面。busy 只绑「请求中」标志，需要区分是哪一行就写 `loading && target?.id === item.id`（先例 `UserToolsPage.vue`）。
- **详情页的返回入口放标题行最左**（2026-12-04 用户点名两次：返回不放右边，也不单独占一行）：`variant="ghost" size="icon-sm"` + `text-muted-foreground mt-1 shrink-0` + 原生 `title` 与 `sr-only` 文案，作为头部 `flex items-start gap-3` 的第一个子项（`mt-1` 与标题第一行对齐），其后才是包图标与标题块；头部右侧只放动作按钮（卸载 / 新建工具）。先例 `UserToolPackageDetailPage.vue` / `ToolPackageDetailPage.vue`。
- **带路径参数的路由必须在 meta 里写 `navPath`**（2026-12-05 走查抓到）：侧栏导航由路由表推导，默认拿 `route.path` 当链接，`/conversations/:id?` 这种带参数占位符的地址会被原样当成链接跳转。先例 `routes.ts` 的对话路由。
- **对话框要带描述**：`DialogContent` 里给 `DialogDescription`（没有内容就写一句用途），否则 reka 会报 `Missing Description or aria-describedby` 警告（2026-12-05 走查抓到）。
- **对话页的一条消息不是一条聊天气泡**（2026-12-05 走查抓到，首轮把助手回复画进了用户气泡）：后端一条助手消息里同时含用户这一轮的输入（`role = user` 的事件）与助手的回复、工具调用。渲染时用 `lib/conversation.ts` 的 `userContents` / `assistantEvents` / `hasUserPart` / `hasAssistantPart` 把它拆成「靠右的用户气泡 + 下方的助手区域」两块，不要用「是否含 user 事件」二选一。状态转换、内容解析、输入校验、SSE 分帧都是这个文件里的纯函数，带单测；组件只接线。

## 配色约束（zinc 中性色板）

- **色板基调**：全局用 shadcn-vue `zinc` 中性灰（`style.css` 里的 OKLCH 变量，hue≈285、低 chroma），唯一高饱和色是 `destructive`（红，仅用于危险/删除操作）。不要引入这之外的色相或品牌色。
- **一律用语义 token，禁止硬编码颜色**：组件里用 `bg-background` / `text-foreground` / `bg-primary` / `text-primary-foreground` / `bg-secondary` / `bg-muted` / `text-muted-foreground` / `bg-accent` / `border-border` / `bg-destructive` / `ring-ring` 等语义类；**禁止** `bg-[#1a1a1a]`、`text-zinc-500`、`bg-gray-100` 这类任意值或 Tailwind 原始调色板类——它们不跟随主题、暗色模式下会失真。图表用 `--chart-1..5`，侧栏用 `--sidebar-*` 令牌；只能用 `style.css` 已定义的语义 token，禁止臆造或引用未定义的 token。
- **业务样式只管布局与组合**：业务组件的 class 只负责布局（间距 / 排列 / 尺寸），不改 `ui/` 组件的圆角 / 边框 / 阴影 / 配色等外观底座。
- **并排多栏的表单行必须加 `items-start`**（如 `sm:grid-cols-2 sm:items-start`）：网格默认拉伸子项，一侧多出提示 / 报错文字时，另一侧的行会被均分撑高，标签和输入框整体下沉、与对侧错位。
- **滚动表单用 grid 时必须加 `content-start`**：抽屉 / 对话框里 `grid flex-1 overflow-y-auto` 的表单，grid 的隐式行默认拉伸填满容器高度，各分组之间会被撑出大段空白（2026-11-27 接入点抽屉被点名「长得丑」）。
- **抽屉底部按钮的响应式排版在 `SheetFooter` 组件内统一处理**：桌面一行靠右、移动端堆叠且主按钮在上（`flex-col-reverse sm:flex-row sm:justify-end`，与 `DialogFooter` / `AlertDialogFooter` 一致）；业务层只传 `class="border-t px-6 py-4"` 这类布局覆盖，不要在业务组件里手写 `flex-row` 修排版（2026-11-28 工具抽屉被点名「保存/取消堆成两行」）。
- **滚动条样式只在 `style.css` 的 `@layer base` 全局设置**（`scrollbar-width` / `scrollbar-color` + webkit 回退，颜色用 `--muted-foreground` 混色跟随明暗主题），业务组件里不要单独写 `::-webkit-scrollbar`。
- **改色只改 `style.css`**：调色板/主题色统一在 `style.css` 的 `:root`（亮色）与 `.dark`（暗色）里改 CSS 变量，一处生效全局；不要在组件里散落颜色定义。
- **暗色是一等公民**：新增任何自定义颜色变量，必须同时在 `:root` 和 `.dark` 给出对应值，避免只配亮色。

## 新增 shadcn-vue 组件

```bash
pnpm dlx shadcn-vue@latest add <component>   # 例：add button
```

组件生成到 `src/components/ui/`。这些是生成物：轻量一次性微调可接受，但**被多处复用的定制应封装成业务包装组件**（放 `src/components/`），不要在 `ui/` 上反复打补丁。

## 尚未搭建（不要臆测存在，需引入前先问用户）

- **路由**：已安装 vue-router（路由表 `src/router/routes.ts`，页面 `src/pages/`，布局 `src/layouts/`）。
- **状态管理**：未安装 Pinia。
- **测试**：已有 vitest（`pnpm test`），但只覆盖抽出的纯函数接缝，无组件测试 / e2e。
- **Lint / 格式化**：未配置 ESLint / Prettier，无 `lint` 脚本。

引入以上任何一项（即新增任何 pnpm 依赖）**前必须先询问用户**，不要擅自安装或搭建脚手架。将来引入时，目录命名建议对齐社区惯例（`pages/`（或 `views/`）、`layouts/`、`router/`、`stores/`、`composables/`），但这只是约定，不代表当前已存在。

## 禁止事项（前端特有）

通用禁止事项（不擅自引入依赖、不扩大范围、不破坏测试、不隐藏问题）见根 `AGENTS.md`，对全部子项目生效。本节只列前端特有：

- **不在生成物上反复打补丁**：`src/components/ui/` 下的 shadcn-vue 组件为生成代码，复用型定制走业务层包装（见「组件约定」）。
