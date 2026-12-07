using System.Text.Json;
using System.Text.RegularExpressions;
using Cike.Core.DependencyInjection;
using Cike.OS.Domain.Shared.Enums;
using Microsoft.Extensions.AI;

namespace Cike.OS.Memory;

/// <summary>
/// 用模型做抽取：把这一轮对话和用户现有记忆交给模型，让它以 JSON 给出要新增、改写、作废的条目。
/// 模型只负责语义判断（什么值得记、属于哪一类、与旧记忆是否重复或冲突），解析与去敏由工程侧完成。
/// 标记接口自动注册。
/// </summary>
public sealed partial class LlmMemoryExtractor : IMemoryExtractor, ISingletonDependency
{
    private const string Instruction = """
        你负责维护一个助手对用户的长期记忆。下面是「这一轮对话」和「用户现有记忆」。
        请判断这一轮对话之后，哪些记忆需要新增、改写或作废。

        只记跨会话仍然成立、会影响以后回答的事实，分四类：
        - user：用户的身份、习惯、喜好
        - feedback：用户纠正过的、以后都要照做的做法
        - project：用户在做的事的稳定背景
        - reference：东西在哪里（文档、系统、地址）
        不要记：只在这一轮成立的需求或任务进度、工具返回的内容、密钥 / 密码 / 令牌、寒暄。

        规则：
        - 新记忆与某条现有记忆表达同一件事：若内容一致则不输出；若内容不同（被更新或冲突）则输出 update，带那条记忆的 id。
        - 现有记忆被这一轮对话明确否定：输出 retire，带它的 id。
        - importance 为 1 到 10 的整数，越稳定、越影响回答越高。

        只输出一个 JSON 数组，不要任何解释，格式：
        [{"action":"add","id":null,"type":"user","content":"…","importance":5},
         {"action":"update","id":12,"type":"feedback","content":"…","importance":8},
         {"action":"retire","id":7,"type":"user","content":"","importance":0}]
        没有任何变更时输出 []。

        用户现有记忆：
        {0}

        这一轮对话：
        {1}
        """;

    public async Task<List<MemoryChange>> ExtractAsync(
        IReadOnlyList<MemoryEntryView> existing,
        string transcript,
        IChatClient chatClient,
        CancellationToken ct = default)
    {
        var existingText = existing.Count == 0
            ? "（无）"
            : string.Join("\n", existing.Select(x => $"{{\"id\":{x.Id},\"type\":\"{x.Type.ToString().ToLowerInvariant()}\",\"content\":\"{x.Content}\"}}"));
        // 提示词里有 JSON 示例的花括号，不能走 string.Format，按字面替换占位符
        var prompt = Instruction.Replace("{0}", existingText, StringComparison.Ordinal).Replace("{1}", transcript, StringComparison.Ordinal);
        var response = await chatClient.GetResponseAsync(prompt, cancellationToken: ct);
        return Parse(response.Text, existing);
    }

    /// <summary>解析模型输出的 JSON 数组；解析不了的条目跳过，不因为格式问题丢掉整批结果。</summary>
    internal static List<MemoryChange> Parse(string? json, IReadOnlyList<MemoryEntryView> existing)
    {
        var changes = new List<MemoryChange>();
        if (string.IsNullOrWhiteSpace(json))
        {
            return changes;
        }

        var start = json.IndexOf('[');
        var end = json.LastIndexOf(']');
        if (start < 0 || end <= start)
        {
            return changes;
        }

        try
        {
            using var document = JsonDocument.Parse(json[start..(end + 1)]);
            var knownIds = existing.Select(x => x.Id).ToHashSet();

            foreach (var element in document.RootElement.EnumerateArray())
            {
                if (!TryReadChange(element, knownIds, out var change))
                {
                    continue;
                }

                changes.Add(change);
            }
        }
        catch (JsonException)
        {
            // 模型没有按 JSON 输出：这一轮不产生记忆变更
        }

        return changes;
    }

    private static bool TryReadChange(JsonElement element, HashSet<long> knownIds, out MemoryChange change)
    {
        change = null!;
        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var action = element.TryGetProperty("action", out var actionElement) ? actionElement.GetString() : null;
        var content = Redact(element.TryGetProperty("content", out var contentElement) ? contentElement.GetString() : null);
        var type = Enum.TryParse<MemoryType>(element.TryGetProperty("type", out var typeElement) ? typeElement.GetString() : null, ignoreCase: true, out var parsedType)
            ? parsedType
            : MemoryType.User;
        var importance = element.TryGetProperty("importance", out var importanceElement) && importanceElement.ValueKind == JsonValueKind.Number && importanceElement.TryGetInt32(out var parsedImportance)
            ? Math.Clamp(parsedImportance, 1, 10)
            : 5;

        // 新增条目的 id 按约定输出 null
        long? id = element.TryGetProperty("id", out var idElement) && idElement.ValueKind == JsonValueKind.Number ? idElement.GetInt64() : null;

        switch (action?.ToLowerInvariant())
        {
            case "add" when !string.IsNullOrWhiteSpace(content):
                change = new MemoryChange(MemoryRevisionAction.Add, null, type, content, importance);
                return true;
            case "update" when id is not null && knownIds.Contains(id.Value) && !string.IsNullOrWhiteSpace(content):
                change = new MemoryChange(MemoryRevisionAction.Update, id, type, content, importance);
                return true;
            case "retire" when id is not null && knownIds.Contains(id.Value):
                change = new MemoryChange(MemoryRevisionAction.Retire, id, type, string.Empty, 0);
                return true;
            default:
                return false;
        }
    }

    /// <summary>去敏：密钥、密码、令牌一律不进记忆，命中时把整条内容作废。</summary>
    internal static string? Redact(string? content)
    {
        if (content is null)
        {
            return null;
        }

        return SecretPattern().IsMatch(content) ? null : content;
    }

    [GeneratedRegex(@"(sk-[A-Za-z0-9]{16,}|api[_-]?key\s*[:=]\s*\S+|password\s*[:=]\s*\S+|token\s*[:=]\s*\S+|bearer\s+[A-Za-z0-9._-]{16,})", RegexOptions.IgnoreCase)]
    private static partial Regex SecretPattern();
}
