using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Experiences.Repositories;

namespace Scoutzo.Modules.Experiences.Managers;

/// <summary>The active experience templates, for the composer (Discovery) and the templates endpoint.</summary>
internal sealed class TemplatesManager(ITemplateRepository templates) : IExperienceTemplates
{
    public async Task<IReadOnlyList<ExperienceTemplateInfo>> ListActiveAsync(string? occasion, CancellationToken cancellationToken)
    {
        var active = (await templates.AllAsync(cancellationToken)).Where(t => t.Active).Select(t => t.Template);
        if (string.IsNullOrWhiteSpace(occasion))
        {
            return [.. active.OrderBy(t => t.Slug, StringComparer.Ordinal)];
        }

        var code = occasion.Trim().ToLowerInvariant();
        return [.. active
            .Select(t => (Template: t, Mapping: t.Occasions.FirstOrDefault(o => o.Occasion == code)))
            .Where(x => x.Mapping is not null)
            .OrderBy(x => x.Mapping!.Priority).ThenBy(x => x.Template.Slug, StringComparer.Ordinal)
            .Select(x => x.Template)];
    }

    public async Task<ExperienceTemplateInfo?> GetAsync(string slug, int? version, CancellationToken cancellationToken)
    {
        var key = slug.Trim().ToLowerInvariant();
        return (await templates.AllAsync(cancellationToken))
            .Where(t => t.Template.Slug == key && (version is null ? t.Active : t.Template.Version == version))
            .Select(t => t.Template)
            .FirstOrDefault();
    }
}
