namespace Cike.OS.Application.UserTools.Queries;

/// <summary>当前用户全部已启用的工具（判定式见 docs/adr/0002），供对话运行时构造可调用工具集。</summary>
public record GetEnabledToolListQuery : Query<List<EnabledToolItemDto>>;
