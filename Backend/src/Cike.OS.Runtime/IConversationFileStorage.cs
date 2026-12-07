using Microsoft.Extensions.AI;

namespace Cike.OS.Runtime;

/// <summary>保存后的会话文件。</summary>
public sealed record StoredConversationFile(string Name, long Size, string MimeType, string StoragePath, Uri AccessUri);

public interface IConversationFileStorage
{
    /// <summary>把请求里带来的一个文件写到磁盘：按租户分目录，磁盘文件名带一段随机串。</summary>
    Task<StoredConversationFile> SaveAsync(long tenantId, DataContent file, CancellationToken ct = default);

    /// <summary>删除一个会话的全部文件。</summary>
    Task DeleteConversationAsync(IReadOnlyCollection<string> storagePaths, CancellationToken ct = default);

    /// <summary>把相对存储路径换成可访问的地址：配置的根地址 + /files/ + 相对路径。</summary>
    Uri GetAccessUri(string storagePath);

    /// <summary>
    /// 从一个访问地址里取回存储相对路径。调用方可能传来任意地址（例如重新生成时原样带回的文件地址），
    /// 只接受本服务生成的形状；其它一律返回 false，不能拿它去拼磁盘路径。
    /// </summary>
    bool TryParseStoragePath(string uri, out string storagePath);

    /// <summary>
    /// 存储相对路径对应的本地完整路径，并确认它落在存储根目录里。读文件内容前必须经过它。
    /// 文件不在本地（例如对象存储）时返回 false。
    /// </summary>
    bool TryGetLocalPath(string storagePath, out string fullPath);
}
