namespace Cike.OS.Application.Contracts.UserTools.Dtos;

/// <summary>更新当前用户对某个工具的状态：启用开关与参数值一起提交（开关与「编辑参数」两处交互共用）。</summary>
public class UpdateUserToolDto
{
    public bool Enabled { get; set; }

    public Dictionary<string, string> Values { get; set; } = [];
}
