namespace Cike.OS.Caching.Models;

public class AgentCacheModel : AuditedEntityDto<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string Name { get; private set; } = null!;

    /// <summary>描述：可选，未填写为空字符串。</summary>
    public string Description { get; private set; } = string.Empty;

    /// <summary>指令：Agent 的自我介绍与提示词，没有长度上限。</summary>
    public string Instructions { get; private set; } = null!;

    /// <summary>模型选项（默认值，运行时可调整）；json 列，更新时整体替换。</summary>
    public AgentOptions Options { get; private set; } = new();

    public List<AgentToolCacheModel> Tools { get; private set; } = [];

    public List<AgentToolConfigurationCacheModel> ToolConfigurations { get; private set; } = [];
}
