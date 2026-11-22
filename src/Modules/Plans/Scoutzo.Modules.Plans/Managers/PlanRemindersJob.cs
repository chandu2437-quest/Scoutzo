using Scoutzo.BuildingBlocks.Jobs;

namespace Scoutzo.Modules.Plans.Managers;

/// <summary>The Worker's entry point for plan reminders: sends what is due, then returns.</summary>
internal sealed class PlanRemindersJob(RemindersManager reminders) : IScheduledJob
{
    public string Name => "plan-reminders";

    public async Task RunAsync(CancellationToken cancellationToken) => await reminders.SendDueAsync(cancellationToken);
}
