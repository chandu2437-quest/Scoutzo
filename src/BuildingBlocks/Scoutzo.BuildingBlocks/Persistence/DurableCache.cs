using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Scoutzo.BuildingBlocks.Persistence;

/// <summary>
/// A cache for public, slowly changing answers that outlives the process (Dec 2026: the API scales to zero and was
/// started dozens of times a day; each start re-read the same rows and kept the serverless database awake around the
/// clock). Memory first, then one small JSON blob per key (<c>DurableCache:BlobPrefixUri</c>, read and written with the
/// apps' managed identity), then the real source. Never for personal data: keys and values are shared by everyone.
/// Without the setting (local, tests) nothing is cached and the source is asked every time.
/// </summary>
public interface IDurableCache
{
    bool Enabled { get; }

    /// <summary>The cached value for <paramref name="key"/>, or <paramref name="create"/>'s, kept for <paramref name="validFor"/>.</summary>
    Task<T> GetOrCreateAsync<T>(string key, TimeSpan validFor, Func<CancellationToken, Task<T>> create, CancellationToken cancellationToken);

    /// <summary>The stored value, or default when there is none, it has expired or it couldn't be read.</summary>
    Task<T?> ReadAsync<T>(string key, CancellationToken cancellationToken);

    /// <summary>Stores a value. Best effort: a failure is logged, never thrown.</summary>
    Task WriteAsync<T>(string key, T value, TimeSpan validFor, CancellationToken cancellationToken);
}

/// <summary>Where the durable copies live. Blob storage when deployed; an in-memory one in tests.</summary>
public interface IDurableCacheStore
{
    Task<BinaryData?> ReadAsync(string name, CancellationToken cancellationToken);

    Task WriteAsync(string name, BinaryData content, CancellationToken cancellationToken);
}

public sealed class DurableCache(IMemoryCache memory, TimeProvider time, ILogger<DurableCache> logger, IDurableCacheStore? store = null) : IDurableCache
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record Envelope<T>(DateTimeOffset Expires, T Value);

    public bool Enabled => store is not null;

    public async Task<T> GetOrCreateAsync<T>(string key, TimeSpan validFor, Func<CancellationToken, Task<T>> create, CancellationToken cancellationToken)
    {
        if (store is null)
        {
            return await create(cancellationToken);
        }

        if (memory.TryGetValue(MemoryKey(key), out Envelope<T>? held) && held is not null)
        {
            return held.Value;
        }

        var stored = await ReadEnvelopeAsync<T>(key, cancellationToken);
        if (stored is not null)
        {
            return stored.Value;
        }

        var value = await create(cancellationToken);
        await WriteAsync(key, value, validFor, cancellationToken);
        return value;
    }

    public async Task<T?> ReadAsync<T>(string key, CancellationToken cancellationToken)
    {
        if (store is null)
        {
            return default;
        }

        if (memory.TryGetValue(MemoryKey(key), out Envelope<T>? held) && held is not null)
        {
            return held.Value;
        }

        var stored = await ReadEnvelopeAsync<T>(key, cancellationToken);
        return stored is null ? default : stored.Value;
    }

    public async Task WriteAsync<T>(string key, T value, TimeSpan validFor, CancellationToken cancellationToken)
    {
        if (store is null)
        {
            return;
        }

        var envelope = new Envelope<T>(time.GetUtcNow() + validFor, value);
        memory.Set(MemoryKey(key), envelope, envelope.Expires);
        try
        {
            await store.WriteAsync(BlobName(key), BinaryData.FromObjectAsJson(envelope, Json), cancellationToken);
        }
        catch (Exception ex) when (ex is RequestFailedException or AuthenticationFailedException or IOException)
        {
            logger.LogWarning(ex, "Couldn't store the durable cache entry {Name}", BlobName(key));
        }
    }

    private async Task<Envelope<T>?> ReadEnvelopeAsync<T>(string key, CancellationToken cancellationToken)
    {
        try
        {
            var content = await store!.ReadAsync(BlobName(key), cancellationToken);
            var envelope = content?.ToObjectFromJson<Envelope<T>>(Json);
            if (envelope is null || envelope.Expires <= time.GetUtcNow())
            {
                return null;
            }

            memory.Set(MemoryKey(key), envelope, envelope.Expires);
            return envelope;
        }
        catch (Exception ex) when (ex is RequestFailedException or AuthenticationFailedException or JsonException or IOException)
        {
            logger.LogWarning(ex, "Couldn't read the durable cache entry {Name}; asking the source", BlobName(key));
            return null;
        }
    }

    private static string MemoryKey(string key) => "durable:" + key;

    /// <summary>A safe, readable blob name: the key's letters and digits, plus a short hash so different keys never collide.</summary>
    public static string BlobName(string key)
    {
        var readable = new string([.. key.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-')]);
        readable = readable.Length > 80 ? readable[..80] : readable;
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..12];
        return $"{readable.Trim('-')}-{hash}.json";
    }
}

/// <summary>One JSON blob per entry under a prefix such as <c>https://account.blob.core.windows.net/worker/cache</c>.</summary>
internal sealed class BlobDurableCacheStore(Uri prefix) : IDurableCacheStore
{
    private readonly DefaultAzureCredential _credential = new();

    public async Task<BinaryData?> ReadAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            return (await Blob(name).DownloadContentAsync(cancellationToken)).Value.Content;
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }

    public async Task WriteAsync(string name, BinaryData content, CancellationToken cancellationToken) =>
        await Blob(name).UploadAsync(content, overwrite: true, cancellationToken);

    private BlobClient Blob(string name) => new(new Uri($"{prefix.AbsoluteUri.TrimEnd('/')}/{name}"), _credential);
}

public static class DurableCacheExtensions
{
    /// <summary>
    /// As <see cref="IDurableCache.GetOrCreateAsync"/>, but "not found" (null) is never kept: an unknown id asks the
    /// source each time, so made-up ids can't fill the store and a title imported later shows at once.
    /// </summary>
    public static async Task<T?> GetOrCreateFoundAsync<T>(this IDurableCache cache, string key, TimeSpan validFor,
        Func<CancellationToken, Task<T?>> create, CancellationToken cancellationToken)
        where T : class
    {
        if (!cache.Enabled)
        {
            return await create(cancellationToken);
        }

        if (await cache.ReadAsync<T>(key, cancellationToken) is { } kept)
        {
            return kept;
        }

        var value = await create(cancellationToken);
        if (value is not null)
        {
            await cache.WriteAsync(key, value, validFor, cancellationToken);
        }

        return value;
    }

    /// <summary>Config key: the blob prefix durable entries are kept under. Unset = no durable cache.</summary>
    public const string BlobPrefixKey = "DurableCache:BlobPrefixUri";

    public static IServiceCollection AddDurableCache(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.TryAddSingleton(TimeProvider.System);
        // Decided at resolve time, so test hosts can override it (or register their own IDurableCacheStore).
        services.TryAddSingleton<IDurableCache>(sp =>
        {
            var store = sp.GetService<IDurableCacheStore>();
            if (store is null && Uri.TryCreate(sp.GetRequiredService<IConfiguration>()[BlobPrefixKey], UriKind.Absolute, out var prefix))
            {
                store = new BlobDurableCacheStore(prefix);
            }

            return new DurableCache(sp.GetRequiredService<IMemoryCache>(), sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ILogger<DurableCache>>(), store);
        });
        return services;
    }
}
