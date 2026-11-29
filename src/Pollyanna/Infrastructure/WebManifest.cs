using Microsoft.AspNetCore.StaticFiles;

namespace Pollyanna.Infrastructure;

/// <summary>
/// <c>/manifest.webmanifest</c>: the installed app's manifest (spec §17 The web manifest), a static
/// file served as <c>application/manifest+json</c>. The installed app checks it on every launch, so
/// it is sent <c>no-cache</c> and a change reaches the app at once; UseStaticFiles sends no
/// Cache-Control of its own.
/// </summary>
public static class WebManifest
{
    public const string Path = "/manifest.webmanifest";

    /// <summary>For <see cref="StaticFileOptions.OnPrepareResponse"/>: marks the manifest <c>no-cache</c>.</summary>
    public static void Revalidate(StaticFileResponseContext file)
    {
        if (file.Context.Request.Path == Path)
            file.Context.Response.Headers.CacheControl = "no-cache";
    }
}
