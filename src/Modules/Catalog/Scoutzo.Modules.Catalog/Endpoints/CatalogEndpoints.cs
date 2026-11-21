using Scoutzo.BuildingBlocks.Http;
using Scoutzo.Modules.Catalog.BusinessObjects;
using Scoutzo.Modules.Catalog.Managers;
using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Scoutzo.Modules.Catalog.Endpoints.Dtos;
using Scoutzo.Modules.Catalog.Endpoints.Mappings;

namespace Scoutzo.Modules.Catalog.Endpoints;

internal static class CatalogEndpoints
{
    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/catalog").WithTags("Catalog");

        group.MapGet("/items", SearchItems)
            .WithName("Catalog_SearchItems")
            .WithSummary("Lists catalog items with optional filters, sorting and paging.")
            .WithDescription("sort: popularity (default) | rating | newest | title. kind: a content kind code. " +
                             "language: ISO 639-1 original language. genre: a term code from the genre vocabulary. " +
                             "releasedFrom/releasedTo: inclusive release-date range (yyyy-MM-dd); items without a date are excluded.");

        group.MapGet("/items/{id:guid}", GetItem)
            .WithName("Catalog_GetItem")
            .WithSummary("Gets one catalog item with external ids, taxonomy terms and kind-specific attributes.");

        group.MapGet("/kinds", GetKinds)
            .WithName("Catalog_GetKinds")
            .WithSummary("Lists the content kinds (movie, series, ...).");

        group.MapGet("/vocabularies", GetVocabularies)
            .WithName("Catalog_GetVocabularies")
            .WithSummary("Lists the taxonomy vocabularies (genre, mood, pacing, ...).");

        group.MapGet("/vocabularies/{code}/terms", GetTerms)
            .WithName("Catalog_GetVocabularyTerms")
            .WithSummary("Lists the terms of one vocabulary.");

        return endpoints;
    }

    private static async Task<Results<Ok<PagedResult<CatalogItemSummary>>, ValidationProblem>> SearchItems(
        CatalogManager catalog,
        CancellationToken cancellationToken,
        string? q = null,
        string? kind = null,
        string? language = null,
        string? genre = null,
        int? yearFrom = null,
        int? yearTo = null,
        DateOnly? releasedFrom = null,
        DateOnly? releasedTo = null,
        double? minRating = null,
        string? sort = null,
        int page = 1,
        int pageSize = Paging.DefaultPageSize)
    {
        var errors = new Dictionary<string, string[]>();
        Paging.Validate(page, pageSize, errors);

        if (yearFrom > yearTo)
        {
            errors["yearFrom"] = ["yearFrom must not be after yearTo."];
        }

        if (releasedFrom > releasedTo)
        {
            errors["releasedFrom"] = ["releasedFrom must not be after releasedTo."];
        }

        if (minRating is < 0 or > 10)
        {
            errors["minRating"] = ["minRating must be between 0 and 10."];
        }

        var sortOrder = QueryValues.ParseEnum<CatalogSort>(sort, "sort", errors) ?? CatalogSort.Popularity;

        if (language is not null && language.Length != 2)
        {
            errors["language"] = ["language must be an ISO 639-1 code, e.g. te, hi, ko, en."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var query = new CatalogItemQuery(
            q, kind, language, genre, yearFrom, yearTo, releasedFrom, releasedTo, minRating, sortOrder, page, pageSize);
        return TypedResults.Ok(await catalog.SearchItemsAsync(query, cancellationToken));
    }

    private static async Task<Results<Ok<CatalogItemDetailsDto>, NotFound>> GetItem(
        Guid id, CatalogManager catalog, CancellationToken cancellationToken) =>
        await catalog.GetItemAsync(id, cancellationToken) is { } item
            ? TypedResults.Ok(item.ToDto())
            : TypedResults.NotFound();

    private static async Task<Ok<IReadOnlyList<ContentKindDto>>> GetKinds(
        CatalogManager catalog, CancellationToken cancellationToken) =>
        TypedResults.Ok<IReadOnlyList<ContentKindDto>>([.. (await catalog.GetKindsAsync(cancellationToken)).Select(k => k.ToDto())]);

    private static async Task<Ok<IReadOnlyList<VocabularyDto>>> GetVocabularies(
        CatalogManager catalog, CancellationToken cancellationToken) =>
        TypedResults.Ok<IReadOnlyList<VocabularyDto>>([.. (await catalog.GetVocabulariesAsync(cancellationToken)).Select(v => v.ToDto())]);

    private static async Task<Results<Ok<IReadOnlyList<TaxonomyTermDto>>, NotFound>> GetTerms(
        string code, CatalogManager catalog, CancellationToken cancellationToken) =>
        await catalog.GetTermsAsync(code, cancellationToken) is { } terms
            ? TypedResults.Ok<IReadOnlyList<TaxonomyTermDto>>([.. terms.Select(t => t.ToDto())])
            : TypedResults.NotFound();
}
