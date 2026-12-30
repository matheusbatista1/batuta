<!-- ai-context-mode: personal -->
<!-- Template from matheusbatista1/ai-context (2026-09). Adapt freely. Never @import ai-context from a project. -->

# AGENTS.md

This repository belongs to Matheus dos Santos Batista (GitHub `matheusbatista1`). It is a personal project: he is the product owner, the only maintainer and the sole author of every commit.

## How to work here

- Reply to him in Portuguese (pt-BR). Everything committed (code, identifiers, comments, commit messages, branch names, PR titles and descriptions, docs) is in English. The one exception is the app's own interface, which is written in Brazilian Portuguese for the people who use it.
- Read `CLAUDE.md` before touching code. It is the working agreement for this repo: architecture, testing, design, git workflow and the definition of done.
- Authorship: commits and PRs are authored only by the repository owner. Never add `Co-Authored-By`, "Generated with" or any assistant attribution. A hook in `.claude/hooks/` enforces this for Claude Code; other assistants follow it by hand.
- Ship complete work: code, tests and docs in the same PR. Open a PR instead of pushing to `main`.
- Ask before anything irreversible (force-push, deleting branches, deleting a release or a tag people already downloaded). Batch the questions at the start; once a plan is approved, execute the whole scope without pausing for confirmation.
- Never read `.env*` files, never commit secrets, never use `--no-verify`.
- Never send keys to a real game while testing. The end-to-end tests bring their own stand-in window; use it.

## Precedence

1. This file and `CLAUDE.md`: repo-specific rules win.
2. `.github/` templates and CI: they encode the definition of done.
3. Any personal context an assistant may have about the owner: it fills gaps, it never overrides the repo.

If two rules conflict, follow the more specific one and say which one you picked.
