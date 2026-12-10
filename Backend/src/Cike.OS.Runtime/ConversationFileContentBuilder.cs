using UglyToad.PdfPig;
using DocumentFormat.OpenXml.Packaging;

namespace Cike.OS.Runtime;

/// <summary>
/// 把一个会话文件变成交给模型的内容，按类型分三种处理：
/// 文本类文件、PDF、Word 提取文字包成 &lt;file&gt; 标记；图片、音频以文件本身（或按配置以地址）交给模型；
/// 其他格式只告诉模型文件名。文件按 Id 从库里查出，存储路径可信。标记接口自动注册（Scoped：要按 Id 查库）。
/// </summary>
public sealed class ConversationFileContentBuilder(
    IReadOnlyRepository<ConversationFile, long> files,
    IFileStorage fileStorage,
    IOptions<RuntimeOptions> options) : IScopedDependency
{
    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".csv", ".json", ".xml", ".log", ".yml", ".yaml", ".html", ".htm", ".sql", ".cs", ".ts", ".js", ".py", ".java", ".go", ".rs", ".sh", ".ps1", ".toml", ".ini", ".cfg", ".env",
    };

    public async Task<List<AIContent>> BuildAsync(long fileId, CancellationToken ct = default)
    {
        // 租户过滤已随当前处理过程的租户上下文生效：查不到就说明它不存在或不属于这个租户
        var file = await files.FindAsync(fileId, ct);
        if (file is null)
        {
            return [new TextContent("消息里引用的文件不存在或你无权访问它。请直接告诉用户你读不了这个文件。")];
        }

        var name = file.Name;
        var mediaType = file.MimeType;

        if (mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            if (options.Value.ImageDelivery == ImageDelivery.UriContent)
            {
                // 把图片地址交给模型时，地址必须是模型服务商能访问的完整地址
                return [new UriContent(new Uri(await fileStorage.GetAccessUrlAsync(file.StoragePath, ct), UriKind.RelativeOrAbsolute), mediaType)];
            }

            return [new DataContent(await fileStorage.GetBytesAsync(file.StoragePath, ct), mediaType) { Name = name }];
        }

        if (mediaType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
        {
            return [new DataContent(await fileStorage.GetBytesAsync(file.StoragePath, ct), mediaType) { Name = name }];
        }

        if (mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase) || TextExtensions.Contains(Path.GetExtension(name)))
        {
            var text = await fileStorage.GetTextAsync(file.StoragePath, ct);
            return [new TextContent(WithFileTag(name, text))];
        }

        switch (Path.GetExtension(name).ToLowerInvariant())
        {
            case ".pdf":
                return [new TextContent(WithFileTag(name, ExtractPdf(await fileStorage.GetBytesAsync(file.StoragePath, ct))))];
            case ".docx":
                return [new TextContent(WithFileTag(name, ExtractDocx(await fileStorage.GetBytesAsync(file.StoragePath, ct))))];
            default:
                return [new TextContent($"用户上传了文件「{name}」（类型 {mediaType}），你无法读取它的内容。如果需要其中的信息，请直接告诉用户你读不了这个文件。")];
        }
    }

    private string WithFileTag(string name, string text)
    {
        var limit = options.Value.ExtractedTextMaxLength;
        var truncated = text.Length > limit;
        var body = truncated ? text[..limit] : text;
        var note = truncated ? Environment.NewLine + "（文件内容过长，这里只给出了前面一部分。）" : string.Empty;
        return $"<file name=\"{name}\">{Environment.NewLine}{body}{note}{Environment.NewLine}</file>";
    }

    private static string ExtractPdf(byte[] bytes)
    {
        using var document = PdfDocument.Open(bytes);
        return string.Join(Environment.NewLine, document.GetPages().Select(x => x.Text));
    }

    private static string ExtractDocx(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        return string.Concat(document.MainDocumentPart!.Document.Body!.Descendants<DocumentFormat.OpenXml.Wordprocessing.Text>().Select(x => x.Text));
    }
}
