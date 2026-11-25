
namespace Scoutzo.Modules.Users.Endpoints.Dtos;

// The Users API's request and response shapes. Business objects never reach the API: the endpoints map
// to and from these (Endpoints/Mappings). Names end in "Dto"; the OpenAPI document drops the suffix.

public sealed record ForgotPasswordRequestDto(
    string? Email);

public sealed record LoginRequestDto(
    string? Email,
    string? Password);

public sealed record MeResponseDto(
    Guid Id,
    string DisplayName,
    string? FirstName,
    string? LastName,
    string Email,
    bool EmailConfirmed,
    string? Country,
    DateTimeOffset CreatedAt);

public sealed record PreferenceOptionDto(
    string Code,
    string Name);

public sealed record PreferenceOptionsResponseDto(
    IReadOnlyList<PreferenceOptionDto> Interests,
    IReadOnlyList<PreferenceOptionDto> Cuisines,
    IReadOnlyList<string> MovieLanguages,
    int MaxInterests,
    int MaxCuisines,
    int MaxMovieGenres,
    int MaxStreamingServices);

public sealed record PreferencesResponseDto(
    IReadOnlyList<string> Interests,
    IReadOnlyList<string> Cuisines,
    IReadOnlyList<string> MovieGenres,
    IReadOnlyList<string> MovieLanguages,
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<string> StreamingServices);

public sealed record RecentSearchesResponseDto(
    IReadOnlyList<RecentSearchItemDto> Items);

public sealed record RecentSearchItemDto(
    Guid Id,
    string Kind,
    string Value,
    string? Label,
    DateTimeOffset SearchedAt);

public sealed record RecordSearchRequestDto(
    string? Kind,
    string? Value,
    string? Label);

public sealed record RegisterRequestDto(
    string? FirstName,
    string? LastName,
    string? Email,
    string? Password);

public sealed record ResetPasswordRequestDto(
    Guid? UserId,
    string? Token,
    string? Password);

public sealed record UpdateMeRequestDto(
    string? DisplayName,
    string? Country);

public sealed record UpdatePreferencesRequestDto(
    IReadOnlyList<string>? Interests,
    IReadOnlyList<string>? Cuisines,
    IReadOnlyList<string>? MovieGenres,
    IReadOnlyList<string>? MovieLanguages,
    IReadOnlyList<string>? StreamingServices = null);

public sealed record VerifyEmailRequestDto(
    Guid? UserId,
    string? Token);
