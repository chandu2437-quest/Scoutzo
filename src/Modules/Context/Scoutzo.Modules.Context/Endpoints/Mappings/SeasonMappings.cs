using Scoutzo.Modules.Context.Contracts;
using Scoutzo.Modules.Context.Endpoints.Dtos;

namespace Scoutzo.Modules.Context.Endpoints.Mappings;

internal static class SeasonMappings
{
    public static HolidayDto ToDto(this HolidayInfo h) => new(h.Date, h.Name, h.Regions, h.Source);

    public static LongWeekendDto ToDto(this LongWeekendInfo w) => new(w.From, w.To, w.Days, w.BridgeDays);

    public static SeasonalCampaignDto ToDto(this SeasonalCampaignInfo c) =>
        new(c.Key, c.Title, c.Subtitle, c.Holiday.ToDto(), c.LongWeekend?.ToDto(), c.StartsOn, c.EndsOn, c.Occasions);

    public static SeasonResponseDto ToDto(this SeasonContext s) =>
        new(s.Today, s.TimeZone, s.Campaign?.ToDto(), [.. s.Upcoming.Select(ToDto)], [.. s.LongWeekends.Select(ToDto)], s.Notes);
}
