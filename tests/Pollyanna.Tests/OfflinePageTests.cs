using System.Net;
using AngleSharp.Dom;
using Pollyanna.MockIssuer;
using Pollyanna.Tests.Support;

namespace Pollyanna.Tests;

/// <summary>
/// The offline page (spec §17 The offline page, §7 Error pages): anonymous, in the error-page look,
/// always rendered signed out so the service worker's precached copy can't hold anyone's name.
/// </summary>
public sealed class OfflinePageTests : IAsyncLifetime
{
    TestApp app = null!;

    public async Task InitializeAsync() => app = await TestApp.StartAsync();
    public async Task DisposeAsync() => await app.DisposeAsync();

    static readonly MockIdentity Ana = new("ana", "Ana Example", "ana@example.com", true, null);

    [Fact]
    public async Task Signed_out_it_says_Pollyanna_cant_be_reached_with_one_Try_again_link_that_reloads()
    {
        using var browser = app.NewBrowser();

        var response = await browser.GetAsync("/offline");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await TestBrowser.ParseAsync(response);
        Assert.Equal("Can't be reached · Pollyanna", page.Title);
        var lone = Assert.Single(page.QuerySelectorAll("main .lone"));
        Assert.Equal("Pollyanna can't be reached", lone.QuerySelector("h1")!.TextContent.Trim());
        Assert.Equal(["Check your connection, or try again in a minute."],
            lone.QuerySelectorAll("p").Select(p => p.TextContent.Trim()));
        var link = Assert.Single(lone.QuerySelectorAll("a"));
        Assert.Equal("Try again", link.TextContent.Trim());
        Assert.Equal("", link.GetAttribute("href"));
        Assert.DoesNotContain("Back to your events", page.Body!.TextContent);

        // The error-page look: the girl at 130px above the heading, no cloth.
        var girl = Assert.Single(page.QuerySelectorAll("main svg.girl"));
        Assert.Equal("130", girl.GetAttribute("width"));
        Assert.True(girl.CompareDocumentPosition(lone.QuerySelector("h1")!).HasFlag(DocumentPositions.Following));
        Assert.Empty(page.QuerySelectorAll(".cloth, .panel"));

        // Rendered through the normal layout, so it links the same stylesheet as every page.
        var other = await TestBrowser.ParseAsync(await browser.GetAsync("/auth/failed"));
        Assert.Equal(other.QuerySelector("link[rel=stylesheet]")!.GetAttribute("href"),
            page.QuerySelector("link[rel=stylesheet]")!.GetAttribute("href"));
    }

    [Fact]
    public async Task Signed_in_it_is_the_same_page_byte_for_byte_with_no_bell_and_no_name()
    {
        using var stranger = app.NewBrowser();
        var signedOut = await (await stranger.GetAsync("/offline")).Content.ReadAsStringAsync();
        var (browser, _) = await app.SignInAsync(Ana);
        using var _b = browser;

        var response = await browser.GetAsync("/offline");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var signedIn = await response.Content.ReadAsStringAsync();
        Assert.Equal(signedOut, signedIn);
        var page = await TestBrowser.ParseAsync(response);
        Assert.Empty(page.QuerySelectorAll("header.masthead nav, header.masthead a[href='/account'], header.masthead a[href='/whats-new']"));
        Assert.DoesNotContain("Ana", signedIn);
    }

    [Fact]
    public async Task It_doesnt_show_or_use_up_a_waiting_notice()
    {
        using var stranger = app.NewBrowser();
        var signedOut = await (await stranger.GetAsync("/offline")).Content.ReadAsStringAsync();
        var (browser, _) = await app.SignInAsync(Ana);
        using var _b = browser;
        var created = await browser.SubmitOnAsync("/events/new", "/events/new",
            [new("Name", "Stockings 2026"), new("BudgetText", "$25"), new("ExchangeDate", "2026-12-24"),
             new("TakePart", "true"), new("PreviousEventId", ""), new("NoRepeatDepth", "1")]);
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);

        Assert.Equal(signedOut, await (await browser.GetAsync("/offline")).Content.ReadAsStringAsync());

        // The notice still waits for the page it was meant for.
        var manage = await browser.GetPageAsync(created.Headers.Location!.OriginalString);
        Assert.NotNull(manage.QuerySelector(".notice"));
    }
}
