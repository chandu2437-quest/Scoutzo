using Scoutzo.Modules.Plans.BusinessObjects;

namespace Scoutzo.Modules.Plans.ExternalServices.WakeupNote;

/// <summary>Where the reminder Worker's wake-up note is kept (Azure Blob Storage); not configured = no note.</summary>
internal interface IReminderWakeupNote
{
    /// <summary>False locally and in tests: the Worker then always checks the database.</summary>
    bool Enabled { get; }

    /// <summary>The note, or a null note when there is none or it can't be read (the Worker then checks the database).</summary>
    Task<ReminderWakeupRead> ReadAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Writes the note. With <paramref name="ifVersion"/> only when it hasn't changed since it was read (null version:
    /// only when there was none); returns false when it had changed (someone marked it in the meantime) or failed.
    /// </summary>
    Task<bool> WriteAsync(ReminderWakeup note, string? ifVersion, bool conditional, CancellationToken cancellationToken);
}

/// <summary>No storage configured: no note.</summary>
internal sealed class NoReminderWakeupNote : IReminderWakeupNote
{
    public bool Enabled => false;

    public Task<ReminderWakeupRead> ReadAsync(CancellationToken cancellationToken) => Task.FromResult(new ReminderWakeupRead(null, null));

    public Task<bool> WriteAsync(ReminderWakeup note, string? ifVersion, bool conditional, CancellationToken cancellationToken) => Task.FromResult(true);
}
