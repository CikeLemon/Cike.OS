namespace Cike.OS.Application.Contracts.ToolPackages.Dtos;

public class ToolPackageDetailDto : AuditedEntityDto<long>
{
    public string Icon { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int ToolCount { get; set; }
}
