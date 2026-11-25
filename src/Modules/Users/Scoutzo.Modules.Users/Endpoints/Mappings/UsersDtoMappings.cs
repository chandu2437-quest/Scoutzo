using Scoutzo.Modules.Users.BusinessObjects;
using Scoutzo.Modules.Users.Endpoints.Dtos;

namespace Scoutzo.Modules.Users.Endpoints.Mappings;

/// <summary>Explicit, compiler-checked mappings between the Users business objects and API DTOs.</summary>
internal static class UsersDtoMappings
{
    public static ForgotPasswordRequestDto ToDto(this ForgotPasswordRequest x) => new(
        x.Email);

    public static ForgotPasswordRequest ToModel(this ForgotPasswordRequestDto x) => new(
        x.Email);

    public static LoginRequestDto ToDto(this LoginRequest x) => new(
        x.Email,
        x.Password);

    public static LoginRequest ToModel(this LoginRequestDto x) => new(
        x.Email,
        x.Password);

    public static MeResponseDto ToDto(this MeResponse x) => new(
        x.Id,
        x.DisplayName,
        x.FirstName,
        x.LastName,
        x.Email,
        x.EmailConfirmed,
        x.Country,
        x.CreatedAt);

    public static MeResponse ToModel(this MeResponseDto x) => new(
        x.Id,
        x.DisplayName,
        x.FirstName,
        x.LastName,
        x.Email,
        x.EmailConfirmed,
        x.Country,
        x.CreatedAt);

    public static PreferenceOptionDto ToDto(this PreferenceOption x) => new(
        x.Code,
        x.Name);

    public static PreferenceOption ToModel(this PreferenceOptionDto x) => new(
        x.Code,
        x.Name);

    public static PreferenceOptionsResponseDto ToDto(this PreferenceOptionsResponse x) => new(
        [.. x.Interests.Select(i => i.ToDto())],
        [.. x.Cuisines.Select(i => i.ToDto())],
        x.MovieLanguages,
        x.MaxInterests,
        x.MaxCuisines,
        x.MaxMovieGenres,
        x.MaxStreamingServices);

    public static PreferenceOptionsResponse ToModel(this PreferenceOptionsResponseDto x) => new(
        [.. x.Interests.Select(i => i.ToModel())],
        [.. x.Cuisines.Select(i => i.ToModel())],
        x.MovieLanguages,
        x.MaxInterests,
        x.MaxCuisines,
        x.MaxMovieGenres,
        x.MaxStreamingServices);

    public static PreferencesResponseDto ToDto(this PreferencesResponse x) => new(
        x.Interests,
        x.Cuisines,
        x.MovieGenres,
        x.MovieLanguages,
        x.UpdatedAt,
        x.StreamingServices ?? []);

    public static PreferencesResponse ToModel(this PreferencesResponseDto x) => new(
        x.Interests,
        x.Cuisines,
        x.MovieGenres,
        x.MovieLanguages,
        x.UpdatedAt,
        x.StreamingServices);

    public static RecentSearchesResponseDto ToDto(this RecentSearchesResponse x) => new(
        [.. x.Items.Select(i => i.ToDto())]);

    public static RecentSearchesResponse ToModel(this RecentSearchesResponseDto x) => new(
        [.. x.Items.Select(i => i.ToModel())]);

    public static RecentSearchItemDto ToDto(this RecentSearchItem x) => new(
        x.Id,
        x.Kind,
        x.Value,
        x.Label,
        x.SearchedAt);

    public static RecentSearchItem ToModel(this RecentSearchItemDto x) => new(
        x.Id,
        x.Kind,
        x.Value,
        x.Label,
        x.SearchedAt);

    public static RecordSearchRequestDto ToDto(this RecordSearchRequest x) => new(
        x.Kind,
        x.Value,
        x.Label);

    public static RecordSearchRequest ToModel(this RecordSearchRequestDto x) => new(
        x.Kind,
        x.Value,
        x.Label);

    public static RegisterRequestDto ToDto(this RegisterRequest x) => new(
        x.FirstName,
        x.LastName,
        x.Email,
        x.Password);

    public static RegisterRequest ToModel(this RegisterRequestDto x) => new(
        x.FirstName,
        x.LastName,
        x.Email,
        x.Password);

    public static ResetPasswordRequestDto ToDto(this ResetPasswordRequest x) => new(
        x.UserId,
        x.Token,
        x.Password);

    public static ResetPasswordRequest ToModel(this ResetPasswordRequestDto x) => new(
        x.UserId,
        x.Token,
        x.Password);

    public static UpdateMeRequestDto ToDto(this UpdateMeRequest x) => new(
        x.DisplayName,
        x.Country);

    public static UpdateMeRequest ToModel(this UpdateMeRequestDto x) => new(
        x.DisplayName,
        x.Country);

    public static UpdatePreferencesRequestDto ToDto(this UpdatePreferencesRequest x) => new(
        x.Interests,
        x.Cuisines,
        x.MovieGenres,
        x.MovieLanguages,
        x.StreamingServices);

    public static UpdatePreferencesRequest ToModel(this UpdatePreferencesRequestDto x) => new(
        x.Interests,
        x.Cuisines,
        x.MovieGenres,
        x.MovieLanguages,
        x.StreamingServices);

    public static VerifyEmailRequestDto ToDto(this VerifyEmailRequest x) => new(
        x.UserId,
        x.Token);

    public static VerifyEmailRequest ToModel(this VerifyEmailRequestDto x) => new(
        x.UserId,
        x.Token);
}
