# Changelog

All notable changes to this project are documented here. The format is based
on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project
follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added

- CI on every push and pull request: restore, build and tests of the
  solution, and the Docker image of the API.
- Release workflow: every version merged into `main` publishes the GitHub
  release `vX.Y.Z` and the API image `ghcr.io/arj-code/travel-agency-api`.
- `develop` branch, `CHANGELOG.md` and `scripts/release.sh`.

### Changed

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

### Removed

- Unused packages: Swashbuckle, `Microsoft.AspNetCore.OpenApi` and
  `Microsoft.AspNetCore.Mvc.NewtonsoftJson`.

### Security

- The seed no longer has the connection string of the hosted database in
  its source.
- Patched versions of Npgsql, `System.IdentityModel.Tokens.Jwt` and
  `Microsoft.Bcl.Cryptography`, which had known vulnerabilities.
- Passwords are compared in constant time.
