# 0001 模型提供方 / 模型 与 工具包 / 工具 的增删改查

标签：`ready-for-agent`（tracker 未配置，先落本地；运行 `/setup-matt-pocock-skills` 后再搬运）

术语以 `CONTEXT.md` 为准；技能目录的分层与「上传与表单分离」以 `docs/adr/0001-技能目录按租户与编码分层且上传与表单分离.md` 为准。

## Problem Statement

仓库目前只有领域实体（`ModelProvider` / `ModelEntity` / `ToolPackage` / `Tool`）和值对象，没有任何用例、端点和页面：管理员无法在管理端接入一个模型服务、维护它下面的模型，也无法上传一个技能压缩包或登记一个 MCP 服务供 Agent 使用。整条「前后端增删改查」需要从用例层到页面重做一遍。

## Solution

- 一个「模型提供方」菜单：分页列表 + 新建/编辑共用的对话框；模型条目在对话框里行内维护，随提供方整体提交；对话框里有「拉取模型」按钮，直接用表单里填的连接参数向提供方拉取模型列表并合并进当前列表。
- 一个「工具包」菜单：分页列表，新建成功后自动进入工具包详情页；工具在详情页里以右侧抽屉新建/编辑，接口平铺在 `/tools`。
- 工具有三种类型（技能 / HTTP MCP / STDIO MCP），表单按类型切换专属字段。技能类型的表单顶部是一张「压缩包」卡片：编码没填不能选 zip，上传成功后编码锁定，要换编码只能「更换」重新上传。
- 技能压缩包存本地磁盘，目录 `skills/{租户Id}/{工具包编码}/{工具编码}`。

## User Stories

### 模型提供方

1. 作为管理员，我想在「模型提供方」菜单里分页看到所有提供方（名称、协议、地址、模型数、创建时间、更新时间），以便掌握已接入哪些模型服务。
2. 作为管理员，我想按名称关键字检索提供方，以便在条目多的时候快速找到。
3. 作为管理员，我想新建一个提供方（名称、协议、地址、密钥、协议专属设置），以便接入一个新的模型服务。
4. 作为管理员，我想在新建时只填一次连接信息就把模型列表拉回来，而不用先保存，以便填错了能立刻改。
5. 作为管理员，我想点「拉取模型」让系统按协议调提供方的模型列表接口，并把结果以名称为键合并进当前列表，以便不用手敲十几个模型名。
6. 作为管理员，我想在对话框里行内增删模型的名称和描述，以便手动补上拉取不到的模型。
7. 作为管理员，我想拉取回来的模型不要覆盖我已有的同名模型，以便保留我手动加的描述。
8. 作为管理员，我想在拉取时已经删掉的模型不再出现，以便列表干净。
9. 作为管理员，我想在保存前看到哪个模型名称为空或重复，以便修正后再提交。
10. 作为管理员，我想提供方名称在租户内唯一、地址合法、密钥必填，以便不会建出一个连不上的提供方。
11. 作为管理员，我想协议专属设置必须和协议一致，以便不会把 Anthropic 的版本号填到 OpenAI 提供方上。
12. 作为管理员，我想点「编辑」时按 Id 取详情回填（含明文密钥和全部模型），以便直接改而不是重敲。
13. 作为管理员，我想修改提供方的协议并相应修改专属设置，以便同一个提供方换协议时不用删了重建。
14. 作为管理员，我想模型名称在同一提供方内唯一且创建后不可改，以便稳定地被别处按名称引用。
15. 作为管理员，我想删除一个提供方时它下面的模型一起删除，以便不留孤儿模型。
16. 作为管理员，我想删除前弹出确认框，以免误删。
17. 作为管理员，我想列表不返回密钥，详情才返回，以免列表接口泄露密钥。

### 工具包

18. 作为管理员，我想在「工具包」菜单里分页看到所有工具包（图标、编码、名称、描述、工具数、创建时间、更新时间），以便掌握有哪些工具包。
19. 作为管理员，我想按名称或编码检索工具包，以便快速定位。
20. 作为管理员，我想新建工具包时只填编码、名称、描述、图标，新建成功后自动进入它的详情页，以便紧接着往里面加工具。
21. 作为管理员，我想在表单里从预设的图标列表中挑一个作为工具包图标，并在列表里看到它，以便一眼区分工具包。
22. 作为管理员，我想工具包编码和名称在租户内唯一，编码创建后不可改，以便技能目录不会漂移。
23. 作为管理员，我想点列表行进入工具包详情页，以便查看和管理它下面的工具。
24. 作为管理员，我想编辑工具包的名称、描述、图标，以便修正文案。
25. 作为管理员，我想删除一个还有工具的工具包时被拒绝并提示先清空，以免连带删掉工具和技能目录。
26. 作为管理员，我想删除空工具包时弹确认框，以免误删。

### 工具

27. 作为管理员，我想在工具包详情页看到该包下的全部工具（编码、名称、类型、描述、创建时间、更新时间），按名称排序、不用翻页，以便一屏看全。
28. 作为管理员，我想点「新建工具」在右侧抽屉里填表单，以便不离开详情页。
29. 作为管理员，我想先选类型再看到对应的字段，以便表单不堆一堆无关输入框。
30. 作为管理员，我想 HTTP MCP 工具填服务名、地址、传输模式（默认自动）、凭证键、附加请求头，以便接入一个远程 MCP 服务。
31. 作为管理员，我想 STDIO MCP 工具填服务名、命令、参数、工作目录、环境变量，以便接入一个本地 MCP 进程。
32. 作为管理员，我想请求头 / 环境变量每一行的值可以切换「字面量 / 引用参数」，引用参数时从本工具的参数编码里选，以便运行时由用户填敏感值。
33. 作为管理员，我想维护工具的参数定义（编码、名称、描述、必填、敏感），参数编码在同一工具内唯一，以便 Agent 知道怎么调用。
34. 作为管理员，我想工具编码在租户内全局唯一且创建后不可改、类型创建后不可改，以便别处按编码引用稳定。
35. 作为管理员，我想工具名称在同一工具包内唯一，以便详情页里不混淆。

### 技能压缩包

36. 作为管理员，我想在技能类型的表单里先填编码再选 zip，编码为空时选 zip 按钮禁用，以便目录不会没有编码。
37. 作为管理员，我想选完 zip 立即上传并看到已上传的目录，编码随之锁定，以便我知道上传成功了。
38. 作为管理员，我想上传成功前不能保存，以便不会建出一个没有目录的技能。
39. 作为管理员，我想点「更换」后编码变为可编辑、重新选 zip 上传，成功后编码和目录都换新、旧目录删掉，以便换编码不用删工具重建。
40. 作为管理员，我想在「更换」时点「取消更换」回到已上传状态、什么都没变，以便不会误操作。
41. 作为管理员，我想上传一个把整个技能目录压进去的 zip（`my-skill/SKILL.md`）也能成功，服务端自动剥掉外层目录，以便我不用关心压缩方式。
42. 作为管理员，我想上传时如果编码已被同租户别的工具占用会立刻报错，以便不会覆盖别人的目录。
43. 作为管理员，我想删除一个技能工具时它的目录一起删掉，以便磁盘不残留。
44. 作为管理员，我想上传超过大小限制或 zip 里没有 `SKILL.md` 时看到明确错误，以便知道怎么改。

## Implementation Decisions

### 后端：领域

- `ModelProvider` 补静态工厂 `Create` 与意图方法 `Update`、`SyncModels`（模型以名称为键整体同步：新名称新增、已有名称更新描述、不在提交里的移除）；聚合内断言「模型名称不重复」这一集合内部不变量。`ModelEntity` 现有的 `Create` / `Update` 保持。
- `ToolPackage` 补 `Create` 与 `Update`（名称 / 描述 / 图标；编码不可变，不进更新方法）。
- `Tool` 补 `Create` 与 `Update`（名称 / 描述 / 参数定义 / 设置；编码、类型、所属工具包不可变）；参数定义由 `ToolParameterDefinition` 直接作为子项值对象随工具整体替换，聚合内断言「参数编码不重复」。
- 实体 / 工厂 / 意图方法内不写任何单字段校验（非空、长度、地址格式、枚举合法性、Setting 与类型是否匹配）——全部只放 FluentValidation；唯一性与引用存在在 Handler 的单个 `ValidateAsync` 里（创建 / 更新共用，更新排除自身）。
- `HttpMcpToolSetting.TransportMode` 默认值从 `StreamableHttp` 改为 SDK 的 `AutoDetect`（SDK 枚举自带 `AutoDetect = 0` / `StreamableHttp = 1` / `Sse = 2`，不新增枚举）。
- 唯一性范围：提供方名称同租户；模型名称同提供方；工具包编码、工具包名称同租户；工具编码同租户全局；工具名称同工具包；参数编码同工具。
- 删除语义：删提供方级联软删模型；删工具包前 `GetCountAsync` 检查工具数，非零拒绝；删技能工具后删磁盘目录（提交后删，窗口作为已知项）。

### 后端：用例与端点（一个聚合一套目录、一个端点类）

- **模型提供方** `/api/v1/model-providers`
  - `GET` 分页：`keyword` + `PagedAndSortedResultRequest`（`[AsParameters]`）→ `PagedResultDto<ModelProviderItemDto>`（Id / Name / Protocol / BaseUrl / ModelCount / 审计两时间；不含 ApiKey）。
  - `GET /{id}` → `ModelProviderDetailDto`（含 ApiKey 明文、Setting、`Models: ModelItemDto[]`），是编辑回填的唯一来源。
  - `POST` `CreateModelProviderDto`（Name / Protocol / BaseUrl / ApiKey / Setting / Models）→ 返回 Id。
  - `PUT /{id}` `UpdateModelProviderDto`（同上，不含 Id）。
  - `DELETE /{id}`。
  - `POST /pull-models`：body 是连接本身（Protocol / BaseUrl / ApiKey / Setting），不依赖已保存的提供方；按协议请求提供方的模型列表（OpenAI 系 `GET {BaseUrl}/models` Bearer 鉴权；Anthropic `GET {BaseUrl}/models` 带 `x-api-key` 与 `anthropic-version`），返回名称列表；失败抛用户可读异常。合并去重由前端做。
- **工具包** `/api/v1/tool-packages`
  - `GET` 分页：`keyword`（名称或编码）+ 分页 → `PagedResultDto<ToolPackageItemDto>`（Id / Icon / Code / Name / Description / ToolCount / 审计两时间）。
  - `GET /{id}` → `ToolPackageDetailDto`。
  - `POST` `CreateToolPackageDto`（Code / Name / Description / Icon）→ 返回 Id。
  - `PUT /{id}` `UpdateToolPackageDto`（Name / Description / Icon，不含 Code）。
  - `DELETE /{id}`：有工具时 400。
- **工具** `/api/v1/tools`（平铺，不嵌套在工具包下）
  - `GET ?toolPackageId=` → `List<ToolItemDto>`（Id / Code / Name / Type / Description / 审计两时间；参数只给 `ParameterCount`），按名称排序，不分页。
  - `GET /{id}` → `ToolDetailDto`（含 ToolPackageId / Parameters / Setting）。
  - `POST` `CreateToolDto`（ToolPackageId / Code / Name / Description / Type / Parameters / Setting）→ 返回 Id。
  - `PUT /{id}` `UpdateToolDto`（Name / Description / Parameters / Setting，不含 Code / Type / ToolPackageId）。
  - `DELETE /{id}`：技能工具同时删目录。
  - `POST /skill-packages`（显式路由，multipart）：查询串 `toolPackageId`、`toolCode`、可选 `excludeToolId`（编辑态更换时排除自己）。校验工具包存在、编码合法（不含分隔符 / `..` / 非法文件名字符）、编码未被同租户其他工具占用、大小与解压上限（沿用 `SkillStorage` 配置）、zip 布局（根有 `SKILL.md`，或只有一个外层目录且剥掉后根有 `SKILL.md`）。解压到 `skills/{租户Id}/{工具包编码}/{工具编码}`，同编码覆盖，返回 `SkillPackageUploadResultDto { Directory }`（相对路径）。
  - 更新工具时若技能目录与库里的旧目录不同，保存后删旧目录。
- 技能存储逻辑放 Application 内独立的服务类（接口 + 实现），根目录来自 `SkillStorage` 配置；不引入新依赖。
- 新增 EF 实体配置（四实体：主键 `ValueGeneratedNever`、字符串长度、非唯一索引、Setting / Parameters 为 JSON 列，序列化走 `JsonHelper`），迁移由 `dotnet ef` 生成。
- 读侧：列表投影 → `Adapt` 到 ItemDto，跨表的 ModelCount / ToolCount / ToolPackageId 关联一次批量取回后回填；编辑回填走详情。
- DTO 命名遵守 Backend/AGENTS.md 的命名表；值对象（`ModelProviderSetting` / `ToolSetting` / `ToolParameterDefinition` / `ToolValue`）直接作契约，不建镜像。
- 所有端点入参 body 的去首尾空白由框架 `TrimStringJsonConverter` 处理；查询串 `keyword` 不 Trim。

### 前端

- 路由：`/model-providers`（nav，标题「模型提供方」）、`/tool-packages`（nav，标题「工具包」）、`/tool-packages/:id`（不进侧栏，标题「工具包详情」）；菜单由路由 meta 推导。
- **模型提供方页**：表格 + 检索 + 分页（默认 `UpdatedAt desc`）；`ModelProviderFormDialog`（新建 / 编辑共用，编辑先调详情）；对话框内「拉取模型」按钮（按表单当前连接调 `pull-models`，结果按名称合并：已有名称保留描述、新名称追加、已删名称不再出现）；模型行内表格（名称 / 描述 / 删除）；删除走 `AlertDialog` 确认。
- **工具包页**：表格 + 检索 + 分页，点行进详情；`ToolPackageFormDialog`（新建 / 编辑）；`IconPicker`（Popover + 预设 lucide 图标候选网格，选中回填图标名）；新建成功后 `router.push` 到详情页。
- **工具包详情页**：头部显示图标、名称、描述，右上「新建工具」；工具表格全量按名称排；行「编辑」「删除」；删除走确认框。
- **工具抽屉** `ToolEditSheet`：类型单选（编辑态禁用）→ 按类型渲染专属字段；参数定义子表行内编辑；请求头 / 环境变量行编辑器（值一列 = 输入框 + 右侧图标下拉切换字面量 / 引用参数，引用参数时输入框换成本工具参数编码的下拉）；底部取消 / 保存。
- **技能压缩包卡片** `SkillPackageCard`（三态）：上传态（编码可编辑、编码为空时选择 zip 禁用、「取消更换」链接仅编辑态出现）；已上传态（目录 + 编码锁定 + 「更换」）；选中文件立即上传，成功替换编码与目录并回到已上传态，失败留在上传态显示错误。处于上传态时抽屉保存禁用。
- 表单校验与请求体转换抽成 `lib/` 下的纯函数（提供方表单校验 / 模型合并 / 工具表单校验与 body 转换 / 工具值行与 `ToolValue` 互转 / 编码占用判定），组件只接线。
- API 层全部由 `pnpm gen:api` 生成，不手写请求函数；错误文案走 `lib/errors.ts`。
- 样式遵守 Frontend/AGENTS.md（语义 token、并排表单 `items-start`、滚动表单 `content-start`、`SheetFooter` 排版不手改）。

## Testing Decisions

好的测试只断言外部可观察行为（HTTP 状态、响应体、数据库可见结果、磁盘可见结果），不断言 Handler 内部调用。只在两处 Highest seam 上测：

1. **后端 HTTP 宿主 `ServiceOpenTestHost`**（真实主服务入口 + SQLite 内存库，技能根目录指向临时目录）：三个聚合各自一组测试，覆盖约定路由形状（分页 / 详情 `GET /{id}` / `PUT /{id}` / `DELETE /{id}`，200 / 400 / 404）、FluentValidation 断言（ProblemDetails）、唯一性范围（跨租户 / 同包 / 全局）、不可变字段（Code / Type 变更被拒或忽略）、删提供方级联模型、删有工具的工具包被拒、技能上传成功（含外层目录剥除）/ 编码被占用 / 布局不合法 / 更换后旧目录被删 / 删工具删目录、拉取模型用假 `HttpMessageHandler` 按协议断言请求地址与请求头。
2. **前端 vitest 纯函数接缝**（已有先例 `nav-items.test.ts`）：模型合并（新增 / 保留描述 / 移除已删）、工具表单校验（编码未上传不能保存、参数编码重复）、`ToolValue` 行与 DTO 互转、请求体转换（不可变字段不进 UpdateDto）。

组件渲染与交互走查由浏览器手动验证（先例：后端 `https` profile + 前端 `pnpm dev`）。

## Out of Scope

- 工具包状态流转（`ToolPackageStatus` 枚举保留不动、不进实体与表单）。
- `AgentToolType` 等历史遗留枚举的清理。
- HTTP MCP 的超时 / 重连字段表单（走默认值）。
- MCP 连接测试、模型连通性测试按钮（拉取模型顺带起到连通校验作用）。
- 孤儿目录回收、对象存储、多实例共享文件系统。
- 标签、会话、Agent 侧对工具 / 模型的消费。

## Further Notes

- `SkillStorage` 配置（`RootPath: data/skills`、`RootName: skills`、上传 50MB / 解压 500MB）沿用现有 `appsettings.json`。
- 目录里存的是相对路径（`skills/{租户Id}/{工具包编码}/{工具编码}`），根目录变动不影响已存数据。
- 工具包编码不可改，所以目录不会因改编码而漂移；工具编码不可改，换编码只走「更换压缩包」。
- 考虑到仓库 `Application` / `Contracts` / 前端 `pages` 目前为空，实现时从零建目录与共享组件（删除确认框、分页表格），一并落在本 spec 范围内。

## 实施结果（2026-12-03，未提交待 review）

后端 `dotnet build` 0 新增警告、`dotnet test` 23/23；前端 `vue-tsc` 0 错、`pnpm build` 通过、vitest 12/12；浏览器走查两轮（第二轮 17 项全过）；CodeReview 子代理：1 条必须修（技能目录逃逸删除）+ 2 条建议修（解压炸弹、工具包编码校验）全部已修并补测试。迁移 `20261203084548_Initial` 已应用到 dev MySQL。

### 与本 spec 的偏离

1. **两个列表页改为卡片网格**（用户 review 要求）：模型提供方与工具包都用 `grid gap-4 md:grid-cols-2 xl:grid-cols-3`、每页 12、骨架 6 张、空态虚线框；卡片只显示更新时间，创建时间不再展示。工具包卡片里名称与图标同行、编码作右上角 mono 小字（即用户要的「名称与编码合并、图标不单独一列」）。分页器改名 `components/shared/ListPagination.vue`（`total <= pageSize` 时只显示「共 N 条」）。
2. **新建工具先选类型**（用户 review 要求）：详情页「新建工具」先弹 `ToolTypePickerDialog`（技能 / HTTP MCP / STDIO MCP 三项带说明），选定后打开抽屉；抽屉里类型是只读徽标，不再有类型下拉。
3. **抽屉字段顺序**（用户 review 要求）：基础信息（类型徽标、编码、名称、描述）→ 参数定义 → 类型专属字段（压缩包卡片 / HTTP / STDIO）。
4. **上传端点走约定路由** `POST /api/v1/Tools/UploadSkillPackage?toolPackageId=&toolCode=&excludeToolId=`，没有用 `[MinimalApiRoute]` 写 `/skill-packages`（约定路由已能表达）。
5. **`CikeOSDbContext` 移除 Conversation 系五个 DbSet**：它们没有 EF 配置，`ConversationMessageEvent.Role`（`ChatRole`）等类型无法映射会让 EF 模型校验直接失败、任何数据库操作都跑不起来。实体仍留在 `Domain/Entities/`，会话模块重构时补配置再加回 DbSet。
6. **详情接口用 `FindAsync`**：`GetAsync` 未找到时抛 `UserFriendlyException`（HTTP 400 文本），改用 `FindAsync` 返回 null → 端点 404。
7. **分页查询串 `Page` / `PageSize` 必填**：`[AsParameters] PagedAndSortedResultRequest` 的非空值类型属性不会被平台推断为可选（缺参数直接 400 `BadHttpRequestException`），前端一律显式传。
8. **校验红字实时计算**：三个表单统一 `errors = computed(showErrors ? validate(form) : {})` + 服务端 ProblemDetails 的 `errors` 合并，改对了红字立即消失（走查第一轮抓到「删掉空模型行后红字还在」）。
9. **ApiKey 明文回显**：走查第一轮发现实现误用 `type="password"`，已按 Q17 的裁决改为明文输入框。
10. 新增共享组件 `FormField`（标签 + 控件 + 红字/提示）、`TextInput` / `TextAreaInput`（把 shadcn 的 `string | number` 模型收窄成 `string`）；`IconPicker` 图标候选表在 `lib/package-icons.ts`（32 个 lucide 图标）。
11. **`UpdateToolDto` 保留 `Type` 字段**（spec 写的是「不含 Type」）：校验器需要它才能判「Setting 子类型与类型一致」，Handler 再用 `dto.Type != tool.Type` 拦下真正的修改（400「工具类型不可修改」）；前端编辑态类型只读、原值回传。
12. **CodeReview 后补的两处硬化**（安全，非假想防御）：① `SkillToolSetting.Directory` 由请求体传入，原先只校验非空，`skills/0/pkg/../../x` 这类值入库后会在删目录时逃逸出存储根 → 新增 `SkillDirectoryRules.IsValid`（四段以上、不含 `.` / `..` / 非法文件名字符），Validator 与 `DeleteAsync` 各用一次，`DeleteAsync` 再断言解析后的物理路径仍在根目录下；② 解压上限改为按**实际写盘字节数**截断，不再只信 zip 元数据声明的 `Length`（解压炸弹）。工具包编码创建时也走 `ToolCodeRules.IsValid`，与工具编码一致。

### 已知项

- 孤儿目录（上传成功后放弃表单）本期不回收。
- 删除技能工具的磁盘目录清理发生在 `UpdateAsync` / `DeleteAsync` 之后、事务 COMMIT 之前，COMMIT 瞬间失败会留下悬空引用（ADR 0001 已记为接受）。
- 上传接口在写盘前校验编码占用；但编码占用校验与保存之间仍有并发窗口。
