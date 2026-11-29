using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Pollyanna.Infrastructure;

/// <summary>
/// <c>GET /sw.js</c>: the service worker (spec §17 The service worker, How a release reaches an
/// installed app). A hand-written template (<c>ServiceWorker.js</c>) filled with the release and each
/// shell file's versioned URL, from the same file-version provider <c>asp-append-version</c> uses, so
/// the script changes whenever a shell file does. No release step and no build step.
/// </summary>
public static partial class ServiceWorker
{
    public const string Path = "/sw.js";

    static readonly string Template = LoadTemplate();

    static string LoadTemplate()
    {
        using var stream = typeof(ServiceWorker).Assembly.GetManifestResourceStream("Pollyanna.Infrastructure.ServiceWorker.js")
            ?? throw new InvalidOperationException("The service worker template is missing from the assembly.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Anonymous and the same for everyone, so it never redirects to sign-in. Sent <c>no-cache</c>:
    /// the browser revalidates it on every check, and a release reaches an installed app at once.
    /// </summary>
    public static void MapServiceWorker(this IEndpointRouteBuilder app) =>
        app.MapGet(Path, (HttpContext http, IFileVersionProvider versions) =>
        {
            http.Response.Headers.CacheControl = "no-cache";
            return Results.Text(Script(versions, http.Request.PathBase), "text/javascript", Encoding.UTF8);
        }).AllowAnonymous();

    static string Script(IFileVersionProvider versions, PathString pathBase)
    {
        var filled = ShellFile().Replace(Template, m => versions.AddFileVersionToPath(pathBase, m.Groups[1].Value));
        // A new cache for every different script, so activating it can drop every older one.
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(filled)))[..12];
        return filled
            .Replace("{{cache}}", $"pollyanna-{Help.Version}-{hash}")
            .Replace("{{release}}", Help.Version);
    }

    /// <summary>A shell file's place in the template: <c>{{/css/tablecloth.css}}</c>.</summary>
    [GeneratedRegex(@"\{\{(/[^{}]+)\}\}")]
    private static partial Regex ShellFile();
}
