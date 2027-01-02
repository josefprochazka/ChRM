using System.Net;
using ChRM.Application.Bible;
using ChRM.IntegrationTests.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ChRM.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class BibleTests(ChrmApiFactory factory)
{
    private const string FakeGeminiKey = "AIza-falesny-klic-pro-testy";

    private static object Request(string passage, bool again = false) =>
        new { passages = new[] { passage }, translation = "ces_bible", length = "para", focus = (string?)null, again };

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
    public async Task Nothing_is_sent_when_the_verse_is_not_in_the_chosen_Bible()
    {
        var (_, email) = await factory.CreateAccountAsync("Cislovani");
        using var client = await factory.LoginAsAsync(email);
        const string key = "sk-ant-falesny-klic-cislovani";
        (await client.PutAsync("/api/account/ai-key", new { key })).EnsureSuccessStatusCode();
        Task<HttpResponseMessage> Send(string translation, string passage) =>
            client.PostAsync("/api/bible/comments", new { passages = new[] { passage }, translation, length = "para" });

        Assert.Equal(HttpStatusCode.BadRequest, (await Send("eng_kjv", "PSA.51:21")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("eng_kjv", "JOL.4")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("ces_bible", "MAT.17:20-21")).StatusCode);
        Assert.DoesNotContain(factory.Ai.Prompts, p => p.UserKey == key);

        Assert.Equal(HttpStatusCode.OK, (await Send("csp", "PSA.51:21")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send("ces_bkr", "NEH.4:23")).StatusCode);
        Assert.Contains(factory.Ai.Prompts, p => p.UserKey == key && p.Prompt.Contains("Verse numbering: ČSP", StringComparison.Ordinal) && p.Prompt.Contains("21 PSA.51 verš 21", StringComparison.Ordinal));

        var psalm = await client.GetJsonAsync<BibleChapterDto>("/api/bible/text/csp/PSA.51");
        Assert.Contains("KJV, BSB 19", Assert.Single(psalm.Notes), StringComparison.Ordinal);
        Assert.Empty((await client.GetJsonAsync<BibleChapterDto>("/api/bible/text/csp/JHN.3")).Notes);
    }

    [Fact]
    public async Task Comment_can_be_about_a_whole_book_or_more_chapters()
    {
        var (_, email) = await factory.CreateAccountAsync("Kniha");
        using var client = await factory.LoginAsAsync(email);
        const string key = "sk-ant-falesny-klic-cela-kniha";
        (await client.PutAsync("/api/account/ai-key", new { key })).EnsureSuccessStatusCode();
        static object Many(params string[] passages) => new { passages, translation = "ces_bible", length = "detail" };

        var book = await client.PostJsonAsync<BibleCommentDto>("/api/bible/comments", Many("JHN"));
        Assert.Equal("Jan", book.Label);
        Assert.Equal(["JHN"], book.Passages);
        Assert.DoesNotContain("<bible_text>", factory.Ai.Prompts.Single(p => p.UserKey == key).Prompt, StringComparison.Ordinal);
        Assert.True((await client.PostJsonAsync<BibleCommentDto>("/api/bible/comments", Many("JHN"))).Existing);

        Assert.Equal("Jan 1–3", (await client.PostJsonAsync<BibleCommentDto>("/api/bible/comments", Many("JHN.1", "JHN.2", "JHN.3"))).Label);
        Assert.Equal(["Jan", "Jan 1–3"], (await client.GetJsonAsync<List<BibleCommentDto>>("/api/bible/comments")).Select(c => c.Label).Order());

        // Kniha jen samostatně, ne mezi kapitolami.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/bible/comments", Many("JHN", "LUK.1"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/bible/comments", Many("XXX"))).StatusCode);
    }

    [Fact]
    public async Task Reading_and_bookmark_survive_switching_the_Bible()
    {
        var (_, email) = await factory.CreateAccountAsync("Prepinac");
        using var client = await factory.LoginAsAsync(email);
        Task<ReadingPlanDto> Plan(string translation) => client.GetJsonAsync<ReadingPlanDto>($"/api/bible/plan?year=2027&translation={translation}");

        // Jóel 2 v KJV je v ČSP Jóel 2 a 3; Malachiáš 3 v ČSP je v KJV 3 a 4.
        (await client.PutAsync("/api/bible/read", new MarkReadRequest(2027, ["JOL.2", "MAL.3"], true, "eng_kjv"))).EnsureSuccessStatusCode();
        Assert.Equal(["JOL.2", "MAL.3"], (await Plan("eng_kjv")).Read.Order());
        Assert.Equal(["JOL.2", "JOL.3"], (await Plan("csp")).Read.Order());
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsync("/api/bible/read", new MarkReadRequest(2027, ["MAL.4"], true, "csp"))).StatusCode);

        Assert.Equal(new BibleBookmarkDto(null, null), await client.GetJsonAsync<BibleBookmarkDto>("/api/bible/bookmark"));
        (await client.PutAsync("/api/bible/bookmark", new { translation = "csp", lastChapter = "JOL.4" })).EnsureSuccessStatusCode();
        (await client.PutAsync("/api/bible/bookmark", new { translation = "eng_kjv" })).EnsureSuccessStatusCode();
        Assert.Equal(new BibleBookmarkDto("eng_kjv", "JOL.3"), await client.GetJsonAsync<BibleBookmarkDto>("/api/bible/bookmark"));

        // Volba „po týdnech“ vydrží i po otevření další kapitoly.
        (await client.PutAsync("/api/bible/bookmark", new { translation = "eng_kjv", byWeek = true })).EnsureSuccessStatusCode();
        (await client.PutAsync("/api/bible/bookmark", new { translation = "eng_kjv", lastChapter = "JHN.3" })).EnsureSuccessStatusCode();
        Assert.Equal(new BibleBookmarkDto("eng_kjv", "JHN.3", true), await client.GetJsonAsync<BibleBookmarkDto>("/api/bible/bookmark"));
    }

    [Fact]
    public async Task Shared_key_from_server_settings_works_for_everyone_and_has_a_daily_limit()
    {
        var (_, email) = await factory.CreateAccountAsync("Zdarma");
        using var client = await factory.LoginAsAsync(email);
        var settings = factory.Services.GetRequiredService<IConfiguration>();

        try
        {
            // Placený klíč se pro všechny nepoužije, bezplatný ano.
            settings["Ai:SharedKey"] = "sk-ant-placeny-klic-serveru";
            Assert.Equal("none", (await client.GetJsonAsync<CommentKeyDto>("/api/bible/key")).Source);
            settings["Ai:SharedKey"] = FakeGeminiKey;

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
            settings["Ai:SharedKey"] = null;
        }

        Assert.Equal("none", (await client.GetJsonAsync<CommentKeyDto>("/api/bible/key")).Source);
    }
}
