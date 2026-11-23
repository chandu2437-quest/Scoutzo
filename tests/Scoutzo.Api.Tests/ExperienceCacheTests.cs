using Scoutzo.Modules.Experiences.BusinessObjects;
using Scoutzo.Modules.Experiences.DataObjects;
using Scoutzo.Modules.Experiences.Repositories;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace Scoutzo.Api.Tests;

/// <summary>
/// The published ideas are read from the database once per 10 minutes, not on every request (Nov 2026: steady traffic kept
/// the serverless database awake and used up its free allowance), and filters give the same answers in memory as in SQL.
/// </summary>
public class ExperienceCacheTests
{
    [Fact]
    public async Task Ideas_are_loaded_once_and_then_answered_from_memory_with_the_same_filters()
    {
        var database = new CountingSource();
        var cache = new MemoryCache(new MemoryCacheOptions());
        var config = new ConfigurationBuilder().Build();
        ExperiencesRepository Repository() => new(new CachedExperienceSource(database, cache, config));

        // Codes and countries in any case match, as they do in SQL Server.
        var dateNight = await Repository().TopAsync(Query(occasion: "Date-Night", country: "us"), anyOccasion: false, 50, default);
        var all = await Repository().TopAsync(Query(), anyOccasion: true, 500, default);
        var (total, _) = await Repository().SearchAsync(Query(occasion: "weekend"), anyOccasion: false, 0, 5, default);

        Assert.Equal(1, database.Loads);
        Assert.NotEmpty(dateNight);
        Assert.Equal(SeedCount(), all.Count);
        Assert.True(total > 0);
    }

    [Fact]
    public async Task Zero_minutes_turns_the_cache_off()
    {
        var database = new CountingSource();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Experiences:CacheMinutes"] = "0" }).Build();
        var source = new CachedExperienceSource(database, new MemoryCache(new MemoryCacheOptions()), config);

        await new ExperiencesRepository(source).TopAsync(Query(), anyOccasion: true, 10, default);
        await new ExperiencesRepository(source).TopAsync(Query(), anyOccasion: true, 10, default);

        Assert.Equal(2, database.Loads);
    }

    private static ExperienceQuery Query(string? occasion = null, string? country = null) =>
        new(occasion, null, null, null, country, null, 1, 50);

    private static int SeedCount() => ExperienceSeedData.Experiences().Count(e => e.IsPublished);

    /// <summary>Stands in for SQL Server: the seed ideas, counting how often they're read.</summary>
    private sealed class CountingSource : IExperienceSource
    {
        public int Loads { get; private set; }

        public IQueryable<Experience> Published()
        {
            Loads++;
            return ExperienceSeedData.Experiences().Where(e => e.IsPublished).AsQueryable();
        }
    }
}
