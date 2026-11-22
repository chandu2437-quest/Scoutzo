using System.Text.Json;
using Scoutzo.Modules.Ingestion.ExternalServices.Tmdb;

namespace Scoutzo.Api.Tests;

public class TmdbMapperTests
{
    [Fact]
    public void Maps_a_TMDB_movie_to_a_catalog_import()
    {
        var movie = Parse<TmdbMovie>("""
            {
              "id": 579974, "title": "RRR", "original_title": "రౌద్రం రణం రుధిరం", "original_language": "te",
              "overview": "A fictional history of two legendary revolutionaries.", "release_date": "2022-03-24", "runtime": 187,
              "poster_path": "/nEufeZlyAOLqO2brrs0yeF1lgXO.jpg", "backdrop_path": "/x.jpg",
              "vote_average": 7.8, "vote_count": 1500, "popularity": 60.5, "status": "Released", "tagline": "",
              "genres": [{ "id": 28, "name": "Action" }, { "id": 18, "name": "Drama" }],
              "external_ids": { "imdb_id": "tt8178634" }
            }
            """);

        var item = TmdbMapper.ToImport(movie);

        Assert.Equal("tmdb", item.Source);
        Assert.Equal("movie:579974", item.ExternalIds["tmdb"]);
        Assert.Equal("tt8178634", item.ExternalIds["imdb"]);
        Assert.Equal("movie", item.Kind);
        Assert.Equal("రౌద్రం రణం రుధిరం", item.OriginalTitle);
        Assert.Equal(new DateOnly(2022, 3, 24), item.ReleaseDate);
        Assert.Equal(187, item.RuntimeMinutes);
        Assert.Equal("/nEufeZlyAOLqO2brrs0yeF1lgXO.jpg", item.PosterPath);
        Assert.Equal(["action", "drama"], item.Genres.Select(g => g.Code));
        Assert.Equal("released", item.Attributes!["status"]!.GetValue<string>());
        Assert.False(item.Attributes.ContainsKey("tagline"));
    }

    [Fact]
    public void Keeps_top_billed_cast_key_crew_money_and_age_ratings()
    {
        var movie = Parse<TmdbMovie>("""
            {
              "id": 579974, "title": "RRR", "vote_average": 7.8, "vote_count": 1500, "popularity": 60.5, "budget": 72000000, "revenue": 0,
              "credits": {
                "cast": [
                  { "id": 2, "name": "Ram Charan", "character": "Raju", "profile_path": "/rc.jpg", "order": 1 },
                  { "id": 1, "name": "N.T. Rama Rao Jr.", "character": "Bheem", "profile_path": null, "order": 0 }
                ],
                "crew": [
                  { "id": 10, "name": "S. S. Rajamouli", "job": "Director", "department": "Directing" },
                  { "id": 10, "name": "S. S. Rajamouli", "job": "Screenplay", "department": "Writing" },
                  { "id": 11, "name": "Someone", "job": "Grip", "department": "Crew" }
                ]
              },
              "release_dates": { "results": [
                { "iso_3166_1": "IN", "release_dates": [ { "type": 3, "release_date": "2022-03-25T00:00:00.000Z", "certification": "UA" } ] },
                { "iso_3166_1": "US", "release_dates": [ { "type": 1, "release_date": "2022-03-20T00:00:00.000Z", "certification": "R" },
                                                           { "type": 3, "release_date": "2022-03-24T00:00:00.000Z", "certification": "" } ] }
              ] }
            }
            """);

        var attributes = TmdbMapper.ToImport(movie).Attributes!;

        var cast = attributes["cast"]!.AsArray();
        Assert.Equal(["N.T. Rama Rao Jr.", "Ram Charan"], cast.Select(c => c!["name"]!.GetValue<string>())); // billing order
        Assert.Equal("Raju", cast[1]!["character"]!.GetValue<string>());
        var crew = Assert.Single(attributes["crew"]!.AsArray());
        Assert.Equal("Director, Screenplay", crew!["job"]!.GetValue<string>());
        Assert.Equal(72000000, attributes["budget"]!.GetValue<long>());
        Assert.False(attributes.ContainsKey("revenue")); // zero means unknown, not zero
        Assert.Equal("UA", attributes["ratings"]!["IN"]!.GetValue<string>());
        Assert.False(attributes["ratings"]!.AsObject().ContainsKey("US")); // only theatrical ratings, never a premiere's
    }

    [Fact]
    public void Maps_a_TMDB_series_and_splits_combined_genres()
    {
        var tv = Parse<TmdbTv>("""
            {
              "id": 94796, "name": "Crash Landing on You", "original_name": "사랑의 불시착", "original_language": "ko",
              "overview": "", "first_air_date": "2019-12-14", "episode_run_time": [70],
              "number_of_seasons": 1, "number_of_episodes": 16, "poster_path": null, "backdrop_path": null,
              "vote_average": 8.6, "vote_count": 1300, "popularity": 70, "status": "Ended",
              "genres": [{ "id": 18, "name": "Drama" }, { "id": 10759, "name": "Action & Adventure" }, { "id": 10765, "name": "Sci-Fi & Fantasy" }],
              "external_ids": { "imdb_id": null }
            }
            """);

        var item = TmdbMapper.ToImport(tv);

        Assert.Equal("tv:94796", item.ExternalIds["tmdb"]);
        Assert.False(item.ExternalIds.ContainsKey("imdb"));
        Assert.Equal("series", item.Kind);
        Assert.Null(item.Overview);
        Assert.Null(item.PosterPath);
        Assert.Null(item.RuntimeMinutes);
        Assert.Equal(["drama", "action", "adventure", "science-fiction", "fantasy"], item.Genres.Select(g => g.Code));
        Assert.Equal(16, item.Attributes!["episodes"]!.GetValue<int>());
        Assert.Equal(70, item.Attributes["episodeRuntimeMinutes"]!.GetValue<int>());
        Assert.Equal("ended", item.Attributes["status"]!.GetValue<string>());
    }

    [Fact]
    public void Treats_an_empty_TMDB_date_as_unknown()
    {
        var movie = Parse<TmdbMovie>("""{ "id": 1, "title": "Untitled", "release_date": "", "vote_average": 0, "vote_count": 0, "popularity": 0 }""");

        var item = TmdbMapper.ToImport(movie);

        Assert.Null(item.ReleaseDate);
        Assert.Equal("Untitled", item.OriginalTitle);
        Assert.Empty(item.Genres);
    }

    [Fact]
    public void Maps_theatrical_and_digital_release_dates_for_market_countries_only()
    {
        var movie = Parse<TmdbMovie>("""
            {
              "id": 579974, "title": "RRR", "vote_average": 7.8, "vote_count": 1500, "popularity": 60,
              "release_dates": { "results": [
                { "iso_3166_1": "IN", "release_dates": [
                  { "type": 1, "release_date": "2022-11-20T00:00:00.000Z", "note": "Festival" },
                  { "type": 3, "release_date": "2022-03-25T00:00:00.000Z", "note": "" },
                  { "type": 4, "release_date": "2022-05-20T00:00:00.000Z", "note": "ZEE5" }
                ] },
                { "iso_3166_1": "US", "release_dates": [ { "type": 2, "release_date": "2022-06-01T00:00:00.000Z" } ] },
                { "iso_3166_1": "GB", "release_dates": [ { "type": 3, "release_date": "2022-03-25T00:00:00.000Z" } ] }
              ] }
            }
            """);

        var releases = TmdbMapper.ToReleases(movie, new HashSet<string> { "US", "IN" });

        Assert.Equal(
            ["IN Theatrical 2022-03-25 ", "IN Ott 2022-05-20 ZEE5", "US Theatrical 2022-06-01 "],
            releases.Select(r => $"{r.Country} {r.Channel} {r.ReleaseDate:yyyy-MM-dd} {r.Note}"));
    }

    [Theory]
    [InlineData("Science Fiction", "science-fiction")]
    [InlineData("TV Movie", "tv-movie")]
    [InlineData("Kids", "kids")]
    [InlineData("Ação & Aventura", "acao-aventura")]
    public void Slugifies_genre_names(string name, string expected)
    {
        Assert.Equal(expected, TmdbMapper.Slugify(name));
    }

    private static T Parse<T>(string json) => JsonSerializer.Deserialize<T>(json, TmdbClient.Json)!;
}
