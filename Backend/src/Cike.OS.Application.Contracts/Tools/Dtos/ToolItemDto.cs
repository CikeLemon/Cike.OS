namespace Cike.OS.Application.Contracts.Tools.Dtos;

public class ToolItemDto : AuditedEntityDto<long>
{
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public ToolType Type { get; set; }

    public string Description { get; set; } = string.Empty;

    public int ParameterCount { get; set; }
}
