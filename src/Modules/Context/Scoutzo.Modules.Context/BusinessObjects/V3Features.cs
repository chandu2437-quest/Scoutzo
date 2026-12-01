namespace Scoutzo.Modules.Context.BusinessObjects;

/// <summary>Feature flags for the V3 screens (spec V3 §13: new work behind flags), set in config/appsettings*.json.</summary>
internal static class V3Features
{
    /// <summary>Occasion pages open straight onto results (no idea grid in between); Movie Night links films, cinemas and food.</summary>
    public const string Workspaces = "V3.Workspaces";

    /// <summary>Home leads with the season: holidays, long weekends and category shortcuts.</summary>
    public const string SeasonalHome = "V3.SeasonalHome";

    /// <summary>Trip discovery: from/to, budget slider, destinations.</summary>
    public const string Trips = "V3.Trips";
}
