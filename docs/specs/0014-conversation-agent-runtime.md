# Spec: 会话——基于 Agent 的对话运行时

> Triage: `ready-for-agent`
> 术语遵循根 `CONTEXT.md`（会话、轮次、轮次消息、轮次状态、会话摘要、历史检索、会话文件、Agent、Agent 工具、用户工具配置）；Agent 不绑模型、工具绑定单表见 ADR 0008；上下文窗口唯一所有者是自定义 ChatHistoryProvider 见 ADR 0009；值对象直接作 API 契约见 ADR 0003；聚合边界、校验三层划分、DTO 命名、分页透传见 `Backend/AGENTS.md`。
> 2026-11-29 经设计访谈八轮定稿。仓库现状：后端零运行时（全仓无 `IChatClient` / `ChatClientAgent` / `ChatHistoryProvider` 使用，Application 只引 `Microsoft.Agents.AI.Abstractions`）；`Conversation` / `ConversationMessage` / `ConversationMessageEvent` / `ConversationFile` 是脚手架实体（`public set`，轮次没有内容字段）；Application / Contracts / Service.Open 没有任何 Conversations 用例与端点；前端 `ConversationsPage` 是占位页。本 spec 是实现的唯一标准。

## Problem Statement

管理端侧栏有「对话」，点进去只有一行占位文字。管理者建好了 Agent、模型提供方、工具包、工具参数，却没有任何地方能和 Agent 说一句话：没有会话列表、没有输入框、没有模型可调的长对话；数据库里的会话表也只是几张空壳。

## Solution

给「对话」一页真正的聊天界面：左侧会话列表，右侧聊天区。从 Agent 列表卡片的「对话」或对话页的空态选一个 Agent、写第一句话，会话在这一刻才被创建并流式返回回复；之后随时可换模型、调思考强度、停止生成、对最后一轮重新生成、附上图片或文档。后端用 Microsoft Agent Framework 跑 Agent，历史由自定义 `ChatHistoryProvider` 从数据库拼装（会话摘要 → 历史检索命中 → 最近原文），工具按用户参数建立连接并复用，向量与文件各落 Milvus 与本地磁盘。

## User Stories

### 入口与布局

1. 作为用户，我打开「对话」看到左侧会话列表（按更新时间倒序、分页加载）和右侧聊天区，没有选中会话时右侧是空态。
2. 作为用户，我点列表上方「+ 新对话」回到空态：问候语、输入框、输入框下方一排 Agent 卡片（前 5 个）与「更多」。
3. 作为用户，我点某张 Agent 卡片它高亮为选中；点「更多」展开全部 Agent（可搜索）再选。
4. 作为用户，我没选 Agent 时发送键是禁用的，选了才能发。
5. 作为用户，我在 Agent 列表卡片上点「对话」，直接跳到对话页空态且该 Agent 已选中，不需要再选。
6. 作为用户，我发出首条消息后会话才真正创建，Agent 卡片行消失，地址栏换成 `/conversations/{id}`，右侧无感切换成聊天态，不出现第二个输入框或闪一下空白。
7. 作为用户，聊天态头部显示会话标题，标题后面一个浅色徽标显示 Agent 名，右侧「⋯」菜单只有「重命名 / 删除」。
8. 作为用户，会话创建后 Agent 不可更换，界面上没有任何能改 Agent 的入口。
9. 作为用户，我在暗色模式与窄窗口下看到的布局跟随主题、不被挤压。

### 发送与流式

10. 作为用户，我在输入框写文字、按 Enter 发送（Shift+Enter 换行），我的消息立刻出现在右侧气泡里，助手回复一个字一个字流式出现。
11. 作为用户，生成中发送键变成「停止」；点停止后已生成的内容保留并标「已停止」，之后才能发下一条。
12. 作为用户，生成中我刷新页面，重新拉到的历史里这一轮显示「已中断」，不会卡在永远生成中。
13. 作为用户，模型报错时这一轮显示红色错误条与用户可读的原因，刷新后仍然能看到。
14. 作为用户，助手的回复按 Markdown 渲染（标题、列表、表格、代码块），流式期间整体重渲染不闪烁。
15. 作为用户，模型返回思考内容时，回复上方有一行可折叠的「思考了 N 秒」，展开能看推理文本。
16. 作为用户，Agent 调用工具时我看到一行可折叠的「调用了 X · N 秒」，展开能看到入参与结果。
17. 作为用户，某个工具因为我没填参数被跳过时，我收到一条提示「工具「X」未配置参数，本轮未挂载」，对话不中断。
18. 作为用户，助手回复底部有小字显示本轮使用的模型名。

### 模型与思考强度

19. 作为用户，输入框右下角有「提供方 · 模型」按钮，点开是两栏弹层：左栏提供方、右栏该提供方的模型，默认选中第一个提供方的第一个模型。
20. 作为用户，我切换模型后本次及后续消息都用新模型，选择被记住，下次打开还在。
21. 作为用户，弹层底部能选思考强度（跟随 Agent / 低 / 中 / 高），默认跟随 Agent 的默认值。
22. 作为用户，我选了不存在于该提供方下的模型时被 400 拒绝，提示模型不存在。

### 重新生成

23. 作为用户，我把鼠标悬停在最后一个轮次的助手消息上出现「重新生成」，点击后该轮的用户消息之后被清掉并重新生成，不会出现重复的用户消息。
24. 作为用户，重新生成沿用它原来用的模型与思考强度，不受输入框当前选择影响。
25. 作为用户，已完成、失败、已取消的最后一轮都能重新生成；历史中间的轮次没有这个按钮，绕过前端直接调接口会 400。

### 会话管理

26. 作为用户，会话标题默认是我第一句话的前 30 个字。
27. 作为用户，我通过「⋯ → 重命名」改标题，非空且不超过 128 字。
28. 作为用户，我删除会话后它从列表消失，其轮次、向量、文件一起被删除。
29. 作为用户，我打开一个 Agent 已被删除的旧会话，仍能看历史，头部徽标显示「Agent 已删除」，发送时被 400 拒绝。

### 附件

30. 作为用户，我点输入框「+」、拖拽文件到输入框、或粘贴图片，文件立刻开始上传并显示缩略图芯片（图片显示预览、文档显示图标 + 文件名），上传进度在芯片上可见，失败标红可重试。
31. 作为用户，我在一条消息里附多个文件（少于 20 个），每个不超过 30MB，任何类型的文件都能上传。
32. 作为用户，我发送带图片的消息，模型能看懂图片内容；附文档时模型能读到文档正文。
33. 作为用户，我附了一个无法提取正文的文件（例如压缩包），模型只被告知文件名与大小，前端显示附件卡片。
34. 作为用户，我在用户气泡里看到图片缩略图与文档卡片，点图片能看大图，点文档能下载。
35. 作为用户，我引用了别人上传的文件 Id 发消息时被 400 拒绝。
36. 作为用户，我上传了但没发送的文件不会出现在任何会话里。

### 历史与长对话

37. 作为用户，我打开旧会话看到最近 20 轮，滚到顶部自动加载更早的。
38. 作为用户，长对话超过阈值后，早期内容被压缩成会话摘要继续对话，前端展示不受影响、原始消息一条不少。
39. 作为用户，我问一个早期聊过的细节，Agent 能从本会话早期记录里检索到并回答，检索片段对模型单独标注来源、不伪装成当前对话。
40. 作为用户，向量库或 embedding 不可用时对话照常进行，只是检索层为空。

### 开发者

41. 作为后端开发者，运行时（模型适配、历史提供者、工具解析、连接池、摘要、检索、文件水合）放在独立类库 `Cike.OS.Runtime`，Application 只负责用例与落库。
42. 作为后端开发者，向量库访问经 `Cike.OS.Vector` 的 `IVectorStore` 抽象，Milvus 只是 `Cike.OS.Vector.Milvus` 里的一个实现，测试用内存实现。
43. 作为后端开发者，向量计算沿用 Microsoft.Extensions.AI 的 `IEmbeddingGenerator`，换计算方式等于换 DI 注册。
44. 作为后端开发者，工具连接按「租户 + 工具 + 工具版本 + （有参数时）用户」缓存，同一用户跨轮次复用连接，没参数的工具全租户共用。
45. 作为后端开发者，上下文窗口只有一个所有者：自定义 ChatHistoryProvider；框架的 CompactionProvider 只做轮内安全网（ADR 0009）。
46. 作为前端开发者，除三条 SSE 端点与文件读取外全部从 `pnpm gen:api` 生成层导入；SSE 客户端的基地址来自生成 client 的配置，不硬编码。
47. 作为测试者，我能在不调用真实模型、不连真实 Milvus、不起真实 MCP 的情况下验证全部运行时行为。
48. 作为未来的实现 agent，我拿到本 spec 即可独立完成全部实现（决策均已定稿），不必再做架构裁决。

## Implementation Decisions

### 后端：项目与依赖

- 新建三个类库：`Cike.OS.Runtime`（依赖 Domain / Domain.Shared / Cike.Data / Cike.OS.Vector 与各 AI 包）、`Cike.OS.Vector`（抽象 + 内存实现）、`Cike.OS.Vector.Milvus`（仅 Service.Open 引用做 DI 注册）。Application 依赖 Runtime；Application 现有的 `Microsoft.Agents.AI.Abstractions` 引用迁到 Runtime。
- 新增包（版本以落地时 NuGet 最新稳定为准，已核：`Microsoft.Agents.AI` 1.28.0、`Microsoft.Extensions.AI.OpenAI` 10.11.1、`Anthropic.SDK` 5.10.0、`Milvus.Client` 3.0.1）：三者全走官方适配器，不自写 HTTP；`Microsoft.ML.Tokenizers` 供 token 估算；文档正文提取用 `UglyToad.PdfPig`（PDF）与 `DocumentFormat.OpenXml`（docx / xlsx / pptx）。不存在 `Microsoft.Extensions.AI.Anthropic` 这个包，Anthropic 用官方 C# SDK 自带的 `IChatClient` 实现。落地第一步用最小控制台验证三个适配器能被 `ChatClientAgent` 跑通，再进正式代码。
- docker compose 增加 Milvus standalone + etcd + minio；配置 `Milvus:Endpoint`、`Embedding:ProviderId` + `Embedding:Model`（平台级，指定一个 OpenAI 兼容协议的模型提供方与其 embedding 模型）、`ConversationStorage:RootPath`、`Conversation:SummaryThresholdTokens=12000`、`Conversation:WindowMessages=20`、`Conversation:ArchivalTopK=5`、`Conversation:CompactionThresholdTokens=100000`、`Conversation:MaxExtractedTextChars=100000`。

### 后端：实体（严格 DDD，规则见 `Backend/AGENTS.md`）

- `Conversation`（聚合根，收口为 `Create(agentId, title)` / `Rename(title)` / `AdvanceSummary(summary, upToSequence)`）：`Title`（≤128，非空）、`Type`（本期恒为 Agent）、`AgentId`、`Summary`（longtext，可空）、`SummaryUpToSequence`（可空）。`AdvanceSummary` 只允许向前推进（新值必须大于旧值），这是聚合内不变量。
- `ConversationMessage`（轮次，独立聚合根）：`ConversationId`、`Sequence`（会话内轮次序号，Handler 取当前最大值 + 1，不加唯一约束）、`Status`、`ErrorMessage`（≤512，可空）、`ModelProviderId`、`ModelName`、`ReasoningEffort`（M.E.AI `ReasoningEffort`，可空）、`Events`（子实体集合）。工厂 `Create(conversationId, sequence, modelProviderId, modelName, reasoningEffort)` 初始 `InProgress`；意图方法 `AppendEvent`（序号自增、工具调用与结果配对必须完整是聚合内不变量）、`Complete()` / `Fail(message)` / `Cancel()`（只有 `InProgress` 能转换）、`ResetForRegenerate()`（移除第一条之后的事件、状态回 `InProgress`）。删除旧列 `SenderRole` / `SenderId`。
- `ConversationMessageEvent`（轮次消息，子实体 `FullAuditedEntity`）：`ConversationMessageId`、`Sequence`、`Role`（`ChatRole`）、`Contents`（json，`IList<AIContent>` 多态，经 `JsonHelper`）、`MessageId`（模型侧消息 Id，可空）、`Duration`（毫秒，可空，工具调用 / 结果用）。工厂 `Create(role, contents, messageId, duration)` 为 public，由 Handler 构造后交给 `AppendEvent`。删除旧列 `ActionId` / `ActionName` / `Type` / `Content`。
- 枚举 `ConversationMessageStatus { InProgress = 1, Completed = 2, Failed = 3, Cancelled = 4 }` 放 Domain.Shared。
- `ConversationFile`（独立聚合根，收口为 `Create(uploaderId, name, mimeType, size, storagePath)` / `AttachTo(conversationId)`）：`ConversationId` 改为可空（上传时会话可能尚不存在，发送时回填）、`Sender` 改名 `UploaderId`（string ≤64，当前用户 Id）、`Name`（≤256）、`MimeType`（≤128）、`Size`、`StoragePath`（≤512）。
- `ConversationMember` 不动、不用。`ConversationType.Workflow` 保留枚举值不删。
- EF：`Contents` json 列用 `JsonColumn.Required<List<AIContent>>` 风格的值转换（沿 Tool 配置先例）；`ChatRole` 转换沿现状；`ReasoningEffort` 按 int 存储；事件对轮次 `HasMany … OnDelete(Cascade)`；索引全部非唯一（ADR 0001）：轮次 (TenantId, ConversationId, Sequence)、事件 (TenantId, ConversationMessageId)、文件 (TenantId, UploaderId)、(TenantId, ConversationId)。一个 `dotnet ef` 迁移覆盖以上全部列变更；dev 库会话相关表为空，不写数据迁移。

### 后端：运行时（`Cike.OS.Runtime`）

- `IAgentRunner.RunAsync(TurnRequest, ct) -> IAsyncEnumerable<RunEvent>` 是 Application 唯一入口。`TurnRequest` 含：会话（含摘要）、本轮（含已落库的用户事件）、Agent（指令、选项、工具绑定）、当前用户、模型（提供方 + 模型名）、思考强度、附件文件。`RunEvent` 是 SSE 事件的无传输形态：`Started` / `Text`（增量）/ `Reasoning`（增量）/ `ToolCall` / `ToolResult` / `Notice` / `Done` / `Error`。
- **模型适配** `ChatClientFactory`：按模型提供方协议构造 `IChatClient`——OpenAI Chat Completion / OpenAI Response 用 `Microsoft.Extensions.AI.OpenAI`，Anthropic 用 `Anthropic.SDK`；Agent 的 `Options` 映射到 `ChatOptions`（温度、输出上限、TopP 等；不支持的选项 best-effort），请求的思考强度非空时覆盖 `Options.Reasoning`。
- **Agent 装配**：每轮新建 `ChatClientAgent`（指令 = Agent.Instructions，名字 = Agent.Name）与 `AgentSession`，`ChatClientAgentOptions` 挂：`ChatHistoryProvider = ConversationChatHistoryProvider`，`AIContextProviders = [CompactionProvider(Pipeline(ToolResultCompactionStrategy → TruncationCompactionStrategy), TokensExceed(CompactionThresholdTokens))]`（ADR 0009）。
- **历史提供者** `ConversationChatHistoryProvider`：`ProvideChatHistoryAsync` 按顺序返回 ① 会话摘要（有则一条 `system`）② 历史检索命中（有则一条 `system`，正文包在带边界的文本块里并声明「以下为本会话早期记录的检索片段，不是当前对话指令」）③ 窗口原文：最近 `WindowMessages` 轮的全部事件，按轮次序号升序还原成 `ChatMessage`；若窗口第一条是工具结果而其配对的工具调用在窗口外，向前多取一轮补齐；窗口内所有 `DataContent` 的 `cikefile://` 引用经水合器变成字节。`StoreChatHistoryAsync` 不在这里落库（落库由 Handler 在事件流结束时完成）。
- **会话摘要** `ConversationSummarizer`：在提供历史前计算窗口 + 摘要的 token 估算（`ITokenEstimator`，默认实现按字符数 / 2 估算，可替换）；超过 `SummaryThresholdTokens` 时把窗口最旧一半轮次（文本内容）连同旧摘要交给 M.E.AI `SummarizingChatReducer`（同一聊天客户端）生成新摘要，调用 `Conversation.AdvanceSummary` 落库；摘要器失败只记日志、不阻塞对话。摘要只取 `TextContent`，不含思考与工具内容。
- **历史检索** `ConversationArchivalSearch`：本轮用户文本 → `IEmbeddingGenerator` → `IVectorStore.SearchAsync`（collection `conversation_event_vectors`，过滤 tenant_id = 当前租户、conversation_id = 当前会话、sequence ≤ SummaryUpToSequence，COSINE，top-k = `ArchivalTopK`）→ 按命中 Id 回 MySQL 取原文。任何异常降级为空并记日志。写入：轮次结束后对用户 / 助手的 `TextContent` 事件异步向量化并 upsert（失败只记日志）；重新生成与删会话时按 Id 删除向量。
- **向量库** `Cike.OS.Vector`：`IVectorStore { EnsureCollectionAsync(name, dimension), UpsertAsync(name, records), SearchAsync(name, vector, topK, filter), DeleteAsync(name, ids), DeleteCollectionAsync(name) }`、`VectorRecord { Id, Vector, Fields }`、`VectorFilter { 等值字段字典, 可选 (数值字段, 上限) }`、`VectorSearchHit { Id, Score }`；相似度固定 COSINE；`InMemoryVectorStore` 供测试与无 Milvus 的开发环境（DI 按配置选择）。collection 首次写入时按返回的向量维度创建；标量字段 id / tenant_id / conversation_id / sequence，原文不存 Milvus。`MilvusVectorStore` 在 `Cike.OS.Vector.Milvus`。
- **向量计算**：DI 注册 `IEmbeddingGenerator<string, Embedding<float>>`，实现由 `Embedding:ProviderId` 指向的模型提供方（跨租户读取）经 `Microsoft.Extensions.AI.OpenAI` 的 embedding 适配器构造，模型名 `Embedding:Model`。
- **工具解析** `ToolResolver`：按 Agent 的工具绑定展开生效工具（整包 = 包内全部工具；与单个工具去重），两条批量 SQL 取工具定义与当前用户的用户工具配置；每个工具：声明了参数且当前用户缺任一必填值 → 不挂载并产出 `Notice`；Skill → 一个 `AIFunction`（名 = 工具编码、描述 = 工具描述，调用返回 `SKILL.md` 全文 + 目录内文件清单，文本按 (工具 Id, UpdatedAt) 进程内缓存）；HTTP MCP / StdIO MCP → 解析连接配置里的参数引用得到用户值 → `McpConnectionCache` 取 `IList<AIFunction>`。
- **连接池** `McpConnectionCache`（进程内单例）：条目 = `IMcpClient` + 工具列表 + LastUsed；键 = (tenantId, toolId, tool.UpdatedAt, userId?)，工具声明了参数则含 userId，否则全租户共用；空闲超时 10 分钟（StdIO 2 分钟）、上限 64 条 LRU；用户保存该工具配置 → 本地事件驱逐 (user, toolId)；连接异常 → 立即驱逐；打开会话（拉历史接口）时后台预热该 Agent 的全部工具连接。不进 Redis（活对象）。经 `IMcpConnectionFactory` 抽象以便测试。
- **文件** `IConversationFileStorage`（本地磁盘，根 `ConversationStorage:RootPath`，相对路径 `{tenantId}/{yyyyMM}/{fileId}{ext}`）、`ContentHydrator`（`DataContent.Uri = cikefile://{fileId}` → 读磁盘字节）、`IDocumentTextExtractor`（pdf / docx / xlsx / pptx / txt / md / csv / json / html / rtf / odt / epub 提取正文，截断到 `MaxExtractedTextChars`；其他类型返回空）。
- `Application` 与 `Service.Open` 不直接引用任何 AI SDK 类型（除契约里直出的 M.E.AI 值对象）。

### 后端：用例、端点、DTO、校验

- **用例**（Application 新建 `Conversations/` 一套目录，Command / Query / Validator / Handler）：
  - `CreateConversation(agentId, content, fileIds, modelProviderId, modelName, reasoningEffort)`：校验 → 若 agentId 指向已删除 Agent 拒绝 → 建会话（标题 = content 前 30 字；content 为空而只有文件时标题 = 第一个文件名前 30 字）→ 建首轮（Sequence = 1）+ 用户事件（`TextContent` + 每个文件的 `DataContent(uri: cikefile://{fileId}, mediaType)`，文档另附「文件名 + 正文」`TextContent`）并把文件 `AttachTo` → 保存 → 调 `IAgentRunner` 产出事件流；流结束（正常 / 失败 / 取消）时追加响应事件、设置轮次状态、落库、写向量。
  - `SendMessage(conversationId, content, fileIds, modelProviderId, modelName, reasoningEffort)`：同上但不建会话；会话不存在 404，Agent 已删除 400。
  - `Regenerate(conversationId, messageId)`：轮次不属于会话 404；不是最后一个轮次 400；`ResetForRegenerate` 保存 → 删被移除事件的向量 → 以轮次自己的模型快照重新运行。
  - `Rename(id, title)`、`Delete(id)`（删轮次与其事件、删向量、删文件行与磁盘文件，尽力而为）、`GetPagedList(Paging)`（id / title / agentId / agentName / updatedAt，Agent 名一次批量回填，已删除 Agent 显示「Agent 已删除」）、`GetMessages(conversationId, before, pageSize)`（游标向上：`before` 为轮次 Sequence，取小于它的前 `pageSize` 轮，按 Sequence 升序返回；每轮带事件、状态、错误、模型、思考强度；事件的 `DataContent` 引用回填文件 id / 名称 / 类型 / 大小）。
  - `UploadFile(file)`：校验类型不限、大小 ≤ 30MB → 存磁盘 → 建 `ConversationFile`（`ConversationId` 空）→ 返回 fileId / name / mimeType / size / url。`GetFile(fileId)`：只允许上传者读，流式返回。
  - Handler 不直接操作 AI SDK；跨聚合校验收敛为一个私有 `ValidateAsync`（Agent 存在且未删除、提供方下模型存在、文件 Id 全部存在且属于当前用户，各一次批量查询）。
- **端点**（Service.Open，`ConversationService` 与 `ConversationFileService` 两个端点类）：`POST /Conversations`（SSE）、`POST /Conversations/{id}/Messages`（SSE）、`POST /Conversations/{id}/Messages/{messageId}/Regenerate`（SSE）、`GET /Conversations/PagedList`、`PUT /Conversations/{id}`、`DELETE /Conversations/{id}`、`GET /Conversations/{id}/Messages?before=&pageSize=`、`POST /Conversations/Files/Upload`（`IFormFile`，`[MinimalApiRoute]` + `[IgnoreAntiforgeryToken]`，沿技能包上传先例，`[RequestSizeLimit]` 放宽到 35MB）、`GET /Conversations/Files/{fileId}`。SSE 三条若约定路由表达不了流式响应则显式 `[MinimalApiRoute]`，响应 `text/event-stream`，每帧 `event: <类型>\ndata: <json>\n\n`；事件与载荷：`started { conversationId, title, messageId }`、`text { messageId, delta }`、`reasoning { messageId, delta }`、`tool_call { callId, name, arguments }`、`tool_result { callId, durationMs }`、`notice { message }`、`done { messageId }`、`error { messageId, message }`。客户端断开 → 取消 token → `Cancel()` 并保存已产生的事件。
- **DTO**（Application.Contracts `Conversations/Dtos/`，命名按 spec 0011）：`ConversationItemDto`（继承审计基类 + agentId / agentName）、`UpdateConversationDto { title }`、`SendConversationMessageDto { text, fileIds, modelProviderId, modelName, reasoningEffort }`、`CreateConversationDto` = 前者 + `agentId`、`ConversationMessageItemDto`（id / sequence / status / errorMessage / modelName / reasoningEffort / createdAt + `events: List<ConversationMessageEventItemDto>`）、`ConversationMessageEventItemDto`（id / sequence / role / contents（`IList<AIContent>` 多态直出）/ duration / files / createdAt）、`ConversationFileUploadResultDto { fileId, name, mimeType, size, url }`。
- **Validator**（FluentValidation，类级 `[AutoValidation]`，规则已逐条经用户确认）：`CreateConversationDto` / `SendConversationMessageDto`：`text` 可空、≤ 20000；`fileIds` 可空、少于 20 个、每项 > 0、不重复；`text` 与 `fileIds` 至少一项；`modelProviderId` > 0；`modelName` 非空；`reasoningEffort` 可空、否则必须是 `ReasoningEffort` 合法值；`CreateConversationDto` 另加 `agentId` > 0。`UpdateConversationDto`：`title` 非空 ≤ 128。`GetMessages`：`pageSize` 1–100，默认 20；`before` 可空、> 0。上传：文件非空、≤ 30MB。
- **既有用例的连带修改**：Agent 删除用例不变（会话保留）；`UserToolConfigurationCommandHandler` 保存成功后发布本地事件供连接池驱逐。
- **文档同步**：`Backend/AGENTS.md` 补「运行时代码放 `Cike.OS.Runtime`、Application 不引 AI SDK」「向量库经 `IVectorStore`」「SSE 端点写法」三条；`Frontend/cike.os/AGENTS.md` 补 `conversations/` 模块目录、SSE 客户端例外、附件芯片与消息渲染约定。

### 前端

- **路由**：`/conversations`（标题「对话」，nav）与 `/conversations/:id`（非 nav，侧栏高亮「对话」）；`/conversations?agentId=X` 表示新对话预选该 Agent；`agentId` 缺失或指向不存在的 Agent 时回到纯空态。首条 `started` 事件到达后 `router.replace` 到 `/conversations/{id}`。
- **会话列表**（240px，可折叠）：顶部「+ 新对话」；项 = 标题 + 更新时间，选中高亮；项内「⋯」或右键菜单「重命名 / 删除」（重命名用行内编辑或小对话框，删除用 `AlertDialog`，文案「确定删除会话「{标题}」？其消息、附件将一并删除。」）；滚到底加载下一页；`UpdatedAt desc`。
- **空态**：居中问候「开始新对话」；输入框；输入框下方一排 Agent 卡片（名称 + 一行描述，前 5 个）+「更多」（`Popover` + `Command` 可搜索列出全部 Agent）；选中卡片高亮；未选中时发送键禁用。
- **头部**（聊天态）：会话标题（点击可重命名）+ 浅色徽标「🤖 Agent 名」（Agent 已删除时显示「Agent 已删除」）+「⋯」菜单。
- **输入框**：多行 `Textarea`（Enter 发送、Shift+Enter 换行）；左下「+」（文件选择，接受任意类型）、支持拖拽到输入框与粘贴图片；右下「提供方 · 模型」按钮 + 发送键（生成中变「停止」）；上方一行附件芯片（图片缩略图 / 文档图标 + 文件名 + 进度 / 失败重试 / 移除）。
- **模型弹层**：两栏 `Command`（左提供方、右模型，当前项打勾）+ 底部「思考强度」四个单选（跟随 Agent / 低 / 中 / 高）；默认第一个提供方的第一个模型，选择 localStorage 记忆（key 含租户）。
- **消息区**：用户消息右侧气泡（文本 + 图片网格 + 文档卡片）；助手消息左侧无气泡（Markdown 正文）；`思考了 N 秒` / `调用了 X · N 秒` 用 `Collapsible` 单行；底部模型名小字；状态徽标：`Failed` 红色错误条（含「重新生成」）、`Cancelled`「已停止」、`InProgress` 且非当前流式轮次「已中断」；滚到顶部自动加载更早。
- **重新生成**：悬停最后一轮助手消息显示按钮；进行中禁用；完成后替换该轮内容。
- **图片 / 文件显示**：经生成 client 以 blob 拉取后 `objectURL` 渲染；点图片开 `Dialog` 大图；点文档触发下载。
- **Markdown**：新增依赖 `markdown-it`（用户已批准），封装 `MarkdownText.vue`，不做代码高亮。
- **纯函数层**（vitest 接缝）：SSE 文本流解析器（分帧、event / data、半包拼接）；事件 → 轮次视图模型归并（text / reasoning 拼接、tool_call ↔ tool_result 按 callId 配对、status 显示文案）；发送请求体构造（文本 + fileIds + 模型 + 思考强度）；`DataContent` 引用 → 文件卡片；Agent 卡片「前 5 个 + 更多」切分。
- **SSE 客户端**：`lib/conversation-stream.ts`，`fetch` + `ReadableStream` 手写解析（`gen:api` 不覆盖流式），基地址从生成 client 的配置读取；三条 SSE 与文件 blob 读取是「禁止手写请求」规则的全部例外，交付说明里单列。
- **Agent 列表卡片**：`CardFooter` 增加 ghost 带文字按钮「对话」→ `/conversations?agentId=`。
- **组件引入**：复用已引入的 popover / command / dialog / alert-dialog / collapsible / card / badge / skeleton / tooltip，缺的用 shadcn-vue CLI 引入；不手写基础组件。
- **API 层**：后端跑起后 `pnpm gen:api`，组件只从生成层导入；`AIContent` 的多态（`$type`）在生成层核对一次形状，前端手写「类型 → 视图」的判定（先例：`ToolValue`）。

## Testing Decisions

- **测试接缝**（沿用现有五条，新增运行时边界处两条，全部是进程内假实现，不碰真实模型 / Milvus / MCP）：
  - 后端业务规则：发布 Command / Query（`ILocalEventBus`），SQLite 内存宿主。先例 `AgentTests`、`UserToolConfigurationTests`。
  - 后端校验：FluentValidation `TestValidate`。先例 `CreateToolDtoValidatorTests`。
  - HTTP 形状：`ServiceOpenTestHost`（含 SSE：`HttpCompletionOption.ResponseHeadersRead` 读首帧核对 `text/event-stream` 与 `started`）。先例 `ModelProviderHttpTests`。
  - EF 行为：实体映射冒烟。先例 `EntityConfigurationSmokeTests`。
  - 前端：纯函数 vitest + 浏览器走查。先例 `agent-form.test.ts`、`nav-items.test.ts`。
  - **新增 ① `IChatClient` 假实现**（脚本化：按顺序返回文本增量 / 思考 / 工具调用 / 工具结果后续 / 异常）——运行时与用例测试都通过 DI 换掉它，这是 AI 侧最高接缝。
  - **新增 ② `IEmbeddingGenerator` 假实现**（确定性向量）+ `InMemoryVectorStore` + `IMcpConnectionFactory` 假实现（返回 `AIFunctionFactory.Create` 造出的函数）。
- **好的测试**：只断言可观察行为——落库后读出来是什么、SSE 发出了哪些事件、什么被拒绝（状态码 / ProblemDetails / 消息）、向量库里有什么 Id；不断言私有方法、不依赖 SQL。
- **运行时用例**（新建 `ConversationRuntimeTests`，直接构造 Runtime 组件）：历史提供者顺序（摘要 → 检索块 → 窗口）与 system 角色；工具结果在窗口首条时向前补齐配对；`DataContent` 水合后含字节；摘要触发阈值（假估算器）与「只向前推进」；检索过滤含 `sequence ≤ SummaryUpToSequence` 与租户 / 会话；embedding 抛异常时检索为空且对话继续；连接池键规则（有参数含 userId、无参数共用）、配置保存后驱逐、空闲驱逐；工具缺参数 → `Notice` 且不挂载；`CompactionProvider` 已挂到 Agent 选项。
- **用例用例**（新建 `ConversationTests`）：创建会话 → 会话标题 = 前 30 字、轮次 1 条用户事件、状态 Completed、响应事件落库、文件被 `AttachTo`；只有文件无文本时标题取文件名；发送到不存在会话 404、Agent 已删除 400；引用他人文件 400；重新生成复用轮次、事件只剩用户消息再重新产生、非最后一轮 400、不属于该会话 404；重命名；删除后会话 / 轮次 / 事件取不到、向量与文件被删；消息翻页游标与升序；模型不存在 400。
- **校验用例**：两个发送 DTO（文本超长、两者皆空、fileIds ≥ 20 / 重复 / 0、思考强度非法、提供方 0、模型名空、agentId 0）；重命名（空、超长）；分页参数越界。
- **HTTP 用例**（新建 `ConversationHttpTests`）：动词与路径；三条 SSE 的 `Content-Type` 与首帧 `started`；校验失败 400 + ProblemDetails、业务拒绝 400 + 消息文本、404；上传 multipart 成功返回 fileId 且能按 fileId 读回字节、超 30MB 413；按租户头隔离；重命名 / 删除 / 分页 / 消息翻页路由可用。
- **EF 冒烟**：轮次带事件保存往返；`Contents` 含 `TextContent` / `DataContent` / `FunctionCallContent` / `FunctionResultContent` / `TextReasoningContent` 能 JSON round-trip；`ResetForRegenerate` 后被移除事件软删；`ConversationFile.ConversationId` 可空往返；`ReasoningEffort` 可空往返。
- **前端用例**：SSE 解析器（含半包、多帧、无 data）；视图模型归并（文本 / 思考拼接、工具配对、三种状态文案）；请求体构造；`DataContent` → 文件卡片；Agent 卡片切分；路由表「对话」nav 与 `:id` 非 nav。
- **验收**：`dotnet build` 0 新增警告、`dotnet test` 全绿；最小控制台验证三个协议适配器；抓 swagger 核对 `AIContent` 多态与 SSE 端点不生成 JSON 响应类型；`pnpm gen:api` 后看生成层 diff、`pnpm build` 与 `pnpm test` 通过；dev 真实 HTTP 冒烟（真模型 + 真 Milvus）；浏览器走查：Agent 卡片「对话」→ 选模型 → 发首条 → 地址栏替换 → 流式 → 停止 → 再发 → 悬停重新生成 → 切模型再发 → 调思考强度 → 附图片与 pdf 发送 → 缩略图 / 大图 / 下载 → 重命名 → 删除 → 失败轮刷新显示 → 暗色与窄屏。

## Out of Scope

- 多 Agent 会话（`ConversationMember`）、工作流类型会话（`ConversationType.Workflow`）。
- 编辑用户消息 / 分支树、删除单轮、导出会话。
- 音频 / 视频附件、文档视觉理解（PDF 页渲染成图）、xlsx 公式计算。
- Agent 选项（温度等）的运行时调节界面；只有思考强度可调。
- 设置模块里的 embedding 配置界面（暂用 appsettings）。
- 孤儿文件（上传后未发送）的回收、集中文件管理器。
- 权限体系；「对话」页的移动端适配。
- 跨会话的历史检索。

## Further Notes

- **发布通道**：仓库 issue tracker 与 triage 标签词表未配置，沿前例以仓库内 markdown 落盘并标注 `ready-for-agent`。
- **设计来源**：结构与规则由 2026-11-29 的设计访谈逐条定稿；`CONTEXT.md` 七条术语与 ADR 0009 已先行落盘；压缩归属、连接池键规则、向量库抽象的被否方案见 ADR 0009 与访谈记录（否决：框架自带 `SummarizationCompactionStrategy` 做持久化摘要、按用户各建连接不缓存、词袋余弦假向量、向量进 Redis）。
- **数字出处**：30MB / 20 个 / 思考强度四档为用户定；12k / 100k / 20 轮 / top-k 5 / 连接池 64 与超时 / 100k 字符 / 20000 字 / 标题 30 字为访谈中我定的默认值，用户未反对，全部走配置可改。
- **风险 ①（UoW）**：流式期间的落库（摘要推进、轮次状态、事件追加、向量写入）发生在 Handler 返回之后，不在请求的 UoW 内。实现前先用最小实验确认框架仓储在非请求 UoW 下的保存行为，再决定 Runtime 内是否显式开 scope 保存；不要假设 `UpdateAsync` 会立即提交。
- **风险 ②（框架流式）**：Cike MinimalAPI 约定路由对 `IAsyncEnumerable` / 手写 SSE 的支持未验证；不行就显式 `[MinimalApiRoute]` 并在端点内直接写 `HttpContext.Response`，不绕过 Application 层。
- **风险 ③（多态契约）**：`AIContent` 族用 STJ `$type` 多态，swashbuckle 对它的形状与 `gen:api` 的产物要实际生成一次核对（现有 SchemaFilter 只处理 int 判别）。
- **环境事实**：前端开发环境地址指向 https 端口，后端须以 `https` launch profile 启动；运行中的主服务会锁输出 DLL；用户常自己开着 Vite 5173，不要动，走查用 5174。SQLite 测试不能替代 MySQL 行为验证。
- **验证链**：build + `dotnet test` + 抓 swagger + `pnpm gen:api` 看生成层 diff + `pnpm typecheck` 一趟过。

## 实施结果（2026-11-30，已完成待 review，未提交）

**后端**

- 新建类库 `Cike.OS.Runtime`（AgentRunner / ProtocolChatClientFactory / History/* / Tools/ToolResolver（含 McpConnectionCache、ToolWarmer、SkillToolFactory）/ ConversationFileStorage（含 UserContentBuilder、文档提取）/ ConversationVectorIndexer / ContentHydrator）、`Cike.OS.Vector`（`IVectorStore` + `InMemoryVectorStore`）、`Cike.OS.Vector.Milvus`（`MilvusVectorStore`）；三者已挂进 `Cike.OS.slnx`，Application 依赖 Runtime。
- Domain：`Conversation` / `ConversationMessage` / `ConversationMessageEvent` / `ConversationFile` 按严格 DDD 收口（`private set` + 静态工厂 + 意图方法），新增枚举 `ConversationMessageStatus`；EF 配置重写，迁移 `20261129153257_ConversationRuntime` 已生成（dev 库走查时能建会话、落轮次事件，说明已生效）。
- Application / Contracts：`Conversations/` 一套目录（7 个 Command、3 个 Query、3 个 Validator、Command / Query / File 三个 Handler）；Service.Open：`ConversationService`（含文件上传 / 读取端点）+ `ConversationSseWriter`，DI 按 `Milvus:Endpoint` 选向量库实现。
- 用户工具配置保存 / 删除后驱逐该用户在该工具上的 MCP 连接（`UserToolConfigurationCommandHandler` 连带修改）。
- 测试：新增 `ConversationTests`（用例 7 个：创建 / 只有文件 / 各类拒绝 / 重新生成 / Finish 的失败与取消与摘要推进 / 重命名与删除 / 翻页）、`ConversationDtoValidatorTests`、`ConversationHttpTests`（SSE 首帧、三条路由、两种 400、404、上传与读回）、`ConversationRuntimeTests`（5 个）、EF 冒烟扩到轮次聚合；新增假实现 `FakeChatClientFactory`（脚本化 `IChatClient` + 假 MCP 工厂 + 假 embedding），两个测试宿主都接入。全量 `dotnet build` 0 错 0 警告，`dotnet test` 262/262。

**前端**

- 路由 `/conversations`（nav）+ `/conversations/:id`（同一页面）；`ConversationsPage.vue` 重写；`components/conversations/`：`ConversationList` / `ChatComposer` / `AgentPickerCards` / `ModelPicker` / `MessageList` / `MarkdownText` / `ToolRows` / `RenameDialog`；`lib/conversation.ts`（纯函数 + `conversation.test.ts`）、`lib/conversation-stream.ts`（SSE 手写客户端，唯一例外）；`AgentCard` 增加「对话」按钮；新增依赖 `markdown-it`；`src/api` 由 `pnpm gen:api` 重新生成；新增 shadcn-vue `dropdown-menu` 生成物。
- `pnpm typecheck` 0 错、vitest 67/67、`pnpm build` 通过。
- 文档：`Backend/AGENTS.md` 补技术栈、Runtime / Vector 放置规则、SSE 端点形状、悬空工具调用补位、多态内容列、迁移命令前置环境；`Frontend/cike.os/AGENTS.md` 补目录、流式接口例外、对话页形状约定。

**与 spec 的偏差（实现时定，需你确认）**

1. 文件端点并入 `ConversationService`，没单独建 `ConversationFileService`（只有两个端点，不值得一个类）。
2. embedding 配置键在 `Conversation:EmbeddingProviderId` / `Conversation:EmbeddingModel`（不是独立的 `Embedding:` 节）；连接池多出 `McpIdleTimeout`（10 分钟）/ `McpStdioIdleTimeout`（2 分钟）配置项。
3. token 估算用 `ConversationSummarizer.EstimateTokens`（字符数 / 2）静态方法，没引 `Microsoft.ML.Tokenizers`、没建 `ITokenEstimator` 接口；要换真实 tokenizer 时改这一处。
4. 连接池键除 spec 的四元组外还包含解析后的参数值字符串（参数值变了就是另一条连接，不会复用旧连接）；驱逐是 Handler 直接调 `McpConnectionCache.EvictUser`，没走本地事件。
5. 消息里对文件的引用存 `UriContent`（`cikefile://{fileId}`）而不是 `DataContent(uri)`——不带字节的 `DataContent` 无法 json 往返；发给模型前由 `ContentHydrator` 水合成带字节的 `DataContent`。
6. PDF 包名用 `PdfPig` 0.1.16（`UglyToad.PdfPig` 的新包名）。
7. **未做**：docker compose 的 Milvus standalone + etcd + minio（仓库里没有 compose 文件，没擅自新增）；当前 `Milvus:Endpoint` 为空 → 内存向量库。Milvus 实现只过了编译，没对真实 Milvus 验证。

**走查与评审**

- 浏览器走查（Vite 5174 + 后端 `https` profile，10 项）：列表 / 空态卡片 / 模型选择器 / 建会话 / 地址栏替换 / 重命名 / 刷新后历史保留 / 重新生成 / 暗色 / Agent 卡片「对话」直达全部通过；控制台 0 条。首次走查时后端误用 `http` profile 导致 `Failed to fetch`，是环境问题不是代码问题。
- **真模型未验**：dev 库里智谱提供方的 Key 已过期（每轮 401，前端正确显示「失败：模型调用失败：HTTP 401 …」且刷新后仍在），流式正文、客户端断开 → 「已停止」、附件给模型读取这三项只由脚本化假模型的测试覆盖（取消路径是在用例级直接发 Finish 命令验的，没有真的断开 HTTP 连接）；换 Key 后请手测一次。
- 走查修了 1 条：空态 Agent 卡片补 `role="button"` / `tabindex` / Enter 与空格（键盘可达）。「点发送后约 1 秒才变停止」经复测是后台标签页计时器节流的测量假象（点击后 5ms 即出现），未改。
- CodeReview 子代理后修了：轮次中断时悬空工具调用补占位结果（否则下一轮窗口被模型端拒绝）；删会话时磁盘文件改为并行删且不再重复删一遍；流式落库以流式更新归并出的消息为准（历史提供者在流式场景拿到的响应不含增量）；历史提供者的拼装逻辑公开为 `ProvideHistory()` 供测试直接断言。
- **review 时用户改的两处布局（2026-11-30，以此为准，覆盖上文「输入框下方一排 Agent 卡片」）**：① 空态 Agent 卡片从输入框下方移到问候语下方、输入框上方（占位文案同步为「先在上方选择一个 Agent」）；② 左侧「+ 新对话」按钮与列表之间加小标题「历史对话」。
