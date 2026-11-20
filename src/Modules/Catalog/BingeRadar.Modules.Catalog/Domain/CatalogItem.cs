using BingeRadar.Modules.Catalog.Contracts;

namespace BingeRadar.Modules.Catalog.Domain;

/// <summary>A title of any content kind. Kind-specific fields live in <see cref="AttributesJson"/>.</summary>
internal sealed class CatalogItem
{
    private CatalogItem()
    {
    }

    public Guid Id { get; private set; }
    public string KindCode { get; private set; } = "";
    public string Title { get; private set; } = "";
    public string OriginalTitle { get; private set; } = "";
    public string OriginalLanguage { get; private set; } = "";
    public string? Overview { get; private set; }
    public DateOnly? ReleaseDate { get; private set; }
    public int? ReleaseYear { get; private set; }
    public int? RuntimeMinutes { get; private set; }
    public string? PosterPath { get; private set; }
    public string? BackdropPath { get; private set; }
    public string? AttributesJson { get; private set; }
    public double VoteAverage { get; private set; }
    public int VoteCount { get; private set; }
    public double Popularity { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public List<ItemTerm> Terms { get; } = [];
    public List<ExternalId> ExternalIds { get; } = [];

    public static CatalogItem Create(DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        CreatedAt = now,
        UpdatedAt = now,
    };

    /// <summary>Copies provider data onto the item.</summary>
    /// <returns>True when any stored value changed.</returns>
    public bool ApplyImport(ImportedCatalogItem source, string? attributesJson, DateTimeOffset now)
    {
        var changed = false;
        Set(KindCode, source.Kind, v => KindCode = v, ref changed);
        Set(Title, source.Title, v => Title = v, ref changed);
        Set(OriginalTitle, source.OriginalTitle, v => OriginalTitle = v, ref changed);
        Set(OriginalLanguage, source.OriginalLanguage, v => OriginalLanguage = v, ref changed);
        Set(Overview, source.Overview, v => Overview = v, ref changed);
        Set(ReleaseDate, source.ReleaseDate, v => ReleaseDate = v, ref changed);
        Set(ReleaseYear, source.ReleaseDate?.Year, v => ReleaseYear = v, ref changed);
        Set(RuntimeMinutes, source.RuntimeMinutes, v => RuntimeMinutes = v, ref changed);
        Set(PosterPath, source.PosterPath, v => PosterPath = v, ref changed);
        Set(BackdropPath, source.BackdropPath, v => BackdropPath = v, ref changed);
        Set(AttributesJson, attributesJson, v => AttributesJson = v, ref changed);
        // Popularity and votes drift daily; they count as an update but are not a content change.
        Set(VoteAverage, Math.Round(source.VoteAverage, 3), v => VoteAverage = v, ref changed);
        Set(VoteCount, source.VoteCount, v => VoteCount = v, ref changed);
        Set(Popularity, Math.Round(source.Popularity, 4), v => Popularity = v, ref changed);

        if (changed)
        {
            UpdatedAt = now;
        }

        return changed;
    }

    public void MarkUpdated(DateTimeOffset now) => UpdatedAt = now;

    /// <summary>Replaces this item's <see cref="TermSource.Provider"/> terms for one vocabulary. AI and editor terms are kept.</summary>
    /// <returns>True when the set of provider terms changed.</returns>
    public bool ReplaceProviderTerms(string vocabularyCode, IReadOnlyCollection<TaxonomyTerm> terms)
    {
        var current = Terms
            .Where(t => t.Source == TermSource.Provider && t.Term.VocabularyCode == vocabularyCode)
            .ToList();
        var wanted = terms.Select(t => t.Id).ToHashSet();

        if (current.Count == wanted.Count && current.All(t => wanted.Contains(t.TermId)))
        {
            return false;
        }

        foreach (var term in current.Where(t => !wanted.Contains(t.TermId)))
        {
            Terms.Remove(term);
        }

        var existing = current.Select(t => t.TermId).ToHashSet();
        foreach (var term in terms.Where(t => !existing.Contains(t.Id)))
        {
            Terms.Add(new ItemTerm(Id, term, TermSource.Provider, 1.0));
        }

        return true;
    }

    private static void Set<T>(T current, T value, Action<T> assign, ref bool changed)
    {
        if (!EqualityComparer<T>.Default.Equals(current, value))
        {
            assign(value);
            changed = true;
        }
    }
}
