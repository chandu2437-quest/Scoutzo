namespace Scoutzo.Modules.Context.Contracts;

/// <summary>
/// The season around a viewer: upcoming public holidays for their country and state, the long weekends they make, and the
/// seasonal campaign (if any) whose window includes today in the viewer's time zone. Dates come only from a holiday
/// calendar with a named source, never guessed.
/// </summary>
public interface ISeasonalContext
{
    Task<SeasonContext> GetSeasonAsync(SeasonQuery query, CancellationToken cancellationToken);
}

/// <param name="Country">ISO 3166-1 alpha-2.</param>
/// <param name="Region">State code without the country (e.g. TX, TG), or null.</param>
/// <param name="TimeZone">IANA zone that decides "today"; null uses the country's main zone.</param>
public sealed record SeasonQuery(string Country, string? Region, string? TimeZone);

/// <param name="Regions">State codes the holiday applies to; empty means nationwide.</param>
/// <param name="Source">Where the date comes from, shown to the viewer (e.g. "Nager.Date").</param>
public sealed record HolidayInfo(DateOnly Date, string Name, string Country, IReadOnlyList<string> Regions, string Source);

/// <summary>Days off in a row around a holiday. <paramref name="BridgeDays"/>: working days you'd take off to get them.</summary>
public sealed record LongWeekendInfo(DateOnly From, DateOnly To, int Days, int BridgeDays);

/// <param name="StartsOn">First day the campaign shows (CampaignDaysBefore before the holiday).</param>
/// <param name="EndsOn">Last day it shows: the end of the holiday's long weekend, or the holiday itself.</param>
/// <param name="Occasions">Occasion codes worth promoting (vacation for a long weekend; weekend/tonight otherwise).</param>
public sealed record SeasonalCampaignInfo(string Key, string Title, string Subtitle, HolidayInfo Holiday, LongWeekendInfo? LongWeekend,
    DateOnly StartsOn, DateOnly EndsOn, IReadOnlyList<string> Occasions);

/// <param name="Today">Today in the viewer's zone.</param>
/// <param name="Notes">What's missing (e.g. no verified regional calendar for the country), for the small print.</param>
public sealed record SeasonContext(DateOnly Today, string TimeZone, SeasonalCampaignInfo? Campaign, IReadOnlyList<HolidayInfo> Upcoming,
    IReadOnlyList<LongWeekendInfo> LongWeekends, IReadOnlyList<string> Notes);
