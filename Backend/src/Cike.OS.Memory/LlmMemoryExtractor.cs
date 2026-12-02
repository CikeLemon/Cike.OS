using System.Globalization;
using Cike.Core.DependencyInjection;
using Cike.OS.Domain.Shared.Enums;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace Cike.OS.Memory;

/// <summary>
/// 基于 LLM 结构化输出的事实提取：把区间内的对话与已有条目交给模型，按 Mem0 的增 / 改 / 删比对模式输出变更。
/// 模型给出的非法项（操作 / 类型对不上、内容为空或超长）直接跳过，不抛错。
/// </summary>
public sealed class LlmMemoryExtractor(IOptions<MemoryOptions> options) : IMemoryExtractor, ISingletonDependency
{
    private const string Instructions = """
        你是一个记忆整理器。任务：从下面这段对话中提取值得跨会话长期记住的内容，并与已有记忆比对，输出变更列表。
        记忆类型（type）只有四种：
        - fact：关于用户或项目的事实
        - feedback：用户给出的纠正，以及用户确认过的做法
        - user：用户的角色、偏好
        - project：进行中的工作、决定、截止时间

        规则：
        1. 只提取对未来对话有用的内容。跳过寒暄、一次性的任务细节、能从系统设置推导出来的东西、对话里的临时上下文。
        2. 与已有记忆矛盾时：信息变了用 update（existingId 填旧条目的 id，content 写新内容）；旧条目已完全失效用 delete（existingId 填旧条目的 id，content 留空）。不要新旧并存。
        3. 全新的内容用 add，不带 existingId。
        4. 一条记忆一句话，第三人称，自包含（不要写「他说」「上面提到的」）。
        5. 没有值得记的内容就返回空的 changes。宁可少记，不要多记。
        输出 JSON：{"changes":[{"operation":"add|update|delete","type":"fact|feedback|user|project","content":"...","existingId":null}]}
        """;

    public async Task<List<MemoryChange>> ExtractAsync(
        IChatClient chatClient,
        MemoryScope scope,
        IReadOnlyList<ChatMessage> messages,
        IReadOnlyList<MemorySnapshot> existing,
        CancellationToken cancellationToken = default)
    {
        if (messages.Count == 0)
        {
            return [];
        }

        var response = await chatClient.GetResponseAsync<MemoryExtractionResult>(
            BuildPrompt(messages, existing),
            cancellationToken: cancellationToken);

        var maxContentLength = options.Value.MaxContentLength;
        return (response.Result?.Changes ?? [])
            .Select(change => ToChange(change, maxContentLength))
            .Where(change => change != null)
            .Select(change => change!)
            .ToList();
    }

    private static List<ChatMessage> BuildPrompt(IReadOnlyList<ChatMessage> messages, IReadOnlyList<MemorySnapshot> existing)
    {
        var transcript = string.Join("\n", messages.Select(message => $"{message.Role}: {message.Text}"));
        var existingText = existing.Count == 0
            ? "（暂无）"
            : string.Join("\n", existing.Select(snapshot => $"- id={snapshot.Id.ToString(CultureInfo.InvariantCulture)} [{snapshot.Type.ToString().ToLowerInvariant()}] {snapshot.Content}"));

        return
        [
            new ChatMessage(ChatRole.System, Instructions),
            new ChatMessage(ChatRole.User, $"## 已有记忆\n{existingText}\n\n## 本段对话\n{transcript}"),
        ];
    }

    private static MemoryChange? ToChange(MemoryExtractionChange change, int maxContentLength)
    {
        var operation = change.Operation.Trim().ToLowerInvariant() switch
        {
            "add" => MemoryChangeOperation.Add,
            "update" => MemoryChangeOperation.Update,
            "delete" => MemoryChangeOperation.Delete,
            _ => (MemoryChangeOperation?)null,
        };

        if (operation is null
            || !Enum.TryParse<MemoryType>(change.Type.Trim(), ignoreCase: true, out var type)
            || !Enum.IsDefined(type))
        {
            return null;
        }

        // 改 / 删必须指向一条已有记忆；新增与改写必须有内容
        if (operation is MemoryChangeOperation.Update or MemoryChangeOperation.Delete && change.ExistingId is null)
        {
            return null;
        }

        var content = change.Content?.Trim() ?? string.Empty;
        if ((operation != MemoryChangeOperation.Delete && content.Length == 0) || content.Length > maxContentLength)
        {
            return null;
        }

        return new MemoryChange(operation.Value, type, content, change.ExistingId);
    }
}
