using Scoutzo.Modules.Plans.BusinessObjects;

namespace Scoutzo.Modules.Plans.Repositories;

internal interface IReminderRepository
{
    Task<List<ReminderRecord>> ListForPlanAsync(Guid planId, CancellationToken cancellationToken);

    /// <summary>Keeps reminders whose lead is still wanted (with their delivery state), removes the rest, adds new ones.</summary>
    Task SetForPlanAsync(Guid planId, Guid ownerId, IReadOnlyCollection<int> leadMinutes, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Reminders of scheduled plans whose start date (local) is within the range: the only ones that can be due.</summary>
    Task<List<ReminderRecord>> ListCandidatesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);

    /// <summary>Takes the reminder for this instance until <paramref name="leaseUntil"/>; false when another instance holds it.</summary>
    Task<bool> TryClaimAsync(Guid id, DateTimeOffset now, DateTimeOffset leaseUntil, CancellationToken cancellationToken);

    /// <summary>Stores the delivery state and releases the claim.</summary>
    Task SaveDeliveryAsync(ReminderRecord reminder, CancellationToken cancellationToken);
}
