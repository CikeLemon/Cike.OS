using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Runtime;

/// <summary>按模型提供方的连接方式与模型名称建立模型客户端。测试用假实现替换，不碰真模型。</summary>
public interface IChatClientFactory
{
    IChatClient Create(ModelProviderProtocol protocol, string baseUrl, string apiKey, string modelName);
}
