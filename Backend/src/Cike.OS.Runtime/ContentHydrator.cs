namespace Cike.OS.Runtime;

/// <summary>
/// 文件水合：把消息里对会话文件的引用（<c>cikefile://{fileId}</c>，<see cref="UriContent"/>）换成真实字节
/// （发给模型的 DataContent 必须带字节），图片与文档一视同仁；本轮与窗口里的历史消息走同一个入口。
/// </summary>
public sealed class ContentHydrator(IConversationFileStorage storage) : ITransientDependency
{
    public const string Scheme = "cikefile";

    /// <summary>消息里对会话文件的引用：落库存 URI、不存字节；发给模型前由 <see cref="HydrateAsync"/> 换成字节。</summary>
    public static UriContent FileRef(long fileId, string mediaType) => new(new Uri($"{Scheme}://{fileId}"), mediaType);

    public static bool TryGetFileId(AIContent content, out long fileId)
    {
        fileId = 0;
        if (content is not UriContent { Uri: var uri } || !uri.Scheme.Equals(Scheme, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return long.TryParse(uri.Host, out fileId);
    }

    public async Task<ChatMessage> HydrateAsync(ChatMessage message, IReadOnlyDictionary<long, ConversationFile> files, CancellationToken cancellationToken = default)
    {
        var contents = new List<AIContent>(message.Contents.Count);
        foreach (var content in message.Contents)
        {
            if (TryGetFileId(content, out var fileId) && files.TryGetValue(fileId, out var file))
            {
                await using var stream = storage.Open(file.StoragePath);
                using var buffer = new MemoryStream();
                await stream.CopyToAsync(buffer, cancellationToken);
                contents.Add(new DataContent(buffer.ToArray(), file.MimeType) { Name = file.Name });
                continue;
            }

            contents.Add(content);
        }

        return new ChatMessage(message.Role, contents) { MessageId = message.MessageId, AuthorName = message.AuthorName };
    }

    public async Task<IReadOnlyList<ChatMessage>> HydrateAsync(IReadOnlyList<ChatMessage> messages, IReadOnlyDictionary<long, ConversationFile> files, CancellationToken cancellationToken = default)
    {
        var result = new List<ChatMessage>(messages.Count);
        foreach (var message in messages)
        {
            result.Add(await HydrateAsync(message, files, cancellationToken));
        }

        return result;
    }
}
