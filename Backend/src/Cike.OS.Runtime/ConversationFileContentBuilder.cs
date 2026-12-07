using Cike.Core.DependencyInjection;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using UglyToad.PdfPig;
using DocumentFormat.OpenXml.Packaging;

namespace Cike.OS.Runtime;

/// <summary>
/// 把一个会话文件变成交给模型的内容，按类型分三种处理：
/// 图片按配置以内容或地址交给模型；文本类文件、PDF、Word 提取文字；其他格式只告诉模型文件名。
/// 标记接口自动注册。
/// </summary>
public sealed class ConversationFileContentBuilder(IConversationFileStorage fileStorage, IOptions<RuntimeOptions> options) : ISingletonDependency
{
    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".csv", ".json", ".xml", ".log", ".yml", ".yaml", ".html", ".htm", ".sql", ".cs", ".ts", ".js", ".py", ".java", ".go", ".rs", ".sh", ".ps1", ".toml", ".ini", ".cfg", ".env",
    };

    public async Task<List<AIContent>> BuildAsync(UriContent file, CancellationToken ct = default)
    {
        var fileName = file.AdditionalProperties?.TryGetValue("filename", out var stored) == true && stored is string storedName ? storedName : string.Empty;
        var mediaType = file.MediaType ?? string.Empty;

        // 地址来自请求或已保存的消息，可能被改成指向别处：只认本服务生成的形状，并确认磁盘路径在存储根目录里
        if (!fileStorage.TryParseStoragePath(file.Uri.OriginalString, out var storagePath)
            || !fileStorage.TryGetLocalPath(storagePath, out var fullPath))
        {
            return [new TextContent($"文件「{fileName}」的地址无效，你无法读取它的内容。请直接告诉用户你读不了这个文件。")];
        }

        var name = fileName.Length > 0 ? fileName : Path.GetFileName(storagePath);

        if (mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            if (options.Value.ImageDelivery == ImageDelivery.UriContent)
            {
                // 把图片地址交给模型时，地址必须是模型服务商能访问的完整地址
                return [file.Uri.IsAbsoluteUri ? file : new UriContent(fileStorage.GetAccessUri(storagePath), mediaType) { AdditionalProperties = file.AdditionalProperties }];
            }

            var image = new DataContent(await File.ReadAllBytesAsync(fullPath, ct), mediaType) { Name = name };
            return [image];
        }

        if (mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase) || TextExtensions.Contains(Path.GetExtension(name)))
        {
            var text = await File.ReadAllTextAsync(fullPath, ct);
            return [new TextContent(WithHeader(name, text))];
        }

        switch (Path.GetExtension(name).ToLowerInvariant())
        {
            case ".pdf":
                return [new TextContent(WithHeader(name, ExtractPdf(await File.ReadAllBytesAsync(fullPath, ct))))];
            case ".docx":
                return [new TextContent(WithHeader(name, ExtractDocx(fullPath)))];
            default:
                return [new TextContent($"用户上传了文件「{name}」（类型 {mediaType}），你无法读取它的内容。如果需要其中的信息，请直接告诉用户你读不了这个文件。")];
        }
    }

    private string WithHeader(string name, string text)
    {
        var limit = options.Value.ExtractedTextMaxLength;
        var truncated = text.Length > limit;
        var body = truncated ? text[..limit] : text;
        var note = truncated ? Environment.NewLine + "（文件内容过长，这里只给出了前面一部分。）" : string.Empty;
        return $"以下是文件「{name}」的内容：{Environment.NewLine}{body}{note}";
    }

    private static string ExtractPdf(byte[] bytes)
    {
        using var document = PdfDocument.Open(bytes);
        return string.Join(Environment.NewLine, document.GetPages().Select(x => x.Text));
    }

    private static string ExtractDocx(string path)
    {
        using var document = WordprocessingDocument.Open(path, false);
        return string.Concat(document.MainDocumentPart!.Document.Body!.Descendants<DocumentFormat.OpenXml.Wordprocessing.Text>().Select(x => x.Text));
    }
}
