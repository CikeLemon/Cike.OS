namespace Cike.OS.Domain.Entities;

/// <summary>
/// 当前用户安装的一个工具包（安装记录）。与 <see cref="UserTool"/> 是两个独立聚合根、按 Id 互相引用，
/// 见 docs/adr/0002：两者之间没有必须事务一致的不变量，而启用 / 停用 / 改参数都是对着单个工具走的独立用例。
/// </summary>
public class UserToolPackage : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string UserId { get; private set; } = null!;

    public long ToolPackageId { get; private set; }

    private UserToolPackage()
    {
    }

    public static UserToolPackage Create(string userId, long toolPackageId)
    {
        return new UserToolPackage
        {
            UserId = userId,
            ToolPackageId = toolPackageId,
        };
    }
}
