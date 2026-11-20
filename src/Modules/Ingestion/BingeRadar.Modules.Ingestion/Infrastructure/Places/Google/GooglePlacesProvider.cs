using System.Net.Http.Json;
using System.Text.Json;
using BingeRadar.Modules.Ingestion.Contracts;
using Microsoft.Extensions.Options;

namespace BingeRadar.Modules.Ingestion.Infrastructure.Places.Google;

/// <summary>Configuration section <c>GooglePlaces</c>. The key is a secret: user-secrets / Key Vault, never appsettings.</summary>
internal sealed class GooglePlacesOptions
{
    public const string Section = "GooglePlaces";

    public string? ApiKey { get; set; }

    public Uri BaseUrl { get; set; } = new("https://places.googleapis.com/v1/");

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}

/// <summary>
/// Places API (New) Text Search. Returns only what Google reports, normalised; results are used per request and not
/// stored (Google's caching terms). Every result links back to Google Maps, and the UI shows Google attribution.
/// </summary>
internal sealed class GooglePlacesProvider(HttpClient http, IOptions<GooglePlacesOptions> options, TimeProvider time) : IPlacesProvider
{
    // Google bills each request at the tier of the most expensive field in the mask
    // (https://developers.google.com/maps/documentation/places/web-service/usage-and-billing). So searches ask only for
    // what a list card shows (the "Enterprise" tier: rating, price, hours, website), and the costlier "Atmosphere" fields
    // (reviews, editorial summary, amenities) are fetched for one place only when the viewer opens it.

    /// <summary>Fields for search results (list cards and combinations).</summary>
    internal const string SearchFieldMask =
        "places.id,places.displayName,places.formattedAddress,places.location,places.rating,places.userRatingCount," +
        "places.priceLevel,places.primaryTypeDisplayName,places.currentOpeningHours.openNow,places.regularOpeningHours.weekdayDescriptions," +
        "places.googleMapsUri,places.websiteUri,places.photos";

    /// <summary>
    /// Fields for one place's details dialog (Place Details). They are already billed at the Enterprise + Atmosphere tier,
    /// so the extra features here cost nothing more per call.
    /// </summary>
    internal const string ExtrasFieldMask =
        "editorialSummary,generativeSummary,reviewSummary,reviews,priceRange,nationalPhoneNumber,utcOffsetMinutes," +
        "currentOpeningHours.openNow,currentOpeningHours.nextOpenTime,currentOpeningHours.nextCloseTime," +
        "servesBreakfast,servesBrunch,servesLunch,servesDinner,servesDessert,servesCoffee,servesBeer,servesWine,servesCocktails,servesVegetarianFood," +
        "outdoorSeating,liveMusic,goodForWatchingSports,goodForGroups,goodForChildren,menuForChildren,allowsDogs," +
        "dineIn,takeout,delivery,curbsidePickup,reservable,restroom,parkingOptions,paymentOptions,accessibilityOptions";

    /// <summary>Google place ids.</summary>
    private static readonly System.Text.RegularExpressions.Regex PlaceId =
        new(@"^[A-Za-z0-9_-]{1,300}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>Google photo resource names: "places/{placeId}/photos/{photoReference}".</summary>
    private static readonly System.Text.RegularExpressions.Regex PhotoName =
        new(@"^places/[A-Za-z0-9_-]{1,300}/photos/[A-Za-z0-9_-]{1,1000}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static readonly string[] PriceLevels =
        ["PRICE_LEVEL_FREE", "PRICE_LEVEL_INEXPENSIVE", "PRICE_LEVEL_MODERATE", "PRICE_LEVEL_EXPENSIVE", "PRICE_LEVEL_VERY_EXPENSIVE"];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public bool IsConfigured => options.Value.IsConfigured;

    public string? ProviderName => IsConfigured ? "Google Maps" : null;

    public async Task<IReadOnlyList<PlaceCandidate>> SearchAsync(PlaceQuery query, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            return [];
        }

        var hasPoint = query.Latitude is not null && query.Longitude is not null;
        var body = new Dictionary<string, object?>
        {
            // Without a point, the city goes into the query ("street food in Hyderabad").
            ["textQuery"] = hasPoint || string.IsNullOrWhiteSpace(query.City) ? query.TextQuery : $"{query.TextQuery} in {query.City}",
            ["pageSize"] = Math.Clamp(query.Limit, 1, 20),
            ["languageCode"] = query.LanguageCode,
            ["regionCode"] = query.Country,
        };
        if (query.OpenNow)
        {
            body["openNow"] = true;
        }

        if (query.MinRating is { } minRating)
        {
            // Google accepts 0–5 in 0.5 steps.
            body["minRating"] = Math.Clamp(Math.Floor(minRating * 2) / 2, 0, 5);
        }

        if (query.MaxPriceLevel is { } maxPrice)
        {
            // Free places carry no price level at Google, so the filter starts at "inexpensive".
            body["priceLevels"] = PriceLevels.Skip(1).Take(Math.Clamp(maxPrice, 1, 4)).ToArray();
        }
        if (hasPoint)
        {
            body["locationBias"] = new
            {
                circle = new
                {
                    center = new { latitude = query.Latitude, longitude = query.Longitude },
                    radius = (double)Math.Clamp(query.RadiusMeters, 500, 50_000),
                },
            };
        }

        // "./" keeps "places:searchText" relative: on its own, the colon makes it parse as a URI scheme.
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("./places:searchText", UriKind.Relative)) { Content = JsonContent.Create(body, options: Json) };
        request.Headers.Add("X-Goog-Api-Key", options.Value.ApiKey!.Trim());
        request.Headers.Add("X-Goog-FieldMask", SearchFieldMask);

        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<GoogleSearchResponse>(Json, cancellationToken);
        var now = time.GetUtcNow();
        return [.. (result?.Places ?? []).Select(p => GooglePlacesMapper.ToCandidate(p, now)).OfType<PlaceCandidate>()];
    }

    /// <summary>Place Details (New) with only the "More" fields, for one place the viewer opened.</summary>
    public async Task<PlaceExtras?> GetExtrasAsync(string externalId, CancellationToken cancellationToken)
    {
        if (!IsConfigured || !PlaceId.IsMatch(externalId))
        {
            return null;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"./places/{externalId}?languageCode=en", UriKind.Relative));
        request.Headers.Add("X-Goog-Api-Key", options.Value.ApiKey!.Trim());
        request.Headers.Add("X-Goog-FieldMask", ExtrasFieldMask);
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var place = await response.Content.ReadFromJsonAsync<GooglePlaceExtras>(Json, cancellationToken);
        return place is null ? null : GooglePlacesMapper.ToExtras(place);
    }

    /// <summary>Place Photos (New) with skipHttpRedirect: returns Google's short-lived image URL, so the key never reaches browsers.</summary>
    public async Task<string?> GetPhotoUriAsync(string photoName, int maxWidth, CancellationToken cancellationToken)
    {
        if (!IsConfigured || !PhotoName.IsMatch(photoName))
        {
            return null;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get,
            new Uri($"./{photoName}/media?maxWidthPx={Math.Clamp(maxWidth, 100, 1600)}&skipHttpRedirect=true", UriKind.Relative));
        request.Headers.Add("X-Goog-Api-Key", options.Value.ApiKey!.Trim());
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var media = await response.Content.ReadFromJsonAsync<GooglePhotoMedia>(Json, cancellationToken);
        return media?.PhotoUri is { } uri && uri.StartsWith("https://", StringComparison.Ordinal) ? uri : null;
    }

    internal static bool IsPhotoName(string value) => PhotoName.IsMatch(value);
}

internal static class GooglePlacesMapper
{
    private const int MaxReviews = 3;

    /// <returns>Null for a result without an id, name or Maps link (it couldn't be shown with attribution).</returns>
    public static PlaceCandidate? ToCandidate(GooglePlace p, DateTimeOffset retrievedAt)
    {
        if (string.IsNullOrWhiteSpace(p.Id) || string.IsNullOrWhiteSpace(p.DisplayName?.Text) || string.IsNullOrWhiteSpace(p.GoogleMapsUri))
        {
            return null;
        }

        return new PlaceCandidate(
            "google",
            p.Id,
            p.DisplayName.Text,
            p.PrimaryTypeDisplayName?.Text,
            p.FormattedAddress,
            p.Location?.Latitude,
            p.Location?.Longitude,
            p.Rating,
            p.UserRatingCount,
            PriceLevel(p.PriceLevel),
            p.CurrentOpeningHours?.OpenNow switch
            {
                true => AvailabilityStatus.Open,
                false => AvailabilityStatus.Closed,
                null => AvailabilityStatus.Unknown,
            },
            p.RegularOpeningHours?.WeekdayDescriptions ?? [],
            p.EditorialSummary?.Text,
            Highlights(p),
            [.. (p.Reviews ?? [])
                .Where(r => !string.IsNullOrWhiteSpace(r.Text?.Text))
                .Take(MaxReviews)
                .Select(r => new PlaceReview(r.Rating, r.Text!.Text!.Trim(), r.AuthorAttribution?.DisplayName, r.AuthorAttribution?.Uri, r.RelativePublishTimeDescription))],
            p.GoogleMapsUri,
            p.WebsiteUri,
            retrievedAt,
            p.Photos?.FirstOrDefault(ph => !string.IsNullOrWhiteSpace(ph.Name)) is { } photo
                ? new PlacePhoto(photo.Name!, photo.AuthorAttributions?.FirstOrDefault()?.DisplayName, photo.AuthorAttributions?.FirstOrDefault()?.Uri)
                : null);
    }

    public static PlaceExtras ToExtras(GooglePlaceExtras p)
    {
        var offset = p.UtcOffsetMinutes is { } minutes ? TimeSpan.FromMinutes(minutes) : (TimeSpan?)null;
        string? Local(DateTimeOffset? at) => at is { } t && offset is { } o ? t.ToOffset(o).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) : null;

        return new PlaceExtras(
            p.EditorialSummary?.Text,
            Ai(p.GenerativeSummary?.Overview ?? p.GenerativeSummary?.Text, p.GenerativeSummary?.DisclosureText),
            Ai(p.ReviewSummary?.Text, p.ReviewSummary?.DisclosureText),
            Features(p),
            [.. (p.Reviews ?? [])
                .Where(r => !string.IsNullOrWhiteSpace(r.Text?.Text))
                .Take(MaxReviews)
                .Select(r => new PlaceReview(r.Rating, r.Text!.Text!.Trim(), r.AuthorAttribution?.DisplayName, r.AuthorAttribution?.Uri, r.RelativePublishTimeDescription))],
            PriceRange(p.PriceRange),
            string.IsNullOrWhiteSpace(p.NationalPhoneNumber) ? null : p.NationalPhoneNumber.Trim(),
            p.CurrentOpeningHours?.OpenNow == false ? Local(p.CurrentOpeningHours.NextOpenTime) : null,
            p.CurrentOpeningHours?.OpenNow == true ? Local(p.CurrentOpeningHours.NextCloseTime) : null);
    }

    private static ProviderAiSummary? Ai(GoogleText? text, GoogleText? disclosure) =>
        string.IsNullOrWhiteSpace(text?.Text) ? null : new ProviderAiSummary(text.Text.Trim(), disclosure?.Text);

    private static PlacePriceRange? PriceRange(GooglePriceRange? range)
    {
        static decimal? Amount(GoogleMoney? m) =>
            m is null || (m.Units is null && m.Nanos is null) ? null
            : decimal.Parse(m.Units ?? "0", System.Globalization.CultureInfo.InvariantCulture) + ((m.Nanos ?? 0) / 1_000_000_000m);

        var currency = range?.StartPrice?.CurrencyCode ?? range?.EndPrice?.CurrencyCode;
        var (min, max) = (Amount(range?.StartPrice), Amount(range?.EndPrice));
        return currency is null || (min is null && max is null) ? null : new PlacePriceRange(min, max, currency);
    }

    /// <summary>Only features Google reports as true, grouped as people scan for them; empty groups are left out.</summary>
    private static IReadOnlyList<PlaceFeatureGroup> Features(GooglePlaceExtras p)
    {
        static IReadOnlyList<string> Pick(params (bool? Value, string Label)[] items) => [.. items.Where(i => i.Value == true).Select(i => i.Label)];

        var groups = new List<PlaceFeatureGroup>
        {
            new("Serves", Pick((p.ServesBreakfast, "Breakfast"), (p.ServesBrunch, "Brunch"), (p.ServesLunch, "Lunch"), (p.ServesDinner, "Dinner"),
                (p.ServesDessert, "Dessert"), (p.ServesCoffee, "Coffee"), (p.ServesVegetarianFood, "Vegetarian"), (p.ServesBeer, "Beer"),
                (p.ServesWine, "Wine"), (p.ServesCocktails, "Cocktails"))),
            new("Vibe", Pick((p.OutdoorSeating, "Outdoor seating"), (p.LiveMusic, "Live music"), (p.GoodForWatchingSports, "Sports on TV"))),
            new("Good for", Pick((p.GoodForGroups, "Groups"), (p.GoodForChildren, "Kids"), (p.MenuForChildren, "Kids' menu"), (p.AllowsDogs, "Dogs"))),
            new("Service", Pick((p.Reservable, "Reservations"), (p.DineIn, "Dine-in"), (p.Takeout, "Takeaway"), (p.Delivery, "Delivery"),
                (p.CurbsidePickup, "Curbside pickup"), (p.Restroom, "Restroom"))),
            new("Parking", Pick((p.ParkingOptions?.FreeParkingLot, "Free lot"), (p.ParkingOptions?.PaidParkingLot, "Paid lot"),
                (p.ParkingOptions?.FreeStreetParking, "Free street"), (p.ParkingOptions?.PaidStreetParking, "Paid street"),
                (p.ParkingOptions?.ValetParking, "Valet"), (p.ParkingOptions?.FreeGarageParking, "Free garage"), (p.ParkingOptions?.PaidGarageParking, "Paid garage"))),
            new("Payments", Pick((p.PaymentOptions?.AcceptsCreditCards, "Credit cards"), (p.PaymentOptions?.AcceptsDebitCards, "Debit cards"),
                (p.PaymentOptions?.AcceptsNfc, "Contactless / mobile pay"), (p.PaymentOptions?.AcceptsCashOnly, "Cash only"))),
            new("Accessibility", Pick((p.AccessibilityOptions?.WheelchairAccessibleEntrance, "Wheelchair entrance"),
                (p.AccessibilityOptions?.WheelchairAccessibleSeating, "Wheelchair seating"),
                (p.AccessibilityOptions?.WheelchairAccessibleRestroom, "Accessible restroom"),
                (p.AccessibilityOptions?.WheelchairAccessibleParking, "Accessible parking"))),
        };
        return [.. groups.Where(g => g.Items.Count > 0)];
    }

    internal static int? PriceLevel(string? level) => level switch
    {
        "PRICE_LEVEL_FREE" => 0,
        "PRICE_LEVEL_INEXPENSIVE" => 1,
        "PRICE_LEVEL_MODERATE" => 2,
        "PRICE_LEVEL_EXPENSIVE" => 3,
        "PRICE_LEVEL_VERY_EXPENSIVE" => 4,
        _ => null,
    };

    /// <summary>Only features Google reports as true; a missing value is never shown as "no".</summary>
    private static IReadOnlyList<string> Highlights(GooglePlace p)
    {
        var list = new List<string>();
        void Add(bool? value, string label)
        {
            if (value == true)
            {
                list.Add(label);
            }
        }

        Add(p.Reservable, "Takes reservations");
        Add(p.OutdoorSeating, "Outdoor seating");
        Add(p.LiveMusic, "Live music");
        Add(p.ServesCocktails, "Cocktails");
        Add(p.ServesWine, "Wine");
        Add(p.ServesVegetarianFood, "Vegetarian options");
        Add(p.ServesDessert, "Desserts");
        Add(p.ServesCoffee, "Coffee");
        Add(p.GoodForGroups, "Good for groups");
        Add(p.GoodForChildren, "Good for kids");
        Add(p.Takeout, "Takeaway");
        Add(p.Delivery, "Delivery");
        return list;
    }
}
