namespace Scoutzo.Modules.Ingestion.ExternalServices.GooglePlaces;

// The subset of the Places API (New) Text Search response we request via the field mask.
// https://developers.google.com/maps/documentation/places/web-service/text-search

internal sealed record GoogleSearchResponse(IReadOnlyList<GooglePlace>? Places, string? NextPageToken = null);

internal sealed record GoogleText(string? Text, string? LanguageCode);

internal sealed record GoogleLatLng(double Latitude, double Longitude);

internal sealed record GoogleOpeningHours(bool? OpenNow, IReadOnlyList<string>? WeekdayDescriptions, IReadOnlyList<GooglePeriod>? Periods = null);

internal sealed record GooglePeriod(GooglePoint? Open, GooglePoint? Close);

/// <summary>Day 0 = Sunday; hour 0–23; minute 0–59 (place-local).</summary>
internal sealed record GooglePoint(int Day, int Hour, int Minute);

internal sealed record GoogleAuthor(string? DisplayName, string? Uri);

internal sealed record GoogleReview(double? Rating, GoogleText? Text, string? RelativePublishTimeDescription, GoogleAuthor? AuthorAttribution);

internal sealed record GoogleMoney(string? CurrencyCode, string? Units, int? Nanos);

internal sealed record GooglePriceRange(GoogleMoney? StartPrice, GoogleMoney? EndPrice);

internal sealed record GoogleCurrentHours(bool? OpenNow, DateTimeOffset? NextOpenTime, DateTimeOffset? NextCloseTime);

internal sealed record GoogleParking(
    bool? FreeParkingLot, bool? PaidParkingLot, bool? FreeStreetParking, bool? PaidStreetParking,
    bool? ValetParking, bool? FreeGarageParking, bool? PaidGarageParking);

internal sealed record GooglePayments(bool? AcceptsCreditCards, bool? AcceptsDebitCards, bool? AcceptsCashOnly, bool? AcceptsNfc);

internal sealed record GoogleAccessibility(
    bool? WheelchairAccessibleParking, bool? WheelchairAccessibleEntrance, bool? WheelchairAccessibleRestroom, bool? WheelchairAccessibleSeating);

internal sealed record GoogleAiSummaryText(GoogleText? Text, GoogleText? Overview, GoogleText? DisclosureText);

/// <summary>Place Details (New) for the dialog: the fields billed at the Enterprise + Atmosphere tier, plus a few Pro ones.</summary>
internal sealed record GooglePlaceExtras(
    GoogleText? EditorialSummary,
    GoogleAiSummaryText? GenerativeSummary,
    GoogleAiSummaryText? ReviewSummary,
    IReadOnlyList<GoogleReview>? Reviews,
    GooglePriceRange? PriceRange,
    string? NationalPhoneNumber,
    int? UtcOffsetMinutes,
    GoogleCurrentHours? CurrentOpeningHours,
    bool? ServesBreakfast, bool? ServesBrunch, bool? ServesLunch, bool? ServesDinner, bool? ServesDessert, bool? ServesCoffee,
    bool? ServesBeer, bool? ServesWine, bool? ServesCocktails, bool? ServesVegetarianFood,
    bool? OutdoorSeating, bool? LiveMusic, bool? GoodForWatchingSports,
    bool? GoodForGroups, bool? GoodForChildren, bool? MenuForChildren, bool? AllowsDogs,
    bool? DineIn, bool? Takeout, bool? Delivery, bool? CurbsidePickup, bool? Reservable, bool? Restroom,
    GoogleParking? ParkingOptions,
    GooglePayments? PaymentOptions,
    GoogleAccessibility? AccessibilityOptions);

internal sealed record GooglePhoto(string? Name, IReadOnlyList<GoogleAuthor>? AuthorAttributions);

internal sealed record GooglePhotoMedia(string? Name, string? PhotoUri);

internal sealed record GooglePlace(
    string? Id,
    GoogleText? DisplayName,
    string? FormattedAddress,
    GoogleLatLng? Location,
    double? Rating,
    int? UserRatingCount,
    string? PriceLevel,
    GoogleText? PrimaryTypeDisplayName,
    GoogleOpeningHours? CurrentOpeningHours,
    GoogleOpeningHours? RegularOpeningHours,
    GoogleText? EditorialSummary,
    IReadOnlyList<GoogleReview>? Reviews,
    string? GoogleMapsUri,
    string? WebsiteUri,
    bool? Reservable,
    bool? OutdoorSeating,
    bool? LiveMusic,
    bool? ServesCocktails,
    bool? ServesWine,
    bool? ServesVegetarianFood,
    bool? ServesDessert,
    bool? ServesCoffee,
    bool? GoodForGroups,
    bool? GoodForChildren,
    bool? Takeout,
    bool? Delivery,
    IReadOnlyList<GooglePhoto>? Photos = null,
    string? BusinessStatus = null,
    GooglePriceRange? PriceRange = null);
