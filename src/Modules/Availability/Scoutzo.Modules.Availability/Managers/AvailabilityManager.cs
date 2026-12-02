using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Availability.BusinessObjects;
using Scoutzo.Modules.Availability.Contracts;
using Scoutzo.Modules.Availability.Repositories;
using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.SharedKernel;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Availability.Managers;

/// <summary>
/// Where a title can be watched in a country, from a licensed feed (TMDB's watch providers, powered by JustWatch). Never
/// inferred. With a database, each title is re-checked at most once a day and its history kept: when an offer was first
/// observed (offers already there at our first check have no known start), last verified, and removed.
/// </summary>
internal sealed class AvailabilityManager(
    IAvailabilityRepository store,
    IWatchProviderFeed feed,
    ICatalogQueries catalog,
    IMarkets markets,
    TimeProvider time,
    IDurableCache durable,
    ILogger<AvailabilityManager> logger) : IWatchOptions
{
    /// <summary>How long a check stays fresh before the feed is asked again.</summary>
    public static readonly TimeSpan RefreshAfter = TimeSpan.FromHours(24);

    /// <summary>How long a title's answer is served from the durable cache.</summary>
    public static readonly TimeSpan AnswerValidFor = TimeSpan.FromHours(6);

    /// <summary>How long "no answer yet" for a known title is kept before asking again.</summary>
    public static readonly TimeSpan NoAnswerValidFor = TimeSpan.FromHours(1);

    private const string Source = "tmdb-justwatch";

    /// <returns>
    /// The title's offers in <paramref name="country"/> (possibly none), or null when the title is unknown or no availability
    /// source covers it yet (the UI says "not connected" rather than guessing).
    /// </returns>
    /// <remarks>
    /// Where a durable cache is configured a title's answer is kept <see cref="AnswerValidFor"/>, so opening a title
    /// page doesn't wake the database each time; the daily re-check then happens on the first request after that.
    /// </remarks>
    public async Task<ItemAvailability?> GetItemAvailabilityAsync(Guid itemId, string country, CancellationToken cancellationToken)
    {
        if (!durable.Enabled)
        {
            return (await LoadItemAvailabilityAsync(itemId, country, cancellationToken)).Answer;
        }

        var key = $"availability-item|{itemId:N}|{country}";
        if (await durable.ReadAsync<Kept>(key, cancellationToken) is { } kept)
        {
            return kept.Answer;
        }

        // An unknown title is never kept (made-up ids can't fill the store). A known title with no answer yet (no
        // source covers it, or the feed didn't answer) is kept for a shorter time, then asked again.
        var (known, answer) = await LoadItemAvailabilityAsync(itemId, country, cancellationToken);
        if (known)
        {
            await durable.WriteAsync(key, new Kept(answer), answer is null ? NoAnswerValidFor : AnswerValidFor, cancellationToken);
        }

        return answer;
    }

    private sealed record Kept(ItemAvailability? Answer);

    private async Task<(bool Known, ItemAvailability? Answer)> LoadItemAvailabilityAsync(Guid itemId, string country, CancellationToken cancellationToken)
    {
        if ((await catalog.GetSummariesAsync([itemId], cancellationToken)).Count == 0)
        {
            return (false, null);
        }

        if (!store.IsPersistent)
        {
            // No database: show the feed live (no history, so no "since" dates).
            var live = await FetchAsync(itemId, cancellationToken);
            return (true, live is null
                ? null
                : new ItemAvailability(itemId, country, [.. live.Where(o => o.Country == country).OrderBy(o => o.DisplayPriority)
                    .Select(o => ToOffer(new OfferRecord(itemId, o.Country, o.ProviderId, o.ProviderName, o.LogoPath, o.AccessType, o.Link,
                        o.DisplayPriority, Source, true, time.GetUtcNow(), time.GetUtcNow())))]));
        }

        var lastCheck = await store.GetLastCheckAsync(itemId, Source, cancellationToken);
        var now = time.GetUtcNow();
        if (lastCheck is null || now - lastCheck.Value > RefreshAfter)
        {
            if (await FetchAsync(itemId, cancellationToken) is { } current)
            {
                await store.SaveCheckAsync(itemId, Source, current, now, cancellationToken);
                lastCheck = now;
            }
        }

        if (lastCheck is null)
        {
            return (true, null);
        }

        var offers = await store.GetCurrentAsync(itemId, country, cancellationToken);
        return (true, new ItemAvailability(itemId, country, [.. offers.Select(ToOffer)]));
    }

    public async Task<IReadOnlyList<WatchOption>> GetWatchOptionsAsync(IReadOnlyCollection<Guid> itemIds, string country, CancellationToken cancellationToken)
    {
        // One title at a time: the repository's context isn't shared across threads, and checks are cached for a day.
        var options = new List<WatchOption>();
        foreach (var id in itemIds.Distinct().Take(MaxWatchOptionTitles))
        {
            if (await GetItemAvailabilityAsync(id, country, cancellationToken) is { } availability)
            {
                options.AddRange(availability.Offers.Select(o =>
                    new WatchOption(id, o.ProviderId, o.ProviderName, o.LogoPath, o.AccessType, o.DeepLink, o.LastVerifiedAt)));
            }
        }

        return options;
    }

    /// <summary>At most this many titles per call (each may need one feed request when its daily check is due).</summary>
    public const int MaxWatchOptionTitles = 20;

    public Task<IReadOnlyList<ProviderItem>> GetProvidersAsync(string country, CancellationToken cancellationToken) =>
        store.GetProvidersAsync(country, cancellationToken);

    /// <summary>
    /// Titles that arrived on a service (first observed after we started tracking them), newest first. Departures are not
    /// announced by the feed, so "leaving" is always empty rather than guessed.
    /// </summary>
    public async Task<PagedResult<AvailabilityChange>> GetChangesAsync(AvailabilityChangeQuery query, CancellationToken cancellationToken)
    {
        if (query.Type == AvailabilityChangeType.Leaving)
        {
            return new PagedResult<AvailabilityChange>([], query.Page, query.PageSize, 0);
        }

        var since = query.Since is { } s ? new DateTimeOffset(s.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : time.GetUtcNow().AddDays(-30);
        var added = await store.GetAddedAsync(query.Country, since, query.Page, query.PageSize, cancellationToken);
        var titles = (await catalog.GetSummariesAsync([.. added.Items.Select(o => o.ItemId).Distinct()], cancellationToken)).ToDictionary(t => t.Id, t => t.Title);
        return new PagedResult<AvailabilityChange>(
            [.. added.Items.Where(o => titles.ContainsKey(o.ItemId)).Select(o => new AvailabilityChange(
                o.ItemId, titles[o.ItemId], o.ProviderId, o.ProviderName, AvailabilityChangeType.Added,
                DateOnly.FromDateTime(o.FirstObservedAt.UtcDateTime), ChangeDateKind.FirstObserved, o.FirstObservedAt))],
            added.Page, added.PageSize, added.TotalCount);
    }

    /// <summary>The feed's offers for our markets, or null when the feed isn't configured, doesn't know the title, or fails.</summary>
    private async Task<IReadOnlyList<FeedOffer>?> FetchAsync(Guid itemId, CancellationToken cancellationToken)
    {
        try
        {
            if (await catalog.GetExternalIdAsync(itemId, "tmdb", cancellationToken) is not { } tmdbId
                || await feed.GetAsync(tmdbId, cancellationToken) is not { } listing)
            {
                return null;
            }

            return [.. listing.Countries
                .Where(c => markets.Find(c.Country) is not null)
                .SelectMany(c => c.Offers.Select(o => new FeedOffer(c.Country, o.ProviderId, o.ProviderName, o.LogoPath, ToAccessType(o.Kind), c.Link, o.DisplayPriority)))];
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // A feed outage keeps what we last stored; it never wipes availability.
            logger.LogWarning(ex, "Watch-provider feed failed for an item.");
            return null;
        }
    }

    private static AccessType ToAccessType(WatchOfferKind kind) => kind switch
    {
        WatchOfferKind.Subscription => AccessType.Subscription,
        WatchOfferKind.Free => AccessType.Free,
        WatchOfferKind.Ads => AccessType.Ads,
        WatchOfferKind.Rent => AccessType.Rent,
        _ => AccessType.Buy,
    };

    private static Offer ToOffer(OfferRecord o) => new(
        o.ProviderId,
        o.ProviderName,
        o.AccessType,
        Price: null,
        Currency: null,
        Quality: null,
        DeepLink: o.Link ?? "https://www.themoviedb.org/",
        AvailableFrom: o.SeenAtFirstCheck ? null : DateOnly.FromDateTime(o.FirstObservedAt.UtcDateTime),
        AvailableFromKind: AvailableFromKind.FirstObserved,
        LeavingOn: null,
        LeavingKind: null,
        Source: o.Source,
        LastVerifiedAt: o.LastVerifiedAt,
        LogoPath: o.LogoPath);
}
