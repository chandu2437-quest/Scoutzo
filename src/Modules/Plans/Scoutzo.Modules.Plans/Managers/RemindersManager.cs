using System.ComponentModel.DataAnnotations;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Scoutzo.Modules.Notifications.Contracts;
using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.Contracts;
using Scoutzo.Modules.Plans.ExternalServices.WakeupNote;
using Scoutzo.Modules.Plans.Repositories;
using Scoutzo.Modules.Users.Contracts;

namespace Scoutzo.Modules.Plans.Managers;

/// <summary>Configuration section <c>Reminders</c>.</summary>
internal sealed class ReminderOptions
{
    public const string Section = "Reminders";

    /// <summary>
    /// How early a reminder may go out, matching how often the Worker runs (hourly in Azure: a "2 hours before" reminder
    /// arrives 2–3 hours before). Never later than its due time while the Worker is running.
    /// </summary>
    [Range(0, 240)]
    public int SendAheadMinutes { get; set; } = 60;

    /// <summary>Delivery attempts per plan start before giving up (dead-lettered).</summary>
    [Range(1, 20)]
    public int MaxAttempts { get; set; } = 4;

    /// <summary>The web app's address for the email's link (shared with account emails: <c>App:PublicUrl</c>).</summary>
    public Uri? PublicUrl { get; set; }

    /// <summary>
    /// The Worker's wake-up note (a blob, e.g. https://…blob.core.windows.net/worker/reminders.json). Unset = no note: the
    /// Worker checks the database on every run (local development, tests).
    /// </summary>
    public Uri? WakeupBlobUri { get; set; }

    /// <summary>The Worker checks the database at least this often even when the note says nothing is due.</summary>
    [Range(1, 168)]
    public int FullCheckHours { get; set; } = 24;
}

/// <summary>
/// Plan reminders (Sprint 4): off by default, opted into by the owner of a scheduled plan, sent by email to their confirmed
/// address. The due time is worked out from the plan each time (its first timed step, else its start time, else 9 am on
/// its date), so editing the plan moves its reminders and cancelling it (or moving it back to draft) suppresses them
/// (AT-11). Each delivery is recorded against the plan start it was for, so a run never sends the same reminder twice,
/// and a rescheduled plan gets a fresh one. Failures retry with backoff, then stop (dead-lettered) for that start.
/// Delivery is at least once: a crash between sending and recording can repeat one email.
/// </summary>
internal sealed class RemindersManager(
    IReminderRepository reminders,
    IPlansRepository plans,
    IUserContacts contacts,
    IEmailSender email,
    IPlacesProvider places,
    IWeatherProvider weather,
    IReminderWakeupNote note,
    ReminderNudge nudge,
    IOptions<ReminderOptions> options,
    TimeProvider time,
    ILogger<RemindersManager> logger)
{
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan[] Backoff = [TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30), TimeSpan.FromHours(2)];

    /// <summary>When a date-only plan (no times) "starts", for its day-before reminder.</summary>
    private static readonly TimeOnly DateOnlyStart = new(9, 0);

    public async Task<PlanReminders?> GetAsync(Guid userId, Guid planId, CancellationToken ct)
    {
        if (await plans.GetAsync(userId, planId, ct) is not { } plan)
        {
            return null;
        }

        return await ViewAsync(plan, await reminders.ListForPlanAsync(planId, ct), ct);
    }

    public async Task<Result<PlanReminders>> SetAsync(Guid userId, Guid planId, SetPlanRemindersRequest request, CancellationToken ct)
    {
        if (await plans.GetAsync(userId, planId, ct) is not { } plan)
        {
            return Result<PlanReminders>.Fail(Outcome.NotFound, "id", "Plan not found.");
        }

        var leads = (request.LeadMinutes ?? []).Distinct().ToList();
        if (leads.Any(l => !ReminderLeads.All.Contains(l)))
        {
            return Result<PlanReminders>.Fail(Outcome.Invalid, "leadMinutes", "leadMinutes can be 1440 (the day before) and/or 120 (2 hours before).");
        }

        var current = await reminders.ListForPlanAsync(planId, ct);
        var adding = leads.Where(l => current.All(r => r.LeadMinutes != l)).ToList();
        if (adding.Count > 0)
        {
            // Turning reminders off always works; turning one on needs a scheduled, dated plan and a confirmed address.
            var view = await ViewAsync(plan, current, ct);
            if (view.Blocked is { } blocked)
            {
                return Result<PlanReminders>.Fail(Outcome.Invalid, blocked == "emailUnconfirmed" ? "email" : "status", blocked switch
                {
                    "notScheduled" => "Schedule the plan before turning on reminders.",
                    "noDate" => "Pick a date before turning on reminders.",
                    _ => "Confirm your email address first, so reminders reach you.",
                });
            }

            if (adding.Contains(ReminderLeads.TwoHours) && StartOf(plan) is { HasTime: false })
            {
                return Result<PlanReminders>.Fail(Outcome.Invalid, "leadMinutes", "Give the plan a start time for a reminder 2 hours before.");
            }
        }

        await reminders.SetForPlanAsync(planId, plan.OwnerId, leads, time.GetUtcNow(), ct);
        if (adding.Count > 0)
        {
            await nudge.NowAsync(ct);
        }

        return Result<PlanReminders>.Ok(await ViewAsync(plan, await reminders.ListForPlanAsync(planId, ct), ct));
    }

    /// <summary>
    /// The Worker's run. With a wake-up note: returns without touching the database while nothing can be due (the
    /// database stays paused); otherwise sends what is due and writes when to look next, unless the API marked the note in
    /// the meantime (its mark wins).
    /// </summary>
    public async Task RunAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var read = await note.ReadAsync(ct);
        if (note.Enabled && read.Note is { } current && current.CheckAfter > now && current.LastCheck > now.AddHours(-options.Value.FullCheckHours))
        {
            logger.LogInformation("Plan reminders: nothing due before {CheckAfter:u}; database not checked", current.CheckAfter);
            return;
        }

        var summary = await SendDueAsync(ct);
        if (note.Enabled)
        {
            var next = summary.NextCheckAfter is { } at && at < now.AddHours(options.Value.FullCheckHours) ? at : now.AddHours(options.Value.FullCheckHours);
            await note.WriteAsync(new ReminderWakeup(next < now ? now : next, now), read.Version, conditional: true, ct);
        }
    }

    /// <summary>Sends every reminder due now (or within the send-ahead window). Safe to run again and in parallel.</summary>
    public async Task<ReminderRunSummary> SendDueAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var settings = options.Value;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        // A plan's local date can be a day either side of the UTC date; a day-before reminder needs one more day ahead, and
        // one more again to know the next due time within the next day.
        var candidates = await reminders.ListCandidatesAsync(today.AddDays(-1), today.AddDays(3), ct);
        var summary = new ReminderRunSummary();

        foreach (var group in candidates.GroupBy(r => r.PlanId))
        {
            var plan = await plans.GetByIdAsync(group.Key, ct);
            if (plan is null || plan.Status != PlanStatus.Scheduled || StartOf(plan) is not { } start)
            {
                continue;
            }

            // Reminders due now for this start; when two are due at once (the Worker was down, or the plan was scheduled
            // late), only the closest one goes out and the other is skipped.
            var due = group
                .Where(r => r.SentForStartUtc != start.Utc && r.GaveUpForStartUtc != start.Utc)
                .Where(r => r.LeadMinutes != ReminderLeads.TwoHours || start.HasTime)
                .Where(r => start.Utc.AddMinutes(-r.LeadMinutes) <= now.AddMinutes(settings.SendAheadMinutes) && now < start.Utc)
                .OrderBy(r => r.LeadMinutes)
                .ToList();
            foreach (var (reminder, index) in due.Select((r, i) => (r, i)))
            {
                if (!await reminders.TryClaimAsync(reminder.Id, now, now + Lease, ct))
                {
                    continue;
                }

                if (index > 0)
                {
                    reminder.SentForStartUtc = start.Utc;
                    reminder.SentAt = null;
                    summary.Skipped++;
                    await reminders.SaveDeliveryAsync(reminder, ct);
                    continue;
                }

                if (reminder.AttemptStartUtc != start.Utc)
                {
                    reminder.AttemptStartUtc = start.Utc;
                    reminder.Attempts = 0;
                    reminder.NextAttemptAt = null;
                    reminder.LastError = null;
                }

                if (reminder.NextAttemptAt > now)
                {
                    await reminders.SaveDeliveryAsync(reminder, ct);
                    continue;
                }

                await DeliverAsync(plan, reminder, start, now, settings, summary, ct);
                await reminders.SaveDeliveryAsync(reminder, ct);
            }

            // When the next run must look at the database (after this run's deliveries): the earliest reminder still to send
            // for this start, or to retry.
            foreach (var r in group.Where(r => r.SentForStartUtc != start.Utc && r.GaveUpForStartUtc != start.Utc
                && (r.LeadMinutes != ReminderLeads.TwoHours || start.HasTime) && now < start.Utc))
            {
                var sendable = start.Utc.AddMinutes(-r.LeadMinutes - settings.SendAheadMinutes);
                var at = r.AttemptStartUtc == start.Utc && r.NextAttemptAt is { } retry && retry > sendable ? retry : sendable;
                summary.NextCheckAfter = summary.NextCheckAfter is { } earliest && earliest < at ? earliest : at;
            }
        }

        if (summary.Sent + summary.Failed + summary.GaveUp + summary.Skipped > 0)
        {
            logger.LogInformation("Plan reminders: {Sent} sent, {Failed} to retry, {GaveUp} given up, {Skipped} skipped", summary.Sent, summary.Failed, summary.GaveUp, summary.Skipped);
        }

        return summary;
    }

    private async Task DeliverAsync(PlanRecord plan, ReminderRecord reminder, PlanStart start, DateTimeOffset now, ReminderOptions settings, ReminderRunSummary summary, CancellationToken ct)
    {
        var contact = await contacts.GetAsync(reminder.OwnerId, ct);
        if (contact is not { EmailConfirmed: true } || settings.PublicUrl is not { IsAbsoluteUri: true } baseUrl)
        {
            // Nothing to retry: the address can't be used (or the app's address isn't configured).
            reminder.GaveUpForStartUtc = start.Utc;
            reminder.LastError = contact is null ? "Account not found." : !contact.EmailConfirmed ? "Email not confirmed." : "App:PublicUrl not set.";
            summary.GaveUp++;
            return;
        }

        var (checks, facts) = await ChecksAsync(plan, now, ct);
        var forecast = await WeatherAsync(plan, start, facts, now, ct);
        var status = await email.SendAsync(Message(plan, start, now, contact, new Uri(baseUrl, $"/plans/{plan.Id}"), checks, forecast), ct);
        if (status != EmailSendStatus.Failed)
        {
            // NotConfigured (local development) counts as done: the sender logged it, and retrying wouldn't change anything.
            reminder.SentForStartUtc = start.Utc;
            reminder.SentAt = now;
            reminder.LastError = status == EmailSendStatus.NotConfigured ? "Email not configured: not sent." : null;
            summary.Sent++;
            return;
        }

        reminder.Attempts++;
        reminder.LastError = "The email provider didn't accept it.";
        if (reminder.Attempts >= settings.MaxAttempts)
        {
            reminder.GaveUpForStartUtc = start.Utc;
            summary.GaveUp++;
            logger.LogWarning("Plan reminder {ReminderId} given up after {Attempts} attempts", reminder.Id, reminder.Attempts);
            return;
        }

        reminder.NextAttemptAt = now + Backoff[Math.Min(reminder.Attempts - 1, Backoff.Length - 1)];
        summary.Failed++;
    }

    /// <summary>
    /// "Changed since you planned", for the email: each place step checked against the provider's live facts (one lookup per
    /// place, at most <see cref="MaxPlaceChecks"/>; nothing stored). A provider failure leaves the reminder as it was.
    /// </summary>
    private async Task<(IReadOnlyList<string> Checks, IReadOnlyList<(string Name, PlanPlaceFacts Facts)> Places)> ChecksAsync(PlanRecord plan, DateTimeOffset now, CancellationToken ct)
    {
        var found = new List<string>();
        var facts = new Dictionary<string, PlanPlaceFacts?>();
        var located = new List<(string Name, PlanPlaceFacts Facts)>();
        foreach (var item in plan.OrderedItems.Where(i => i.PlaceId is not null).Take(MaxPlaceChecks))
        {
            if (!facts.TryGetValue(item.PlaceId!, out var f))
            {
                try
                {
                    f = await places.GetPlaceAsync(item.PlaceId!, ct) is { } p
                        ? new PlanPlaceFacts(p.Category, p.Rating, p.RatingCount, p.PriceLevel, p.Latitude, p.Longitude, p.Address, null, null,
                            Periods: p.Periods, WeekdayHours: p.WeekdayHours, BusinessStatus: p.BusinessStatus)
                        : null;
                }
                catch (Exception e) when (!ct.IsCancellationRequested)
                {
                    logger.LogWarning(e, "Plan reminder: place check failed for plan {PlanId}", plan.Id);
                    f = null;
                }

                facts[item.PlaceId!] = f;
                if (f is { Latitude: not null, Longitude: not null })
                {
                    located.Add((item.PlaceName ?? item.Title, f));
                }
            }

            if (PlaceCheck.Check(item, f, now) is { } check)
            {
                found.Add(check.Message);
            }
        }

        return (found, located);
    }

    private const int MaxPlaceChecks = 8;

    /// <summary>
    /// The forecast for the plan's hours at its first place with a known position (already looked up for the checks above):
    /// one forecast request per email, nothing stored. No place, no country, no provider or a provider failure: no weather
    /// line, and the reminder goes out as it was.
    /// </summary>
    private async Task<PlanWeatherNote?> WeatherAsync(PlanRecord plan, PlanStart start, IReadOnlyList<(string Name, PlanPlaceFacts Facts)> located, DateTimeOffset now, CancellationToken ct)
    {
        if (located.Count == 0 || PlanWeather.CountryOf(plan.Currency, plan.TimeZoneId) is not { } country)
        {
            return null;
        }

        var (name, at) = located[0];
        var (from, to) = PlanWeather.Window(plan, start.Utc, start.HasTime);
        try
        {
            // Today, tomorrow and (for a plan running past midnight) the day after: within the provider's free forecast range.
            var days = Math.Clamp((int)Math.Ceiling((to - now).TotalDays) + 1, 1, 3);
            var forecast = await weather.ForecastAsync(country, Math.Round(at.Latitude!.Value, 2), Math.Round(at.Longitude!.Value, 2), days, ct);
            return forecast is null ? null : PlanWeather.Describe(forecast, from, to, country, name);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(e, "Plan reminder: weather check failed for plan {PlanId}", plan.Id);
            return null;
        }
    }

    private static EmailMessage Message(PlanRecord plan, PlanStart start, DateTimeOffset now, UserContact contact, Uri link, IReadOnlyList<string> checks, PlanWeatherNote? forecast)
    {
        // Worded from the plan's own date, not the reminder's lead (a late day-before reminder can go out on the day).
        var zone = PlanTime.FindZone(plan.TimeZoneId) ?? TimeZoneInfo.Utc;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var day = DateOnly.FromDateTime(start.Local);
        var when = day == today ? "Today" : day == today.AddDays(1) ? "Tomorrow" : "Coming up";
        var startText = start.HasTime ? $" at {Clock(start.Local)}" : "";
        var subject = $"{when}: {plan.Title}{startText}{(checks.Count > 0 ? " (check a stop)" : forecast is { HeadsUp: true } ? " (check the weather)" : "")}";
        var steps = plan.OrderedItems.Take(8).Select(i =>
            $"{(i.StartsAtLocal is { } at ? $"{Clock(at)} · " : "")}{i.Title}{(i.PlaceName is { } place && !string.Equals(place, i.Title, StringComparison.OrdinalIgnoreCase) ? $" at {place}" : "")}");
        var paragraphs = new List<string>
        {
            $"Hi {contact.Name ?? "there"}, a reminder for your plan on {start.Local:dddd d MMMM}{startText}.",
        };
        // Heads-ups first, so they're seen before the steps (and the subject says so).
        paragraphs.AddRange(checks.Select(c => $"Heads up: {c} Open your plan to change it."));
        if (forecast is not null)
        {
            paragraphs.Add(forecast.HeadsUp ? $"Heads up: {forecast.Text}" : forecast.Text);
        }

        paragraphs.AddRange(steps);
        if (plan.Items.Count > 8)
        {
            paragraphs.Add($"…and {plan.Items.Count - 8} more steps.");
        }

        paragraphs.Add("Scheduling isn't booking: check that your tables and tickets are reserved.");
        return new EmailMessage(contact.Email, contact.Name, subject, $"{when}: {plan.Title}", paragraphs,
            new EmailAction("Open your plan", link),
            "You turned on this reminder. You can turn reminders off on the plan's page.");
    }

    private async Task<PlanReminders> ViewAsync(PlanRecord plan, IReadOnlyList<ReminderRecord> current, CancellationToken ct)
    {
        var contact = await contacts.GetAsync(plan.OwnerId, ct);
        var start = StartOf(plan);
        var blocked = plan.Status != PlanStatus.Scheduled ? "notScheduled"
            : start is null ? "noDate"
            : contact is not { EmailConfirmed: true } ? "emailUnconfirmed"
            : null;
        var zone = PlanTime.FindZone(plan.TimeZoneId) ?? TimeZoneInfo.Utc;
        var options = ReminderLeads.All
            .Where(lead => lead != ReminderLeads.TwoHours || start is not { HasTime: false })
            .Select(lead =>
            {
                var on = current.FirstOrDefault(r => r.LeadMinutes == lead);
                var at = start is { } s ? s.Utc.AddMinutes(-lead) : (DateTimeOffset?)null;
                return new PlanReminderOption(lead, lead == ReminderLeads.DayBefore ? "The day before" : "2 hours before",
                    at is { } utc ? TimeZoneInfo.ConvertTime(utc, zone).DateTime : null, at, on is not null,
                    on is not null && start is { } st && on.SentForStartUtc == st.Utc ? on.SentAt : null);
            })
            .ToList();
        return new PlanReminders(contact?.Email, contact?.EmailConfirmed ?? false, blocked, options);
    }

    private readonly record struct PlanStart(DateTimeOffset Utc, DateTime Local, bool HasTime);

    /// <summary>The plan's first timed step, else its start time, else 9 am on its date (local); null when undated.</summary>
    private static PlanStart? StartOf(PlanRecord plan)
    {
        if (plan.Items.Where(i => i.StartsAtUtc is not null && i.StartsAtLocal is not null).MinBy(i => i.StartsAtUtc) is { } first)
        {
            return new PlanStart(first.StartsAtUtc!.Value, first.StartsAtLocal!.Value, true);
        }

        if (plan.StartDate is not { } day)
        {
            return null;
        }

        var zone = PlanTime.FindZone(plan.TimeZoneId) ?? TimeZoneInfo.Utc;
        var local = day.ToDateTime(plan.StartTime ?? DateOnlyStart);
        // A start time that doesn't exist (clocks jump forward) falls back to an hour later.
        var utc = PlanTime.ToUtc(local, zone).Utc ?? PlanTime.ToUtc(local.AddHours(1), zone).Utc;
        return utc is { } at ? new PlanStart(at, local, plan.StartTime is not null) : null;
    }

    private static string Clock(DateTime local) =>
        $"{(local.Hour % 12 == 0 ? 12 : local.Hour % 12)}{(local.Minute > 0 ? $":{local.Minute:00}" : "")} {(local.Hour < 12 ? "am" : "pm")}";
}

/// <summary>What one Worker run did.</summary>
internal sealed class ReminderRunSummary
{
    public int Sent { get; set; }

    public int Failed { get; set; }

    public int GaveUp { get; set; }

    public int Skipped { get; set; }

    /// <summary>
    /// The earliest time a reminder (among plans in the next few days) can need sending or retrying, after this run's
    /// deliveries; a time in the past (e.g. another instance held one) means "look again next run".
    /// </summary>
    public DateTimeOffset? NextCheckAfter { get; set; }
}
