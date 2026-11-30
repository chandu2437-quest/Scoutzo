using System.Security.Cryptography;
using System.Text;
using Scoutzo.Modules.Travel.BusinessObjects;

namespace Scoutzo.Modules.Travel.Repositories;

/// <summary>
/// The editorial destination catalogue (US and India), seeded by migration and served from memory without a database.
/// Editorial facts only: where a place is, the kind of trip it suits, how long people usually stay and the months it is
/// usually at its best. No venues, prices, hours or availability. Ids are derived from the slug, so they never change.
/// </summary>
internal static class DestinationSeedData
{
    public static IReadOnlyList<Destination> Destinations { get; } = Build();

    private static List<Destination> Build() =>
    [
        // ---- United States ----
        D("dallas", "Dallas", "Texas", "US", 32.777, -96.797, "city,food", 1, 3, M(3, 5).Concat(M(10, 11)), "A big-city break: museums, neighbourhoods to eat your way through and live sport."),
        D("houston", "Houston", "Texas", "US", 29.760, -95.370, "city,food", 1, 3, M(10, 4), "Space history, a serious food scene and a walkable museum district."),
        D("austin", "Austin", "Texas", "US", 30.267, -97.743, "city,food", 1, 3, M(3, 5).Concat(M(10, 11)), "Live music most nights, barbecue and swimming holes close to town."),
        D("san-antonio", "San Antonio", "Texas", "US", 29.424, -98.494, "city,heritage,food", 1, 3, M(10, 4), "Spanish missions, a riverside walk through the centre and Tex-Mex."),
        D("galveston", "Galveston", "Texas", "US", 29.301, -94.798, "beach,heritage", 1, 3, M(4, 10), "An island town on the Gulf: beaches, a historic district and a seawall to cycle."),
        D("fredericksburg-tx", "Fredericksburg", "Texas", "US", 30.275, -98.872, "nature,food", 1, 3, M(3, 5).Concat(M(9, 11)), "Texas Hill Country: wineries, peach orchards and wildflower drives in spring."),
        D("big-bend", "Big Bend National Park", "Texas", "US", 29.250, -103.250, "nature,mountains", 2, 4, M(10, 4), "Desert, canyons and dark skies on the Rio Grande; long drives, big rewards."),
        D("broken-bow", "Broken Bow", "Oklahoma", "US", 34.029, -94.739, "nature", 2, 4, M(3, 11), "Cabins in pine forest by a clear lake: kayaking, hiking and quiet evenings."),
        D("hot-springs-ar", "Hot Springs", "Arkansas", "US", 34.502, -93.055, "nature,heritage", 1, 3, M(3, 11), "A national park in a town: historic bathhouses, forest trails and lakes."),
        D("new-orleans", "New Orleans", "Louisiana", "US", 29.951, -90.072, "city,food,heritage", 2, 4, M(2, 5).Concat(M(10, 12)), "Jazz, Creole cooking and old streets made for wandering."),
        D("memphis", "Memphis", "Tennessee", "US", 35.150, -90.049, "city,food,heritage", 1, 3, M(4, 6).Concat(M(9, 10)), "Blues, barbecue and music history on the Mississippi."),
        D("nashville", "Nashville", "Tennessee", "US", 36.163, -86.781, "city,food", 2, 4, M(4, 6).Concat(M(9, 10)), "Country music from honky-tonks to big stages, and hot chicken."),
        D("great-smoky-mountains", "Great Smoky Mountains", "Tennessee", "US", 35.611, -83.489, "nature,mountains", 2, 5, M(4, 10), "Misty ridges, waterfalls and scenic drives; colour in autumn."),
        D("asheville", "Asheville", "North Carolina", "US", 35.595, -82.551, "mountains,food,nature", 2, 4, M(4, 10), "A mountain town with a craft food scene and the Blue Ridge at its door."),
        D("atlanta", "Atlanta", "Georgia", "US", 33.749, -84.388, "city,food,heritage", 1, 3, M(3, 5).Concat(M(9, 11)), "Civil rights history, leafy neighbourhoods and Southern cooking."),
        D("savannah", "Savannah", "Georgia", "US", 32.081, -81.091, "heritage,city,food", 2, 3, M(3, 5).Concat(M(10, 11)), "Shaded squares, old houses and a riverfront; easy on foot."),
        D("charleston", "Charleston", "South Carolina", "US", 32.777, -79.931, "heritage,food,beach", 2, 4, M(3, 5).Concat(M(9, 11)), "Pastel streets, Lowcountry food and beaches a short drive away."),
        D("gulf-shores", "Gulf Shores", "Alabama", "US", 30.246, -87.701, "beach", 2, 5, M(4, 10), "White-sand Gulf beaches, calm water and a relaxed family pace."),
        D("destin", "Destin", "Florida", "US", 30.394, -86.496, "beach", 2, 5, M(4, 10), "Emerald water and sugar sand on the Florida Panhandle."),
        D("orlando", "Orlando", "Florida", "US", 28.538, -81.379, "city", 3, 6, M(10, 5), "Theme-park capital; springs and lakes when you need a quiet day."),
        D("miami", "Miami", "Florida", "US", 25.762, -80.192, "beach,city,food", 2, 5, M(11, 4), "Beaches, Art Deco streets and Latin American food."),
        D("key-west", "Key West", "Florida", "US", 24.555, -81.780, "beach,heritage", 2, 4, M(11, 5), "The end of the road: island pace, sunsets and clear water."),
        D("washington-dc", "Washington, D.C.", "District of Columbia", "US", 38.907, -77.037, "city,heritage", 2, 4, M(3, 5).Concat(M(9, 11)), "Monuments and free national museums along one long green mall."),
        D("philadelphia", "Philadelphia", "Pennsylvania", "US", 39.953, -75.165, "city,heritage,food", 1, 3, M(4, 6).Concat(M(9, 10)), "Where the country began, plus markets and a strong food scene."),
        D("new-york-city", "New York City", "New York", "US", 40.713, -74.006, "city,food", 3, 6, M(4, 6).Concat(M(9, 12)), "Theatre, museums, skyline views and food from everywhere."),
        D("niagara-falls", "Niagara Falls", "New York", "US", 43.096, -79.038, "nature", 1, 2, M(5, 10), "Three thundering waterfalls and a state park to see them from."),
        D("boston", "Boston", "Massachusetts", "US", 42.360, -71.059, "city,heritage,food", 2, 4, M(5, 10), "A walkable city of revolutionary history, universities and seafood."),
        D("acadia", "Acadia National Park", "Maine", "US", 44.339, -68.273, "nature,beach", 2, 4, M(6, 10), "Granite coast, forest trails and sunrise from a mountain by the sea."),
        D("outer-banks", "Outer Banks", "North Carolina", "US", 35.558, -75.467, "beach,nature", 3, 6, M(5, 9), "Barrier islands with long open beaches, dunes and lighthouses."),
        D("chicago", "Chicago", "Illinois", "US", 41.878, -87.630, "city,food", 2, 4, M(5, 10), "Architecture, a lakefront to walk and deep-dish to argue about."),
        D("denver", "Denver", "Colorado", "US", 39.739, -104.990, "city,mountains", 2, 4, M(5, 10), "A mile-high city with the Rockies an hour away."),
        D("rocky-mountain", "Rocky Mountain National Park", "Colorado", "US", 40.343, -105.684, "mountains,nature", 2, 4, M(6, 9), "Alpine lakes, elk meadows and one of the highest paved roads in the country."),
        D("santa-fe", "Santa Fe", "New Mexico", "US", 35.687, -105.938, "heritage,food,mountains", 2, 4, M(4, 10), "Adobe streets, galleries and New Mexican chile at 7,000 feet."),
        D("phoenix", "Phoenix", "Arizona", "US", 33.448, -112.074, "city,nature", 2, 4, M(11, 4), "Desert sun, mountain trails inside the city and resort pools."),
        D("sedona", "Sedona", "Arizona", "US", 34.870, -111.761, "nature,mountains", 2, 4, M(3, 5).Concat(M(9, 11)), "Red rock country: short hikes with big views and clear night skies."),
        D("grand-canyon", "Grand Canyon", "Arizona", "US", 36.057, -112.140, "nature", 1, 3, M(3, 5).Concat(M(9, 11)), "A mile deep and best at sunrise or sunset from the rim."),
        D("las-vegas", "Las Vegas", "Nevada", "US", 36.170, -115.140, "city,food", 2, 4, M(3, 5).Concat(M(9, 11)), "Shows, restaurants and desert parks an easy drive from the Strip."),
        D("zion", "Zion National Park", "Utah", "US", 37.298, -113.026, "nature,mountains", 2, 4, M(4, 5).Concat(M(9, 10)), "Towering sandstone walls and river hikes through a narrow canyon."),
        D("yellowstone", "Yellowstone National Park", "Wyoming", "US", 44.428, -110.588, "nature", 3, 6, M(5, 9), "Geysers, hot springs and wildlife across a vast high plateau."),
        D("san-diego", "San Diego", "California", "US", 32.716, -117.161, "beach,city,food", 2, 5, M(3, 11), "Mild weather, beaches and tacos; easy with children."),
        D("los-angeles", "Los Angeles", "California", "US", 34.052, -118.244, "city,beach,food", 3, 5, M(3, 11), "Beaches, film history, hikes with skyline views and food from everywhere."),
        D("san-francisco", "San Francisco", "California", "US", 37.775, -122.419, "city,food", 2, 4, M(9, 11).Concat(M(4, 6)), "Hills, a famous bridge, neighbourhood food and wine country nearby."),
        D("yosemite", "Yosemite National Park", "California", "US", 37.865, -119.538, "nature,mountains", 2, 4, M(5, 10), "Granite cliffs, giant sequoias and waterfalls at their fullest in late spring."),
        D("lake-tahoe", "Lake Tahoe", "California", "US", 39.096, -120.032, "mountains,nature,beach", 2, 5, M(6, 9).Concat(M(12, 3)), "A clear alpine lake: beaches and trails in summer, skiing in winter."),
        D("portland-or", "Portland", "Oregon", "US", 45.515, -122.679, "city,food,nature", 2, 4, M(6, 9), "Food carts, bookshops and waterfalls less than an hour out."),
        D("seattle", "Seattle", "Washington", "US", 47.606, -122.332, "city,food,nature", 2, 4, M(6, 9), "A waterfront market, coffee and mountains on the horizon."),
        D("honolulu", "Honolulu", "Hawaii", "US", 21.307, -157.858, "beach,city,nature", 4, 7, M(4, 10), "Island beaches, a volcanic crater to climb and Pacific history."),

        // ---- India ----
        D("hyderabad", "Hyderabad", "Telangana", "IN", 17.385, 78.487, "city,food,heritage", 1, 3, M(10, 2), "Biryani, old-city bazaars and a hilltop fort."),
        D("warangal", "Warangal", "Telangana", "IN", 17.969, 79.594, "heritage", 1, 2, M(10, 2), "Kakatiya-era temples, a fort and lakes a few hours from Hyderabad."),
        D("srisailam", "Srisailam", "Andhra Pradesh", "IN", 16.074, 78.868, "nature,heritage", 1, 2, M(9, 2), "A temple town in forested hills above a river gorge and a dam."),
        D("araku-valley", "Araku Valley", "Andhra Pradesh", "IN", 18.327, 82.877, "nature,mountains", 1, 3, M(10, 2), "Coffee country in the Eastern Ghats, reached by a scenic hill route."),
        D("visakhapatnam", "Visakhapatnam", "Andhra Pradesh", "IN", 17.687, 83.218, "beach,city", 2, 3, M(10, 3), "A port city with beaches, viewpoints and the hills close by."),
        D("tirupati", "Tirupati", "Andhra Pradesh", "IN", 13.629, 79.419, "heritage", 1, 2, M(9, 2), "A major pilgrimage town at the foot of the Tirumala hills."),
        D("hampi", "Hampi", "Karnataka", "IN", 15.335, 76.460, "heritage,nature", 2, 3, M(10, 2), "The ruins of Vijayanagara among boulders and a river."),
        D("bengaluru", "Bengaluru", "Karnataka", "IN", 12.972, 77.594, "city,food", 1, 3, M(10, 2), "Parks, breweries, cafés and day trips into the hills."),
        D("mysuru", "Mysuru", "Karnataka", "IN", 12.296, 76.639, "heritage,city", 1, 3, M(10, 2), "A palace city with markets, silk and sandalwood."),
        D("coorg", "Coorg", "Karnataka", "IN", 12.424, 75.738, "nature,mountains", 2, 4, M(10, 3), "Coffee estates, misty hills and waterfalls after the rains."),
        D("chikkamagaluru", "Chikkamagaluru", "Karnataka", "IN", 13.316, 75.772, "nature,mountains", 2, 3, M(9, 3), "Coffee hills with treks to grassy peaks."),
        D("gokarna", "Gokarna", "Karnataka", "IN", 14.550, 74.318, "beach,heritage", 2, 4, M(10, 3), "A temple town with a string of quiet beaches linked by a cliff walk."),
        D("goa", "Goa", "Goa", "IN", 15.491, 73.828, "beach,food,heritage", 3, 5, M(11, 2), "Beaches, Portuguese-era streets and seafood."),
        D("mumbai", "Mumbai", "Maharashtra", "IN", 19.076, 72.878, "city,food,heritage", 2, 4, M(11, 2), "A sea-facing promenade, colonial-era buildings and street food."),
        D("pune", "Pune", "Maharashtra", "IN", 18.520, 73.857, "city,heritage", 1, 2, M(10, 2), "Forts in the hills around a lively university city."),
        D("lonavala", "Lonavala", "Maharashtra", "IN", 18.755, 73.409, "nature,mountains", 1, 2, M(6, 9).Concat(M(10, 2)), "A hill station of viewpoints and waterfalls, greenest in the monsoon."),
        D("mahabaleshwar", "Mahabaleshwar", "Maharashtra", "IN", 17.924, 73.658, "nature,mountains", 2, 3, M(10, 5), "Strawberry farms and valley viewpoints in the Western Ghats."),
        D("chennai", "Chennai", "Tamil Nadu", "IN", 13.083, 80.270, "city,food,beach", 1, 3, M(11, 2), "A long city beach, temples and South Indian classical arts."),
        D("mahabalipuram", "Mahabalipuram", "Tamil Nadu", "IN", 12.616, 80.199, "heritage,beach", 1, 2, M(11, 2), "Rock-cut temples by the sea, an easy drive down the coast."),
        D("pondicherry", "Pondicherry", "Puducherry", "IN", 11.941, 79.808, "beach,heritage,food", 2, 3, M(10, 3), "A French quarter by the sea, cafés and a seafront promenade."),
        D("ooty", "Ooty", "Tamil Nadu", "IN", 11.410, 76.695, "mountains,nature", 2, 4, M(3, 6).Concat(M(9, 11)), "A Nilgiri hill station of tea gardens, lakes and a mountain railway."),
        D("kodaikanal", "Kodaikanal", "Tamil Nadu", "IN", 10.238, 77.489, "mountains,nature", 2, 3, M(4, 6).Concat(M(9, 10)), "A cool hill station around a lake, with forest walks and viewpoints."),
        D("madurai", "Madurai", "Tamil Nadu", "IN", 9.925, 78.120, "heritage,food", 1, 2, M(10, 3), "An ancient temple city known for its food at all hours."),
        D("kanyakumari", "Kanyakumari", "Tamil Nadu", "IN", 8.088, 77.539, "beach,heritage", 1, 2, M(10, 3), "India's southern tip, where sunrise and sunset are both over the sea."),
        D("munnar", "Munnar", "Kerala", "IN", 10.089, 77.060, "mountains,nature", 2, 4, M(9, 3), "Rolling tea estates and cool air high in the Western Ghats."),
        D("thekkady", "Thekkady", "Kerala", "IN", 9.603, 77.162, "nature", 2, 3, M(9, 4), "Forest, a lake and spice gardens beside a wildlife reserve."),
        D("alleppey", "Alleppey", "Kerala", "IN", 9.498, 76.339, "nature,beach", 1, 3, M(11, 2), "Backwaters to drift along by houseboat, with a beach in town."),
        D("kochi", "Kochi", "Kerala", "IN", 9.931, 76.267, "heritage,food,city", 2, 3, M(10, 3), "A harbour town of spice trade history, old streets and seafood."),
        D("wayanad", "Wayanad", "Kerala", "IN", 11.685, 76.132, "nature,mountains", 2, 4, M(10, 5), "Forested hills, waterfalls, caves and plantations."),
        D("delhi", "Delhi", "Delhi", "IN", 28.614, 77.209, "city,heritage,food", 2, 4, M(10, 3), "Mughal monuments, old-city lanes and some of the country's best street food."),
        D("agra", "Agra", "Uttar Pradesh", "IN", 27.177, 78.008, "heritage", 1, 2, M(10, 3), "Home of the Taj Mahal and a great Mughal fort."),
        D("jaipur", "Jaipur", "Rajasthan", "IN", 26.912, 75.787, "heritage,city,food", 2, 3, M(10, 3), "Pink-walled bazaars, hill forts and palaces."),
        D("udaipur", "Udaipur", "Rajasthan", "IN", 24.585, 73.712, "heritage,nature", 2, 3, M(10, 3), "Lakes ringed by hills and palaces."),
        D("jaisalmer", "Jaisalmer", "Rajasthan", "IN", 26.916, 70.908, "heritage,nature", 2, 3, M(11, 2), "A golden sandstone fort town on the edge of the Thar desert."),
        D("amritsar", "Amritsar", "Punjab", "IN", 31.634, 74.872, "heritage,food", 1, 2, M(10, 3), "The Golden Temple and Punjabi food worth the trip alone."),
        D("rishikesh", "Rishikesh", "Uttarakhand", "IN", 30.087, 78.268, "nature,heritage,mountains", 2, 4, M(9, 11).Concat(M(2, 5)), "Yoga, river rafting and evening prayers on the Ganga."),
        D("mussoorie", "Mussoorie", "Uttarakhand", "IN", 30.459, 78.066, "mountains,nature", 2, 3, M(3, 6).Concat(M(9, 11)), "A ridge-top hill station with long Himalayan views."),
        D("nainital", "Nainital", "Uttarakhand", "IN", 29.380, 79.464, "mountains,nature", 2, 3, M(3, 6).Concat(M(9, 11)), "A hill town wrapped around a lake."),
        D("shimla", "Shimla", "Himachal Pradesh", "IN", 31.105, 77.173, "mountains,heritage", 2, 4, M(3, 6).Concat(M(9, 12)), "A colonial-era hill capital with a pedestrian ridge and a mountain railway."),
        D("manali", "Manali", "Himachal Pradesh", "IN", 32.243, 77.189, "mountains,nature", 3, 5, M(3, 6).Concat(M(9, 12)), "High valleys, pine forest and snow within reach for much of the year."),
        D("leh", "Leh", "Ladakh", "IN", 34.152, 77.577, "mountains,nature,heritage", 5, 8, M(6, 9), "High-altitude desert, monasteries and blue lakes; allow time to acclimatise."),
        D("varanasi", "Varanasi", "Uttar Pradesh", "IN", 25.318, 82.974, "heritage,food", 2, 3, M(10, 3), "Ghats on the Ganga, dawn boat rides and evening prayers."),
        D("kolkata", "Kolkata", "West Bengal", "IN", 22.573, 88.364, "city,food,heritage", 2, 3, M(10, 2), "Grand old buildings, bookshops, sweets and a deep arts culture."),
        D("darjeeling", "Darjeeling", "West Bengal", "IN", 27.041, 88.266, "mountains,nature", 2, 4, M(3, 5).Concat(M(10, 12)), "Tea gardens, a toy train and sunrise over Kanchenjunga."),
        D("gangtok", "Gangtok", "Sikkim", "IN", 27.339, 88.607, "mountains,nature", 3, 5, M(3, 5).Concat(M(10, 12)), "A clean hill capital with monasteries and high mountain lakes beyond."),
        D("port-blair", "Port Blair", "Andaman and Nicobar Islands", "IN", 11.624, 92.726, "beach,nature", 4, 7, M(11, 4), "Gateway to the Andamans: clear water, coral and island beaches."),
    ];

    /// <summary>Months from <paramref name="from"/> to <paramref name="to"/> inclusive, wrapping over the new year (11–2 = Nov, Dec, Jan, Feb).</summary>
    private static IEnumerable<int> M(int from, int to)
    {
        for (var m = from; ; m = m % 12 + 1)
        {
            yield return m;
            if (m == to)
            {
                yield break;
            }
        }
    }

    private static Destination D(string slug, string name, string region, string country, double latitude, double longitude,
        string styles, int minNights, int maxNights, IEnumerable<int> bestMonths, string summary) =>
        new(IdFor(slug), slug, name, region, country, latitude, longitude, styles.Split(','), minNights, maxNights,
            [.. bestMonths.Distinct().Order()], summary, AirportFor(slug, latitude, longitude));

    private static DestinationAirport? AirportFor(string slug, double latitude, double longitude) =>
        DestinationAirportData.BySlug.TryGetValue(slug, out var a)
            ? new DestinationAirport(a.Code, a.Name, (int)Math.Round(SeedDestinationsRepository.GreatCircleMeters(latitude, longitude, a.Latitude, a.Longitude) / 1000))
            : null;

    /// <summary>A stable id from the slug (not a secret: MD5 only spreads the bits).</summary>
    internal static Guid IdFor(string slug) => new(MD5.HashData(Encoding.UTF8.GetBytes($"travel-destination:{slug}")));
}
