using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.ExternalServices.LiveData;

namespace Scoutzo.Modules.Ingestion.Managers;

/// <summary>
/// Answers <see cref="IShowtimeProvider"/> with whichever showtimes adapter the registry allows for the country (licence,
/// credentials, feature flag, priority). Null when none does, so callers show their fallback instead of anything invented.
/// </summary>
internal sealed class ShowtimesManager(LiveDataRegistry registry, TimeProvider time) : IShowtimeProvider
{
    public async Task<ShowtimeResult?> SearchAsync(ShowtimeQuery query, CancellationToken cancellationToken) =>
        await registry.ResolveAsync(query.Country, LiveDataCapability.Showtimes) is IShowtimeSource source
            ? await source.SearchAsync(query, cancellationToken)
            : null;

    public async Task<NowShowingResult?> NowShowingAsync(string country, double latitude, double longitude, CancellationToken cancellationToken) =>
        await registry.ResolveAsync(country, LiveDataCapability.Showtimes) is IShowtimeSource source
            ? await source.NowShowingAsync(country, latitude, longitude, cancellationToken)
            : null;

    public async Task<BookingLinkResult?> GetBookingLinkAsync(BookingLinkQuery query, CancellationToken cancellationToken)
    {
        if (await registry.ResolveAsync(query.Country, LiveDataCapability.BookingLinks) is not IShowtimeSource source)
        {
            return null;
        }

        var url = await source.GetBookingUrlAsync(query, cancellationToken);
        return new BookingLinkResult(url, source.Name, time.GetUtcNow());
    }
}
