# 会话文件独立上传、自成聚合根，发送消息时按 FileId 关联

会话文件由独立上传接口保存：接口把文件写到存储根、插入一条 `ConversationFile` 记录并返回它的 Id，此时它不隶属任何会话或消息。前端随后在发送消息的内容里用 `HostedFileContent`（`FileId` 指向这条记录）引用它；`SendAsync` 按 FileId 找到记录，补上 `ConversationId` 与 `ConversationMessageId`，并把用户这一轮输入（含文件引用、不解析）存成第一个消息事件。文件真正交给模型时才解析：`FileContentChatClient` 认 `HostedFileContent`、按 FileId 查出 `ConversationFile`，能读成文字的（文本类、PDF、Word）转成 `<file name="…">…</file>`，图片、音频以文件本身（DataContent）交给模型，其余读不出的只告诉模型文件名。

`ConversationFile` 是独立聚合根：它有自己的全局 Id、独立上传用例、独立 DTO，被 `FileId` 直接指认，且与消息之间没有必须同一事务一致的不变量（先上传、后关联，两次写入不在一个事务里）；新会话时文件甚至先于会话存在，因此不可能是任何聚合的子实体。

## Considered Options

- 文件随发送消息请求一起提交（spec 0003 早期方案，把「独立上传会产生垃圾文件」当作否决理由）：垃圾文件从来不是有效的否决依据——项目已有先例（技能包上传）是孤儿文件不回收、记为已知项。
- 上传只存盘返回链接、不写记录，发送时才在同事务插入：记录与磁盘文件分两步写，回滚或未发送都会留下无主文件，并不比先插记录更干净；先插记录还让前端拿到稳定 Id 直接引用。

## Consequences

- 用户上传后不发送，磁盘文件与 `ConversationFile` 记录都会留下、不回收，记为已知项（沿用技能包先例）。
- 消息事件里存的是文件引用（`HostedFileContent`），不是解析结果；解析规则变化不需要回刷历史数据。
- `SendAsync` 必须同时补 `ConversationId` 和 `ConversationMessageId`，否则删会话时按 `ConversationId` 查文件会漏掉新会话先上传的那批，磁盘文件删不掉。
