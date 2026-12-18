# Changelog

All notable changes to this project are documented here. The format is based
on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project
follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [3.0.0] - 2026-12-17

### Added

- Agency managers and admins can republish dated offers with `POST /HotelOffer/{id}/republish`
  (also FlightOffer and ExcursionOffer), supplying startDate, endDate and optional price and availability.
  `POST /Package/{id}/republish` copies a bundle and its dated offers with one shared date offset,
  taking startDate and optional availabilities keyed by source offer ID. Editions can share names.
- Public `GET /search` lists bookable offers and packages. Filter by city,
  country code, travel dates, price, available places, type or text. Sort by
  price, first travel date or popularity (likes minus dislikes). Pagination
  accepts `$skip`, `$top` and `$count=true` for the total count header. Invalid filters
  answer 400 with localized validation messages per field.
- Agency dashboard (`AdminAgency`, `ManagerAgency`; employees get 403; app users pass `agencyId`):
  `GET /dashboard/agency/summary` (confirmed reserves, people, sales, refunds, revenue at the counter
  and online, commission, net revenue, average ticket, and the previous period),
  `/sales-over-time?interval=day|week|month` (by channel, in `Platform:TimeZone`), `/top-packages`,
  `/top-offers` (`orderBy=revenue|reserves`, `top` up to 50, with the places left) and `/employees`
  (counter sales of each user). Every endpoint takes `from`/`to` (the last 30 days by default).
  Money comes from the balance movements, so it is net of refunds.
- App dashboard (`AdminApp`, `EmployeeApp`): `GET /dashboard/app/summary` (agencies by state, users
  by role, registrations, active offers and packages, platform sales and revenue: commissions plus
  fees), `/fees`, `/agencies` (ranking), `/activity` (registrations, reserves and revenue over time),
  `/pending` (approvals oldest first, payout accounts to verify, settlement requests, payouts and
  overdue charges) and `/catalog` (hotels, excursions and flights in the most active offers).
- Exports as CSV or Excel: `GET {list}/export?format=csv|xlsx&delimiter=,|;` with the current query
  of the table (`$filter`, `$orderby`, `$select`, `$expand`, and the page of `$top`/`$skip` when they
  come; without them every row of the filter) for `ReserveTicket`, `ReserveTourist`, the offers,
  `Package`, the catalog (`Hotel`, `Excursion`, `Flight`, `City`, `TouristPlace`, `TouristActivity`,
  `Facility`), `Traveler`, `AdminUser`, `AdminAgency`, `UserAgency`, `AdminAudit`, `Settlement` and
  `Ledger`, with the permissions and privacy of each list; `/export` of the dashboards; and
  `GET ReserveTicket/{id}/people/export` (also `ReserveTourist`) with the people of a reserve. UTF-8 with BOM, RFC 4180, amounts with 2 decimals, headers in the language of the
  request, up to `Export:MaxRows` rows (50 000; over it 400). Exports of users and reserves go to the
  audit log (`ListExported`). CORS exposes `Content-Disposition`.

- Demo data (#21): `TravelAgency.Seed --demo` (or `Seed__Demo=true`; `make seed-demo`, and by
  default in `docker compose up`, `SEED_DEMO=false` to skip it) loads seven agencies in every state
  with their users, tourists with saved travelers, open offers and monthly republished editions over
  the last 12 months and the next 3, and a year of counter and online sales with cancellations,
  refunds, fees, commissions and monthly settlements. Deterministic and idempotent; every demo user
  logs in with `demo1234` (see the README). The seed exits with code 1 when it fails.

- Countries of ISO 3166-1 as a read-only catalog (249, from Unicode CLDR,
  seeded by the migrations): `GET /Country` (OData, every country in one page,
  up to `$top=300`) and `GET /Country/{code}`, each with `code` (alpha-2),
  `code3`, `nameEn`, `nameEs` and `currency` (ISO 4217, null for none).
- The admin of an agency manages its managers and employees:
  `PATCH /UserAgency/{id}/activation` (`isActive`), `PUT /UserAgency/{id}`
  (`name`, `email`, `role`: `EmployeeAgency` or `ManagerAgency`) and
  `POST /UserAgency/{id}/password` (`password`), all 204. Only the users of
  its own agency and never itself (403 for another agency, 400 to switch
  itself, 409 for an email taken); a new email, role or password ends the
  sessions of the user, and every change goes to the audit log of the
  agency. `GET /UserAgency` already gives `isActive` and `createdAt` with
  `$select`.
- Online payments with Stripe (instead of PayPal, without Connect: the
  platform collects every online payment and settles the agencies later).
  Configuration `Stripe:SecretKey`, `Stripe:PublishableKey` and
  `Stripe:WebhookSecret`; `GET /payments/config` gives the client the
  publishable key. `POST /webhooks/stripe` receives the events of Stripe
  (signature verified, each event handled once) and keeps the refunds of the
  payments up to date. Payments have `provider` (`Stripe`, `Counter`),
  `providerPaymentId`, `status`, `refundedAmount` and `paidAt`; the existing
  ones are `Counter` and `Completed`.
- Checkout of a cart: `POST /Checkout` with `items` (`id`, `isSingleOffer`,
  `travelDate`, `people`: positions in `people`), `people` (each a saved
  `travelerId` or a new `identity`, given once for the whole trip),
  `userIdentity` (the payer, the tourist without it), `paymentMethodId` and
  `savePaymentMethod`. Every item is reserved `PendingPayment` in one
  transaction (all fit or none is made; offers of several agencies allowed,
  one currency) and paid with one payment; answers `{ reserveIds, status,
  amount, currency, clientSecret, expiresAt, paymentStatus }`. Any of its
  reserves confirms (`POST /ReserveTourist/{id}/confirm`) or resumes (`GET
  /ReserveTourist/{id}/payment`) the whole payment, and they expire together.
  Reserves have their own `price` (the existing ones get the one of their
  payment): commissions and refunds are per reserve, and cancelling a paid
  item refunds only its part; cancelling a pending one cancels its checkout.
- Saved payment methods: `POST /ReserveTourist` takes `savePaymentMethod`
  (the method is saved in Stripe when the reserve is paid) and
  `paymentMethodId` (a saved method, charged at once). `GET
  /Tourist/me/payment-methods` lists them (`id`, `type`, `label` such as
  `Visa ···· 4242`, `isDefault`), `DELETE /Tourist/me/payment-methods/{id}`
  also detaches it in Stripe and `POST /Tourist/me/payment-methods/{id}/default`
  marks the default one. Only their owner sees and uses them.
- Agencies save payment methods too: `POST /Agency/me/fee/payment` and `POST
  /Agency/me/settlements/{id}/payment` take an optional `{ paymentMethodId,
  savePaymentMethod }` and answer `{ clientSecret, amount, currency, paid }`
  (`paid`: a saved method was charged at once); each call cancels the previous
  pending payment. `GET /Agency/me/payment-methods`, `DELETE
  /Agency/me/payment-methods/{id}` and `POST
  /Agency/me/payment-methods/{id}/default`, for the admin of the agency.
- Registration fee paid with Stripe: an approved agency with a fee only reads
  (403 "The registration fee of the agency is pending") until its
  `AdminAgency` pays it: `POST /Agency/me/fee/payment` answers `{
  clientSecret, amount, currency }` (the fee stored at registration), and
  after paying with Stripe.js `POST /Agency/me/fee/confirm` activates it at
  once and answers the profile (the webhook does it too if the confirmation
  is lost). `feePending` and `feePaidAt` in `GET /Agency/me`, `feePaidAt` in
  `/AdminAgency`, and `feePending`, `registrationFee` and `currency` in the
  login of agency users. An agency without a fee works once approved;
  agencies approved before keep working.
- Cancellations and refunds: every reserve keeps the cancellation policy of
  its agency when it is made (`cancellationPolicy`: steps of `daysBefore` and
  `refundPercent`) and the start of its trip (`startsAt`). `GET
  /Settings/cancellation-policy` is the platform default (100% until 7 days
  before, 50% until 2 days) and `PUT /Agency/me/cancellation-policy`
  (`AdminAgency`, `ManagerAgency`) sets the agency's own (no steps: the
  default). `GET /ReserveTourist/{id}/cancellation` previews the refund;
  `POST /ReserveTourist/{id}/cancel` by the tourist refunds what the policy
  says, and by the agency (`AdminAgency`, `ManagerAgency`) any `amount` up to
  the price (all by default); `POST /ReserveTicket/{id}/cancel` records a
  refund paid at the counter. Online refunds go through Stripe; the places
  return to the offers at once; a second cancellation answers 409; a trip
  that started cannot be cancelled. Reserves gain `cancelledAt`,
  `cancelledById` and `refundAmount`.
- Commissions and settlements with agencies (Stripe without Connect: the
  platform collects every online payment). Every confirmed online sale owes
  the agency its price minus the online commission, every counter sale owes
  the platform the counter commission (lower), and refunds give back the
  commission of the part refunded: OData `/Ledger` (the movements, each with
  its `commissionRate`, `commission` and `net`) and `GET /Agency/me/balance`
  (what is not settled, the settlements to pay or to be paid, `overdue`, the
  payout account and the commissions). `GET`/`PUT /Settings/commission-rates`
  (`online`, `counter`; only `AdminApp` changes them, the counter one lower)
  and `/Settings/commission-rates/history`; until set,
  `Platform:OnlineCommissionRate` (10) and `Platform:CounterCommissionRate`
  (3). Settlements (OData `/Settlement`): monthly (the movements of the months
  that ended, in `Platform:TimeZone`), or when the agency asks (`POST
  /Agency/me/settlements/request`) and the app settles it (`POST
  /AdminAgency/{id}/settlements`). A positive one is `PayoutPending` until the
  app records the transfer to the verified payout account (`POST
  /Settlement/{id}/paid` with its `reference`); a negative one is
  `ChargePending` and the agency pays it with Stripe (`POST
  /Agency/me/settlements/{id}/payment` and `/confirm`, or the webhook): after
  `Platform:SettlementDueDays` (15) the agency only reads until it pays.
  Payout account: `GET`/`PUT /Agency/me/payout-account` (`holder`, `bank`,
  `accountNumber`, `currency`; the admin of the agency changes it with their
  `password`, audited with only its last digits), verified when the holder is
  the legal name of the agency or by the `AdminApp` (`POST
  /AdminAgency/{id}/payout-account/verify`); the app reads it in `GET
  /AdminAgency/{id}/payout-account` and each payout keeps a copy.
  `/AdminAgency` has `payoutAccount` (`None`, `Unverified`, `Verified`) and
  `settlementRequestedAt`, to filter the accounts to verify and the agencies
  that asked to be settled.
- Receipts and tickets (PDF, in the language of the request): `GET
  /ReserveTourist/{id}/receipt` and `GET /ReserveTicket/{id}/receipt` (its
  tourist and its agency; confirmed or cancelled reserves, with the refund),
  `GET /ReserveTourist/{id}/ticket` and `/ReserveTicket/{id}/ticket` (a ticket
  with a QR code of a signed token of the reserve; `.../ticket/token` gives the
  token to a client that draws the QR), `GET /Agency/me/fee/receipt` and `GET
  /Settlement/{id}/receipt`. `POST /tickets/check` (`token`, `checkIn`) by
  the users of the agency of the reserve answers whether the ticket is valid
  (confirmed, trip not ended, not used when checking in), its people and
  `checkedInAt`, and marks it used; a forged or changed token answers 400.

- `Platform:Currency` (`USD` by default): the currency of the platform. Offers,
  packages and payments store it in `currency`, next to every amount.
- Packages expose their `price` (the offers with the discount) in OData, so
  clients read the total instead of calculating it.
- `createdAt` (UTC) on reserves, payments and agencies; the existing rows get
  the moment of the migration.
- `Platform:TimeZone` (`UTC` by default, an IANA id such as
  `America/Havana`): the time zone of the platform, for grouping dates by
  day. The API does not start with an unknown time zone.

- Offers without fixed dates: `startDate` and `endDate` are both sent or
  both left out. An offer without dates is sold until its optional
  `saleUntil`, or always, and its reserves take the date of the trip chosen
  by the tourist (`travelDate`, in the future and not after `saleUntil`);
  a reserve of an offer or package with dates rejects a `travelDate`. A
  package expires when one of its offers does (the first one with dates
  starts, or the sale of one without dates ends), so a package of offers
  without dates and without `saleUntil` never expires.

- Activation instead of deletion: cities, tourist places and activities,
  hotels, flights, excursions, facilities, offers and packages have
  `isActive` (`true` for the existing rows) and `PATCH
  /{Resource}/{id}/activation` with `{ "isActive": bool }`. The catalog is
  switched by the users of the app, offers and packages by the admins and
  managers of their agency (403 otherwise); the package of a single offer
  follows its offer (400). Anonymous users, tourists and other agencies only
  see what can be sold: active offers of active services, and active packages
  whose offers all are; their managers and the users of the app also see the
  inactive ones (`$filter=isActive eq false`). A reserve of anything else is
  rejected with 400 ("The offer is not available", "The package is not
  available"). Deactivating keeps the existing reserves.

- Audit log of the administrative actions: `GET /AdminAudit` (OData,
  paginated; `$orderby=createdAt desc` for the newest first) with when
  (`createdAt`), who (`userId`, `userRole`), the `action`
  (`HotelOfferDeactivated`, `PackageActivated`...), the target (`targetType`,
  `targetId`, `agencyId`) and `data` (JSON with `before` and `after`). Every
  activation change is recorded in the same transaction. The users of the
  app read every entry, the admins and managers of an agency the ones about
  it; anyone else gets 403.

- Users and agencies can be deactivated (`isActive`, `true` for the existing
  ones). An inactive user, or a user of an inactive agency, cannot log in
  (403 "The account is disabled" / "The agency is disabled", only after the
  right password) nor renew, and the tokens they already have stop working:
  401 with the same message in `detail` (within a minute on other instances
  of the API). The offers and packages of an inactive agency are neither
  public nor sold. Users have `createdAt` (the moment of the migration for
  the existing ones).
- Administration of accounts for the users of the app (`AdminApp`,
  `EmployeeApp`; 403 for anyone else): `GET /AdminUser` (OData, paginated)
  lists every user with `id`, `name`, `email`, `role`, `isActive`,
  `createdAt`, `agencyId` and `agencyName` (and, for tourists,
  `identityName`, `identityDocument` and `identityNationality`), never the
  password; `GET
  /AdminAgency` every agency with `isActive`, `createdAt`, `userCount` and
  `offerCount`. `PATCH /AdminUser/{id}/activation` and `PATCH
  /AdminAgency/{id}/activation` with `{ "isActive": bool }`: only `AdminApp`
  switches the users of the app, and nobody switches themselves (400). Every
  change is in the audit log (`UserDeactivated`, `AgencyActivated`...).
- Editing users from the app panel: `PUT /AdminUser/{id}` with `{ name,
  email, role?, userIdentity? }` answers the user as `/AdminUser` lists it,
  and `POST /AdminUser/{id}/password` with `{ password }` sets a new one.
  `AdminApp` edits any user, `EmployeeApp` only tourists and agency users
  (403 for the users of the app). The role changes only between
  `ManagerAgency` and `EmployeeAgency` (400 for the admin of an agency and
  for the others), the identity only of tourists (400 otherwise): the name
  of their own identity is corrected, and another document is 409 if
  another tourist has it or a person with that document has another name.
  A used email is a 409. Every change is in the
  audit log (`UserEdited` with the fields that changed, `UserPasswordSet`
  without data).
- A new email, role or password ends the sessions of the user: their tokens
  answer 401 "The session ended, log in again" (tokens carry the session
  version in the `sv` claim; the ones without it keep working until the
  user's first change).
- Tourist profile: `GET /Tourist/me` (`id`, `name`, `email`, `userIdentity`)
  and `PUT /Tourist/me` with `{ name, email, userIdentity, currentPassword? }`
  (only tourists, 403 otherwise). A new email needs the current password
  (400) and ends the other sessions; the answer carries a new `token` to
  use from then on. Identities follow the rules of `PUT /AdminUser/{id}`.
- Saved travelers: `GET /Traveler` (OData, only the tourist's own),
  `GET /Traveler/{id}`, `POST /Traveler` (201), `PUT /Traveler/{id}` and
  `DELETE /Traveler/{id}` with `{ name, identityDocument, nationality }`; a
  document once per tourist (409), another tourist's travelers are 404.
- Reserves of tourists: `travelerIds` adds saved travelers to the people of
  the reserve (404 "Traveler not found" if one is not the tourist's), and
  `userIdentity` (who pays) can be left out: then it is the tourist. A
  reserve copies the travelers, so editing or deleting them later does not
  change it. `userIdentities` can be empty when `travelerIds` is not.
  Counter sales (`/ReserveTicket`) still need both.

- Spanish: with `Accept-Language: es` (or `?culture=es`) every message of
  the API is in Spanish: the errors of the services (`detail`), the
  validation messages with the names of the fields, and the titles of the
  errors. English stays the default. The keys of `errors` do not change.

- Agency profile: `legalName`, `taxId`, `country`, `address`, `phone`,
  `contactEmail`, `website`, `description`, `faxNumber` (now optional) and
  a logo (`logoId`, an image). The existing agencies take their name as the
  legal name and the email of their admin as the contact.
- Approval of agencies: `status` (`Pending`, `Approved`, `Rejected`; the
  existing agencies are `Approved`). `POST /AdminAgency/{id}/approve` and
  `POST /AdminAgency/{id}/reject` with `{ reason }` (required), by
  `AdminApp` and `EmployeeApp`, only from `Pending` (409 otherwise), with
  `reviewedById`, `reviewedAt` and `rejectionReason`; both are in the audit
  log (`AgencyApproved`, `AgencyRejected`). The users of a pending or
  rejected agency log in (the session carries `agencyStatus` and
  `rejectionReason`) and read, but every other change answers 403 "The
  agency is pending approval" / "The agency was rejected: {reason}" until it
  is approved (offers, packages, reserves, users of the agency...); they can
  still edit their account, `PUT /Agency/me`, upload images and documents
  and `POST /Agency/me/documents` with `{ documentIds }` (`AdminAgency`,
  `ManagerAgency`; 409 once approved). `POST /Agency/me/resubmit`
  (`AdminAgency`) puts a rejected agency back to `Pending` (409 otherwise;
  `AgencyResubmitted` in the audit log).
- Documents of the review: `POST /AgencyDocument` (anonymous, multipart
  `file` and `type`: `License`, `RegistrationCertificate`, `TaxCertificate`
  or `Other`; PDF, JPG or PNG up to 10 MB) answers 201 `{ id, name, type }`,
  and the registration attaches them with `documentIds`. They are stored in
  Cloudinary as private (authenticated) raw files. `GET /AgencyDocument`
  (OData) for the users of the app (every agency's, `$filter=agencyId eq
  ...`) and the users of an agency (their own); 403 for anyone else.
- `/AdminAgency` lists the whole profile, `status`, the review, the fee
  (`registrationFee`, `currency`), `logoUrl` and `documentCount`
  (`$filter=status eq 'Pending'` for the agencies to review).
- `GET /Agency/me` (any user of an agency): the profile of their agency,
  with its `status` and `rejectionReason`.
  `PUT /Agency/me` (`AdminAgency`, `ManagerAgency`; 403 for
  `EmployeeAgency`) with `{ address, phone, contactEmail, website?,
  description?, faxNumber?, logoId? }`: the name, legal name, tax id,
  country, documents and states are not editable by the agency. Recorded as
  `AgencyEdited`.
- `GET /Agency/{id}` (anonymous): the public profile of an approved, active
  agency (`name`, `description`, `logoUrl`, `address`, `country`, `phone`,
  `contactEmail`, `website`), 404 for the others. Its offers are the OData
  lists filtered by `agencyId`.
- `PUT /AdminAgency/{id}` (only `AdminApp`): every field of the profile,
  the reviewed ones included; a used name is a 409. Recorded as
  `AgencyEdited` with the fields that changed.
- Registration fee of agencies: `GET /Settings/agency-fee` (anonymous)
  `{ amount, currency, from }`, 100.00 USD at first; `PUT
  /Settings/agency-fee` with `{ amount, currency }` (only `AdminApp`; amount
  `>= 0` with 2 decimals, ISO 4217 currency) sets a new one from now on
  (`AgencyFeeChanged` in the audit log); `GET /Settings/agency-fee/history`
  (OData, users of the app) its history. A new agency keeps the fee of the
  moment it registered (`registrationFee`, `currency`).

### Fixed

- OData queries accept up to 300 nodes (`$filter`, `$select`...) instead of
  the default 100, which rejected the filters of the offers on sale of every
  kind of a package (the ticket sale of the client).

- A reserve pays the price of the package for every person in it; it paid
  the price of one person whatever the number of people.

### Changed

- **Breaking:** countries and nationalities are codes of the catalog of countries
  (`CU`), not free text: `country` became `countryCode` in cities, agency
  registration, `PUT /AdminAgency/{id}`, `/Agency/me`, `GET /Agency/{id}` and
  `/AdminAgency` (null for agencies registered before it was asked), and
  `nationality` became `nationalityCode` in identities (tourist registration,
  reserves, checkout, travelers, `/Tourist/me`), and `identityNationality` became
  `identityNationalityCode` in `/AdminUser`. Cities and identities expand
  `country` / `nationality` with OData. Another text answers 400; a city also
  validates its name and image now. The migration maps the existing texts
  (code, alpha-3 or name in English or Spanish, in any case) and stops,
  listing them, when one is not a country.
- **Breaking:** online reserves are paid with Stripe and the API no longer
  receives, stores or returns card numbers (`creditCard` is gone from
  `POST /ReserveTourist`, from payments and from the database).
  `POST /ReserveTourist` creates the reserve `PendingPayment`, holding its
  places, and answers `{ id, status, amount, currency, clientSecret,
  expiresAt, paymentStatus }`; the client pays with Stripe.js and calls
  `POST /ReserveTourist/{id}/confirm`, which confirms the reserve when Stripe
  says it is paid (calling it again answers the same; the webhook confirms it
  too). A reserve not paid in `Platform:ReserveHoldMinutes` (15) expires and
  releases its places; until then `GET /ReserveTourist/{id}/payment` gives its
  `clientSecret` again to resume the payment. Reserves have `status` (`PendingPayment`, `Confirmed`,
  `Cancelled`, `Expired`) and `expiresAt`; counter sales are `Confirmed` at
  once and `POST /ReserveTicket` answers the same shape.

- **Breaking:** `POST /auth/register/agency` takes the profile of the
  agency (`legalName`, `taxId`, `country`, `address`, `phone`,
  `contactEmail`, optional `website`, `description`, `faxNumber`, `logoId`,
  `documentIds`) and answers 201 with the session of its admin (as the
  login, with `agencyStatus` `Pending`).
- **Breaking:** `$expand=agency` (offers, packages) is refused with 400: the
  legal data, review and fee of an agency are private, and its public
  profile is `GET /Agency/{id}`.
- `faxNumber` of agencies (and of the agency sessions) is optional.

- **Breaking:** a token whose user no longer exists answers 401 instead of
  being accepted until it expires.

- **Breaking:** a name that already exists (offers, packages, users,
  agencies, cities, hotels, flights, excursions, tourist places and
  activities, facilities) answers 409 Conflict instead of 400 or 404. The
  messages say the same thing in the same way everywhere ("You don't have
  permission to do this", "User not found"...), and deleting a flight that
  does not exist says "Flight not found" instead of "Hotel not found".

- **Breaking:** money is `decimal` instead of `double` (`numeric(18,2)`, the
  discount `numeric(5,2)`): offer prices, discounts and payments. Amounts with
  more than 2 decimals are rejected with 400. The price of a package is
  rounded once, at the end, to cents (half away from zero), and that is what a
  reserve pays for every person.
- **Breaking:** the dates of offers (`startDate`, `endDate`) are ISO 8601
  instants (`timestamptz`) instead of Unix milliseconds, in the requests, the
  responses and the OData filters (`$filter=startDate ge
  2027-01-01T00:00:00Z`). They are stored and returned in UTC; the migration
  keeps the instants of the existing offers. The duration of flights is still
  milliseconds.

- The client submodule points to `ARJ-Code/Travel-Agency-Client` (it pointed
  to an old copy in `Jara-Devs`), at its v2.0.0, which works with this API.

## [2.0.0] - 2026-12-14

### Added

- CI on every push and pull request: restore, build and tests of the
  solution, and the Docker image of the API.
- Release workflow: every version merged into `main` publishes the GitHub
  release `vX.Y.Z` and the API image `ghcr.io/arj-code/travel-agency-api`.
- `develop` branch, `CHANGELOG.md` and `scripts/release.sh`.
- OpenAPI document at `/openapi/v1.json` and its API reference at `/scalar`,
  with the JWT of `auth/login` as the security scheme.
- `/health`: healthy when the API reaches the database, 503 otherwise.
- Validation of the requests (FluentValidation) before the services: a 400
  ValidationProblemDetails with the errors by field in `errors` and all of
  them in `detail` (emails, password length, required fields, dates of
  offers, discounts, credit cards, people of a reserve...).
- Rate limiting of login and registration: 10 requests per minute from each
  IP address by default (`RateLimiting:Auth:PermitLimit`,
  `RateLimiting:Auth:WindowSeconds`); over it, 429.
- Dependabot (NuGet, GitHub Actions, Docker images) and CodeQL analysis of
  the C# code.
- Structured logs of reserves (created and rejected) and failed logins;
  JSON logs outside Development.
- Integration tests (`TravelAgency.Tests`): the API on a real PostgreSQL
  with Testcontainers.

### Changed

- **Breaking:** a name that already exists (offers, packages, users,
  agencies, cities, hotels, flights, excursions, tourist places and
  activities, facilities) answers 409 Conflict instead of 400 or 404. The
  messages say the same thing in the same way everywhere ("You don't have
  permission to do this", "User not found"...), and deleting a flight that
  does not exist says "Flight not found" instead of "Hotel not found".

- README in English: features, architecture, design decisions, getting
  started with Docker, configuration, the API contract, tests and CI/CD.
- **Breaking:** standard HTTP responses instead of the `{ ok, value, message }`
  envelope with 202 for everything. Reads answer 200 with the value itself
  (the array or the object), creations 201 with `{ "id": ... }`, the
  `auth` endpoints 200 with the session, updates and deletes 204 without a
  body. Errors are ProblemDetails (`application/problem+json`) with the
  message in `detail`; unhandled errors are a 500 without internal details.
- **Breaking:** refusals of an authenticated user are 403 (they were 401);
  401 is only for a missing or invalid token. A repeated reaction is 409.
- **Breaking:** CORS only allows the origins of `Cors:Origins` (by default
  `http://localhost:3000`, the client in development); it allowed any.
- **Breaking:** lists are paginated: without `$top` a list has its first 50
  elements, `$top` can ask for up to 100 (more is a 400) and `$skip` moves
  through the pages, in a stable order. With `$count=true` the total number
  of elements that match `$filter` comes in the `X-Total-Count` header
  (exposed by CORS). `$expand` nests up to 4 levels.
- **Breaking:** one route for each resource: the `odata/...` routes, which
  answered the same queries in the OData format (`@odata.context`, PascalCase
  keys), are removed; OData queries work on the routes of the controllers
  (`/HotelOffer?$filter=...`). Responses with `$select` and `$expand` and the
  keys of validation errors are camelCase, like the rest.
- **Breaking:** `cant` of reserves is `quantity`.
- **Breaking:** offers have `reserved` (the places reserved), so the
  availability is `availability - reserved`; the reserves of offers and
  packages can no longer be expanded.
- An invalid OData query is a 400 with the reason; other errors of a query
  are no longer reported as an invalid query.
- Projects, folders and namespaces follow the .NET naming: `TravelAgency.Api`,
  `TravelAgency.Core`, `TravelAgency.DataBase`, `TravelAgency.Domain`,
  `TravelAgency.Logic`, `TravelAgency.Seed`, `TravelAgency.Tests` and
  `TravelAgency.sln` (they were `Travel-Agency-X` and `Travel_Agency_X`).
- .NET 10 (was .NET 7, out of support), with EF Core 10, Npgsql 10, OData 9
  and the JWT packages updated; the target framework is set once in
  `Directory.Build.props`.
- New migration `DiscriminatorMaxLength`: EF Core 10 limits the length of
  the discriminator columns of `Users`, `Reserves`, `Payments` and `Offers`.
- The API image listens on port 8080 and runs as a non-root user.
- `docker compose up` runs PostgreSQL (it ran MySQL, which the API no longer
  supports), migrates and seeds, then starts the API on port 5000.
- The seed reads the connection string from
  `ConnectionStrings__DefaultConnection`, by default the local database.
- The `makefile` works on macOS and Linux.
- The API reads its configuration the standard way (`appsettings.json`,
  `appsettings.{Environment}.json`, user secrets in Development and
  environment variables); `appsettings.Development.json` is no longer
  required. `Jwt:Key` must have at least 64 bytes (HS512).
- The tourist of a reaction is the user of the token; `touristId` in the
  request is ignored.
- Updating a reaction only changes its state.
- Users of the agencies with the role `EmployeeAgency` can read the reserves
  of their agency (they could sell tickets but not see them).
- New migration `SingleOfferForeignKey`: a single offer package points to its
  offer (`SingleOfferId`) instead of sharing its name.
- New migrations `RenameReserveQuantity` (renames the column `Cant` of
  `Reserves`) and `OfferReservedPlaces` (adds `Offers.Reserved`, filled with
  the places already reserved). Every migration of this version keeps the
  data: apply them with `make db` (or `dotnet ef database update`).
- The availability of a package and the dependencies of an offer are checked
  in one or two queries instead of one per offer.

- Spanish: with `Accept-Language: es` (or `?culture=es`) every message of
  the API is in Spanish: the errors of the services (`detail`), the
  validation messages with the names of the fields, and the titles of the
  errors. English stays the default. The keys of `errors` do not change.

### Fixed

- A malformed token in a public endpoint answered 500.
- Concurrent reserves could sell more places than the availability of an
  offer, and a failed reserve could leave its payment saved: reserves are
  one transaction that locks the offers.
- A reserve without people was accepted.
- An offer could be saved without its single offer package.
- Reactions: a tourist could change or delete the reactions of another, or
  react in the name of another; updating used the wrong reaction; a repeated
  reaction answered 404 (now 409).
- Registering or removing users of an agency whose admin no longer exists
  failed with a server error.
- Changing the password accepted a password that registration rejects.
- The admin of the app got a different id on every login.
- A user of the agencies that no longer exists could match packages without
  offers.
- The JWT was signed with the key in ASCII and validated in UTF-8.

### Removed

- Unused packages: Swashbuckle and `Microsoft.AspNetCore.Mvc.NewtonsoftJson`.

### Security

- Public queries exposed private data through `$expand`: the reserves of
  every offer and package (with the user and payment of each one), the users
  of the agencies and the tourists of the reactions, with their email and
  password hash. Those navigations can no longer be expanded, a user is only
  expanded with an explicit `$select`, and the password hash is never in a
  response (it was in `/UserAgency` and `/UserApp`).
- The seed no longer has the connection string of the hosted database in
  its source.
- Patched versions of Npgsql, `System.IdentityModel.Tokens.Jwt` and
  `Microsoft.Bcl.Cryptography`, which had known vulnerabilities.
- Passwords are compared in constant time, also the one of the admin.
- The user of a request comes from the token validated by the authentication
  middleware, no longer from decoding the header again without checking it.
- Login answers the same to an unknown email and to a wrong password.
