using System.Net.Http.Headers;

namespace LitiumOrderAgent.Engine.Tools;

public sealed class AppInsightsClient
{
    private readonly HttpClient _httpClient;
    private readonly string _appId;
    private readonly string _apiKey;

    public AppInsightsClient(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    {
        _httpClient = httpClientFactory.CreateClient("AppInsights");
        _appId = configuration["AppInsights:AppId"] ?? throw new InvalidOperationException("AppInsights:AppId is required");
        _apiKey = configuration["AppInsights:ApiKey"] ?? throw new InvalidOperationException("AppInsights:ApiKey is required");
    }

    public async Task<string> QueryLogsAsync(string kqlQuery, CancellationToken cancellationToken = default)
    {
        var url = $"https://api.applicationinsights.io/v1/apps/{_appId}/query?query={Uri.EscapeDataString(kqlQuery)}";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("x-api-key", _apiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsStringAsync(cancellationToken);
    }
}
