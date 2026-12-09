namespace Cike.OS.Application.FileStorages;

public class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    public string StorageDirectory { get; set; } = "static_files";

    public string AccessDomain { get; set; } = null!;
}
