using System.Net;
using ChRM.Application.Bible;
using ChRM.Domain.Common;
using ChRM.Infrastructure.Bible;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace ChRM.UnitTests;

public sealed class AiCommentatorTests
{
    private static readonly AiKeyChoice Key = new("gemini", "AIza-test", true);

    [Theory]
    [InlineData("hang")]
    [InlineData("503")]
    [InlineData("429")]
    public async Task Broken_Gemini_model_is_replaced_by_another_one(string failure)
    {
        using var google = new FakeGoogle(failure);
        using var http = new HttpClient(google) { BaseAddress = new Uri("https://google.test/v1beta/") };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var ai = new AiCommentator(http, cache, NullLogger<AiCommentator>.Instance) { GeminiAttemptLimit = TimeSpan.FromMilliseconds(100) };

        Assert.Equal("Komentář", await ai.WriteAsync(Key, "system", "prompt", CancellationToken.None));
        Assert.Equal(["gemini-flash-latest", "gemini-flash-lite-latest"], google.Asked);

        // Další člověk už na rozbitý model nečeká.
        await ai.WriteAsync(Key, "system", "prompt", CancellationToken.None);
        Assert.Equal("gemini-flash-lite-latest", google.Asked[2]);
    }

    [Fact]
    public async Task Rejected_key_is_not_tried_again()
    {
        using var google = new FakeGoogle("403");
        using var http = new HttpClient(google) { BaseAddress = new Uri("https://google.test/v1beta/") };

        using var cache = new MemoryCache(new MemoryCacheOptions());
        await Assert.ThrowsAsync<DomainException>(() =>
            new AiCommentator(http, cache, NullLogger<AiCommentator>.Instance).WriteAsync(Key, "system", "prompt", CancellationToken.None));
        Assert.Single(google.Asked);
    }

    /// <summary>První model selže daným způsobem, ostatní odpoví.</summary>
    private sealed class FakeGoogle(string failure) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Get)
            {
                return Json("""{"models":[{"name":"models/gemini-3-flash"},{"name":"models/gemini-3-flash-lite"},{"name":"models/embedding"}]}""");
            }

            Asked.Add(request.RequestUri!.Segments[^1].Split(':')[0]);
            if (Asked.Count > 1)
            {
                return Json("""{"candidates":[{"content":{"parts":[{"text":"Komentář"}]}}]}""");
            }

            if (failure == "hang")
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return new HttpResponseMessage(Enum.Parse<HttpStatusCode>(failure));
        }

        private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };
    }
}
