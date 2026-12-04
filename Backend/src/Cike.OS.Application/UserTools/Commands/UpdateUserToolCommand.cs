namespace Cike.OS.Application.UserTools.Commands;

/// <summary>
/// 更新当前用户对某个工具的状态。ToolId 是平台工具的 Id：一个用户对一个工具最多一条记录，
/// 记录不存在时（安装之后新增的工具）由 Handler 创建，因此路由参数用工具 Id 而不是记录 Id。
/// </summary>
public record UpdateUserToolCommand(long ToolId, UpdateUserToolDto Dto) : Command;
