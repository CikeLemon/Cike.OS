# 0004 模型提供方 / 工具 / 用户工具缓存同步与手动刷新

标签：`ready-for-agent`（tracker 未配置，先落本地；运行 `/setup-matt-pocock-skills` 后再搬运）

架构取舍以 `docs/adr/0005-模型工具用户工具缓存只读不回库写时同步加手动刷新.md` 为准；术语沿用 `CONTEXT.md`（模型提供方 / 模型 / 工具 / 已安装工具包 / 启用 / 参数值）。本 spec 建立在 spec 0001（模型提供方 / 工具包 / 工具 CRUD）与 spec 0002（用户安装工具包与启用工具）已实现的基础上，只做后端，不动前端、不动对话运行时。

## Problem Statement

对话运行时每处理一条消息，都要按 id 去库里查模型提供方（拿协议、地址、密钥），按用户查他启用的工具和参数值。这些是高频、只读、变化很少的查询，随用量上来会一直压在数据库上。

项目里已经建好了缓存类库 `Cike.OS.Caching`（两级缓存的封装、各缓存模型、按工具包查工具的索引），但它整个是空转的：模块没挂进依赖树、服务在 DI 里根本没注册，没有任何地方往里写、也没有任何地方从里读。等于地基铺了、房子没盖。

## Solution

把「模型提供方（连同它名下的模型）、工具、用户工具」这三类数据接进缓存，让缓存始终跟着库走：

- **写时同步**：这三类的每一次增、删、改，都在原来那个操作里顺手把缓存也改成最新值（不是删掉等下次回填）。连带删除（删工具会连带删各用户对它的启用记录，等等）也跟着一起清缓存。
- **手动全量刷新**：提供一个「刷新全量缓存」的接口，我部署完、或者 Redis 被清空/重启之后，手动调一次，就把这三类数据从库里整个重新灌进缓存。每个模块也各有一个自己的刷新命令，全量刷新就是挨个触发它们。
- **读契约**：缓存读不到就返回 null，不回库兜底。这样缓存就是读的唯一来源，所以条目永不过期、且必须靠写同步和手动刷新喂饱。

本期**不改对话运行时的读路径**——运行时当前仍然读库，把它接到缓存上是后续一次单独的手动重构。本期做的是把缓存喂饱、维护对，为那次重构铺好路。

## User Stories

### 写时同步：模型提供方

1. 作为平台管理员，我想新建一个模型提供方后它的连接信息和名下模型立刻进缓存，以便将来运行时读缓存就能拿到，不用再查库。
2. 作为平台管理员，我想修改一个模型提供方（含增删改它名下的模型）后，缓存里那一条整个被覆写成最新，以便读到的协议、地址、密钥、模型列表都是新的。
3. 作为平台管理员，我想删除一个模型提供方后它从缓存里消失，以便运行时不会读到一个已经不存在的提供方。
4. 作为平台管理员，我想模型提供方在缓存里是「连着名下模型的一整条」，以便运行时按提供方 id 读一次就拿到它和它的模型，不用读两处。
5. 作为平台管理员，我想「拉取模型」这个只填表单、不落库的动作不碰缓存，以便缓存只反映真正持久化的数据。

### 写时同步：工具

6. 作为平台管理员，我想新建一个工具后它立刻进缓存，并挂到它所属工具包的索引下，以便将来按工具包查工具时能查到它。
7. 作为平台管理员，我想修改一个工具（名称、描述、参数定义、设置、是否需确认）后缓存里那一条被覆写成最新，以便读到的是新定义。
8. 作为平台管理员，我想删除一个工具后它从缓存和它所属工具包的索引里一起消失，以便不会读到幽灵工具。
9. 作为平台管理员，我想删除一个工具时，各用户对这个工具的启用记录和参数值也一并从缓存里清掉（跟着库里的连带软删走），以便运行时不会读到一个已经不存在的工具的启用状态。

### 写时同步：用户工具

10. 作为使用者，我想打开或关闭某个工具的启用开关、或改我填的参数值后，我这条用户工具记录立刻在缓存里更新，以便将来对话读缓存时拿到的是我最新的启用状态和参数值。
11. 作为使用者，我想我在缓存里的用户工具记录按「我这个用户」单独记一份索引，以便运行时查「我启用了哪些工具」时只捞我的、不会把别人的记录也拉出来。
12. 作为使用者，我想安装一个工具包后，包内当时每个工具给我写的那条启用记录都进缓存并挂到我的用户索引下，以便装完就能被读到。
13. 作为使用者，我想卸载一个工具包后，这个安装记录下我所有的用户工具记录都从缓存和我的用户索引里清掉，以便不会读到已卸载包的启用状态。
14. 作为使用者，我想安装记录本身（我装了哪个包）不进缓存，以便缓存里只放运行时真正会读的东西。

### 手动刷新

15. 作为部署者，我想有一个「刷新全量缓存」的接口，部署完之后手动调一次，就把模型提供方、工具、用户工具三类从库里整个灌进缓存，以便缓存从空变成可用。
16. 作为部署者，我想在 Redis 被清空或重启之后调这个接口就能把缓存恢复，以便不用重启应用。
17. 作为部署者，我想刷新是「先清空这个模块在缓存里的全部数据、再从库里全量重灌」，以便连「有人绕过系统直接在库里删了行」这种缓存比库多的情况也能被纠正。
18. 作为部署者，我想每个模块（模型提供方 / 工具 / 用户工具）各有自己的刷新命令，以便将来只刷某一类时能单独触发；全量刷新就是挨个调这三个。
19. 作为部署者，我想刷新用户工具时，所有用户的「按用户索引」都被重建，以便刷新后每个用户的启用集合都查得到。

### 缓存范围与前提

20. 作为开发者，我想缓存范围明确只有模型提供方（含模型）、工具、用户工具三类，以便不缓存运行时不读的 UserToolPackage / ToolPackage。
21. 作为开发者，我想那个已经建好但没人读的 `UserToolPackageCacheModel` 被删掉，以便缓存模型和实际用途一致、不留死代码。
22. 作为开发者，我想缓存类库的模块被正确挂进依赖树、三类缓存服务在 DI 里注册得上，以便写同步和刷新真的能跑起来（当前它是空转的）。
23. 作为开发者，我想缓存条目两级都不设过期时间，以便「读只认缓存、不回库」时不会因为条目到期而永久读不到数据。
24. 作为对话运行时（将来的读方），我想按提供方 id 能从缓存读到协议、地址、密钥和模型列表，以便构造模型客户端时不查库。
25. 作为对话运行时（将来的读方），我想按工具 id 集合、或按工具包 id 能从缓存读到工具定义，以便构造可调用工具集时不查库。
26. 作为对话运行时（将来的读方），我想按用户 id 能从缓存读到该用户启用的工具和参数值，以便按人隔离地装配工具。

### 隔离与一致

27. 作为使用者，我想缓存里我的用户工具记录只按我的用户 id 索引、别人查不到，以便凭证和启用状态不串号。
28. 作为平台管理员，我想缓存键按租户分（当前单租户），以便将来开多租户时各租户的数据天然隔开。
29. 作为开发者，我想写同步就放在原来那个增删改的 Handler 里、紧跟写库之后，以便和既有的「更新工具后顺手删旧技能包目录」是同一个位置、同一种写法，逻辑集中好读。
30. 作为开发者，我想实体映射成缓存模型一律用 Mapster，多态的设置值对象（模型提供方设置、工具设置）映射时具体类型不丢，以便缓存里存的设置和库里一致、运行时能正确分派。

## Implementation Decisions

### 模块接线（第 0 步，否则下面全都跑不起来）

- `Cike.OS.Caching` 的模块当前没有任何模块依赖它，所以它注册的 `ICacheService<>`（开放泛型 → `BaseCacheService<>`）和 `IToolCacheService` 都不在 DI 里。把应用层的模块依赖从框架的 `CikeCachingModule` 改成本项目的 `CikeOSCachingModule`（后者本身依赖前者，传递带进框架的缓存模块），使三类缓存服务注册进宿主。
- 应用层需要新增对 `Cike.OS.Caching` 项目的引用，供 Handler 注入缓存服务、写同步与刷新。

### 缓存范围

- 只缓存三类：模型提供方（`ModelProviderCacheModel`，内含 `ModelCacheModel` 列表）、工具（`ToolCacheModel`）、用户工具（`UserToolCacheModel`）。
- 删除 `UserToolPackageCacheModel`（运行时不读安装记录）。不缓存 `ToolPackage`。
- 模型不单独建缓存键：它是提供方缓存条目里的嵌套元素，随提供方一起读写（ADR 0005 / spec 的 Q3 决定）。

### 写时同步（放在各 Handler，紧跟仓储写之后；写的是新值，不是删除失效）

- **模型提供方**：创建 / 更新后，把聚合（连同已加载的 Models）用 Mapster 映射成 `ModelProviderCacheModel`，`SetAsync` 写入（键为提供方 id）；删除后按 id `RemoveAsync`。拉取模型（只填表单、不落库）不碰缓存。
- **工具**：创建 / 更新后经 `IToolCacheService.SetAsync` 写入——该服务已在写入时维护「按工具包记的工具 id 索引」；删除经 `IToolCacheService.RemoveAsync`，它已在删除时从包索引里摘掉。删除工具还要连带清用户工具缓存：先查出将被连带软删的 `UserTool` 的 id 集合（当前用 `ExecuteDeleteAsync` 按 `ToolId` 删，拿不到 id，需先查一次 id），经 `IUserToolCacheService.RemoveRangeAsync` 清掉这些条目及其用户索引，再执行库删除。
- **用户工具**：更新（启用开关 / 参数值，是 upsert）后经 `IUserToolCacheService.SetAsync` 写入，维护「按用户记的工具 id 索引」。
- **安装 / 卸载工具包**：安装时为包内每个工具写的 `UserTool` 行，经 `IUserToolCacheService.SetListAsync` 批量写入并挂到该用户索引；卸载时删掉的 `UserTool` 行经 `IUserToolCacheService.RemoveRangeAsync` 清掉。安装记录 `UserToolPackage` 本身不进缓存。
- 连带删除由发起删除的那个 Handler 负责把受影响的缓存键一并清掉。逐接口清单见下表。

### 新增用户工具缓存服务

- 新增 `IUserToolCacheService : ICacheService<UserToolCacheModel>`，镜像 `IToolCacheService` 的结构：一个「按用户记的工具 id 索引」键（按租户 + 用户 id），重写批量写入 / 批量删除以维护该索引，并提供一个按用户 id 读取该用户全部用户工具条目的方法（供运行时将来读，也供测试断言）。
- 注册为 scoped（与已修正的 `ToolCacheService` 一致，`ICurrentTenant` 是 scoped，不能注册成单例）。

### 映射

- 实体 → 缓存模型一律 Mapster（`Adapt`），不手写逐字段赋值。
- 多态值对象（`ModelProviderSetting`、`ToolSetting` 及其子类型）沿用仓库既有的多态映射配置，确保具体子类型不丢（历史踩坑：多态集合 `Adapt` 会丢类型）。参数定义列表、参数值字典随映射一并带过去。

### 手动刷新

- 每个模块一个「刷新缓存」命令 + Handler，放在各自的 Application 目录（模型提供方 / 工具 / 用户工具），遵循「一个聚合一套目录」的既有约定。刷新逻辑：先清空本模块在当前租户下的全部缓存数据（条目 + id 清单 + 次级索引——工具的包索引、用户工具的用户索引），再从库里全量查出、Mapster 映射、批量 `SetList` 重灌。
- 清空需要一个「清掉本模块本租户全部」的能力：因为次级索引的结构只有各缓存服务自己知道，这个清空操作放在缓存服务上（枚举当前 id 清单 → 复用既有的批量删除逻辑清条目与次级索引 → 清 id 清单），刷新命令调用它。
- 一个「刷新全量缓存」端点（放 Service.Open，手动调用，约定路由）：依次触发三个模块的刷新命令。
- 当前单租户，刷新在当前租户上下文里跑；按租户分键只为将来扩展，不做遍历所有租户。

### 读契约与过期

- 缓存读不到返回 null、不回库（基类现有行为即是）。本期不接运行时读路径。
- 两级缓存都不设过期时间：写缓存时不传任何过期选项，`appsettings` 不配 `RedisConfig` / `MultilevelCache` 的 TTL。保持现状即可（当前没配）。

### 逐接口缓存动作清单

| 接口 / 动作 | 缓存动作 |
|---|---|
| 创建模型提供方 | 写 `ModelProvider` 条目（含 Models） |
| 更新模型提供方 | 覆写 `ModelProvider` 条目（含 Models） |
| 删除模型提供方 | 删 `ModelProvider` 条目 |
| 拉取模型 | 不碰缓存（不落库） |
| 创建工具 | 写 `Tool` 条目 + 维护包索引 |
| 更新工具 | 覆写 `Tool` 条目（包索引不变） |
| 删除工具 | 删 `Tool` 条目 + 从包索引摘除；连带删各用户对该工具的 `UserTool` 条目 + 各自用户索引 |
| 更新用户工具（启用 / 参数值） | 写 / 覆写 `UserTool` 条目 + 维护该用户索引 |
| 安装工具包 | 写包内每个工具的 `UserTool` 条目 + 维护该用户索引 |
| 卸载工具包 | 删该安装记录下全部 `UserTool` 条目 + 该用户索引 |
| 刷新全量缓存 | 三模块各自「清空 + 全量重灌」 |

## Testing Decisions

好的测试只断言外部可观察行为（HTTP 状态码、响应体、以及**缓存里可观察到的结果**），不断言 Handler 内部调了哪个缓存方法几次。沿用仓库既有的最高接缝，不新增生产接缝：

**唯一接缝：后端 HTTP 宿主 `ServiceOpenTestHost`**（真实主服务入口 + SQLite 库）。先例是 `ModelProviderHttpTests` / `ToolHttpTests` / `UserToolHttpTests` / `ToolPackageHttpTests`。

- **测试里给缓存换一个内存后端**：宿主当前不 fake 缓存客户端，而两级缓存的真实实现要 Redis（测试环境没有）。做法是在宿主里 `Replace` 一个内存版 `IMultilevelCacheClient`（用一个字典存），让真实的 `BaseCacheService` / `ToolCacheService` / 新增的 `UserToolCacheService` 跑在这个内存后端上——这样写同步、次级索引、刷新逻辑都是真跑，只是底层存储换成字典。内存后端按「类型名 + 键」组合存储，复刻真实实现的键格式化，避免不同类型的同 id 条目相互覆盖。
- **写同步断言**：扩展现有的模型提供方 / 工具 / 用户工具 HTTP 测试——调完创建 / 更新 / 删除端点后，从一个 scope 解析对应缓存服务，断言缓存里的值与库一致（创建后有、更新后是新值、删除后为 null）。用户工具的断言经「按用户 id 读」的方法验证条目与用户索引都在。
- **连带删除断言**：删除工具后，断言该工具的 `Tool` 条目没了、包索引里摘掉了，且各用户对该工具的 `UserTool` 条目和各自用户索引也清了；卸载工具包后，断言该安装记录下的 `UserTool` 条目全清。
- **刷新断言**：先造库数据（经端点或直接写库并提交），把缓存清空 / 用空缓存，调「刷新全量缓存」端点，断言三类数据全部被灌进缓存（条目 + id 清单 + 次级索引都到位）；再造一条「库里有但缓存里没有」和一条「缓存里有但库里已直接删掉」的数据，刷新后断言前者进缓存、后者被清掉（验证「先清后灌」能纠正缓存比库多的情况）。
- **用户隔离断言**：换一个当前用户，断言按用户索引只捞到该用户自己的 `UserTool` 条目。

组件渲染 / 前端不涉及（本期纯后端）。运行时读缓存的行为不在本期，不测。

## Out of Scope

- **对话运行时改读缓存**：`ConversationProcessor` 读模型提供方、`EnabledToolLoader` 读用户工具 / 工具，本期一行都不动，仍读库；把运行时接到缓存上是后续单独的手动重构（用户明确要自己做）。
- 缓存 `UserToolPackage` / `ToolPackage`（运行时不读）。
- 多租户遍历刷新（当前单租户；按租户分键只是为扩展预留）。
- Redis 的部署与连接配置本身（假定 Redis 可用；`appsettings` 不加 Redis 连接节、不加 TTL）。
- 缓存内容加密：提供方的 ApiKey、用户的参数值等敏感值明文进缓存，与它们在库里明文存储同口径（spec 0001 / 0002 已定），加密与密钥托管在范围外。
- 定时自动刷新 / 启动预热（只做手动刷新接口）。
- 读时回源、删除失效（cache-aside）——ADR 0005 已否决。
- 前端任何改动。

## Further Notes

- 写同步在 Handler 内、事务提交之前执行（框架的 COMMIT 在 Handler 返回之后）：万一提交失败回滚，缓存里会留下库里不存在的值，且因为读不回库不会自愈，要等下一次对同一条数据的写才覆盖。ADR 0005 已记录并接受这个小窗口（与既有「更新工具后删旧技能包目录」同一取舍）。两级缓存的写会经 Redis 广播到其它实例，脏值会一并扩散。
- 一旦将来运行时改成读缓存，Redis 就成为硬依赖：Redis 不可用时读缓存抛异常，拿不到模型和工具，对话直接失败。这是「只读缓存」的代价，ADR 0005 已记录。
- 敏感值（ApiKey、参数值）明文进 Redis：运维需知悉，Redis 的访问控制与库同级别对待。
- 删除工具时要先查一次将被连带删除的 `UserTool` id（因为 `ExecuteDeleteAsync` 是 set-based、不返回 id），这是为清缓存多付的一次查询，只在删除路径上发生。
- 缓存模型字段已核对与当前实体一一对应（`ModelProviderCacheModel`↔`ModelProvider`、`ModelCacheModel`↔`ModelEntity`、`ToolCacheModel`↔`Tool`、`UserToolCacheModel`↔`UserTool`），无需改字段，只删 `UserToolPackageCacheModel`。

## 实施结果（2026-12-08，未提交待 review）

代码已按本 spec 全部写完，**未提交**。改动清单：

- 接线：`CikeOSApplicationModule` 的 DependsOn 由框架 `CikeCachingModule` 换成 `CikeOSCachingModule`；`Cike.OS.Application.csproj` 与 `Cike.OS.Tests.csproj` 各加对 `Cike.OS.Caching` 的项目引用。
- 缓存层：4 个 `*CacheModel` 属性 `private set` → `public set`（Mapster 映射 + STJ 反序列化需要），删 `UserToolPackageCacheModel`；`ICacheService<TModel>` 加 `ClearAsync`，`BaseCacheService` 实现；新增 `IUserToolCacheService` + `UserToolCacheService`（按用户索引，scoped）。
- 写时同步：`ModelProviderCommandHandler` / `ToolCommandHandler` / `UserToolCommandHandler` / `UserToolPackageCommandHandler` 增删改后同步写/清缓存（工具删除先查连带 `UserTool` id 再清各用户缓存）；三个 `Refresh*CacheCommand` + 各 Handler 的 `RefreshCacheAsync`（清空 + `BeginAsNoTracking` 全量重灌）。
- 端点：`Service.Open/Services/CacheService.cs`，`POST /api/v1/Cache/Refresh`（`[MinimalApiRoute]` 显式路由，避开约定复数 `/Caches`）。
- 测试：`Infrastructure/InMemoryMultilevelCacheClient.cs`（内存替身，宿主里 Replace 掉 Redis）+ `CacheSyncHttpTests.cs`（6 个写同步/连带/刷新/隔离用例）+ `ColdCacheHttpTests`（冷缓存删除不抛）。

### 验证状态（重要）

- `Cike.OS.Caching` 单独 build：**0 警告 0 错误**。
- `Cike.OS.Application`：本次全部改动**编译器零错误零警告**——整包 build 只报 `Conversations/ConversationCommandHandler.cs` 第 107/108/110 行 `oldMessage` 未声明的 3 个 CS0103。
- **该 `oldMessage` 错误是仓库 HEAD 里就存在的**（`git show HEAD` 可证），是用户正在手动重构对话运行时留下的半成品，**不是本次改动引入，也未被本次改动触碰**。
- 因为它，`Cike.OS.Service.Open` 与 `Cike.OS.Tests` 依赖 Application 而**无法编译、测试无法运行**。`CacheService` 与两个测试文件属未经编译验证的代码（已尽量对照接口源码与既有 DTO 写法核准）。
- **下一步**：等 `ConversationCommandHandler.cs` 的 `oldMessage` 补全后，跑 `dotnet build Cike.OS.slnx` + `dotnet test Cike.OS.slnx`（或先过滤 `CacheSyncHttpTests` / `ColdCacheHttpTests` / `Tool*` / `ModelProvider*` / `UserTool*`）。

### CodeReview 结论

- 无阻断项。
- 一条「应修」已改：`BaseCacheService.RemoveIdListAsync` 原先读 id 清单后未判空，本次把删除接进缓存后，冷缓存（部署后/Redis 清空还没刷新）删除会 NRE→500；已加 `if (list is null or { Count: 0 }) return;`（与 `SetIdListAsync`/`ClearAsync` 对称），并补 `ColdCacheHttpTests` 覆盖。
- 一条「可选」未做，记为已知项：内存替身直接存取对象引用、绕过 STJ 序列化，所以多态 `Setting`、`Models` 子集合、`Values` 字典经真实 Redis 的 JSON 往返（`$type` 判别、`AllowOutOfOrderMetadataProperties`）没被测试覆盖；这属框架序列化行为，需真实 Redis 才能验证。

### 与本 spec 的偏离

1. 测试没有分散扩进现有的 `ModelProviderHttpTests`/`ToolHttpTests`/`UserToolHttpTests`，而是集中到新的 `CacheSyncHttpTests` + `ColdCacheHttpTests`——同一个 HTTP 宿主最高接缝，只是把缓存断言归置到一处，便于 review。
2. 刷新端点用 `[MinimalApiRoute("/api/v1/Cache/Refresh", "POST")]` 显式指定，不走约定路由（约定会把 `CacheService` 智能复数成 `/Caches`）。
