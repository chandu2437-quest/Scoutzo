using BingeRadar.Modules.Catalog.Contracts;
using BingeRadar.Modules.Catalog.Domain;

namespace BingeRadar.Api.Tests;

/// <summary>Import rules on the Catalog domain model (no database needed).</summary>
public class CatalogItemImportTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 19, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Importing_the_same_data_twice_changes_nothing_the_second_time()
    {
        var item = CatalogItem.Create(Now);

        Assert.True(item.ApplyImport(Sample(), null, Now));
        Assert.False(item.ApplyImport(Sample(), null, Now.AddDays(1)));
        Assert.Equal(Now, item.UpdatedAt);
        Assert.Equal(2022, item.ReleaseYear);
    }

    [Fact]
    public void Provider_genre_refresh_keeps_AI_and_editor_terms()
    {
        var item = CatalogItem.Create(Now);
        var action = Term(1, "genre", "action");
        var drama = Term(7, "genre", "drama");
        var tense = Term(101, "mood", "tense");
        item.ReplaceProviderTerms("genre", [action, drama]);
        item.Terms.Add(new ItemTerm(item.Id, tense, TermSource.Ai, 0.9));
        item.Terms.Add(new ItemTerm(item.Id, drama, TermSource.Editor, 1.0));

        var changed = item.ReplaceProviderTerms("genre", [action]);

        Assert.True(changed);
        Assert.Equal(
            ["genre:action:Provider", "genre:drama:Editor", "mood:tense:Ai"],
            item.Terms.Select(t => $"{t.Term.VocabularyCode}:{t.Term.Code}:{t.Source}").Order());
        Assert.False(item.ReplaceProviderTerms("genre", [action]));
    }

    private static TaxonomyTerm Term(int id, string vocabulary, string code)
    {
        var term = new TaxonomyTerm(vocabulary, code, code);
        typeof(TaxonomyTerm).GetProperty(nameof(TaxonomyTerm.Id))!.SetValue(term, id);
        return term;
    }

    private static ImportedCatalogItem Sample() => new(
        "tmdb",
        new Dictionary<string, string> { ["tmdb"] = "movie:579974" },
        "movie", "RRR", "RRR", "te", "Two revolutionaries.", new DateOnly(2022, 3, 24), 187,
        "/poster.jpg", null, 7.8, 1500, 60.5, [new ImportedTerm("action", "Action")], null);
}
