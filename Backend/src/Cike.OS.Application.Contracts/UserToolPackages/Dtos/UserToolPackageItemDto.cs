namespace Cike.OS.Application.Contracts.UserToolPackages.Dtos;

/// <summary>「我的工具」列表的一行：一条安装记录 + 它指向的工具包信息。</summary>
public class UserToolPackageItemDto : AuditedEntityDto<long>
{
    public long ToolPackageId { get; set; }

    public string Icon { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int ToolCount { get; set; }

    public int EnabledCount { get; set; }
}
