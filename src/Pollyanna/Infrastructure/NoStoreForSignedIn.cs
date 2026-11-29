using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Pollyanna.Infrastructure;

/// <summary>
/// Every page that needs a signed-in person is sent <c>Cache-Control: no-store</c>, with a form or
/// without, so no browser or cache keeps it (spec §17 "The service worker", §8). Set here, for every
/// page at once, not page by page and not left to antiforgery. Anonymous pages (the sign-in
/// chooser, the signed-out and error pages) and everything outside Razor Pages (static files,
/// <c>/live</c>, pictures) keep their own rules.
/// </summary>
public sealed class NoStoreForSignedIn : IAsyncPageFilter
{
    public Task OnPageHandlerSelectionAsync(PageHandlerSelectedContext context) => Task.CompletedTask;

    public Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
    {
        if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is null)
            context.HttpContext.Response.Headers.CacheControl = "no-store";
        return next();
    }
}
