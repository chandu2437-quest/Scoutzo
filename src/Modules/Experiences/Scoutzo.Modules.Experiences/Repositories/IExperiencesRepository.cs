using Scoutzo.Modules.Experiences.BusinessObjects;

namespace Scoutzo.Modules.Experiences.Repositories;

/// <summary>Published experiences, from SQL Server or (without a database) the in-memory seed ideas.</summary>
internal interface IExperiencesRepository
{
    /// <summary>
    /// Published experiences matching the filters (paging fields ignored), in editorial order then by title: the total and
    /// the slice <paramref name="skip"/>..<paramref name="skip"/>+<paramref name="take"/>.
    /// </summary>
    /// <param name="anyOccasion">Ignore <see cref="ExperienceQuery.Occasion"/> (every occasion matches).</param>
    Task<(int Total, IReadOnlyList<ExperienceRecord> Items)> SearchAsync(
        ExperienceQuery filter, bool anyOccasion, int skip, int take, CancellationToken cancellationToken);

    /// <summary>Like <see cref="SearchAsync"/> without counting: the first <paramref name="take"/> in editorial order.</summary>
    Task<IReadOnlyList<ExperienceRecord>> TopAsync(ExperienceQuery filter, bool anyOccasion, int take, CancellationToken cancellationToken);

    /// <summary>The published experiences among <paramref name="ids"/>; unknown or unpublished ids are skipped.</summary>
    Task<IReadOnlyList<ExperienceRecord>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
