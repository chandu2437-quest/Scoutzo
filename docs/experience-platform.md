# Experience Discovery & Planning Platform — Coding Context v1

## Product vision
A website for people to discover, save, organize, and schedule experiences for after work, weekends, stay-in evenings, special occasions, and vacations. The product should answer 'What should I do?' and help turn ideas into plans. Initially target US and India, with localization later.

## User journey
1. Select occasion: After Work, Weekend, Vacation, Stay In, Special Occasion.
2. Ask occasion-specific preferences: date/time or flexibility, location, group, total budget and currency, interests, travel radius, accessibility/preferences where relevant.
3. Retrieve real candidates and rank them; explain why each matches. Display source, pricing caveats, and availability freshness. Never fabricate venue hours, booking availability, OTT licensing, or prices.
4. Save an experience to a wishlist or collection.
5. Create a plan, add/reorder experiences, assign times, notes and estimated costs; save as draft or scheduled.
6. See upcoming and draft plans in My Plans. Optionally share a read-only link later.
7. Mark completed and optionally rate; improve future suggestions with consent.

## MVP scope
- Responsive web app and authentication
- Occasion-driven preference wizard
- Experience browse/search/filter with seeded demo data first
- Save/unsave and collections
- Create/edit/delete plans and plan items; draft/scheduled/completed status
- My Plans dashboard and simple reminders (email later)
- Rule-based recommendations with explicit scoring, no LLM dependency for core flow
- Basic feedback and profile preferences

## Out of scope for MVP
Paid subscriptions, in-app booking/payment, AI autonomous agents, group voting, calendar write-back, dynamic travel optimization, user-generated public reviews, real-time OTT availability without licensed data.

## Technology
Frontend: Next.js (App Router), React, TypeScript, Tailwind CSS.
Backend: ASP.NET Core Web API (.NET 10), C#, EF Core.
Database: SQL Server. Auth: ASP.NET Core Identity with secure HTTP-only cookies and CSRF protection for cookie-authenticated mutations. Hosting: Azure later. OpenAPI and structured logging. Start as a modular monolith.

## Suggested repository layout
```
experience-platform/
  apps/web/                 # Next.js app
  src/Experience.Api/       # .NET API
  src/Experience.Domain/    # Entities and rules
  src/Experience.Application/ # Use cases, DTOs, interfaces
  src/Experience.Infrastructure/ # EF Core, external APIs
  tests/Experience.Tests/
  docs/
```

## Initial data model
- User (Identity user)
- Experience: Id, Title, Description, Category, Latitude?, Longitude?, LocationName?, CountryCode?, PriceMin?, PriceMax?, Currency?, DurationMinutes?, SourceProvider?, SourceExternalId?, SourceUpdatedAt?, IsPublished
- Occasion: enum or lookup (AfterWork, Weekend, Vacation, StayIn, SpecialOccasion)
- Collection: Id, UserId, Name, CreatedAt
- CollectionItem: CollectionId, ExperienceId, AddedAt (unique composite key)
- Plan: Id, UserId, Title, Occasion, Status (Draft/Scheduled/Completed/Cancelled), StartDate?, EndDate?, TimeZoneId, BudgetAmount?, Currency, CreatedAt, UpdatedAt
- PlanItem: Id, PlanId, ExperienceId?, CustomTitle?, StartAt?, EndAt?, SortOrder, EstimatedCost?, Notes, unique PlanId+SortOrder or transactional reorder
- PreferenceProfile: UserId, InterestTags, TypicalRadius, DefaultCurrency, UpdatedAt
- ExperienceFeedback: Id, UserId, ExperienceId, PlanId?, Rating?, CompletedAt?, Notes?

Use UTC instants for concrete schedule timestamps and store IANA timezone separately. Validate that plan items belong to the requesting user's plan. Use decimal for money and ISO 4217 currency codes. Store externally sourced content under provider licensing terms.

## Suggested API endpoints
- GET /api/occasions
- POST /api/discovery/recommendations (occasion, location, date window, budget, interests, group size, radius)
- GET /api/experiences?category=&search=&page=
- GET /api/experiences/{id}
- GET/POST /api/collections
- POST /api/collections/{id}/items
- DELETE /api/collections/{id}/items/{experienceId}
- GET/POST /api/plans
- GET/PATCH/DELETE /api/plans/{id}
- POST /api/plans/{id}/items
- PATCH/DELETE /api/plans/{id}/items/{itemId}
- GET /api/me/dashboard
- POST /api/feedback

All personal endpoints require authentication and server-side ownership checks. Use pagination, validation, rate limits, and consistent problem-details errors.

## Recommendation scoring (MVP)
Filter hard constraints (region, budget, category, known operating constraints) then score candidates on interests (35%), occasion fit (25%), distance (15%), cost fit (15%), and saved/feedback preferences (10%). Missing information must not be treated as confirmed compatibility. Return `matchReasons` for each recommendation. Start with deterministic rules and tune using real engagement.

## Web pages
- `/` landing page: 'Make your free time count' and occasion selection
- `/discover/[occasion]` dynamic preference wizard
- `/results` recommendation cards and save/add-to-plan actions
- `/experiences/[id]` details
- `/saved` collections and saved items
- `/plans` upcoming/draft plans
- `/plans/[id]` plan editor, date/time assignment, item reorder
- `/login`, `/register`, `/settings`

## Monetization roadmap
Free discovery, saving and basic planning. Later test a paid Plus tier for advanced AI itineraries, increased planning limits, calendar integrations, collaboration, and ad-free browsing. Consider one-time vacation planning passes. Affiliate links and sponsored listings must be clearly labeled. Do not assume users generate revenue simply by spending time.

## External data roadmap
TMDB for movie metadata subject to its terms; a properly licensed source for streaming provider availability; a licensed places API for restaurants and attractions. Normalize provider data, record freshness, and cache within permitted terms. Start with seed data and mocked adapters so MVP is functional without API keys.

## First 4 implementation milestones
1. Scaffold solution, SQL Server EF migrations, Identity, health endpoint, CI, and seed experiences.
2. Occasion wizard + recommendation API + results cards.
3. Collections + save/unsave + plan CRUD and plan-item editing.
4. My Plans dashboard, timezone-safe scheduling, basic feedback, tests, accessibility, deployment preview.

## First coding prompt
'Create a .NET 10 modular-monolith Web API solution with Experience.Api, Experience.Domain, Experience.Application, Experience.Infrastructure and xUnit tests. Use EF Core SQL Server, ASP.NET Core Identity, OpenAPI, dependency injection, DTO validation, and seed data. Implement Experience, Plan, PlanItem, Collection, and CollectionItem with migrations and authenticated CRUD endpoints. Include ownership authorization, pagination, ProblemDetails, integration tests, README setup instructions, and no placeholder security. Then scaffold a Next.js TypeScript Tailwind frontend with occasion selection and dynamic discovery wizard. Deliver working code in small, testable increments.'

## Success measures
Visitor-to-recommendation rate, recommendation-to-save rate, first-plan creation, weekly returning planners, plan completion, 4-week retention, and infrastructure/AI cost per active planner. Prioritize useful plans over screen time.
