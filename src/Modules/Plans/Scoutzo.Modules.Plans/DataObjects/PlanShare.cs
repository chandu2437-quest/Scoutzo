namespace Scoutzo.Modules.Plans.DataObjects;

/// <summary>
/// A read-only share link for a plan. Only a SHA-256 hash of the link's token is stored, so the database can't reveal
/// working links. A link stops working when revoked or expired.
/// </summary>
internal sealed class PlanShare
{
    public Guid Id { get; set; }

    public Guid PlanId { get; set; }

    /// <summary>SHA-256 of the token's ASCII text.</summary>
    public byte[] TokenHash { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When the link stops working; null = no expiry.</summary>
    public DateTimeOffset? ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    /// <summary>The owner chose to show estimated costs and the budget to friends.</summary>
    public bool ShowCosts { get; set; }
}
