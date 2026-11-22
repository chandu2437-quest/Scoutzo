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
    Task AddAsync(PlanRecord plan, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the plan and its items back (added, changed and removed items), checking it hasn't changed since it was read.
    /// </summary>
    /// <returns>False when someone else saved the plan meanwhile (nothing is written).</returns>
    Task<bool> SaveAsync(PlanRecord plan, CancellationToken cancellationToken);

    /// <returns>The plan shared under <paramref name="token"/>, or null (no owner check: the token is the permission).</returns>
    Task<PlanRecord?> GetSharedAsync(string token, CancellationToken cancellationToken);

    /// <returns>False when it doesn't exist or belongs to someone else.</returns>
    Task<bool> DeleteAsync(Guid ownerId, Guid id, CancellationToken cancellationToken);
}
