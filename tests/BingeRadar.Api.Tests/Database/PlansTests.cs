using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace BingeRadar.Api.Tests.Database;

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
