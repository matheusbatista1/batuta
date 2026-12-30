<!-- Template from matheusbatista1/ai-context (2026-09). Adapt freely. Never @import ai-context from a project. -->
<!-- PR title must be a Conventional Commit, e.g. "feat(player): loop a section of the song". It becomes the squash commit. -->

## What & why

<!-- Summary of the change and the motivation. Link issues: "Closes #123". -->

## Type of change

- [ ] feat
- [ ] fix
- [ ] refactor / perf
- [ ] docs
- [ ] test
- [ ] chore / build / ci
- [ ] style / revert
- [ ] breaking change (explain what happens to songs and settings people already have)

## How to test

1.
2.
3.

## Tests

- [ ] Unit tests added/updated
- [ ] End-to-end scenario added/updated (`tests\e2e`)
- [ ] Regression test added (bug fixes)
- [ ] Not applicable, because:

## Checklist

- [ ] `test.cmd` and `build.cmd` pass locally
- [ ] `tests\e2e\Run.ps1` passes, for changes to playback, key output, windows or shortcuts
- [ ] Architecture respected: dependencies point inward, no Windows API outside `Infrastructure`
- [ ] Still one exe with nothing to install: no new dependency, or it is explained in Notes
- [ ] Visual sanity done for UI changes: app opened, dark and light themes
- [ ] Every new field, switch or setting has a caption that says what it is for, in plain pt-BR
- [ ] No secrets, personal e-mails or third-party sheets in the diff
- [ ] No `Co-Authored-By: Claude` / "Generated with Claude" anywhere in commits or in this description

## Evidence

<!-- Screenshots, logs, before/after. -->

## Notes

<!-- Anything reviewers should know: follow-ups, what was not tested. -->
