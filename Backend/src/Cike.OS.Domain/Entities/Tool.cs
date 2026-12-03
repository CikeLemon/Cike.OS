namespace Cike.OS.Domain.Entities;

public class Tool : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string Description { get; private set; } = string.Empty;

    public ToolType Type { get; private set; }

    public long ToolPackageId { get; private set; }

    public List<ToolParameterDefinition> Parameters { get; private set; } = [];

    public ToolSetting Setting { get; private set; } = null!;

    public bool IsSkill => Type == ToolType.Skill;

    public string? SkillPackageDirectory => IsSkill ? ((SkillToolSetting)Setting).Directory : null;

    private Tool()
    {
    }

    public static Tool Create(long toolPackageId, string code, string name, string description, ToolType type, IEnumerable<ToolParameterDefinition> parameters, ToolSetting setting)
    {
        var tool = new Tool
        {
            ToolPackageId = toolPackageId,
            Code = code,
            Name = name,
            Description = description,
            Type = type,
            Setting = setting,
        };
        tool.ReplaceParameters(parameters);
        return tool;
    }

    public void Update(string name, string description, IEnumerable<ToolParameterDefinition> parameters, ToolSetting setting)
    {
        Name = name;
        Description = description;
        Setting = setting;
        ReplaceParameters(parameters);
    }

    private void ReplaceParameters(IEnumerable<ToolParameterDefinition> parameters)
    {
        var incoming = parameters.ToList();

        if (incoming.Select(x => x.Code).Distinct().Count() != incoming.Count)
        {
            throw new UserFriendlyException("参数编码不能重复。");
        }

        Parameters.Clear();
        Parameters.AddRange(incoming);
    }
}
