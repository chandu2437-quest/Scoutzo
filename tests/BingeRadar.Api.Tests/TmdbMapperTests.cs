using System.Text.Json;
using BingeRadar.Modules.Ingestion.Infrastructure.Tmdb;

namespace BingeRadar.Api.Tests;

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
