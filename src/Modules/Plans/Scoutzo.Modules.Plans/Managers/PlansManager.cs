using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.Contracts;
using Scoutzo.Modules.Plans.Repositories;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Plans.Managers;

/// <summary>
/// Plans for one user. Every query filters by the owner, so another user's plan is indistinguishable from one that
/// doesn't exist (404). Ideas and titles are checked and described through the other modules' contracts.
/// </summary>
internal sealed class PlansManager(
    IPlansRepository plans,
    IExperienceQueries experiences,
    ICatalogQueries catalog,
    IOptions<Limits> limits,
    TimeProvider time,
    IPlacesProvider places,
    IMemoryCache cache)
{
    /// <summary>How long a place's live facts are reused across plan views (provider calls cost money).</summary>
    private static readonly TimeSpan PlaceFactsLifetime = TimeSpan.FromMinutes(10);

    private static readonly HashSet<string> PlaceKinds = ["restaurant", "activity", "getaway"];

    private const int PreviewCount = 3;
    private const decimal MaxAmount = 1_000_000m;

    private static readonly Dictionary<string, string> DefaultCurrencies = new(StringComparer.OrdinalIgnoreCase)
    {
        ["IN"] = "INR",
        ["US"] = "USD",
    };

    public async Task<IReadOnlyList<PlanSummary>> ListAsync(Guid userId, PlanView view, CancellationToken ct)
    {
        var all = await plans.ListAsync(userId, ct);
        var now = time.GetUtcNow();
        var selected = all.Select(p => (Plan: p, Kind: Classify(p, now))).Where(x => view == PlanView.All || x.Kind == view);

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
        var occasions = (await experiences.GetVocabularyAsync(ct)).Occasions.Where(o => o.Code != OccasionCodes.SurpriseMe).ToList();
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

        if (await plans.CountAsync(userId, ct) >= limits.Value.MaxPlans)
        {
            return Result<PlanDetails>.Fail(Outcome.LimitReached, "plans", $"You can have up to {limits.Value.MaxPlans} plans.");
        }

        var now = time.GetUtcNow();
        var plan = PlanRecord.Create(userId, title, occasion, zone.Id, request.Country is null ? null : DefaultCurrencies.GetValueOrDefault(request.Country.Trim()), now);
        plan.StartDate = request.StartDate;
        plan.EndDate = request.StartDate is null ? null : request.EndDate ?? request.StartDate;
        if (AreaError(request.Area) is { } areaError)
        {
            return Fail<PlanDetails>("area", areaError);
        }

        plan.StartTime = request.StartDate is null ? null : request.StartTime;
        plan.Area = string.IsNullOrWhiteSpace(request.Area) ? null : request.Area.Trim();
        await plans.AddAsync(plan, ct);
        return Result<PlanDetails>.Ok(await DetailsAsync(plan, ct));
    }

    public async Task<PlanDetails?> GetAsync(Guid userId, Guid id, CancellationToken ct) =>
        await plans.GetAsync(userId, id, ct) is { } plan ? await DetailsAsync(plan, ct) : null;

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

        if (request.ClearTimes == true)
        {
            plan.StartTime = null;
            plan.EndTime = null;
        }
        else if (request.StartTime is not null || request.EndTime is not null)
        {
            var startTime = request.StartTime ?? plan.StartTime;
            var endTime = request.EndTime;
            if (plan.StartDate is null)
            {
                return Fail<PlanDetails>("startTime", "Pick a date before a time.");
            }

            if (startTime is null && endTime is not null)
            {
                return Fail<PlanDetails>("startTime", "Set a start time first.");
            }

            if (startTime is not null && endTime is not null && endTime <= startTime && plan.EndDate == plan.StartDate)
            {
                return Fail<PlanDetails>("endTime", "The end time must be after the start time.");
            }

            plan.StartTime = startTime;
            plan.EndTime = endTime;
        }

        if (request.Area is { } area)
        {
            if (AreaError(area) is { } areaError)
            {
                return Fail<PlanDetails>("area", areaError);
            }

            plan.Area = string.IsNullOrWhiteSpace(area) ? null : area.Trim();
        }

        if (request.Guests is { } guests)
        {
            var names = guests.Select(g => g?.Trim() ?? "").Where(g => g.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (names.Count > Limits.MaxGuests)
            {
                return Fail<PlanDetails>("guests", $"Up to {Limits.MaxGuests} guests.");
            }

            if (names.Any(n => n.Length > Limits.MaxGuestNameLength || n.Any(char.IsControl)))
            {
                return Fail<PlanDetails>("guests", $"Guest names can be at most {Limits.MaxGuestNameLength} characters.");
            }

            plan.Guests = names;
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

    public Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct) => plans.DeleteAsync(userId, id, ct);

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

        if ((request.PlaceId is not null || request.PlaceName is not null) && PlaceError(request.PlaceId, request.PlaceName) is { } placeError)
        {
            return Fail<PlanItemView>(placeError.Field, placeError.Error);
        }

        var now = time.GetUtcNow();
        var item = plan.AddItem(type, reference, title, now);
        if (ApplyEdits(plan, item, request.StartsAt, request.EndsAt, request.EstimatedCost, request.Notes) is { } failure)
        {
            plan.RemoveItem(item);
            return Fail<PlanItemView>(failure.Field, failure.Error);
        }

        if (request.PlaceName is not null)
        {
            item.SetPlace(NullIfBlank(request.PlaceId), request.PlaceName.Trim(), Kind(request.PlaceKind));
        }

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

    /// <summary>Sets where a step happens (a place id and/or its name); the step keeps its title and time.</summary>
    public async Task<Result<PlanItemView>> SetItemPlaceAsync(Guid userId, Guid planId, Guid itemId, SetPlanItemPlaceRequest request, CancellationToken ct)
    {
        var plan = await LoadAsync(userId, planId, ct);
        var item = plan?.Items.FirstOrDefault(i => i.Id == itemId);
        if (plan is null || item is null)
        {
            return Result<PlanItemView>.Fail(Outcome.NotFound, "id", "Plan item not found.");
        }

        if (PlaceError(request.PlaceId, request.Name) is { } error)
        {
            return Fail<PlanItemView>(error.Field, error.Error);
        }

        item.SetPlace(NullIfBlank(request.PlaceId), request.Name!.Trim(), Kind(request.Kind));
        return await SaveAsync(plan, async () => (await DetailsAsync(plan, ct)).Items.Single(i => i.Id == item.Id), ct);
    }

    public async Task<Result<PlanItemView>> ClearItemPlaceAsync(Guid userId, Guid planId, Guid itemId, CancellationToken ct)
    {
        var plan = await LoadAsync(userId, planId, ct);
        var item = plan?.Items.FirstOrDefault(i => i.Id == itemId);
        if (plan is null || item is null)
        {
            return Result<PlanItemView>.Fail(Outcome.NotFound, "id", "Plan item not found.");
        }

        item.SetPlace(null, null);
        return await SaveAsync(plan, async () => (await DetailsAsync(plan, ct)).Items.Single(i => i.Id == item.Id), ct);
    }

    /// <summary>
    /// Tidies a step that only names a place (e.g. added from a restaurant's page): it becomes the place of another step,
    /// then is removed. The target keeps its title and time.
    /// </summary>
    public async Task<Result<PlanDetails>> UseAsPlaceAsync(Guid userId, Guid planId, Guid itemId, UseAsPlaceRequest request, CancellationToken ct)
    {
        var plan = await LoadAsync(userId, planId, ct);
        var item = plan?.Items.FirstOrDefault(i => i.Id == itemId);
        if (plan is null || item is null)
        {
            return Result<PlanDetails>.Fail(Outcome.NotFound, "id", "Plan item not found.");
        }

        var target = plan.Items.FirstOrDefault(i => i.Id == request.TargetItemId);
        if (target is null || target.Id == item.Id)
        {
            return Fail<PlanDetails>("targetItemId", "Pick another step of this plan.");
        }

        if (item.ItemType != PlanItemType.Custom)
        {
            return Fail<PlanDetails>("itemId", "Only your own steps can become a place.");
        }

        target.SetPlace(item.PlaceId, item.PlaceName ?? item.Title, item.PlaceKind);
        plan.RemoveItem(item);
        return await SaveAsync(plan, () => DetailsAsync(plan, ct), ct);
    }

    /// <summary>Creates (or returns) the plan's read-only share link token.</summary>
    public async Task<Result<PlanShareLink>> ShareAsync(Guid userId, Guid planId, CancellationToken ct)
    {
        var plan = await LoadAsync(userId, planId, ct);
        if (plan is null)
        {
            return Result<PlanShareLink>.Fail(Outcome.NotFound, "id", "Plan not found.");
        }

        if (plan.ShareToken is { } existing)
        {
            return Result<PlanShareLink>.Ok(new PlanShareLink(existing));
        }

        // 128 random bits, URL-safe: unguessable, so the link itself is the permission.
        plan.ShareToken = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return await SaveAsync(plan, () => Task.FromResult(new PlanShareLink(plan.ShareToken)), ct);
    }

    /// <summary>Turns the share link off: anyone with the old link gets "not found".</summary>
    public async Task<Outcome> UnshareAsync(Guid userId, Guid planId, CancellationToken ct)
    {
        var plan = await LoadAsync(userId, planId, ct);
        if (plan is null)
        {
            return Outcome.NotFound;
        }

        plan.ShareToken = null;
        return (await SaveAsync(plan, () => Task.FromResult(true), ct)).Outcome;
    }

    /// <summary>A shared plan as friends see it (no notes, costs, budget or owner), or null for an unknown or revoked link.</summary>
    public async Task<SharedPlan?> GetSharedAsync(string token, CancellationToken ct)
    {
        if (token.Length != PlanRecord.ShareTokenLength || token.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
        {
            return null;
        }

        var plan = await plans.GetSharedAsync(token, ct);
        if (plan is null)
        {
            return null;
        }

        var details = await DetailsAsync(plan, ct);
        return new SharedPlan(plan.Title, plan.Occasion, plan.TimeZoneId, plan.StartDate, plan.EndDate,
            [.. details.Items.Select(i => new SharedPlanItem(i.ItemType, i.Available ? i.ReferenceId : null, i.Title, i.Subtitle, i.PosterPath,
                i.StartsAt, i.EndsAt, i.StartsAtUtc, i.EndsAtUtc, i.PlaceName, i.PlaceUrl, i.Place))],
            details.TotalMinutes, details.RouteUrl,
            plan.StartTime, plan.EndTime, plan.Area, plan.Guests, details.Plan.CoverIdeaId);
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
        plan.Touch(time.GetUtcNow());
        return await plans.SaveAsync(plan, ct) ? Outcome.Ok : Outcome.Conflict;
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

    private Task<PlanRecord?> LoadAsync(Guid userId, Guid id, CancellationToken ct) => plans.GetAsync(userId, id, ct);

    /// <summary>Validates and applies times, cost and notes. Timing an item on an undated plan dates the plan.</summary>
    private static (string Field, string Error)? ApplyEdits(PlanRecord plan, PlanItemRecord item, DateTime? startsAt, DateTime? endsAt, decimal? cost, string? notes)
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

    private async Task<Result<T>> SaveAsync<T>(PlanRecord plan, Func<Task<T>> result, CancellationToken ct)
    {
        plan.Touch(time.GetUtcNow());
        if (!await plans.SaveAsync(plan, ct))
        {
            return Result<T>.Fail(Outcome.Conflict, "plan", "The plan changed while you were editing it. Reload and try again.");
        }

        return Result<T>.Ok(await result());
    }

    private async Task<PlanDetails> DetailsAsync(PlanRecord plan, CancellationToken ct)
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
                i.StartsAtLocal, i.EndsAtLocal, i.StartsAtUtc, i.EndsAtUtc, i.EstimatedCost, i.Notes,
                i.PlaceId, i.PlaceName, PlaceUrl(i.PlaceId, i.PlaceName));
        }).ToList();

        // Live facts for the steps' places (cached briefly; never stored), then distances from one place to the next.
        var facts = await PlaceFactsAsync(ordered.Where(i => i.PlaceId is not null).Select(i => i.PlaceId!).Distinct(), ct);
        PlanPlaceFacts? previous = null;
        for (var n = 0; n < items.Count; n++)
        {
            var record = ordered[n];
            if (record.PlaceName is null)
            {
                continue;
            }

            var f = record.PlaceId is not null ? facts.GetValueOrDefault(record.PlaceId) : null;
            int? distance = previous?.Latitude is { } pLat && previous.Longitude is { } pLng && f?.Latitude is { } lat && f.Longitude is { } lng
                ? (int)Math.Round(DistanceMeters(pLat, pLng, lat, lng))
                : null;
            items[n] = items[n] with
            {
                Place = new PlanStepPlace(record.PlaceName, record.PlaceKind ?? GuessKind(f?.Category) ?? GuessFoodFromWords($"{record.Title} {record.PlaceName}"), record.PlaceId,
                    PlaceUrl(record.PlaceId, record.PlaceName)!, DirectionsUrl(record.PlaceId, record.PlaceName), f, distance),
            };
            if (f?.Latitude is not null)
            {
                previous = f;
            }
        }

        return new PlanDetails(Summary(plan, time.GetUtcNow()), plan.Notes, plan.BudgetAmount, items, plan.ShareToken,
            TotalMinutes(plan, ordered), RouteUrl(ordered));
    }

    private static PlanSummary Summary(PlanRecord plan, DateTimeOffset now)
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
            plan.UpdatedAt,
            plan.StartTime,
            plan.EndTime,
            plan.Area,
            plan.Guests,
            [.. ordered.Where(i => i.PlaceName is not null).Select(i => i.PlaceName!).Distinct()],
            ordered.FirstOrDefault(i => i.ItemType == PlanItemType.Experience)?.ReferenceId);
    }

    private static PlanItemRecord? NextItem(PlanRecord plan, DateTimeOffset now) =>
        plan.Items.Where(i => i.StartsAtUtc >= now).OrderBy(i => i.StartsAtUtc).FirstOrDefault();

    /// <summary>Upcoming = scheduled and not over in the plan's own time zone; past = done, cancelled or over.</summary>
    private static PlanView Classify(PlanRecord plan, DateTimeOffset now)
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

    private static string Range(PlanRecord plan) =>
        plan.EndDate is { } end && end != plan.StartDate ? $"{plan.StartDate:d MMM} to {end:d MMM}" : $"{plan.StartDate:d MMM}";

    private static Result<T> Fail<T>(string field, string error) => Result<T>.Fail(Outcome.Invalid, field, error);

    /// <summary>
    /// A Google Maps link for a step's place: by place id when we have one (exact), otherwise a search by name. Built from
    /// what we store; no provider content is kept.
    /// </summary>
    internal static string? PlaceUrl(string? placeId, string? placeName) =>
        placeName is null ? null
        : placeId is null ? $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(placeName)}"
        : $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(placeName)}&query_place_id={Uri.EscapeDataString(placeId)}";

    private static (string Field, string Error)? PlaceError(string? placeId, string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > Limits.MaxTitleLength)
        {
            return ("name", $"Give the place a name (up to {Limits.MaxTitleLength} characters).");
        }

        if (!string.IsNullOrWhiteSpace(placeId) && (placeId.Trim().Length > PlanRecord.MaxPlaceIdLength
                || placeId.Trim().Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_')))
        {
            return ("placeId", "That place id isn't valid.");
        }

        return null;
    }

    private static string? Kind(string? kind) =>
        kind?.Trim().ToLowerInvariant() is { } k && PlaceKinds.Contains(k) ? k : null;

    /// <summary>For places saved before kinds existed: a restaurant/café/bar is "restaurant", anything else an activity.</summary>
    private static string? GuessKind(string? category) =>
        category is null ? null
        : new[] { "restaurant", "cafe", "café", "bakery", "bar", "pub", "food", "diner", "bistro", "eatery", "dhaba", "brewery", "dessert", "ice cream", "coffee", "tea" }
            .Any(w => category.Contains(w, StringComparison.OrdinalIgnoreCase)) ? "restaurant" : "activity";

    /// <summary>Without a provider type: "restaurant" when the step's own words say food ("Dinner…", "…Kitchen"), else unknown.</summary>
    private static string? GuessFoodFromWords(string text) =>
        System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(dinner|lunch|brunch|breakfast|food|restaurant|kitchen|cafe|café|bistro|grill|biryani|pizza|dessert|coffee)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? "restaurant" : null;

    private async Task<Dictionary<string, PlanPlaceFacts?>> PlaceFactsAsync(IEnumerable<string> placeIds, CancellationToken ct)
    {
        var result = new Dictionary<string, PlanPlaceFacts?>();
        foreach (var id in placeIds.Take(limits.Value.MaxItemsPerPlan))
        {
            result[id] = await cache.GetOrCreateAsync($"plan-place:{id}", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = PlaceFactsLifetime;
                try
                {
                    return await places.GetPlaceAsync(id, ct) is { } p
                        ? new PlanPlaceFacts(p.Category, p.Rating, p.RatingCount, p.PriceLevel, p.Latitude, p.Longitude, p.Address,
                            p.AvailabilityStatus switch { AvailabilityStatus.Open => true, AvailabilityStatus.Closed => false, _ => null },
                            p.Photo?.Name,
                            p.WebsiteUrl)
                        : null;
                }
                catch (Exception) when (!ct.IsCancellationRequested)
                {
                    // Provider outage: the plan still shows, with the names and links we keep.
                    return null;
                }
            });
        }

        return result;
    }

    /// <summary>
    /// The plan's length in minutes: the event's own start and end when set, otherwise from the first timed step's start to the
    /// last timed step's end (or start). Null when there isn't enough to say.
    /// </summary>
    private static int? TotalMinutes(PlanRecord plan, IReadOnlyList<PlanItemRecord> ordered)
    {
        if (plan.StartTime is { } start && plan.EndTime is { } end && plan.StartDate is { } first)
        {
            var span = (plan.EndDate ?? first).ToDateTime(end) - first.ToDateTime(start);
            return span > TimeSpan.Zero ? (int)span.TotalMinutes : null;
        }

        var timed = ordered.Where(i => i.StartsAtUtc is not null).ToList();
        if (timed.Count == 0)
        {
            return null;
        }

        var from = timed.Min(i => i.StartsAtUtc!.Value);
        var to = timed.Max(i => i.EndsAtUtc ?? i.StartsAtUtc!.Value);
        return to > from ? (int)(to - from).TotalMinutes : null;
    }

    /// <summary>Google Maps directions through every step's place in order (origin = first, destination = last), or null.</summary>
    private static string? RouteUrl(IReadOnlyList<PlanItemRecord> ordered)
    {
        var stops = ordered.Where(i => i.PlaceName is not null).ToList();
        if (stops.Count < 2)
        {
            return null;
        }

        static string Q(string s) => Uri.EscapeDataString(s);
        var first = stops[0];
        var last = stops[^1];
        var url = $"https://www.google.com/maps/dir/?api=1&origin={Q(first.PlaceName!)}&destination={Q(last.PlaceName!)}";
        if (first.PlaceId is not null)
        {
            url += $"&origin_place_id={Q(first.PlaceId)}";
        }

        if (last.PlaceId is not null)
        {
            url += $"&destination_place_id={Q(last.PlaceId)}";
        }

        var middle = stops.Skip(1).Take(stops.Count - 2).Take(8).ToList();
        if (middle.Count > 0)
        {
            url += $"&waypoints={Q(string.Join('|', middle.Select(s => s.PlaceName!)))}";
            if (middle.All(s => s.PlaceId is not null))
            {
                url += $"&waypoint_place_ids={Q(string.Join('|', middle.Select(s => s.PlaceId!)))}";
            }
        }

        return url;
    }

    /// <summary>Turn-by-turn directions to one place from wherever the viewer is.</summary>
    internal static string DirectionsUrl(string? placeId, string placeName) =>
        $"https://www.google.com/maps/dir/?api=1&destination={Uri.EscapeDataString(placeName)}" +
        (placeId is null ? "" : $"&destination_place_id={Uri.EscapeDataString(placeId)}");

    private static double DistanceMeters(double lat1, double lng1, double lat2, double lng2)
    {
        static double Rad(double d) => d * Math.PI / 180;
        var a = Math.Pow(Math.Sin(Rad(lat2 - lat1) / 2), 2) + (Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Pow(Math.Sin(Rad(lng2 - lng1) / 2), 2));
        return 2 * 6_371_000 * Math.Asin(Math.Sqrt(a));
    }

    private static string? AreaError(string? area) =>
        area is not null && (area.Trim().Length > PlanRecord.MaxAreaLength || area.Any(char.IsControl))
            ? $"The area can be at most {PlanRecord.MaxAreaLength} characters."
            : null;

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
