namespace Cike.OS.Application.Contracts.UserToolPackages.Dtos;

/// <summary>安装一个工具包：整包一起装，参数值按工具分组一起提交（没有参数的包 <see cref="Tools"/> 为空）。</summary>
public class InstallUserToolPackageDto
{
    public long ToolPackageId { get; set; }

    public List<InstallUserToolValuesDto> Tools { get; set; } = [];
}
