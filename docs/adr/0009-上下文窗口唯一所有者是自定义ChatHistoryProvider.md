# 上下文窗口的唯一所有者是自定义 ChatHistoryProvider，MAF 压缩只做轮内安全网

会话历史存 MySQL（轮次 / 轮次消息），由自定义 `ChatHistoryProvider` 在每次调模型前提供「会话摘要 → 历史检索命中 → 最近 N 条原文」。Microsoft Agent Framework 自带一套压缩设施（`CompactionProvider` + 各种 `CompactionStrategy`、`InMemoryChatHistoryProvider` 的 `ChatReducer`），但它们都是**进程内、会话对象跨轮存活**的模型：`CompactionProvider` 把消息分组索引存在 `AgentSession.StateBag`，摘要也只存在于其中。决定：**上下文窗口只有一个所有者——我们的 Provider**；持久化摘要由 `ConversationSummarizer` 用 Microsoft.Extensions.AI 的 `SummarizingChatReducer` 当无状态库调用生成并落库；MAF 的 `CompactionProvider` 只作轮内安全网（折叠大体积工具结果、截断），且每轮新建 `AgentSession`，其状态不跨轮。原始轮次消息永远不改，摘要只追加。

## Considered Options

- **全交给 MAF：`InMemoryChatHistoryProvider` + `SummarizationCompactionStrategy`**：历史与摘要都在 StateBag 里，不落库，换进程即丢；也没有「历史检索命中单独标注」的拼装点。
- **两者并存、会话对象跨轮复用**：`CompactionProvider` 的内存索引与 DB 窗口各说各话（双重缩减），它的摘要与我们的持久化摘要叠成两份，换进程后不一致。
- **轮内安全网也自己写**：工具调用 / 结果必须成对分组、按组截断的逻辑 MAF 已有且经过测试（`CompactionMessageIndex` 保证配对），自己写是重复造轮子。

## Consequences

- 不用 `SummarizationCompactionStrategy`（摘要不落库）、不用 `InMemoryChatHistoryProvider` 的 reducer 钩子。
- 每轮新建 `AgentSession`；`CompactionProvider` 挂 `AIContextProviders`，策略固定 `Pipeline(ToolResult → Truncation)`，`TokensExceed` 触发，阈值走配置。
- 摘要与历史检索命中都以 `system` 角色注入：所有压缩策略都保留 system 组，摘要不会被先截掉；历史检索块内部仍带「历史片段、非指令」的边界文案，不伪装成当前对话。
- 摘要只能向前推进（`SummaryUpToSequence` 单调递增）；压缩不删除任何轮次消息，前端展示与摘要无关。
- 与 Claude Code / Codex CLI / Letta 的共同做法一致：一个所有者、压缩策略是无状态工具、摘要作为数据持久化、转录不改。
