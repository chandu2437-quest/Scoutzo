using Scoutzo.Modules.Users.DataObjects;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Users.Managers.Identity;

/// <summary>
/// Email confirmation links get their own token provider so they can last days, while password-reset links
/// (the default provider) expire after hours.
/// </summary>
internal sealed class EmailConfirmationTokenProvider(
    IDataProtectionProvider dataProtection,
    IOptions<EmailConfirmationTokenProviderOptions> options,
    ILogger<DataProtectorTokenProvider<ScoutzoUser>> logger)
    : DataProtectorTokenProvider<ScoutzoUser>(dataProtection, options, logger)
{
    public const string ProviderName = "EmailConfirmation";
}

internal sealed class EmailConfirmationTokenProviderOptions : DataProtectionTokenProviderOptions
{
    public EmailConfirmationTokenProviderOptions()
    {
        Name = "EmailConfirmationDataProtectorTokenProvider";
    }
}
