namespace Cike.OS.Runtime.Tools;

public interface ISkillToolFactory
{
    public Task<AIFunction> CreateAsync(SkillToolSetting skillToolSetting, CancellationToken cancellationToken = default);
}
