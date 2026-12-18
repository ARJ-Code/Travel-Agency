# Travel-Agency

Backend of a travel agency platform: agencies publish hotel, flight and
excursion offers and packages; tourists and agency employees book them.
ASP.NET Core Web API with EF Core on PostgreSQL, OData queries and JWT auth.
The React client is the submodule `Travel-Agency-Client`
(https://github.com/ARJ-Code/Travel-Agency-Client), with its own repository.

## Working with Claude Code and Codex

Read [HANDOFF.md](HANDOFF.md) when starting or resuming work. Match the branch
and checkpoint against `git status --short --branch` and the current diff.
Before pausing mid-task or switching agents, update the entry for your branch
with the goal, last completed step, uncommitted files, checks and results,
blockers, and the first concrete action to take next. Keep other active branch
entries intact. Commit the handoff on the task branch for a remote session,
and identify any work that still exists only in the local checkout. Remove
completed entries once their outcome is recorded in the PR. Keep credentials
and customer data out of the handoff.

Use either agent for implementation or review. For a single change, give the
implementer the goal and an observable acceptance criterion. Start by checking
`git status --short --branch` and the existing diff so ongoing work is preserved.

- **Sequential work.** One agent edits the feature branch. Hand the diff to the
  other agent for review against the acceptance criterion and the affected tests.
  For committed work on a feature branch, review `git diff develop...HEAD`.
  For local work, also inspect `git diff HEAD` and new files from `git status`.
- **Parallel work.** Split independent tasks by responsibility. From the backend
  root, create a separate checkout per task, for example
  `git worktree add -b feature/offer-filter ../travel-offer-filter develop`.
  Start each session in its assigned checkout. Give one agent ownership of any
  shared EF model snapshot, API contract or migration sequence. Integrate dependent
  changes in order and test the combined result.
- **Handoff.** Include the branch and commit (or identify uncommitted files),
  goal, changed behavior, checks run and their results, and any open question.
  The reviewer reports findings with file references and a verification step.
  The implementer addresses findings and reruns affected checks.
- **Verification.** For backend changes, mirror CI with the commands below.
  The test suite requires a running Docker daemon. Record any skipped check
  and its reason in the handoff. CI also builds the API Docker image.

```sh
dotnet restore TravelAgency.sln
dotnet build TravelAgency.sln --no-restore -c Release
dotnet test TravelAgency.sln --no-build -c Release
```

## Commands

```sh
dotnet build                     # build the solution
dotnet test                      # integration tests (need Docker: PostgreSQL in Testcontainers)
make dev                         # run the API (TravelAgency.Api)
make db                          # apply the EF Core migrations
make migrate name=<Name>         # add a migration in TravelAgency.DataBase
make seed                        # migrate and seed the database with test data
make seed-demo                   # also the demo data (a year of sales; users in the README)
make client                      # run the React client (submodule)
# with the API running: http://localhost:5000/scalar (API reference), /openapi/v1.json, /health
docker compose up                # PostgreSQL, seed and the API on http://localhost:5000
```

## Layout

```
TravelAgency.Core/        ApiResponse, Entity, UserBasic, Roles, Policies, enums
TravelAgency.Domain/      entities: Agency, City, Offers, Packages, Payments (reserves), Services, Users
TravelAgency.DataBase/    TravelAgencyContext, Configurations (Fluent API), Migrations,
                           Queries (IQueryEntity<T>: what each user can read)
TravelAgency.Logic/       services (commands): Auth, Offers, Packages, Reserves, Services,
                           Agencies (registration, review, profile, fee), Images (Cloudinary), Reactions;
                           Request/Response DTOs; SecurityService (JWT, hashing)
TravelAgency.Api/         controllers (TravelAgencyController base), Program.Services.cs (DI,
                           auth, OData EDM model, policies)
TravelAgency.Seed/        console app that migrates and seeds from Data/*.json
TravelAgency.Tests/       integration tests: ApiFactory (the API on PostgreSQL 16 in Testcontainers),
                           Scenario (builds users, offers and reserves through the API)
```

Reads go through `IQueryEntity<T>` and are exposed with OData
(`OdataResponse` in `TravelAgencyController`); writes go through the
services of `TravelAgency.Logic`, which return `ApiResponse` /
`ApiResponse<T>` and the controllers turn them into HTTP: `ToResponse`
(200 with the value, 204 without one) or `ToCreated` (201), and errors as
ProblemDetails with the message in `detail`. Services answer `BadRequest`,
`NotFound`, `Forbidden` (an authenticated user without permission) or
`Conflict`; 401 is left to the JWT middleware. `OdataResponse` refuses queries that expose private data (`HiddenData`):
navigations in `HiddenNavigations` cannot be expanded and users only travel
with an explicit `$select`, never the password; a new navigation to private
data goes there, with a test in `PrivacyTests`. The users of an agency that is not approved yet
only read: `AgencyApprovalFilter` answers 403 to every other request of
theirs, except the actions marked `[AllowUnapprovedAgency]` (their account,
the profile and documents of the agency). OData lists are paginated
(`DefaultPageSize` 50, `$top` up to `MaxPageSize` 100, total in the
`X-Total-Count` header with `$count=true`). The client
(`Travel-Agency-Client`) depends on this contract: tell it about changes.
Every entity exposed with OData must have its query registered in
`AddAllServices`. A list exports itself as CSV/Excel with an `export` action
that calls `ExportResponse` (same query, permissions and privacy). The
dashboards (`/dashboard/agency`, `/dashboard/app`) are SQL aggregations in
`TravelAgency.DataBase/Dashboards`; their money comes from `LedgerEntries`.

## Configuration and secrets

- Never commit secrets: connection strings, `Jwt:Key`, `Admin:Password`,
  Cloudinary keys. Locally they go in `dotnet user-secrets` or the ignored
  `appsettings.Development.json`; in deployments, environment variables
  (`ConnectionStrings__DefaultConnection`, `Jwt__Key`...).
- `Jwt:Key` must have at least 64 bytes: tokens are signed with HS512.
- Before committing, check the diff for credentials.

## Branches, CI and releases

- `develop` is the working branch. `main` only receives releases. Larger
  changes go in feature branches merged into `develop`.
- `.github/workflows/ci.yml`: restore, build and tests of the solution, and
  the Docker image of the API, on every push (except `main`) and on every
  pull request. It is also called by the release workflow.
- `.github/workflows/codeql.yml`: static analysis of the C# code (alerts in the
  Security tab). `.github/dependabot.yml`: weekly update pull requests to
  `develop`; Microsoft packages stay on 10.0.x.
- `.github/workflows/release.yml`: on every push to `main`, if the version in
  `Directory.Build.props` has no tag yet, it runs CI, pushes the API image to
  `ghcr.io/arj-code/travel-agency-api` (`X.Y.Z` and `latest`) and publishes
  the GitHub release `vX.Y.Z` with the notes of that version from
  `CHANGELOG.md`.
- To release, use the `/release` skill (`.claude/skills/release/`) or
  `scripts/release.sh <major|minor|patch|X.Y.Z> [--dry-run]` from a clean
  `develop` in sync with origin. The script bumps the version, dates the
  changelog, runs the tests, merges `develop` into `main` and pushes both.
  Always confirm with the user before running it without `--dry-run`.
- Keep `## [Unreleased]` in `CHANGELOG.md` up to date as changes land: it
  becomes the release notes.

## Conventions

- Code, identifiers, comments, commit messages and docs in English.
- The API speaks English (default) and Spanish, chosen by `Accept-Language`
  (or `?culture=es`). Messages of `ApiResponse` are never literals: each one
  is a key in `TravelAgency.Core/Resources/Messages.resx` and
  `Messages.es.resx` (both, `LocalizationTests` checks it) and a property of
  `Messages`, e.g. `new NotFound(Messages.PackageNotFound)`. They are plain
  sentences without a final period. A new field of a request gets its name
  in both files (`Field<Name>`) for the validation messages.
- Every change of business rules (availability, permissions by role,
  validations) gets a test, plus one for the valid case. Tests go through
  the HTTP API (`Scenario`) and share one database, so each test creates its
  own data with unique names (`Scenario.Unique`) and never assumes it is
  empty.
- Controllers get the user with `CurrentUser` (claims already validated by
  the JWT middleware); never decode the Authorization header by hand.
- The shape of a request (required fields, lengths, ranges) is validated in
  `TravelAgency.Logic/Validation` (FluentValidation, applied to every action
  by `ValidationFilter`); rules that need the database stay in the services.
  A new request type gets its validator and a test.
- Log business events with structured parameters
  (`LogInformation("Reserve {ReserveId} ...", id)`), never passwords, tokens
  or credit cards.
- Operations that save more than once (reserves, offers with their package)
  run in a transaction.
- Schema changes go through a new EF Core migration; never edit a migration
  that is already on `main`.
- Commit messages are short and lowercase, describing the change.
- Record user-visible changes (endpoints, behavior, configuration) in
  `CHANGELOG.md`.
