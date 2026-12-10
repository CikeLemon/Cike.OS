# 0005 会话文件独立上传与消息事件重构

标签：`ready-for-agent`（tracker 未配置，先落本地；运行 `/setup-matt-pocock-skills` 后再搬运）

术语以 `CONTEXT.md` 的「会话」分组为准（会话 / 会话文件 / 解析）；决定以 `docs/adr/0003`（一条助手消息即一次处理过程、事件只追加）、`docs/adr/0004`（会话消息序号由触发器生成）、`docs/adr/0006`（会话文件独立上传、自成聚合根、发送时按 FileId 关联）、`docs/adr/0007`（消息事件不存序号与耗时、按创建时间排序）为准。

本 spec 是对 spec 0003 已实现的对话运行时的一次**重构**，只改「会话文件的传递与解析」和「消息事件的字段与排序」两块；工具、审批、停止、摘要、记忆、恢复等其余运行时行为不变。

本 spec 中沿用的数值（文件大小上限、提取文字长度上限）与请求校验规则若与现状不同，**实现前需逐条与用户确认**。

## Problem Statement

会话文件现在是「随发送消息请求把文件字节一起提交」，请求里带的是 `DataContent`，服务端落盘后在消息事件里记成 `UriContent`（访问地址）。这套有几个问题：

- 文件和消息绑死在一次请求里，前端选完文件必须先读成字节塞进请求，发大文件时请求体很大；文件也没法在发送前就拿到一个稳定标识。
- 运行时靠「消息里的地址是不是本服务生成的形状、是不是同一会话保存过」来防越权读盘，校验绕、依赖地址形态。
- 发给模型时文档类文件被提取成一段「以下是文件「x」的内容：…」的纯文字，没有稳定的结构标记，模型不容易把文件内容和对话正文分开。

同时，消息事件表存了 `Sequence`（消息内序号）和 `Duration`（每次调用耗时）两列：耗时对业务没有用；序号是冗余的——同一轮的事件本来就是先后写入的，按创建时间就能定序。多出来的序号列还要求写入方自己维护连续递增，平添负担。

## Solution

- 会话文件改成**先独立上传、再在消息里引用**：一个独立上传接口把文件存盘、插入一条 `ConversationFile` 记录并返回它的 Id；发送消息时，内容数组里用 `HostedFileContent`（`FileId` 指向这条记录）来引用文件，不再在请求里带文件字节。
- 发送时按 `FileId` 找到 `ConversationFile`，补上它属于哪个会话、哪条助手消息；同时把用户这一轮的输入（文字 + 文件引用，原样、不解析）存成这条助手消息的第一个消息事件。
- 文件真正交给模型时才**解析**：运行时认出内容里的 `HostedFileContent`，按 `FileId` 查出 `ConversationFile` 和它的存储路径，能读成文字的（文本类、PDF、Word）读出来包成 `<file name="…">…</file>` 交给模型；图片、音频以文件本身（`DataContent`）交给模型；其余读不出内容的只把文件名告诉模型。
- 消息事件不再存 `Sequence` 和 `Duration`。一条事件仍然是一条完整的对话消息（角色 + 内容），按 `CreationTime` 排序、`Id` 兜底平局来重放。

## User Stories

1. 作为使用者，我想选完文件后它就先上传到服务器、发送前显示成一张带文件名的卡片，以便我在发送前还能移除它、也能看到它已经传好了。
2. 作为使用者，我想上传大文件时不用把它塞进发消息的请求里，以便发送更快、请求更稳。
3. 作为使用者，我想一条消息引用多个已上传的文件，以便一次问多个文档。
4. 作为使用者，我想助手能读到文本类文件、PDF 和 Word 里的文字，并且能分清哪段是文件内容、哪段是我打的字，以便让它准确地总结或分析文档。
5. 作为使用者，我想在所选模型支持图片时，助手能直接看到我上传的图片，以便围绕图片内容回答。
6. 作为使用者，我想对于助手读不了内容的文件，助手明确告诉我读不了，而不是假装读过或忽略它，以便我知道换个方式提供内容。
7. 作为使用者，我想引用一个不属于我的文件 Id 时请求被拒绝，以便别人的文件不会因为 Id 被猜到而泄露。
8. 作为使用者，我想刷新页面或断线重连后，一条助手消息的事件仍按发生的先后顺序完整恢复，以便看到的对话顺序不乱。
9. 作为使用者，我想发出后的文件显示在那条消息下方、点文件名可以下载，以便事后还能取回。
10. 作为使用者，我想删除会话时它引用的文件也从磁盘上删掉，以便不留垃圾。
11. 作为管理员，我想通过配置决定图片以内容还是地址的形式交给模型，以便开发环境用内容、生产环境用地址。

## Implementation Decisions

### 聚合与数据

- **会话文件 `ConversationFile`**：升为**独立聚合根**（`FullAuditedAggregateRoot<long>`），不再是任何聚合的子实体。字段不变（租户、会话 Id、所属消息 Id、文件名、大小、类型、存储路径）。它有独立上传用例、独立 `ConversationFileDto`、被 `HostedFileContent.FileId` 直接指认，且与消息之间没有必须同事务一致的不变量（先上传、后关联），新会话时甚至先于会话存在——按项目既定的聚合边界判据（有无不变量 / 有无独立 Id 与用例 / 是否被直接指认）应升根（见 ADR 0006）。
- **消息事件 `ConversationMessageEvent`**：删掉 `Sequence` 与 `Duration` 两列，保留角色（`ChatRole`）与内容列表（`IList<AIContent>`）。一条事件仍等于一条完整的 `ChatMessage`（见 ADR 0007）。工厂方法相应去掉序号与耗时参数。
- **助手消息 `ConversationMessage`**：不变。它自己的会话内 `Sequence`（触发器分配，ADR 0004）与本次删除的事件序号是两回事，保留。`SupersededByMessageId` / `Supersede()` 本次**不动**（重新生成是后续单独提案）。
- **迁移**：一次迁移里删掉 `ConversationMessageEvents` 的 `Sequence`、`Duration` 两列及其相关索引（原有 `ConversationMessageId + Sequence` 索引改为按需要保留 `ConversationMessageId` 单列索引或去掉）。迁移由 `dotnet ef` 生成，手改需先征得同意（Backend/AGENTS.md）。

### 接口

接口形状变化由 swagger 重新生成前端调用层，前端不手写请求。

- **上传会话文件**（已在工作区落地，纳入本 spec 口径）：`POST /api/v1/Conversations/UploadConversationFile`，`multipart/form-data`，接收多个文件与可选的 `conversationId`；写盘 + 插入 `ConversationFile` + 返回 `List<ConversationFileDto>`（含 Id）。带 `conversationId` 时先把记录挂到该会话（此时校验会话存在且属当前用户）；不带时会话 Id 暂为空，等发送时补。上传时不解析文件、不校验模型是否支持图片。
- **发送消息**：`POST /api/v1/Conversations` 与 `POST /api/v1/Conversations/{id}/SendMessage` 不变。请求内容 `SendMessageDto` 仍是「内容数组 + 模型提供方 Id + 模型名称」，但文件不再以字节（`DataContent`）提交，改以 `HostedFileContent { FileId }` 引用已上传的 `ConversationFile`。`SendMessageDto` 去掉已废弃的 `RegenerateMessageId`（工作区已删）。
- **请求校验**（初始口径，实现前逐条确认）：
  - 内容数组至少一项；模型提供方与模型必须存在（现状保留）。
  - 内容里每个 `HostedFileContent.FileId` 必须能解析成一条**属于当前用户**的 `ConversationFile`；解析不到或不属于当前用户则整条请求拒绝，不进入处理。这条取代旧的「地址形状 + 同会话保存过」校验（ADR 0006 / 运行时越权读盘的防线随之从「校验地址」变成「校验文件归属」）。
  - 若保留「所选模型不支持图片则拒绝图片」的现有行为，改为按引用文件的类型（`HostedFileContent.MediaType` 或 `ConversationFile.MimeType`）判断。
- **会话详情 / 事件查询**：`ConversationMessageEventItemDto` 去掉 `Sequence` 与 `Duration`；事件顺序由服务端按 `CreationTime, Id` 排好后返回。SSE 推送的事件负载同步去掉这两个字段。

### 发送时的处理（`ConversationCommandHandler.SendAsync`）

- 建助手消息（现状不变）。
- 从内容数组取出所有 `HostedFileContent.FileId`，查出对应 `ConversationFile`，**同时补 `ConversationId` 和 `ConversationMessageId`**（只补消息 Id 会让新会话先上传的那批文件 `ConversationId` 为空，删会话时按会话 Id 查不到、磁盘文件删不掉）。
- 把用户这一轮的输入内容（文字 + `HostedFileContent` 引用，**原样、不解析**）存成这条消息的第一个事件。事件里存引用而非解析结果，解析规则将来变化不必回刷历史数据（ADR 0006）。
- 会话标题：取第一条文字；没有文字时取第一个引用文件的文件名（现状 `TitleOf` 从 `DataContent.Name` 取名，改为从 `HostedFileContent.Name` 或对应 `ConversationFile.Name` 取）。

### 运行时解析（`FileContentChatClient` + `ConversationFileContentBuilder`）

- `FileContentChatClient` 交给模型前的转换：从「认 `UriContent` 且地址含文件访问路径」改为「认 `HostedFileContent`」。命中后按 `FileId` 查出 `ConversationFile`，交给 builder 解析；同一次处理过程内同一文件只解析一次（沿用现有按 key 缓存）。
- builder 的入参从 `UriContent` 改为能拿到 `ConversationFile`（或其存储路径 + 文件名 + 类型）的形式。存储路径来自可信的数据库记录，不再需要「解析地址形状」那步；读盘前仍用现有的 `TryGetLocalPath` 把路径围栏在存储根内。
- **解析分类**（`CONTEXT.md`「解析」口径，PDF 归入「能读成文字」）：
  - 能读成文字的：文本类扩展名、`.pdf`、`.docx` → 提取文字 → 包成 `<file name="文件名">正文</file>` 的 `TextContent` 交给模型。提取文字超过长度上限时只取前面一部分，并在标记内注明被截断（上限沿用现状初始值，待确认）。
  - 图片、音频：以文件本身交给模型，即 `DataContent`；图片保留 `ImageDelivery` 配置——`UriContent` 时把模型服务商可访问的完整地址交给模型，否则读成 `DataContent`。
  - 其余读不出内容的（未知二进制等）：只把文件名和类型告诉模型、说明读不了，不塞无用的 `DataContent` 字节。
- 事件的存/取排序：`ConversationChatHistoryProvider.LoadAsync`、事件查询、`ConversationProcessor` 里取第一条输入、按 `CallId` 找待确认的工具调用，全部从 `OrderBy(Sequence)` 改为 `OrderBy(CreationTime).ThenBy(Id)`（ADR 0007）。写入仍由 `ConversationChatHistoryProvider.StoreChatHistoryAsync` 经事件仓储逐条追加，不引入聚合根 `AddEvent`。

### 删除会话

- 现状按 `ConversationId` 查出会话文件、删记录并在事务提交后删磁盘文件，不变；前提是发送时已把 `ConversationId` 补齐（见上）。

### 前端

- **选文件即上传**：选入/拖入/粘贴文件后立刻调上传接口，拿到 `ConversationFileDto`（含 Id），在输入框上方显示成带文件名的卡片、可移除；不再把文件读成 base64 塞进发送请求。
- **发送带引用**：发送时把每个已上传文件转成 `HostedFileContent { FileId, Name, MediaType }` 放进内容数组（swagger 生成的类型），连同文字一起提交。
- **消息下的文件展示与下载**：事件里的文件现在是 `HostedFileContent`（引用），不再是 `UriContent`（地址）；前端渲染消息下的文件、点文件名下载，改用文件 Id 拼文件访问地址，而不是直接读事件里的 Uri。
- 断线恢复：前端不再依赖事件序号，直接按接口/流返回的顺序渲染。

## Testing Decisions

好的测试只断言外部可观察的行为：接口的请求与响应、数据库里留下的数据、假模型收到的请求内容、SSE 推送的事件；不断言内部调用了哪个类或方法。

**唯一接缝**：沿用现有的 HTTP 宿主测试（`ServiceOpenTestHost` + 按脚本回复的假模型 `host.ChatFactory`），即 `ConversationHttpTests` 那套。这是最高的接缝，上传、发送、文件解析、事件排序、工具审批链路都能从这里观察到，不新增接缝。

需要覆盖/改写的外部行为：

- **上传**：不带会话上传返回记录、`ConversationId`/`ConversationMessageId` 为空；带会话上传挂上会话 Id；多文件各返回一条、各自存盘（现有三个上传用例基本可保留）。
- **发送引用文件**：先上传拿到 Id，再用 `HostedFileContent{FileId}` 发送；断言假模型收到的请求里，文本类/PDF 文件被解析成 `<file name="…">…</file>` 文字、图片按配置成为 `DataContent`；断言会话详情里第一个用户事件保留的是文件引用（`HostedFileContent`），不是解析结果。
- **关联落库**：发送后 `ConversationFile` 的 `ConversationId` 与 `ConversationMessageId` 都被补上；删会话后磁盘文件消失（下载返回 404）。
- **越权引用**：`FileId` 指向不属于当前用户的文件时，发送被拒绝。
- **事件排序无序号**：会话详情 / 事件查询 / SSE 返回的事件按发生顺序排列，负载里没有 `Sequence`、`Duration`；工具「调用—结果」仍按顺序配对（现有 `ToolCall_WithoutApproval_RunsAndAppendsEventsInOrder`、审批相关用例改为不依赖 `Sequence`/`Duration` 断言）。
- **需要改写的旧用例**：`Send_TextFile_...`、`Send_ImageToModelWithoutImageSupport_...`、`Delete_ConversationRemovesFilesFromDisk`、`Send_WithFileAddressOutsideStorageOrNotOwned_...`、`Stream_OfFinishedMessage_...`（断言 `"sequence":2`）、以及所有断言 `Events[i].Duration` 的地方，都要改成新口径（文件走上传 + `HostedFileContent`，事件不带序号与耗时）。

流式显示、文件卡片交互、断线重连恢复由浏览器手动走查；需要真实模型才能判断的解析质量（PDF/Word 提取效果）走查抽查。

## Out of Scope

- **重新生成**：`Supersede` / `SupersededByMessageId` 机制本次不动；重新生成将由后续单独提案、做成独立接口。
- 发送消息时内联提交文件字节（`DataContent`）：被「先上传、再按 `HostedFileContent` 引用」取代，不再是文件进入系统的途径。
- 上传后未发送的孤儿文件回收：沿用既有先例，不回收，记为已知项（ADR 0006）。
- 对象存储、多成员会话、历史会话搜索、移动端适配（同 spec 0003）。

## Further Notes

- 本次是重构，落地时要顺着「实体 → EF 配置 → 迁移 → 用例 → 端点 → DTO → 运行时 → 测试」整条链自查，别只改被点名的一层（例如删了事件 `Sequence` 就要同步改 EF 索引、所有 `OrderBy(Sequence)`、DTO、SSE 负载和测试断言）。
- 读侧映射一律 Mapster；`ConversationFile` 升根后按项目规矩检查它的用例/端点/DTO 目录归置是否仍随会话聚合（它没有独立的增删改查端点，只有上传接口，归置维持现状即可，不强行拆目录）。
- 工作区当前处于重构中途、编译不过（实体删了 `Sequence`/`Duration` 但 EF 配置、运行时、DTO、测试仍在用），本 spec 的实现需一次性把这条链补齐到可编译、测试通过。
