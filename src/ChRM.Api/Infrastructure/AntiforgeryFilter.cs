using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ChRM.Api.Infrastructure;

/// <summary>
/// Ukázka: ochrana proti CSRF u cookie autentizace – každý POST/PUT/PATCH/DELETE musí poslat
/// antiforgery token v hlavičce X-XSRF-TOKEN (SPA ho získá z GET /api/auth/antiforgery).
/// </summary>
internal sealed class AntiforgeryFilter(IAntiforgery antiforgery) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var method = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method))
        {
            return;
        }

        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Neplatný antiforgery token",
                Detail = "Obnovte stránku a zkuste to znovu.",
            })
            { StatusCode = StatusCodes.Status400BadRequest };
        }
    }
}
