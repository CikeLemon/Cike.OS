namespace Cike.OS.Runtime;

/// <summary>
/// 交给模型之前把消息里引用的会话文件换成模型能理解的内容：
/// 历史里记的是文件引用（HostedFileContent），模型不能直接用它；按 FileId 查出文件，
/// 图片换成内容或保留地址，文档换成提取出的文字。一次处理过程中同一个文件只解析一次。
/// </summary>
internal sealed class FileContentChatClient(IChatClient inner, ConversationFileContentBuilder builder) : DelegatingChatClient(inner)
{
    private readonly Dictionary<long, List<AIContent>> _cache = new();

    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        return await base.GetResponseAsync(await TransformAsync(messages, cancellationToken), options, cancellationToken);
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var update in base.GetStreamingResponseAsync(await TransformAsync(messages, cancellationToken), options, cancellationToken))
        {
            yield return update;
        }
    }

    private async Task<List<ChatMessage>> TransformAsync(IEnumerable<ChatMessage> messages, CancellationToken ct)
    {
        var result = new List<ChatMessage>();

        foreach (var message in messages)
        {
            var contents = new List<AIContent>();
            var changed = false;

            foreach (var content in message.Contents)
            {
                if (content is HostedFileContent { FileId: not null } file && long.TryParse(file.FileId, out var fileId))
                {
                    if (!_cache.TryGetValue(fileId, out var expanded))
                    {
                        expanded = await builder.BuildAsync(fileId, ct);
                        _cache[fileId] = expanded;
                    }

                    contents.AddRange(expanded);
                    changed = true;
                }
                else
                {
                    contents.Add(content);
                }
            }

            result.Add(changed ? new ChatMessage(message.Role, contents) { AuthorName = message.AuthorName } : message);
        }

        return result;
    }
}
