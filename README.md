# Travel Agency API

[![CI](https://github.com/ARJ-Code/Travel-Agency/actions/workflows/ci.yml/badge.svg?branch=develop)](https://github.com/ARJ-Code/Travel-Agency/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

Backend of a platform where travel agencies publish hotel, flight and excursion offers, bundle them
into packages, and sell them to tourists online or at the counter. It is an ASP.NET Core Web API on
PostgreSQL with JWT auth by role, OData queries, and integration tests against a real database.

The React client lives in [Travel-Agency-Client](https://github.com/ARJ-Code/Travel-Agency-Client)
(a submodule of this repository).

## Features

- **Five kinds of users**: the admin and employees of the app, which manage the catalog (cities,
  tourist places, hotels, flights, excursions, facilities); the admin, managers and employees of
  each agency; and tourists.
- **Offers and packages**: agencies publish offers with availability, price and dates. Every offer
  is also sold alone as a single offer package, and packages bundle several offers with a discount.
- **Reserves without overselling**: a reserve is one transaction that locks its offers
  (`SELECT ... FOR UPDATE`) before counting the places taken. Concurrent reserves for the last
  places can never sell more than the availability, and a test runs them in parallel to prove it.
- **Online and counter sales**: tourists pay online, and agency employees sell tickets for their
  agency's offers.
- **Reactions**: tourists like or dislike offers.
- **Queries with OData**: `$filter`, `$orderby`, `$select`, `$expand` and paginated lists
  (`$top`, `$skip`, total count in `X-Total-Count`).

## Architecture

```mermaid
flowchart LR
    client[React client] -->|HTTP + JWT| api

    subgraph api[TravelAgency.Api]
        controllers[Controllers<br/>auth, validation, OData,<br/>HTTP contract]
    end

    controllers -->|reads| queries[IQueryEntity&lt;T&gt;<br/>what each user can see]
    controllers -->|writes| logic[TravelAgency.Logic<br/>services: business rules,<br/>permissions, transactions]
    queries --> db[(PostgreSQL)]
    logic --> data[TravelAgency.DataBase<br/>EF Core context,<br/>configurations, migrations]
    data --> db
    logic --> domain[TravelAgency.Domain<br/>entities]
    data --> domain
```

| Project | Responsibility |
|---|---|
| `TravelAgency.Api` | Controllers, JWT authentication and role policies, request validation, OData, ProblemDetails, OpenAPI, health checks |
| `TravelAgency.Logic` | Services (writes): business rules, permissions by role, transactions; request DTOs and their validators |
| `TravelAgency.DataBase` | EF Core context, Fluent API configurations, migrations, and the queries (reads) scoped to each user |
| `TravelAgency.Domain` | Entities: agencies, offers (TPH), packages, reserves and payments, catalog, users |
| `TravelAgency.Core` | Shared types: `ApiResponse`, roles, policies, enums |
| `TravelAgency.Seed` | Console app that migrates the database and loads test data |
| `TravelAgency.Tests` | Integration tests through HTTP on PostgreSQL in Testcontainers |

### Design decisions

- **Reads and writes take different paths.** Reads go through `IQueryEntity<T>`, which returns the
  `IQueryable` that a user may see (a tourist only their reserves, an agency only its own). OData
  composes on top of it, so filters and pages run in SQL. Writes go through services that return a
  result instead of throwing, and the controllers turn that result into HTTP.
- **Concurrency is handled in the database.** Availability is checked inside the transaction, after
  locking the offers in a fixed order (by id) so that two packages sharing offers cannot deadlock.
  Availability is counted with a query, not from rows loaded before the lock.
- **Queries cannot leak private data.** OData lets a client expand any navigation, so the API
  checks every `$select`/`$expand`: reserves, the users of an agency and the tourist of a reaction
  cannot be expanded, a user only travels with an explicit `$select`, and the password hash never
  leaves the server. Offers keep a `reserved` counter, updated inside the reserve transaction, so
  availability is public without exposing the reserves.
- **A standard HTTP contract.** 200, 201 and 204 for success; errors as RFC 9457 ProblemDetails with
  the message in `detail` and validation errors by field; 401 only for a missing or invalid token,
  403 for an authenticated user without permission.
- **Tests run against the real database.** Locks, transactions, unique indexes and OData translation
  only behave as in production on PostgreSQL, so the tests use Testcontainers instead of an
  in-memory provider. Every test creates its own data, so they share one database without cleanup.

## Getting started

Requirements: Docker. For development without Docker: the .NET 10 SDK and PostgreSQL.

```sh
git clone --recurse-submodules https://github.com/ARJ-Code/Travel-Agency.git
cd Travel-Agency
docker compose up
```

This starts PostgreSQL, migrates and seeds the database, and starts the API at
`http://localhost:5000`:

- API reference (Scalar): <http://localhost:5000/scalar>
- OpenAPI document: <http://localhost:5000/openapi/v1.json>
- Health: <http://localhost:5000/health>

Log in as the app admin with `admin@travelagency.com` / `admin` (the defaults of
`docker-compose.yml`), or as one of the agencies and tourists of
`TravelAgency.Seed/Data/Users`.

### Demo data

`docker compose up` also loads the demo data (`SEED_DEMO=false docker compose up` skips it;
without Docker, `make seed-demo`): seven agencies in every state, their users, 45 tourists, offers
and packages over the last 12 months and the next 3, and a year of counter and online sales with
cancellations, refunds, registration fees, commissions and monthly settlements. Every date is
relative to the day it runs, the random seed is fixed, and it does nothing when the demo already
exists. Every demo user logs in with the password `demo1234`:

| User | Role | What they see |
|---|---|---|
| `admin@travelagency.com` (`admin`) | App admin | The app dashboard (sales, fees, agency ranking, pending work: Blue Lagoon to approve, Old World's payout account to verify, Reef & Savanna's settlement request, payouts to transfer), every agency and user, the audit log, settlements |
| `support@travelagency.demo` | App employee | The same lists and dashboard, without the actions reserved to the admin |
| `admin@summittrails.demo` | Agency admin | Summit Trails: the biggest agency, mostly online, with its own cancellation policy; its dashboard, balance, paid and pending payouts. `ryan@` is its manager, `maya@` and `luis@` its employees, and `kevin@` left in the middle of the year (inactive) |
| `admin@reefsavanna.demo` | Agency admin | Reef & Savanna Tours: joined 10 months ago, asked for an early settlement |
| `admin@oldworld.demo` | Agency admin | Old World Journeys: sells at its counters, so it owes its commissions (paid and pending charges); its payout account is not verified |
| `admin@harborline.demo` | Agency admin | Harbor Line Travel: sold until the app deactivated it three months ago (its users cannot log in) |
| `admin@sunrisetours.demo` | Agency admin | Sunrise Tours: approved, the registration fee still to pay |
| `admin@bluelagoon.demo` | Agency admin | Blue Lagoon Voyages: waiting for the review, read only |
| `admin@atlasgetaways.demo` | Agency admin | Atlas Getaways: rejected, can send new documents |
| `tourist@travelagency.demo` | Tourist | A frequent traveler with saved travelers, past and upcoming reserves, cancellations and receipts |

The online payments of the demo are not in Stripe (`pi_demo_...`): cancelling one of them with a
refund fails at Stripe. New reserves, fees and settlements paid from the app work as usual.

### Without Docker

```sh
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=travel_agency;Username=travel_agency;Password=travel_agency" --project TravelAgency.Api
dotnet user-secrets set "Jwt:Key" "<at least 64 random characters>" --project TravelAgency.Api
make db      # apply the migrations
make seed    # optional: test data (make seed-demo: also the demo data)
make dev     # run the API
```

### Configuration

Read from `appsettings.json`, `appsettings.{Environment}.json`, user secrets (Development) and
environment variables (`Section__Key`).

| Key | Description |
|---|---|
| `ConnectionStrings:DefaultConnection` | PostgreSQL connection string |
| `Jwt:Key` | Signing key of the tokens (HS512): at least 64 bytes |
| `Jwt:Issuer`, `Jwt:Audience` | Issuer and audience of the tokens |
| `Admin:User`, `Admin:Password` | Credentials of the app admin |
| `Cloudinary:Cloud`, `Cloudinary:ApiKey`, `Cloudinary:ApiSecret` | Image storage, and the documents of the agencies (private raw files) |
| `Cors:Origins` | Origins of the client (default `http://localhost:3000`) |
| `Stripe:SecretKey`, `Stripe:PublishableKey` | Online payments with Stripe (`sk_test_...`/`pk_test_...` in development). Without them the API starts, but online payments answer 400 |
| `Stripe:WebhookSecret` | Signing secret (`whsec_...`) of the webhook `POST /webhooks/stripe`. Locally: `stripe listen --forward-to localhost:5080/webhooks/stripe` prints it |

## API

Every endpoint is documented at `/scalar`. The contract that clients rely on:

| | |
|---|---|
| Read | `200` with the value (an array for lists) |
| Create | `201` with `{ "id": "..." }` |
| Update, delete | `204` |
| Error | ProblemDetails (`application/problem+json`): `{ status, title, detail, errors? }` |
| Pages | Lists return 50 elements without `$top`; `$top` up to 100; `$count=true` puts the total in `X-Total-Count` |
| Auth | `POST /auth/login` returns a JWT; send it as `Authorization: Bearer <token>` |

```sh
# the first 10 hotel offers that cost less than 200, cheapest first, with the total
curl -i "http://localhost:5000/HotelOffer?\$filter=price lt 200&\$orderby=price&\$top=10&\$count=true"
```

## Tests

```sh
dotnet test    # needs Docker: PostgreSQL 16 runs in Testcontainers
```

They cover registration and login, tokens, permissions by role, reactions, offers and their
packages, reserves (including concurrent reserves for the last places), validation, pagination,
the HTTP contract, CORS, OpenAPI and health.

## Developing with Claude Code and Codex

Both agents use the [shared project guide](AGENTS.md#working-with-claude-code-and-codex) for task ownership, handoffs, review and local verification.

## CI/CD

- `develop` is the working branch and `main` only receives releases.
- **CI** (`.github/workflows/ci.yml`) builds and tests the solution and builds the Docker image on
  every push and pull request.
- **Release** (`.github/workflows/release.yml`): every version merged into `main` publishes the
  image `ghcr.io/arj-code/travel-agency-api:X.Y.Z` and the GitHub release with its notes from
  [CHANGELOG.md](CHANGELOG.md). `scripts/release.sh <major|minor|patch>` prepares and merges it.

## Authors

- Raudel Alejandro Gómez Molina ([@raudel25](https://github.com/raudel25))
- Alex Sierra Alcalá ([@alexsierra45](https://github.com/alexsierra45))

Started in 2023 as a university project at MatCom (University of Havana); since then migrated to
.NET 10 and PostgreSQL, secured, tested and documented.

## License

[MIT](LICENSE)
