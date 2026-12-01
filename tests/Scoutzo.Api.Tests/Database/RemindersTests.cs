using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.ExternalServices.WakeupNote;
using Scoutzo.Modules.Plans.Managers;
using Scoutzo.Modules.Plans.Repositories;

namespace Scoutzo.Api.Tests.Database;

[Collection(SqlServerCollection.Name)]
public class RemindersTests(SqlServerFixture db)
{
    private const string ConfirmSubject = "Confirm your email for Scoutzo";

    // A Saturday well ahead, so the API never sees the plan as past; the reminder runs use their own clock.
    private static readonly DateOnly Day = Enumerable.Range(10, 7).Select(DateOnly.FromDateTime(DateTime.UtcNow).AddDays).First(d => d.DayOfWeek == DayOfWeek.Saturday);

    /// <summary>19:00 in Kolkata (UTC+5:30) on <see cref="Day"/>.</summary>
    private static readonly DateTimeOffset Start = new(Day.ToDateTime(new TimeOnly(13, 30)), TimeSpan.Zero);

    [Fact]
    public async Task Owners_opt_in_after_scheduling_with_a_confirmed_email()
    {
        var (owner, email) = await OwnerAsync(confirm: false);
        var id = await PlanAsync(owner, "Date night", (19, 0), schedule: false);

        var view = await (await owner.GetAsync($"/api/plans/{id}/reminders")).Json();
        Assert.Equal("notScheduled", view.GetProperty("blocked").GetString());
        Assert.Equal(400, (int)(await owner.PutAsJsonAsync($"/api/plans/{id}/reminders", new { leadMinutes = new[] { 1440 } })).StatusCode);

        await ScheduleAsync(owner, id);
        view = await (await owner.GetAsync($"/api/plans/{id}/reminders")).Json();
        Assert.Equal("emailUnconfirmed", view.GetProperty("blocked").GetString());
        Assert.Equal(email, view.GetProperty("email").GetString());
        var refused = await (await owner.PutAsJsonAsync($"/api/plans/{id}/reminders", new { leadMinutes = new[] { 1440 } })).Json();
        Assert.True(refused.GetProperty("errors").TryGetProperty("email", out _));

        await ConfirmAsync(email);
        var set = await owner.PutAsJsonAsync($"/api/plans/{id}/reminders", new { leadMinutes = new[] { 1440, 120 } });
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        var options = (await set.Json()).GetProperty("options").EnumerateArray().ToList();
        Assert.All(options, o => Assert.True(o.GetProperty("on").GetBoolean()));
        Assert.Equal(Day.AddDays(-1).ToDateTime(new TimeOnly(19, 0)), options[0].GetProperty("sendsAtLocal").GetDateTime()); // the day before
        Assert.Equal(Day.ToDateTime(new TimeOnly(17, 0)), options[1].GetProperty("sendsAtLocal").GetDateTime()); // 2 hours before

        // Bad values, other people's plans, and turning reminders off (always allowed).
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/plans/{id}/reminders", new { leadMinutes = new[] { 30 } })).StatusCode);
        var stranger = await ApiClient.SignedInAsync(db.Factory);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/plans/{id}/reminders")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync($"/api/plans/{id}/reminders", new { leadMinutes = Array.Empty<int>() })).StatusCode);
        var off = await (await owner.PutAsJsonAsync($"/api/plans/{id}/reminders", new { leadMinutes = Array.Empty<int>() })).Json();
        Assert.All(off.GetProperty("options").EnumerateArray(), o => Assert.False(o.GetProperty("on").GetBoolean()));

        // A plan with a date but no times offers only the day before (9 am the day before).
        var dateOnly = await PlanAsync(owner, "Beach day", null, schedule: true);
        var dayOnly = (await (await owner.GetAsync($"/api/plans/{dateOnly}/reminders")).Json()).GetProperty("options").EnumerateArray().Single();
        Assert.Equal(1440, dayOnly.GetProperty("leadMinutes").GetInt32());
        Assert.Equal(Day.AddDays(-1).ToDateTime(new TimeOnly(9, 0)), dayOnly.GetProperty("sendsAtLocal").GetDateTime());
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/plans/{dateOnly}/reminders", new { leadMinutes = new[] { 120 } })).StatusCode);
    }

    [Fact]
    public async Task The_worker_sends_each_reminder_once_follows_changes_and_suppresses_cancelled_plans()
    {
        var (owner, email) = await OwnerAsync(confirm: true);
        var id = await PlanAsync(owner, "Date night", (19, 0), schedule: true);
        await owner.PutAsJsonAsync($"/api/plans/{id}/reminders", new { leadMinutes = new[] { 1440, 120 } });

        await RunAt(Start.AddHours(-26)); // nothing due yet
        Assert.Empty(Sent(email));

        await RunAt(Start.AddHours(-24.5)); // the day before (sent up to an hour early)
        var first = Assert.Single(Sent(email));
        Assert.Equal("Tomorrow: Date night at 7 pm", first.Subject);
        Assert.Contains(first.Paragraphs, p => p.StartsWith("7 pm · Dinner", StringComparison.Ordinal));
        Assert.Equal($"/plans/{id}", first.Action!.Url.AbsolutePath);
        await RunAt(Start.AddHours(-24.4)); // a second run sends nothing new
        Assert.Single(Sent(email));

        await RunAt(Start.AddHours(-2.5)); // 2 hours before
        Assert.Equal("Today: Date night at 7 pm", Sent(email)[1].Subject);
        await RunAt(Start.AddHours(-1));
        Assert.Equal(2, Sent(email).Count);

        // Moving the plan moves its reminders: both are due again for the new start, and only the closer one goes out.
        var plan = await (await owner.GetAsync($"/api/plans/{id}")).Json();
        var step = plan.GetProperty("items")[0].GetProperty("id").GetGuid();
        await owner.PutAsJsonAsync($"/api/plans/{id}/items/{step}", new { title = "Dinner", startsAt = $"{Day:yyyy-MM-dd}T21:00:00" });
        await RunAt(Start.AddHours(2 - 2.5));
        Assert.Equal(3, Sent(email).Count);
        Assert.Equal("Today: Date night at 9 pm", Sent(email)[2].Subject);

        // AT-11: a cancelled plan's reminders are never sent.
        var cancelled = await PlanAsync(owner, "Brunch", (11, 0), schedule: true);
        await owner.PutAsJsonAsync($"/api/plans/{cancelled}/reminders", new { leadMinutes = new[] { 1440 } });
        await owner.PatchAsJsonAsync($"/api/plans/{cancelled}", new { status = "cancelled" });
        await RunAt(Start.AddHours(-32)); // when Brunch's day-before reminder would be due
        Assert.DoesNotContain(Sent(email), m => m.Subject.Contains("Brunch", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_reminder_says_when_a_stop_has_closed_or_wont_be_open_at_its_time()
    {
        var (owner, email) = await OwnerAsync(confirm: true);
        var created = await owner.PostAsJsonAsync("/api/plans", new
        {
            title = "Evening out", timeZone = "Asia/Kolkata", startDate = $"{Day:yyyy-MM-dd}", clientDraftId = Guid.NewGuid(),
            items = new object[]
            {
                new { itemType = "custom", title = "Dinner", startsAt = $"{Day:yyyy-MM-dd}T19:00:00", endsAt = $"{Day:yyyy-MM-dd}T20:30:00", placeId = "ChIJearly", placeName = "Early Kitchen" },
                new { itemType = "custom", title = "Dessert", startsAt = $"{Day:yyyy-MM-dd}T21:00:00", placeId = "ChIJgone", placeName = "Gone Scoops" },
                new { itemType = "custom", title = "Walk", startsAt = $"{Day:yyyy-MM-dd}T21:30:00", placeId = "ChIJpark", placeName = "Lake Park" },
            },
        });
        var id = (await created.Json()).GetProperty("plan").GetProperty("id").GetGuid();
        await ScheduleAsync(owner, id);
        await owner.PutAsJsonAsync($"/api/plans/{id}/reminders", new { leadMinutes = new[] { 1440 } });

        var places = new HomePlacesTests.FakePlaces();
        // Saturday (6) 11:00–18:00 only; closed for good; open around the clock.
        places.Known["ChIJearly"] = Place("ChIJearly", "Early Kitchen", [new OpeningPeriod(6, "11:00", 6, "18:00")]);
        places.Known["ChIJgone"] = Place("ChIJgone", "Gone Scoops", null) with { BusinessStatus = PlaceBusinessStatus.ClosedPermanently };
        places.Known["ChIJpark"] = Place("ChIJpark", "Lake Park", [new OpeningPeriod(0, "00:00", null, null)]);

        await using (var scope = db.Factory.Services.CreateAsyncScope())
        {
            var reminders = ActivatorUtilities.CreateInstance<RemindersManager>(scope.ServiceProvider, new FixedTime(Start.AddHours(-24)), places);
            await reminders.SendDueAsync(CancellationToken.None);
        }

        var sent = Assert.Single(Sent(email));
        Assert.Equal("Tomorrow: Evening out at 7 pm (check a stop)", sent.Subject);
        var heads = sent.Paragraphs.Where(p => p.StartsWith("Heads up:", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, heads.Count);
        Assert.Contains("Early Kitchen isn't open for 7 pm–8:30 pm on Saturday by its regular hours (11:00 AM – 6:00 PM).", heads[0]);
        Assert.Contains("Gone Scoops as permanently closed", heads[1]);
        Assert.DoesNotContain(heads, h => h.Contains("Lake Park", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_reminder_carries_the_forecast_for_the_plans_hours_and_flags_rain_or_warnings()
    {
        var (owner, email) = await OwnerAsync(confirm: true);
        var created = await owner.PostAsJsonAsync("/api/plans", new
        {
            title = "Lake evening", timeZone = "Asia/Kolkata", startDate = $"{Day:yyyy-MM-dd}", clientDraftId = Guid.NewGuid(),
            items = new object[]
            {
                new { itemType = "custom", title = "Walk", startsAt = $"{Day:yyyy-MM-dd}T19:00:00", endsAt = $"{Day:yyyy-MM-dd}T20:30:00", placeId = "ChIJpark", placeName = "Lake Park" },
            },
        });
        var id = (await created.Json()).GetProperty("plan").GetProperty("id").GetGuid();
        await ScheduleAsync(owner, id);
        await owner.PutAsJsonAsync($"/api/plans/{id}/reminders", new { leadMinutes = new[] { 1440, 120 } });

        var places = new HomePlacesTests.FakePlaces();
        places.Known["ChIJpark"] = Place("ChIJpark", "Lake Park", [new OpeningPeriod(0, "00:00", null, null)]);
        // 18:30 and 19:30 local are the hours the plan covers; the wet 22:30 hour is after it and doesn't count.
        WeatherHour Hour(double offsetHours, double c, int rain, string condition) =>
            new(Start.AddHours(offsetHours), "", c, rain, 10, condition, false);
        WeatherForecast Forecast(int rain, params WeatherAlert[] alerts) => new("WeatherAPI.com", null, "Asia/Kolkata", [],
            [Hour(-0.5, 27.4, 10, "Partly cloudy"), Hour(0.5, 25.6, rain, "Light rain"), Hour(3.5, 22, 95, "Heavy rain")], alerts, null, Start.AddHours(-24));

        // The day before: a calm forecast is one plain line, and the subject is unchanged.
        var calm = new RoutingWeatherTests.FakeWeather(Forecast(20));
        await using (var scope = db.Factory.Services.CreateAsyncScope())
        {
            await ActivatorUtilities.CreateInstance<RemindersManager>(scope.ServiceProvider, new FixedTime(Start.AddHours(-24)), places, calm).SendDueAsync(CancellationToken.None);
        }

        var first = Assert.Single(Sent(email));
        Assert.Equal("Tomorrow: Lake evening at 7 pm", first.Subject);
        Assert.Contains("Forecast near Lake Park: partly cloudy, 26–27°C, 20% chance of rain (from WeatherAPI.com; forecasts change).", first.Paragraphs);
        Assert.DoesNotContain(first.Paragraphs, p => p.StartsWith("Heads up:", StringComparison.Ordinal));
        Assert.Equal((17.4, 78.4), calm.Asked); // the first place's position, rounded

        // Two hours before: rain is now likely and a warning is in effect, so the email leads with it.
        var warning = new WeatherAlert("Thunderstorm Warning", "Thunderstorm warning for Hyderabad", "Severe", null, Start.AddHours(-3), Start.AddHours(2), null, null);
        var expired = new WeatherAlert("Heat Advisory", "Heat advisory", "Moderate", null, Start.AddHours(-30), Start.AddHours(-6), null, null);
        await using (var scope = db.Factory.Services.CreateAsyncScope())
        {
            await ActivatorUtilities.CreateInstance<RemindersManager>(scope.ServiceProvider, new FixedTime(Start.AddHours(-2)), places,
                new RoutingWeatherTests.FakeWeather(Forecast(70, warning, expired))).SendDueAsync(CancellationToken.None);
        }

        var second = Sent(email)[1];
        Assert.Equal("Today: Lake evening at 7 pm (check the weather)", second.Subject);
        var heads = Assert.Single(second.Paragraphs, p => p.StartsWith("Heads up:", StringComparison.Ordinal));
        Assert.Contains("Official weather warning near Lake Park during your plan: Thunderstorm Warning.", heads);
        Assert.Contains("Rain is likely during your plan (70% chance).", heads);
        Assert.DoesNotContain("Heat Advisory", heads);
        Assert.DoesNotContain("95%", heads);
    }

    [Fact]
    public void The_weather_line_uses_the_plans_country_and_says_nothing_without_one_or_without_hours()
    {
        Assert.Equal("US", PlanWeather.CountryOf("USD", "Europe/London"));
        Assert.Equal("IN", PlanWeather.CountryOf(null, "Asia/Kolkata"));
        Assert.Equal("US", PlanWeather.CountryOf(null, "America/Chicago"));
        Assert.Null(PlanWeather.CountryOf(null, "America/Toronto"));
        Assert.Null(PlanWeather.CountryOf("EUR", "Europe/Paris"));

        var forecast = new WeatherForecast("WeatherAPI.com", null, null, [], [new(Start, "", 20, 0, 5, "Clear", false)], [], null, Start);
        Assert.Equal("Forecast near Klyde Warren Park: clear, 68°F, 0% chance of rain (from WeatherAPI.com; forecasts change).",
            PlanWeather.Describe(forecast, Start, Start.AddHours(2), "US", "Klyde Warren Park")!.Text);
        Assert.Null(PlanWeather.Describe(forecast, Start.AddDays(2), Start.AddDays(2).AddHours(2), "US", "x")); // beyond the forecast: no guess
    }

    private static PlaceCandidate Place(string id, string name, IReadOnlyList<OpeningPeriod>? periods) =>
        new("google", id, name, "Restaurant", null, 17.4, 78.4, 4.5, 100, null, AvailabilityStatus.Unknown,
            ["Monday: 11:00 AM – 6:00 PM", "Tuesday: 11:00 AM – 6:00 PM", "Wednesday: 11:00 AM – 6:00 PM", "Thursday: 11:00 AM – 6:00 PM",
             "Friday: 11:00 AM – 6:00 PM", "Saturday: 11:00 AM – 6:00 PM", "Sunday: Closed"],
            null, [], [], "https://maps.example/" + id, null, DateTimeOffset.UtcNow, Periods: periods);

    [Fact]
    public async Task Failed_reminders_retry_with_backoff_then_stop()
    {
        var (owner, email) = await OwnerAsync(confirm: true);
        var id = await PlanAsync(owner, "Movie night", (19, 0), schedule: true);
        await owner.PutAsJsonAsync($"/api/plans/{id}/reminders", new { leadMinutes = new[] { 1440 } });
        db.Emails.Fail(email);
        var due = Start.AddHours(-24);
        var before = db.Emails.Attempts(email);

        await RunAt(due);
        Assert.Equal(before + 1, db.Emails.Attempts(email));
        await RunAt(due.AddMinutes(2)); // waiting 5 minutes
        Assert.Equal(before + 1, db.Emails.Attempts(email));
        await RunAt(due.AddMinutes(6));
        await RunAt(due.AddMinutes(40)); // then 30 minutes
        await RunAt(due.AddHours(3)); // then 2 hours: the 4th and last attempt
        Assert.Equal(before + 4, db.Emails.Attempts(email));

        db.Emails.Fail(email, failing: false);
        await RunAt(due.AddHours(6)); // given up (dead-lettered) for this start: no more attempts
        Assert.Equal(before + 4, db.Emails.Attempts(email));
        Assert.Empty(Sent(email));
    }

    [Fact]
    public async Task With_a_wake_up_note_the_worker_leaves_the_database_alone_until_something_can_be_due()
    {
        var (owner, email) = await OwnerAsync(confirm: true);
        var id = await PlanAsync(owner, "Karaoke", (19, 0), schedule: true);
        await owner.PutAsJsonAsync($"/api/plans/{id}/reminders", new { leadMinutes = new[] { 120 } });
        var note = new MemoryNote();
        var dueRun = Start.AddHours(-2.5);

        // The note says nothing is due before tomorrow and the database was checked an hour ago: no check, no email.
        note.Set(new ReminderWakeup(dueRun.AddDays(1), dueRun.AddHours(-1)));
        await RunWithNote(note, dueRun);
        Assert.Empty(Sent(email));

        // Something changed (the API nudges): the next run checks, sends, and writes when to look next.
        await using (var scope = db.Factory.Services.CreateAsyncScope())
        {
            await new ReminderNudge(note, scope.ServiceProvider.GetRequiredService<IReminderRepository>(), new FixedTime(dueRun.AddMinutes(-5))).NowAsync(CancellationToken.None);
        }

        Assert.Equal(dueRun.AddMinutes(-5), note.Current!.CheckAfter);
        Assert.Equal(dueRun.AddHours(-1), note.Current.LastCheck); // a nudge keeps the last check
        await RunWithNote(note, dueRun);
        Assert.Equal("Today: Karaoke at 7 pm", Assert.Single(Sent(email)).Subject);
        Assert.Equal(dueRun, note.Current!.LastCheck);
        Assert.True(note.Current.CheckAfter > dueRun, "nothing else is due for this plan, so the next check is later");

        // A full check still happens once a day, even when the note says nothing is due.
        note.Set(new ReminderWakeup(dueRun.AddDays(3), dueRun.AddHours(-25)));
        await RunWithNote(note, dueRun.AddMinutes(10));
        Assert.Equal(dueRun.AddMinutes(10), note.Current!.LastCheck);

        // A nudge made while the Worker runs wins: the Worker's conditional write fails, the nudge stays.
        note.Set(new ReminderWakeup(dueRun, dueRun.AddHours(-25)));
        note.BeforeWrite = () => note.Set(new ReminderWakeup(dueRun.AddMinutes(20), dueRun.AddMinutes(20)));
        await RunWithNote(note, dueRun.AddMinutes(20));
        Assert.Equal(dueRun.AddMinutes(20), note.Current!.CheckAfter);
    }

    /// <summary>The reminder emails sent to this address (not the sign-up confirmation).</summary>
    private List<Modules.Notifications.Contracts.EmailMessage> Sent(string email) =>
        [.. db.Emails.To(email).Where(m => m.Subject != ConfirmSubject)];

    private async Task RunAt(DateTimeOffset now)
    {
        await using var scope = db.Factory.Services.CreateAsyncScope();
        var reminders = ActivatorUtilities.CreateInstance<RemindersManager>(scope.ServiceProvider, new FixedTime(now));
        await reminders.SendDueAsync(CancellationToken.None);
    }

    private async Task RunWithNote(MemoryNote note, DateTimeOffset now)
    {
        await using var scope = db.Factory.Services.CreateAsyncScope();
        var time = new FixedTime(now);
        var nudge = new ReminderNudge(note, scope.ServiceProvider.GetRequiredService<IReminderRepository>(), time);
        var reminders = ActivatorUtilities.CreateInstance<RemindersManager>(scope.ServiceProvider, time, note, nudge);
        await reminders.RunAsync(CancellationToken.None);
    }

    private async Task<(HttpClient Client, string Email)> OwnerAsync(bool confirm)
    {
        var email = ApiClient.NewEmail();
        var client = ApiClient.Create(db.Factory);
        (await client.PostAsJsonAsync("/api/auth/register", ApiClient.Account(email, firstName: "Asha"))).EnsureSuccessStatusCode();
        if (confirm)
        {
            await ConfirmAsync(email);
        }

        return (client, email);
    }

    private async Task ConfirmAsync(string email)
    {
        var (_, userId, token) = db.Emails.LatestLink(email, ConfirmSubject);
        Assert.Equal(HttpStatusCode.NoContent, (await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/verify-email", new { userId, token })).StatusCode);
    }

    /// <summary>A plan on <see cref="Day"/> in Kolkata with one step ("Dinner", at the time given), scheduled if asked.</summary>
    private static async Task<Guid> PlanAsync(HttpClient owner, string title, (int Hour, int Minute)? at, bool schedule)
    {
        var created = await owner.PostAsJsonAsync("/api/plans", new
        {
            title, timeZone = "Asia/Kolkata", startDate = $"{Day:yyyy-MM-dd}", clientDraftId = Guid.NewGuid(),
            items = new object[]
            {
                at is { } t
                    ? new { itemType = "custom", title = "Dinner", stepKind = "custom", startsAt = (string?)$"{Day:yyyy-MM-dd}T{t.Hour:00}:{t.Minute:00}:00", estimatedCost = (decimal?)20 }
                    : new { itemType = "custom", title = "Swim", stepKind = "custom", startsAt = (string?)null, estimatedCost = (decimal?)0 },
            },
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Json()).GetProperty("plan").GetProperty("id").GetGuid();
        if (schedule)
        {
            await ScheduleAsync(owner, id);
        }

        return id;
    }

    private static async Task ScheduleAsync(HttpClient owner, Guid id)
    {
        var current = await owner.GetAsync($"/api/plans/{id}");
        var keys = (await current.Json()).GetProperty("validation").GetProperty("warnings").EnumerateArray().Select(w => w.GetProperty("key").GetString()).ToArray();
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/plans/{id}/schedule") { Content = JsonContent.Create(new { acknowledgedWarnings = keys }) };
        request.Headers.TryAddWithoutValidation("If-Match", current.Headers.ETag!.Tag);
        Assert.Equal(HttpStatusCode.OK, (await owner.SendAsync(request)).StatusCode);
    }

    /// <summary>An in-memory wake-up note with versions, like the blob's ETags.</summary>
    private sealed class MemoryNote : IReminderWakeupNote
    {
        private int _version;

        public ReminderWakeup? Current { get; private set; }

        /// <summary>Runs just before the next conditional write (to simulate a nudge during a Worker run).</summary>
        public Action? BeforeWrite { get; set; }

        public bool Enabled => true;

        public void Set(ReminderWakeup note)
        {
            Current = note;
            _version++;
        }

        public Task<ReminderWakeupRead> ReadAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new ReminderWakeupRead(Current, Current is null ? null : _version.ToString()));

        public Task<bool> WriteAsync(ReminderWakeup note, string? ifVersion, bool conditional, CancellationToken cancellationToken)
        {
            if (conditional && BeforeWrite is { } before)
            {
                BeforeWrite = null;
                before();
            }

            if (conditional && (Current is null ? ifVersion is not null : ifVersion != _version.ToString()))
            {
                return Task.FromResult(false);
            }

            Set(note);
            return Task.FromResult(true);
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
