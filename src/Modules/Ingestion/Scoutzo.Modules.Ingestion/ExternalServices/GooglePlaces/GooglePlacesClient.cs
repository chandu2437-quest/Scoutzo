using Scoutzo.BuildingBlocks.Settings;
using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using System.Text.Json;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Ingestion.ExternalServices.GooglePlaces;

/// <summary>Configuration section <c>GooglePlaces</c>. The key is a secret: user-secrets / Key Vault, never appsettings.</summary>
internal sealed class GooglePlacesOptions
{
    public const string Section = "GooglePlaces";

    [Secret]
    public string? ApiKey { get; set; }

    [Required]
    public Uri BaseUrl { get; set; } = new("https://places.googleapis.com/v1/");

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}

/// <summary>
/// Places API (New) Text Search. Returns only what Google reports, normalised; results are used per request and not
/// stored (Google's caching terms). Every result links back to Google Maps, and the UI shows Google attribution.
/// </summary>
internal sealed class GooglePlacesClient(HttpClient http, IOptions<GooglePlacesOptions> options, TimeProvider time) : IPlacesClient
{
    // Google bills each request at the tier of the most expensive field in the mask
    // (https://developers.google.com/maps/documentation/places/web-service/usage-and-billing). So searches ask only for
    // what a list card shows (the "Enterprise" tier: rating, price level and range, hours, website), and the costlier "Atmosphere" fields
    // (reviews, editorial summary, amenities) are fetched for one place only when the viewer opens it.

    /// <summary>Fields for search results (list cards and combinations).</summary>
    internal const string SearchFieldMask =
        "places.id,places.displayName,places.formattedAddress,places.location,places.rating,places.userRatingCount," +
        "places.priceLevel,places.primaryTypeDisplayName,places.currentOpeningHours.openNow,places.regularOpeningHours.weekdayDescriptions,places.regularOpeningHours.periods," +
        "places.googleMapsUri,places.websiteUri,places.photos,places.businessStatus,places.priceRange";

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

    public async Task<IReadOnlyList<PlaceCandidate>> SearchAsync(PlaceQuery query, CancellationToken cancellationToken) =>
        (await SearchAsync(query, null, paged: false, cancellationToken)).Places;

    /// <summary>
    /// The same search, continued: Google returns up to 20 places a page and a token for the next (60 in all). The token
    /// only works with the request it came from, so the cursor also says which of the two searches below produced it
    /// ("t." the typed one, "p." the plain one). Each page is one billed request.
    /// </summary>
    public Task<PlacePage> SearchPageAsync(PlaceQuery query, string? cursor, CancellationToken cancellationToken) =>
        SearchAsync(query, cursor, paged: true, cancellationToken);

    private async Task<PlacePage> SearchAsync(PlaceQuery query, string? cursor, bool paged, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            return new PlacePage([], null);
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
            var radius = (double)Math.Clamp(query.RadiusMeters, 500, 50_000);
            if (query.WithinRadiusOnly)
            {
                // A chosen distance is a limit, not a preference. Text Search restricts only to a rectangle, so ask for
                // the box around the circle; WithinReach then drops its corners.
                body["locationRestriction"] = new { rectangle = BoxAround(query.Latitude!.Value, query.Longitude!.Value, radius) };
            }
            else
            {
                body["locationBias"] = new
                {
                    circle = new { center = new { latitude = query.Latitude, longitude = query.Longitude }, radius },
                };
            }
        }

        // Searches for a clear kind of place (a park, a museum) keep only places of that type, so a "park" search doesn't
        // bring an office called "… Park". If nothing of that type is near, one plain search follows.
        IncludedTypes.TryGetValue(query.TextQuery.Trim(), out var type);
        Dictionary<string, object?> Typed() => new(body) { ["includedType"] = type, ["strictTypeFiltering"] = true };

        if (cursor is not null)
        {
            var typed = cursor.StartsWith("t.", StringComparison.Ordinal);
            if (cursor.Length < 3 || (!typed && !cursor.StartsWith("p.", StringComparison.Ordinal)) || (typed && type is null))
            {
                return new PlacePage([], null);
            }

            var next = typed ? Typed() : body;
            next["pageToken"] = cursor[2..];
            return await SearchTextAsync(next, query, typed ? "t." : "p.", paged, cancellationToken);
        }

        if (type is not null)
        {
            var found = await SearchTextAsync(Typed(), query, "t.", paged, cancellationToken);
            if (found.Places.Count > 0)
            {
                return found;
            }
        }

        return await SearchTextAsync(body, query, "p.", paged, cancellationToken);
    }

    /// <summary>The latitude/longitude box that just contains a circle (Google's "low" and "high" corners).</summary>
    internal static object BoxAround(double latitude, double longitude, double radiusMeters)
    {
        const double MetersPerDegree = 111_320;
        var dLat = radiusMeters / MetersPerDegree;
        var dLng = radiusMeters / (MetersPerDegree * Math.Max(0.01, Math.Cos(latitude * Math.PI / 180)));
        static double Wrap(double lng) => lng > 180 ? lng - 360 : lng < -180 ? lng + 360 : lng;
        return new
        {
            low = new { latitude = Math.Max(-90, latitude - dLat), longitude = Wrap(longitude - Math.Min(dLng, 179)) },
            high = new { latitude = Math.Min(90, latitude + dLat), longitude = Wrap(longitude + Math.Min(dLng, 179)) },
        };
    }

    /// <summary>
    /// Google's location bias only prefers the area; when little matches nearby it fills up with far-away places (a museum in
    /// another city). Around a point, keep what's within three times the search radius (at least 25 km), or within the
    /// radius itself when the viewer chose it.
    /// </summary>
    internal static IReadOnlyList<PlaceCandidate> WithinReach(IReadOnlyList<PlaceCandidate> found, PlaceQuery query)
    {
        if (query.Latitude is not { } lat || query.Longitude is not { } lng)
        {
            return found;
        }

        var reach = query.WithinRadiusOnly ? Math.Clamp(query.RadiusMeters, 500, 50_000) : Math.Max(query.RadiusMeters * 3, 25_000);
        return [.. found.Where(p => p.Latitude is not { } plat || p.Longitude is not { } plng || DistanceMeters(lat, lng, plat, plng) <= reach)];
    }

    private static double DistanceMeters(double lat1, double lng1, double lat2, double lng2)
    {
        static double Rad(double degrees) => degrees * Math.PI / 180;
        var a = Math.Pow(Math.Sin(Rad(lat2 - lat1) / 2), 2) + (Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Pow(Math.Sin(Rad(lng2 - lng1) / 2), 2));
        return 2 * 6_371_000 * Math.Asin(Math.Sqrt(a));
    }

    /// <summary>
    /// Search phrases that name one kind of place, with Google's place type for it. Only unambiguous ones: food searches
    /// stay free text, because cafés, bakeries and restaurants all answer "brunch".
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, string> IncludedTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["park"] = "park",
        ["museum"] = "museum",
        ["bowling alley"] = "bowling_alley",
        ["movie theater"] = "movie_theater",
        ["amusement park"] = "amusement_park",
        ["hiking trail"] = "hiking_area",
        ["observatory"] = "observatory",
        ["spa"] = "spa",
        ["sports complex"] = "sports_complex",
        ["yoga studio"] = "yoga_studio",
    };

    private async Task<PlacePage> SearchTextAsync(
        Dictionary<string, object?> body, PlaceQuery query, string cursorPrefix, bool paged, CancellationToken cancellationToken)
    {
        // "./" keeps "places:searchText" relative: on its own, the colon makes it parse as a URI scheme.
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("./places:searchText", UriKind.Relative)) { Content = JsonContent.Create(body, options: Json) };
        request.Headers.Add("X-Goog-Api-Key", options.Value.ApiKey!.Trim());
        // The page token isn't a billed field; it is asked for only by searches that can be continued.
        request.Headers.Add("X-Goog-FieldMask", paged ? SearchFieldMask + ",nextPageToken" : SearchFieldMask);

        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<GoogleSearchResponse>(Json, cancellationToken);
        var now = time.GetUtcNow();
        IReadOnlyList<PlaceCandidate> places = [.. (result?.Places ?? []).Select(p => GooglePlacesMapper.ToCandidate(p, now)).OfType<PlaceCandidate>()];
        return new PlacePage(WithinReach(places, query), paged && !string.IsNullOrEmpty(result?.NextPageToken) ? cursorPrefix + result.NextPageToken : null);
    }

    /// <summary>
    /// Text Search for a city (type <c>locality</c>), asking only for id, name and location: the Text Search Pro tier, cheaper
    /// than the place searches. Callers cache the answer (Google allows keeping place ids, and coordinates for 30 days).
    /// </summary>
    public async Task<PlaceCity?> FindCityAsync(string country, string? region, string city, CancellationToken cancellationToken)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(city))
        {
            return null;
        }

        var text = string.Join(", ", new[] { city.Trim(), region?.Trim(), country.Trim().ToUpperInvariant() }.Where(x => !string.IsNullOrEmpty(x)));
        var body = new Dictionary<string, object?>
        {
            ["textQuery"] = text,
            ["includedType"] = "locality",
            ["regionCode"] = country.Trim().ToUpperInvariant(),
            ["languageCode"] = "en",
            ["pageSize"] = 1,
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("./places:searchText", UriKind.Relative)) { Content = JsonContent.Create(body, options: Json) };
        request.Headers.Add("X-Goog-Api-Key", options.Value.ApiKey!.Trim());
        request.Headers.Add("X-Goog-FieldMask", CityFieldMask);
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var place = (await response.Content.ReadFromJsonAsync<GoogleSearchResponse>(Json, cancellationToken))?.Places?.FirstOrDefault();
        return place is { Id: { } id, Location: { } at } && PlaceId.IsMatch(id)
            ? new PlaceCity(id, place.DisplayName?.Text ?? city.Trim(), at.Latitude, at.Longitude)
            : null;
    }

    /// <summary>Fields for a city lookup: id, name and location only (Text Search Pro).</summary>
    internal const string CityFieldMask = "places.id,places.displayName,places.location";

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

    /// <summary>
    /// Place Details (New) for one place with the search fields only (same billing tier as a search result): what a plan shows
    /// for a place it keeps only the id of. Not stored by us (Google's terms).
    /// </summary>
    public async Task<PlaceCandidate?> GetPlaceAsync(string externalId, CancellationToken cancellationToken)
    {
        if (!IsConfigured || !PlaceId.IsMatch(externalId))
        {
            return null;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"./places/{externalId}?languageCode=en", UriKind.Relative));
        request.Headers.Add("X-Goog-Api-Key", options.Value.ApiKey!.Trim());
        request.Headers.Add("X-Goog-FieldMask", DetailsFieldMask);
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var place = await response.Content.ReadFromJsonAsync<GooglePlace>(Json, cancellationToken);
        return place is null ? null : GooglePlacesMapper.ToCandidate(place, time.GetUtcNow());
    }

    /// <summary>The search field mask without the "places." prefix (Place Details names fields directly).</summary>
    internal static readonly string DetailsFieldMask = SearchFieldMask.Replace("places.", "", StringComparison.Ordinal);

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
                : null,
            Periods(p.RegularOpeningHours?.Periods),
            p.BusinessStatus switch
            {
                "OPERATIONAL" => PlaceBusinessStatus.Operational,
                "CLOSED_TEMPORARILY" => PlaceBusinessStatus.ClosedTemporarily,
                "CLOSED_PERMANENTLY" => PlaceBusinessStatus.ClosedPermanently,
                _ => PlaceBusinessStatus.Unknown,
            },
            PriceRange(p.PriceRange));
    }

    /// <summary>Google's regular hours as spans; null when it gave none (hours unknown, never assumed open).</summary>
    internal static IReadOnlyList<OpeningPeriod>? Periods(IReadOnlyList<GooglePeriod>? periods)
    {
        if (periods is not { Count: > 0 })
        {
            return null;
        }

        static string Clock(GooglePoint t) => $"{Math.Clamp(t.Hour, 0, 23):00}:{Math.Clamp(t.Minute, 0, 59):00}";
        return [.. periods.Where(x => x.Open is { Day: >= 0 and <= 6 })
            .Select(x => new OpeningPeriod(x.Open!.Day, Clock(x.Open), x.Close?.Day, x.Close is null ? null : Clock(x.Close)))];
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
