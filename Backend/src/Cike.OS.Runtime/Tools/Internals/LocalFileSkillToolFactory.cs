namespace Cike.OS.Runtime.Tools.Internals
{
    internal class LocalFileSkillToolFactory : ISkillToolFactory, ISingletonDependency
    {
        public Task<AIFunction> CreateAsync(SkillToolSetting skillToolSetting, CancellationToken cancellationToken = default)
        {
            throw new NotImplementedException();
        }
    }
}
