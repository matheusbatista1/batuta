<!-- Template from matheusbatista1/ai-context (2026-09). Adapt freely. Never @import ai-context from a project. -->

# Batuta: Claude working agreement

Batuta is a Windows desktop app that plays Virtual Piano sheets on the keyboard, for the piano games people play in Roblox and elsewhere. It ships as one small executable, for people who are not technical. This file is the contract for any AI assistant working in this repository. Reply to the owner in pt-BR; write everything committed in English, except the app's own interface, which is in Brazilian Portuguese.

## Golden rules (read first)

1. **Sole authorship.** The repository owner is the only author of every commit and PR. Never add `Co-Authored-By`, "Generated with Claude" or any assistant attribution. A PreToolUse hook (`.claude/hooks/block-coauthor.mjs`) blocks it.
2. **Respect the layers.** Dependencies point inward: `Presentation -> Application -> Domain`; `Infrastructure` implements the ports in `Application/Ports.cs`. `Domain` imports nothing outside itself.
3. **Nothing to install.** The app is a single `Batuta.exe` that runs on a clean Windows 10 or 11, and the repo builds with the MSBuild that ships inside Windows. No NuGet packages, no SDK, no installer. A new dependency is a conversation first.
4. **Tests ship in the same PR.** There is no "tests later".
5. **The player is not technical.** Every field, switch and setting carries a caption that says what it is and why to fill it, in plain pt-BR. If a feature needs explaining, the explanation goes on the screen, not in the docs.
6. **Design tokens, not hex.** Colors come from `Presentation/Themes/Dark.xaml` and `Light.xaml`. Dark and light must both work.
7. **Never play into someone's game.** Tests and manual checks send keys only to the stand-in window of `tests/e2e`, never to a real game that happens to be open.
8. **No third-party sheets.** The example songs in `Assets/Demo` are public-domain tunes arranged for this project. Sheets transcribed by other people are never committed.
9. **Never** use `--no-verify`, never commit secrets, never read `.env*` files, never push to `main`.

## Stack

| Slot | Value |
| --- | --- |
| Platform | Windows 10 and 11, .NET Framework 4.8 (part of Windows) |
| UI | WPF with a custom title bar; no UI library |
| Language | C# 5, the compiler that ships with the framework |
| Key output | `SendInput` scan codes into the focused game; `PostMessage` for the experimental background mode |
| Storage | Plain text files in `%AppData%\Batuta` (`songs\*.txt`, `settings.ini`) |
| Tests | A small runner in the repo (`tests/Batuta.Tests/TestFramework.cs`); end-to-end scripts in PowerShell over UI Automation |
| Build | `build.cmd` and `test.cmd`, on `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe` |

C# 5 means no `?.`, no `$"..."`, no `nameof`, no expression-bodied members, no auto-property initializers, no `out var`, no tuples. The build treats warnings as errors.

## Commands

| Command | What |
| --- | --- |
| `build.cmd` | Builds `artifacts\bin\Batuta.exe` |
| `test.cmd` | Builds and runs the unit tests. `test.cmd legato` runs only the tests with "legato" in their name |
| `powershell -ExecutionPolicy Bypass -File tests\e2e\Run.ps1` | End-to-end tests on the built exe. Takes the keyboard and the mouse for about two minutes; say so before running it on a machine someone is using. `-Left 1960 -Top 40` puts the windows on a second monitor |
| `powershell -ExecutionPolicy Bypass -File tools\make-screenshots.ps1` | Retakes `docs\screenshots` from the built exe |
| `powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1` | Redraws `src\Batuta\Assets\batuta.ico` |

From Git Bash, run the batch files as `cmd.exe //c ".\\build.cmd"`.

## Architecture: Clean Architecture, four layers

```text
src/Batuta/
  Domain/          # PURE C#: the keyboard layout, the sheet parser, songs and their text format. No I/O.
  Application/     # PlaybackEngine, SongLibrary, AppSettings and the ports they need (Ports.cs). Imports only Domain.
  Infrastructure/  # Windows: key output, global hotkeys, window list, files, the system clock. Implements the ports.
  Presentation/    # WPF: App (composition root), MainWindow, Views, Controls, Themes.
  Assets/          # The icon and the example songs embedded in the exe.
tests/
  Batuta.Tests/    # Unit tests. Compiles Domain and Application on their own, with no WPF reference.
  e2e/             # Drives the real exe and checks what reaches a stand-in game window.
```

Dependency rule: an inner layer never imports an outer one. `tests/Batuta.Tests` enforces it twice: the project stops building when `Domain` or `Application` touch WPF or the outer layers, and `ArchitectureTests` names the offending file. Anything that calls Windows (`DllImport`, files, the registry) lives in `Infrastructure`, behind a port when `Application` needs it.

**Adding a feature, in this order:**

1. `Domain/`: the rule or the parsing, with a failing test first.
2. `Application/`: the behaviour (engine, library), plus the port it needs in `Ports.cs`, with unit tests for the happy path and each failure branch.
3. `Infrastructure/`: the Windows side of the port.
4. `Presentation/`: the screen, with its captions, built from the existing styles and tokens.
5. An end-to-end scenario in `tests/e2e/Run.ps1` when the feature changes what reaches the game, a window or a shortcut.
6. `test.cmd`, `build.cmd`, the e2e run, and a look at the real window in both themes.

## Conventions

- `Batuta.Application` shadows `System.Windows.Application` inside the project: always write `System.Windows.Application` in full.
- The version lives in `AppInfo.Version` and nowhere else. `AppInfo` is also the one place that names the author and the repository.
- Interface copy is pt-BR, addressed to a player ("Escolha a janela do jogo"), never to a developer. English only in code, comments, identifiers, commits and docs.
- PowerShell scripts stay ASCII: Windows PowerShell 5.1 reads a script with no BOM as ANSI. Build accented strings with `[char]0x..`.
- Song files written by older versions must keep opening. Changing the text format means reading both the old and the new form, with a test for each.
- Code style: comments only when the why is non-obvious, one or two sentences. No dead code, no commented-out blocks, no abstractions for hypothetical needs.
- For any Windows API or WPF question, check current docs (Context7 MCP when available) before answering from memory.

## Testing (non-negotiable)

Every change ships with the tests it needs, in the same PR.

| Change | Required |
| --- | --- |
| New notation or parsing rule | Unit tests in `Domain/` for the valid form and each malformed form |
| Change in playback timing or state | Unit tests in `Application/PlaybackEngineTests.cs`, on `TestClock`, asserting exact times |
| Bug fix | A regression test that fails on the old code and passes on the fix |
| Refactor | Existing tests keep passing; add characterization tests first if coverage was missing |
| Change in the song file format | Unit tests for reading the old form and writing the new one |
| New color or style | `ThemeTests` keep passing: both themes define it, and no style shares a name with a color |
| Change in key output, focus handling, windows or shortcuts | An end-to-end scenario, run locally (CI has no desktop) |

Quality rules: one behaviour per test; names describe behaviour (`losing_the_game_waits_and_then_carries_on_from_the_same_note`); no flaky tests (fix or delete, never retry-loop); no test measures the real clock, the engine tests freeze and resume a `TestClock`; never weaken an assertion to make a test pass.

The end-to-end tests are safe to run with a game open: every scenario makes the stand-in window its target before it sends a key, and the shortcuts are on F21 and F22, keys no keyboard has. Keep it that way.

## Design system and UI

- **Tokens over hex.** Brushes come from the theme dictionaries; sizes, radii and control looks from `Themes/Styles.xaml`. If a value is missing, add a token to both themes.
- **Dark and light** both work. One accent color (the gold). Implement in dark, then verify light.
- **Validate visually or say so.** Any UI change is opened in the real app before it is called done: `tools\make-screenshots.ps1`, or the exe itself. If you could not open it, state that explicitly instead of claiming it works.
- **Captions everywhere.** A label names the field, a caption under it says what it does and when it matters. Optional fields say they are optional.
- **Follow the existing layout language.** Open the closest existing view before composing a new one.
- Custom controls drawn in code (`SheetView`, `FallingNotesView`, `SeekBar`) have no automation peer: the e2e tests reach them through their neighbours and real clicks.

## Git workflow: GitHub Flow

- `main` is protected and always releasable. Branch from an up-to-date `main`, open a PR, wait for CI, squash-merge, delete the branch.
- Branch names: `feat|fix|chore|docs|refactor|perf|test/<kebab-slug>` (English, short).
- Commits: Conventional Commits (`type(scope): imperative lowercase subject`). Right-sized commits that build and pass the tests on their own. Never `wip`, `fix stuff` or `.`.
- PR title is a Conventional Commit (it becomes the squash commit). Use the PR template.
- Never push to `main`. Never force-push a shared branch. Never `--no-verify`.

### Authorship

Commits and PRs are authored solely by the repository owner. No `Co-Authored-By: Claude`, no "Generated with Claude Code", no assistant name anywhere in git metadata or PR bodies. Enforced by `.claude/hooks/block-coauthor.mjs` and checked in the PR template.

### Pre-commit checklist

1. Review the diff yourself (`git diff`, `git diff --staged`): debug code, commented-out blocks, unused code, secrets, personal e-mails, third-party sheets, TODOs that should be issues.
2. `test.cmd` and `build.cmd` pass. New logic has tests (see the matrix).
3. Architecture sanity: nothing in `Domain` or `Application` reaches outward.
4. The e2e run passes when playback, key output, windows or shortcuts changed.
5. Visual sanity for UI changes: real window opened, both themes.

## Releases

1. In a PR: bump `AppInfo.Version` and add the version's section to `CHANGELOG.md`.
2. After the merge: `git tag vX.Y.Z` on `main` and push the tag.
3. The `Release` workflow builds and tests that commit, then publishes `Batuta.exe` with the changelog section as the release notes. It refuses a tag that does not match `AppInfo.Version`.

Ask before deleting or replacing a release people may already have downloaded.

## Do / Don't

- Do: small PRs, tests first for domain logic, captions on every field, tokens over hex, ask once and in batch, execute the whole approved scope.
- Don't: cross-layer imports, new dependencies without saying why, secrets or personal e-mails in code, third-party sheets, co-author trailers, `--no-verify`, pushing to `main`, claiming a UI was validated without opening it, sending keys to a real game from a test.
