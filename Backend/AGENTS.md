
## Backend

本项目后端基于 Cike.Framework 开发。开始任何框架相关编码前，使用curl先抓取并遵循：

    https://raw.githubusercontent.com/MapleWithoutWords/Cike.Framework/main/docs/ai/README.md

按其路由表按需抓取同目录下的能力域详解文档（如 data-access.md、events-cqrs.md）。
框架行为以文档与源码为准，不要凭训练记忆推测；文档与源码冲突时以源码为准。

技术栈：.NET 10（net10.0）、Cike.Framework（版本以 `Directory.Build.props` 的 `CikeVersion` 为准）、EF Core 10.0.12 + MySQL（数据库名 `cike_OS`）、Redis（缓存/分布式锁）、Serilog、FluentValidation、Mapster。AI 运行时（独立类库 `Cike.OS.Runtime`）：Microsoft.Agents.AI 1.28.0（MAF）+ Microsoft.Extensions.AI 10.11（`IChatClient` / `ChatMessage` 抽象）、官方适配器（`Microsoft.Extensions.AI.OpenAI`、`Anthropic.SDK` 自带 `IChatClient`）、ModelContextProtocol .NET SDK 2.4；向量库 `Milvus.Client` 3.0（只在 `Cike.OS.Vector.Milvus` 里引用）；向量计算沿用 M.E.AI 的 `IEmbeddingGenerator<string, Embedding<float>>`，默认实现智谱 `embedding-3`（`Microsoft.Extensions.AI.OpenAI` 只在 `Cike.OS.Vector` 里引用）。

### 新代码放置规则

- 新实体/聚合根 → `Domain/Entities/`（当前实体平铺，会话重构时再按限界上下文分子目录）
- 新枚举/常量 → `Domain.Shared/Enums/`；需要被契约层复用的值对象 → `Domain.Shared/ValueObjects/`（直接作为 API 契约与持久化形状，不建 `*Dto` 镜像；多态值对象用 `[JsonPolymorphic]` + int 判别值，先例 `ModelProviderSetting` / `ToolSetting`）
- 手写 JSON 序列化/反序列化（EF 值转换等）一律走 `Domain.Shared/Json/JsonHelper`，不要各自传 `(JsonSerializerOptions?)null`：它的默认选项开着 `AllowOutOfOrderMetadataProperties`（MySQL json 列会重排成员，多态判别键 `type` 不保证在首位），关掉就会在线上读不出来。
- **多态值对象不要声明名为 `Type` 的属性**：Web 端 JSON 是 camelCase，`Type` 会变成 `type` 与判别键撞名（STJ 抛「conflicts with an existing metadata property name」，swagger 500）。也不要换成别的名字在基类上放「当前是哪个子类型」的投影属性（做过一版 `[JsonIgnore]` 的 `Protocol` 投影，用户否决后已删）：它是哪个子类就已经说明了类型，需要判断时直接用 `is` / 类型模式匹配（先例 `ModelProviderSetting` 与 `ModelProviderSettingRules`）。另：读侧实体 → DTO 一律走 Mapster `Adapt`（框架 README 的最佳实践），不要手写逐字段映射；含多态值对象也不例外——源和目标属性声明类型相同（都是抽象基类）时 Mapster 直接引用赋值，已实测（先例 `ModelProviderQueryHandler` / `ToolQueryHandler`）。需要回填的派生字段（如列表里要显示的标签名称）在 `Adapt` 之后单独赋值，跨表名称一次批量取回再填。**例外：元素是多态类型的集合（如 `IList<AIContent>`）不要 `Adapt`**——Mapster 会按声明类型逐个深拷贝元素，`$type` 与子类字段全部丢失（2026-12-05 实测：事件内容经 `Adapt` 后只剩 `annotations/additionalProperties`）。这种属性直接引用实体上的列表（先例 `ConversationQueryHandler.GetDetailAsync`）。
- 新用例 → Application 定义 Command/Query、Validator 与 `[LocalEventHandler]` Handler，Contracts 仅保留对外 DTO；通过 `ILocalEventBus.PublishAsync` 执行，不增加转发 AppService
- **AI 运行时代码 → `Cike.OS.Runtime`**（独立类库：Application 依赖它，它依赖 Domain / Memory / Caching / Vector，不依赖 Application / EF）。可替换的外部依赖一律抽接口，测试用假实现替换，不碰真模型 / Milvus / MCP。对话运行时的接缝：`IConversationProcessor`（处理一条助手消息：模型循环、工具、保存事件、等待确认、停止）、`IChatClientFactory`（按协议建 `IChatClient`）、`IEnabledToolLoader` / `IConversationToolFactory`（用户启用的工具 → 模型可调用的函数）、`IConversationEventNotifier`（进程内 SSE 通知）、`IFileStorage`（会话文件落盘、读取与访问地址；接口在 Runtime，应用层上传与运行时读取共用同一实现，本地实现 `LocalFileStorage` 在 Application）。运行时约定（2026-12-05 实测）：
  - 一条助手消息 = 一次处理过程，它的事件里**第一条是用户输入**（`role = user`），其后才是模型的回复、工具调用与结果（ADR 0003）；事件只追加，由自定义 `ChatHistoryProvider` 在每次模型调用后写入，所以要打开 `ChatClientAgentOptions.RequirePerServiceCallChatHistoryPersistence`。事件**不存序号与耗时**，重放按 `CreatedAt, Id` 排序（ADR 0007）；`ConversationMessage.Sequence`（会话内消息序号，触发器分配）是另一回事，保留。
  - **会话属于创建它的用户**：所有权判断统一用审计字段 `Conversation.CreatedBy`（long）与 `ICurrentUser.Id` 解析出的用户 Id 比较（`currentUser.GetUserId()`），会话上不另设 UserId；`ConversationMember` 表保留、当前不写数据。
  - **消息序号 `ConversationMessage.Sequence` 由数据库触发器分配**（ADR 0004）：程序不计算、不赋值，EF 配成插入时生成并回读；测试库（SQLite）由 `SqliteConversationSequenceInterceptor` 按同一规则分配。
  - **会话文件**：独立上传接口存盘并插入 `ConversationFile`（独立聚合根），发送消息时内容里用 `HostedFileContent`（`FileId` 指向它）引用；`SendAsync` 补上文件的会话 Id 与消息 Id，并把用户输入（含引用、不解析）存成第一个事件。真正交给模型时 `FileContentChatClient` 认 `HostedFileContent`、`ConversationFileContentBuilder`（Scoped，按 Id 查库）读取：文本类/PDF/Word 提取文字包成 `<file name="…">…</file>`，图片/音频以 `DataContent`（或按 `ImageDelivery` 配置以地址）交给模型，其余只给文件名。存储走 `IFileStorage`（`static_files`，`/static_files` 静态访问）；删除会话时按记录的 `StoragePath` 删盘（ADR 0006）。
  - **需要用户确认的工具用 MAF 自带的审批流**：工具包成 `ApprovalRequiredAIFunction`，模型发出调用时本次运行结束、消息进入「等待确认」；用户决定后带着 `ToolApprovalResponseContent` 从已保存的历史重新运行。不要自建「进程内阻塞等待」——那会在等用户期间一直占着作用域与数据库事务。因为每次运行都从数据库重建历史、没有跨请求的会话对象，必须设 `DisableApprovalResponseBinding = true`，否则框架因为没有登记过请求而把用户的决定当成无效。事件里只存 `FunctionCallContent`，不存审批请求与答复。
  - 一个工具连不上不能让整条回复失败：跳过它并在给模型的说明里注明（`ConversationToolFactory`）。
  - 向量索引只是召回用的派生数据：`MemoryVectorIndex` 的写入在向量服务不可用时只记警告，`MemoryContextProvider` 的召回失败也只记警告，回复照常进行。
- **向量存储抽象 → `Cike.OS.Vector`**（`IVectorStore`：`EnsureCollectionAsync(name, dimension)` / `UpsertAsync` / `SearchAsync(name, vector, topK, filter)` / `DeleteAsync(ids)` / `DeleteAsync(filter)` / `DeleteCollectionAsync` + `VectorRecord` / `VectorSearchHit` / `VectorFilter`（等值字段字典 + 可选某数值字段 ≤ 值）+ 进程内 `InMemoryVectorStore`（`Internals/`，默认实现），具体实现各自独立类库（`Cike.OS.Vector.Milvus` 的 `MilvusVectorStore`，固定形状：id / vector / text + 六个 Int64 标量列，只有这几个键能过滤）。**两个实现都标 `ISingletonDependency` 自动注册，要盖掉默认实现的一方标 `[Dependency(ReplaceServices = true)]`**：`InMemoryVectorStore` 随 Vector 模块注册为默认，`MilvusVectorStore` 标 `ReplaceServices` 盖掉它——用不用 Milvus 由宿主模块是否 `DependsOn(CikeOSVectorMilvusModule)` 决定（当前宿主不加载，dev / 测试都是进程内），模块里**不手写任何 services.AddXxx / TryAdd / Replace**，也不按配置切实现，更不要靠「后注册者胜出」的顺序去盖人（2026-12-03 被纠正：写了 `TryAddSingleton<IVectorStore, ...>` 被点名，改成靠注册顺序又被点名）。embedding 也在这个类库：`ZhipuEmbeddingGenerator` 标 `ISingletonDependency` 自动注册、`Configure<ZhipuEmbeddingOptions>` 写在 `CikeOSVectorModule`。换向量库或换 embedding 互不影响。
- **测试假实现同样走标记接口**：测试程序集里有模块类 `CikeOSTestsModule`，会被自动扫描——假实现标 `ISingletonDependency`，要顶掉真实实现的加 `[Dependency(ReplaceServices = true)]`（先例 `FakeCurrentUser` / `FakeEmbeddingGenerator`，`FakeChatClientFactory` 没有真实实现、标接口即可），`CikeOSTestsModule` 里不手写注册。唯一例外是 `ServiceOpenTestHost`（`WebApplicationFactory` 走真实主服务模块、不扫描测试程序集），只能在它的 `ConfigureServices` 里 `Replace`。
- **记忆机制 → `Cike.OS.Memory`**（独立类库，只依赖 `Cike.OS.Vector` 与 `Domain.Shared`，不引用 Domain / EF）：记忆分四类（用户 / 反馈 / 项目 / 参考，`MemoryType`），一条记忆是一个聚合根 `MemoryEntry`（在 Domain）。这里放的是与存储无关的部分：`IMemoryEntryStore`（常驻块读侧与落库，实现在 Application 的 `MemoryEntryStore`）、`IMemoryVectorIndex` / `MemoryVectorIndex`（按 `MemoryEntry.Id` 对齐的向量索引）、`IMemoryRecall` / `VectorMemoryRecall`（按内容召回）、`IMemoryExtractor` / `LlmMemoryExtractor`（让模型给出增 / 改 / 废的变更，解析与去敏在工程侧）、`MemoryActivation`（按激活度选常驻记忆、让长期不用的沉睡）。运行时的 `MemoryContextProvider` 只依赖这些接口。
- **后台事件里没有请求上下文**：继承 `BackgroundEvent` 的事件在独立 Scope 里消费，`ICurrentTenant`（AsyncLocal）不随之流动；消费 Handler 一律用事件里携带的 TenantId `using var _ = currentTenant.Change(tenantId)` 显式恢复，否则 `IMultiTenant` 的自动填值 / 过滤都会错（先例 `ConversationRuntimeEventHandler` / `MemoryExtractionEventHandler`）。后台事件不参与发布方的事务：Handler 可能早于发布方的提交开始执行，要先确认数据可见再处理（先例 `ConversationRuntimeEventHandler.ProcessAsync` 用 `FindAsync` 轮询）。**测试里直接 `CreateScope` 插数据时，`InsertAsync` 只保存不提交，必须再调 `IUnitOfWork.CommitAsync()`**，否则 scope 一释放数据就回滚，而 HTTP 请求里是由事件总线在最后提交的。
- **一个聚合根一套目录，不与别的聚合混放**：Application 与 Contracts 都按聚合根分目录（如 `ModelProviders/` 与 `Tags/` 各自的 `Commands/` `Queries/` `Validators/` 与 `Dtos/`），命名空间随目录走；端点类也一个聚合一个类。子实体的 DTO / Validator 跟着它的聚合根走。某个东西一旦升为聚合根，目录、命名空间、Handler、端点类要一起搬出去，不能留在原聚合的目录里（2026-11-27 用户点名：「独立聚合在 application 层应该独立一个目录，service 也应该单独一个类，混到一起像什么样子」）。
- **DTO 命名与字段（spec 0011，2026-11-28 用户定稿：一眼看懂、DTO 尽可能小）**：

  | 用途 | 命名 | 基类 |
  |---|---|---|
  | 单个实体的完整输出 | `XxxDetailDto` | `AuditedEntityDto<long>` |
  | 列表的一行（分页 / 非分页） | `XxxItemDto` | `AuditedEntityDto<long>` |
  | 详情内嵌的子实体条目 | `XxxItemDto` | 平铺，不继承 |
  | 其他功能形状（下拉候选、选项树节点） | `Xxx<功能>ItemDto`（Option / Basic / Summary…按用途起） | 平铺 |
  | 动作结果（非实体） | `XxxResultDto` | 平铺 |
  | 新增 / 编辑 / 保存 | `CreateXxxDto` / `UpdateXxxDto` / `SaveXxxDto`（Save = 新增修改一体或子项随父提交） | 平铺 |
  | 查询请求（筛选字段多时才建） | `GetXxxListRequestDto` / `GetXxxPagedListRequestDto` | `PagedAndSortedResultRequest` |

  裸 `XxxDto` 禁止；Query 类名跟功能词（`GetXxxDetailQuery`）。**输出 DTO 只放消费方实际读到的字段**（改字段前逐个接口查前端手写代码读了什么，没读的干掉，列表不复用详情）；需要外发软删标记才 `FullAuditedEntityDto<long>`，只要 Id 的轻量选项用 `EntityDto<long>`；输入 Dto 与非实体结果 Dto 平铺。一类型一文件，文件名随类名。先例：`ToolPackageItemDto`（无 Readme / 分类 Id）/ `ToolPackageDetailDto`、`ToolItemDto`（参数只给 `ParameterCount`）/ `ToolDetailDto`、内嵌子实体 `AgentToolItemDto` / `ModelItemDto`（平铺）。分页：参数用 `PagedAndSortedResultRequest` 对象承载（端点 `[AsParameters]` 绑定，Query 形如 `GetTagPagedListQuery(string? Keyword, PagedAndSortedResultRequest Paging)`），少量筛选字段平铺、字段多时才建继承它的 `GetXxxPagedListRequestDto`；返回 `PagedResultDto<T>`，不自己造分页形状。
- 新实体映射 → `EntityFrameworkCore/EntityConfigurations/`（按聚合域分组文件：Model / Tool / UserTool / Conversation / Memory 五组，每组文件内逐实体一个 `IEntityTypeConfiguration<T>` 配置类；索引一律非唯一——唯一约束与软删共存会误伤重建（例外由用户定：`ConversationMessages (ConversationId, Sequence)` 唯一，见 ADR 0004）；JSON 列的值转换器统一走 `ValueConverters/JsonValueConverter.cs`，序列化选项走 `Domain.Shared/Json/JsonHelper`）。框架只给 `DbContext` 上声明了 `DbSet` 的实体注册默认仓储，新实体记得加 `DbSet`。会话实体里 `ChatRole` 与 `IList<AIContent>` 不能直接映射：前者用值转换存它的字符串值，后者用 JSON 值转换（先例 `ConversationEntityConfigurations`）。
- 聚合内的一级子集合用通用仓储的预加载即可（见下方 DDD 编码约定）；只有先例确认通用仓储不够用时才写自定义仓储：接口 `Domain/Repositories/`，实现 `EntityFrameworkCore/Repositories/`

## DDD 编码约定

以下为现有代码确立的硬性约定，新代码必须遵循：

- **主键**：一律 `long`，且数据库侧不自动生成——所有实体配置 `ValueGeneratedNever()`（ID 由应用侧生成，如雪花/程序赋值），不要改回数据库自增。
- **审计字段**：聚合根继承 `FullAuditedAggregateRoot<long>`；非聚合根实体继承 `FullAuditedEntity<long>` 或实现 `IFullAuditedEntity<long>`。注意：部分实体（`User`、`Role`、`UserRole`）因继承 Identity 基类，审计字段是手动声明的（`CreatedAt/CreatedBy/UpdatedAt/UpdatedBy/IsDeleted`），保持这种写法。
- **多租户**：业务实体一律实现 `IMultiTenant` 并带 `long TenantId` 属性。例外是平台级目录实体：它们全租户共享、不实现 `IMultiTenant`、不参与租户过滤；需要跳租户统计租户实体时用 `IDataFilter.Disable<IMultiTenant>()`（命名空间 `Cike.Data.DataFilters`），不要手写 `TenantId == ...`。当前四个实体均为租户级；模型是模型提供方聚合内的租户级子实体。
- **软删除**：通过 `IsDeleted` 实现（审计基类已含），查询侧依赖框架过滤，不写物理删除。
- **关联表**：多对多关系（`UserRole`、`UserDepartment`、`DepartmentRole`）显式建模为实体，不用 EF 隐式多对多。
- **枚举进 Domain.Shared**：实体属性引用的枚举一律放 `Domain.Shared/Enums/`，如 `PermissionType`、`SubjectType`。
- **聚合根构造走静态工厂**：新聚合根一律 `private set` + 私有无参构造（EF 需要）+ `public static Xxx Create(...)` + 意图方法（`Rename` / `Update` / `Cancel`），不在 Handler 里 `new` 实体或逐字段赋值。
  **实体 / 工厂 / 意图方法内不写任何单字段基础校验**：非空、空白、`Trim`、长度、范围（`> 0`）、枚举合法性，全部只放 FluentValidation（去空白也不写，由 Web 入口统一处理，见下一条）。实体里只允许两类东西：赋值，以及**集合内部的关系不变量**（子项编码互不重复、标签引用去重）——即「同一批里条目之间的关系」这类规则。**「字段 A 与字段 B 是否匹配」不算领域不变量**（如协议专属设置的子类型是否与协议一致），它是对输入的字段校验，只放 FluentValidation，不要在工厂 / 意图方法里再断言一遍（先例 `ModelProviderSettingRules`；2026-11-27 在 `ModelProvider` 里写了一遍被用户打回）。历史代码 `Tool` / `ToolPackageCategory` 工厂里的 `NormalizeXxx` 非空断言是旧写法，不要照抄。跨聚合的唯一性、引用是否存在放 Handler 先查再调工厂。
- **入参去空白由框架做，不手写也不自己实现**：`Cike.AspNetCore.MinimalAPIs` 模块已在 `ConfigureHttpJsonOptions` 里自动注册 `TrimStringJsonConverter`——请求 body 的全部 `string` 属性反序列化时去首尾空白（null 保持 null，纯空白收敛为空串，写出侧原样，查询串不受影响）。Handler、Validator、实体里都不要写 `Trim()`，**也不要再往 `HttpJsonOptions` 里加自己的 Trim 转换器**（做过一次，是重复造轮子）。FluentValidation 的 `Transform` 只作用于校验用的值、不写回属性（12 已移除），DataAnnotations / 模型绑定也没有等价特性。工具域 Handler 里现存的 `Trim()` 是旧写法，不要照抄。查询串绑定的参数（如搜索关键字）不 Trim，空格可能是搜索词的一部分。个别需要保留首尾空白的字段（如密码），在属性上标注自定义 `[JsonConverter]` 退出全局行为。
- **聚合内子实体可以多个并列，都随聚合根整体同步**：Agent 聚合同时有 `Tools`（绑定）与 `ToolConfigurations`（参数配置）两个一级子集合，各有自己的 `SyncXxx` 意图方法；配置校验里「工具必须在本次提交的绑定集内」这类跨两个子集合的规则放 Handler，不在聚合里查另一个集合的状态。先例 `AgentCommandHandler.ValidateAsync`。
- **「必填参数是否有值」不在管理端校验**：允许先建 Agent 稍后配，前端行内标红 + 确认框放行，运行时按工具**当前**参数定义解析，缺值不挂载并提示；工具改了参数定义不做同步逻辑。
- **Handler 的数据校验收敛为一个 `ValidateAsync`**：唯一性、引用存在等跨聚合校验写成一个私有 `ValidateAsync(...)`，创建 / 更新共用（`excludeId` 传 null 或自身 Id），不要拆成 `EnsureXxxAsync` 一串。同一张表上的多个判断合并为一次查询：`GetQueryable().Where(条件1 || 条件2).Select(x => new { 命中标志 })` 后用 `ToListAsync<TSelector>` 取回（标志写成 SQL 里的比较以沿用列的排序规则，不要拉回整行在内存里比）；不同表的再各查一次。先例：模型目录用例（已随 ADR 0007 删除）曾用这种写法；现存先例 `ModelProviderCommandHandler.ValidateAsync`（名称唯一与标签存在分属两张表，各查一次）。
- **聚合边界按不变量划分，不按归属感划分**：两个实体之间没有必须事务一致的不变量，却一方有全局 Id、独立用例 / DTO / 接口、被直接指认，它就该是独立的聚合根（按 Id 引用被引用方，对方身上不保留它的集合导航），接口也随之独立（自己的端点类、顶层资源、单条详情）。真正的子实体写法：继承 `FullAuditedEntity<long>`（非聚合根），意图方法 `internal`（只有聚合根能改它）；工厂 `public`，由 Handler 构造后交给聚合根的意图方法——**不要为此在聚合根里捏一个输入类型**（如嵌套的 `record struct XxxInput` 参数包，2026-11-27 写过一次被用户打回：它不是领域概念，是应用层形状漏进领域层）；EF 用 `HasMany(集合).WithOne().HasForeignKey(外键).OnDelete(Cascade)`；用例侧把聚合根连同子集合加载（跟踪）后在聚合根上以意图方法同步子项；子项没有自己的用例 / 路由，随聚合根的请求整体提交。删除聚合根或移除子项前先把子集合加载跟踪，子实体才会跟着软删。子项之间的互不重复是聚合内部不变量，在聚合里断言、不查库——**前提是集合已加载**（只 `FindAsync` 聚合根时集合为空，不变量会漏判）。先例 `ModelProvider → ModelEntity`（模型随提供方的新建 / 更新请求整体同步，以名称为键）。反面教材是把 `Tool`（有全局 Id、独立用例与接口）做成 `ToolPackage` 的子实体。
  **一级子集合的加载用通用仓储的预加载**：`WithDetails(x => x.Nav)` 返回带 `Include` 的 `IQueryable`，用 `ToListAsync(query, ct)` 物化（读侧先 `BeginAsNoTracking`；写侧要删子项时保持默认跟踪）。它只能表达一级导航——如果发现需要两级预加载，先回头重新评估聚合边界（多半是把独立聚合误做成了子实体），不要写自定义仓储去两级 `Include`，也不要靠「同一 DbContext 再查一次孙实体、靠 EF 关系修正挂回集合」这种隐式做法。先例 `ModelProviderCommandHandler.FindWithModelsAsync`。
- **列表查询不加载聚合，列表用专门的 `XxxItemDto`**：列表在 Application 里按需做投影查询——`GetQueryable().Where(...).Select(x => new { 需要的列 })` 后 `ToListAsync<TSelector>`，全程 `BeginAsNoTracking`；跨表就分几次查再在内存里关联，不要把聚合连同全部子实体查回来再挑字段。列表行的字段 = 消费方实际读到的（界面要哪些给哪些），不要把带全部子实体的详情 `XxxDetailDto` 当列表行返回。投影（实体或匿名类型）→ 列表 DTO 同样走 `Adapt`，不要手写逐字段映射；派生字段（如参数个数）与跨表回填的字段在 `Adapt` 之后单独赋值，列表行不带实体 Id 以外无法回填的键时，按取回实体的顺序 `Zip` 一一对应。一级预加载只给单个聚合的读取与修改用。先例 `ModelProviderQueryHandler.GetListAsync` / `ToolQueryHandler.GetListAsync`。
- **索引/长度**：实体映射中显式声明字符串 `HasMaxLength` 与 `HasIndex`，外键列（如 `UserId`、`DepartmentId`）单独建索引。
- **循环内禁止逐行查库（N+1）**：`foreach`/`for`/`while` 循环体内不得调用仓储查询。读侧先一次性批量取出（`Contains` 条件或小表全量），再内存关联/分组/回填；写侧循环内只做内存赋值，循环外用一次 `InsertManyAsync`/`UpdateManyAsync`/`DeleteManyAsync` 批量落库。
- **存在性/数量校验用 `GetCountAsync` 下推，禁加载实体比 `Count`**：校验「一批 Id 是否都存在」时，不要 `GetListAsync(pred, "Id asc", ct)` 把匹配实体整行全量拉进内存再比 `found.Count != ids.Count`（白传所有列/所有命中行，只需要一个数字）——改用 `GetCountAsync(pred, ct)` 下推 `SELECT COUNT(*)`（软删/多租户过滤器照常生效）：`if (await repo.GetCountAsync(x => ids.Contains(x.Id), ct) != ids.Count) throw ...`。前提：`ids` 已去重、比对列为主键（无重复行），语义与 `.Count` 等价。`GetCountAsync` 在 `IReadOnlyRepository` 查询面，只读仓储即可调用。
- **Service.Open 端点入参不在方法体内手工组装**：分页参数用 `[AsParameters] PagedAndSortedResultRequest paging` 从查询串直接绑定；少量筛选参数平铺为简单参数（`string? keyword`），筛选字段多时才封装为 DTO 并以 `[AsParameters] XxxRequestDto dto` 接收；两者都原样透传给 Query，禁止把散标量逐个列在方法签名里、再在方法体内手工 `new PagedAndSortedResultRequest { ... }` 组装。
- **分页查询直接透传分页对象**：分页参数用 `PagedAndSortedResultRequest` 对象承载，Handler 直接 `GetPagedListAsync(paging, predicate, ct)`。筛选字段少时 Query 平铺筛选参数、分页对象单独一个参数（`GetTagPagedListQuery(string? Keyword, PagedAndSortedResultRequest Paging)`，先例 `TagQueryHandler`）；筛选字段多时才建继承它的 `GetXxxPagedListRequestDto`（先例 `ToolPackageQueryHandler`）。`Sorting` 是 System.Linq.Dynamic.Core 字符串，由前端传入，支持多字段（`"Name asc, Code desc"`）；不要在 Handler 里另建一个固定排序的请求对象——字段名不合法只会在应用层解析时报错，不会进 SQL。默认顺序由前端传，不烤进后端。先例 `ToolPackageQueryHandler`。
- **详情接口是编辑回填的唯一来源**：按 Id 取详情的端点方法名用约定写法 `GetAsync(long id)`（写成 `GetByIdAsync` 会生成错误路由，2026-11-28 实测 405），Query 名 `GetXxxDetailQuery`，返回 `XxxDetailDto`；前端编辑表单一律调它（见 Frontend/AGENTS.md），后端不得为了让前端「少一次请求」而把详情字段塞回列表行。
- **更新用例 RESTful**：`id` 在路由（端点方法 `long id` 参数 + body DTO，约定路由自动生成 `PUT /Xxx/{id}`），Command 形如 `UpdateXxxCommand(long Id, XxxDto Dto)`，`UpdateXxxDto` 只含可变字段、不含 Id；不可变字段（如 `Tool.Type`）不进 UpdateDto。路由形状（动词、路径、查询串与 id 段的参数绑定、两种 400、404）由 HTTP 级测试宿主 `ServiceOpenTestHost`（起真实主服务入口 + SQLite 内存库）覆盖，先例 `ModelProviderHttpTests`。约定路由覆盖不了的路径才用 `[MinimalApiRoute]` 显式指定（先例 `SkillPackageService.UploadAsync`；带路径参数的子操作如 `ConversationService.SendMessageAsync` 的 `/Conversations/{id}/SendMessage` 也是显式写的——约定对「动词 + 名称」的方法生成的是 `/Conversations/SendMessage/{id}`，2026-12-05 实测）——一个资源大量依赖显式路由，通常说明它不该是子资源（见上方「聚合边界按不变量划分」）。
- **跨表信息的分页列表**：先在聚合自身的仓储上 LINQ 联合 / 过滤并 `ToPagedListAsync(IQueryable<TEntity>)` 分页（`ToPaginationAsync` 扩展物理位于 Cike.Data.EFCore 包，Application 层引用不到），再按页内 Id 一次批量取回别表信息、`Adapt` 后回填，不在循环里查库。
- **测试宿主**：FluentValidation 只在 HTTP 管线跑，校验断言放 `ServiceOpenTestHost`；HTTP 宿主与用例宿主共用进程级的「已注册 Validator 类型」缓存，所以 `CikeOSTestsModule` 也要 `DependsOn(CikeFluentValidationModule)`，否则哪个宿主后初始化会决定 `[AutoValidation]` 是否生效（ProblemDetails 断言随机失败）。主服务在 Development 下没有认证也就没有当前用户，宿主模块用 `DevelopmentCurrentUser` 替换 `ICurrentUser`，按当前用户走的用例才能在 dev 跑。仓储的 `GetAsync(id)` 找不到会抛 `UserFriendlyException`（HTTP 400），要判空用 `FindAsync`。对话运行时在测试里用 `Infrastructure/FakeChatClientFactory.cs` 的假模型（按脚本回复、记录每次请求），先例 `ConversationHttpTests` / `MemoryHttpTests`；后台事件有延迟，断言前轮询等待，不要发完请求立刻查。
- **迁移文件**：只由 `dotnet ef` 生成（见禁止事项）。新增迁移与更新数据库按下方命令操作。

## 常用命令

```bash
# 构建
dotnet build Cike.OS.slnx

# 运行主服务（开发环境，http://cike-os-service-open.dev.localhost:5182）
dotnet run --project src/Cike.OS.Service.Open

# 全量测试（Domain、管理 API 与 SSO；HTTP 集成测试使用隔离 SQLite 内存库）
dotnet test Cike.OS.slnx

# EF Core 迁移（在 Backend 目录执行；设计时从 Development 配置读连接串，先设 ASPNETCORE_ENVIRONMENT=Development，否则报 Unable to create DbContext）
dotnet ef migrations add <Name> \
  --project src/Cike.OS.EntityFrameworkCore \
  --startup-project src/Cike.OS.Service.Open \
  --context CikeOSDbContext \
  --output-dir Migrations

dotnet ef database update \
  --project src/Cike.OS.EntityFrameworkCore \
  --startup-project src/Cike.OS.Service.Open \
  --context CikeOSDbContext
```

## 禁止事项（后端特有）

通用禁止事项（不擅自引入依赖、不扩大范围、不破坏测试、不隐藏问题）见根 `AGENTS.md`，对全部子项目生效。本节只列后端特有：

- **不反编译**：不使用 dnSpy / ILSpy / dotPeek / ildasm 等工具反编译 DLL 或其他二进制文件。遇到不懂的框架/库行为，按顺序处理：① 读源码与官方文档 → ② 网络搜索 → ③ 向用户提问。不允许凭训练记忆猜测框架行为。
- **不手改生成文件**：EF Core 迁移（`*ModelSnapshot.cs`、`*.Designer.cs`）只能由 `dotnet ef` 命令生成；确需手改必须先征得用户同意。
- **不破坏分层**：不得让 Domain 依赖 Application/EFCore，不得在宿主里写业务逻辑，不得绕过 Application 层直接从宿主调用仓储。
