namespace Cike.OS.Application.FileStorages;

public interface IFileStorage
{
    public Task<string> SaveAsync(Stream fileStream, CancellationToken cancellationToken = default);

    public Task<string> GetAccessUrlAsync(string relativePath, CancellationToken cancellationToken = default);

    /// <summary>读取文件的文本内容。</summary>
    public Task<string> GetTextAsync(string relativePath, CancellationToken cancellationToken = default);

    /// <summary>读取文件的字节内容。</summary>
    public Task<byte[]> GetBytesAsync(string relativePath, CancellationToken cancellationToken = default);
}
