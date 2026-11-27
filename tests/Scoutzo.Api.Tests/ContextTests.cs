using System.Net;
using Microsoft.AspNetCore.Hosting;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Scoutzo.Modules.Context.Contracts;
using Scoutzo.Modules.Context.ExternalServices.NagerDate;
using Scoutzo.Modules.Context.Managers;

namespace Scoutzo.Api.Tests;

/// <summary>Spec V3 §2 and acceptance test H: holidays, long weekends and campaigns that start and end in the viewer's time zone.</summary>
public sealed class ContextTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    private sealed class FakeHolidays(params HolidayInfo[] days) : IHolidayFeed
    {
        public bool Fail { get; init; }

        public Task<IReadOnlyList<HolidayInfo>?> GetAsync(string country, int year, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<HolidayInfo>?>(Fail || country != "US" ? null : [.. days.Where(d => d.Date.Year == year)]);
    }

    private static readonly HolidayInfo Thanksgiving = new(new DateOnly(2026, 11, 26), "Thanksgiving Day", "US", [], "Nager.Date");

    private HttpClient Client(MovableTime clock, FakeHolidays feed, Dictionary<string, string?>? settings = null) =>
        factory.WithWebHostBuilder(b =>
        {
            if (settings is not null)
            {
                b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(settings));
            }

            b.ConfigureTestServices(s =>
            {
                s.AddSingleton<TimeProvider>(clock);
                s.AddSingleton<IHolidayFeed>(feed);
            });
        }).CreateClient();

    private static Task<Season?> GetAsync(HttpClient client, string query) => client.GetFromJsonAsync<Season>($"/api/context/season?{query}");

    [Fact]
    public async Task A_holiday_campaign_starts_and_ends_at_midnight_in_the_viewers_time_zone()
    {
        // Dallas (America/Chicago, UTC−6 in November). The campaign runs from 14 days before Thanksgiving to the end of its
        // long weekend (Sunday 29 November).
        var clock = new MovableTime(DateTimeOffset.Parse("2026-11-12T05:59:00Z")); // 11 Nov, 23:59 in Dallas
        var client = Client(clock, new FakeHolidays(Thanksgiving));
        const string dallas = "country=US&region=TX&timeZone=America/Chicago";

        Assert.Null((await GetAsync(client, dallas))!.Campaign);

        clock.Now = DateTimeOffset.Parse("2026-11-12T06:00:00Z"); // 12 Nov, midnight in Dallas
        var season = await GetAsync(client, dallas);
        var campaign = season!.Campaign!;
        Assert.Equal("Thanksgiving Day long weekend", campaign.Title);
        Assert.Equal(new DateOnly(2026, 11, 26), campaign.LongWeekend!.From);
        Assert.Equal(new DateOnly(2026, 11, 29), campaign.LongWeekend.To);
        Assert.Equal(1, campaign.LongWeekend.BridgeDays); // the Friday
        Assert.Contains("vacation", campaign.Occasions);
        Assert.Equal("Nager.Date", campaign.Holiday.Source);

        clock.Now = DateTimeOffset.Parse("2026-11-30T05:59:00Z"); // Sun 29 Nov, 23:59 in Dallas
        Assert.NotNull((await GetAsync(client, dallas))!.Campaign);

        clock.Now = DateTimeOffset.Parse("2026-11-30T06:00:00Z"); // Mon 30 Nov in Dallas: expired
        Assert.Null((await GetAsync(client, dallas))!.Campaign);

        // Still Sunday in Los Angeles at that instant: the campaign is shown there.
        Assert.NotNull((await GetAsync(client, "country=US&region=CA&timeZone=America/Los_Angeles"))!.Campaign);
    }

    [Fact]
    public async Task State_holidays_show_only_in_their_state()
    {
        var clock = new MovableTime(DateTimeOffset.Parse("2027-03-01T12:00:00Z"));
        var texas = new HolidayInfo(new DateOnly(2027, 3, 2), "Texas Independence Day", "US", ["TX"], "Nager.Date");
        var client = Client(clock, new FakeHolidays(texas));

        Assert.Contains((await GetAsync(client, "country=US&region=TX"))!.Upcoming, h => h.Name == "Texas Independence Day");
        Assert.DoesNotContain((await GetAsync(client, "country=US&region=CA"))!.Upcoming, h => h.Name == "Texas Independence Day");
    }

    [Fact]
    public async Task India_has_fixed_national_holidays_and_verified_regional_ones_with_their_source()
    {
        var clock = new MovableTime(DateTimeOffset.Parse("2027-01-05T06:00:00Z"));
        var client = Client(clock, new FakeHolidays(), new()
        {
            ["Context:Holidays:0:Date"] = "2027-01-14",
            ["Context:Holidays:0:Name"] = "Sankranti",
            ["Context:Holidays:0:Country"] = "IN",
            ["Context:Holidays:0:Regions:0"] = "TG",
            ["Context:Holidays:0:Source"] = "Test: a state's published holiday list",
        });

        var hyderabad = await GetAsync(client, "country=IN&region=TG&timeZone=Asia/Kolkata");
        Assert.Contains(hyderabad!.Upcoming, h => h.Name == "Republic Day" && h.Date == new DateOnly(2027, 1, 26));
        Assert.Contains(hyderabad.Upcoming, h => h.Name == "Sankranti" && h.Source == "Test: a state's published holiday list");
        Assert.Equal("Sankranti", hyderabad.Campaign!.Holiday.Name);
        Assert.Contains(hyderabad.Notes, n => n.Contains("verified regional festival calendar", StringComparison.Ordinal));

        var mumbai = await GetAsync(client, "country=IN&region=MH");
        Assert.DoesNotContain(mumbai!.Upcoming, h => h.Name == "Sankranti");
    }

    [Fact]
    public async Task When_the_holiday_feed_fails_the_page_still_gets_an_answer_that_says_so()
    {
        var client = Client(new MovableTime(DateTimeOffset.Parse("2026-11-20T12:00:00Z")), new FakeHolidays { Fail = true });

        var season = await GetAsync(client, "country=US");

        Assert.Null(season!.Campaign);
        Assert.Empty(season.Upcoming);
        Assert.Contains("Holidays couldn't be loaded right now.", season.Notes);
    }

    [Fact]
    public async Task Unknown_countries_and_bad_regions_are_rejected()
    {
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/context/season?country=ZZ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/context/season?country=US&region=TEXAS")).StatusCode);
    }

    [Theory]
    [InlineData("2027-05-31", "2027-05-29", "2027-05-31", 3, 0)] // Monday: Sat–Mon, no leave
    [InlineData("2026-11-26", "2026-11-26", "2026-11-29", 4, 1)] // Thursday: take Friday off
    [InlineData("2027-07-06", "2027-07-03", "2027-07-06", 4, 1)] // Tuesday: take Monday off
    public void Long_weekends_come_from_the_holiday_and_the_weekend(string holiday, string from, string to, int days, int bridge)
    {
        var h = DateOnly.Parse(holiday);
        var weekend = SeasonManager.LongWeekend(h, d => d == h || d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)!;

        Assert.Equal((DateOnly.Parse(from), DateOnly.Parse(to), days, bridge), (weekend.From, weekend.To, weekend.Days, weekend.BridgeDays));
    }

    [Fact]
    public void A_wednesday_holiday_is_not_a_long_weekend() =>
        Assert.Null(SeasonManager.LongWeekend(new DateOnly(2027, 7, 14), d => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || d == new DateOnly(2027, 7, 14)));

    [Fact]
    public async Task The_web_can_see_which_v3_screens_are_on()
    {
        var features = await factory.CreateClient().GetFromJsonAsync<Features>("/api/context/features");
        Assert.NotNull(features);
    }

    private sealed record Season(DateOnly Today, string TimeZone, Campaign? Campaign, List<Holiday> Upcoming, List<LongWeekend> LongWeekends, List<string> Notes);

    private sealed record Campaign(string Title, Holiday Holiday, LongWeekend? LongWeekend, List<string> Occasions);

    private sealed record Holiday(DateOnly Date, string Name, List<string> Regions, string Source);

    private sealed record LongWeekend(DateOnly From, DateOnly To, int Days, int BridgeDays);

    private sealed record Features(bool Workspaces, bool SeasonalHome, bool Trips);
}
