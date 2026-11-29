using System.Buffers.Binary;
using System.Net;
using System.Text.Json;
using Pollyanna.Tests.Support;

namespace Pollyanna.Tests;

/// <summary>
/// The installed app's web manifest and its icon set (spec §17 "The web manifest", §12): one static
/// file, the same for everyone, linked from every page.
/// </summary>
public sealed class ManifestTests : IAsyncLifetime
{
    TestApp app = null!;

    // Two providers, so the sign-in chooser is a page and not a redirect.
    public async Task InitializeAsync() => app = await TestApp.StartAsync(providers: [new("work", "Work account")]);
    public async Task DisposeAsync() => await app.DisposeAsync();

    async Task<JsonElement> ManifestAsync()
    {
        using var browser = app.NewBrowser();
        var response = await browser.GetAsync("/manifest.webmanifest");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    [Fact]
    public async Task Signed_out_the_manifest_is_served_as_a_manifest_and_revalidated_every_time()
    {
        using var browser = app.NewBrowser();

        var response = await browser.GetAsync("/manifest.webmanifest");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/manifest+json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("no-cache", response.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task The_manifest_carries_every_field_in_the_table()
    {
        var m = await ManifestAsync();

        Assert.Equal("/", m.GetProperty("id").GetString());
        Assert.Equal("Pollyanna", m.GetProperty("name").GetString());
        Assert.Equal("Pollyanna", m.GetProperty("short_name").GetString());
        Assert.Equal("Pollyanna is your family's gift exchange: everyone draws one name and nobody sees who drew whom.",
            m.GetProperty("description").GetString());
        Assert.Equal("/", m.GetProperty("start_url").GetString());
        Assert.Equal("/", m.GetProperty("scope").GetString());
        Assert.Equal("standalone", m.GetProperty("display").GetString());
        Assert.Equal("#FFFFFF", m.GetProperty("theme_color").GetString());
        Assert.Equal("#FFFFFF", m.GetProperty("background_color").GetString());
        Assert.Equal("en", m.GetProperty("lang").GetString());
        Assert.Equal("ltr", m.GetProperty("dir").GetString());

        var icons = m.GetProperty("icons").EnumerateArray()
            .Select(i => (i.GetProperty("src").GetString(), i.GetProperty("sizes").GetString(), i.GetProperty("type").GetString(), i.GetProperty("purpose").GetString()))
            .ToList();
        Assert.Equal(
        [
            ("/icon-32.png", "32x32", "image/png", "any"),
            ("/icon-192.png", "192x192", "image/png", "any"),
            ("/icon-512.png", "512x512", "image/png", "any"),
            ("/icon-maskable-192.png", "192x192", "image/png", "maskable"),
            ("/icon-maskable-512.png", "512x512", "image/png", "maskable"),
            ("/icon-monochrome-512.png", "512x512", "image/png", "monochrome"),
        ], icons);

        var shortcut = Assert.Single(m.GetProperty("shortcuts").EnumerateArray());
        Assert.Equal("What's new", shortcut.GetProperty("name").GetString());
        Assert.Equal("What's new", shortcut.GetProperty("short_name").GetString());
        Assert.Equal("/whats-new", shortcut.GetProperty("url").GetString());
        Assert.False(shortcut.TryGetProperty("description", out _));
        Assert.Equal(
            [("/icon-shortcut-whats-new-96.png", "96x96"), ("/icon-shortcut-whats-new-192.png", "192x192")],
            shortcut.GetProperty("icons").EnumerateArray().Select(i => (i.GetProperty("src").GetString(), i.GetProperty("sizes").GetString())).ToList());

        // Nothing the table leaves out.
        Assert.Equal(
            ["background_color", "description", "dir", "display", "icons", "id", "lang", "name", "scope", "short_name", "shortcuts", "start_url", "theme_color"],
            m.EnumerateObject().Select(p => p.Name).Order());
    }

    [Fact]
    public async Task Every_icon_the_manifest_names_is_served_as_a_png_at_the_size_it_claims()
    {
        var m = await ManifestAsync();
        var named = m.GetProperty("icons").EnumerateArray()
            .Concat(m.GetProperty("shortcuts").EnumerateArray().SelectMany(s => s.GetProperty("icons").EnumerateArray()))
            .Select(i => (Src: i.GetProperty("src").GetString()!, Sizes: i.GetProperty("sizes").GetString()!))
            .ToList();
        Assert.Equal(8, named.Count);
        using var browser = app.NewBrowser();

        foreach (var (src, sizes) in named)
        {
            var response = await browser.GetAsync(src);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{src} answers {response.StatusCode}");
            Assert.Equal("image/png", response.Content.Headers.ContentType!.MediaType);
            var png = await response.Content.ReadAsByteArrayAsync();
            // The PNG header's width and height, big-endian at bytes 16 and 20.
            var size = $"{BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16))}x{BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20))}";
            Assert.True(sizes == size, $"{src} claims {sizes} but is {size}");
        }
    }

    static void AssertLinksTheManifest(AngleSharp.Dom.IDocument page, string path)
    {
        var link = Assert.Single(page.QuerySelectorAll("link[rel=manifest]"));
        Assert.True(link.GetAttribute("href") == "/manifest.webmanifest", $"{path} links {link.GetAttribute("href")}");
        var theme = Assert.Single(page.QuerySelectorAll("meta[name=theme-color]"));
        Assert.Equal("#FFFFFF", theme.GetAttribute("content"));
    }

    [Theory]
    [InlineData("/auth/login")]
    [InlineData("/auth/signed-out")]
    [InlineData("/auth/deleted")]
    [InlineData("/auth/failed")]
    [InlineData("/error")]
    public async Task Signed_out_pages_link_the_manifest_and_set_a_white_theme_color(string path)
    {
        using var browser = app.NewBrowser();

        var page = await browser.GetPageAsync(path);

        AssertLinksTheManifest(page, path);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/whats-new")]
    [InlineData("/account")]
    [InlineData("/events/new")]
    public async Task Signed_in_pages_link_the_manifest_and_set_a_white_theme_color(string path)
    {
        var (browser, _) = await app.SignInAsync(new("ana", "Ana Example", "ana@example.com", true, null));
        using var _b = browser;

        var page = await browser.GetPageAsync(path);

        AssertLinksTheManifest(page, path);
    }
}
