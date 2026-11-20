using BingeRadar.Modules.Catalog.Contracts;
using BingeRadar.Modules.Experiences.Contracts;
using BingeRadar.Modules.Plans.Contracts;
using BingeRadar.Modules.Plans.Domain;
using BingeRadar.Modules.Plans.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BingeRadar.Modules.Plans.Application;

/// <summary>
/// Plans for one user. Every query filters by the owner, so another user's plan is indistinguishable from one that
/// doesn't exist (404). Ideas and titles are checked and described through the other modules' contracts.
/// </summary>
internal sealed class PlansService(
    PlansDbContext db,
    IExperienceQueries experiences,
    ICatalogQueries catalog,
    IOptions<Limits> limits,
    TimeProvider time)
{
    private const int PreviewCount = 3;
    private const decimal MaxAmount = 1_000_000m;

    private static readonly Dictionary<string, string> DefaultCurrencies = new(StringComparer.OrdinalIgnoreCase)
    {
        ["IN"] = "INR",
        ["US"] = "USD",
    };

    public async Task<IReadOnlyList<PlanSummary>> ListAsync(Guid userId, PlanView view, CancellationToken ct)
    {
        var plans = await db.Plans.AsNoTracking().Include(p => p.Items).Where(p => p.OwnerId == userId).ToListAsync(ct);
        var now = time.GetUtcNow();
        var selected = plans.Select(p => (Plan: p, Kind: Classify(p, now))).Where(x => view == PlanView.All || x.Kind == view);

        var ordered = view switch
        {
            PlanView.Upcoming => selected.OrderBy(x => x.Plan.StartDate).ThenBy(x => NextItem(x.Plan, now)?.StartsAtUtc),
            PlanView.Past => selected.OrderByDescending(x => x.Plan.EndDate ?? x.Plan.StartDate).ThenByDescending(x => x.Plan.UpdatedAt),
            _ => selected.OrderByDescending(x => x.Plan.UpdatedAt),
        };
        return [.. ordered.Select(x => Summary(x.Plan, now))];
    }

    public async Task<Result<PlanDetails>> CreateAsync(Guid userId, CreatePlanRequest request, CancellationToken ct)
    {
        var zone = PlanTime.FindZone(request.TimeZone);
        if (zone is null)
        {
            return Fail<PlanDetails>("timeZone", "timeZone must be an IANA time zone, e.g. Asia/Kolkata.");
        }

        var occasion = string.IsNullOrWhiteSpace(request.Occasion) ? null : request.Occasion.Trim().ToLowerInvariant();
        var occasions = experiences.GetVocabulary().Occasions.Where(o => o.Code != OccasionCodes.SurpriseMe).ToList();
        if (occasion is not null && occasions.All(o => o.Code != occasion))
        {
            return Fail<PlanDetails>("occasion", $"Unknown occasion. Use one of: {string.Join(", ", occasions.Select(o => o.Code))}.");
        }

        var title = string.IsNullOrWhiteSpace(request.Title)
            ? occasion is null ? "My plan" : $"{occasions.First(o => o.Code == occasion).Name} plan"
            : request.Title.Trim();
        if (title.Length > Limits.MaxTitleLength)
        {
            return Fail<PlanDetails>("title", $"Titles can be at most {Limits.MaxTitleLength} characters.");
        }

        if (DatesError(request.StartDate, request.EndDate) is { } dateError)
        {
            return Fail<PlanDetails>("endDate", dateError);
        }

        if (await db.Plans.CountAsync(p => p.OwnerId == userId, ct) >= limits.Value.MaxPlans)
        {
            return Result<PlanDetails>.Fail(Outcome.LimitReached, "plans", $"You can have up to {limits.Value.MaxPlans} plans.");
        }

        var now = time.GetUtcNow();
        var plan = new Plan(userId, title, occasion, zone.Id, request.Country is null ? null : DefaultCurrencies.GetValueOrDefault(request.Country.Trim()), now)
        {
            StartDate = request.StartDate,
            EndDate = request.StartDate is null ? null : request.EndDate ?? request.StartDate,
        };
        db.Plans.Add(plan);
        await db.SaveChangesAsync(ct);
        return Result<PlanDetails>.Ok(await DetailsAsync(plan, ct));
    }

    public async Task<PlanDetails?> GetAsync(Guid userId, Guid id, CancellationToken ct) =>
        await LoadAsync(userId, id, ct, tracking: false) is { } plan ? await DetailsAsync(plan, ct) : null;

    public async Task<Result<PlanDetails>> UpdateAsync(Guid userId, Guid id, UpdatePlanRequest request, CancellationToken ct)
    {
        var plan = await LoadAsync(userId, id, ct);
        if (plan is null)
        {
            return Result<PlanDetails>.Fail(Outcome.NotFound, "id", "Plan not found.");
        }

        if (request.Title is { } title)
        {
            if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > Limits.MaxTitleLength)
            {
                return Fail<PlanDetails>("title", $"Give the plan a title of at most {Limits.MaxTitleLength} characters.");
            }

            plan.Title = title.Trim();
        }

        if (request.Notes is { } notes)
        {
            if (notes.Length > Limits.MaxNotesLength)
            {
                return Fail<PlanDetails>("notes", $"Notes can be at most {Limits.MaxNotesLength} characters.");
            }

            plan.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        }

        if (request.ClearBudget == true)
        {
            plan.BudgetAmount = null;
        }
        else if (request.BudgetAmount is { } budget)
        {
            if (budget is < 0 or > MaxAmount)
            {
                return Fail<PlanDetails>("budgetAmount", "budgetAmount must be between 0 and 1,000,000.");
            }

            plan.BudgetAmount = decimal.Round(budget, 2);
        }

        if (request.Currency is { } currency)
        {
            if (currency.Trim().Length != 3 || !currency.Trim().All(char.IsAsciiLetter))
            {
                return Fail<PlanDetails>("currency", "currency must be an ISO 4217 code, e.g. INR or USD.");
            }

            plan.Currency = currency.Trim().ToUpperInvariant();
        }

        if (request.ClearDates == true || request.StartDate is not null || request.EndDate is not null)
        {
            var start = request.ClearDates == true ? null : request.StartDate ?? plan.StartDate;
            var end = request.ClearDates == true ? null : request.EndDate ?? (request.StartDate is not null ? request.StartDate : plan.EndDate);
            if (start is null && end is not null)
            {
                return Fail<PlanDetails>("startDate", "Set a start date first.");
            }

            if (DatesError(start, end) is { } dateError)
            {
                return Fail<PlanDetails>("endDate", dateError);
            }

            var outside = plan.Items.Count(i => i.StartsAtLocal is { } at && start is not null
                                                && (DateOnly.FromDateTime(at) < start || DateOnly.FromDateTime(at) > end));
            if (outside > 0)
            {
                return Fail<PlanDetails>("startDate", $"{outside} {(outside == 1 ? "item is" : "items are")} timed outside those dates. Move or clear {(outside == 1 ? "its time" : "their times")} first.");
            }

            plan.StartDate = start;
            plan.EndDate = end;
        }

        if (request.TimeZone is { } zoneId)
        {
            var zone = PlanTime.FindZone(zoneId);
            if (zone is null)
            {
                return Fail<PlanDetails>("timeZone", "timeZone must be an IANA time zone, e.g. Asia/Kolkata.");
            }

            foreach (var item in plan.Items)
            {
                var (start, end, error) = Resolve(item.StartsAtLocal, item.EndsAtLocal, zone);
                if (error is not null)
                {
                    return Fail<PlanDetails>("timeZone", $"'{item.Title}': {error}");
                }

                item.Schedule(item.StartsAtLocal, start, item.EndsAtLocal, end);
            }

            plan.TimeZoneId = zone.Id;
        }

        if (request.Status is { } statusText)
        {
            if (statusText.Any(char.IsDigit) || !Enum.TryParse<PlanStatus>(statusText.Trim(), ignoreCase: true, out var status) || !Enum.IsDefined(status))
            {
                return Fail<PlanDetails>("status", "status must be draft, scheduled, completed or cancelled.");
            }

            if (status == PlanStatus.Scheduled && plan.StartDate is null)
            {
                return Fail<PlanDetails>("status", "Pick a date before scheduling the plan.");
            }

            plan.Status = status;
        }

        return await SaveAsync(plan, async () => await DetailsAsync(plan, ct), ct);
    }

    public async Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var plan = await LoadAsync(userId, id, ct);
        if (plan is null)
        {
            return false;
        }

        db.Plans.Remove(plan);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<Result<PlanItemView>> AddItemAsync(Guid userId, Guid planId, AddPlanItemRequest request, CancellationToken ct)
    {
        var plan = await LoadAsync(userId, planId, ct);
        if (plan is null)
        {
            return Result<PlanItemView>.Fail(Outcome.NotFound, "id", "Plan not found.");
        }

        if (string.IsNullOrWhiteSpace(request.ItemType) || request.ItemType.Any(char.IsDigit)
            || !Enum.TryParse<PlanItemType>(request.ItemType.Trim(), ignoreCase: true, out var type) || !Enum.IsDefined(type))
        {
            return Fail<PlanItemView>("itemType", "itemType must be experience, title or custom.");
        }

        if (plan.Items.Count >= limits.Value.MaxItemsPerPlan)
        {
            return Result<PlanItemView>.Fail(Outcome.LimitReached, "items", $"A plan can hold up to {limits.Value.MaxItemsPerPlan} items.");
        }

        string title;
        Guid? reference = null;
        if (type == PlanItemType.Custom)
        {
            if (TitleError(request.Title) is { } error)
            {
                return Fail<PlanItemView>("title", error);
            }

            title = request.Title!.Trim();
        }
        else
        {
            if (request.ReferenceId is not { } id || id == Guid.Empty)
            {
                return Fail<PlanItemView>("referenceId", "referenceId is required for ideas and titles.");
            }

            var found = type == PlanItemType.Experience
                ? (await experiences.GetSummariesAsync([id], ct)).FirstOrDefault()?.Title
                : (await catalog.GetSummariesAsync([id], ct)).FirstOrDefault()?.Title;
            if (found is null)
            {
                return Fail<PlanItemView>("referenceId", type == PlanItemType.Experience ? "That idea doesn't exist." : "That title doesn't exist.");
            }

            title = found;
            reference = id;
        }

        var now = time.GetUtcNow();
        var item = plan.AddItem(type, reference, title, now);
        if (ApplyEdits(plan, item, request.StartsAt, request.EndsAt, request.EstimatedCost, request.Notes) is { } failure)
        {
            plan.RemoveItem(item);
            return Fail<PlanItemView>(failure.Field, failure.Error);
        }

        db.Items.Add(item);
        return await SaveAsync(plan, async () => (await DetailsAsync(plan, ct)).Items.Single(i => i.Id == item.Id), ct);
    }

    public async Task<Result<PlanItemView>> UpdateItemAsync(Guid userId, Guid planId, Guid itemId, UpdatePlanItemRequest request, CancellationToken ct)
    {
        var plan = await LoadAsync(userId, planId, ct);
        var item = plan?.Items.FirstOrDefault(i => i.Id == itemId);
        if (plan is null || item is null)
        {
            return Result<PlanItemView>.Fail(Outcome.NotFound, "id", "Plan item not found.");
        }

        if (item.ItemType == PlanItemType.Custom)
        {
            if (TitleError(request.Title) is { } error)
            {
                return Fail<PlanItemView>("title", error);
            }

            item.Title = request.Title!.Trim();
        }

        if (ApplyEdits(plan, item, request.StartsAt, request.EndsAt, request.EstimatedCost, request.Notes) is { } failure)
        {
            return Fail<PlanItemView>(failure.Field, failure.Error);
        }

        return await SaveAsync(plan, async () => (await DetailsAsync(plan, ct)).Items.Single(i => i.Id == item.Id), ct);
    }

    public async Task<Outcome> RemoveItemAsync(Guid userId, Guid planId, Guid itemId, CancellationToken ct)
    {
        var plan = await LoadAsync(userId, planId, ct);
        var item = plan?.Items.FirstOrDefault(i => i.Id == itemId);
        if (plan is null || item is null)
        {
            return Outcome.NotFound;
        }

        plan.RemoveItem(item);
        db.Items.Remove(item);
        plan.Touch(time.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Outcome.Ok;
    }

    public async Task<Result<PlanDetails>> ReorderAsync(Guid userId, Guid planId, ReorderPlanItemsRequest request, CancellationToken ct)
    {
        var plan = await LoadAsync(userId, planId, ct);
        if (plan is null)
        {
            return Result<PlanDetails>.Fail(Outcome.NotFound, "id", "Plan not found.");
        }

        var ids = request.ItemIds ?? [];
        if (ids.Count != plan.Items.Count || ids.Distinct().Count() != ids.Count || ids.Any(id => plan.Items.All(i => i.Id != id)))
        {
            return Fail<PlanDetails>("itemIds", "itemIds must list every item of the plan exactly once.");
        }

        plan.Reorder(ids);
        return await SaveAsync(plan, async () => await DetailsAsync(plan, ct), ct);
    }

    private async Task<Plan?> LoadAsync(Guid userId, Guid id, CancellationToken ct, bool tracking = true)
    {
        var query = db.Plans.Include(p => p.Items).Where(p => p.Id == id && p.OwnerId == userId);
        return await (tracking ? query : query.AsNoTracking()).FirstOrDefaultAsync(ct);
    }

    /// <summary>Validates and applies times, cost and notes. Timing an item on an undated plan dates the plan.</summary>
    private static (string Field, string Error)? ApplyEdits(Plan plan, PlanItem item, DateTime? startsAt, DateTime? endsAt, decimal? cost, string? notes)
    {
        if (cost is < 0 or > MaxAmount)
        {
            return ("estimatedCost", "estimatedCost must be between 0 and 1,000,000.");
        }

        if (notes?.Length > Limits.MaxNotesLength)
        {
            return ("notes", $"Notes can be at most {Limits.MaxNotesLength} characters.");
        }

        if (endsAt is not null && startsAt is null)
        {
            return ("endsAt", "Set a start time first.");
        }

        var zone = PlanTime.FindZone(plan.TimeZoneId) ?? TimeZoneInfo.Utc;
        var (startUtc, endUtc, error) = Resolve(startsAt, endsAt, zone);
        if (error is not null)
        {
            return ("startsAt", error);
        }

        if (startsAt is { } start)
        {
            var day = DateOnly.FromDateTime(start);
            if (plan.StartDate is null)
            {
                plan.StartDate = day;
                plan.EndDate = day;
            }
            else if (day < plan.StartDate || day > (plan.EndDate ?? plan.StartDate))
            {
                return ("startsAt", $"Pick a time on the plan's dates ({Range(plan)}), or change the plan's dates first.");
            }
        }

        if (endUtc is not null && endUtc <= startUtc)
        {
            return ("endsAt", "The end time must be after the start time.");
        }

        item.Schedule(startsAt is null ? null : PlanTime.Trim(startsAt.Value), startUtc, endsAt is null ? null : PlanTime.Trim(endsAt.Value), endUtc);
        item.EstimatedCost = cost is null ? null : decimal.Round(cost.Value, 2);
        item.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        return null;
    }

    private static (DateTimeOffset? Start, DateTimeOffset? End, string? Error) Resolve(DateTime? startsAt, DateTime? endsAt, TimeZoneInfo zone)
    {
        DateTimeOffset? start = null, end = null;
        if (startsAt is { } s)
        {
            var (utc, error) = PlanTime.ToUtc(s, zone);
            if (error is not null)
            {
                return (null, null, error);
            }

            start = utc;
        }

        if (endsAt is { } e)
        {
            var (utc, error) = PlanTime.ToUtc(e, zone);
            if (error is not null)
            {
                return (null, null, error);
            }

            end = utc;
        }

        return (start, end, null);
    }

    private async Task<Result<T>> SaveAsync<T>(Plan plan, Func<Task<T>> result, CancellationToken ct)
    {
        plan.Touch(time.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result<T>.Fail(Outcome.Conflict, "plan", "The plan changed while you were editing it. Reload and try again.");
        }

        return Result<T>.Ok(await result());
    }

    private async Task<PlanDetails> DetailsAsync(Plan plan, CancellationToken ct)
    {
        var ordered = plan.OrderedItems.ToList();
        var ideas = (await experiences.GetSummariesAsync(
            [.. ordered.Where(i => i.ItemType == PlanItemType.Experience).Select(i => i.ReferenceId!.Value)], ct)).ToDictionary(e => e.Id);
        var titles = (await catalog.GetSummariesAsync(
            [.. ordered.Where(i => i.ItemType == PlanItemType.Title).Select(i => i.ReferenceId!.Value)], ct)).ToDictionary(t => t.Id);

        var items = ordered.Select(i =>
        {
            var (title, subtitle, poster, available) = i.ItemType switch
            {
                PlanItemType.Experience when ideas.TryGetValue(i.ReferenceId!.Value, out var e) => (e.Title, e.Summary, (string?)null, true),
                PlanItemType.Title when titles.TryGetValue(i.ReferenceId!.Value, out var t) =>
                    (t.Title, string.Join(" · ", new[] { t.ReleaseYear?.ToString(), t.Kind }.Where(x => x is not null)), t.PosterPath, true),
                PlanItemType.Custom => (i.Title, (string?)null, (string?)null, true),
                _ => (i.Title, (string?)null, (string?)null, false),
            };
            return new PlanItemView(i.Id, i.Sequence, i.ItemType, i.ReferenceId, title, subtitle, poster, available,
                i.StartsAtLocal, i.EndsAtLocal, i.StartsAtUtc, i.EndsAtUtc, i.EstimatedCost, i.Notes);
        }).ToList();

        return new PlanDetails(Summary(plan, time.GetUtcNow()), plan.Notes, plan.BudgetAmount, items);
    }

    private static PlanSummary Summary(Plan plan, DateTimeOffset now)
    {
        var ordered = plan.OrderedItems.ToList();
        var costs = ordered.Where(i => i.EstimatedCost is not null).Select(i => i.EstimatedCost!.Value).ToList();
        var next = NextItem(plan, now);
        return new PlanSummary(
            plan.Id, plan.Title, plan.Occasion, plan.Status, plan.TimeZoneId, plan.StartDate, plan.EndDate, ordered.Count,
            [.. ordered.Take(PreviewCount).Select(i => new PlanItemPreview(i.Id, i.Title, i.StartsAtLocal))],
            next is null ? null : new PlanItemPreview(next.Id, next.Title, next.StartsAtLocal),
            costs.Count > 0 ? costs.Sum() : null,
            plan.Currency,
            plan.UpdatedAt);
    }

    private static PlanItem? NextItem(Plan plan, DateTimeOffset now) =>
        plan.Items.Where(i => i.StartsAtUtc >= now).OrderBy(i => i.StartsAtUtc).FirstOrDefault();

    /// <summary>Upcoming = scheduled and not over in the plan's own time zone; past = done, cancelled or over.</summary>
    private static PlanView Classify(Plan plan, DateTimeOffset now)
    {
        if (plan.Status == PlanStatus.Draft)
        {
            return PlanView.Drafts;
        }

        if (plan.Status is PlanStatus.Completed or PlanStatus.Cancelled)
        {
            return PlanView.Past;
        }

        var zone = PlanTime.FindZone(plan.TimeZoneId) ?? TimeZoneInfo.Utc;
        var last = plan.EndDate ?? plan.StartDate;
        return last is null || last >= PlanTime.Today(zone, now) ? PlanView.Upcoming : PlanView.Past;
    }

    private static string? DatesError(DateOnly? start, DateOnly? end) =>
        start is not null && end is not null && end < start ? "The end date must be on or after the start date."
        : start is not null && end is not null && end.Value.DayNumber - start.Value.DayNumber > 60 ? "A plan can span at most 60 days."
        : null;

    private static string? TitleError(string? title) =>
        string.IsNullOrWhiteSpace(title) ? "Give the item a title."
        : title.Trim().Length > Limits.MaxTitleLength ? $"Titles can be at most {Limits.MaxTitleLength} characters."
        : null;

    private static string Range(Plan plan) =>
        plan.EndDate is { } end && end != plan.StartDate ? $"{plan.StartDate:d MMM} to {end:d MMM}" : $"{plan.StartDate:d MMM}";

    private static Result<T> Fail<T>(string field, string error) => Result<T>.Fail(Outcome.Invalid, field, error);
}
