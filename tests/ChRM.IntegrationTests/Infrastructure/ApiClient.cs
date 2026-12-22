using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChRM.IntegrationTests.Infrastructure;

/// <summary>HTTP klient jako SPA: cookie + antiforgery token v hlavičce X-XSRF-TOKEN.</summary>
public sealed class ApiClient(HttpClient http) : IDisposable
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private string? _csrfToken;

    public HttpClient Http => http;

    public async Task RefreshCsrfAsync()
    {
        var response = await http.GetFromJsonAsync<TokenResponse>("/api/auth/antiforgery", Json);
        _csrfToken = response!.Token;
    }

    public async Task LoginAsync(string email, string password)
    {
        var response = await PostAsync("/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await RefreshCsrfAsync(); // token je svázaný s přihlášeným uživatelem
    }

    public Task<HttpResponseMessage> GetAsync(string url) => http.GetAsync(url);

    public async Task<T> GetJsonAsync<T>(string url)
    {
        var response = await http.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    public Task<HttpResponseMessage> PostAsync(string url, object? body = null) => SendAsync(HttpMethod.Post, url, body);

    public Task<HttpResponseMessage> PutAsync(string url, object? body = null) => SendAsync(HttpMethod.Put, url, body);

    public Task<HttpResponseMessage> DeleteAsync(string url) => SendAsync(HttpMethod.Delete, url, null);

    public async Task<T> PostJsonAsync<T>(string url, object body)
    {
        var response = await PostAsync(url, body);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    /// <summary>Nahrání souboru (multipart/form-data, pole „file“).</summary>
    public Task<HttpResponseMessage> PostFileAsync(string url, string fileName, byte[] content) =>
        PostFilesAsync(url, "file", (fileName, content));

    public async Task<HttpResponseMessage> PostFilesAsync(string url, string field, params (string Name, byte[] Content)[] files)
    {
        if (_csrfToken is null)
        {
            await RefreshCsrfAsync();
        }

        using var form = new MultipartFormDataContent();
        foreach (var (name, content) in files)
        {
            form.Add(new ByteArrayContent(content), field, name);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
        request.Headers.Add("X-XSRF-TOKEN", _csrfToken);
        return await http.SendAsync(request);
    }

    public void Dispose() => http.Dispose();

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body)
    {
        if (_csrfToken is null)
        {
            await RefreshCsrfAsync();
        }

        using var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body ?? new { }, options: Json) };
        request.Headers.Add("X-XSRF-TOKEN", _csrfToken);
        return await http.SendAsync(request);
    }

    private sealed record TokenResponse(string Token);
}
