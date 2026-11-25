using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Scoutzo.Modules.Ingestion.Contracts;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Scoutzo.Api.Tests.Database;

[Collection(SqlServerCollection.Name)]
public class PlansTests(SqlServerFixture db)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    /// <summary>The next Saturday at least two days away, so "upcoming" holds in every time zone.</summary>
    private static readonly DateOnly Saturday = Enumerable.Range(2, 8).Select(Today.AddDays).First(d => d.DayOfWeek == DayOfWeek.Saturday);

    private static string At(DateOnly day, int hour, int minute = 0) => $"{day:yyyy-MM-dd}T{hour:00}:{minute:00}:00";

    [Fact]
    public async Task Plans_require_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await ApiClient.Create(db.Factory).GetAsync("/api/plans")).StatusCode);
    }

    [Fact]
    public async Task Weekend_plan_with_two_ideas_on_saturday_can_be_reopened()
    {
        // Sprint 3 acceptance: Weekend → add two experiences → save Saturday date/time → reopen the plan.
        var client = await ApiClient.SignedInAsync(db.Factory);
        var ideas = (await (await client.GetAsync("/api/experiences?occasion=weekend&pageSize=2")).Json()).GetProperty("items");
        var (hike, brunch) = (ideas[0].GetProperty("id").GetGuid(), ideas[1].GetProperty("id").GetGuid());

        var created = await client.PostAsJsonAsync("/api/plans", new { occasion = "weekend", timeZone = "Asia/Kolkata", country = "IN" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var plan = (await created.Json()).GetProperty("plan");
        var id = plan.GetProperty("id").GetGuid();
        Assert.Equal("Weekend plan", plan.GetProperty("title").GetString());
        Assert.Equal("draft", plan.GetProperty("status").GetString());
        Assert.Equal("INR", plan.GetProperty("currency").GetString());

        var first = await client.PostAsJsonAsync($"/api/plans/{id}/items",
            new { itemType = "experience", referenceId = hike, startsAt = At(Saturday, 7), endsAt = At(Saturday, 11), estimatedCost = 0 });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var second = await client.PostAsJsonAsync($"/api/plans/{id}/items",
            new { itemType = "experience", referenceId = brunch, startsAt = At(Saturday, 12, 30), estimatedCost = 1500.5 });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);

        var scheduled = await client.PatchAsJsonAsync($"/api/plans/{id}", new { status = "scheduled" });
        Assert.Equal(HttpStatusCode.OK, scheduled.StatusCode);

        // Reopen.
        var reopened = await (await client.GetAsync($"/api/plans/{id}")).Json();
        var summary = reopened.GetProperty("plan");
        Assert.Equal("scheduled", summary.GetProperty("status").GetString());
        Assert.Equal(Saturday.ToString("yyyy-MM-dd"), summary.GetProperty("startDate").GetString());
        Assert.Equal(1500.5m, summary.GetProperty("estimatedTotal").GetDecimal());
        var items = reopened.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal([hike, brunch], items.Select(i => i.GetProperty("referenceId").GetGuid()));
        Assert.Equal(At(Saturday, 7), items[0].GetProperty("startsAt").GetString());
        // 07:00 in Kolkata (UTC+5:30) is 01:30 UTC.
        Assert.Equal(new DateTimeOffset(Saturday.ToDateTime(new TimeOnly(1, 30)), TimeSpan.Zero), items[0].GetProperty("startsAtUtc").GetDateTimeOffset());
        Assert.False(string.IsNullOrEmpty(items[1].GetProperty("subtitle").GetString()));

        var upcoming = await (await client.GetAsync("/api/plans?view=upcoming")).Json();
        Assert.Contains(upcoming.EnumerateArray(), p => p.GetProperty("id").GetGuid() == id);
        Assert.DoesNotContain((await (await client.GetAsync("/api/plans?view=drafts")).Json()).EnumerateArray(), p => p.GetProperty("id").GetGuid() == id);
    }

    [Fact]
    public async Task Custom_items_titles_reorder_and_remove()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        var id = await NewPlan(client, new { title = "Friday", timeZone = "America/New_York" });

        var a = await AddItem(client, id, new { itemType = "custom", title = "Pick up friends" });
        var b = await AddItem(client, id, new { itemType = "title", referenceId = db.TitleId });
        var c = await AddItem(client, id, new { itemType = "custom", title = "Late snack" });

        var details = await (await client.GetAsync($"/api/plans/{id}")).Json();
        var movie = details.GetProperty("items")[1];
        Assert.Equal("RRR", movie.GetProperty("title").GetString());
        Assert.Equal("/poster.jpg", movie.GetProperty("posterPath").GetString());

        var reordered = await (await client.PostAsJsonAsync($"/api/plans/{id}/items/reorder", new { itemIds = new[] { c, a, b } })).Json();
        Assert.Equal([c, a, b], reordered.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"/api/plans/{id}/items/reorder", new { itemIds = new[] { c, a } })).StatusCode);

        var renamed = await client.PutAsJsonAsync($"/api/plans/{id}/items/{a}", new { title = "Pick up Ravi", notes = "Gate 2" });
        Assert.Equal("Pick up Ravi", (await renamed.Json()).GetProperty("title").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/plans/{id}/items/{c}")).StatusCode);
        var after = await (await client.GetAsync($"/api/plans/{id}")).Json();
        Assert.Equal([0, 1], after.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("sequence").GetInt32()));
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/plans/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/plans/{id}")).StatusCode);
    }

    [Fact]
    public async Task Timing_rules()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        var id = await NewPlan(client, new { timeZone = "America/New_York", startDate = Saturday.ToString("yyyy-MM-dd") });

        // Local times only; on the plan's date; end after start; scheduling needs a date.
        Assert.Equal(HttpStatusCode.BadRequest, (await TryAdd(client, id, new { itemType = "custom", title = "x", startsAt = $"{At(Saturday, 19)}Z" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await TryAdd(client, id, new { itemType = "custom", title = "x", startsAt = At(Saturday.AddDays(1), 19) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await TryAdd(client, id, new { itemType = "custom", title = "x", startsAt = At(Saturday, 19), endsAt = At(Saturday, 18) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await TryAdd(client, id, new { itemType = "custom", title = "x", endsAt = At(Saturday, 18) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await TryAdd(client, id, new { itemType = "experience", referenceId = Guid.NewGuid() })).StatusCode);
        var undated = await NewPlan(client, new { timeZone = "Asia/Kolkata" });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync($"/api/plans/{undated}", new { status = "scheduled" })).StatusCode);

        // Changing the time zone keeps the local time and moves the instant.
        var item = await AddItem(client, id, new { itemType = "custom", title = "Dinner", startsAt = At(Saturday, 19) });
        var moved = await (await client.PatchAsJsonAsync($"/api/plans/{id}", new { timeZone = "Asia/Kolkata" })).Json();
        var view = moved.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == item);
        Assert.Equal(At(Saturday, 19), view.GetProperty("startsAt").GetString());
        Assert.Equal(new DateTimeOffset(Saturday.ToDateTime(new TimeOnly(13, 30)), TimeSpan.Zero), view.GetProperty("startsAtUtc").GetDateTimeOffset());

        // Plan dates can't move away from timed items.
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PatchAsJsonAsync($"/api/plans/{id}", new { startDate = Saturday.AddDays(3).ToString("yyyy-MM-dd") })).StatusCode);
    }

    [Fact]
    public async Task Clocks_springing_forward_reject_the_missing_hour()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        var id = await NewPlan(client, new { timeZone = "America/New_York", startDate = "2027-03-14" });

        var gap = await TryAdd(client, id, new { itemType = "custom", title = "Brunch", startsAt = "2027-03-14T02:30:00" });
        Assert.Equal(HttpStatusCode.BadRequest, gap.StatusCode);
        Assert.Contains("doesn't exist", (await gap.Json()).GetProperty("errors").GetProperty("startsAt")[0].GetString());
        Assert.Equal(HttpStatusCode.Created, (await TryAdd(client, id, new { itemType = "custom", title = "Brunch", startsAt = "2027-03-14T03:30:00" })).StatusCode);
    }

    [Fact]
    public async Task Past_scheduled_plans_move_to_past()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        var id = await NewPlan(client, new { timeZone = "UTC", startDate = Today.AddDays(-10).ToString("yyyy-MM-dd") });
        (await client.PatchAsJsonAsync($"/api/plans/{id}", new { status = "scheduled" })).EnsureSuccessStatusCode();

        Assert.Contains((await (await client.GetAsync("/api/plans?view=past")).Json()).EnumerateArray(), p => p.GetProperty("id").GetGuid() == id);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/plans?view=someday")).StatusCode);
    }

    [Fact]
    public async Task Item_limit_is_enforced_with_a_limit_reached_code()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        var id = await NewPlan(client, new { timeZone = "UTC" });
        for (var i = 0; i < 5; i++)
        {
            await AddItem(client, id, new { itemType = "custom", title = $"Step {i}" });
        }

        var response = await TryAdd(client, id, new { itemType = "custom", title = "One too many" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("limit_reached", (await response.Json()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Other_users_plans_are_invisible()
    {
        var alice = await ApiClient.SignedInAsync(db.Factory);
        var bob = await ApiClient.SignedInAsync(db.Factory);
        var id = await NewPlan(alice, new { timeZone = "UTC" });
        var item = await AddItem(alice, id, new { itemType = "custom", title = "Secret" });

        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/plans/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PatchAsJsonAsync($"/api/plans/{id}", new { title = "Mine" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await TryAdd(bob, id, new { itemType = "custom", title = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PutAsJsonAsync($"/api/plans/{id}/items/{item}", new { title = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.DeleteAsync($"/api/plans/{id}/items/{item}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.DeleteAsync($"/api/plans/{id}")).StatusCode);
        Assert.Empty((await (await bob.GetAsync("/api/plans")).Json()).EnumerateArray());
    }

    [Fact]
    public async Task A_step_can_have_a_place_with_a_map_link_and_a_place_step_can_be_merged_into_another()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        var id = await NewPlan(client, new { title = "Saturday brunch", timeZone = "Asia/Kolkata" });
        var brunch = await AddItem(client, id, new { itemType = "custom", title = "Brunch at the market", startsAt = At(Saturday, 11) });
        // Added from a restaurant's page: a step that only names the place.
        var cafe = await AddItem(client, id, new { itemType = "custom", title = "Kanchi Cafe", placeId = "ChIJabc123_-xyz", placeName = "Kanchi Cafe" });

        var placed = await (await client.PutAsJsonAsync($"/api/plans/{id}/items/{brunch}/place", new { placeId = "ChIJplace_1", name = "Roast CCX" })).Json();
        Assert.Equal("Brunch at the market", placed.GetProperty("title").GetString()); // title and time are kept
        Assert.Equal("Roast CCX", placed.GetProperty("placeName").GetString());
        Assert.Equal("https://www.google.com/maps/search/?api=1&query=Roast%20CCX&query_place_id=ChIJplace_1", placed.GetProperty("placeUrl").GetString());

        // Tidy: the cafe step becomes the brunch step's place, and its row goes away.
        var merged = await (await client.PostAsJsonAsync($"/api/plans/{id}/items/{cafe}/use-as-place", new { targetItemId = brunch })).Json();
        var item = Assert.Single(merged.GetProperty("items").EnumerateArray());
        Assert.Equal("Kanchi Cafe", item.GetProperty("placeName").GetString());
        Assert.Equal("ChIJabc123_-xyz", item.GetProperty("placeId").GetString());

        var cleared = await (await client.DeleteAsync($"/api/plans/{id}/items/{brunch}/place")).Json();
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("placeName").ValueKind);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/plans/{id}/items/{brunch}/place", new { placeId = "bad id!", name = "X" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/plans/{id}/items/{brunch}/place", new { name = "" })).StatusCode);
    }

    [Fact]
    public async Task A_shared_plan_is_readable_by_link_without_private_details_until_the_link_is_turned_off()
    {
        var owner = await ApiClient.SignedInAsync(db.Factory);
        var id = await NewPlan(owner, new { title = "Movie night with friends", timeZone = "Asia/Kolkata" });
        var step = await AddItem(owner, id, new { itemType = "title", referenceId = db.TitleId, notes = "My private note", estimatedCost = 500 });
        await owner.PutAsJsonAsync($"/api/plans/{id}/items/{step}/place", new { name = "PVR ICON" });

        var first = (await (await owner.PostAsync($"/api/plans/{id}/share", null)).Json()).GetProperty("token").GetString()!;
        var link = await (await owner.PostAsync($"/api/plans/{id}/share", null)).Json(); // a new link replaces the first
        var token = link.GetProperty("token").GetString()!;
        Assert.Equal(43, token.Length); // 256 bits
        Assert.NotEqual(first, token);
        Assert.True(link.GetProperty("expiresAt").GetDateTimeOffset() > DateTimeOffset.UtcNow.AddDays(29)); // 30 days by default
        var sharing = (await (await owner.GetAsync($"/api/plans/{id}")).Json()).GetProperty("sharing");
        Assert.False(sharing.GetProperty("showCosts").GetBoolean());
        Assert.DoesNotContain(token, sharing.GetRawText()); // the token is shown once, never stored or returned again

        // A friend, not signed in.
        var friend = db.Factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await friend.GetAsync($"/api/shared/plans/{first}")).StatusCode);
        var response = await friend.GetAsync($"/api/shared/plans/{token}");
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
        var shared = await response.Json();
        Assert.Equal("Movie night with friends", shared.GetProperty("title").GetString());
        var item = Assert.Single(shared.GetProperty("items").EnumerateArray());
        Assert.Equal("RRR", item.GetProperty("title").GetString());
        Assert.Equal("PVR ICON", item.GetProperty("placeName").GetString());
        var json = shared.GetRawText();
        Assert.DoesNotContain("My private note", json);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("estimatedCost").ValueKind); // costs hidden unless the owner shows them
        Assert.Equal(JsonValueKind.Null, shared.GetProperty("budgetAmount").ValueKind);
        Assert.Equal("movie", item.GetProperty("stepKind").GetString());
        Assert.DoesNotContain("ownerId", json, StringComparison.OrdinalIgnoreCase);

        // Someone else can't share or unshare it.
        var stranger = await ApiClient.SignedInAsync(db.Factory);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync($"/api/plans/{id}/share", null)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/plans/{id}/share")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await friend.GetAsync($"/api/shared/plans/{token}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await friend.GetAsync("/api/shared/plans/not-a-real-token")).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await (await owner.GetAsync($"/api/plans/{id}")).Json()).GetProperty("sharing").ValueKind);
    }

    [Fact]
    public async Task Share_links_expire_and_can_show_costs_when_the_owner_chooses()
    {
        var clock = new MovableTime(DateTimeOffset.UtcNow);
        using var app = db.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(clock)));
        var owner = await ApiClient.SignedInAsync(app);
        var id = await NewPlan(owner, new { title = "Dinner", timeZone = "Asia/Kolkata" });
        await AddItem(owner, id, new { itemType = "custom", title = "Dinner", estimatedCost = 1800 });
        await owner.PatchAsJsonAsync($"/api/plans/{id}", new { budgetAmount = 3000 });
        var friend = app.CreateClient();

        var week = await (await owner.PostAsJsonAsync($"/api/plans/{id}/share", new { expiry = "7d", showCosts = true })).Json();
        var token = week.GetProperty("token").GetString();
        var shared = await (await friend.GetAsync($"/api/shared/plans/{token}")).Json();
        Assert.Equal(1800, Assert.Single(shared.GetProperty("items").EnumerateArray()).GetProperty("estimatedCost").GetDecimal());
        Assert.Equal(3000, shared.GetProperty("budgetAmount").GetDecimal());

        clock.Now = clock.Now.AddDays(8); // expired: the same answer as an unknown link
        Assert.Equal(HttpStatusCode.NotFound, (await friend.GetAsync($"/api/shared/plans/{token}")).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await (await owner.GetAsync($"/api/plans/{id}")).Json()).GetProperty("sharing").ValueKind);

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"/api/plans/{id}/share", new { expiry = "1y" })).StatusCode);
        var forever = (await (await owner.PostAsJsonAsync($"/api/plans/{id}/share", new { expiry = "never" })).Json()).GetProperty("token").GetString();
        clock.Now = clock.Now.AddYears(2);
        Assert.Equal(HttpStatusCode.OK, (await friend.GetAsync($"/api/shared/plans/{forever}")).StatusCode);

    }

    [Fact]
    public async Task An_event_has_a_time_area_and_guests_that_friends_see_on_the_shared_link()
    {
        var owner = await ApiClient.SignedInAsync(db.Factory);
        var id = await NewPlan(owner, new { title = "Brunch", timeZone = "Asia/Kolkata", startDate = $"{Saturday:yyyy-MM-dd}", startTime = "11:00:00", area = "Gachibowli" });

        var updated = await (await owner.PatchAsJsonAsync($"/api/plans/{id}", new { endTime = "14:00:00", guests = new[] { "Ravi", " Priya ", "ravi", "" } })).Json();
        var plan = updated.GetProperty("plan");
        Assert.Equal("11:00:00", plan.GetProperty("startTime").GetString());
        Assert.Equal("14:00:00", plan.GetProperty("endTime").GetString());
        Assert.Equal("Gachibowli", plan.GetProperty("area").GetString());
        Assert.Equal(["Ravi", "Priya"], plan.GetProperty("guests").EnumerateArray().Select(g => g.GetString())); // trimmed, no repeats

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PatchAsJsonAsync($"/api/plans/{id}", new { startTime = "15:00:00", endTime = "14:00:00" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PatchAsJsonAsync($"/api/plans/{id}", new { guests = Enumerable.Range(0, 21).Select(i => $"G{i}") })).StatusCode);

        var token = (await (await owner.PostAsync($"/api/plans/{id}/share", null)).Json()).GetProperty("token").GetString();
        var shared = await (await db.Factory.CreateClient().GetAsync($"/api/shared/plans/{token}")).Json();
        Assert.Equal(JsonValueKind.Null, shared.GetProperty("guests").ValueKind); // a public link never names the guests
        Assert.Equal(0, shared.GetProperty("going").GetInt32());
        Assert.Equal("11:00:00", shared.GetProperty("startTime").GetString());

        var cleared = await (await owner.PatchAsJsonAsync($"/api/plans/{id}", new { clearTimes = true, area = "" })).Json();
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("plan").GetProperty("startTime").ValueKind);
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("plan").GetProperty("area").ValueKind);
    }

    [Fact]
    public async Task A_plan_is_for_a_number_of_people_from_1_to_100()
    {
        var owner = await ApiClient.SignedInAsync(db.Factory);
        var plain = await NewPlan(owner, new { title = "Solo", timeZone = "Asia/Kolkata" });
        var solo = await (await owner.GetAsync($"/api/plans/{plain}")).Json();
        Assert.Equal(1, solo.GetProperty("plan").GetProperty("partySize").GetInt32()); // default

        var id = await NewPlan(owner, new { title = "Date night", timeZone = "Asia/Kolkata", partySize = 2 });
        var created = await (await owner.GetAsync($"/api/plans/{id}")).Json();
        Assert.Equal(2, created.GetProperty("plan").GetProperty("partySize").GetInt32());

        var updated = await (await owner.PatchAsJsonAsync($"/api/plans/{id}", new { partySize = 6 })).Json();
        Assert.Equal(6, updated.GetProperty("plan").GetProperty("partySize").GetInt32());

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PatchAsJsonAsync($"/api/plans/{id}", new { partySize = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PatchAsJsonAsync($"/api/plans/{id}", new { partySize = 101 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/api/plans", new { title = "Party", timeZone = "Asia/Kolkata", partySize = 500 })).StatusCode);

        var token = (await (await owner.PostAsync($"/api/plans/{id}/share", null)).Json()).GetProperty("token").GetString();
        var shared = await (await db.Factory.CreateClient().GetAsync($"/api/shared/plans/{token}")).Json();
        Assert.Equal(6, shared.GetProperty("partySize").GetInt32());
    }

    [Fact]
    public async Task Shared_plans_show_what_each_place_is_distances_total_time_and_directions()
    {
        var provider = new HomePlacesTests.FakePlaces();
        provider.Known["ChIJcafe"] = new PlaceCandidate("google", "ChIJcafe", "Kanchi Cafe", "South Indian restaurant", "Hitech City", 17.4435, 78.3772,
            4.6, 900, 1, AvailabilityStatus.Open, [], null, [], [], "https://maps.example/c", "https://kanchi.example", DateTimeOffset.UtcNow);
        provider.Known["ChIJpark"] = new PlaceCandidate("google", "ChIJpark", "KBR Park", "Park", "Jubilee Hills", 17.4239, 78.4255,
            4.5, 5000, null, AvailabilityStatus.Unknown, [], null, [], [], "https://maps.example/p", null, DateTimeOffset.UtcNow);
        using var app = db.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IPlacesProvider>(_ => provider)));
        var owner = await ApiClient.SignedInAsync(app);
        var id = await NewPlan(owner, new { title = "Brunch", timeZone = "Asia/Kolkata", startDate = $"{Saturday:yyyy-MM-dd}" });
        await AddItem(owner, id, new { itemType = "custom", title = "Brunch", startsAt = At(Saturday, 11), placeId = "ChIJcafe", placeName = "Kanchi Cafe", placeKind = "restaurant" });
        await AddItem(owner, id, new { itemType = "custom", title = "Walk", startsAt = At(Saturday, 13), endsAt = At(Saturday, 14), placeId = "ChIJpark", placeName = "KBR Park" });

        var token = (await (await owner.PostAsync($"/api/plans/{id}/share", null)).Json()).GetProperty("token").GetString();
        var shared = await (await app.CreateClient().GetAsync($"/api/shared/plans/{token}")).Json();

        Assert.Equal(180, shared.GetProperty("totalMinutes").GetInt32()); // 11:00 → 14:00
        Assert.Contains("maps/dir/?api=1", shared.GetProperty("routeUrl").GetString());
        var cafe = shared.GetProperty("items")[0].GetProperty("place");
        Assert.Equal("restaurant", cafe.GetProperty("kind").GetString());
        Assert.Equal("South Indian restaurant", cafe.GetProperty("facts").GetProperty("category").GetString());
        Assert.Equal(1, cafe.GetProperty("facts").GetProperty("priceLevel").GetInt32());
        Assert.Equal("https://kanchi.example", cafe.GetProperty("facts").GetProperty("websiteUrl").GetString());
        Assert.Equal("https://www.google.com/maps/dir/?api=1&destination=Kanchi%20Cafe&destination_place_id=ChIJcafe", cafe.GetProperty("directionsUrl").GetString());
        var park = shared.GetProperty("items")[1].GetProperty("place");
        Assert.Equal("activity", park.GetProperty("kind").GetString()); // no kind saved: guessed from the type
        Assert.InRange(park.GetProperty("distanceFromPreviousMeters").GetInt32(), 5000, 5600); // Hitech City → Jubilee Hills
    }

    [Fact]
    public async Task The_owner_sees_which_stops_have_closed_or_wont_be_open_at_their_time()
    {
        var provider = new HomePlacesTests.FakePlaces();
        PlaceCandidate Place(string id, IReadOnlyList<OpeningPeriod>? periods, PlaceBusinessStatus status = PlaceBusinessStatus.Operational) =>
            new("google", id, id, "Restaurant", null, 17.44, 78.37, 4.5, 100, null, AvailabilityStatus.Unknown, [], null, [], [],
                "https://maps.example/" + id, null, DateTimeOffset.UtcNow, Periods: periods, BusinessStatus: status);
        provider.Known["ChIJlunch"] = Place("ChIJlunch", [new OpeningPeriod(6, "11:00", 6, "15:00")]); // Saturday 11–3
        provider.Known["ChIJlate"] = Place("ChIJlate", [new OpeningPeriod(5, "18:00", 6, "02:00")]); // Friday 6 pm – Saturday 2 am
        provider.Known["ChIJshut"] = Place("ChIJshut", null, PlaceBusinessStatus.ClosedTemporarily);
        provider.Known["ChIJnohours"] = Place("ChIJnohours", null);
        using var app = db.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IPlacesProvider>(_ => provider)));
        var owner = await ApiClient.SignedInAsync(app);
        var id = await NewPlan(owner, new { title = "Saturday", timeZone = "Asia/Kolkata", startDate = $"{Saturday:yyyy-MM-dd}" });
        await AddItem(owner, id, new { itemType = "custom", title = "Lunch", startsAt = At(Saturday, 12), endsAt = At(Saturday, 13), placeId = "ChIJlunch", placeName = "Lunch Place" });
        await AddItem(owner, id, new { itemType = "custom", title = "Coffee", startsAt = At(Saturday, 14, 30), endsAt = At(Saturday, 15, 30), placeId = "ChIJlunch", placeName = "Lunch Place" });
        await AddItem(owner, id, new { itemType = "custom", title = "Late bite", startsAt = At(Saturday, 1), placeId = "ChIJlate", placeName = "Night Owl" });
        await AddItem(owner, id, new { itemType = "custom", title = "Museum", startsAt = At(Saturday, 16), placeId = "ChIJshut", placeName = "City Museum" });
        await AddItem(owner, id, new { itemType = "custom", title = "Walk", startsAt = At(Saturday, 18), placeId = "ChIJnohours", placeName = "Lake" });

        var items = (await (await owner.GetAsync($"/api/plans/{id}")).Json()).GetProperty("items").EnumerateArray()
            .ToDictionary(i => i.GetProperty("title").GetString()!, i => i.GetProperty("check"));
        Assert.Equal(JsonValueKind.Null, items["Lunch"].ValueKind); // open throughout
        Assert.Equal("closedAtTime", items["Coffee"].GetProperty("kind").GetString()); // closes at 3, mid-coffee
        Assert.StartsWith("Lunch Place isn't open for 2:30 pm–3:30 pm on Saturday by its regular hours", items["Coffee"].GetProperty("message").GetString());
        Assert.Equal(JsonValueKind.Null, items["Late bite"].ValueKind); // Friday's span runs past midnight
        Assert.Equal("closedTemporarily", items["Museum"].GetProperty("kind").GetString());
        Assert.Equal(JsonValueKind.Null, items["Walk"].ValueKind); // unknown hours: never assumed closed

        var token = (await (await owner.PostAsync($"/api/plans/{id}/share", null)).Json()).GetProperty("token").GetString();
        var shared = await (await app.CreateClient().GetAsync($"/api/shared/plans/{token}")).Json();
        Assert.All(shared.GetProperty("items").EnumerateArray(), i => Assert.False(i.TryGetProperty("check", out _))); // owner only
    }

    [Fact]
    public async Task Creating_with_a_draft_id_and_an_itinerary_is_one_call_and_safe_to_repeat()
    {
        var owner = await ApiClient.SignedInAsync(db.Factory);
        var draftId = Guid.NewGuid();
        var body = new
        {
            title = "Saturday evening",
            timeZone = "Asia/Kolkata",
            startDate = $"{Saturday:yyyy-MM-dd}",
            startTime = "17:30:00",
            partySize = 2,
            budgetAmount = 3000,
            clientDraftId = draftId,
            items = new object[]
            {
                new { stepKind = "restaurant", itemType = "custom", title = "Dinner", startsAt = At(Saturday, 17, 30), estimatedCost = 1800 },
                new { stepKind = "activity", itemType = "custom", title = "Bowling", placeId = "ChIJbowl", placeName = "Strike Bowling", placeKind = "activity" },
            },
        };

        var first = await owner.PostAsJsonAsync("/api/plans", body);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.NotNull(first.Headers.ETag);
        var plan = await first.Json();
        var id = plan.GetProperty("plan").GetProperty("id").GetGuid();
        var items = plan.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(["Dinner", "Bowling"], items.Select(i => i.GetProperty("title").GetString()));
        Assert.Equal(["restaurant", "activity"], items.Select(i => i.GetProperty("stepKind").GetString())); // a placeholder keeps its kind
        Assert.Equal(3000, plan.GetProperty("budgetAmount").GetDecimal());
        Assert.Equal(2, plan.GetProperty("plan").GetProperty("partySize").GetInt32());

        var again = await owner.PostAsJsonAsync("/api/plans", body); // a retry, or the import after signing in
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(id, (await again.Json()).GetProperty("plan").GetProperty("id").GetGuid());
        Assert.Single((await (await owner.GetAsync("/api/plans")).Json()).EnumerateArray(), p => p.GetProperty("title").GetString() == "Saturday evening");

        var someoneElse = await ApiClient.SignedInAsync(db.Factory); // draft ids are per owner
        Assert.Equal(HttpStatusCode.Created, (await someoneElse.PostAsJsonAsync("/api/plans", body)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/api/plans", new { timeZone = "Asia/Kolkata", status = "scheduled" })).StatusCode); // no date
    }

    [Fact]
    public async Task Saving_the_whole_plan_needs_its_current_version_and_replaces_the_itinerary_in_one_go()
    {
        var owner = await ApiClient.SignedInAsync(db.Factory);
        var id = await NewPlan(owner, new
        {
            title = "Date night",
            timeZone = "Asia/Kolkata",
            startDate = $"{Saturday:yyyy-MM-dd}",
            items = new object[]
            {
                new { itemType = "custom", title = "Dinner", stepKind = "restaurant" },
                new { itemType = "custom", title = "Walk" },
                new { itemType = "custom", title = "Dessert", stepKind = "restaurant" },
            },
        });
        var opened = await owner.GetAsync($"/api/plans/{id}");
        var etag = opened.Headers.ETag!.Tag;
        var steps = (await opened.Json()).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();

        object Body(string title, params object[] items) => new { title, startDate = $"{Saturday:yyyy-MM-dd}", startTime = "19:00:00", partySize = 2, items };
        var edit = Body("Date night v2",
            new { id = steps[2], itemType = "custom", title = "Dessert", stepKind = "restaurant", placeId = "ChIJsweet", placeName = "Sweet Spot", placeKind = "restaurant" },
            new { id = steps[0], itemType = "custom", title = "Dinner", stepKind = "restaurant", startsAt = At(Saturday, 19, 0), estimatedCost = 1500 },
            new { itemType = "custom", title = "Movie", stepKind = "movie" });

        Assert.Equal(HttpStatusCode.PreconditionRequired, (await Put(owner, id, edit, null)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Put(owner, id, edit, "\"AAAAAAAAAAA=\"")).StatusCode);

        var saved = await Put(owner, id, edit, etag);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.NotEqual(etag, saved.Headers.ETag!.Tag);
        var plan = await saved.Json();
        var items = plan.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(["Dessert", "Dinner", "Movie"], items.Select(i => i.GetProperty("title").GetString()));
        Assert.Equal(steps[2], items[0].GetProperty("id").GetGuid()); // kept ids
        Assert.Equal(steps[0], items[1].GetProperty("id").GetGuid());
        Assert.Equal("Sweet Spot", items[0].GetProperty("placeName").GetString());
        Assert.Equal("movie", items[2].GetProperty("stepKind").GetString());
        Assert.Equal("Date night v2", plan.GetProperty("plan").GetProperty("title").GetString());
        Assert.Equal(2, plan.GetProperty("plan").GetProperty("partySize").GetInt32());

        // The old version is now stale: a second editor's save is refused and changes nothing.
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Put(owner, id, Body("Overwrite"), etag)).StatusCode);
        Assert.Equal("Date night v2", (await (await owner.GetAsync($"/api/plans/{id}")).Json()).GetProperty("plan").GetProperty("title").GetString());

        var current = saved.Headers.ETag!.Tag;
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(owner, id, Body("x", new { id = Guid.NewGuid(), itemType = "custom", title = "Ghost" }), current)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(owner, id, Body("x", new { itemType = "custom", title = "Late", startsAt = At(Saturday.AddDays(3), 9) }), current)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(owner, id, Body("x", new { itemType = "custom", title = "Odd", stepKind = "spaceship" }), current)).StatusCode);

        var stranger = await ApiClient.SignedInAsync(db.Factory);
        Assert.Equal(HttpStatusCode.NotFound, (await Put(stranger, id, Body("Mine now"), current)).StatusCode);
    }

    [Fact]
    public async Task Steps_have_estimates_per_person_or_for_the_group_and_a_duration()
    {
        var owner = await ApiClient.SignedInAsync(db.Factory);
        // Spec AT-06: two people × 30 per person + 15 for the group + an unknown → 75 known.
        var created = await owner.PostAsJsonAsync("/api/plans", new
        {
            title = "Dinner and bowling",
            timeZone = "America/Chicago",
            startDate = $"{Saturday:yyyy-MM-dd}",
            partySize = 2,
            clientDraftId = Guid.NewGuid(),
            items = new object[]
            {
                new { itemType = "custom", title = "Dinner", stepKind = "restaurant", startsAt = At(Saturday, 18, 0), estimatedCost = 30, costBasis = "perPerson", durationMinutes = 90 },
                new { itemType = "custom", title = "Bowling", stepKind = "activity", startsAt = At(Saturday, 19, 30), estimatedCost = 15, durationMinutes = 60 },
                new { itemType = "custom", title = "Dessert", stepKind = "restaurant" },
            },
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var plan = await created.Json();
        var id = plan.GetProperty("plan").GetProperty("id").GetGuid();
        var items = plan.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal("perPerson", items[0].GetProperty("costBasis").GetString());
        Assert.Equal(30, items[0].GetProperty("estimatedCost").GetDecimal()); // as entered
        Assert.Equal(60, items[0].GetProperty("groupCost").GetDecimal());
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("quantity").ValueKind); // = the party size
        Assert.Equal("group", items[1].GetProperty("costBasis").GetString());
        Assert.Equal(15, items[1].GetProperty("groupCost").GetDecimal());
        Assert.Equal(JsonValueKind.Null, items[2].GetProperty("groupCost").ValueKind); // unknown stays unknown, not zero
        Assert.Equal(75, plan.GetProperty("plan").GetProperty("estimatedTotal").GetDecimal());
        Assert.Equal(90, items[0].GetProperty("durationMinutes").GetInt32());
        Assert.Equal(150, plan.GetProperty("totalMinutes").GetInt32()); // 18:00 → bowling ends 20:30

        // A per-person cost follows the party size; an explicit quantity doesn't.
        await owner.PatchAsJsonAsync($"/api/plans/{id}", new { partySize = 4 });
        Assert.Equal(135, (await (await owner.GetAsync($"/api/plans/{id}")).Json()).GetProperty("plan").GetProperty("estimatedTotal").GetDecimal());

        // Editing the step on the plan page keeps the estimates it sends back.
        var dinner = items[0].GetProperty("id").GetGuid();
        var edited = await owner.PutAsJsonAsync($"/api/plans/{id}/items/{dinner}", new
        {
            title = "Dinner", startsAt = At(Saturday, 18, 0), estimatedCost = 40, notes = "Window table", costBasis = "perPerson", quantity = 3, durationMinutes = 120,
        });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var step = await edited.Json();
        Assert.Equal(120, step.GetProperty("groupCost").GetDecimal());
        Assert.Equal(3, step.GetProperty("quantity").GetInt32());
        Assert.Equal(120, step.GetProperty("durationMinutes").GetInt32());

        // Friends see the group cost (when shown) and the duration.
        var token = (await (await owner.PostAsJsonAsync($"/api/plans/{id}/share", new { expiry = "7d", showCosts = true })).Json()).GetProperty("token").GetString();
        var shared = (await (await app().GetAsync($"/api/shared/plans/{token}")).Json()).GetProperty("items").EnumerateArray().First();
        Assert.Equal(120, shared.GetProperty("estimatedCost").GetDecimal());
        Assert.Equal(120, shared.GetProperty("durationMinutes").GetInt32());

        foreach (var bad in new object[]
        {
            new { title = "Dinner", costBasis = "perTable" },
            new { title = "Dinner", costBasis = "perPerson", quantity = 0 },
            new { title = "Dinner", durationMinutes = 0 },
            new { title = "Dinner", durationMinutes = 24 * 60 + 1 },
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/plans/{id}/items/{dinner}", bad)).StatusCode);
        }

        HttpClient app() => db.Factory.CreateClient();
    }

    [Fact]
    public async Task Scheduling_validates_first_and_needs_every_warning_acknowledged()
    {
        var owner = await ApiClient.SignedInAsync(db.Factory);

        // AT-08: no date → saving as a draft works, scheduling is blocked by an error naming the date.
        var undated = await NewPlan(owner, new { title = "Someday", timeZone = "Asia/Kolkata", clientDraftId = Guid.NewGuid(), items = new object[] { new { itemType = "custom", title = "Picnic", stepKind = "custom" } } });
        var check = await (await owner.PostAsync($"/api/plans/{undated}/validate", null)).Json();
        Assert.False(check.GetProperty("ready").GetBoolean());
        Assert.Equal("startDate", check.GetProperty("errors").EnumerateArray().Single().GetProperty("field").GetString());
        Assert.Equal(HttpStatusCode.PreconditionRequired, (await Schedule(owner, undated, new { }, null)).StatusCode);
        var blocked = await Schedule(owner, undated, new { }, await ETag(owner, undated));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
        Assert.Equal("noDate", (await blocked.Json()).GetProperty("errors")[0].GetProperty("code").GetString());

        // A dated plan with an overlap (AT-07), a step still to choose and unknown costs: ready, but with warnings.
        var created = await (await owner.PostAsJsonAsync("/api/plans", new
        {
            title = "Date night", timeZone = "Asia/Kolkata", startDate = $"{Saturday:yyyy-MM-dd}", clientDraftId = Guid.NewGuid(),
            items = new object[]
            {
                new { itemType = "custom", title = "Dinner", stepKind = "restaurant", startsAt = At(Saturday, 18, 0), durationMinutes = 90, placeName = "Rooftop Grill" },
                new { itemType = "custom", title = "Movie", stepKind = "movie", startsAt = At(Saturday, 19, 0) },
            },
        })).Json();
        var id = created.GetProperty("plan").GetProperty("id").GetGuid();
        var movie = created.GetProperty("items")[1].GetProperty("id").GetGuid();
        var validation = created.GetProperty("validation");
        Assert.True(validation.GetProperty("ready").GetBoolean());
        var keys = validation.GetProperty("warnings").EnumerateArray().Select(w => w.GetProperty("key").GetString()!).ToList();
        Assert.Equal(["unchosen", "unknownCost", $"overlap:{movie}"], keys);
        Assert.Contains("Start it at 7:30 pm", validation.GetProperty("warnings")[2].GetProperty("message").GetString());

        // Proposed edits are checked without being saved.
        var proposed = await (await owner.PostAsJsonAsync($"/api/plans/{id}/validate", new
        {
            title = "Date night", startDate = $"{Saturday:yyyy-MM-dd}",
            items = new object[]
            {
                new { id = created.GetProperty("items")[0].GetProperty("id").GetGuid(), itemType = "custom", title = "Dinner", stepKind = "restaurant", startsAt = At(Saturday, 18, 0), durationMinutes = 90, placeName = "Rooftop Grill", estimatedCost = 1200 },
                new { id = movie, itemType = "custom", title = "Movie", stepKind = "movie", startsAt = At(Saturday, 19, 30), estimatedCost = 600 },
            },
        })).Json();
        Assert.Equal(["unchosen"], proposed.GetProperty("warnings").EnumerateArray().Select(w => w.GetProperty("key").GetString()!));
        Assert.Equal(1800, proposed.GetProperty("knownTotal").GetDecimal());
        Assert.Equal(3, (await (await owner.GetAsync($"/api/plans/{id}")).Json()).GetProperty("validation").GetProperty("warnings").GetArrayLength());

        // Scheduling without acknowledging every warning changes nothing; a stale version is 412.
        var etag = await ETag(owner, id);
        var unacknowledged = await Schedule(owner, id, new { acknowledgedWarnings = new[] { "unchosen", "unknownCost" } }, etag);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unacknowledged.StatusCode);
        Assert.Equal(3, (await unacknowledged.Json()).GetProperty("warnings").GetArrayLength());
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Schedule(owner, id, new { acknowledgedWarnings = keys }, "\"AAAAAAAAB9E=\"")).StatusCode);

        var scheduled = await Schedule(owner, id, new { acknowledgedWarnings = keys }, etag);
        Assert.Equal(HttpStatusCode.OK, scheduled.StatusCode);
        Assert.Equal("scheduled", (await scheduled.Json()).GetProperty("plan").GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, (await Schedule(owner, id, new { acknowledgedWarnings = keys }, etag)).StatusCode); // a retry is harmless

        // Someone else's plan stays a 404.
        var other = await ApiClient.SignedInAsync(db.Factory);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/plans/{id}/validate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Schedule(other, undated, new { }, "\"AAAAAAAAB9E=\"")).StatusCode);
    }

    [Fact]
    public async Task A_time_that_happens_twice_needs_a_choice_that_later_saves_keep()
    {
        var owner = await ApiClient.SignedInAsync(db.Factory);
        // New York's clocks go back at 2:00 on 7 Nov 2027, so 1:30 happens twice (EDT −4 h, then EST −5 h).
        var night = new DateOnly(2027, 11, 7);
        var created = await (await owner.PostAsJsonAsync("/api/plans", new
        {
            title = "Late show", timeZone = "America/New_York", startDate = $"{night:yyyy-MM-dd}", clientDraftId = Guid.NewGuid(),
            items = new object[] { new { itemType = "custom", title = "Late show", stepKind = "custom", startsAt = At(night, 1, 30), estimatedCost = 20 } },
        })).Json();
        var id = created.GetProperty("plan").GetProperty("id").GetGuid();
        var step = created.GetProperty("items")[0].GetProperty("id").GetGuid();
        var ambiguous = created.GetProperty("validation").GetProperty("ambiguousTimes").EnumerateArray().Single();
        Assert.Equal("startsAt", ambiguous.GetProperty("field").GetString());
        Assert.Equal(-240, ambiguous.GetProperty("earlierOffsetMinutes").GetInt32());
        Assert.Equal(-300, ambiguous.GetProperty("laterOffsetMinutes").GetInt32());
        Assert.Equal("later", ambiguous.GetProperty("chosen").GetString());

        var etag = await ETag(owner, id);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Schedule(owner, id, new { }, etag)).StatusCode); // no choice yet
        Assert.Equal(HttpStatusCode.BadRequest, (await Schedule(owner, id, new { timeChoices = new[] { new { itemId = step, field = "startsAt", choice = "middle" } } }, etag)).StatusCode);

        var scheduled = await Schedule(owner, id, new { timeChoices = new[] { new { itemId = step, field = "startsAt", choice = "earlier" } } }, etag);
        Assert.Equal(HttpStatusCode.OK, scheduled.StatusCode);
        var item = (await scheduled.Json()).GetProperty("items")[0];
        Assert.Equal(new DateTimeOffset(2027, 11, 7, 5, 30, 0, TimeSpan.Zero), item.GetProperty("startsAtUtc").GetDateTimeOffset());

        // Saving the plan again with the same local time keeps the chosen occurrence.
        var saved = await Put(owner, id, new
        {
            title = "Late show", startDate = $"{night:yyyy-MM-dd}",
            items = new object[] { new { id = step, itemType = "custom", title = "Late show", stepKind = "custom", startsAt = At(night, 1, 30), estimatedCost = 25 } },
        }, await ETag(owner, id));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var after = await saved.Json();
        Assert.Equal(new DateTimeOffset(2027, 11, 7, 5, 30, 0, TimeSpan.Zero), after.GetProperty("items")[0].GetProperty("startsAtUtc").GetDateTimeOffset());
        Assert.Equal("earlier", after.GetProperty("validation").GetProperty("ambiguousTimes")[0].GetProperty("chosen").GetString());
    }

    [Fact]
    public async Task Plans_export_to_a_calendar_with_real_lengths_and_no_notes_on_shared_links()
    {
        var owner = await ApiClient.SignedInAsync(db.Factory);
        var created = await (await owner.PostAsJsonAsync("/api/plans", new
        {
            title = "Date night, with dessert", timeZone = "Asia/Kolkata", startDate = $"{Saturday:yyyy-MM-dd}", clientDraftId = Guid.NewGuid(),
            items = new object[]
            {
                new { itemType = "custom", title = "Dinner", stepKind = "restaurant", startsAt = At(Saturday, 18, 0), durationMinutes = 90, placeName = "Rooftop Grill; Jubilee Hills", notes = "Ask for the window table, it has the best view of the city lights at night" },
                new { itemType = "custom", title = "Movie", stepKind = "movie", startsAt = At(Saturday, 20, 0), endsAt = At(Saturday, 22, 30) },
                new { itemType = "custom", title = "Dessert", stepKind = "restaurant", startsAt = At(Saturday, 22, 45) },
                new { itemType = "custom", title = "Someday", stepKind = "custom" },
            },
        })).Json();
        var id = created.GetProperty("plan").GetProperty("id").GetGuid();
        var dinner = created.GetProperty("items")[0].GetProperty("id").GetGuid();

        var response = await owner.GetAsync($"/api/plans/{id}/calendar");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/calendar", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("date-night-with-dessert.ics", response.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
        var ics = await response.Content.ReadAsStringAsync();
        Assert.All(ics.Split("\r\n"), line => Assert.True(System.Text.Encoding.UTF8.GetByteCount(line) <= 75, line));
        var unfolded = ics.Replace("\r\n ", "", StringComparison.Ordinal);
        Assert.Equal(3, unfolded.Split("BEGIN:VEVENT").Length - 1); // the untimed step isn't an event
        var start = Saturday.ToDateTime(new TimeOnly(18, 0)).AddHours(-5.5);
        Assert.Contains($"UID:{dinner}@scoutzo.app", unfolded);
        Assert.Contains($"DTSTART:{start:yyyyMMdd'T'HHmmss'Z'}", unfolded);
        Assert.Contains($"DTEND:{start.AddMinutes(90):yyyyMMdd'T'HHmmss'Z'}", unfolded); // from the duration
        Assert.Contains($"DTEND:{start.AddHours(4.5):yyyyMMdd'T'HHmmss'Z'}", unfolded); // the movie's end time
        Assert.Contains("LOCATION:Rooftop Grill\\; Jubilee Hills", unfolded);
        Assert.Contains("Length not set.", unfolded); // dessert: no end is made up
        Assert.Contains("window table", unfolded);
        Assert.Contains("STATUS:TENTATIVE", unfolded);

        // Friends with the link get the same events without the notes.
        var token = (await (await owner.PostAsJsonAsync($"/api/plans/{id}/share", new { expiry = "7d" })).Json()).GetProperty("token").GetString();
        var shared = (await (await db.Factory.CreateClient().GetAsync($"/api/shared/plans/{token}/calendar")).Content.ReadAsStringAsync()).Replace("\r\n ", "", StringComparison.Ordinal);
        Assert.Equal(3, shared.Split("BEGIN:VEVENT").Length - 1);
        Assert.DoesNotContain(dinner.ToString(), shared); // no internal ids
        Assert.DoesNotContain("window table", shared);
        Assert.Equal(HttpStatusCode.NotFound, (await db.Factory.CreateClient().GetAsync($"/api/shared/plans/{new string('x', 43)}/calendar")).StatusCode);

        // A dated plan without times is one all-day event; an undated one can't be exported; others' plans are 404.
        var allDay = await NewPlan(owner, new { title = "Beach day", timeZone = "Asia/Kolkata", startDate = $"{Saturday:yyyy-MM-dd}", clientDraftId = Guid.NewGuid(), items = new object[] { new { itemType = "custom", title = "Swim", stepKind = "custom" } } });
        var day = await (await owner.GetAsync($"/api/plans/{allDay}/calendar")).Content.ReadAsStringAsync();
        Assert.Contains($"DTSTART;VALUE=DATE:{Saturday:yyyyMMdd}", day);
        Assert.Contains($"DTEND;VALUE=DATE:{Saturday.AddDays(1):yyyyMMdd}", day);
        var undated = await NewPlan(owner, new { title = "Someday", timeZone = "Asia/Kolkata", clientDraftId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"/api/plans/{undated}/calendar")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await (await ApiClient.SignedInAsync(db.Factory)).GetAsync($"/api/plans/{id}/calendar")).StatusCode);
    }

    private static Task<HttpResponseMessage> Schedule(HttpClient client, Guid id, object body, string? ifMatch)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/plans/{id}/schedule") { Content = JsonContent.Create(body) };
        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        return client.SendAsync(request);
    }

    private static async Task<string> ETag(HttpClient client, Guid id) =>
        (await client.GetAsync($"/api/plans/{id}")).Headers.ETag!.Tag;

    private static Task<HttpResponseMessage> Put(HttpClient client, Guid id, object body, string? ifMatch)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/plans/{id}") { Content = JsonContent.Create(body) };
        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        return client.SendAsync(request);
    }

    private static async Task<Guid> NewPlan(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/plans", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Json()).GetProperty("plan").GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> TryAdd(HttpClient client, Guid planId, object body) =>
        client.PostAsJsonAsync($"/api/plans/{planId}/items", body);

    private static async Task<Guid> AddItem(HttpClient client, Guid planId, object body)
    {
        var response = await TryAdd(client, planId, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Json()).GetProperty("id").GetGuid();
    }
}
