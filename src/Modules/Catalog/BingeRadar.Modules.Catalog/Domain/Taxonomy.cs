using BingeRadar.Modules.Catalog.Contracts;

namespace BingeRadar.Modules.Catalog.Domain;

/// <summary>A content kind (movie, series, later anime, documentary, ...). Kinds are data, not an enum.</summary>
internal sealed class ContentKind(string code, string displayName)
{
    public string Code { get; private set; } = code;
    public string DisplayName { get; private set; } = displayName;
}

/// <summary>A taxonomy dimension: genre, mood, pacing, theme, tone, audience.</summary>
internal sealed class Vocabulary(string code, string displayName, string description)
{
    public const string Genre = "genre";

    public string Code { get; private set; } = code;
    public string DisplayName { get; private set; } = displayName;
    public string Description { get; private set; } = description;
}

/// <summary>One value of a vocabulary, e.g. <c>genre:thriller</c>. Unique per (VocabularyCode, Code).</summary>
internal sealed class TaxonomyTerm
{
    private TaxonomyTerm()
    {
    }

    public TaxonomyTerm(string vocabularyCode, string code, string displayName)
    {
        VocabularyCode = vocabularyCode;
        Code = code;
        DisplayName = displayName;
    }

    public int Id { get; private set; }
    public string VocabularyCode { get; private set; } = "";
    public string Code { get; private set; } = "";
    public string DisplayName { get; private set; } = "";
}

/// <summary>A term assigned to an item, with where it came from and how sure that source is.</summary>
internal sealed class ItemTerm
{
    private ItemTerm()
    {
    }

    public ItemTerm(Guid itemId, TaxonomyTerm term, TermSource source, double confidence)
    {
        ItemId = itemId;
        TermId = term.Id;
        Term = term;
        Source = source;
        Confidence = confidence;
    }

    public Guid ItemId { get; private set; }
    public int TermId { get; private set; }
    public TermSource Source { get; private set; }

    /// <summary>0..1. Provider and editor terms are 1.0.</summary>
    public double Confidence { get; private set; }

    public TaxonomyTerm Term { get; private set; } = null!;
}

/// <summary>An id of the item in another system, e.g. (tmdb, movie:603) or (imdb, tt0133093). Primary key (Source, Value).</summary>
internal sealed class ExternalId(string source, string value, Guid itemId)
{
    public string Source { get; private set; } = source;
    public string Value { get; private set; } = value;
    public Guid ItemId { get; private set; } = itemId;
}
