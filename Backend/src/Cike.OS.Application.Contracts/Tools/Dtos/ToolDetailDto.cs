namespace Cike.OS.Application.Contracts.Tools.Dtos;

public class ToolDetailDto : AuditedEntityDto<long>
{
    public long ToolPackageId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public ToolType Type { get; set; }

    public string Description { get; set; } = string.Empty;

    public List<ToolParameterDefinition> Parameters { get; set; } = [];

    public ToolSetting Setting { get; set; } = null!;

    public bool RequiresApproval { get; set; }
}
