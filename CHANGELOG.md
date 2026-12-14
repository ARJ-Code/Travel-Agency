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
