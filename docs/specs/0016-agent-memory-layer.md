# Spec: Agent 记忆层（情景 + 语义两级长期记忆）

> Triage: `ready-for-agent`
> 术语遵循根 `CONTEXT.md`（Agent、会话）；记忆层的三层模型（STM / 工作记忆 / LTM）与两级 LTM 是本 spec 新引入的概念，`CONTEXT.md` 尚无对应词条，落地后补「记忆条目」「情景记忆」「语义记忆」三条。分层、注册、聚合与校验规则见 `Backend/AGENTS.md`。
> 2026-12-02 经业界调研（MAF 官方文档、微软多智能体参考架构、Letta、Mem0、Zep、Anthropic memory tool、OpenAI dreaming、LangChain/LangMem）三轮定稿。本 spec 是实现的唯一标准。

## Problem Statement

用户和 Agent 的每一次会话都是从头开始：换了会话，Agent 不记得这个用户偏好先看例子再看理论、不记得上次被纠正过「部署前先跑测试」、不记得项目上周的决定。`Conversation` 上的摘要只解决单个会话内「被挤出窗口的早期轮次」，跨会话什么都没有。`Cike.OS.Memory` / `Cike.OS.Vector` / `Cike.OS.Vector.Milvus` 三个类库目前是空壳。管理端也没有任何地方能看到「系统记住了什么」，更谈不上改和删。

## Solution

在 `Cike.OS.Memory` 里建立两级长期记忆，挂在 MAF 的上下文提供者上随每轮对话生效：

- **情景记忆**：每轮对话的消息原文向量化后存 Milvus，下一轮调模型前按当前输入做语义检索，把相关的历史消息命中注入上下文。原文随向量记录存一份（`text` 列）作检索副本，命中后直接从向量库取；MySQL 是真相，增删改以 MySQL 为准、向量库跟着同步（与 MAF `ChatHistoryMemoryProvider` 同构，2026-12-03 核对业界后定）。
- **语义记忆**：结构化的「记忆条目」（`MemoryEntry`，租户级聚合根）：关于某个用户 × 某个 Agent 的事实 / 偏好 / 纠正 / 进行中的事项。程序性记忆不另立模块，就是条目的一个类型。
  - **写**：会话的应用层用例在轮次结束后发布一个后台事件，后台用 LLM 从这一段消息里提取「值得长期记住的内容」，与该用户 × Agent 已有条目比对后做增 / 改 / 删，MySQL 与向量索引同步。
  - **读**：每轮调模型前，把该用户 × Agent 下「偏好 / 纠正」类条目作为常驻块注入（有条数与字符上限），再按当前输入检索语义记忆补 top-k。
- **管理**：记忆条目有完整的增删改查接口，管理者能看、改、删；手动添加的条目不绑定用户，对该 Agent 下所有用户生效。

向量存储与 embedding 分别在 `Cike.OS.Vector`（抽象 + 内存实现 + 智谱 embedding 默认实现）与 `Cike.OS.Vector.Milvus`（Milvus 实现）落地；不用 MAF 自带的 `ChatHistoryMemoryProvider`（绑死 `Microsoft.Extensions.VectorData`，而 Milvus 的官方 connector 状态是 Planned），改为继承 MAF `ChatHistoryProvider` 基类自写一个提供者。

## User Stories

### 对话用户

1. 作为对话用户，我上一轮告诉 Agent「我喜欢先看例子」，下一轮哪怕换了会话，Agent 的回答先给例子再讲理论，以便不用重复自己的偏好。
2. 作为对话用户，我在某个会话里纠正 Agent「以后部署前先跑测试」，之后的会话里 Agent 遵守这条纠正，以便它从我的反馈里学习。
3. 作为对话用户，我在新会话里提到「上次那个方案」，Agent 能检索到之前会话里相关的消息并接上，以便跨会话连续。
4. 作为对话用户，我随口聊的寒暄、能从系统设置推导出来的东西、一次性的任务细节不会被记住，以便记忆不被噪音淹没。
5. 作为对话用户，我说过「我以前喜欢 X，现在不喜欢了」，之后 Agent 按新的来，旧的条目被更新而不是并存，以便记忆不过期失效。
6. 作为对话用户，我说的某件事要到下一轮甚至下次会话才「被记住」（提取在后台跑，不阻塞我的对话），我接受这个延迟，以便对话不被拖慢。

### 管理者

7. 作为管理者，我在管理端能看到全部记忆条目的分页列表，每行有内容、类型、所属 Agent、用户、创建时间、更新时间，以便知道系统记住了什么。
8. 作为管理者，我按关键字、类型、Agent、用户筛选列表，以便定位某个 Agent 或某个用户的记忆。
9. 作为管理者，我能手动添加一条记忆条目（内容、类型、Agent，不选用户），它对该 Agent 下所有用户生效，以便把 Agent 该知道的事直接写进去。
10. 作为管理者，我能编辑一条记忆条目的内容与类型，所属 Agent 不可改，以便修正提取得不对的条目。
11. 作为管理者，我能删除一条记忆条目，它的向量索引同步消失、不再被召回，以便清掉不该记的东西。
12. 作为管理者，我删除一个 Agent 时它名下的记忆条目与向量索引一并删除，以便不留悬空数据。
13. 作为管理者，我提交了不存在的 Agent 的记忆条目，后端拒绝并提示，什么都不保存。
14. 作为管理者，我提交空内容或超长内容，后端 400 并指出字段，以便知道哪里填错了。

### 后端 / 基础设施

15. 作为后端开发者，我有 `IVectorStore` 抽象（建集合 / upsert / 余弦检索 / 按 Id 删除 / 按过滤删除 / 删集合）与进程内实现，以便测试与未配 Milvus 的环境可用、换向量库不改上层。
16. 作为后端开发者，我有 Milvus 的 `IVectorStore` 实现，宿主配置 `Milvus:Endpoint` 为空时自动落到进程内实现，以便 dev 不起 Milvus 也能跑。
17. 作为后端开发者，embedding 不另造抽象，沿用 `IEmbeddingGenerator<string, Embedding<float>>`，默认实现智谱 `embedding-3`，靠标记接口自动注册、配置绑定在 `Cike.OS.Vector` 自己的模块里，以便宿主零手写注册、换实现只换注册。
18. 作为后端开发者，`Cike.OS.Memory` 只依赖 `Cike.OS.Vector` 与 `Domain.Shared`，不引用 Domain / EF，以便记忆机制可以在别处复用且不破坏分层。
19. 作为后端开发者，记忆的作用域是 Tenant → User → Agent → Conversation 四级，写入按会话打标、检索放宽到用户 × Agent，以便跨会话召回而不跨用户串台。
20. 作为后端开发者，提取走框架后台事件（继承 `BackgroundEvent`），不在请求线程里调 LLM，以便对话不被拖慢。
21. 作为后端开发者，提取结果与已有条目做增 / 改 / 删比对，冲突在写侧解决，以便记忆保持最新。
22. 作为后端开发者，提取用的模型由事件携带（会话当时用的模型），运行时只暴露「按模型 Id 建 `IChatClient`」一个接缝，以便提取与对话用同一个模型、不在记忆层重复装配。
23. 作为后端开发者，记忆条目的用例、端点、DTO 遵循现有规范（一聚合一目录、DTO 命名按 spec 0011、更新 id 在路由、`ValidateAsync` 单私有方法），以便代码风格一致。
24. 作为后端开发者，记忆条目的实体 / 工厂 / 意图方法内不写任何校验，非空 / 长度 / 枚举合法性全在 FluentValidation，Agent 是否存在在 Handler，以便校验落在正确的层。
25. 作为后端开发者，常驻块有条数与字符上限、情景检索有 top-k 上限，都是配置项，以便按模型窗口调。
26. 作为测试者，我在用例级、HTTP 级、EF 冒烟三个现有接缝上验证记忆条目的全部行为，不新增接缝。
27. 作为测试者，我用内存向量实现 + 假 embedding 验证检索与索引同步，不碰真 Milvus / 智谱。
28. 作为未来的实现 agent，我拿到本 spec 即可独立完成后端全部实现，不必再做架构裁决。

## Implementation Decisions

### 分层与类库职责

- `Cike.OS.Vector`：向量存储抽象（`IVectorStore` / `VectorRecord` / `VectorSearchHit` / `VectorFilter`）+ `InMemoryVectorStore` + 智谱 embedding 实现（`ZhipuEmbeddingGenerator` / `ZhipuEmbeddingOptions`）。它引用 `Microsoft.Extensions.AI.Abstractions`、`Microsoft.Extensions.AI.OpenAI`、`Microsoft.Extensions.Options.ConfigurationExtensions`。
- `Cike.OS.Vector.Milvus`：`MilvusVectorStore`（`Milvus.Client`）+ `MilvusVectorOptions`；在 `CikeOSVectorMilvusModule` 里按 `Milvus:Endpoint` 是否为空选择注册 Milvus 实现或进程内实现——**不进宿主模块**。
- `Cike.OS.Memory`：记忆机制——作用域、情景存储、语义向量索引、提取协议与 LLM 实现。依赖 `Cike.OS.Vector` 与 `Cike.OS.Domain.Shared`（只用到枚举 `MemoryType`），引用 `Microsoft.Extensions.AI.Abstractions`。不引用 Domain / EF。
- `Cike.OS.Runtime`：只放一个 MAF `ChatHistoryProvider` 子类 `AgentMemoryContextProvider`，负责每轮注入与情景写入；另暴露「按模型 Id 建 `IChatClient`」的工厂接缝（会话运行时重构会复用同一个接缝；若重构给出不同名字，以其为准）。
- `Cike.OS.Application` / `Contracts` / `EntityFrameworkCore` / `Service.Open`：记忆条目聚合的用例、DTO、映射、端点，以及提取事件的定义与消费。

### 向量存储（`Cike.OS.Vector`）

- `IVectorStore`：`EnsureCollectionAsync(name, dimension, ct)`（幂等建集合）、`UpsertAsync(name, records, ct)`、`SearchAsync(name, vector, topK, filter, ct)`、`DeleteAsync(name, ids, ct)`、`DeleteAsync(name, filter, ct)`、`DeleteCollectionAsync(name, ct)`。相似度固定 COSINE。
- `VectorRecord`：`Id`（string）、`Vector`（`ReadOnlyMemory<float>`）、`Metadata`（`Dictionary<string, string>`），其中 `text` 是原文的检索副本，命中后直接取，不回 MySQL；真相仍在 MySQL，向量库只跟着同步。
- `VectorFilter`：等值条件字典（字段 → 允许值集合）+ 可选一个数值字段的「≤ 值」条件。
- `VectorSearchHit`：`Id`、`Score`、`Metadata`。
- `InMemoryVectorStore`：进程内逐条余弦；与 Milvus 实现行为一致（同一接口契约），用于测试与未配 Milvus 的环境。
- `MilvusVectorStore`：集合开启动态字段，元数据以动态键存取，过滤条件翻译为 `==` / `in` / `<=` 表达式；向量索引 AUTOINDEX + COSINE。实施时用冒烟验证动态字段过滤在 `Milvus.Client` 3.0.1 上的写法。
- 智谱 embedding：`ZhipuEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>, ISingletonDependency`，构造注入 `IOptions<ZhipuEmbeddingOptions>`；`ZhipuEmbeddingOptions { ApiKey, BaseAddress = "https://open.bigmodel.cn/api/paas/v4", Model = "embedding-3", Dimensions = 2048 }`，在 `CikeOSVectorModule` 以 `Configure<ZhipuEmbeddingOptions>(config.GetSection("Zhipu"))` 绑定。内部用 `OpenAIClient` 指向智谱地址、Bearer 鉴权，调用 `embedding` 接口时带 `dimensions`；单次请求最多 64 条文本，超出分批。集合维度一律取 `Dimensions`。
- dev 环境也需要真实 `Zhipu:ApiKey`；不做假实现回落。测试宿主用 `Replace` 换固定向量的假实现（先例 `DevelopmentCurrentUser`）。

### 作用域与记忆机制（`Cike.OS.Memory`）

- `MemoryScope`：值对象 `{ TenantId, UserId?（空 = 该 Agent 下全体用户共享）, AgentId, ConversationId? }`。向量记录的元数据字段名固定为 `tenant_id` / `user_id`（空写 0）/ `agent_id` / `conversation_id` / `message_id` / `sequence`。
- `MemoryOptions`（绑定节 `Memory`，在 `CikeOSMemoryModule`）：`EpisodicCollectionName = "conversation_message_vectors"`、`SemanticCollectionName = "memory_entry_vectors"`、`RecallTopK = 5`（情景检索每轮最多注入条数）、`ResidentMaxCount = 20`、`ResidentMaxChars = 4000`（常驻块上限：先按类型取「偏好 / 纠正」类，再按更新时间倒序截到任一上限为止）。
- 情景记忆 `IEpisodicMemoryStore`（实现 `VectorEpisodicMemoryStore`，基于 `IVectorStore` + `IEmbeddingGenerator`）：`AppendAsync(scope, messages)`（每条消息一条记录，Id = 消息 Id）、`SearchAsync(scope, queryText, topK)` → 命中的消息 Id 与分数、`DeleteByConversationAsync(tenantId, conversationId)`。检索作用域 = 写入作用域去掉 `ConversationId`（按用户 × Agent 跨会话召回；用户为空时只按 Agent）。
- 语义向量索引 `IMemoryVectorIndex`（实现 `VectorMemoryVectorIndex`）：`UpsertAsync(id, content, tenantId, userId?, agentId)`、`DeleteAsync(id)`、`DeleteByAgentAsync(tenantId, agentId)`、`SearchAsync(tenantId, userId?, agentId, queryText, topK)` → 命中的条目 Id。
- 提取协议 `IMemoryExtractor.ExtractAsync(IChatClient, MemoryScope, newMessages, existing)`：输入本轮区间的 `ChatMessage` 列表与该用户 × Agent 下已有条目（`MemorySnapshot { Id, Type, Content }`），输出 `List<MemoryChange>`；`MemoryChange { Operation, Content, Type, ExistingId }`，`MemoryChangeOperation { Add, Update, Delete, None }`（None 不输出）。
- `LlmMemoryExtractor`：结构化输出（JSON），提示词要点：只提取值得跨会话记住的事实（Fact）、用户的纠正与确认的做法（Feedback）、用户的角色与偏好（User）、进行中的工作与决策（Project）；跳过寒暄、能从系统设置推导的、一次性的任务细节；新信息与已有条目矛盾时输出 Update（覆盖旧条目）或 Delete（旧条目已失效），不并存。

### 领域（`Cike.OS.Domain` / `Domain.Shared`）

- `MemoryType` 枚举（`Domain.Shared/Enums`）：`Fact = 1`、`Feedback = 2`、`User = 3`、`Project = 4`，判别值只增不改。
- `MemoryEntry : FullAuditedAggregateRoot<long>, IMultiTenant`：`TenantId`、`UserId`（`long?`）、`AgentId`、`Type`、`Content`、`SourceConversationId`（`long?`，提取产生的条目记录来源会话，手填为空）。`private set` + 私有无参构造；`public static Create(userId?, agentId, type, content, sourceConversationId)`；意图方法 `Rewrite(type, content)`。工厂与方法内不写任何校验，聚合内没有子集合、没有集合不变量。

### 用例（`Cike.OS.Application`，目录 `Memories/`）

- 命令：`CreateMemoryEntryCommand(CreateMemoryEntryDto)`、`UpdateMemoryEntryCommand(long Id, UpdateMemoryEntryDto)`、`DeleteMemoryEntryCommand(long Id)`。
- 查询：`GetMemoryEntryPagedListQuery(GetMemoryEntryPagedListRequestDto)` → `PagedResultDto<MemoryEntryItemDto>`；`GetMemoryEntryDetailQuery(long Id)` → `MemoryEntryDetailDto`。
- `MemoryCommandHandler`：
  - 创建 / 更新共用一个私有 `ValidateAsync(agentId)`：`GetCountAsync(x => x.Id == agentId) != 1` 抛「Agent 不存在」。更新 / 删除先按 Id 取条目，取不到抛「记忆条目不存在」（→ 404 语义由 HTTP 层映射，沿现有写法）。
  - 写库后同步语义向量索引：创建 / 更新 `UpsertAsync`，删除 `DeleteAsync`。索引同步失败直接抛出让用例失败（MySQL 与向量库要一致；不做补偿）。
- `MemoryQueryHandler`：分页列表走通用仓储 `GetPagedListAsync(paging, predicate, ct)`（筛选：关键字模糊匹配 `Content`、`Type`、`AgentId`、`UserId`），`Adapt` 成列表行后按页内 AgentId 一次批量取名称回填 `AgentName`；详情连同投影后 `Adapt`。
- 删除 Agent 连带：`AgentCommandHandler.DeleteAsync` 在删 Agent 后，按 `AgentId` 批量删记忆条目（`DeleteManyAsync`）并调 `IMemoryVectorIndex.DeleteByAgentAsync`。
- 提取事件 `ExtractMemoriesEvent : BackgroundEvent`（`Memories/Extraction/`）：携带 `TenantId`、`UserId`、`AgentId`、`ConversationId`、`FromSequence`、`ToSequence`（消息序号区间，含两端）、`ModelId`（该会话当时用的模型）。**发布点在会话运行时的应用层用例**（随会话重构接入；Runtime 不引用 Application，不能反向发布），发布方负责游标推进、不重复发同一区间。
- `ExtractMemoriesEventHandler`（`[LocalEventHandler]`，后台消费、无事务）：
  1. 后台 Scope 里没有租户 / 用户上下文——先用事件里的 `TenantId` 显式切换租户（框架切换方式以 `auth.md` 为准，实施时核对），否则 `IMultiTenant` 自动填值与过滤都会错。
  2. 按 `ConversationId` + 序号区间一次取回消息，转成 `ChatMessage` 列表（用户 / 助手角色，工具事件不进）。
  3. 取该用户 × Agent 下全部已有条目（`UserId` 与事件一致，含空用户的共享条目）转 `MemorySnapshot`。
  4. `IMemoryExtractor.ExtractAsync(chatClient, scope, messages, existing)`，`chatClient` 由运行时的「按模型 Id 建 `IChatClient`」接缝提供。
  5. 按变更逐条落库并同步索引：Add → `Create` + 插入 + `UpsertAsync`（`SourceConversationId` = 事件会话）；Update → `Rewrite` + 更新 + `UpsertAsync`；Delete → 删除 + `DeleteAsync`。LLM 输出里 `ExistingId` 对不上已有条目的变更直接跳过并记日志。
  6. 整个处理无事务（后台事件语义），异常只记日志。

### DTO（`Cike.OS.Application.Contracts`，目录 `Memories/Dtos/`）

- `MemoryEntryItemDto : AuditedEntityDto<long>`：`Content`、`Type`、`AgentId`、`AgentName`、`UserId`、`SourceConversationId`。
- `MemoryEntryDetailDto : AuditedEntityDto<long>`：与列表行字段相同（编辑回填唯一来源）。
- `CreateMemoryEntryDto`（平铺）：`AgentId`、`Type`、`Content`。
- `UpdateMemoryEntryDto`（平铺）：`Type`、`Content`（`AgentId`、`UserId` 不可变，不进）。
- `GetMemoryEntryPagedListRequestDto : PagedAndSortedResultRequest`：`Keyword?`、`Type?`、`AgentId?`、`UserId?`。

### Validator（FluentValidation）

- `CreateMemoryEntryDtoValidator`：`AgentId > 0`；`Type` 是 `MemoryType` 定义值；`Content` 非空、最大 2000 字符。
- `UpdateMemoryEntryDtoValidator`：`Type` 合法；`Content` 非空、最大 2000 字符。
- `AgentId` 是否存在不在 Validator（查库的在 Handler）。

### 端点（`Cike.OS.Service.Open`）

- `MemoryEntryService : MinimalApiServiceBase`，约定路由（框架 EF 复数服务 → `/api/v1/MemoryEntries`）：`GetPagedListAsync([AsParameters] GetMemoryEntryPagedListRequestDto)`、`GetAsync(long id)`、`CreateAsync(CreateMemoryEntryDto)`、`UpdateAsync(long id, UpdateMemoryEntryDto)`、`DeleteAsync(long id)`。类级 `[AutoValidation]` 沿同目录先例不标。
- `appsettings.json`：新增 `Zhipu`（`ApiKey` / `Model` / `Dimensions`）与 `Memory` 两节；`Milvus` 节沿 AGENTS.md。`CikeOSServiceOpenModule` 不改。

### EF 与数据

- `MemoryEntityConfigurations.cs` 内 `MemoryEntryConfiguration`：表 `MemoryEntries`；`Content` `HasMaxLength(2000)`；索引 `TenantId`、`UserId`、`AgentId`、`Type`、`(AgentId, UserId)` 组合——全部**非唯一**（ADR 0001）；`ValueGeneratedNever()`。
- `CikeOSDbContext` 加 `DbSet<MemoryEntry>`；新增一个 EF 迁移（`dotnet ef` 生成，不手改）。

### 上下文提供者（`Cike.OS.Runtime`）

- `AgentMemoryContextProvider : ChatHistoryProvider`：构造注入 `IEpisodicMemoryStore`、`IMemoryVectorIndex`、`IEmbeddingGenerator`、记忆条目只读仓储与 `IOptions<MemoryOptions>`；提供者按 Agent / 会话 / 用户建 `MemoryScope`（作用域键由运行时装配时传入，装配形状随会话重构定）。
  - 调模型前：取该用户 × Agent 下「偏好 / 纠正」类条目作为常驻块，再对当前用户输入做情景检索与语义检索（各 top-k），全部以 **system 角色** 注入（以免被压缩截断）；常驻块排在前面作为稳定前缀以命中提示缓存。
  - 调模型后：把本轮的请求 / 响应消息写入情景记忆（`AppendAsync`）。不在这里触发提取（提取由应用层用例发事件）。

### 文档同步

- `Backend/AGENTS.md`：类库职责表补 `Cike.OS.Memory`；向量抽象形状与智谱 embedding 条目改写；实体映射分组补 `Memory`；「后台事件里的租户上下文」规则。
- `CONTEXT.md`：补「记忆条目」「情景记忆」「语义记忆」词条。
- `docs/adr/`：建议新增「Agent 记忆层：两级 LTM，程序性记忆作为语义记忆子类」记录本轮裁决（等用户指令再落）。

## Testing Decisions

- **测试接缝**（全部沿用现有五个，不新增）：
  - 后端业务规则：发布 Command / Query（用例级 SQLite 宿主）。先例 `AgentTests`、`TagTests`。
  - 后端校验：FluentValidation `TestValidate`。先例 `CreateTagDtoValidatorTests`。
  - HTTP 形状：`ServiceOpenTestHost`。先例 `TagHttpTests` 风格、`DtoShapeHttpTests`。
  - EF 行为：`EntityConfigurationSmokeTests`。
  - 纯逻辑单元测试（无宿主）。先例 `JsonHelperTests`。
- **测试基础设施**：用例级宿主与 HTTP 宿主的测试模块注册 `InMemoryVectorStore` 为 `IVectorStore`，并用 `Replace` 把 `IEmbeddingGenerator` 换成固定向量的 `FakeEmbeddingGenerator`（可指定维度与「相似输入给相近向量」的确定性映射）。不碰真 Milvus / 智谱。
- **好的测试**：只断言可观察行为——保存后详情读出来是什么、索引里能不能检索到（通过 `IMemoryVectorIndex.SearchAsync` / `IEpisodicMemoryStore.SearchAsync` 回查）、什么被拒绝、HTTP 状态码与响应体形状；不断言私有方法、不依赖 SQL、不断言 Milvus 内部结构。
- **用例清单**：
  - `MemoryEntryTests`：创建（Agent 存在）→ 详情回显、索引可检索到该条；创建（Agent 不存在）→ 拒绝不保存、索引为空；更新内容 / 类型 → 回显新值、索引按新内容命中；更新不存在的 Id → 拒绝；删除 → 详情取不到、索引检索不到；分页按关键字 / 类型 / AgentId / UserId 各自筛选正确、`AgentName` 回填；`UserId` 为空的条目在按用户筛选时不出现、按 Agent 筛选时出现。
  - `AgentTests` 扩展：删 Agent 后其名下记忆条目全部消失、索引检索不到。
  - `MemoryEntryDtoValidatorTests`：`AgentId = 0` 拒；`Type` 非法拒；`Content` 空 / 纯空白拒；`Content` 2001 字符拒；边界 2000 放行；更新 Validator 同口径。
  - `MemoryEntryHttpTests`：`GET /MemoryEntries/PagedList` 200 形状；`GET /MemoryEntries/{id}` 200 / 404；`POST` 200 返回 Id（long 序列化为字符串）；校验失败 400 ProblemDetails；业务拒绝 400 文本；`PUT /MemoryEntries/{id}` 与 `DELETE /MemoryEntries/{id}`。
  - `EntityConfigurationSmokeTests`：保存后雪花 Id、租户、`UserId` 可空列、`Type` 枚举数值列；按 `(AgentId, UserId)` 查询；软删后查询过滤。
  - `InMemoryVectorStoreTests`：余弦排序正确；等值过滤与数值 ≤ 过滤；按 Id 删与按过滤删；幂等建集合。
  - `LlmMemoryExtractorTests`：假 `IChatClient` 返回预置 JSON → 解析为正确的变更列表；含非法项时跳过；输出 `None` 时不产生条目。
  - `MemoryExtractionTests`：直接调用 Handler 的处理方法（后台事件走 Channel，不等待消费）：预置已有条目 + 区间消息 + 假提取器输出 Add / Update / Delete 各一条 → 库与索引按预期变化；`ExistingId` 对不上时跳过；空区间不调提取器；租户上下文切换正确（条目落在事件指定的租户下）。
  - `AgentMemoryContextProvider`：若 MAF 的调用上下文可在测试里手工构造，则用假 `IChatClient` 验证「注入了常驻块与检索块（system 角色）、调模型后情景存储里有本轮消息」；若无法构造，该类推迟到会话运行时 spec 覆盖，本 spec 不为其造重型接缝。
- **验收链**：`dotnet build` 0 新增警告、`dotnet test` 全绿；抓 swagger 核对 `MemoryEntries` 五条路由与 DTO 形状；迁移应用到 dev MySQL；dev 配上智谱 Key 后起主服务，用 swagger 手动创建一条记忆条目并能在列表 / 详情取回；浏览器走查属记忆管理页 spec，不在本链。

## Out of Scope

- **记忆管理页（前端）**：侧栏「记忆」菜单、分页表格、添加 / 编辑对话框、删除确认、Agent 卡片「记忆」入口——布局尚未定稿，另起 spec；本 spec 只交付后端接口（`pnpm gen:api` 在页面 spec 时再跑）。
- **会话运行时的接线**：把 `AgentMemoryContextProvider` 挂到 Agent 装配上、每轮结束后发布 `ExtractMemoriesEvent`——随会话运行时重构落地（本 spec 只提供类、事件与消费）。
- 自动改写 `Agent.Instructions`（LangMem 式 prompt optimizer）、从成功 / 失败轨迹提炼洞见（ExpeL / Reflexion）、自动生成技能草稿（Voyager 式）。
- 时序知识图谱（Zep / Graphiti 路线）；文件式记忆（Anthropic memory tool 路线）；MAF 自带 `ChatHistoryMemoryProvider`。
- 自建 embedding 抽象；embedding 由运行时按模型 Id 装配；换 embedding 模型的管理界面。
- 记忆的衰减 / 强化评分、定期整理（consolidation）任务——第一版只靠提取时的增 / 改 / 删保持最新。
- 用户维度的记忆隔离视图（用户本人看自己的记忆）——等用户体系引入。
- 权限体系。

## Further Notes

- **发布通道**：issue tracker 与 triage 标签词表仍未配置（`docs/agents/` 不存在、本机无 gh CLI），本 spec 沿前例以仓库内 markdown 落盘并标注 `ready-for-agent`。
- **设计来源与依据**：三层模型（STM / 工作记忆 / LTM）与 LTM 三亚型取自微软 multi-agent-reference-architecture 与 LangChain 文档；「程序性记忆 = 从纠正中学习的规则」取自 Claude Code auto memory（`feedback` / `user` / `project` 类型）；「写侧后台整理、读侧少量常驻 + 按需检索」取自 Letta sleep-time 与 OpenAI dreaming；`MemoryScope` 存储作用域与检索作用域分离取自 MAF `ChatHistoryMemoryProvider` 的 `storageScope` / `searchScope`。
- **被否决的方案与理由**：MAF `ChatHistoryMemoryProvider`——绑死 `Microsoft.Extensions.VectorData.VectorStore`，官方 connector 列表里 Milvus 为 Planned，自实现整套 VectorData 接口不划算；时序知识图谱——成本高且小规模基准上几乎无增益（Zep 论文 DMR 94.8% vs 全量上下文 94.4%）；文件式记忆——需要工具协议适配。
- **常量出处**：`RecallTopK = 5`、`ResidentMaxCount = 20`、`ResidentMaxChars = 4000` 是本 spec 的初始值（参照 Claude Code 常驻记忆 200 行 / 25KB 的「少而常驻」原则折算），全部配置项，上线后按模型窗口调。`Content` 最大 2000 字符**未与用户逐条确认**，实施前如有异议在此处改。
- **后台事件的租户上下文**是本 spec 最大的实施风险：`IMultiTenant` 的自动填值 / 过滤依赖 `ICurrentTenant`（AsyncLocal），后台 Scope 不继承。实施时先读框架 `auth.md` 确认切换方式并写一个用例锁住（`MemoryExtractionTests` 的租户用例）。
- **Runtime 接缝的命名**：「按模型 Id 建 `IChatClient`」的接口是会话运行时重构同样需要的能力，本 spec 只要求存在；若重构给出不同名字，以其为准并回头改提取 Handler。
- **`AgentName` 回填**：记忆条目列表跨表回填 Agent 名称，沿「Adapt 之后单独赋值、页内 Id 一次批量取回」的既定写法；用户名称暂不回填（无用户列表接口），列表给 `UserId`。
- **环境事实**：后端须以 `https` launch profile 启动；运行中的主服务会锁输出 DLL，编译前先停；用户常自己开着 Vite，不要动。

## 实施结果（2026-12-02，未提交待 review）

- **后端**：`Cike.OS.Vector`（`IVectorStore` / `VectorRecord` / `VectorSearchHit` / `VectorFilter` / `InMemoryVectorStore` / `ZhipuEmbeddingOptions` / `ZhipuEmbeddingGenerator`，`CikeOSVectorModule` 绑定智谱配置）、`Cike.OS.Vector.Milvus`（`MilvusVectorOptions` / `MilvusVectorStore`，模块按 `Milvus:Endpoint` 空落内存实现）、`Cike.OS.Memory`（作用域 / 选项 / 情景存储 / 语义索引 / 提取协议与 LLM 实现 / 常驻块读侧接口）、`MemoryType` + `MemoryEntry`、`Application/Memories/`（命令 / 查询 / Validator / `MemoryCommandHandler` / `MemoryQueryHandler` / `MemoryEntryStore` / `Extraction/` 后台事件与 Handler）、`MemoryEntryService` 五条约定路由（`/api/v1/MemoryEntries`）、EF 配置 + 迁移 `20261202091731_MemoryEntry`（已应用到 dev MySQL）、`Runtime`：`AgentMemoryContextProvider` + `IChatClientFactory`、`appsettings` 的 `Zhipu` / `Memory` 节、删 Agent 连带清记忆条目与索引。
- **测试**：`dotnet test` 269/269（新增 38：`MemoryEntryTests` 11、`MemoryEntryDtoValidatorTests` 6、`MemoryEntryHttpTests` 4、`InMemoryVectorStoreTests` 7、`LlmMemoryExtractorTests` 6、`MemoryExtractionTests` 3，含 Theory 展开）；测试宿主与 HTTP 宿主注册 `InMemoryVectorStore` + `FakeEmbeddingGenerator` + `FakeChatClientFactory`。`dotnet build` 0 新增警告；主服务以 Development 启动（DI 校验通过）并抓到 swagger 的 `MemoryEntryService` 标签与 DTO。
- **与 spec 的偏离**：
  1. **原文随向量记录存一份**（`text` 列 / 元数据 `text`）：初稿写「原文不入向量库」，实现时因情景记忆的写入方是运行时的上下文提供者（没有关系库里的消息 Id）改成了存一份；2026-12-03 核对业界（MAF `ChatHistoryMemoryProvider`、Mem0、Letta、Zep、LlamaIndex 都是原文随向量存，命中直接取），用户裁决维持，第 15 / 75 行已同步，不再算偏离。
  2. **提供者基类是 MAF `AIContextProvider`**（`ProvideAIContextAsync` / `StoreAIContextAsync`，官方文档写法），不是 spec 说的 `ChatHistoryProvider`；`StateKey` 在 1.28.0 不是 virtual，无状态所以没有覆盖。
  3. **`IChatClientFactory.CreateAsync(modelProviderId, modelName)`**（不是 `ModelId`）：会话消息上记录的就是提供方 Id + 模型名。**Handler 以可选依赖（`= null`）消费它**：会话运行时重构落地前没有实现，不这样写宿主的 DI 校验会在启动时直接失败；没有实现时记警告后跳过提取。
  4. **新增 `IMemoryEntryStore`**（Memory 类库接口，Application 的 `MemoryEntryStore` 实现）：运行时提供者取常驻块需要查关系库，运行时不能碰仓储。
  5. **Milvus 集合固定形状**：id（VarChar 主键）/ vector / text + 六个 Int64 标量列，只有这几个键能过滤；元数据里其它键不入库（Milvus.Client V1 API 以 GitHub 源码核对）。
  6. **`EpisodicMessage` / `EpisodicHit` 的 Id 是字符串**（运行时用随机 Id），不是消息主键 long。
  7. **`IEmbeddingGenerator` 10.11 没有 `Dimensions` 属性**：集合维度以生成器实际输出的向量长度为准（先算一条向量再建集合）。
  8. **模块依赖**：`CikeOSApplicationModule` 加 `DependsOn(CikeOSMemoryModule)`（否则 Memory 类库的类型不被扫描注册）；`CikeOSServiceOpenModule` **不加载** Milvus 模块（dev / 测试用进程内向量库，要用 Milvus 时宿主模块 `DependsOn(CikeOSVectorMilvusModule)` 即可）。
   - 2026-12-03 更正：第一版在 `CikeOSVectorMilvusModule` / 测试模块里手写了 `TryAddSingleton<IVectorStore, ...>`、`Replace`、`AddSingleton` 选实现与注册假实现，违反框架「标记接口自动注册、不手写 services.AddXxx」规则。已改为：两个实现都标 `ISingletonDependency`（后注册者胜出），假实现标 `ISingletonDependency` + `[Dependency(ReplaceServices = true)]`，模块里只留 `Configure<Options>`。
  9. **`[AutoValidation]` 标了**（spec 写不标）：同目录其它端点类都标了，不标 FluentValidation 不跑。
  10. **EF 冒烟断言放在 `MemoryEntryTests`**：spec 提到的 `EntityConfigurationSmokeTests` 文件已随会话运行时代码删除，仓库里没有。
  11. **提取落库改为批量**（CodeReview 应修）：循环内只分 adds / updates / deletes，循环外 `InsertManyAsync` / `UpdateManyAsync` / `DeleteManyAsync`，索引侧 `IMemoryVectorIndex` 加 `UpsertManyAsync` / `DeleteManyAsync` 一次 embedding 调用；共享条目被改写时索引作用域用条目自己的 UserId（否则 user_id 会被改成本次会话用户）；`IChatClientFactory` 判空提前到查库之前。
  12. **情景记忆写入只取本轮外部输入**（CodeReview 应修）：`InvokedContext.RequestMessages` 是完整请求列表（含历史轮次），不筛会每轮重复写整段历史（O(N²)）；请求侧按 `AgentRequestMessageSourceType.External` 过滤，响应侧不变。
  13. **Milvus 建集合失败的任务从缓存移除**（CodeReview 应修）：否则 Milvus 短暂不可达后永远拿到那个失败任务直到进程重启。
  14. **模型输出的内容超 `MemoryOptions.MaxContentLength`（2000，与列长一致）直接跳过**（CodeReview 可选）：一条超长会让整批提取落库失败。
- **CodeReview**：无必须修项；应修 4 条、可选 2 条全部已按上面处理。
- **文档**：`Backend/AGENTS.md`（类库职责、向量抽象形状、智谱 embedding 归属与注册方式、记忆类库、后台事件租户上下文规则、实体映射分组）、`CONTEXT.md`（记忆作用域 / 记忆条目 / 情景记忆 / 语义记忆四条词条）。
