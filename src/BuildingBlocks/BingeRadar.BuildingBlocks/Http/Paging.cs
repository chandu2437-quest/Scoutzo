namespace BingeRadar.BuildingBlocks.Http;

/// <summary>Shared paging conventions: <c>page</c> is 1-based, <c>pageSize</c> defaults to 24 and is capped at 100.</summary>
public static class Paging
{
    public const int DefaultPageSize = 24;
    public const int MaxPageSize = 100;

    /// <summary>Adds validation errors for <paramref name="page"/> and <paramref name="pageSize"/> to <paramref name="errors"/>.</summary>
    public static void Validate(int page, int pageSize, IDictionary<string, string[]> errors)
    {
        if (page < 1)
        {
            errors["page"] = ["page must be 1 or greater."];
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            errors["pageSize"] = [$"pageSize must be between 1 and {MaxPageSize}."];
        }
    }
}
