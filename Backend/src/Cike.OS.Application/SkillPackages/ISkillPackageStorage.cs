namespace Cike.OS.Application.SkillPackages;

public interface ISkillPackageStorage
{
    Task<string> SaveAsync(long tenantId, string toolPackageCode, string toolCode, Stream zipStream, long length, CancellationToken ct = default);

    Task DeleteAsync(string directory, CancellationToken ct = default);
}
