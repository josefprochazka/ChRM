using System.Net;
using ChRM.Application.Bible;
using ChRM.Application.Profile;
using ChRM.IntegrationTests.Infrastructure;

namespace ChRM.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class BibleTests(ChrmApiFactory factory)
{
    private const string FakeGeminiKey = "AIza-falesny-klic-pro-testy";

    private static object Request(string passage, bool again = false) =>
        new { passages = new[] { passage }, translation = "ces_bible", length = "short", focus = (string?)null, again };

    private static object Mark(bool read, params string[] chapters) => new { year = 2027, chapters, read };

    [Fact]
    public async Task Everyone_marks_only_their_own_reading_even_without_a_church()
    {
        var (_, email) = await factory.CreateAccountAsync("Ctenar");
        var (_, otherEmail) = await factory.CreateAccountAsync("Jiny");
        using var reader = await factory.LoginAsAsync(email);
        using var other = await factory.LoginAsAsync(otherEmail);

        Assert.Equal(HttpStatusCode.NoContent, (await reader.PutAsync("/api/bible/read", Mark(true, "MAT.1", "GEN.1", "GEN.2"))).StatusCode);
        // Podruhé totéž nevadí.
        Assert.Equal(HttpStatusCode.NoContent, (await reader.PutAsync("/api/bible/read", Mark(true, "MAT.1"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await reader.PutAsync("/api/bible/read", Mark(false, "GEN.2"))).StatusCode);

        var plan = await reader.GetJsonAsync<ReadingPlanDto>("/api/bible/plan?year=2027");
        Assert.Equal(52, plan.Weeks.Count);
        Assert.Equal(["GEN.1", "MAT.1"], plan.Read.Order());
        Assert.Empty((await reader.GetJsonAsync<ReadingPlanDto>("/api/bible/plan?year=2026")).Read);
        Assert.Empty((await other.GetJsonAsync<ReadingPlanDto>("/api/bible/plan?year=2027")).Read);

        Assert.Equal(HttpStatusCode.BadRequest, (await reader.PutAsync("/api/bible/read", Mark(true, "MAT.99"))).StatusCode);
        using var anonymous = factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/bible/plan")).StatusCode);
    }

    [Fact]
    public async Task Comment_uses_only_selected_verses_and_is_not_paid_twice()
    {
        var (_, email) = await factory.CreateAccountAsync("Komentar");
        using var client = await factory.LoginAsAsync(email);

        Assert.Equal("none", (await client.GetJsonAsync<CommentKeyDto>("/api/bible/key")).Source);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/bible/comments", Request("JHN.3:16"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsync("/api/account/ai-key", new { key = "neznamy-klic-ktery-nejde-pouzit" })).StatusCode);
        (await client.PutAsync("/api/account/ai-key", new { key = "sk-ant-falesny-klic-pro-testy" })).EnsureSuccessStatusCode();
        Assert.Equal(new CommentKeyDto("own", "claude", null), await client.GetJsonAsync<CommentKeyDto>("/api/bible/key"));

        var first = await client.PostJsonAsync<BibleCommentDto>("/api/bible/comments", Request("JHN.3:17,16"));
        Assert.False(first.Existing);
        Assert.Equal(["JHN.3:16-17"], first.Passages);
        var prompt = factory.Ai.Prompts.Single(p => p.UserKey == "sk-ant-falesny-klic-pro-testy").Prompt;
        Assert.Contains("16 JHN.3 verš 16", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("verš 18", prompt, StringComparison.Ordinal);

        var second = await client.PostJsonAsync<BibleCommentDto>("/api/bible/comments", Request("JHN.3:16-17"));
        Assert.True(second.Existing);
        Assert.Equal(first.Id, second.Id);
        Assert.False((await client.PostJsonAsync<BibleCommentDto>("/api/bible/comments", Request("JHN.3:16-17", again: true))).Existing);
        Assert.Equal(2, factory.Ai.Prompts.Count(p => p.UserKey == "sk-ant-falesny-klic-pro-testy"));

        // Cizí komentář nejde vidět ani smazat.
        var (_, otherEmail) = await factory.CreateAccountAsync("Zvedavec");
        using var other = await factory.LoginAsAsync(otherEmail);
        Assert.Empty(await other.GetJsonAsync<List<BibleCommentDto>>("/api/bible/comments"));
        await other.DeleteAsync($"/api/bible/comments/{first.Id}");
        Assert.Equal(2, (await client.GetJsonAsync<List<BibleCommentDto>>("/api/bible/comments")).Count);
        await client.DeleteAsync($"/api/bible/comments/{first.Id}");
        Assert.Single(await client.GetJsonAsync<List<BibleCommentDto>>("/api/bible/comments"));
    }

    [Fact]
    public async Task Shared_key_is_offered_by_platform_admin_only_and_has_a_daily_limit()
    {
        var (_, email) = await factory.CreateAccountAsync("Zdarma");
        using var client = await factory.LoginAsAsync(email);
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsync("/api/account/ai-key/shared", new { shared = true })).StatusCode);

        try
        {
            // Placený klíč se nabídnout nedá, bezplatný ano.
            await admin.PutAsync("/api/account/ai-key", new { key = "sk-ant-placeny-klic-spravce" });
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync("/api/account/ai-key/shared", new { shared = true })).StatusCode);
            await admin.PutAsync("/api/account/ai-key", new { key = FakeGeminiKey });
            Assert.Equal("none", (await client.GetJsonAsync<CommentKeyDto>("/api/bible/key")).Source);
            Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync("/api/account/ai-key/shared", new { shared = true })).StatusCode);

            Assert.Equal(new CommentKeyDto("shared", "gemini", BibleOptions.SharedKeyDailyLimit), await client.GetJsonAsync<CommentKeyDto>("/api/bible/key"));
            for (var chapter = 1; chapter <= BibleOptions.SharedKeyDailyLimit; chapter++)
            {
                (await client.PostAsync("/api/bible/comments", Request($"JHN.{chapter}"))).EnsureSuccessStatusCode();
            }

            // Smazání komentářů limit neobnoví.
            foreach (var comment in await client.GetJsonAsync<List<BibleCommentDto>>("/api/bible/comments"))
            {
                await client.DeleteAsync($"/api/bible/comments/{comment.Id}");
            }

            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/bible/comments", Request("JHN.20"))).StatusCode);
            var me = await (await client.GetAsync("/api/account")).Content.ReadAsStringAsync();
            Assert.DoesNotContain("AIza", me, StringComparison.Ordinal);
        }
        finally
        {
            await admin.DeleteAsync("/api/account/ai-key");
        }

        Assert.Equal("none", (await client.GetJsonAsync<CommentKeyDto>("/api/bible/key")).Source);
        Assert.Null((await admin.GetJsonAsync<MeDto>("/api/account")).AiKey);
    }
}
