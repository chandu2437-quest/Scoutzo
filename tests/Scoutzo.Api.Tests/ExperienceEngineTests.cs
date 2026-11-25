using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Discovery.Managers;
using Scoutzo.Modules.Experiences.BusinessObjects;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Experiences.Repositories;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Scoutzo.Api.Tests;

/// <summary>Dynamic Experience engine, step 1: the template registry and the planning context.</summary>
public class ExperienceEngineTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    // Monday 2026-11-23, 18:30 UTC: 12:30 in Dallas, 00:00 (Tuesday) in Hyderabad.
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 18, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Seeded_templates_are_well_formed()
    {
        var templates = TemplateSeedData.Templates();
        var ideas = ExperienceSeedData.Experiences().Select(e => e.Slug).ToHashSet();
        Assert.Equal(6, templates.Count);
        Assert.Equal(templates.Count, templates.Select(t => t.Slug).Distinct().Count());
        foreach (var t in templates)
        {
            Assert.Equal(TemplateSeedData.IdFor(t.Slug, t.Version), t.Id);
            Assert.Contains(t.IdeaSlug!, ideas);
            Assert.NotEmpty(t.Steps);
            Assert.Equal(t.Steps.Count, t.Steps.Select(s => s.StepKey).Distinct().Count());
            Assert.Contains(t.Steps, s => s.Required);
            Assert.True(t.Steps.Count(s => s.FixedStart) <= 1, $"{t.Slug}: more than one anchor");
            Assert.All(t.Steps, s =>
            {
                Assert.InRange(s.MinMinutes, 1, s.DefaultMinutes);
                Assert.InRange(s.DefaultMinutes, s.MinMinutes, s.MaxMinutes);
                Assert.Equal(s.Kind == TemplateStepKind.AtHome, s.Capability is null);
                if (s.Kind == TemplateStepKind.Place)
                {
                    Assert.Equal(ExperienceCapability.Places, s.Capability);
                    Assert.False(string.IsNullOrWhiteSpace(s.PlaceSearch));
                }
            });
            Assert.NotEmpty(t.Occasions);
            Assert.All(t.Occasions, o => Assert.True(ReferenceData.IsOccasion(o.OccasionCode), o.OccasionCode));
            Assert.All(t.Rules, r => Assert.Contains(r.RuleCode, TemplateSeedData.Rules.All));
        }
    }

    [Fact]
    public async Task Templates_are_listed_in_the_occasions_priority_order()
    {
        var client = factory.CreateClient();

        var weekend = await client.GetFromJsonAsync<JsonElement>("/api/experiences/templates?occasion=Weekend");
        Assert.Equal(["market-and-brunch", "activity-then-food", "museum-afternoon", "dinner-and-a-movie"],
            weekend.EnumerateArray().Select(t => t.GetProperty("slug").GetString()));

        var all = await client.GetFromJsonAsync<JsonElement>("/api/experiences/templates");
        Assert.Equal(6, all.GetArrayLength());
        var dinner = all.EnumerateArray().Single(t => t.GetProperty("slug").GetString() == "dinner-and-a-movie");
        Assert.Equal(["dinner", "movie", "dessert"], dinner.GetProperty("steps").EnumerateArray().Select(s => s.GetProperty("key").GetString()));
        var movie = dinner.GetProperty("steps")[1];
        Assert.Equal(("screening", "screenings", true), (movie.GetProperty("kind").GetString(), movie.GetProperty("capability").GetString(), movie.GetProperty("fixedStart").GetBoolean()));
        var buffer = dinner.GetProperty("rules").EnumerateArray().Single(r => r.GetProperty("rule").GetString() == "arrival-buffer");
        Assert.Equal("15", buffer.GetProperty("parameters").GetProperty("minutes").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/experiences/templates?occasion=brunch")).StatusCode);
    }

    [Fact]
    public void Time_zone_comes_from_the_browser_then_the_state_then_the_country()
    {
        Assert.Equal(("Asia/Tokyo", TimeZoneSource.Browser), ExperienceContextManager.ResolveZone("Asia/Tokyo", "US", "TX"));
        Assert.Equal(("America/Chicago", TimeZoneSource.Region), ExperienceContextManager.ResolveZone(null, "US", "tx"));
        Assert.Equal(("America/Los_Angeles", TimeZoneSource.Region), ExperienceContextManager.ResolveZone(null, "US", "CA"));
        Assert.Equal(("America/New_York", TimeZoneSource.Country), ExperienceContextManager.ResolveZone(null, "US", null));
        Assert.Equal(("Asia/Kolkata", TimeZoneSource.Country), ExperienceContextManager.ResolveZone(null, "IN", "TG"));
        Assert.Equal(("Asia/Kolkata", TimeZoneSource.Country), ExperienceContextManager.ResolveZone("Not/AZone", "IN", null));
    }

    [Fact]
    public async Task Context_resolves_city_point_zone_local_time_and_market_units()
    {
        var client = Client();

        var city = await Context(client, new { country = "us", region = "TX", city = "Lewisville" });
        Assert.Equal(("US", "TX", "Lewisville", "city-lewisville"), (city.GetProperty("country").GetString(), city.GetProperty("region").GetString(),
            city.GetProperty("city").GetString(), city.GetProperty("cityId").GetString()));
        Assert.Equal(("city", 33.046, -96.994), (city.GetProperty("locationSource").GetString(), city.GetProperty("latitude").GetDouble(), city.GetProperty("longitude").GetDouble()));
        Assert.Equal(("America/Chicago", "region"), (city.GetProperty("timeZone").GetString(), city.GetProperty("timeZoneSource").GetString()));
        Assert.Equal(("2026-11-23", "12:30", -360), (city.GetProperty("localDate").GetString(), city.GetProperty("localTime").GetString(), city.GetProperty("utcOffsetMinutes").GetInt32()));
        Assert.Equal(("USD", "miles", "in Lewisville"), (city.GetProperty("currency").GetString(), city.GetProperty("distanceUnit").GetString(), city.GetProperty("near").GetString()));

        // A shared position wins over the city's centre (the city id is still resolved); the browser's zone wins.
        var position = await Context(client, new { country = "US", region = "TX", city = "Lewisville", latitude = 33.04567, longitude = -96.98765, timeZone = "America/Denver" });
        Assert.Equal(("position", 33.046, -96.988, "near you"), (position.GetProperty("locationSource").GetString(), position.GetProperty("latitude").GetDouble(),
            position.GetProperty("longitude").GetDouble(), position.GetProperty("near").GetString()));
        Assert.Equal(("city-lewisville", "America/Denver", "browser"), (position.GetProperty("cityId").GetString(), position.GetProperty("timeZone").GetString(),
            position.GetProperty("timeZoneSource").GetString()));

        var india = await Context(client, new { country = "IN", region = "TG", city = "Hyderabad" });
        Assert.Equal(("Asia/Kolkata", "2026-11-24", "00:00", 330), (india.GetProperty("timeZone").GetString(), india.GetProperty("localDate").GetString(),
            india.GetProperty("localTime").GetString(), india.GetProperty("utcOffsetMinutes").GetInt32()));
        Assert.Equal(("INR", "km"), (india.GetProperty("currency").GetString(), india.GetProperty("distanceUnit").GetString()));

        var unknown = await Context(client, new { country = "US", city = "Nowhere" });
        Assert.Equal("none", unknown.GetProperty("locationSource").GetString());
        Assert.Equal(JsonValueKind.Null, unknown.GetProperty("cityId").ValueKind);
        Assert.Equal(JsonValueKind.Null, unknown.GetProperty("near").ValueKind);

        foreach (var bad in new object[]
        {
            new { country = "FR" },
            new { country = "US", latitude = 33.0 },
            new { country = "US", timeZone = "Mars/Base" },
            new { country = "US", region = "TEXAS" },
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/discovery/context", bad)).StatusCode);
        }
    }

    private HttpClient Client()
    {
        var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddScoped<IPlacesProvider>(_ => new HomePlacesTests.FakePlaces());
            s.AddSingleton<TimeProvider>(new MovableTime(Now));
        }));
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");
        return client;
    }

    private static async Task<JsonElement> Context(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/discovery/context", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
