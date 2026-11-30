namespace Cike.OS.Runtime;

/// <summary>会话摘要：窗口 + 旧摘要超过阈值时，把最旧的一半轮次连同旧摘要交给模型生成新摘要；只取文本内容。</summary>
public sealed class ConversationSummarizer(IOptions<ConversationRuntimeOptions> options) : ITransientDependency
{
    /// <summary>粗估 token：中英混合按每 2 个字符 1 个 token；可替换为真实 tokenizer。</summary>
    public static int EstimateTokens(string? text) => string.IsNullOrEmpty(text) ? 0 : text.Length / 2;

    public bool ShouldSummarize(IReadOnlyList<HistoryTurn> history, string? summary)
    {
        var tokens = EstimateTokens(summary);
        foreach (var turn in history)
        {
            tokens += turn.Messages.Sum(x => EstimateTokens(TextOf(x)));
        }

        // 至少两轮才分得开「最旧一半」
        return history.Count >= 2 && tokens > options.Value.SummaryThresholdTokens;
    }

    public async Task<SummaryUpdate?> SummarizeAsync(IChatClient chatClient, IReadOnlyList<HistoryTurn> history, string? summary, CancellationToken cancellationToken = default)
    {
        if (!ShouldSummarize(history, summary))
        {
            return null;
        }

        var cut = history.Count / 2;
        var older = history.Take(cut).ToList();
        var transcript = string.Join("\n", older.SelectMany(turn => turn.Messages.Select(Format)));
        var previous = string.IsNullOrWhiteSpace(summary) ? "（无）" : summary;
        var prompt =
            $"""
             你在维护一段对话的滚动摘要。请把「此前摘要」与「较早的对话」合并成一份新的摘要，供后续对话参考：
             保留用户的目标、关键事实、决定与未完成事项；去掉寒暄与重复；直接输出摘要正文，不要加标题或解释。

             <previous-summary>
             {previous}
             </previous-summary>

             <earlier-conversation>
             {transcript}
             </earlier-conversation>
             """;

        var response = await chatClient.GetResponseAsync(prompt, cancellationToken: cancellationToken);
        var text = string.Concat(response.Messages.SelectMany(x => x.Contents).OfType<TextContent>().Select(x => x.Text));
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return new SummaryUpdate(text.Trim(), older[^1].Sequence);
    }

    /// <summary>消息的纯文本（含工具调用的简述），思考内容不进摘要。</summary>
    public static string TextOf(ChatMessage message) =>
        string.Join("\n", message.Contents.Select(content => content switch
        {
            TextContent text => text.Text,
            FunctionCallContent call => $"[调用工具 {call.Name}]",
            FunctionResultContent result => $"[工具 {result.CallId} 返回]",
            _ => string.Empty,
        }).Where(x => x.Length > 0));

    private static string Format(ChatMessage message) => $"{message.Role.Value}: {TextOf(message)}";
}
