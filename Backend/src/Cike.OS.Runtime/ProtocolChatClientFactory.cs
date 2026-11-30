using Anthropic.SDK;
using OpenAI;
using OpenAI.Chat;
using OpenAI.Responses;
using System.ClientModel;

namespace Cike.OS.Runtime;

/// <summary>按协议走官方适配器：OpenAI Chat Completion / Response 用 M.E.AI.OpenAI，Anthropic 用官方 SDK 自带的 IChatClient。</summary>
public sealed class ProtocolChatClientFactory : IChatClientFactory, ISingletonDependency
{
    public IChatClient Create(ChatClientRequest request)
    {
        var provider = request.Provider;
        switch (provider.Protocol)
        {
            case ModelProviderProtocol.OpenAIChatCompletion:
                return new OpenAIClient(new ApiKeyCredential(provider.ApiKey), OpenAIOptions(provider))
                    .GetChatClient(request.ModelName)
                    .AsIChatClient();

            case ModelProviderProtocol.OpenAIResponse:
                return new OpenAIClient(new ApiKeyCredential(provider.ApiKey), OpenAIOptions(provider))
                    .GetResponsesClient()
                    .AsIChatClient(request.ModelName);

            case ModelProviderProtocol.Anthropic:
                // 官方 SDK 的 Messages 端点本身实现了 IChatClient
                return new AnthropicClient(provider.ApiKey).Messages;

            default:
                throw new UserFriendlyException($"不支持的模型提供方协议：{provider.Protocol}");
        }
    }

    /// <summary>embedding 同样走 OpenAI 适配器（OpenAI 兼容 /embeddings）。</summary>
    public IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingGenerator(ModelProvider provider, string modelName)
    {
        if (provider.Protocol == ModelProviderProtocol.Anthropic)
        {
            throw new UserFriendlyException("Anthropic 协议不提供 embedding，请把 embedding 提供方配置为 OpenAI 兼容协议。");
        }

        return new OpenAIClient(new ApiKeyCredential(provider.ApiKey), OpenAIOptions(provider))
            .GetEmbeddingClient(modelName)
            .AsIEmbeddingGenerator();
    }

    private static OpenAIClientOptions OpenAIOptions(ModelProvider provider)
    {
        return new OpenAIClientOptions { Endpoint = new Uri(provider.BaseUrl) };
    }
}
