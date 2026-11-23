using System.Text.Json;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Experiences.DataObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Scoutzo.Modules.Experiences.Repositories;

/// <summary>Experience templates, all versions. Small and changed only by migrations, so read once and kept in memory.</summary>
internal interface ITemplateRepository
{
    /// <summary>Every template version with its steps (in order), occasions and rules.</summary>
    Task<IReadOnlyList<(ExperienceTemplateInfo Template, bool Active)>> AllAsync(CancellationToken cancellationToken);
}

/// <summary>Where template rows come from: SQL Server, or the seed definitions without a database.</summary>
internal interface ITemplateSource
{
    Task<List<ExperienceTemplate>> AllAsync(CancellationToken cancellationToken);
}

internal sealed class EfTemplateSource(ExperiencesDbContext db) : ITemplateSource
{
    public Task<List<ExperienceTemplate>> AllAsync(CancellationToken cancellationToken) =>
        db.Templates.AsNoTracking().Include(t => t.Steps).Include(t => t.Occasions).Include(t => t.Rules)
            .AsSplitQuery().ToListAsync(cancellationToken);
}

internal sealed class SeedTemplateSource : ITemplateSource
{
    public Task<List<ExperienceTemplate>> AllAsync(CancellationToken cancellationToken) => Task.FromResult<List<ExperienceTemplate>>([.. TemplateSeedData.Templates()]);
}

/// <summary>
/// Templates kept in memory for 10 minutes like the published ideas (<see cref="CachedExperienceSource"/>), so composing
/// experiences never queries SQL per request.
/// </summary>
internal sealed class TemplateRepository(ITemplateSource source, IMemoryCache cache) : ITemplateRepository
{
    private const string Key = "experiences:templates";

    public async Task<IReadOnlyList<(ExperienceTemplateInfo Template, bool Active)>> AllAsync(CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(Key, out IReadOnlyList<(ExperienceTemplateInfo, bool)>? cached) && cached is not null)
        {
            return cached;
        }

        var rows = await source.AllAsync(cancellationToken);
        IReadOnlyList<(ExperienceTemplateInfo, bool)> all =
            [.. rows.OrderBy(t => t.Slug, StringComparer.Ordinal).ThenBy(t => t.Version).Select(t => (ToInfo(t), t.Status == TemplateStatus.Active))];
        cache.Set(Key, all, TimeSpan.FromMinutes(10));
        return all;
    }

    internal static ExperienceTemplateInfo ToInfo(ExperienceTemplate t) => new(
        t.Id,
        t.Slug,
        t.Version,
        t.Name,
        t.Description,
        t.Setting,
        t.IdeaSlug,
        [.. t.Steps.OrderBy(s => s.SortOrder).Select(s => new TemplateStepInfo(s.StepKey, s.Label, s.Kind, s.Capability, s.Required,
            s.FixedStart, s.MinMinutes, s.DefaultMinutes, s.MaxMinutes, s.PlaceSearch))],
        [.. t.Occasions.OrderBy(o => o.Priority).ThenBy(o => o.OccasionCode).Select(o => new TemplateOccasionInfo(o.OccasionCode, o.Priority))],
        [.. t.Rules.OrderBy(r => r.RuleCode).Select(r => new TemplateRuleInfo(r.RuleCode,
            [.. (JsonSerializer.Deserialize<Dictionary<string, string>>(r.ParametersJson) ?? []).OrderBy(p => p.Key).Select(p => new RuleParameter(p.Key, p.Value))],
            r.Blocking))]);
}
