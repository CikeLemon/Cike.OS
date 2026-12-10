namespace Cike.OS.Runtime;

/// <summary>
/// 会话文件的存储端口：写盘、读取、访问地址与删除。放在运行时层，上传（应用层）与运行时读取都能用同一个抽象。
/// 存储相对路径由服务端生成、可信；读取实现负责把路径围栏在存储根目录内。
/// </summary>
public interface IFileStorage
{
    /// <summary>把一个文件流写到磁盘，返回存储相对路径。</summary>
    Task<string> SaveAsync(Stream fileStream, CancellationToken cancellationToken = default);

    /// <summary>存储相对路径对应的可访问地址（图片以地址形式交给模型时用）。</summary>
    Task<string> GetAccessUrlAsync(string relativePath, CancellationToken cancellationToken = default);

    /// <summary>读取文件的文本内容。</summary>
    Task<string> GetTextAsync(string relativePath, CancellationToken cancellationToken = default);

    /// <summary>读取文件的字节内容。</summary>
    Task<byte[]> GetBytesAsync(string relativePath, CancellationToken cancellationToken = default);

    /// <summary>按存储相对路径删除一批文件；不存在的忽略。</summary>
    Task DeleteAsync(IReadOnlyCollection<string> relativePaths, CancellationToken cancellationToken = default);
}
