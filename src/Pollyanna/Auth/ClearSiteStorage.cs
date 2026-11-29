namespace Pollyanna.Auth;

/// <summary>
/// Sign-out and account deletion clear whatever Pollyanna stored on the device, a service worker
/// and its caches included (spec §17 "What gets cleared"). Only <c>"storage"</c>: never
/// <c>"cookies"</c>, which reaches the whole registrable domain and so the family's identity
/// provider, and not <c>"cache"</c>, whose support is partial and can hang.
/// </summary>
public static class ClearSiteStorage
{
    public static void AddTo(HttpResponse response) => response.Headers["Clear-Site-Data"] = "\"storage\"";
}
