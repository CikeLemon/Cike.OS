namespace Cike.OS.Domain.Entities;

/// <summary>
/// 当前用户对单个工具的状态：启用与否，以及用户为工具的参数定义填写的值（参数编码 → 值）。
/// 独立聚合根，按 Id 引用它所属的安装记录 <see cref="UserToolPackage"/>，见 docs/adr/0002。
/// 安装时包内工具各有一条；安装之后新增的工具没有记录，即未启用。
/// </summary>
public class UserTool : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string UserId { get; private set; } = null!;

    public long UserToolPackageId { get; private set; }

    public long ToolId { get; private set; }

    public bool Enabled { get; private set; }

    public Dictionary<string, string> Values { get; private set; } = [];

    private UserTool()
    {
    }

    public static UserTool Create(string userId, long userToolPackageId, long toolId, bool enabled, IDictionary<string, string>? values)
    {
        var userTool = new UserTool
        {
            UserId = userId,
            UserToolPackageId = userToolPackageId,
            ToolId = toolId,
        };
        userTool.Update(enabled, values);
        return userTool;
    }

    public void Update(bool enabled, IDictionary<string, string>? values)
    {
        Enabled = enabled;
        Values = values is null ? [] : new Dictionary<string, string>(values);
    }
}
