namespace Scoutzo.Modules.Plans.DataObjects;

/// <summary>
/// One invited guest (spec v4 §24): the organizer's label for them, their personal link (hash only) and their answer.
/// Without a link (<see cref="TokenHash"/> null) nobody can answer for them yet.
/// </summary>
internal sealed class PlanInvitation
{
    public Guid Id { get; set; }

    public Guid PlanId { get; set; }

    /// <summary>The organizer's name for the guest (matches the plan's guest list).</summary>
    public string Name { get; set; } = "";

    /// <summary>SHA-256 of the personal link's token; null until a link is made or after it's revoked.</summary>
    public byte[]? TokenHash { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>pending | going | maybe | declined.</summary>
    public string Status { get; set; } = "pending";

    /// <summary>The name the guest gave when answering.</summary>
    public string? ResponseName { get; set; }

    public int ExtrasRequested { get; set; }

    public int ExtrasApproved { get; set; }

    /// <summary>A private note for the organizer (e.g. dietary needs).</summary>
    public string? Note { get; set; }

    public DateTimeOffset? RespondedAt { get; set; }
}
