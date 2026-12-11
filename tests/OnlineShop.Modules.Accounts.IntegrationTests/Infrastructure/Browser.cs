using System.Net.Http.Json;
using System.Text.Json;

namespace OnlineShop.Modules.Accounts.IntegrationTests.Infrastructure;

/// <summary>One device with its own cookies. Unsafe requests carry a fresh CSRF token like the React client.</summary>
public sealed class Browser(HttpClient http) : IDisposable
{
    public HttpClient Http => http;

    public Task<HttpResponseMessage> GetAsync(string path) => http.GetAsync(path, TestContext.Current.CancellationToken);

    public Task<HttpResponseMessage> PostAsync(string path, object? body = null) => SendAsync(HttpMethod.Post, path, body);

    public Task<HttpResponseMessage> PutAsync(string path, object? body = null) => SendAsync(HttpMethod.Put, path, body);

    public Task<HttpResponseMessage> DeleteAsync(string path) => SendAsync(HttpMethod.Delete, path, null);

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body, bool withCsrf = true, Action<HttpRequestMessage>? configure = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null || method != HttpMethod.Delete)
        {
            request.Content = JsonContent.Create(body ?? new { });
        }

        if (withCsrf)
        {
            request.Headers.Add("X-CSRF-TOKEN", await CsrfTokenAsync());
        }

        configure?.Invoke(request);
        return await http.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public async Task<string> CsrfTokenAsync()
    {
        using var response = await http.GetAsync("/api/accounts/csrf", TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        using var json = await ReadJsonAsync(response);
        return json.RootElement.GetProperty("token").GetString()!;
    }

    public static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    public static async Task<string?> ProblemCodeAsync(HttpResponseMessage response)
    {
        using var json = await ReadJsonAsync(response);
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    public void Dispose() => http.Dispose();
}
