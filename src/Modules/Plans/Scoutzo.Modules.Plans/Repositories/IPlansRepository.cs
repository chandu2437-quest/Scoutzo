using Scoutzo.Modules.Plans.BusinessObjects;

namespace Scoutzo.Modules.Plans.Repositories;

/// <summary>Plans and their items (the <c>plans</c> schema). Every read is scoped to the owner.</summary>
internal interface IPlansRepository
{
    /// <summary>All of the owner's plans with their items.</summary>
    Task<IReadOnlyList<PlanRecord>> ListAsync(Guid ownerId, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid ownerId, CancellationToken cancellationToken);

    /// <returns>The plan with its items, or null when it doesn't exist or belongs to someone else.</returns>
    Task<PlanRecord?> GetAsync(Guid ownerId, Guid id, CancellationToken cancellationToken);

    /// <summary>Stores a new plan (and any items it already has).</summary>
    /// <returns>False when a plan with the same owner and client draft id already exists.</returns>
    Task<bool> AddAsync(PlanRecord plan, CancellationToken cancellationToken);

    /// <summary>A plan by id without an owner check, for links that carry their own permission (invites).</summary>
    Task<PlanRecord?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The owner's plan created from that client draft id, if any.</summary>
    Task<PlanRecord?> FindByClientDraftIdAsync(Guid ownerId, Guid clientDraftId, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the plan and its items back (added, changed and removed items), checking it hasn't changed since it was read.
    /// </summary>
    /// <returns>False when someone else saved the plan meanwhile (nothing is written).</returns>
    Task<bool> SaveAsync(PlanRecord plan, CancellationToken cancellationToken);

    /// <summary>The plan's working share link (not revoked or expired), if any.</summary>
    Task<PlanShareRecord?> GetActiveShareAsync(Guid planId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Revokes the plan's links and adds this one, in one save.</summary>
    Task ReplaceShareAsync(PlanShareRecord share, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Revokes every link of the plan; false when there was none.</summary>
    Task<bool> RevokeSharesAsync(Guid planId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>The plan behind a working link with this token hash, or null (unknown, revoked or expired).</summary>
    Task<(PlanRecord Plan, PlanShareRecord Share)?> GetSharedAsync(byte[] tokenHash, DateTimeOffset now, CancellationToken cancellationToken);

    /// <returns>False when it doesn't exist or belongs to someone else.</returns>
    Task<bool> DeleteAsync(Guid ownerId, Guid id, CancellationToken cancellationToken);
}
