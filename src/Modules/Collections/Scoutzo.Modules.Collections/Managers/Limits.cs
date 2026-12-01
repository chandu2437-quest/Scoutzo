using System.ComponentModel.DataAnnotations;
using Scoutzo.Modules.Collections.BusinessObjects;

namespace Scoutzo.Modules.Collections.Managers;

/// <summary>
/// Per-user limits, bound from config section <c>Collections:Limits</c>. Today everyone gets the free limits;
/// a paid tier can later raise them per user without changing callers.
/// </summary>
public sealed class Limits
{
    public const string Section = "Collections:Limits";

    public const int MaxNameLength = CollectionRecord.MaxNameLength;

    [Range(1, 1_000)]
    public int MaxCollections { get; set; } = 20;

    [Range(1, 100_000)]
    public int MaxItemsPerCollection { get; set; } = 500;
}
