# Session handoff

## chore/shared-agent-workflow

- **Goal.** Let Claude Code and Codex share the backend conventions and project skills, and resume an interrupted task from its branch.
- **Checkpoint.** b79e4e4 introduced the shared guide and skill link. This follow-up adds the session handoff and the instructions for maintaining it. Both changes are in [PR #41](https://github.com/ARJ-Code/Travel-Agency/pull/41) targeting `develop`. All task files are included in the branch.
- **Verified.** The shared guide preserves the original client or backend instructions. Both paths resolve to the same release skill. The local Release build completed with five warnings. Integration tests were skipped locally because Docker was unavailable.
- **Resume here.** Review the PR diff against `develop`, check the latest CI results in GitHub, and address any findings on this branch. The next decision is PR approval.

## feature/phase4-product

- Phase 4 implements roadmap #34 issues #9, #10 and #20. Agency managers and admins can republish dated offers and bundles. Public search filters bookable inventory across product types.
- The companion client branch has the same name. Changes exist locally in both repositories. Release build succeeded and all 298 backend tests passed with PostgreSQL in Docker.
- Review against develop and merge the API and client before checking the roadmap boxes.
