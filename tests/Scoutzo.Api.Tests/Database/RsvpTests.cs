using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Scoutzo.Api.Tests.Database;

[Collection(SqlServerCollection.Name)]
public class RsvpTests(SqlServerFixture db)
{
    [Fact]
    public async Task Guests_answer_with_their_personal_link_and_the_organizer_sees_the_headcount()
    {
        var owner = await ApiClient.SignedInAsync(db.Factory);
        var id = await NewPlan(owner);
        await owner.PatchAsJsonAsync($"/api/plans/{id}", new { guests = new[] { "Ravi", "Priya" } }); // names from before RSVP

        var people = await (await owner.GetAsync($"/api/plans/{id}/people")).Json();
        Assert.Equal(["Ravi", "Priya"], people.GetProperty("invitations").EnumerateArray().Select(i => i.GetProperty("name").GetString()));
        Assert.All(people.GetProperty("invitations").EnumerateArray(), i => Assert.False(i.GetProperty("hasLink").GetBoolean()));
        Assert.Equal(1, people.GetProperty("headcount").GetProperty("confirmed").GetInt32()); // the organizer

        var ravi = (await (await owner.PostAsync($"/api/plans/{id}/invitations/{InvitationId(people, "Ravi")}/link", null)).Json()).GetProperty("token").GetString()!;
        Assert.Equal(43, ravi.Length);
        var sam = await (await owner.PostAsJsonAsync($"/api/plans/{id}/invitations", new { name = "Sam" })).Json();
        var samToken = sam.GetProperty("token").GetString()!;
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"/api/plans/{id}/invitations", new { name = "sam" })).StatusCode); // already invited

        var guest = db.Factory.CreateClient(); // no account
        var invite = await (await guest.GetAsync($"/api/invites/{ravi}")).Json();
        Assert.Equal("Ravi", invite.GetProperty("invitedAs").GetString());
        Assert.Equal("pending", invite.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, invite.GetProperty("plan").GetProperty("guests").ValueKind); // other guests aren't named

        Assert.Equal(HttpStatusCode.BadRequest, (await Respond(guest, ravi, new { status = "going", extras = 1 })).StatusCode); // extras not allowed yet
        var going = await (await Respond(guest, ravi, new { status = "going", name = "Ravi K", note = "Vegetarian" })).Json();
        Assert.Equal("going", going.GetProperty("status").GetString());
        await Respond(guest, samToken, new { status = "maybe" });

        people = await (await owner.GetAsync($"/api/plans/{id}/people")).Json();
        var count = people.GetProperty("headcount");
        Assert.Equal(2, count.GetProperty("confirmed").GetInt32()); // organizer + Ravi
        Assert.Equal(1, count.GetProperty("maybe").GetInt32());
        Assert.Equal(1, count.GetProperty("pending").GetInt32());
        var raviRow = people.GetProperty("invitations").EnumerateArray().First(i => i.GetProperty("name").GetString() == "Ravi");
        Assert.Equal("Ravi K", raviRow.GetProperty("responseName").GetString());
        Assert.Equal("Vegetarian", raviRow.GetProperty("note").GetString());

        var shared = await (await guest.GetAsync($"/api/shared/plans/{(await (await owner.PostAsync($"/api/plans/{id}/share", null)).Json()).GetProperty("token").GetString()}")).Json();
        Assert.Equal(1, shared.GetProperty("going").GetInt32());
        Assert.DoesNotContain("Vegetarian", shared.GetRawText());

        // A new link replaces the old one; removing a guest ends their link.
        var newRavi = (await (await owner.PostAsync($"/api/plans/{id}/invitations/{InvitationId(people, "Ravi")}/link", null)).Json()).GetProperty("token").GetString();
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"/api/invites/{ravi}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await guest.GetAsync($"/api/invites/{newRavi}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/plans/{id}/invitations/{InvitationId(people, "Sam")}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"/api/invites/{samToken}")).StatusCode);
        Assert.DoesNotContain("Sam", (await (await owner.GetAsync($"/api/plans/{id}")).Json()).GetProperty("plan").GetProperty("guests").GetRawText());

        var stranger = await ApiClient.SignedInAsync(db.Factory);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/plans/{id}/people")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsJsonAsync($"/api/plans/{id}/invitations", new { name = "Mallory" })).StatusCode);
    }

    [Fact]
    public async Task Extras_capacity_and_approval_never_overbook_and_answers_close_at_the_deadline()
    {
        var clock = new MovableTime(DateTimeOffset.UtcNow);
        using var app = db.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(clock)));
        var owner = await ApiClient.SignedInAsync(app);
        var id = await NewPlan(owner);
        var guest = app.CreateClient();
        var a = await Invite(owner, id, "Asha");
        var b = await Invite(owner, id, "Bala");
        var c = await Invite(owner, id, "Chitra");

        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync($"/api/plans/{id}/rsvp-settings", new { allowExtras = true, maxExtras = 2, capacity = 4 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/plans/{id}/rsvp-settings", new { maxExtras = 6 })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Respond(guest, a.Token, new { status = "going", extras = 1 })).StatusCode); // 1 + Asha + 1 = 3
        var tooMany = await Respond(guest, b.Token, new { status = "going", extras = 1 }); // would be 5 > 4
        Assert.Equal(HttpStatusCode.Conflict, tooMany.StatusCode);
        Assert.Contains("1 spot", await tooMany.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await Respond(guest, b.Token, new { status = "going" })).StatusCode); // 4 = full
        Assert.Equal(HttpStatusCode.Conflict, (await Respond(guest, c.Token, new { status = "going" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Respond(guest, c.Token, new { status = "maybe" })).StatusCode); // maybe never takes a spot

        // Capacity can't drop below who's confirmed; nobody is evicted silently.
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/plans/{id}/rsvp-settings", new { capacity = 3 })).StatusCode);

        // Approval: requested extras wait for the organizer and don't count until approved.
        await owner.PutAsJsonAsync($"/api/plans/{id}/rsvp-settings", new { requireApproval = true, clearCapacity = true });
        await Respond(guest, b.Token, new { status = "going", extras = 2 });
        var people = await (await owner.GetAsync($"/api/plans/{id}/people")).Json();
        Assert.Equal(4, people.GetProperty("headcount").GetProperty("confirmed").GetInt32());
        Assert.Equal(2, people.GetProperty("headcount").GetProperty("extrasAwaitingApproval").GetInt32());
        var approved = await (await owner.PostAsJsonAsync($"/api/plans/{id}/invitations/{b.Id}/extras", new { approve = true })).Json();
        Assert.Equal(6, approved.GetProperty("headcount").GetProperty("confirmed").GetInt32());

        // Declining clears extras.
        await Respond(guest, b.Token, new { status = "declined", extras = 0 });
        Assert.Equal(3, (await (await owner.GetAsync($"/api/plans/{id}/people")).Json()).GetProperty("headcount").GetProperty("confirmed").GetInt32());

        // Deadline: answers close.
        var deadline = DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(clock.GetUtcNow().AddHours(2), TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata")).DateTime, DateTimeKind.Unspecified);
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync($"/api/plans/{id}/rsvp-settings", new { deadline = deadline.ToString("yyyy-MM-ddTHH:mm:ss") })).StatusCode);
        clock.Now = clock.Now.AddHours(3);
        var closed = await guest.GetFromJsonAsync<JsonElement>($"/api/invites/{c.Token}");
        Assert.True(closed.GetProperty("closed").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await Respond(guest, c.Token, new { status = "going" })).StatusCode);
    }

    [Fact]
    public async Task Two_guests_racing_for_the_last_spot_cannot_both_get_it()
    {
        var owner = await ApiClient.SignedInAsync(db.Factory);
        var id = await NewPlan(owner);
        await owner.PutAsJsonAsync($"/api/plans/{id}/rsvp-settings", new { capacity = 2 }); // the organizer + one
        var tokens = new List<string>();
        for (var i = 0; i < 6; i++)
        {
            tokens.Add((await Invite(owner, id, $"Guest {i}")).Token);
        }

        var guest = db.Factory.CreateClient();
        var answers = await Task.WhenAll(tokens.Select(t => Respond(guest, t, new { status = "going" })));
        Assert.Single(answers, r => r.StatusCode == HttpStatusCode.OK);
        var people = await (await owner.GetAsync($"/api/plans/{id}/people")).Json();
        Assert.Equal(2, people.GetProperty("headcount").GetProperty("confirmed").GetInt32());
    }

    private static async Task<Guid> NewPlan(HttpClient owner)
    {
        var response = await owner.PostAsJsonAsync("/api/plans", new { title = "Saturday with friends", timeZone = "Asia/Kolkata" });
        return (await response.Json()).GetProperty("plan").GetProperty("id").GetGuid();
    }

    private static async Task<(Guid Id, string Token)> Invite(HttpClient owner, Guid planId, string name)
    {
        var link = await (await owner.PostAsJsonAsync($"/api/plans/{planId}/invitations", new { name })).Json();
        return (link.GetProperty("invitation").GetProperty("id").GetGuid(), link.GetProperty("token").GetString()!);
    }

    private static Guid InvitationId(JsonElement people, string name) =>
        people.GetProperty("invitations").EnumerateArray().First(i => i.GetProperty("name").GetString() == name).GetProperty("id").GetGuid();

    private static Task<HttpResponseMessage> Respond(HttpClient guest, string token, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/invites/{token}/rsvp") { Content = JsonContent.Create(body) };
        request.Headers.Add("X-Scoutzo-Csrf", "1");
        return guest.SendAsync(request);
    }
}
