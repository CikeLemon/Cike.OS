namespace Cike.OS.Application.Contracts.UserToolPackages.Dtos;

/// <summary>已安装工具包的详情：包信息 + 我在该包内每个工具的状态。详情页与参数弹窗回填的唯一来源。</summary>
public class UserToolPackageDetailDto : AuditedEntityDto<long>
{
    public long ToolPackageId { get; set; }

    public string Icon { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public List<UserToolItemDto> Tools { get; set; } = [];
}
