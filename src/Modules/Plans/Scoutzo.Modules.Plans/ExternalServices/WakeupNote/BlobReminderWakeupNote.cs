using System.Text.Json;
using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging;
using Scoutzo.Modules.Plans.BusinessObjects;

namespace Scoutzo.Modules.Plans.ExternalServices.WakeupNote;

/// <summary>
/// The wake-up note as one small JSON blob (<c>Reminders:WakeupBlobUri</c>), read and written with the apps' managed
/// identity (AZURE_CLIENT_ID; locally your Azure CLI sign-in). Blob ETags make the Worker's write conditional.
/// </summary>
internal sealed class BlobReminderWakeupNote(Uri blobUri, ILogger<BlobReminderWakeupNote> logger) : IReminderWakeupNote
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly BlobClient _blob = new(blobUri, new DefaultAzureCredential());

    public bool Enabled => true;

    public async Task<ReminderWakeupRead> ReadAsync(CancellationToken cancellationToken)
    {
        try
        {
            var content = await _blob.DownloadContentAsync(cancellationToken);
            return new ReminderWakeupRead(content.Value.Content.ToObjectFromJson<ReminderWakeup>(Json), content.Value.Details.ETag.ToString());
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return new ReminderWakeupRead(null, null);
        }
        catch (Exception ex) when (ex is RequestFailedException or JsonException or AuthenticationFailedException)
        {
            logger.LogWarning(ex, "Couldn't read the reminder wake-up note; checking the database");
            return new ReminderWakeupRead(null, null);
        }
    }

    public async Task<bool> WriteAsync(ReminderWakeup note, string? ifVersion, bool conditional, CancellationToken cancellationToken)
    {
        var conditions = !conditional ? null
            : ifVersion is null ? new BlobRequestConditions { IfNoneMatch = ETag.All }
            : new BlobRequestConditions { IfMatch = new ETag(ifVersion) };
        try
        {
            await _blob.UploadAsync(BinaryData.FromObjectAsJson(note, Json), new BlobUploadOptions { Conditions = conditions }, cancellationToken);
            return true;
        }
        catch (RequestFailedException ex) when (ex.Status is 409 or 412)
        {
            return false; // changed since it was read: the newer note wins
        }
        catch (Exception ex) when (ex is RequestFailedException or AuthenticationFailedException)
        {
            logger.LogError(ex, "Couldn't write the reminder wake-up note");
            return false;
        }
    }
}
