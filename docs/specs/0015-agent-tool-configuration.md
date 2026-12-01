# Spec: Agent 工具配置取代用户工具配置

> Triage: `ready-for-agent`
> 术语遵循根 `CONTEXT.md`（Agent、Agent 工具、Agent 工具配置）；结构决策见 `docs/adr/0008-agent不绑模型与工具绑定合并为单表.md` 的「修订」节（2026-12-01）；聚合内子实体写法、校验三层划分、DTO 继承见 `Backend/AGENTS.md`。
> 2026-12-01 经设计访谈（grill-with-docs）三轮定稿，CONTEXT.md 与 ADR 0008 修订节已先行落盘。本 spec 推翻 spec 0010 中「用户工具配置是用户 + 工具维度的独立聚合、保存后跳转工具参数页」的全部结论；本 spec 是实现的唯一标准。

## Problem Statement

工具的参数值（比如某个 MCP 服务的 api_key）现在是按「用户 + 工具」存的：每个用户都得自己去「工具参数」页给自己要用的工具配一遍，同一个工具换一个 Agent 还得再配一遍，而且配置和「这个 Agent 到底绑了哪些工具」没有任何关系——解绑了工具，配置还留着；绑了工具，得先保存 Agent 再跳到另一个页面才能配。管理者想要的是：给某个 Agent 绑工具的时候顺手把参数填了，这个 Agent 的所有会话都用这份值，不再关心是哪个用户在跟它对话。

## Solution

把「用户工具配置」换成「Agent 工具配置」：配置是 Agent 聚合内的子实体，和 Agent 工具并列，随 Agent 的表单一起提交、一起保存。Agent 表单第二步勾选带参数的工具时，该工具行直接展开参数字段；整包绑定时包行下展开包内带参数工具的字段。保存 Agent 即配置完成，独立的「工具参数」菜单与整条「保存后跳转」流程删除。运行时按 Agent 取配置，有参数的工具变成 Agent 专属连接。

## User Stories

### 管理端

1. 作为管理者，我在 Agent 表单第二步勾选一个声明了参数的工具时，该工具行下方展开它的参数字段（按工具此刻的参数定义生成：名称标签、描述提示、必填星号、敏感值用密码框），以便绑定的同时就把参数填了。
2. 作为管理者，我勾某个工具包的「整包」时，包行下方展开包内全部带参数工具的字段，以便整包绑定也能一次配齐。
3. 作为管理者，已展开的参数字段里有必填项没填时，对应工具行标红，以便一眼看到还差什么。
4. 作为管理者，我取消勾选某个工具（或整包转单选时取消了其中一个）时，它已填的参数值随之丢弃、不再提交，以便解绑即失效、不留垃圾配置。
5. 作为管理者，我在整包状态下取消其中一个工具，整包勾选自动取消、包内其余工具转为单选保留，它们已填的参数值保留。
6. 作为管理者，带必填参数没填时「保存」仍可点，点击后弹出确认「N 个工具缺少必填参数，这些工具将不会被挂载，仍要保存？」，确认后照常保存，以便先建 Agent 稍后再配。
7. 作为管理者，没有标红工具时保存不弹确认、直接提交，成功后关闭表单并刷新列表。
8. 作为管理者，我编辑 Agent 时，表单回显它此刻的全部内容，包括每个已绑定工具已填的参数值（敏感值以明文回填在密码框里），以便接着改。
9. 作为管理者，编辑回显时字段按工具**当前**的参数定义生成、用已存的值回填，工具后来新增的必填参数显示为空并标红，以便知道工具定义变了要去补。
10. 作为管理者，我编辑 Agent 并移除某个工具后保存，这个工具的配置跟着消失；再次绑定时重新填。
11. 作为管理者，我新建 Agent 保存后只是关闭表单并刷新列表，不再被跳到别的页面。
12. 作为管理者，我在侧栏看不到「工具参数」菜单了，侧栏变为七项：对话 / Agent / 模型提供方 / 工具包 / 工具包分类 / 标签 / 设置。
13. 作为管理者，我直接访问 `/tool-configurations` 看到「页面未找到」。
14. 作为管理者，我提交了未绑定工具的配置（比如绕过前端），后端拒绝并提示，什么都不保存。
15. 作为管理者，我提交了没声明参数的工具的配置，后端拒绝并提示「工具 X 无需配置参数」，以便知道是前端状态出了问题而不是以为配上了。
16. 作为管理者，我提交的配置里有工具不存在时，后端拒绝，什么都不保存。

### 运行时

17. 作为对话用户，我跟某个 Agent 对话时，它绑定的带参数工具用**这个 Agent** 配置的参数值建立连接，与我自己的身份无关，以便同一 Agent 的所有人得到一致的工具行为。
18. 作为对话用户，Agent 绑了一个带必填参数的工具但没配齐时，这个工具本轮不挂载，我看到提示「工具「X」未配置参数，本轮未挂载」，其它工具照常可用。
19. 作为对话用户，Agent 整包绑定的工具包后来新增了一个带参数的工具，这个新工具对 Agent 不挂载并提示，不影响包内其它工具，不需要任何人回头改 Agent。
20. 作为对话用户，工具的参数定义后来变了（删掉了一个旧参数），Agent 配置里多余的值被忽略，对话照常进行。
21. 作为对话用户，工具后来新增一个必填参数而 Agent 没配，这个工具不挂载并提示，直到管理者补上。

### 后端 / 接口

22. 作为后端开发者，Agent 工具配置是 Agent 聚合内的子实体（`AgentId` / `ToolId` / `Values`），与 Agent 工具并列，没有独立用例、没有独立路由，随 Agent 的请求整体同步，以便配置与绑定在同一事务里一致。
23. 作为后端开发者，配置按具体工具 Id 存，与绑定形态（整包 / 单选）无关，以便整包绑定下的工具也能有自己的配置。
24. 作为后端开发者，创建与更新 Agent 的请求体带 `toolConfigurations: [{ toolId, values }]`，详情返回同样的形状，列表不带，以便编辑回填而列表不被拖重。
25. 作为后端开发者，提交里重复的工具 Id 是聚合内部不变量，在聚合的同步方法里断言；工具存在、在绑定集内、声明了参数这三条放 Handler，以便校验落在正确的层。
26. 作为后端开发者，必填参数是否有值**不在 Handler 校验**，运行时按工具当前定义解析并决定是否挂载，以便允许先建 Agent 稍后配。
27. 作为后端开发者，运行时不再按用户查配置表，直接读 Agent 聚合上的配置集合；MCP 连接池的键从用户 Id 换成 Agent Id，以便同一个 Agent 的所有人共享连接。
28. 作为后端开发者，用户工具配置的实体 / 用例 / 端点 / DTO / 缓存模型 / 测试 / 迁移映射全部删除，仓库里不再有「用户工具配置」这个概念。
29. 作为前端开发者，我执行 `pnpm gen:api` 后拿到 Agent 请求体与详情里的 `toolConfigurations` 字段，用户工具配置的六个端点从生成层消失；组件只从生成层导入，不手写 URL。
30. 作为测试者，我能在用例级验证：创建带配置 → 详情回显；更新改值 → 回显新值；解绑工具 → 配置消失；重复工具 Id / 工具不存在 / 未绑定工具的配置 / 无参数工具的配置各自被拒且不保存；必填缺值允许保存。
31. 作为测试者，我能在 HTTP 级验证：请求体带 `toolConfigurations` 创建成功且详情能取回；校验失败 400 + ProblemDetails；业务拒绝 400 + 消息文本；用户工具配置的旧路由 404 / 405。
32. 作为测试者，我能在实体映射冒烟测试里确认：配置随 Agent 保存自动生成雪花 Id、写入租户与 `AgentId`；连同 `Tools`、`ToolConfigurations` 一级预加载能查全；从集合移除后保存即软删；删 Agent 连带软删；值字典能 JSON round-trip。
33. 作为测试者，我能在运行时测试里确认：有配置的工具用配置值建连接；必填缺值的工具不挂载并产生提示；连接池按 Agent Id 区分。
34. 作为前端开发者，纯函数层覆盖：表单状态 ↔ 请求体（含配置）双向转换；勾选状态变化时配置值集合的跟随（取消工具丢弃、整包转单选保留、勾整包展开）；缺必填工具的判定。
35. 作为未来的实现 agent，我拿到本 spec 即可独立完成全部实现（决策均已定稿），不必再做架构裁决。

## Implementation Decisions

### 后端

- **实体**（严格 DDD，与 `AgentTool` 同形）：
  - 新建 `AgentToolConfiguration`（Agent 聚合内子实体，`FullAuditedEntity<long>` + `IMultiTenant`）：`AgentId`（私有 set，由聚合保存时写入）、`ToolId`、`Values`（`Dictionary<string, string>`，json 列）。`public static Create(toolId, values)`，工厂内不写任何校验；有一个 `UpdateValues(values)` 意图方法供同步时更新已存在的条目。
  - `AgentEntity` 新增一级子集合 `ToolConfigurations`（私有 set），新增意图方法 `SyncToolConfigurations(IEnumerable<AgentToolConfiguration>)`：以 `ToolId` 为键——提交里重复是聚合内部不变量，在此断言抛业务异常；已存在的保留并更新 `Values`，新出现的追加，未提交的从集合移除（已加载跟踪的条目保存时软删）。`Create` 工厂签名不变，配置由 Handler 在 `Create` 后立即调 `SyncToolConfigurations`（与 `Tools` 的处理方式一致，都在同一个 UoW 内）。意图方法沿 `SyncTools` 先例保持 `public`。
  - 删除 `UserToolConfiguration` 实体。
- **值解析**：`ToolParameterValueResolver.ResolveUserValues` 改名为 `ResolveValues`（去掉「用户」语义），签名与逻辑不变：按工具当前参数定义只保留有值的已声明 code、必填缺值抛异常。**管理端 Handler 不再调用它校验必填**（配置原样存）；它只在运行时解析时使用。
- **用例**（Application `Agents/`，不新建目录）：
  - `Create` / `Update`：`ValidateAsync` 扩展签名 `(name, tools, toolConfigurations, excludeId)`，在原有三条校验之后增加配置校验——配置里的 `ToolId` 去重后一次计数核对都存在（不存在抛「部分工具不存在，请刷新后重新选择」）；把这些工具的 `ToolPackageId` 一次投影取回，每个配置工具必须满足「被单选」或「所属包被整包绑定」，否则抛「工具「X」未绑定，不能配置参数」；同一批投影里带 `Parameters`，没声明参数的抛「工具「X」无需配置参数」。**必填缺值不在这里校验**。校验通过后 Handler 构造 `AgentToolConfiguration.Create` 交给 `SyncToolConfigurations`。更新时连同 `Tools` 与 `ToolConfigurations` 加载（跟踪）。
  - `Get`：连同 `Tools`、`ToolConfigurations` 一级预加载，`Adapt` 成详情，配置按 `ToolId` 排序。
  - `Delete`：连同两个集合加载后删聚合，配置随之软删。
  - `GetToolOptions`：不变（`AgentToolOptionItemDto` 已有 `ParameterCount`，前端用它判定哪些工具行展开字段；字段本身不含参数定义，前端需要参数定义生成表单——见下条）。
  - **`AgentToolOptionItemDto` 增加 `Parameters`**（工具的参数定义列表，值对象直出沿 ADR 0003），替代原「按工具 Id 再查详情」的方案：选项树是表单第二步的唯一数据源，带参数定义就不需要第二次请求。`ParameterCount` 保留（现有测试与判定在用）。
- **端点**（Service.Open）：`AgentService` 六条路由不变。删除 `UserToolConfigurationService` 端点类（`/UserToolConfigurations` 下全部六条路由随之消失）。
- **DTO**（Application.Contracts `Agents/Dtos/`）：
  - `CreateAgentDto` / `UpdateAgentDto` 新增 `ToolConfigurations: List<SaveAgentToolConfigurationDto>?`（null 与空列表等价）；`SaveAgentToolConfigurationDto { ToolId, Values: Dictionary<string, string>? }` 平铺不继承（与 `SaveAgentToolDto` 同口径）。
  - `AgentDetailDto` 新增 `ToolConfigurations: List<AgentToolConfigurationItemDto>`；`AgentToolConfigurationItemDto { ToolId, Values }` 平铺不继承（详情内嵌子实体条目不继承审计基类，沿 spec 0011 口径）。
  - `AgentItemDto` 不变（不带配置）。
  - 删除 `UserToolConfigurations/Dtos/` 下全部 DTO。
- **Validator**（FluentValidation，类级 `[AutoValidation]`，新建 / 更新两个 Validator 规则相同）：
  - `ToolConfigurations` 为 null 放行；非 null 时每项：`ToolId` > 0；`Values` 为 null 放行，非 null 时每个 key 非空、每个 value 可为空串。
  - 列表内 `ToolId` 不重复**不写在 Validator**（它是聚合内不变量，由 `SyncToolConfigurations` 断言）。
  - 删除 `SaveUserToolConfigurationDtoValidator` / `SaveUserToolConfigurationsDtoValidator`。
- **删除清单**（后端）：`UserToolConfiguration` 实体；`Application/UserToolConfigurations/` 整个目录（Command × 3、Query × 3、Handler × 2、Validator × 2）；`Application.Contracts/UserToolConfigurations/` 整个目录；`UserToolConfigurationService` 端点类；`Caching/Models/UserToolConfigurationCacheModel`；`ServiceOpenTestHost` 中只为用户工具配置存在的假当前用户替换（`DevelopmentCurrentUser` 若还有别的消费方则保留——需核：`ConversationFileHandler` 也用 `ICurrentUser`，所以**保留**）；测试 `UserToolConfigurationTests`、`SaveUserToolConfigurationDtoValidatorTests`、`SaveUserToolConfigurationsDtoValidatorTests`、`UserToolConfigurationHttpTests`、`DtoShapeHttpTests` 里的用户工具配置用例、`ToolParameterValueResolverTests` 改名为新方法名。
- **运行时**（`Cike.OS.Runtime`）：
  - `ToolResolver.ResolveAsync`：不再注入 `UserToolConfiguration` 仓储；参数改为接收 `agent.ToolConfigurations`（调用方 `AgentRunner` / `ConversationCommandHandler` 在已加载 Agent 的地方传入；`FindAgentAsync` 要改为连同两个集合加载）。按 `ToolId` 建字典，`ResolveValues` 解析后建连接；必填缺值 → 不挂载并提示「工具「X」未配置参数，本轮未挂载」。
  - `McpConnectionCache`：键的 `UserId` 字段改为 `AgentId`（`long?`），`GetOrCreateAsync` / `Evict` 签名随改；`EvictUser` 方法**删除**（保存 Agent 不再驱逐连接——配置值进键，值变了自然是另一条连接；旧连接按空闲超时自然淘汰）。
  - `ToolWarmer.WarmInBackground`：签名 `(tenantId, agentId)`，去掉 `userId`；改为从 Agent 的配置集合取值预热有参数的工具（原来只预热无参数工具）。
  - `TurnRequest`：`UserId` 字段**保留**（会话文件归属仍需要），只是 `ToolResolver` 不再读它。
  - `ToolService.cs`（半成品，已判定废弃、尚未清理）：本 spec **不修复它**，只删掉其中对 `UserToolConfigurationCacheModel` 的引用以免编译失败——若该文件此时仍存在且仍引用缓存模型，直接删除整个文件（上一轮访谈已裁决整体废弃）。
- **EF 与数据**：
  - `AgentEntityConfigurations`：新增 `HasMany(ToolConfigurations).WithOne().HasForeignKey(AgentId).OnDelete(Cascade)`；`AgentToolConfiguration` 映射：`Values` json 列转换（与 `AgentOptions` 同一套 `JsonHelper`，`AllowOutOfOrderMetadataProperties` 沿用）、索引 `TenantId`、`AgentId`、`(AgentId, ToolId)` 非唯一（沿 ADR 0001——同一 Agent 上「解绑 → 再绑回同一工具」会留下软删行，唯一索引会撞键；「同一工具只配一次」由聚合内断言保证。**实施时修正**：访谈 Q10 原定唯一索引，CodeReview 指出软删冲突后改非唯一）。
  - DbContext 删除 `UserToolConfigurations` DbSet，新增 `AgentToolConfigurations` DbSet。
  - **新增一个 EF 迁移**（在 `20261129153257_ConversationRuntime` 之后）：删除 `UserToolConfigurations` 表；新建 `AgentToolConfigurations` 表（`AgentId` 级联外键指向 `Agents`、`ToolId`、`Values` json、审计列、`TenantId`）+ 非唯一索引 `(AgentId, ToolId)`。dev 库 `UserToolConfigurations` 里的旧数据清空不迁移；该表没有被别的表引用，正常 `dotnet ef database update` 即可（不需要像 ADR 0008 那样先硬删）。迁移只能由 `dotnet ef` 生成，不手改。
- **文档同步**：`Backend/AGENTS.md` 的实体映射分组描述补 `AgentToolConfiguration`；`Frontend/cike.os/AGENTS.md` 的目录结构删 `tool-configurations/`、测试说明同步；spec 0010 顶部加一行修订注记指向本 spec。

### 前端

- **路由与菜单**：删除 `/tool-configurations` 路由；侧栏变七项（对话 / Agent / 模型提供方 / 工具包 / 工具包分类 / 标签 / 设置），由路由 meta 推导，不手改导航配置。
- **删除清单**：`pages/ToolConfigurationsPage.vue`；`components/tool-configurations/` 整个目录（Card / EditDialog / BatchDialog / `ToolParameterFields.vue` / `tool-configuration-form.ts` + 测试）。**`ToolParameterFields.vue` 先迁再删**：它是按参数定义生成字段的展示组件，Agent 表单要复用——搬到 `components/agents/` 下改名 `AgentToolParameterFields.vue`，去掉敏感值眼睛切换（Agent 表单里用密码框不需要「点击显示」，敏感值直接是密码框）。
- **Agent 列表页**：删除 `pendingParameterToolIds` 跳转逻辑与对 `getApiV1UserToolConfigurationsToolOptions` 的调用；保存成功一律关闭并刷新。
- **Agent 表单**（`AgentFormSheet`，新建 / 编辑共用两步抽屉）：
  - 第二步「工具包」的勾选列表（`AgentToolPicker`）：工具行（`parameterCount > 0`）被勾选时，行下方展开该工具的参数字段（用选项树里该工具的 `parameters` 生成，`AgentToolParameterFields`）；整包勾选时包行下展开包内全部带参数工具的字段。取消勾选即收起并丢弃值。
  - 底部「保存」：先跑现有校验（第一步），通过后若存在缺必填的工具 → 弹确认框「N 个工具缺少必填参数，这些工具将不会被挂载，仍要保存？」；确认后提交。无标红则直接提交。
  - 编辑：`agentFormFromDto` 用详情的 `toolConfigurations` 回填每个工具的值；字段按选项树（工具当前定义）生成。
- **纯函数层**（`agent-form.ts`）：
  - `AgentFormState` 新增 `toolConfigurations: Record<string, Record<string, string>>`（工具 Id → 参数 code → 值）。
  - `agentFormToBody` 输出 `toolConfigurations`，**只包含仍生效工具的条目**（单选行本身 + 整包行对应包下的全部工具）且值字典非空；取消勾选的工具不输出。`agentFormFromDto` 从详情回填。
  - 勾选变化时**不在各个 toggle 函数里维护配置**：状态里允许残留已取消勾选工具的值，由 `agentFormToBody` 的「只输出仍生效工具」统一过滤。纯函数只新增「生效工具集」一个判定 + 过滤，`toggleTool` / `selectWholePackage` / `unselectWholePackage` / `unselectToolUnderWholePackage` 签名不变。
  - 新增 `missingRequiredTools(form, options): string[]`（生效工具中带必填参数但值缺失的工具 Id）供标红与确认框计数。
  - 删除 `pendingParameterToolIds`。
- **API 层**：后端跑起后 `pnpm gen:api` 重新生成，组件只从生成层导入。

## Testing Decisions

- **测试接缝**（全部沿用现有五个，不新增）：
  - 后端业务规则：发布 Command / Query（用例级 SQLite 宿主）。先例 `AgentTests`。
  - 后端校验：FluentValidation `TestValidate`。先例 `AgentDtoValidatorTests`。
  - HTTP 形状：`ServiceOpenTestHost`。先例 `AgentHttpTests`、`DtoShapeHttpTests`。
  - EF 行为：`EntityConfigurationSmokeTests`。
  - 运行时：`ConversationRuntimeTests`（假模型 / 假连接工厂）。
  - 前端：纯函数 vitest + 浏览器走查兜底。先例 `agent-form.test.ts`、`nav-items.test.ts`。
- **好的测试**：只断言可观察行为——保存后详情读出来是什么、什么被拒绝、HTTP 状态码与响应体形状；不断言私有方法、不依赖 SQL。
- **用例清单**：
  - `AgentTests` 扩展：创建带两个工具配置 → 详情回显且按 ToolId 排序；更新改一个值 → 回显新值；更新移除一个工具（提交里不再带它的配置）→ 配置消失；更新把配置从工具 A 改到工具 B → 回显 B；提交重复 ToolId → 被拒不保存；配置工具不存在 → 被拒；配置了未绑定工具 → 被拒「未绑定」；整包绑定下配置包内工具 → 放行且回显；配置了无参数工具 → 被拒「无需配置参数」；必填缺值 → **放行**并原样保存；别的租户 Agent 的更新照旧「不存在」。
  - `AgentDtoValidatorTests` 扩展：`ToolConfigurations` 为 null 放行；每项 `ToolId = 0` 拒；`Values` 为 null 放行；key 为空拒。
  - `AgentHttpTests` 扩展：带 `toolConfigurations` 创建 → 200 返回 Id、详情回显；校验失败 400 ProblemDetails；业务拒绝 400 文本；`/UserToolConfigurations/PagedList` → 404 或 405（路由已不存在）。
  - `EntityConfigurationSmokeTests` 扩展：Agent 带工具 + 配置保存 → 雪花 Id、租户、`AgentId` 写入；一级预加载查全两个集合；从集合移除配置后保存软删；删 Agent 连带软删；`Values` JSON round-trip（含特殊字符的值）。
  - `ConversationRuntimeTests` 扩展：有配置的工具用配置值建连接（假连接工厂记录收到的 values）；必填缺值的工具不挂载且 Notices 含工具名；同 Agent 不同用户共享同一连接（假连接池记录键）。
  - 前端 `agent-form.test.ts` 扩展：表单带配置 → 请求体只含生效工具的配置；取消勾选后配置不输出；整包转单选保留仍勾选工具的配置；`missingRequiredTools` 判定；详情回填。
  - 前端 `nav-items.test.ts`：nav 为七项且不含「工具参数」。
- **验收链**：`dotnet build` 0 新增警告、`dotnet test` 全绿；抓 swagger 核对 `toolConfigurations` 形状；`pnpm gen:api` 后看生成层 diff（用户工具配置六条消失、Agent 请求体与详情多出字段）；`pnpm build`（含 vue-tsc）与 `pnpm test` 通过；迁移应用到 dev MySQL；浏览器走查：新建 Agent（整包 + 单选，各带参数）→ 行内填参数、缺必填标红 → 保存弹确认 → 确认 → 列表 → 编辑回显值 → 取消一个工具保存 → 再编辑确认配置消失 → 侧栏七项 → 访问 `/tool-configurations` 为未找到。

## Out of Scope

- `ToolService.cs` 半成品的重写（上一轮访谈已裁决废弃，本 spec 只保证它不阻塞编译）。
- 配置值的加密存储 / 读取侧脱敏（敏感值在详情里原样返回，与现状一致）。
- 工具参数定义变更时对 Agent 配置的主动同步 / 守护（运行时按当前定义解析即止）。
- 会话级 / 用户级的参数覆盖；运行时临时改参数。
- 权限体系；其它聚合的边界复核。

## Further Notes

- **发布通道**：issue tracker 与 triage 标签词表仍未配置（`docs/agents/` 不存在、本机无 gh CLI），本 spec 沿前例以仓库内 markdown 落盘并标注 `ready-for-agent`。
- **设计来源**：2026-12-01 设计访谈三轮定稿；被否决的方案（保留独立聚合根只换 UserId、配置存进 AgentTool 的 json 列）见 ADR 0008 修订节。
- **一处对访谈 Q2 原推荐的修订**（已在 Q12 确认）：必填缺值**不禁用保存**，改为确认框放行。
- **`ToolParameterValueResolverTests` 的处置**：现有测试直接测 `ResolveUserValues`，改名后跟着改；它验证的是「必填缺值抛异常」这一运行时行为，与本 spec「Handler 不校验必填」不冲突。
- **环境事实**：前端开发环境地址指向 https 端口，后端须以 `https` launch profile 启动；运行中的主服务会锁输出 DLL，编译前先停、验证完再拉起；用户常自己开着 Vite，不要动。
- **风险**：`DevelopmentCurrentUser` 仍被 `ConversationFileHandler` 等消费，**不要删**；`(AgentId, ToolId)` 唯一索引在 SQLite 测试库与 MySQL 上的行为一致性由 EF 冒烟测试覆盖。

## 实施结果（2026-12-01，未提交待 review）

- **后端**：`AgentToolConfiguration` 子实体 + `AgentEntity.ToolConfigurations` / `SyncToolConfigurations`；`AgentCommandHandler.ValidateAsync` 扩展（单选工具与配置工具合成一批，一次 `GetCountAsync` 核存在 + 一次投影取回所属包与参数定义，内存里校验「在绑定集内」「声明了参数」）；`AgentQueryHandler` 详情与选项树加载 / 带出配置；`Create/Update/Detail` DTO 加 `ToolConfigurations`，`AgentToolOptionItemDto` 加 `Parameters`；`SaveAgentToolConfigurationDtoValidator`（ToolId > 0、Values 为 null 放行、key 非空）。Runtime：`ToolResolver` 读 `request.Agent.ToolConfigurations`、不再注入配置仓储；`McpConnectionCache` 键 `UserId → AgentId`、`EvictUser` 删除；`ToolWarmer` 按 Agent 配置值预热有参数工具；`ToolParameterValueResolver.ResolveUserValues → ResolveValues`。迁移 `20261201090802_AgentToolConfiguration`（删 `UserToolConfigurations` 表、建 `AgentToolConfigurations` + 级联外键 + `(AgentId, ToolId)` **非唯一**索引）已应用到 dev MySQL。
- **删除清单（实际）**：除 spec 列出的之外，还有 spec 未列的三处——`ToolEntityConfigurations.cs` 里的 `UserToolConfigurationEntityConfiguration`；`ToolCommandHandler.DeleteAsync` 里「删工具连带删用户工具配置」的逻辑与仓储注入（配置进 Agent 聚合后不再随工具删除，工具删了配置成悬空引用、运行时读不到工具自然不挂载）；`ConversationQueryHandler` 的 `ICurrentUser` 注入（`WarmTools` 不再传 userId 后无人用）。半成品 `Runtime/Tools/ToolService.cs` 已整体删除（它引用了被删的缓存模型，且上一轮访谈已裁决废弃）。`DevelopmentCurrentUser` 保留（会话文件仍用）。
- **测试**：后端 250/250（删 5 个旧测试文件，`AgentTests` 加 11 个用例、`ConversationRuntimeTests` 加「用配置值建连」「Warmer 跳过缺值不中断」并改连接池键用例为 AgentId、`EntityConfigurationSmokeTests` 的 Agent 用例扩展到两个子集合、`DtoShapeHttpTests` 换成「带配置创建 + 详情回显 + 列表不带 + 旧路由 404」）；前端 vitest 63/63（删工具参数 4 个用例、`agent-form.test.ts` 加 3 个）、vue-tsc 0 错、`pnpm build` 通过；`gen:api` 生成层 `UserToolConfigurations` 六条消失。
- **浏览器走查 13/13 PASS**：侧栏 7 项无「工具参数」；`/tool-configurations` 为 NotFound；勾带参工具行下展开密码框 + 标红 + 提示；填值后红字消失；无缺值保存不弹框直接成功，请求体 `tools` 2 行 / `toolConfigurations` 1 项；编辑回填；取消勾选后字段收起、保存后配置消失；缺必填时确认框「有 1 个工具缺少必填参数」，「回去填写」不保存、「仍要保存」成功；控制台 0 错误（无 Vue warn）。走查造的 Agent `走查-工具配置-k7q2` 保留给 review。
- **与 spec 的偏离**：① **`(AgentId, ToolId)` 唯一索引 → 非唯一**（CodeReview 必须修 #1）：访谈 Q10 定的唯一约束漏了「同一 Agent 解绑再绑回同一工具」这条路径——软删行仍在表里，再绑回时全局过滤器找不到它、插入新行就撞唯一键 500，正是 ADR 0001 要避免的场景；改为非唯一并补用例 `Update_RemoveThenReAddConfiguration_ForSameTool_Succeeds`。**这是对用户已确认决策的推翻，需用户知悉。** ② spec 写「取消勾选即收起并丢弃值」，实现是**字段收起、状态里允许残留**，由 `agentFormToBody` 的「只输出仍生效工具」过滤；③ `ensureValueDictionaries` 是实现时补的；④ `AgentHttpTests` 未单独扩展，HTTP 形状由 `DtoShapeHttpTests` 新用例覆盖；⑤ `ToolWarmer` 预热改为与 `ResolveAsync` 同口径「先判后跳」（CodeReview 必须修 #2：原写法让缺值的工具抛出并中断整批预热，且有参数但未配置的工具会用空参数握手），补用例 `ToolWarmer_SkipsUnconfiguredTools_AndStillWarmsTheRest`；⑥ `AgentToolParameterFields` 改为 emit 新字典、父组件写回（CodeReview 应修 #4：原写法原地改 props，字典不存在时输入会写进被丢弃的临时对象），复测 9/9 PASS。CodeReview 应修 #3 指出的 Caching 项目重整与 Runtime csproj 对 Caching 的引用**不是本轮改动**（工作区里别的会话的半成品，本轮只删了 `UserToolConfigurationCacheModel.cs`）；本轮删掉半成品 `ToolService.cs` 后，Runtime 对 `Cike.OS.Caching` 的 ProjectReference 失去了全部消费者，**留给用户裁决是否移除**。CodeReview 应修 #5（`[AutoValidation]`）**不采纳**：同目录其它 Validator 均未标注该特性，框架自动扫描注册，spec 里的描述是从 0010 沿袭的不准确表述。
- **文档**：Backend/AGENTS.md（实体映射分组补 `AgentToolConfiguration`、Runtime 描述、新增「聚合内多个子实体并列」与「必填不在管理端校验」两条、测试宿主与跨表分页先例措辞）、Frontend/AGENTS.md（目录结构、测试说明、编辑先例、卡片先例、新增「缺值不阻断但要确认」交互条）、spec 0010 顶部修订注记、CONTEXT.md 与 ADR 0008 修订节（访谈期已落，迁移条改为非唯一索引）。
