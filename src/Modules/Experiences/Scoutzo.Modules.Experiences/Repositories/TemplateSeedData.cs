using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Experiences.DataObjects;
using static Scoutzo.Modules.Experiences.Contracts.OccasionCodes;

namespace Scoutzo.Modules.Experiences.Repositories;

/// <summary>
/// The first experience templates (Dynamic Experience spec §10/§11), chosen because the data they need exists today: places
/// with opening hours (Google), screenings (MovieGlu, where licensed) and streaming availability (TMDB / JustWatch). Each
/// plans an existing editorial idea (same slug), so idea links keep working. Seeded by migrations; to change one, add a new
/// version (never edit an active version: saved plans and logs refer to it).
/// </summary>
internal static class TemplateSeedData
{
    private static readonly DateTimeOffset SeedTime = new(2026, 11, 24, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Rule codes the composer understands.</summary>
    public static class Rules
    {
        /// <summary>Every place step must be open for its whole slot (from the provider's hours). Blocking.</summary>
        public const string OpeningHours = "opening-hours";

        /// <summary>Minutes between arriving and a fixed start (e.g. a screening). Parameter: minutes.</summary>
        public const string ArrivalBuffer = "arrival-buffer";

        /// <summary>Minutes added between stops on top of the travel estimate. Parameter: minutes.</summary>
        public const string TravelBuffer = "travel-buffer";

        /// <summary>The plan's local start and end must fall within a window. Parameters: start, end ("HH:mm").</summary>
        public const string TimeWindow = "time-window";

        /// <summary>A live plan needs a real screening; without one the experience is "Idea only". Blocking.</summary>
        public const string ScreeningRequired = "screening-required";

        /// <summary>A live plan needs a title streaming in the viewer's country. Blocking.</summary>
        public const string StreamingInCountry = "streaming-in-country";

        /// <summary>
        /// Outdoor steps (parameter <c>steps</c>, comma-separated keys): warned when they run after sunset, when rain is likely
        /// or an official weather alert is active. Not blocking: the viewer decides.
        /// </summary>
        public const string Outdoor = "outdoor";

        public static readonly IReadOnlyList<string> All =
            [OpeningHours, ArrivalBuffer, TravelBuffer, TimeWindow, ScreeningRequired, StreamingInCountry, Outdoor];
    }

    private sealed record Step(string Key, string Label, TemplateStepKind Kind, ExperienceCapability? Capability, bool Required,
        bool FixedStart, int Min, int Default, int Max, string? PlaceSearch = null);

    private sealed record Rule(string Code, bool Blocking, params (string Name, string Value)[] Parameters);

    private sealed record Definition(string Slug, int Version, string Name, string Description, ExperienceSetting Setting,
        string IdeaSlug, Step[] Steps, (string Occasion, int Priority)[] Occasions, Rule[] Rules);

    private static Step Place(string key, string label, string search, int min, int @default, int max, bool required = true) =>
        new(key, label, TemplateStepKind.Place, ExperienceCapability.Places, required, false, min, @default, max, search);

    private static readonly Definition[] Definitions =
    [
        new("dinner-and-a-movie", 1, "Dinner & a movie",
            "Dinner near a cinema, timed around a real screening, with dessert after if there's time.",
            ExperienceSetting.Out, "dinner-and-a-movie",
            [
                Place("dinner", "Dinner", "restaurant", 60, 75, 120),
                new("movie", "Movie", TemplateStepKind.Screening, ExperienceCapability.Screenings, true, true, 90, 150, 210, "movie theater"),
                Place("dessert", "Dessert", "dessert shop", 20, 30, 45, required: false),
            ],
            [(Tonight, 1), (DateNight, 1), (MovieNight, 1), (Weekend, 3)],
            [new(Rules.ScreeningRequired, true), new(Rules.OpeningHours, true), new(Rules.ArrivalBuffer, true, ("minutes", "15")),
                new(Rules.TravelBuffer, true, ("minutes", "10"))]),
        new("activity-then-food", 1, "Activity & food",
            "Something fun nearby while it's open, then food close by.",
            ExperienceSetting.Out, "activity-then-food",
            [Place("activity", "Activity", "bowling alley", 60, 90, 150), Place("food", "Food", "restaurant", 45, 60, 90)],
            [(Tonight, 2), (Weekend, 2)],
            [new(Rules.OpeningHours, true), new(Rules.TravelBuffer, true, ("minutes", "10"))]),
        new("dessert-and-a-walk", 1, "Dessert & a walk",
            "An open dessert place, then a walk somewhere pleasant nearby.",
            ExperienceSetting.Out, "dessert-and-a-walk",
            [Place("dessert", "Dessert", "dessert shop", 20, 30, 45), Place("walk", "Walk", "park", 30, 45, 90)],
            [(Tonight, 3), (DateNight, 2)],
            [new(Rules.OpeningHours, true), new(Rules.TravelBuffer, true, ("minutes", "5")), new(Rules.Outdoor, false, ("steps", "walk"))]),
        new("market-and-brunch", 1, "Market & brunch",
            "A market while it's open, then brunch nearby.",
            ExperienceSetting.Out, "market-and-brunch",
            [Place("market", "Market", "farmers market", 45, 60, 120), Place("brunch", "Brunch", "brunch restaurant", 45, 60, 90)],
            [(Weekend, 1)],
            [new(Rules.OpeningHours, true), new(Rules.TimeWindow, true, ("start", "08:00"), ("end", "14:00")),
                new(Rules.TravelBuffer, true, ("minutes", "10")), new(Rules.Outdoor, false, ("steps", "market"))]),
        new("museum-afternoon", 1, "Museum afternoon",
            "A museum while it's open, with a café nearby after.",
            ExperienceSetting.Out, "museum-afternoon",
            [Place("museum", "Museum", "museum", 90, 120, 180), Place("cafe", "Café", "cafe", 20, 30, 45, required: false)],
            [(Weekend, 2), (DateNight, 3)],
            [new(Rules.OpeningHours, true), new(Rules.TimeWindow, true, ("start", "10:00"), ("end", "18:00")),
                new(Rules.TravelBuffer, true, ("minutes", "5"))]),
        new("at-home-movie-night", 1, "At-home movie night",
            "A film that's streaming in your country, with snacks and the phones away.",
            ExperienceSetting.AtHome, "at-home-movie-night",
            [
                new("snacks", "Snacks", TemplateStepKind.AtHome, null, false, false, 15, 20, 45),
                new("movie", "Movie", TemplateStepKind.Streaming, ExperienceCapability.Streaming, true, false, 80, 120, 200),
            ],
            [(StayIn, 1), (MovieNight, 2), (Tonight, 4), (DateNight, 4)],
            [new(Rules.StreamingInCountry, true)]),
    ];

    /// <summary>A stable id from slug and version, so ids never change between builds or databases.</summary>
    public static Guid IdFor(string slug, int version)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"quest-template:{slug}:v{version}"));
        return new Guid(hash.AsSpan(0, 16));
    }

    /// <summary>Complete templates with steps, occasions and rules (for the in-memory source and tests).</summary>
    public static IReadOnlyList<ExperienceTemplate> Templates() => [.. Definitions.Select(d => Build(d, withChildren: true))];

    /// <summary>Template rows only, for <c>HasData</c>.</summary>
    public static IEnumerable<ExperienceTemplate> TemplateRows() => Definitions.Select(d => Build(d, withChildren: false));

    public static IEnumerable<ExperienceTemplateStep> StepRows() => Templates().SelectMany(t => t.Steps);

    public static IEnumerable<ExperienceTemplateOccasion> OccasionRows() => Templates().SelectMany(t => t.Occasions);

    public static IEnumerable<ExperienceTemplateRule> RuleRows() => Templates().SelectMany(t => t.Rules);

    private static ExperienceTemplate Build(Definition d, bool withChildren)
    {
        var id = IdFor(d.Slug, d.Version);
        var template = new ExperienceTemplate(id, d.Slug, d.Version, TemplateStatus.Active, d.Name, d.Description, d.Setting, d.IdeaSlug, SeedTime);
        if (withChildren)
        {
            template.Steps.AddRange(d.Steps.Select((s, i) => new ExperienceTemplateStep(id, s.Key, (i + 1) * 10, s.Label, s.Kind, s.Capability,
                s.Required, s.FixedStart, s.Min, s.Default, s.Max, s.PlaceSearch)));
            template.Occasions.AddRange(d.Occasions.Select(o => new ExperienceTemplateOccasion(id, o.Occasion, o.Priority)));
            template.Rules.AddRange(d.Rules.Select(r => new ExperienceTemplateRule(id, r.Code,
                JsonSerializer.Serialize(r.Parameters.ToDictionary(p => p.Name, p => p.Value)), r.Blocking)));
        }

        return template;
    }
}
