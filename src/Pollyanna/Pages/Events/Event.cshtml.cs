using Pollyanna.Data;
using Pollyanna.Events;
using Pollyanna.Live;
using Pollyanna.WhatsNew;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Pollyanna.Pages.Events;

/// <summary>
/// The event page (spec §7): details, the gift once names are drawn (with the giver's question
/// thread under the bow), a link to the viewer's own giver's questions, the people taking
/// part with their notes, the viewer's own notes editor and "Leave this event". Once
/// revealed, the full pairing list and both threads, read-only and named; once archived, the
/// list if it was revealed (or else the viewer's own slip) and any kept threads. An organizer who
/// isn't a participant goes to manage. Before reveal, only the viewer's own slip and threads are
/// ever looked up.
/// </summary>
public sealed class EventModel(PollyannaDb db, EventManager events, WhatsNewList whatsNew, TimeProvider clock) : EventPageModel(db)
{
    public sealed record ParticipantRow(Guid Id, string Name, bool HasPicture, string Notes) : PersonRow(Id, Name, HasPicture);

    public IReadOnlyList<ParticipantRow> Participants { get; private set; } = [];
    public string MyNotes { get; private set; } = "";
    public bool DoneShopping { get; private set; }
    public bool WantsToLeave { get; private set; }
    /// <summary>The viewer's own slip once names are drawn; null then means it can't be found (spec §5.3).</summary>
    public Slip? Slip { get; private set; }
    /// <summary>The viewer's thread with their recipient, inside the reveal card.</summary>
    public QuestionThread? AskThread { get; private set; }
    /// <summary>The viewer's thread with their own giver, on <c>/events/{id}/questions</c>.</summary>
    public QuestionThread? QuestionsThread { get; private set; }
    /// <summary>
    /// Show the gift untied, at once and with no motion: just after asking something or setting
    /// "done shopping" (the viewer's own action, on the same visit), or at <c>/events/{id}/untie</c>,
    /// where "Untie the bow" goes without the script. Every other visit starts tied (spec §12).
    /// </summary>
    public bool Unfold { get; private set; }
    /// <summary>
    /// Whether untying is a first time (spec §12 The reveal): the full sequence with the name
    /// written. It comes from the assignment's own viewed flag, which a redraw resets with the new
    /// assignment; after a patch the new recipient counts as a first time too.
    /// </summary>
    public bool FirstTime => Slip is { Viewed: false } or { RecipientChanged: true };
    /// <summary>
    /// Whether the page carries the parts between the viewer and their recipient or giver; not on
    /// a live refetch a hint set off (spec §16, <see cref="LiveRefetch.CarriesPairParts"/>).
    /// </summary>
    public bool PairParts => Request.CarriesPairParts();
    /// <summary>Today in UTC, for the day lines of the giver's thread (site.js redoes them in local time).</summary>
    public DateOnly Today { get; private set; }
    /// <summary>Once revealed: who drew whom (spec §4).</summary>
    public IReadOnlyList<Pairing>? Pairings { get; private set; }
    /// <summary>Once revealed: who drew the viewer, to name them on the viewer's questions thread (spec §6).</summary>
    public PersonRow? MyGiver { get; private set; }

    /// <summary>"Untie the bow" without the script: the same page with the gift untied (spec §5.2).</summary>
    public Task<IActionResult> OnGetUntieAsync(Guid id) => ShowAsync(id, untie: true);

    public Task<IActionResult> OnGetAsync(Guid id) => ShowAsync(id, untie: false);

    async Task<IActionResult> ShowAsync(Guid id, bool untie)
    {
        if (!await LoadMembershipAsync(id) || !Membership.CanView)
            return NotFound();
        // An organizer who doesn't take part, or any organizer while it's a draft, has only the
        // organizing page (spec §7 Page head).
        if (!Membership.IsParticipant || Event.Status == EventStatus.Draft)
            return Redirect($"/events/{id}/manage");
        // Seeing the page clears what pointed here, in this same request; a live refetch isn't seeing it (spec §16).
        if (!Request.IsLiveRefetch())
            await whatsNew.SeenAsync(Me, id, $"/events/{id}");

        Participants = await Db.Participants.Where(p => p.EventId == id)
            .Join(Db.People, p => p.PersonId, person => person.Id, (p, person) => new ParticipantRow(
                person.Id, person.DisplayName ?? "Former participant",
                Db.PersonPictures.Any(x => x.PersonId == person.Id), p.Notes))
            .ToListAsync();
        Participants = [.. Participants.OrderBy(p => p.Id != Me).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
        MyNotes = Participants.Single(p => p.Id == Me).Notes;

        var mine = await Db.Participants.Where(p => p.EventId == id && p.PersonId == Me)
            .Select(p => new { p.DoneShopping, p.WantsToLeave }).SingleAsync();
        DoneShopping = mine.DoneShopping;
        WantsToLeave = mine.WantsToLeave;
        Slip = await events.SlipAsync(Membership, Me);
        if (Slip is not null)
            AskThread = await events.GiverThreadAsync(Membership, Me);
        QuestionsThread = await events.RecipientThreadAsync(Membership, Me);
        Unfold = Slip is not null && Membership.IsLive && (untie || TempData["Unfold"] is true);
        Today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        Pairings = await events.PairingsAsync(Membership);
        MyGiver = Pairings?.FirstOrDefault(p => p.Recipient.Id == Me)?.Giver;
        return Page();
    }

    /// <summary>
    /// The gift was untied: posted by the script when it unties, or by "Hide the name" without
    /// the script. Clears the card's markers, and marks the thread read up to the last
    /// message the card showed; says nothing back.
    /// </summary>
    public async Task<IActionResult> OnPostSeenAsync(Guid id, int upto)
    {
        if (!await LoadMembershipAsync(id) || !Membership.CanView)
            return NotFound();
        await events.MarkSlipSeenAsync(Membership, Me, upto);
        return LocalRedirect($"/events/{id}#gift");
    }

    /// <summary>The giver asks their recipient something; the card comes back unfolded at the thread.</summary>
    public async Task<IActionResult> OnPostAskAsync(Guid id, string? body)
    {
        if (!await LoadMembershipAsync(id) || !Membership.CanView)
            return NotFound();
        TempData["Unfold"] = true;
        return Finish(await events.AskAsync(Membership, Me, body), $"/events/{id}#ask", at: "ask");
    }

    public async Task<IActionResult> OnPostShoppingAsync(Guid id, bool done)
    {
        if (!await LoadMembershipAsync(id) || !Membership.CanView)
            return NotFound();
        TempData["Unfold"] = true;
        return Finish(await events.SetDoneShoppingAsync(Membership, Me, done), $"/events/{id}#shopping");
    }

    public async Task<IActionResult> OnPostStayAsync(Guid id)
    {
        if (!await LoadMembershipAsync(id) || !Membership.CanView)
            return NotFound();
        return Finish(await events.StayAsync(Membership, Me), $"/events/{id}");
    }

    public async Task<IActionResult> OnPostNotesAsync(Guid id, string? notes)
    {
        if (!await LoadMembershipAsync(id) || !Membership.CanView)
            return NotFound();
        return Finish(await events.UpdateNotesAsync(Membership, Me, notes), $"/events/{id}#your-notes");
    }
}
