using System.Net;
using Pollyanna.Data;
using Pollyanna.MockIssuer;
using Pollyanna.Tests.Support;
using static Pollyanna.Tests.Support.Seed;

namespace Pollyanna.Tests;

/// <summary>
/// The secrecy groundwork for caching (spec §17 "The service worker", §8): no browser or cache
/// keeps a signed-in page, and signing out or deleting an account clears what Pollyanna stored on
/// the device with <c>Clear-Site-Data: "storage"</c>.
/// </summary>
public sealed class NoStoreTests : IAsyncLifetime
{
    TestApp app = null!;
    TestBrowser ana = null!;
    Guid anaId, ev;

    static readonly MockIdentity Ana = new("ana", "Ana Example", "ana@example.com", true, null);

    public async Task InitializeAsync()
    {
        // Two providers, so /auth/login is the chooser page rather than a redirect.
        app = await TestApp.StartAsync(providers: [new("work", "Work account")]);
        (ana, anaId) = await app.SignInAsync(Ana);
        var bob = await app.PersonAsync("Bob");
        var carol = await app.PersonAsync("Carol");
        // Ana organizes and takes part, so every event page is hers to see.
        ev = await app.EventAsync("Stockings", EventStatus.Open, [anaId], [anaId, bob, carol]);
        await app.SealAsync(ev, Loop(anaId, bob, carol));
    }

    public async Task DisposeAsync()
    {
        ana.Dispose();
        await app.DisposeAsync();
    }

    static bool NoStore(HttpResponseMessage response) => response.Headers.CacheControl?.NoStore == true;

    static IEnumerable<string> ClearSiteData(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Clear-Site-Data", out var values) ? values : [];

    /// <summary>Every page that needs a signed-in person, with a form or without.</summary>
    IEnumerable<string> SignedInPages =>
    [
        "/", $"/events/{ev}", $"/events/{ev}/questions", $"/events/{ev}/manage", $"/events/{ev}/leave", "/events/new",
        "/whats-new", "/past", "/account", "/account/delete",
    ];

    [Fact]
    public async Task Every_signed_in_page_sends_no_store_with_or_without_a_form()
    {
        foreach (var path in SignedInPages)
        {
            var response = await ana.GetAsync(path);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{path}: {response.StatusCode}");
            Assert.True(NoStore(response), $"{path} sent Cache-Control: {response.Headers.CacheControl}");
        }
    }

    [Fact]
    public async Task Anonymous_pages_and_static_files_keep_their_own_rules()
    {
        using var anonymous = app.NewBrowser();
        // The sign-in chooser, the pages after signing out or deleting, an error page and a missing
        // page; then the static files. Signed in, an anonymous page is still anonymous.
        string[] anonymousPages = ["/auth/login", "/auth/signed-out", "/auth/deleted", "/error/500", "/no/such/page"];
        string[] staticFiles = ["/css/tablecloth.css", "/js/site.js", "/favicon.svg", "/fonts/figtree-latin-400-normal.woff2"];
        foreach (var browser in new[] { anonymous, ana })
            foreach (var path in anonymousPages.Concat(staticFiles))
            {
                var response = await browser.GetAsync(path);
                Assert.False(NoStore(response), $"{path} sent Cache-Control: {response.Headers.CacheControl}");
            }
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync("/auth/login")).StatusCode);
    }

    [Fact]
    public async Task The_live_stream_keeps_its_own_headers()
    {
        using var response = await ana.App.SendAsync(new HttpRequestMessage(HttpMethod.Get, "/live"), HttpCompletionOption.ResponseHeadersRead);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cacheControl = response.Headers.CacheControl!;
        Assert.True(cacheControl is { NoCache: true, NoStore: true, Private: false, MaxAge: null });
        Assert.Equal(["no-cache"], response.Headers.Pragma.Select(p => p.ToString()));
    }

    [Fact]
    public async Task Signing_out_clears_the_sites_storage_and_nothing_else()
    {
        var response = await ana.SubmitOnAsync("/account", "/auth/signout");

        Assert.Equal("/auth/signed-out", response.Headers.Location?.OriginalString);
        Assert.Equal(["\"storage\""], ClearSiteData(response));
    }

    [Fact]
    public async Task Deleting_the_account_clears_the_sites_storage_and_nothing_else()
    {
        // Someone in no event, so nothing stands in the way.
        var (dee, _) = await app.SignInAsync(new MockIdentity("dee", "Dee", "dee@example.com", true, null));
        using var _d = dee;

        var response = await dee.PostWithTokenAsync("/account", "/account/delete");

        Assert.Equal("/auth/deleted", response.Headers.Location?.OriginalString);
        Assert.Equal(["\"storage\""], ClearSiteData(response));
    }

    [Fact]
    public async Task A_refused_deletion_clears_nothing()
    {
        // Ana organizes a drawn event alone, so deleting her account is refused.
        var response = await ana.PostWithTokenAsync("/account", "/account/delete");

        Assert.Equal("/account/delete", response.Headers.Location?.OriginalString);
        Assert.Empty(ClearSiteData(response));
    }

    [Fact]
    public async Task No_other_response_sends_clear_site_data()
    {
        using var anonymous = app.NewBrowser();
        foreach (var path in SignedInPages.Concat(["/auth/login", "/auth/signed-out", "/auth/deleted", "/no/such/page", "/css/tablecloth.css"]))
        {
            Assert.Empty(ClearSiteData(await ana.GetAsync(path)));
            Assert.Empty(ClearSiteData(await anonymous.GetAsync(path)));
        }
        // A post that changes something but doesn't end the session.
        Assert.Empty(ClearSiteData(await ana.SubmitOnAsync($"/events/{ev}", $"/events/{ev}/ask", Form(("body", "Socks or a scarf?")))));
        // A fresh sign-in doesn't clear either.
        using var again = app.NewBrowser();
        Assert.Empty(ClearSiteData(await again.SignInAsync(Ana)));
    }
}
