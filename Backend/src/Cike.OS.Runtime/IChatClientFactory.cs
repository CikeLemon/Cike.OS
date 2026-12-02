using Microsoft.Extensions.AI;

namespace Cike.OS.Runtime;

/// <summary>
/// 按模型提供方与模型名建 <see cref="IChatClient"/>：会话运行时与记忆提取共用这一个接缝，
/// 装配形状随会话运行时重构定；重构给出不同名字时以其为准。
/// </summary>
public interface IChatClientFactory
{
    Task<IChatClient> CreateAsync(long modelProviderId, string modelName, CancellationToken cancellationToken = default);
}
