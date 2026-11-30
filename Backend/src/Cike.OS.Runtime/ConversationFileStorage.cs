using Microsoft.Extensions.Options;
using UglyToad.PdfPig;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Cike.OS.Runtime;

/// <summary>会话文件存储选项，绑定配置节 ConversationStorage。</summary>
public sealed class ConversationFileStorageOptions
{
    public const string SectionName = "ConversationStorage";

    /// <summary>物理存储根目录（相对于进程工作目录或绝对路径）。</summary>
    public string RootPath { get; set; } = "data/conversations";

    /// <summary>单个文件上限（字节）；类型不限。</summary>
    public long MaxUploadBytes { get; set; } = 30L * 1024 * 1024;
}

/// <summary>会话文件存储：路径以 <c>{tenantId}/{yyyyMM}/{fileId}{ext}</c> 标识，物理位置不外露。</summary>
public interface IConversationFileStorage
{
    Task<string> SaveAsync(Stream content, long tenantId, long fileId, string fileName, CancellationToken cancellationToken = default);

    Stream Open(string storagePath);

    void Delete(string storagePath);
}

public sealed class LocalConversationFileStorage(IOptions<ConversationFileStorageOptions> options, ILogger<LocalConversationFileStorage> logger) : IConversationFileStorage, ISingletonDependency
{
    public async Task<string> SaveAsync(Stream content, long tenantId, long fileId, string fileName, CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(fileName);
        if (extension.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || extension.Length > 16)
        {
            extension = string.Empty;
        }

        var relative = Path.Combine(tenantId.ToString(), DateTime.UtcNow.ToString("yyyyMM"), $"{fileId}{extension}");
        var physical = Resolve(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(physical)!);
        await using var target = File.Create(physical);
        await content.CopyToAsync(target, cancellationToken);
        return relative.Replace('\\', '/');
    }

    public Stream Open(string storagePath) => File.OpenRead(Resolve(storagePath));

    public void Delete(string storagePath)
    {
        try
        {
            var physical = Resolve(storagePath);
            if (File.Exists(physical))
            {
                File.Delete(physical);
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Failed to delete conversation file: {Path}", storagePath);
        }
    }

    /// <summary>只接受落在根目录内的相对路径；含 .. 或逃出根目录的拒绝。</summary>
    private string Resolve(string storagePath)
    {
        var root = Path.GetFullPath(options.Value.RootPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var physical = Path.GetFullPath(Path.Combine(root, storagePath.Replace('\\', Path.DirectorySeparatorChar)));
        if (!physical.StartsWith(root, StringComparison.Ordinal) || storagePath.Contains("..", StringComparison.Ordinal))
        {
            throw new UserFriendlyException("会话文件路径不合法。");
        }

        return physical;
    }
}

/// <summary>文档正文提取：按扩展名分派；不能提取的类型返回 null（只告知模型文件名与大小）。</summary>
public interface IDocumentTextExtractor
{
    /// <summary>按文件名 / MIME 判断能否提取正文。</summary>
    bool CanExtract(string fileName, string mimeType);

    Task<string?> ExtractAsync(Stream content, string fileName, string mimeType, CancellationToken cancellationToken = default);
}

public sealed class DocumentTextExtractor(IOptions<ConversationRuntimeOptions> options) : IDocumentTextExtractor, ISingletonDependency
{
    private static readonly HashSet<string> PlainTextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".csv", ".json", ".html", ".htm", ".rtf", ".odt", ".epub", ".log", ".xml", ".yaml", ".yml",
    };

    public bool CanExtract(string fileName, string mimeType)
    {
        var extension = Path.GetExtension(fileName);
        return extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase)
               || extension.Equals(".docx", StringComparison.OrdinalIgnoreCase)
               || extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase)
               || extension.Equals(".pptx", StringComparison.OrdinalIgnoreCase)
               || PlainTextExtensions.Contains(extension);
    }

    public async Task<string?> ExtractAsync(Stream content, string fileName, string mimeType, CancellationToken cancellationToken = default)
    {
        if (!CanExtract(fileName, mimeType))
        {
            return null;
        }

        var text = Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".pdf" => ExtractPdf(content),
            ".docx" => ExtractDocx(content),
            ".xlsx" => ExtractOpenXml(content, "http://schemas.openxmlformats.org/spreadsheetml/2006/main", "t"),
            ".pptx" => ExtractOpenXml(content, "http://schemas.openxmlformats.org/drawingml/2006/main", "t"),
            _ => await ExtractPlainTextAsync(content, cancellationToken),
        };
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length > options.Value.MaxExtractedTextChars ? trimmed[..options.Value.MaxExtractedTextChars] + "\n…（正文过长，已截断）" : trimmed;
    }

    private static string ExtractPdf(Stream content)
    {
        using var document = PdfDocument.Open(content);
        var pages = new List<string>();
        foreach (var page in document.GetPages())
        {
            pages.Add(page.Text);
        }

        return string.Join("\n\n", pages);
    }

    private static string ExtractDocx(Stream content)
    {
        using var document = WordprocessingDocument.Open(content, false);
        return document.MainDocumentPart?.Document.Body?.InnerText ?? string.Empty;
    }

    /// <summary>xlsx / pptx：遍历包内全部 xml 部件，收集主命名空间下的文本节点。</summary>
    private static string ExtractOpenXml(Stream content, string namespaceUri, string localName)
    {
        using var package = System.IO.Packaging.Package.Open(content, FileMode.Open, FileAccess.Read);
        var texts = new List<string>();
        foreach (var part in package.GetParts().Where(x => x.Uri.ToString().EndsWith(".xml", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                using var stream = part.GetStream();
                using var reader = new System.Xml.XmlTextReader(stream) { Namespaces = true };
                while (reader.Read())
                {
                    if (reader.NodeType == System.Xml.XmlNodeType.Element && reader.NamespaceURI == namespaceUri && reader.LocalName == localName)
                    {
                        if (reader.Read() && reader.NodeType == System.Xml.XmlNodeType.Text)
                        {
                            texts.Add(reader.Value);
                        }
                    }
                }
            }
            catch (Exception)
            {
                // 非文本部件跳过
            }
        }

        return string.Join("\n", texts);
    }

    private static async Task<string> ExtractPlainTextAsync(Stream content, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(content);
        return await reader.ReadToEndAsync(cancellationToken);
    }
}

/// <summary>
/// 组装用户消息内容：文本 + 每个文件的引用（图片以图像提供、文档另附「文件名 + 正文」文本块，无法提取正文的只告知文件名与大小）。
/// 引用形如 <c>cikefile://{fileId}</c>，落库不存字节。
/// </summary>
public sealed class UserContentBuilder(IConversationFileStorage storage, IDocumentTextExtractor extractor) : ITransientDependency
{
    public async Task<IList<AIContent>> BuildAsync(string? text, IReadOnlyList<ConversationFile> files, CancellationToken cancellationToken = default)
    {
        var contents = new List<AIContent>();
        if (!string.IsNullOrWhiteSpace(text))
        {
            contents.Add(new TextContent(text));
        }

        foreach (var file in files)
        {
            contents.Add(ContentHydrator.FileRef(file.Id, file.MimeType));
            string? body = null;
            try
            {
                if (extractor.CanExtract(file.Name, file.MimeType))
                {
                    await using var stream = storage.Open(file.StoragePath);
                    body = await extractor.ExtractAsync(stream, file.Name, file.MimeType, cancellationToken);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // 提取失败不影响发送，退化为只告知文件名
            }

            contents.Add(new TextContent(body == null
                ? $"[附件：{file.Name}（{file.MimeType}，{file.Size / 1024.0:F1} KB）]"
                : $"[附件：{file.Name}]\n{body}"));
        }

        return contents;
    }
}
