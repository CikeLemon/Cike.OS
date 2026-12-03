using Cike.Core.DependencyInjection;
using Cike.OS.Runtime;
using Microsoft.Extensions.AI;

namespace Cike.OS.Tests.Infrastructure;

/// <summary>测试用的 <see cref="IChatClientFactory"/>（标记接口自动注册，测试程序集里有模块类、会被扫描）：每个用例自己设 <see cref="ResponseText"/>，用例开头把 <see cref="CreateCount"/> 归零。</summary>
public sealed class FakeChatClientFactory : IChatClientFactory, ISingletonDependency
{
    public string ResponseText { get; set; } = """{"changes":[]}""";

    public int CreateCount { get; set; }

    public Task<IChatClient> CreateAsync(long modelProviderId, string modelName, CancellationToken cancellationToken = default)
    {
        CreateCount++;
        return Task.FromResult<IChatClient>(new FakeChatClient(ResponseText));
    }
}
