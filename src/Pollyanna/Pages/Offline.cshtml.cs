using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Pollyanna.Pages.Shared;

namespace Pollyanna.Pages;

/// <summary>
/// The offline page (spec §17). It always renders signed out, whoever asks: the layout sees no one,
/// so the masthead has the brand alone (no bell, no name), and no one-shot notice is shown. With
/// the worker's <c>credentials: "omit"</c> fetch, that keeps anyone's name out of the cache.
/// </summary>
public sealed class OfflineModel : PageModel
{
    public void OnGet()
    {
        HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity());
        // The layout's notice is a signed-in post's result; this page never shows one (or uses it up).
        NoticeShown.Mark(HttpContext);
    }
}
