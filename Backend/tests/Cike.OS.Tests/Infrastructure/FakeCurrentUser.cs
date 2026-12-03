using Cike.Core.DependencyInjection;
using Cike.Security;

namespace Cike.OS.Tests.Infrastructure;

/// <summary>可设置的假当前用户。标记接口自动注册，<see cref="DependencyAttribute.ReplaceServices"/> 让它替换真实的 <see cref="ICurrentUser"/>。</summary>
[Dependency(ReplaceServices = true)]
public class FakeCurrentUser : ICurrentUser, ISingletonDependency
{
    public string? Id { get; set; }

    public string? UserName { get; set; }

    public string? Name { get; set; }

    public string? NickName { get; set; }

    public string? PhoneNumber { get; set; }

    public string? Email { get; set; }

    public long? TenantId { get; set; }

    public string[] Roles { get; set; } = [];

    public bool IsAuthorization { get; set; }
}
