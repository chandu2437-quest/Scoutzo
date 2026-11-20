namespace BingeRadar.BuildingBlocks.Http;

/// <summary>
/// Parses enum query values case-insensitively (<c>?sort=rating</c>). Minimal-API enum binding is case-sensitive
/// and fails with an exception, so endpoints take enums as strings and validate them with this helper.
/// </summary>
public static class QueryValues
{
    /// <summary>
    /// Returns the parsed value, <paramref name="defaultValue"/> when <paramref name="value"/> is empty,
    /// or null after adding an error to <paramref name="errors"/> when it is not a defined member.
    /// </summary>
    public static TEnum? ParseEnum<TEnum>(string? value, string name, IDictionary<string, string[]> errors, TEnum? defaultValue = null)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        if (!value.Any(char.IsDigit) && Enum.TryParse<TEnum>(value.Trim(), ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        var allowed = string.Join(", ", Enum.GetNames<TEnum>().Select(n => char.ToLowerInvariant(n[0]) + n[1..]));
        errors[name] = [$"{name} must be one of: {allowed}."];
        return null;
    }
}
