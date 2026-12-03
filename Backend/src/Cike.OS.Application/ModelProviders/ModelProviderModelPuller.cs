using System.Net.Http.Headers;
using System.Text.Json;

namespace Cike.OS.Application.ModelProviders;

public class ModelProviderModelPuller(IHttpClientFactory httpClientFactory) : IModelProviderModelPuller, ITransientDependency
{
    private const string DefaultAnthropicVersion = "2023-06-01";

    public async Task<List<string>> PullAsync(IModelProviderConnection connection, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, connection.BaseUrl.TrimEnd('/') + "/models");

        switch (connection.Protocol)
        {
            case ModelProviderProtocol.OpenAIChatCompletion:
            case ModelProviderProtocol.OpenAIResponse:
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", connection.ApiKey);
                var organization = (connection.Setting as OpenAIChatCompletionModelProviderSetting)?.Organization
                    ?? (connection.Setting as OpenAIResponseModelProviderSetting)?.Organization;
                if (!string.IsNullOrEmpty(organization))
                {
                    request.Headers.Add("OpenAI-Organization", organization);
                }
                break;
            case ModelProviderProtocol.Anthropic:
                request.Headers.Add("x-api-key", connection.ApiKey);
                request.Headers.Add("anthropic-version", (connection.Setting as AnthropicModelProviderSetting)?.Version ?? DefaultAnthropicVersion);
                break;
        }

        var client = httpClientFactory.CreateClient();
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new UserFriendlyException($"拉取模型失败：提供方返回 {(int)response.StatusCode}。");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return document.RootElement.GetProperty("data").EnumerateArray()
            .Select(x => x.GetProperty("id").GetString()!)
            .ToList();
    }
}
