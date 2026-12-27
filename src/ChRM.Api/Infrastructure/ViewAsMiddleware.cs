using ChRM.Application.Common;
using ChRM.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ChRM.Api.Infrastructure;

/// <summary>
/// Pohled správce očima jiného člověka. S lístkem v hlavičce se požadavek vyhodnotí s právy toho člověka,
/// ale projde jen čtení – a nikdy jeho soukromé čtení Bible a komentáře.
/// </summary>
// Ukázka: middleware mezi autentizací a autorizací – vymění totožnost, takže všechna práva dál platí beze změny.
internal sealed class ViewAsMiddleware(RequestDelegate next)
{
    public const string Header = "X-View-As";

    public async Task InvokeAsync(HttpContext context, IViewAsService viewAs)
    {
        if (!context.Request.Path.StartsWithSegments("/api") || context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        if (context.Request.Headers[Header].ToString() is not { Length: > 0 } ticket)
        {
            await viewAs.TouchAsync(context.User, context.RequestAborted);
            await next(context);
            return;
        }

        if (!HttpMethods.IsGet(context.Request.Method))
        {
            await RejectAsync(context, "view-as-read-only", L.T("Jen se díváš, nic se nezměnilo.", "You are only viewing, nothing has changed."));
            return;
        }

        if (context.Request.Path.StartsWithSegments("/api/bible"))
        {
            await RejectAsync(context, "view-as-private", L.T("Čtení a komentáře jsou soukromé, vidí je jen jejich majitel.", "Reading and comments are private, only their owner sees them."));
            return;
        }

        if (await viewAs.ResolveAsync(context.User, ticket, context.RequestAborted) is not { } person)
        {
            await RejectAsync(context, "view-as-ended", L.T("Pohled jako jiný člověk skončil.", "Viewing as another person has ended."));
            return;
        }

        context.User = person;
        await next(context);
    }

    private static Task RejectAsync(HttpContext context, string type, string detail) =>
        Results.Problem(new ProblemDetails { Status = StatusCodes.Status403Forbidden, Type = type, Title = L.T("Přístup odepřen", "Access denied"), Detail = detail })
            .ExecuteAsync(context);
}
