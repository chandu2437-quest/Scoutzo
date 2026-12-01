namespace Scoutzo.Modules.Context.Endpoints.Dtos;

public sealed record HolidayDto(DateOnly Date, string Name, IReadOnlyList<string> Regions, string Source);

public sealed record LongWeekendDto(DateOnly From, DateOnly To, int Days, int BridgeDays);

public sealed record SeasonalCampaignDto(string Key, string Title, string Subtitle, HolidayDto Holiday, LongWeekendDto? LongWeekend,
    DateOnly StartsOn, DateOnly EndsOn, IReadOnlyList<string> Occasions);

public sealed record SeasonResponseDto(DateOnly Today, string TimeZone, SeasonalCampaignDto? Campaign, IReadOnlyList<HolidayDto> Upcoming,
    IReadOnlyList<LongWeekendDto> LongWeekends, IReadOnlyList<string> Notes);

public sealed record FeaturesDto(bool Workspaces, bool SeasonalHome, bool Trips);
