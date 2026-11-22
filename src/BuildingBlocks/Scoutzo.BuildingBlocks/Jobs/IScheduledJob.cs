namespace Scoutzo.BuildingBlocks.Jobs;

/// <summary>
/// Background work a module offers to the Worker host (src/Host/Scoutzo.Worker), e.g. sending due plan reminders. A run
/// does what is due now and returns; it must be safe to run again at any time (idempotent) and from several instances at
/// once (claim rows before acting). The Worker runs every job once per invocation (a scheduled Container Apps Job) or on
/// an interval locally.
/// </summary>
public interface IScheduledJob
{
    /// <summary>Short name for logs, e.g. "plan-reminders".</summary>
    string Name { get; }

    Task RunAsync(CancellationToken cancellationToken);
}
