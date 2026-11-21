using System.Security.Cryptography;
using System.Text;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Experiences.BusinessObjects;
using Scoutzo.Modules.Experiences.DataObjects;
using static Scoutzo.Modules.Experiences.Contracts.OccasionCodes;

namespace Scoutzo.Modules.Experiences.Repositories;

/// <summary>
/// Editorial starter ideas, shipped with the migrations and served in memory when no database is configured.
/// They describe <em>what</em> to do, never a specific venue, opening hours, showtime or price: those come only
/// from licensed providers. Durations and cost levels are typical estimates and the UI labels them as such.
/// Slugs are stable (ids derive from them); append new ideas instead of renaming.
/// </summary>
internal static class ExperienceSeedData
{
    public const string Provider = ReferenceData.EditorialProvider;

    private static readonly DateTimeOffset SeedTime = new(2026, 11, 20, 0, 0, 0, TimeSpan.Zero);

    private const ExperienceSetting Home = ExperienceSetting.AtHome;
    private const ExperienceSetting Out = ExperienceSetting.Out;

    private sealed record Row(
        string Slug, string Title, string Summary, string Description, ExperienceSetting Setting, int? Minutes, CostLevel Cost,
        string[] Occasions, string[] Categories, string[] GoodFor);

    private static readonly Row[] Rows =
    [
        new("dinner-and-a-movie", "Dinner and a movie", "A relaxed dinner out, then a film on the big screen.",
            "The classic evening: eat somewhere near a cinema, then catch a show. Check the showtimes first so dinner doesn't run into the film.",
            Out, 240, CostLevel.Medium, [Tonight, DateNight, Weekend, MovieNight], ["food", "movies"], ["couple", "friends"]),
        new("at-home-movie-night", "At-home movie night", "Pick a film, dim the lights and make it an event.",
            "Choose something streaming in your country, make popcorn or order in, and put the phones away for two hours.",
            Home, 150, CostLevel.Low, [MovieNight, StayIn, Tonight, DateNight], ["movies", "food"], ["solo", "couple", "friends", "family"]),
        new("new-release-in-theatres", "Catch a new release in theatres", "See what just opened at the cinema.",
            "Look at what's newly in theatres near you, pick a show time that suits you and book from the cinema's own site.",
            Out, 180, CostLevel.Medium, [MovieNight, Weekend, DateNight], ["movies"], ["solo", "couple", "friends", "family"]),
        new("dessert-and-a-walk", "Dessert and an evening walk", "Something sweet, then a slow walk to talk it all over.",
            "Find a dessert place you haven't tried, then walk it off somewhere pleasant: a park, a lakeside or a lively street.",
            Out, 90, CostLevel.Low, [Tonight, DateNight], ["food", "snacks", "outdoors"], ["couple", "friends", "solo"]),
        new("street-food-snack-run", "Street food snack run", "Share two or three small bites from street stalls or food trucks.",
            "Pick a busy food street or food-truck spot and share a few small plates instead of one big meal. Stalls with a queue and quick turnover are usually the freshest.",
            Out, 75, CostLevel.Low, [Tonight, Weekend], ["snacks", "food", "social"], ["friends", "couple", "solo", "family"]),
        new("tea-and-evening-snacks", "Tea or coffee and evening snacks", "A hot drink and a plate of snacks at a café or tea stall.",
            "The easy evening reset: chai and samosas, coffee and a pastry, or whatever your neighbourhood does best.",
            Out, 45, CostLevel.Low, [Tonight], ["snacks", "food"], ["solo", "friends", "couple"]),
        new("snack-board-night-in", "Snack board night in", "Build a big snack board and graze through the evening.",
            "Mix something crunchy, something sweet and something fresh, put on a show or a game, and skip cooking a full meal.",
            Home, 90, CostLevel.Low, [Tonight, StayIn, MovieNight], ["snacks", "food"], ["friends", "family", "couple"]),
        new("activity-then-food", "Activity, then food", "Bowling, climbing or mini-golf, followed by a casual bite.",
            "Do something a little competitive for an hour, then refuel somewhere casual nearby.",
            Out, 180, CostLevel.Medium, [Tonight, Weekend], ["active", "games", "food", "social"], ["friends", "family", "couple"]),
        new("cook-a-new-recipe", "Cook a new recipe together", "Choose a dish you've never made and cook it as a team.",
            "Pick a cuisine, shop for the ingredients together and split the jobs. Eating it is the reward.",
            Home, 120, CostLevel.Low, [StayIn, DateNight, Weekend], ["food", "creative"], ["couple", "friends", "family"]),
        new("board-game-night", "Board game night", "Dig out the games or try a new one with friends.",
            "Invite a few people, set out snacks and play something everyone can learn in ten minutes.",
            Home, 180, CostLevel.Free, [StayIn, Tonight, Weekend], ["games", "social"], ["friends", "family", "couple"]),
        new("sunset-picnic", "Sunset picnic in the park", "Pack simple food and watch the evening come in.",
            "Bring a blanket, something to eat and drink, and find a spot facing west.",
            Out, 120, CostLevel.Low, [Tonight, DateNight, Weekend], ["outdoors", "food"], ["couple", "friends", "family"]),
        new("live-music-night", "Live music night", "A small gig, an open mic or a concert.",
            "Check local listings for a band, a classical recital or an open mic, and get there early for a good spot.",
            Out, 180, CostLevel.Medium, [Tonight, DateNight, Weekend], ["music", "nightlife"], ["solo", "couple", "friends"]),
        new("stand-up-comedy", "Stand-up comedy show", "An evening of laughs at a comedy club or open mic.",
            "Open-mic nights are cheap and unpredictable; headline shows need booking ahead.",
            Out, 150, CostLevel.Medium, [Tonight, DateNight], ["nightlife", "social"], ["couple", "friends"]),
        new("morning-hike", "Morning hike", "Start the day on a trail and earn a big breakfast.",
            "Choose a trail that matches everyone's fitness, start early to beat the heat, and carry water.",
            Out, 240, CostLevel.Free, [Weekend], ["outdoors", "active"], ["solo", "friends", "couple", "family"]),
        new("market-and-brunch", "Market morning and brunch", "Browse a local market, then sit down for brunch.",
            "Wander a farmers' market or weekend bazaar, pick up something for later, then linger over brunch.",
            Out, 180, CostLevel.Low, [Weekend], ["food", "outdoors"], ["couple", "friends", "family"]),
        new("museum-afternoon", "Museum or gallery afternoon", "Pick one exhibition and take your time with it.",
            "Choose a single exhibition instead of the whole building, and finish at the café.",
            Out, 180, CostLevel.Low, [Weekend, DateNight], ["culture", "learning"], ["solo", "couple", "family"]),
        new("day-trip", "Day trip to a nearby town", "Pick somewhere within two hours and explore.",
            "Leave early, walk the old centre, try the local speciality and be home by night.",
            Out, 480, CostLevel.Medium, [Weekend], ["travel", "outdoors", "food"], ["couple", "friends", "family"]),
        new("scenic-bike-ride", "Bike ride on a scenic route", "An easy ride along a lake, river or quiet road.",
            "Rent or bring bikes, pick a flat loop and plan a stop for a drink halfway.",
            Out, 150, CostLevel.Low, [Weekend, Tonight], ["active", "outdoors"], ["solo", "friends", "family", "couple"]),
        new("start-a-new-series", "Start a new series", "Line up a series and watch the first few episodes.",
            "Pick something available on a service you already have, and decide in advance how many episodes is enough.",
            Home, 180, CostLevel.Low, [StayIn, MovieNight], ["movies"], ["solo", "couple", "family"]),
        new("spa-evening-at-home", "Spa evening at home", "A long bath, a face mask, calm music and an early night.",
            "Switch off notifications, make tea and give yourself a full hour with nothing to do.",
            Home, 90, CostLevel.Low, [StayIn, Tonight], ["wellness"], ["solo", "couple"]),
        new("drop-in-class", "Drop-in yoga or fitness class", "Try a class without signing up for a membership.",
            "Many studios offer a first class or a single drop-in session; check their own site for times.",
            Out, 75, CostLevel.Low, [Tonight, Weekend], ["wellness", "active"], ["solo", "friends"]),
        new("cooking-class", "Take a cooking class", "Learn a cuisine from someone who knows it well.",
            "Group classes usually end with eating what you made. Book ahead; they fill up.",
            Out, 180, CostLevel.High, [DateNight, Weekend, Vacation], ["food", "learning"], ["couple", "friends"]),
        new("dinner-with-a-view", "Dinner with a view", "A special meal somewhere with a view.",
            "Book a table at a rooftop, waterfront or hillside restaurant and ask for a window seat.",
            Out, 150, CostLevel.High, [DateNight], ["food", "nightlife"], ["couple"]),
        new("stargazing", "Stargazing night", "Get away from city lights with a blanket and a sky app.",
            "Check the weather and the moon phase, drive somewhere dark and give your eyes twenty minutes to adjust.",
            Out, 180, CostLevel.Free, [DateNight, Weekend, Vacation], ["outdoors", "learning"], ["couple", "family", "friends"]),
        new("karaoke-night", "Karaoke night", "Book a room and sing badly together.",
            "Private rooms are best for groups; make a shared playlist in advance.",
            Out, 150, CostLevel.Medium, [Tonight, Weekend], ["music", "nightlife", "social"], ["friends"]),
        new("creative-night-in", "Creative night in", "Painting, a pottery kit, a jigsaw or journaling, with music on.",
            "Pick one hands-on thing, set up a table and see where the evening goes.",
            Home, 120, CostLevel.Low, [StayIn], ["creative"], ["solo", "couple", "family"]),
        new("video-game-night", "Video game night", "Co-op or party games on the couch.",
            "Choose something everyone can play together, set snacks out and take turns picking.",
            Home, 180, CostLevel.Free, [StayIn, Tonight], ["games"], ["solo", "friends", "family"]),
        new("learn-something-online", "Learn something new online", "A free course, a documentary or a language lesson.",
            "Pick one topic you're curious about and give it a focused hour.",
            Home, 60, CostLevel.Free, [StayIn, Tonight], ["learning"], ["solo"]),
        new("coffee-and-a-bookshop", "Coffee and a bookshop", "Browse the shelves, then read over a coffee.",
            "Give yourself a small budget and pick one book you'd never normally choose.",
            Out, 90, CostLevel.Low, [Tonight, Weekend], ["learning", "food"], ["solo", "couple"]),
        new("host-a-potluck", "Host a potluck", "Everyone brings one dish; you bring the space and a playlist.",
            "Share a sign-up list so you don't end up with five desserts.",
            Home, 180, CostLevel.Low, [Weekend, StayIn], ["food", "social"], ["friends", "family"]),
        new("family-fun-day", "Family fun day", "A zoo, aquarium, science centre or amusement park.",
            "Check opening times on the venue's own site, go early and plan the snack stops.",
            Out, 360, CostLevel.Medium, [Weekend, Vacation], ["active", "learning", "outdoors"], ["family"]),
        new("beach-getaway", "Beach getaway", "A few days by the sea: swim, read, eat well and slow down.",
            "Usually two to four days. Compare travel time door to door, not just the journey itself.",
            Out, null, CostLevel.High, [Vacation], ["travel", "outdoors", "wellness"], ["couple", "family", "friends"]),
        new("mountain-escape", "Mountain escape", "Cool air, viewpoints and walks for a long weekend.",
            "Usually two to four days. Plan for winding roads and changeable weather.",
            Out, null, CostLevel.High, [Vacation, Weekend], ["travel", "outdoors", "active"], ["couple", "friends", "family"]),
        new("city-break", "City break", "Neighbourhoods, museums and street food in a city you haven't explored.",
            "Usually two to four days. Base yourself centrally and leave one afternoon unplanned.",
            Out, null, CostLevel.High, [Vacation], ["travel", "culture", "food"], ["couple", "friends", "solo"]),
        new("road-trip", "Road trip with scenic stops", "Make the drive part of the holiday.",
            "Usually two or more days. Plan a few stops, but leave room for detours.",
            Out, null, CostLevel.Medium, [Vacation, Weekend], ["travel", "outdoors"], ["friends", "family", "couple"]),
        new("heritage-trip", "Heritage and history trip", "Old forts, temples, missions or historic districts.",
            "Usually two or three days. A local guide or audio tour makes the history come alive.",
            Out, null, CostLevel.Medium, [Vacation, Weekend], ["travel", "culture", "learning"], ["family", "couple", "solo"]),
        new("wellness-retreat", "Wellness retreat", "A few days of rest, movement and good food.",
            "Usually three or more days. Read exactly what is included before booking.",
            Out, null, CostLevel.High, [Vacation], ["wellness", "travel"], ["solo", "couple"]),
    ];

    /// <summary>
    /// What to look for nearby (via the places provider) to do an idea. Ideas done at home, or far away, have none.
    /// Phrases are plain search terms, never venue names.
    /// </summary>
    private static readonly Dictionary<string, string> PlaceSearches = new()
    {
        ["dinner-and-a-movie"] = "restaurants",
        ["new-release-in-theatres"] = "movie theater",
        ["dessert-and-a-walk"] = "dessert shop",
        ["street-food-snack-run"] = "street food",
        ["tea-and-evening-snacks"] = "tea and snacks cafe",
        ["activity-then-food"] = "bowling alley",
        ["sunset-picnic"] = "park",
        ["live-music-night"] = "live music venue",
        ["stand-up-comedy"] = "comedy club",
        ["morning-hike"] = "hiking trail",
        ["market-and-brunch"] = "farmers market",
        ["museum-afternoon"] = "museum",
        ["scenic-bike-ride"] = "bicycle rental",
        ["drop-in-class"] = "yoga studio",
        ["cooking-class"] = "cooking class",
        ["dinner-with-a-view"] = "rooftop restaurant",
        ["stargazing"] = "observatory",
        ["karaoke-night"] = "karaoke",
        ["coffee-and-a-bookshop"] = "bookstore cafe",
        ["family-fun-day"] = "amusement park",
    };

    /// <summary>Combination ideas: steps in order, each searched near the next (e.g. a restaurant near the cinema).</summary>
    private static readonly Dictionary<string, IdeaStep[]> Steps = new()
    {
        ["dinner-and-a-movie"] = [new("Dinner", "restaurant", 60), new("Movie", "movie theater", 150)],
        ["activity-then-food"] = [new("Bowling", "bowling alley", 60), new("Food", "restaurant", 60)],
        ["dessert-and-a-walk"] = [new("Dessert", "dessert shop", 30), new("Walk", "park", 45)],
        ["market-and-brunch"] = [new("Market", "farmers market", 60), new("Brunch", "brunch restaurant", 60)],
    };

    /// <summary>Complete experiences with their tags, for the in-memory source.</summary>
    public static IReadOnlyList<Experience> Experiences() => [.. Rows.Select((row, i) => Build(row, i, withTags: true))];

    /// <summary>Experiences without tags, for <c>HasData</c> (EF seeds relationships through the tag rows).</summary>
    public static IEnumerable<Experience> ExperienceRows() => Rows.Select((row, i) => Build(row, i, withTags: false));

    public static IEnumerable<ExperienceTag> TagRows() => Experiences().SelectMany(e => e.Tags);

    /// <summary>A stable id derived from the slug, so ids never change between builds or databases.</summary>
    public static Guid IdFor(string slug)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("quest-experience:" + slug));
        return new Guid(hash.AsSpan(0, 16));
    }

    private static Experience Build(Row row, int index, bool withTags)
    {
        var experience = new Experience(IdFor(row.Slug), row.Slug, ExperienceType.Idea, row.Title, row.Summary, row.Description,
            row.Setting, row.Minutes, row.Cost, (index + 1) * 10, Provider, SeedTime);
        experience.SetPlaceSearch(PlaceSearches.GetValueOrDefault(row.Slug));
        experience.SetSteps(Steps.GetValueOrDefault(row.Slug));
        if (withTags)
        {
            foreach (var code in row.Occasions)
            {
                experience.AddTag(TagVocabularies.Occasion, code);
            }

            foreach (var code in row.Categories)
            {
                experience.AddTag(TagVocabularies.Category, code);
            }

            foreach (var code in row.GoodFor)
            {
                experience.AddTag(TagVocabularies.GoodFor, code);
            }
        }

        return experience;
    }
}
