# Session handoff

## chore/shared-agent-workflow

- **Goal.** Let Claude Code and Codex share the backend conventions and project skills, and resume an interrupted task from its branch.
- **Checkpoint.** b79e4e4 introduced the shared guide and skill link. This follow-up adds the session handoff and the instructions for maintaining it. Both changes are in [PR #41](https://github.com/ARJ-Code/Travel-Agency/pull/41) targeting `develop`. All task files are included in the branch.
- **Verified.** The shared guide preserves the original client or backend instructions. Both paths resolve to the same release skill. The local Release build completed with five warnings. Integration tests were skipped locally because Docker was unavailable.
- **Resume here.** Review the PR diff against `develop`, check the latest CI results in GitHub, and address any findings on this branch. The next decision is PR approval.

## feature/phase4-product

- Phase 4 implements roadmap #34 issues #9, #10 and #20. Agency managers and admins can republish dated offers and bundles. Public search filters bookable inventory across product types.
- Review pass (Claude, pushed): `GET /search` binds a `SearchRequest` validated by `SearchRequestValidator` (localized 400s, new `Field*` keys), republish events are logged. Client (ba454a9, pushed): search redesigned (hero bar, side filters, catalog passes, details, clear search). Release build and all 301 backend tests passed with PostgreSQL in Docker.
- Next: open the PRs to develop, merge API then client, then check the roadmap boxes.

## feature/phase5-dashboards

- Phase 5 implements roadmap #34 issues #11, #12 and #35 (client C#10, C#11, C#22). Branched from `feature/phase4-product` (not yet merged into `develop`), same for the client branch of the same name (from `origin/feature/phase4-product`).
- API (0a95749): `/dashboard/agency/*` (AdminAgency, ManagerAgency; EmployeeAgency 403, the open decision of #11; app users with `agencyId`), `/dashboard/app/*`, CSV/Excel `export` actions on the lists and dashboards (`ExportResponse`, `TableExport.cs`, `Export:MaxRows`), index migration `DashboardIndexes`. Release build and all 330 backend tests passed with PostgreSQL in Docker. Dev DB (5434) migrated.
- Client: Recharts 3.11.3 installed; dashboards pages and export buttons on `feature/phase5-dashboards` of the client.
- Next: review the client, open the PRs (after Phase 4 merges), check #34.
