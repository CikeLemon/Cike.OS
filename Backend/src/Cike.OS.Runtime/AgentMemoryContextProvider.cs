using Cike.OS.Memory;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cike.OS.Runtime;

/// <summary>
/// 记忆上下文提供者（MAF <see cref="AIContextProvider"/>，每个 Agent 装配时按作用域 new 一个）：
/// 调模型前注入「常驻块（偏好 / 纠正类条目）+ 语义检索 + 情景检索」，以 system 角色追加以免被压缩截断，常驻块在前作为稳定前缀；
/// 调模型后把本轮的用户 / 助手文本写进情景记忆。不在这里触发事实提取（由应用层用例发后台事件）。
/// </summary>
public sealed class AgentMemoryContextProvider(
    MemoryScope scope,
    IEpisodicMemoryStore episodicStore,
    IMemoryVectorIndex semanticIndex,
    IMemoryEntryStore entryStore,
    IOptions<MemoryOptions> options,
    ILogger<AgentMemoryContextProvider>? logger = null)
    : AIContextProvider(null, null)
{
    protected override async ValueTask<AIContext> ProvideAIContextAsync(InvokingContext context, CancellationToken cancellationToken = default)
    {
        // 只拿调用方传进来的用户输入做检索词，不拿历史与别的提供者注入的消息
        var input = string.Join("\n", context.AIContext.Messages?
            .Where(message => message.GetAgentRequestMessageSourceType() == AgentRequestMessageSourceType.External)
            .Select(message => message.Text) ?? []);
        if (string.IsNullOrWhiteSpace(input))
        {
            return new AIContext();
        }

        var settings = options.Value;
        var lines = new List<string>();

        // 常驻块：偏好 / 纠正类条目，先按条数截，再按字符截
        var resident = await entryStore.GetResidentAsync(scope, settings.ResidentMaxCount, cancellationToken);
        var chars = 0;
        var residentLines = new List<string>();
        foreach (var snapshot in resident)
        {
            if (chars + snapshot.Content.Length > settings.ResidentMaxChars && residentLines.Count > 0)
            {
                break;
            }

            residentLines.Add($"- {snapshot.Content}");
            chars += snapshot.Content.Length;
        }

        if (residentLines.Count > 0)
        {
            lines.Add("## 关于该用户的长期记忆（偏好与纠正）");
            lines.AddRange(residentLines);
        }

        // 语义检索补与当前输入相关的其它条目（事实 / 进行中），与常驻块去重
        var seen = new HashSet<string>(resident.Select(x => x.Content), StringComparer.Ordinal);
        var semantic = await semanticIndex.SearchAsync(scope, input, settings.SemanticRecallTopK, cancellationToken);
        var semanticLines = semantic
            .Where(hit => seen.Add(hit.Text))
            .Select(hit => $"- {hit.Text}")
            .ToList();
        if (semanticLines.Count > 0)
        {
            lines.Add("## 相关记忆");
            lines.AddRange(semanticLines);
        }

        // 情景检索：之前会话里相关的原话
        var episodic = await episodicStore.SearchAsync(scope, input, settings.RecallTopK, cancellationToken);
        if (episodic.Count > 0)
        {
            lines.Add("## 相关的历史对话片段");
            lines.AddRange(episodic.Select(hit => $"- {hit.Text}"));
        }

        if (lines.Count == 0)
        {
            return new AIContext();
        }

        return new AIContext
        {
            Messages = [new ChatMessage(ChatRole.System, string.Join("\n", lines))],
        };
    }

    protected override async ValueTask StoreAIContextAsync(InvokedContext context, CancellationToken cancellationToken = default)
    {
        // 基类 InvokedCoreAsync 在运行失败时已经直接返回。请求侧只取本轮外部输入（完整请求里带着历史轮次，全存会每轮重复写）；响应侧取全部回复
        var messages = context.RequestMessages
            .Where(message => message.GetAgentRequestMessageSourceType() == AgentRequestMessageSourceType.External)
            .Concat(context.ResponseMessages ?? [])
            .Where(message => message.Role == ChatRole.User || message.Role == ChatRole.Assistant)
            .Select(message => new EpisodicMessage(Guid.NewGuid().ToString("N"), message.Text ?? string.Empty))
            .Where(message => !string.IsNullOrWhiteSpace(message.Text))
            .ToList();

        if (messages.Count == 0)
        {
            return;
        }

        try
        {
            await episodicStore.AppendAsync(scope, messages, cancellationToken);
        }
        catch (Exception exception)
        {
            // 情景写入失败不影响本轮回答
            logger?.LogWarning(exception, "写入情景记忆失败，本轮回答不受影响。");
        }
    }
}
