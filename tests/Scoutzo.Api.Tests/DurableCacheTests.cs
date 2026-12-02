using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.SharedKernel;

namespace Scoutzo.Api.Tests;

/// <summary>
/// The durable cache keeps public answers across restarts, so a cold start doesn't wake the database for them.
/// </summary>
public sealed class DurableCacheTests
{
    private sealed record Row(string Title, DateOnly On, int? Votes);

    [Fact]
    public async Task Without_a_store_the_source_is_asked_every_time()
    {
        var cache = Cache(null);
        var loads = 0;
        for (var i = 0; i < 2; i++)
        {
            await cache.GetOrCreateAsync("k", TimeSpan.FromHours(1), _ => Task.FromResult(++loads), default);
        }

        Assert.False(cache.Enabled);
        Assert.Equal(2, loads);
        Assert.Null(await cache.ReadAsync<string>("k", default));
    }

    [Fact]
    public async Task A_new_process_reads_the_stored_copy_instead_of_the_source()
    {
        var store = new MemoryStore();
        var loads = 0;
        Task<PagedResult<Row>> Load(CancellationToken _) =>
            Task.FromResult(new PagedResult<Row>([new Row("Dune", new DateOnly(2026, 12, 1), null)], 1, 24, ++loads));

        var first = await Cache(store).GetOrCreateAsync("list|US", TimeSpan.FromHours(1), Load, default);
        // A second cache with its own memory stands in for the process after a restart.
        var second = await Cache(store).GetOrCreateAsync("list|US", TimeSpan.FromHours(1), Load, default);

        Assert.Equal(1, loads);
        Assert.Equal(first.Items, second.Items);
        Assert.Equal(first.TotalCount, second.TotalCount);
        Assert.Equal(1, store.Writes);
    }

    [Fact]
    public async Task Not_found_is_never_kept_but_a_found_value_is()
    {
        var store = new MemoryStore();
        var loads = 0;
        Row? found = null;
        Task<Row?> Load(CancellationToken _)
        {
            loads++;
            return Task.FromResult(found);
        }

        Assert.Null(await Cache(store).GetOrCreateFoundAsync("title|1", TimeSpan.FromHours(1), Load, default));
        Assert.Null(await Cache(store).GetOrCreateFoundAsync("title|1", TimeSpan.FromHours(1), Load, default));
        Assert.Equal(2, loads);
        Assert.Equal(0, store.Writes);

        found = new Row("Dune", new DateOnly(2026, 12, 1), 7);
        Assert.Equal(found, await Cache(store).GetOrCreateFoundAsync("title|1", TimeSpan.FromHours(1), Load, default));
        Assert.Equal(found, await Cache(store).GetOrCreateFoundAsync("title|1", TimeSpan.FromHours(1), Load, default));
        Assert.Equal(3, loads);
        Assert.Equal(1, store.Writes);
    }

    [Fact]
    public async Task An_expired_copy_is_replaced_from_the_source()
    {
        var store = new MemoryStore();
        var time = new MovableTime(new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero));
        var loads = 0;
        await Cache(store, time).GetOrCreateAsync("k", TimeSpan.FromHours(1), _ => Task.FromResult(++loads), default);
        time.Now += TimeSpan.FromHours(2);

        var value = await Cache(store, time).GetOrCreateAsync("k", TimeSpan.FromHours(1), _ => Task.FromResult(++loads), default);

        Assert.Equal(2, value);
    }

    [Fact]
    public async Task A_store_that_fails_falls_back_to_the_source()
    {
        var cache = Cache(new MemoryStore { Broken = true });

        var value = await cache.GetOrCreateAsync("k", TimeSpan.FromHours(1), _ => Task.FromResult("fresh"), default);

        Assert.Equal("fresh", value);
    }

    [Fact]
    public void Blob_names_are_safe_and_differ_for_different_keys()
    {
        var a = DurableCache.BlobName("catalog-items|CatalogItemQuery { Q = , Kind = movie }");
        var b = DurableCache.BlobName("catalog-items|CatalogItemQuery { Q = , Kind = series }");

        Assert.NotEqual(a, b);
        Assert.Matches("^[a-z0-9-]+\\.json$", a);
        Assert.True(a.Length <= 100);
    }

    private static DurableCache Cache(IDurableCacheStore? store, TimeProvider? time = null) =>
        new(new MemoryCache(new MemoryCacheOptions()), time ?? TimeProvider.System, NullLogger<DurableCache>.Instance, store);

    private sealed class MovableTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class MemoryStore : IDurableCacheStore
    {
        private readonly Dictionary<string, BinaryData> _blobs = [];

        public bool Broken { get; init; }

        public int Writes { get; private set; }

        public Task<BinaryData?> ReadAsync(string name, CancellationToken cancellationToken) =>
            Broken ? throw new IOException("storage is down") : Task.FromResult(_blobs.GetValueOrDefault(name));

        public Task WriteAsync(string name, BinaryData content, CancellationToken cancellationToken)
        {
            if (Broken)
            {
                throw new IOException("storage is down");
            }

            Writes++;
            _blobs[name] = content;
            return Task.CompletedTask;
        }
    }
}
