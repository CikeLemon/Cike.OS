namespace Cike.OS.Application.SkillPackages;

/// <summary>
/// 技能包存储抽象：目录以「相对存储根的路径」标识，领域层只持有该路径，不感知物理位置。
/// </summary>
public interface ISkillPackageStorage
{
    /// <summary>
    /// 保存一个技能包 zip：校验并解压到 <c>{tenantId}/{toolPackageCode}/{toolCode}</c>，返回相对路径。
    /// zip 根直接有 SKILL.md、或整个 skill 目录打包（只套一层目录）都可以；套了目录的会剥掉外层，
    /// 保证目录下第一层就是 SKILL.md。同编码重传直接覆盖原目录。
    /// </summary>
    Task<string> SaveAsync(Stream zipContent, long tenantId, string toolPackageCode, string toolCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// 删除归属 <paramref name="tenantId"/> 的技能包目录；目录不属于该租户、格式不合法或不存在时静默返回。
    /// </summary>
    Task DeleteAsync(string directory, long tenantId, CancellationToken cancellationToken = default);
}
