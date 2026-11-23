using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.Contracts;
using Scoutzo.Modules.Plans.ExternalServices.WakeupNote;
using Scoutzo.Modules.Plans.Repositories;

namespace Scoutzo.Modules.Plans.Managers;

/// <summary>
/// Tells the reminder Worker to look at the database on its next run, because something that decides when a reminder is
/// due just changed: reminders were turned on, or a plan with reminders was edited, scheduled or unscheduled. Without
/// this, the Worker would sleep until the time it computed last (it never wakes the database otherwise).
/// </summary>
internal sealed class ReminderNudge(IReminderWakeupNote note, IReminderRepository reminders, TimeProvider time)
{
    public async Task PlanChangedAsync(PlanRecord plan, CancellationToken ct)
    {
        if (note.Enabled && (await reminders.ListForPlanAsync(plan.Id, ct)).Count > 0)
        {
            await NowAsync(ct);
        }
    }

    public async Task NowAsync(CancellationToken ct)
    {
        if (!note.Enabled)
        {
            return;
        }

        var now = time.GetUtcNow();
        var current = (await note.ReadAsync(ct)).Note;
        if (current is not null && current.CheckAfter <= now)
        {
            return; // already due for a check
        }

        await note.WriteAsync(new ReminderWakeup(now, current?.LastCheck ?? DateTimeOffset.MinValue), null, conditional: false, ct);
    }
}
