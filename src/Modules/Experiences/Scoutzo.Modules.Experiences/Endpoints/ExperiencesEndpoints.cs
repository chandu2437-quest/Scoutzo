using Scoutzo.BuildingBlocks.Http;
using Scoutzo.Modules.Experiences.BusinessObjects;
using Scoutzo.Modules.Experiences.Managers;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Scoutzo.Modules.Experiences.Endpoints.Dtos;
using Scoutzo.Modules.Experiences.Endpoints.Mappings;

namespace Scoutzo.Modules.Experiences.Endpoints;

internal static class ExperiencesEndpoints
{
    public static IEndpointRouteBuilder MapExperiencesEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/experiences").WithTags("Experiences");

        group.MapGet("/occasions", () => TypedResults.Ok<IReadOnlyList<OccasionDto>>([.. ReferenceData.Occasions.Select(o => o.ToDto())]))
            .WithName("Experiences_GetOccasions")
            .WithSummary("Lists the occasion cards shown on the homepage (Tonight, Weekend, ..., Surprise Me).");

        group.MapGet("/tags", () => TypedResults.Ok(new ExperienceTags(ReferenceData.Categories, ReferenceData.GoodFor).ToDto()))
            .WithName("Experiences_GetTags")
            .WithSummary("Lists the category and good-for values used to filter experiences.");

        group.MapGet("/", List)
            .WithName("Experiences_List")
            .WithSummary("Lists published experiences, optionally filtered by occasion, category, setting and who they suit.")
            .WithDescription("occasion: an occasion code (surprise-me mixes all occasions in a daily order). " +
                             "setting: atHome | out (experiences that work either way are included). " +
                             "country: ISO 3166-1 alpha-2; experiences for that country plus those that work anywhere.");

        group.MapGet("/templates", Templates)
            .WithName("Experiences_Templates")
            .WithSummary("Active experience templates (recipes for composed plans), optionally for one occasion in its priority order.")
            .WithDescription("Each template lists its steps with durations and the live data each needs (places, screenings, " +
                             "streaming ...), the occasions it suits and the rules a composed plan must meet. Without the evidence " +
                             "a step needs, the experience is shown as an idea only.");

        group.MapGet("/{id:guid}", Get)
            .WithName("Experiences_Get")
            .WithSummary("Gets one experience with its description, verified price (if any) and source.");

        return endpoints;
    }

    private static async Task<Results<Ok<PagedResult<ExperienceSummary>>, ValidationProblem>> List(
        ExperiencesManager experiences,
        CancellationToken cancellationToken,
        string? occasion = null,
        string? category = null,
        string? setting = null,
        string? goodFor = null,
        string? country = null,
        string? q = null,
        int page = 1,
        int pageSize = Paging.DefaultPageSize)
    {
        var errors = new Dictionary<string, string[]>();
        Paging.Validate(page, pageSize, errors);
        occasion = Code(occasion);
        category = Code(category);
        goodFor = Code(goodFor);

        if (occasion is not null && !ReferenceData.IsOccasion(occasion))
        {
            errors["occasion"] = [$"Unknown occasion. Use one of: {string.Join(", ", ReferenceData.Occasions.Select(o => o.Code))}."];
        }

        if (category is not null && !ReferenceData.IsCategory(category))
        {
            errors["category"] = [$"Unknown category. Use one of: {string.Join(", ", ReferenceData.Categories.Select(c => c.Code))}."];
        }

        if (goodFor is not null && !ReferenceData.IsGoodFor(goodFor))
        {
            errors["goodFor"] = [$"Unknown value. Use one of: {string.Join(", ", ReferenceData.GoodFor.Select(g => g.Code))}."];
        }

        var settingValue = QueryValues.ParseEnum<ExperienceSetting>(setting, "setting", errors);

        if (country is not null && (country.Trim().Length != 2 || !country.Trim().All(char.IsAsciiLetter)))
        {
            errors["country"] = ["country must be an ISO 3166-1 alpha-2 code, e.g. US or IN."];
        }

        if (q?.Length > 100)
        {
            errors["q"] = ["q can be at most 100 characters."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return TypedResults.Ok(await experiences.ListAsync(
            new ExperienceQuery(occasion, category, settingValue, goodFor, country?.Trim().ToUpperInvariant(), q, page, pageSize),
            cancellationToken));
    }

    private static async Task<Results<Ok<ExperienceDetailsDto>, NotFound>> Get(
        Guid id, ExperiencesManager experiences, CancellationToken cancellationToken) =>
        await experiences.GetAsync(id, cancellationToken) is { } details ? TypedResults.Ok(details.ToDto()) : TypedResults.NotFound();

    private static string? Code(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

    private static async Task<Results<Ok<IReadOnlyList<ExperienceTemplateDto>>, ValidationProblem>> Templates(
        TemplatesManager templates, CancellationToken cancellationToken, string? occasion = null)
    {
        var code = Code(occasion);
        if (code is not null && !ReferenceData.IsOccasion(code))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["occasion"] = [$"Unknown occasion. Use one of: {string.Join(", ", ReferenceData.Occasions.Select(o => o.Code))}."],
            });
        }

        return TypedResults.Ok<IReadOnlyList<ExperienceTemplateDto>>([.. (await templates.ListActiveAsync(code, cancellationToken)).Select(t => t.ToDto())]);
    }
}
