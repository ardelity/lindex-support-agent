using System.Net.Http.Headers;
using System.Text.Json;

namespace LitiumOrderAgent.Engine.Tools;

public sealed class LitiumClient
{
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private readonly string _tokenEndpoint;
    private readonly string _clientId;
    private readonly string _clientSecret;

    private string? _accessToken;
    private DateTimeOffset _tokenExpiry;

    public LitiumClient(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    {
        _httpClient = httpClientFactory.CreateClient("Litium");
        _baseUrl = configuration["Litium:BaseUrl"]?.TrimEnd('/') ?? throw new InvalidOperationException("Litium:BaseUrl is required");
        _tokenEndpoint = configuration["Litium:TokenEndpoint"] ?? throw new InvalidOperationException("Litium:TokenEndpoint is required");
        _clientId = configuration["Litium:ClientId"] ?? throw new InvalidOperationException("Litium:ClientId is required");
        _clientSecret = configuration["Litium:ClientSecret"] ?? throw new InvalidOperationException("Litium:ClientSecret is required");
    }

    private async Task EnsureTokenAsync(CancellationToken cancellationToken)
    {
        if (_accessToken is not null && DateTimeOffset.UtcNow < _tokenExpiry)
            return;

        using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, _tokenEndpoint)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = _clientId,
                ["client_secret"] = _clientSecret,
            })
        };

        var response = await _httpClient.SendAsync(tokenRequest, cancellationToken);
        response.EnsureSuccessStatusCode();

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        _accessToken = doc.RootElement.GetProperty("access_token").GetString();
        var expiresIn = doc.RootElement.GetProperty("expires_in").GetInt32();
        _tokenExpiry = DateTimeOffset.UtcNow.AddSeconds(expiresIn - 60); // refresh 60s early
    }

    private async Task<string> GetAsync(string path, CancellationToken cancellationToken)
    {
        await EnsureTokenAsync(cancellationToken);

        using var request = new HttpRequestMessage(HttpMethod.Get, $"{_baseUrl}{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);

        var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    public async Task<string> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
    {
        return await GetAsync($"/Litium/api/admin/sales/salesOrders/{orderId}", cancellationToken);
    }

    public async Task<string> SearchOrdersAsync(
        string? status = null,
        string? dateFrom = null,
        string? dateTo = null,
        string? customer = null,
        CancellationToken cancellationToken = default)
    {
        await EnsureTokenAsync(cancellationToken);

        var filter = new Dictionary<string, object>();
        if (!string.IsNullOrEmpty(status)) filter["orderState"] = status;
        if (!string.IsNullOrEmpty(dateFrom)) filter["fromDate"] = dateFrom;
        if (!string.IsNullOrEmpty(dateTo)) filter["toDate"] = dateTo;
        if (!string.IsNullOrEmpty(customer)) filter["customerNumber"] = customer;

        var json = JsonSerializer.Serialize(filter);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/Litium/api/admin/sales/salesOrders/search")
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);

        var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    public async Task<string> GetOrderPaymentsAsync(string orderId, CancellationToken cancellationToken = default)
    {
        return await GetAsync($"/Litium/api/admin/sales/salesOrders/{orderId}/payments", cancellationToken);
    }

    public async Task<string> GetFailedOrdersAsync(string dateFrom, string dateTo, CancellationToken cancellationToken = default)
    {
        return await SearchOrdersAsync(status: "Failed", dateFrom: dateFrom, dateTo: dateTo, cancellationToken: cancellationToken);
    }
}
