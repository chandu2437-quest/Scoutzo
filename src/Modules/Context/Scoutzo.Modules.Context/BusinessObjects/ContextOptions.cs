using System.ComponentModel.DataAnnotations;

namespace Scoutzo.Modules.Context.BusinessObjects;

/// <summary>Configuration section <c>Context</c>.</summary>
internal sealed class ContextOptions
{
    public const string Section = "Context";

    /// <summary>A holiday's campaign starts showing this many days before it (spec V3 §2: e.g. 14).</summary>
    [Range(0, 60)]
    public int CampaignDaysBefore { get; set; } = 14;

    /// <summary>How far ahead upcoming holidays are listed.</summary>
    [Range(7, 366)]
    public int HorizonDays { get; set; } = 60;

    /// <summary>Weekend days per country (the workweek is configurable); countries not listed use Saturday and Sunday.</summary>
    public Dictionary<string, DayOfWeek[]> Weekends { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Verified holidays the feed doesn't have (India's regional festivals, from the state's or the central government's
    /// published list), each with its source. Maintained by hand; nothing here is guessed.
    /// </summary>
    public List<ConfiguredHoliday> Holidays { get; set; } = [];
}

internal sealed class ConfiguredHoliday
{
    [Required]
    public string Date { get; set; } = "";

    [Required]
    public string Name { get; set; } = "";

    [Required, RegularExpression("^[A-Z]{2}$")]
    public string Country { get; set; } = "";

    public string[] Regions { get; set; } = [];

    /// <summary>The published list this date comes from, e.g. "Telangana G.O. Rt. No. … (2026)".</summary>
    [Required]
    public string Source { get; set; } = "";
}
