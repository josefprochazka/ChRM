using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using ChRM.Application.Bible;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace ChRM.Infrastructure.Bible;

/// <summary>Napíše komentář přes Claude, nebo Google Gemini – podle toho, čí je klíč. Klíč ani text dotazu se nelogují.</summary>
internal sealed partial class AiCommentator(HttpClient http, IMemoryCache cache, ILogger<AiCommentator> logger) : IAiCommentator
{
    /// <summary>Webový server čeká na odpověď 60 s, proto musí být hotovo dřív.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(52);

    /// <summary>Když se jeden model Gemini zasekne, zkusí se jiný – musí na něj zbýt čas.</summary>
    internal TimeSpan GeminiAttemptLimit { get; init; } = TimeSpan.FromSeconds(22);

    private const string ClaudeModel = "claude-sonnet-5-6";
    private const string GeminiModel = "gemini-flash-latest";
    private const string GeminiFastModel = "gemini-flash-lite-latest";
    private const string GeminiBrokenKey = "gemini-main-model-broken";

    public async Task<string> WriteAsync(AiKeyChoice key, string system, string prompt, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Limit);
        try
        {
            var text = key.Provider == "claude"
                ? await ClaudeAsync(key.Key, system, prompt, timeout.Token)
                : await GeminiAsync(key.Key, system, prompt, timeout.Token);
            return string.IsNullOrWhiteSpace(text)
                ? throw new DomainException(L.T("AI nevrátila žádný text. Zkus to znovu.", "The AI returned no text. Try again."))
                : text.Trim();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DomainException(L.T("AI odpovídala moc dlouho. Zkus kratší úsek nebo kratší komentář.", "The AI took too long. Try a shorter passage or comment."));
        }
        catch (HttpRequestException)
        {
            throw new DomainException(L.T("Službu AI se nepodařilo zavolat. Zkus to za chvíli.", "The AI service could not be reached. Try again in a moment."));
        }
    }

    private async Task<string> ClaudeAsync(string key, string system, string prompt, CancellationToken cancellationToken)
    {
        AnthropicClient client = new() { ApiKey = key, Timeout = Limit, MaxRetries = 1 };
        try
        {
            var response = await client.Beta.Messages.Create(
                new MessageCreateParams
                {
                    Model = ClaudeModel,
                    MaxTokens = 8000,
                    System = system,
                    // Na komentář stačí střední úsilí – je to rychlejší a levnější.
                    OutputConfig = new BetaOutputConfig { Effort = Effort.Medium },
                    Betas = ["server-side-fallback-2026-07-01"],
                    Fallbacks = new Default(),
                    Messages = [new BetaUserMessageParam { Content = prompt }],
                },
                cancellationToken);
            return response.StopReason == "refusal"
                ? throw Refused()
                : string.Concat(response.Content.Select(b => b.Value).OfType<BetaTextBlock>().Select(b => b.Text));
        }
        catch (AnthropicApiException e)
        {
            LogFailure(logger, "claude", (int)e.StatusCode);
            throw e.Message.Contains("credit balance", StringComparison.OrdinalIgnoreCase)
                ? new DomainException(L.T("Na účtu Claude došel kredit. Dobij ho v Claude Console.", "Your Claude account is out of credit. Top it up in the Claude Console."))
                : Failure(e.StatusCode);
        }
    }

    // Hlavní model bývá přetížený nebo má vyčerpaný limit (každý model má svůj) → rychlejší „lite“, a když nejde ani ten,
    // vybere se z nabídky klíče. Kdo přijde do čtvrt hodiny po výpadku, na hlavní model už nečeká.
    private async Task<string> GeminiAsync(string key, string system, string prompt, CancellationToken cancellationToken)
    {
        var (status, text) = (HttpStatusCode.ServiceUnavailable, string.Empty);
        if (!cache.TryGetValue(GeminiBrokenKey, out _))
        {
            (status, text) = await GeminiOnceAsync(key, GeminiModel, system, prompt, cancellationToken);
            if (TryAnother(status))
            {
                LogFailure(logger, GeminiModel, (int)status);
                cache.Set(GeminiBrokenKey, true, TimeSpan.FromMinutes(15));
            }
        }

        if (TryAnother(status))
        {
            (status, text) = await GeminiOnceAsync(key, GeminiFastModel, system, prompt, cancellationToken);
        }

        if (status == HttpStatusCode.NotFound || (int)status >= 500)
        {
            foreach (var model in await GeminiModelsAsync(key, cancellationToken))
            {
                (status, text) = await GeminiOnceAsync(key, model, system, prompt, cancellationToken);
                if (status == HttpStatusCode.OK)
                {
                    break;
                }
            }
        }

        if (status != HttpStatusCode.OK)
        {
            LogFailure(logger, "gemini", (int)status);
            throw Failure(status);
        }

        return text;
    }

    private static bool TryAnother(HttpStatusCode status) =>
        status is HttpStatusCode.NotFound or HttpStatusCode.TooManyRequests || (int)status >= 500;

    private async Task<(HttpStatusCode Status, string Text)> GeminiOnceAsync(string key, string model, string system, string prompt, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"models/{model}:generateContent")
        {
            Content = JsonContent.Create(new
            {
                systemInstruction = new { parts = new[] { new { text = system } } },
                contents = new[] { new { role = "user", parts = new[] { new { text = prompt } } } },
            }),
        };
        request.Headers.Add("x-goog-api-key", key);
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attempt.CancelAfter(GeminiAttemptLimit);
        string body;
        try
        {
            using var response = await http.SendAsync(request, attempt.Token);
            if (!response.IsSuccessStatusCode)
            {
                return (response.StatusCode, string.Empty);
            }

            body = await response.Content.ReadAsStringAsync(attempt.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (HttpStatusCode.GatewayTimeout, string.Empty);
        }

        using var json = JsonDocument.Parse(body);
        if (!json.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
        {
            throw Refused();
        }

        var text = candidates[0].TryGetProperty("content", out var content) && content.TryGetProperty("parts", out var parts)
            ? string.Concat(parts.EnumerateArray()
                .Where(p => !(p.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True) && p.TryGetProperty("text", out _))
                .Select(p => p.GetProperty("text").GetString()))
            : string.Empty;
        return (HttpStatusCode.OK, text);
    }

    private async Task<IReadOnlyList<string>> GeminiModelsAsync(string key, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "models?pageSize=1000");
        request.Headers.Add("x-goog-api-key", key);
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return [];
        }

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return [.. json.RootElement.GetProperty("models").EnumerateArray()
            .Select(m => m.GetProperty("name").GetString()!.Replace("models/", string.Empty, StringComparison.Ordinal))
            .Where(name => TextFlashModel().IsMatch(name))
            .OrderBy(name => name.Contains("preview", StringComparison.Ordinal))
            .ThenBy(name => name.Contains("lite", StringComparison.Ordinal))
            .ThenByDescending(name => name, StringComparer.Ordinal)
            .Take(3)];
    }

    private static DomainException Refused() => new(L.T("AI na tohle odmítla odpovědět.", "The AI declined to answer this."));

    private static DomainException Failure(HttpStatusCode status) => new((int)status switch
    {
        400 or 401 or 403 => L.T("Služba AI klíč nepřijala. Zkontroluj ho v Nastavení.", "The AI service did not accept the key. Check it in Settings."),
        429 => L.T("Limit klíče je teď vyčerpaný. Zkus to za chvíli, případně zítra.", "The key has reached its limit. Try again later or tomorrow."),
        >= 500 => L.T("Služba AI je teď přetížená. Zkus to za pár minut.", "The AI service is overloaded. Try again in a few minutes."),
        _ => L.T("AI teď neodpověděla. Zkus to znovu.", "The AI did not answer. Try again."),
    });

    [GeneratedRegex(@"^gemini-\d[\d.]*-flash(-lite)?(-preview.*)?$")]
    private static partial Regex TextFlashModel();

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI commentary failed: {Provider} returned {Status}")]
    private static partial void LogFailure(ILogger logger, string provider, int status);
}
