using System.Text.RegularExpressions;
using AngleSharp.Dom;
using Pollyanna.Data;
using Pollyanna.MockIssuer;
using Pollyanna.Tests.Support;
using Microsoft.EntityFrameworkCore;
using static Pollyanna.Tests.Support.Seed;

namespace Pollyanna.Tests;

/// <summary>
/// The rest of the organizing page on "Tablecloth" (spec §7 Organizing an event, items 4 to 6 and
/// the notices): "Who can't draw whom" and "Details and organizers" as closed rows with a summary,
/// "Bigger changes" always open at the bottom, the pairing list in place of the people once
/// revealed, and notices in plain words.
/// </summary>
public sealed class OrganizingChangesTests : IAsyncLifetime
{
    TestApp app = null!;
    TestBrowser browser = null!;
    Guid me;

    public async Task InitializeAsync()
    {
        app = await TestApp.StartAsync();
        (browser, me) = await app.SignInAsync(new MockIdentity("pat", "Pat", "pat@example.com", true, null));
    }

    public async Task DisposeAsync()
    {
        browser.Dispose();
        await app.DisposeAsync();
    }

    static string Manage(Guid ev) => $"/events/{ev}/manage";

    static string Squash(string text) => Regex.Replace(text, @"\s+", " ").Trim();

    async Task<string> NoticeAsync(Guid ev) =>
        Squash((await browser.GetPageAsync(Manage(ev))).QuerySelector(".notice")!.TextContent);

    async Task<(Guid Ann, Guid Bob, Guid Cy, Guid Dee)> FourOthersAsync() =>
        (await app.PersonAsync("Ann"), await app.PersonAsync("Bob"), await app.PersonAsync("Cy"), await app.PersonAsync("Dee"));

    async Task<Guid> DrawnAsync(params Guid[] people)
    {
        var ev = await app.EventAsync("Stockings", EventStatus.Open, [me], people);
        await app.SealAsync(ev, Loop(people));
        return ev;
    }

    // ---------- Notices ----------

    [Fact]
    public async Task Drawing_names_again_says_the_draw_is_undone()
    {
        var (ann, bob, cy, _) = await FourOthersAsync();
        var ev = await DrawnAsync(ann, bob, cy);

        await browser.PostWithTokenAsync(Manage(ev), $"{Manage(ev)}/redraw");

        Assert.Equal("The draw is undone. Draw again when you're ready.", await NoticeAsync(ev));
    }

    [Fact]
    public async Task A_dropout_patch_says_one_person_is_giving_to_someone_new()
    {
        var (ann, bob, cy, dee) = await FourOthersAsync();
        var ev = await DrawnAsync(ann, bob, cy, dee);

        await browser.PostWithTokenAsync(Manage(ev), $"{Manage(ev)}/removeperson", Form(("personId", cy.ToString()), ("change", "Patch")));

        Assert.Equal("Took Cy out. One person is now giving to someone new, and they'll see a notice. Nobody else changed.",
            await NoticeAsync(ev));
    }

    [Fact]
    public async Task A_late_joiner_patch_says_one_person_is_giving_to_someone_new_to_make_room()
    {
        var (ann, bob, cy, dee) = await FourOthersAsync();
        await app.EventAsync("Last year", EventStatus.Archived, [me], [me, dee]);
        var ev = await DrawnAsync(ann, bob, cy);

        await browser.PostWithTokenAsync(Manage(ev), $"{Manage(ev)}/addperson", Form(("personId", dee.ToString()), ("change", "Patch"), ("householdId", "")));

        Assert.Equal("Added Dee. One person is now giving to someone new to make room, and they'll see a notice. Nobody else changed.",
            await NoticeAsync(ev));
    }

    [Fact]
    public async Task Adding_someone_already_in_says_they_are_already_taking_part()
    {
        var ann = await app.PersonAsync("Ann", "ann@example.com");
        var bob = await app.PersonAsync("Bob");
        var ev = await app.EventAsync("Stockings", EventStatus.Open, [me], [ann, bob]);

        await browser.PostWithTokenAsync(Manage(ev), $"{Manage(ev)}/addpeople", Form(("email", "ann@example.com")));

        Assert.Equal("Ann is already taking part.", await NoticeAsync(ev));
    }

    // ---------- Bigger changes ----------

    /// <summary>"Bigger changes": each row's name, short line, button, and whether the button is red.</summary>
    static List<(string Name, string Line, string Button, bool Red)> Changes(IDocument page) =>
        [.. page.QuerySelectorAll("#changes .danger-row").Select(c => (
            Squash(c.QuerySelector(".danger-name")!.TextContent),
            Squash(c.QuerySelector(".danger-text .small")!.TextContent),
            Squash(c.QuerySelector(".danger-button")!.TextContent),
            c.QuerySelector(".danger-button")!.ClassList.Contains("danger-button-red")))];

    static readonly (string, string, string, bool) Redraw = ("Draw names again", "Everyone gets someone new.", "Draw again", false);
    static readonly (string, string, string, bool) Archive = ("Archive this event", "Pairings that haven't been revealed stay hidden.", "Archive", false);
    static readonly (string, string, string, bool) Cancel = ("Cancel this event", "Gone for everyone. Can't be undone.", "Cancel", true);

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.Open)]
    public async Task Before_the_draw_bigger_changes_hold_cancel_alone(EventStatus status)
    {
        var (ann, bob, _, _) = await FourOthersAsync();
        var ev = await app.EventAsync("Stockings", status, [me], [ann, bob]);

        var page = await browser.GetPageAsync(Manage(ev));

        Assert.Equal("Bigger changes", Squash(page.QuerySelector("#changes h2")!.TextContent));
        Assert.Equal([Cancel], Changes(page));
        Assert.Null(page.QuerySelector("#people-menu"));
        Assert.Null(page.QuerySelector("#late"));
        Assert.Null(page.QuerySelector("#dropout"));
    }

    [Fact]
    public async Task Once_drawn_bigger_changes_are_a_red_bordered_box_of_whole_event_changes()
    {
        var (ann, bob, cy, _) = await FourOthersAsync();
        var ev = await DrawnAsync(ann, bob, cy);

        var page = await browser.GetPageAsync(Manage(ev));

        Assert.Equal([Redraw, Archive, Cancel], Changes(page));
        // One box; each row opens its confirmation in place, closed until asked.
        var box = Assert.Single(page.QuerySelectorAll("#changes .danger"));
        Assert.All(box.QuerySelectorAll(".danger-row"), r =>
        {
            Assert.Equal("DETAILS", r.TagName);
            Assert.False(r.HasAttribute("open"));
            Assert.NotNull(r.QuerySelector(".danger-confirm button[type=submit]"));
        });
        Assert.Empty(page.QuerySelectorAll("#changes .button-fill"));
        // The last thing on the page, never inside a fold.
        Assert.Equal("changes", page.QuerySelector("main")!.QuerySelectorAll("section").Last(s => s.ParentElement!.Closest("section") is null).Id);
        Assert.Null(page.QuerySelector("#changes")!.Closest("details"));
    }

    [Fact]
    public async Task Once_drawn_the_people_changes_are_in_a_menu_on_the_heading()
    {
        var (ann, bob, cy, _) = await FourOthersAsync();
        var ev = await DrawnAsync(ann, bob, cy);

        var page = await browser.GetPageAsync(Manage(ev));

        var menu = page.QuerySelector("#people .group-head #people-menu")!;
        Assert.Equal("Change who's taking part", menu.QuerySelector("summary")!.GetAttribute("aria-label"));
        Assert.Equal([
            ("Someone is joining late", $"/events/{ev}/manage?change=late#late"),
            ("Someone is dropping out", $"/events/{ev}/manage?change=dropout#dropout"),
        ], menu.QuerySelectorAll(".menu-list a").Select(a => (Squash(a.TextContent), a.GetAttribute("href")!)));
        // The forms sit under the list, hidden until picked, each with a way out.
        foreach (var id in new[] { "late", "dropout" })
        {
            var panel = page.QuerySelector($"#{id}")!;
            Assert.True(panel.HasAttribute("hidden"));
            Assert.Equal("Never mind", Squash(panel.QuerySelector("[data-closes-change]")!.TextContent));
        }
        var order = page.QuerySelectorAll("#people, #late, #dropout, #rules, #changes").Select(e => e.Id);
        Assert.Equal(["people", "late", "dropout", "rules", "changes"], order);
        // No fold for them, and the old line under the people is gone: the joining-late form says it.
        Assert.Null(page.QuerySelector("#people-changes"));
        Assert.DoesNotContain(page.QuerySelectorAll("main p"),
            p => p.Closest("#late") is null && p.TextContent.Contains("Invitations by email wait"));
    }

    [Theory]
    [InlineData("late")]
    [InlineData("dropout")]
    public async Task Without_the_script_a_menu_item_loads_the_page_with_its_form_open(string change)
    {
        var (ann, bob, cy, _) = await FourOthersAsync();
        var ev = await DrawnAsync(ann, bob, cy);

        var page = await browser.GetPageAsync($"{Manage(ev)}?change={change}");

        Assert.False(page.QuerySelector($"#{change}")!.HasAttribute("hidden"));
        Assert.True(page.QuerySelector($"#{(change == "late" ? "dropout" : "late")}")!.HasAttribute("hidden"));
    }

    [Fact]
    public async Task Before_the_draw_asking_for_a_people_change_opens_nothing()
    {
        var (ann, bob, _, _) = await FourOthersAsync();
        var ev = await app.EventAsync("Stockings", EventStatus.Open, [me], [ann, bob]);

        var page = await browser.GetPageAsync($"{Manage(ev)}?change=late");

        Assert.Null(page.QuerySelector("#late"));
    }

    [Fact]
    public async Task While_someone_waits_to_leave_drawing_again_is_the_next_step_not_a_bigger_change()
    {
        var (ann, bob, cy, _) = await FourOthersAsync();
        var ev = await DrawnAsync(ann, bob, cy);
        await app.WithDbAsync(db => db.Participants.Where(p => p.EventId == ev && p.PersonId == ann)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.WantsToLeave, true)));

        var page = await browser.GetPageAsync(Manage(ev));

        Assert.Equal([Archive, Cancel], Changes(page));
        Assert.NotNull(page.QuerySelector("#dropout"));
        Assert.Null(page.QuerySelector("#reveal"));
        Assert.Contains("Ann asked to leave", page.QuerySelector("#archive")!.TextContent);
    }

    [Fact]
    public async Task Once_revealed_bigger_changes_hold_cancel_alone()
    {
        var (ann, bob, cy, _) = await FourOthersAsync();
        var ev = await app.EventAsync("Stockings", EventStatus.Revealed, [me], [ann, bob, cy]);

        var page = await browser.GetPageAsync(Manage(ev));

        Assert.Equal([Cancel], Changes(page));
        Assert.DoesNotContain("Nothing to change", Squash(page.QuerySelector("#changes")!.TextContent));
        Assert.Null(page.QuerySelector("#people-menu"));
        Assert.Null(page.QuerySelector("#late"));
    }

    [Fact]
    public async Task An_archived_event_has_no_bigger_changes()
    {
        var (ann, bob, cy, _) = await FourOthersAsync();
        var ev = await app.EventAsync("Stockings", EventStatus.Archived, [me], [ann, bob, cy]);

        Assert.Null((await browser.GetPageAsync(Manage(ev))).QuerySelector("#changes"));
    }

    [Fact]
    public async Task The_redraw_confirmation_says_it_in_full_and_draws_again()
    {
        var (ann, bob, cy, _) = await FourOthersAsync();
        var ev = await DrawnAsync(ann, bob, cy);

        var page = await browser.GetPageAsync(Manage(ev));

        var redraw = page.QuerySelector("#redraw")!;
        Assert.Contains("Every assignment is deleted and the event goes back to open, so people and rules can change before you draw again. Everyone is told names were drawn again.",
            Squash(redraw.TextContent));
        Assert.NotNull(redraw.QuerySelector($"form[action='{Manage(ev)}/redraw'] button[type=submit]"));

        await browser.SubmitAsync(page, $"{Manage(ev)}/redraw", match: f => f.Closest("#redraw") is not null);
        Assert.Equal(EventStatus.Open, await app.StatusAsync(ev));
    }

    [Fact]
    public async Task The_dropout_and_late_joiner_confirmations_still_patch()
    {
        var (ann, bob, cy, dee) = await FourOthersAsync();
        await app.EventAsync("Last year", EventStatus.Archived, [me], [me, dee]);
        var erin = await app.PersonAsync("Erin");
        var ev = await DrawnAsync(ann, bob, cy, erin);

        var page = await browser.GetPageAsync(Manage(ev));
        Assert.NotNull(page.QuerySelector($"#dropout form[action='{Manage(ev)}/removeperson'] select[name=personId]"));
        await browser.SubmitAsync(page, $"{Manage(ev)}/removeperson", Form(("personId", cy.ToString()), ("change", "Patch")),
            f => f.Closest("#dropout") is not null);
        Assert.DoesNotContain(cy, await app.ParticipantsAsync(ev));

        page = await browser.GetPageAsync(Manage(ev));
        Assert.NotNull(page.QuerySelector($"#late form[action='{Manage(ev)}/addperson'] input[name=personId][value='{dee}']"));
        await browser.SubmitAsync(page, $"{Manage(ev)}/addperson", Form(("personId", dee.ToString()), ("change", "Patch"), ("householdId", "")),
            f => f.Closest("#late") is not null);
        Assert.Contains(dee, await app.ParticipantsAsync(ev));
        Assert.Equal(EventStatus.Drawn, await app.StatusAsync(ev));
    }

    [Fact]
    public async Task The_cancel_confirmation_says_what_goes_without_slips()
    {
        var (ann, bob, cy, _) = await FourOthersAsync();
        var ev = await DrawnAsync(ann, bob, cy);

        var text = Squash((await browser.GetPageAsync(Manage(ev))).QuerySelector("#cancel")!.TextContent);

        Assert.Contains("Everyone's assignments go, and any question-box messages are deleted.", text);
        Assert.DoesNotMatch(@"\bslips?\b", text);
    }

    // ---------- Folds ----------

    /// <summary>A closed fold-open row: its title, and the summary on its right.</summary>
    static (string Title, string Hint) Fold(IElement fold)
    {
        Assert.Equal("DETAILS", fold.TagName);
        Assert.Contains("fold", fold.ClassList);
        Assert.False(fold.HasAttribute("open"));
        var summary = fold.QuerySelector("summary")!;
        return (Squash(summary.FirstElementChild!.TextContent), Squash(summary.QuerySelector(".fold-hint")!.TextContent));
    }

    [Fact]
    public async Task Who_cant_draw_whom_and_details_are_closed_rows_with_a_summary()
    {
        var (ann, bob, cy, dee) = await FourOthersAsync();
        var olive = await app.PersonAsync("Olive");
        var ev = await app.EventAsync("Stockings", EventStatus.Open, [me, olive], [me, ann, bob, cy, dee]);
        await app.WithDbAsync(async db =>
        {
            var okafors = new Household { EventId = ev, Name = "The Okafors" };
            var lees = new Household { EventId = ev, Name = "The Lees" };
            db.Households.AddRange(okafors, lees);
            await db.SaveChangesAsync();
            (await db.Participants.SingleAsync(p => p.EventId == ev && p.PersonId == ann)).HouseholdId = okafors.Id;
            (await db.Participants.SingleAsync(p => p.EventId == ev && p.PersonId == bob)).HouseholdId = lees.Id;
            db.Exclusions.Add(Exclusion.Between(ev, cy, dee));
            await db.SaveChangesAsync();
        });

        var page = await browser.GetPageAsync(Manage(ev));

        Assert.Equal(("Who can't draw whom", "2 households, 1 rule"), Fold(page.QuerySelector("#rules")!));
        var settings = page.QuerySelector("#settings")!;
        Assert.Equal(("Details and organizers", "2 organizers"), Fold(settings));
        Assert.Contains("Organizers manage the event but don't see who drew whom. Being one doesn't make them a participant.",
            Squash(settings.TextContent));
        // Both sit after the people and before "Bigger changes".
        var order = page.QuerySelectorAll("#people, #rules, #settings, #changes").Select(e => e.Id);
        Assert.Equal(["people", "rules", "settings", "changes"], order);
    }

    [Theory]
    [InlineData(0, 0, "None")]
    [InlineData(1, 0, "1 household")]
    [InlineData(0, 2, "2 rules")]
    public async Task The_summaries_count_what_is_there(int households, int rules, string rulesHint)
    {
        var (ann, bob, cy, dee) = await FourOthersAsync();
        var ev = await app.EventAsync("Stockings", EventStatus.Open, [me], [ann, bob, cy, dee]);
        await app.WithDbAsync(async db =>
        {
            for (var i = 0; i < households; i++)
                db.Households.Add(new Household { EventId = ev, Name = $"House {i}" });
            if (rules > 0) db.Exclusions.Add(Exclusion.Between(ev, ann, bob));
            if (rules > 1) db.Exclusions.Add(Exclusion.Between(ev, cy, dee));
            await db.SaveChangesAsync();
        });

        var page = await browser.GetPageAsync(Manage(ev));

        Assert.Equal(rulesHint, Fold(page.QuerySelector("#rules")!).Hint);
        Assert.Equal("1 organizer", Fold(page.QuerySelector("#settings")!).Hint);
    }

    [Fact]
    public async Task Everything_the_folds_hold_still_works()
    {
        var (ann, bob, cy, dee) = await FourOthersAsync();
        var olive = await app.PersonAsync("Olive");
        await app.EventAsync("Last year", EventStatus.Archived, [me], [me, olive]);
        var ev = await app.EventAsync("Stockings", EventStatus.Open, [me], [ann, bob, cy, dee]);

        await browser.SubmitOnAsync(Manage(ev), $"{Manage(ev)}/savehousehold",
            [new("householdName", "The Okafors"), new("members", ann.ToString()), new("members", bob.ToString())]);
        await browser.SubmitOnAsync(Manage(ev), $"{Manage(ev)}/addrule", Form(("personA", bob.ToString()), ("personB", cy.ToString())));
        await browser.SubmitOnAsync(Manage(ev), $"{Manage(ev)}/addorganizer", Form(("personId", olive.ToString())));
        await browser.SubmitOnAsync(Manage(ev), $"{Manage(ev)}/details",
            Form(("Name", "Stockings 2027"), ("BudgetText", "$30"), ("ExchangeDate", "2027-01-06"), ("PreviousEventId", ""), ("NoRepeatDepth", "1")));

        var page = await browser.GetPageAsync(Manage(ev));
        Assert.Equal("2 organizers", Fold(page.QuerySelector("#settings")!).Hint);
        Assert.Equal("1 household, 1 rule", Fold(page.QuerySelector("#rules")!).Hint);
        var rules = Squash(page.QuerySelector("#rules")!.TextContent);
        Assert.Contains("The Okafors", rules);
        Assert.Contains("Ann, Bob", rules);
        var settings = Squash(page.QuerySelector("#settings")!.TextContent);
        Assert.Contains("Stockings 2027", settings);
        Assert.Contains("$30", settings);
        Assert.Contains("Olive", settings);
    }

    [Fact]
    public async Task Details_that_dont_save_come_back_with_the_fold_open()
    {
        var ev = await app.EventAsync("Stockings", EventStatus.Open, [me], [me]);

        var response = await browser.SubmitOnAsync(Manage(ev), $"{Manage(ev)}/details",
            Form(("Name", ""), ("BudgetText", "$99"), ("ExchangeDate", "2027-01-06"), ("PreviousEventId", ""), ("NoRepeatDepth", "1")));

        var page = await TestBrowser.ParseAsync(response);
        Assert.True(page.QuerySelector("#settings")!.HasAttribute("open"));
        Assert.True(page.QuerySelector("#settings #details details")!.HasAttribute("open"));
        Assert.Contains("Give the event a name.", page.QuerySelector("#details")!.TextContent);
    }

    // ---------- Once revealed ----------

    [Fact]
    public async Task Once_revealed_who_drew_whom_takes_the_place_of_the_people()
    {
        var (ann, bob, _, _) = await FourOthersAsync();
        var ev = await app.EventAsync("Stockings", EventStatus.Open, [me], [me, ann, bob]);
        await app.SealAsync(ev, Loop(me, ann, bob));
        await browser.PostWithTokenAsync(Manage(ev), $"{Manage(ev)}/reveal", Form(("confirmed", "true")));

        var page = await browser.GetPageAsync(Manage(ev));

        Assert.Null(page.QuerySelector("#people"));
        var list = page.QuerySelector("#pairings")!;
        Assert.Equal("Who drew whom", Squash(list.QuerySelector("h2")!.TextContent));
        Assert.Equal(["Ann gave to Bob", "Bob gave to you", "You gave to Ann"],
            list.QuerySelectorAll(".who-drew-whom > li").Select(li => Squash(li.Children.Last().TextContent)).Order());
    }

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.Open)]
    [InlineData(EventStatus.Drawn)]
    [InlineData(EventStatus.Revealed)]
    [InlineData(EventStatus.Archived)]
    public async Task No_string_on_the_page_says_hat_or_slip(EventStatus status)
    {
        var (ann, bob, cy, _) = await FourOthersAsync();
        var ev = await app.EventAsync("Stockings", EventStatus.Open, [me], [me, ann, bob, cy]);
        await app.WithDbAsync(async db =>
        {
            db.Households.Add(new Household { EventId = ev, Name = "The Okafors" });
            db.Exclusions.Add(Exclusion.Between(ev, ann, bob));
            await db.SaveChangesAsync();
        });
        if (status >= EventStatus.Drawn)
            await app.SealAsync(ev, Loop(me, ann, bob, cy));
        await app.WithDbAsync(db => db.Events.Where(e => e.Id == ev).ExecuteUpdateAsync(s => s.SetProperty(e => e.Status, status)));
        await app.WithDbAsync(db => db.Participants.Where(p => p.EventId == ev && p.PersonId == ann)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.WantsToLeave, status == EventStatus.Drawn)));

        var page = await browser.GetPageAsync(Manage(ev));

        Assert.DoesNotMatch(@"\b(hat|slips?|stamp)\b", page.QuerySelector("main")!.TextContent.ToLowerInvariant());
    }
}
