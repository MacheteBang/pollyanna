using System.Text.RegularExpressions;
using Pollyanna.Data;
using Pollyanna.MockIssuer;
using Pollyanna.Tests.Support;
using static Pollyanna.Tests.Support.Seed;

namespace Pollyanna.Tests;

/// <summary>
/// "On your phone" on /account (spec §7 Account and Words, §12, §17 Inviting people to install):
/// the same steps for everyone, after "Emails" (or "Ways to sign in" with no relay) and before
/// "Sign out", hidden inside the installed app by the stylesheet alone.
/// </summary>
public sealed class OnYourPhoneTests
{
    static readonly MockIdentity Pat = new("pat", "Pat Example", "pat@example.com", true, null);

    static string Squash(string text) => string.Join(" ", text.Split((char[])[' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_account_page_shows_on_your_phone_word_for_word_before_sign_out(bool mail)
    {
        await using var app = await TestApp.StartAsync(mail: mail);
        var (browser, _) = await app.SignInAsync(Pat);
        using var _b = browser;

        var page = await browser.GetPageAsync("/account");

        var main = page.QuerySelector("main")!;
        var section = main.QuerySelector("section#phone")!;
        Assert.Equal("phone-heading", section.GetAttribute("aria-labelledby"));
        Assert.Equal("On your phone", section.QuerySelector("h2#phone-heading")!.TextContent.Trim());
        Assert.Equal(
            "Add Pollyanna to your home screen and it opens like an app.",
            Squash(section.QuerySelector("h2 + p")!.TextContent));
        var steps = section.QuerySelectorAll("ul > li").ToList();
        Assert.Equal(
            [
                "iPhone: tap Share, then \"Add to Home Screen\".",
                "Android: in Chrome, open the ⋮ menu and tap \"Add to home screen\" (or \"Install app\").",
            ],
            steps.Select(li => Squash(li.TextContent)));
        Assert.Equal(["iPhone:", "Android:"], steps.Select(li => li.QuerySelector("b")!.TextContent.Trim()));
        var last = section.Children.Last();
        Assert.Equal("The first time you open it, you may need to sign in again.", Squash(last.TextContent));
        Assert.Contains("small", last.ClassList);
        Assert.Contains("soft", last.ClassList);
        Assert.Contains("group", section.ClassList);

        // Order: the groups' headings, then sign out and delete.
        Assert.Equal(
            mail ? ["Ways to sign in", "Emails", "On your phone"] : ["Ways to sign in", "On your phone"],
            main.QuerySelectorAll("h2").Select(h => h.TextContent.Trim()));
        var order = main.QuerySelectorAll("#logins, #emails, #phone, form[action='/auth/signout'], a[href='/account/delete'].button").ToList();
        Assert.Equal(
            mail ? ["logins", "emails", "phone", "FORM", "A"] : ["logins", "phone", "FORM", "A"],
            order.Select(e => e.Id is { Length: > 0 } id ? id : e.TagName));
    }

    [Fact]
    public async Task The_stylesheet_hides_it_inside_the_installed_app_with_no_script()
    {
        await using var app = await TestApp.StartAsync();
        using var browser = app.NewBrowser();

        var css = await (await browser.GetAsync("/css/tablecloth.css")).Content.ReadAsStringAsync();
        var script = await (await browser.GetAsync("/js/site.js")).Content.ReadAsStringAsync();

        var rule = Regex.Match(css, @"@media\s*\(display-mode:\s*standalone\)\s*\{\s*#phone\s*\{\s*display:\s*none;\s*\}\s*\}");
        Assert.True(rule.Success, "no @media (display-mode: standalone) rule hiding #phone");
        Assert.DoesNotContain("display-mode", script);
        Assert.DoesNotContain("#phone", script);
    }

    [Fact]
    public async Task No_other_page_says_anything_about_installing_and_none_says_pwa()
    {
        // Two providers, so the sign-in page shows its choices instead of going straight to one.
        await using var app = await TestApp.StartAsync(mail: true, providers: [new("google", "Google"), new("work", "Work account")]);
        var (browser, me) = await app.SignInAsync(Pat);
        using var _b = browser;
        var ann = await app.PersonAsync("Ann");
        var id = await app.EventAsync("Stockings", EventStatus.Open, [me], [me, ann]);
        using var stranger = app.NewBrowser();

        string[] signedIn = ["/", "/past", "/whats-new", "/events/new", $"/events/{id}", $"/events/{id}/manage", "/account/delete"];
        var pages = new List<(string Path, string Text)>();
        foreach (var path in signedIn)
            pages.Add((path, (await browser.GetPageAsync(path)).DocumentElement.OuterHtml));
        foreach (var path in (string[])["/auth/login", "/auth/signed-out"])
            pages.Add((path, (await stranger.GetPageAsync(path)).DocumentElement.OuterHtml));

        foreach (var (path, html) in pages)
        {
            Assert.False(html.Contains("home screen", StringComparison.OrdinalIgnoreCase), $"{path} mentions the home screen");
            Assert.False(html.Contains("Install", StringComparison.Ordinal), $"{path} says Install");
            Assert.False(html.Contains("On your phone", StringComparison.Ordinal), $"{path} has On your phone");
            Assert.False(Regex.IsMatch(html, @"\bPWA\b", RegexOptions.IgnoreCase), $"{path} says PWA");
        }
        var account = (await browser.GetPageAsync("/account")).DocumentElement.OuterHtml;
        Assert.False(Regex.IsMatch(account, @"\bPWA\b", RegexOptions.IgnoreCase), "/account says PWA");
    }
}
