using Anthropic.SDK;
using System.ClientModel;
using Cike.Core.DependencyInjection;
using Cike.OS.Domain.Shared.Enums;
using Microsoft.Extensions.AI;
using OpenAI;

namespace Cike.OS.Runtime;

/// <summary>
/// 按协议建模型客户端：OpenAI 兼容协议用 OpenAI 客户端把地址指到提供方，Anthropic 用其官方客户端。
/// 每次返回新的客户端，由调用方负责释放。标记接口自动注册。
/// </summary>
public sealed class ChatClientFactory : IChatClientFactory, ISingletonDependency
{
    public IChatClient Create(ModelProviderProtocol protocol, string baseUrl, string apiKey, string modelName)
    {
        switch (protocol)
        {
            case ModelProviderProtocol.Anthropic:
                return new ModelRoutingChatClient((IChatClient)new AnthropicClient(apiKey), modelName);
            case ModelProviderProtocol.OpenAIResponse:
                return new OpenAIClient(new ApiKeyCredential(apiKey), new OpenAIClientOptions { Endpoint = new Uri(baseUrl) })
                    .GetResponsesClient()
                    .AsIChatClient(modelName);
            default:
                return new OpenAIClient(new ApiKeyCredential(apiKey), new OpenAIClientOptions { Endpoint = new Uri(baseUrl) })
                    .GetChatClient(modelName)
                    .AsIChatClient();
        }
    }
}
