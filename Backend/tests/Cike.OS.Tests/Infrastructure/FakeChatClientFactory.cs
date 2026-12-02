using Cike.OS.Runtime;
using Microsoft.Extensions.AI;

namespace Cike.OS.Tests.Infrastructure;

/// <summary>测试用的 <see cref="IChatClientFactory"/>：每个用例自己设 <see cref="ResponseText"/>，用例开头把 <see cref="CreateCount"/> 归零。</summary>
public sealed class FakeChatClientFactory : IChatClientFactory
{
    public string ResponseText { get; set; } = """{"changes":[]}""";

    public int CreateCount { get; set; }

    public Task<IChatClient> CreateAsync(long modelProviderId, string modelName, CancellationToken cancellationToken = default)
    {
        CreateCount++;
        return Task.FromResult<IChatClient>(new FakeChatClient(ResponseText));
    }
}
