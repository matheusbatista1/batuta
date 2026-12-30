# Contributing

Thanks for wanting to make Batuta better. Issues and pull requests are welcome, in English or in Portuguese.

## Ways to help

- **Report a bug.** Use the bug template. Say which game you were playing, and paste the sheet (or the part of it) that went wrong.
- **Suggest a feature.** Use the feature template and describe the problem before the solution.
- **Send a fix or a feature.** Open an issue first for anything bigger than a small fix, so nobody builds something that will not be merged.

Please do not send song sheets. Batuta ships only public-domain tunes arranged for the project, and transcriptions belong to whoever made them.

## Build and test

You need Windows 10 or 11 and nothing else: the build uses the MSBuild that ships inside Windows.

```bat
build.cmd       rem builds artifacts\bin\Batuta.exe
test.cmd        rem builds and runs the unit tests
```

The end-to-end tests drive the real exe and check what reaches a stand-in game window:

```bat
build.cmd
powershell -ExecutionPolicy Bypass -File tests\e2e\Run.ps1
```

Before you run them, know that:

- they take the keyboard and the mouse for about two minutes: leave both alone;
- they never play into a game that happens to be open, because every scenario targets its own stand-in window before it sends a key;
- `-Left 1960 -Top 40` moves the windows, for example to a second monitor;
- each run leaves one small test song in the Recycle Bin.

CI runs `test.cmd` and `build.cmd` on every pull request. It has no desktop, so run the end-to-end tests yourself when you touch playback, key output, windows or shortcuts.

## Rules of the house

`CLAUDE.md` is the full working agreement. The short version:

- **Layers.** `Domain` knows nothing else, `Application` knows only `Domain`, anything that calls Windows lives in `Infrastructure`, and `Presentation` is WPF. The test project stops building when a dependency points outward.
- **Nothing to install.** No NuGet packages, no SDK. The code is C# 5, because that is the compiler Windows ships with. If your change needs a dependency, open an issue first.
- **Tests in the same PR.** A bug fix comes with a test that fails without it. No test measures the real clock: the playback tests run on `TestClock`.
- **The interface is for players, not for programmers.** Interface text is in Brazilian Portuguese, in plain words, and every new field or setting gets a caption that says what it is for. Everything else (code, comments, commits, docs) is in English.
- **Colors come from the themes.** No hex values in the views. Check both the dark and the light theme.

## Pull requests

1. Branch from an up-to-date `main`: `feat|fix|chore|docs|refactor|perf|test/<short-kebab-slug>`.
2. Write [Conventional Commits](https://www.conventionalcommits.org): `fix(parser): keep a pause that comes before a tempo mark`. The PR title follows the same format, because it becomes the squash commit.
3. Fill in the PR template, with screenshots for interface changes.
4. Wait for CI. PRs are squash-merged.

## Releasing

Maintainer only: bump `AppInfo.Version`, add the version to `CHANGELOG.md`, merge, then tag `vX.Y.Z` on `main`. The `Release` workflow builds, tests and publishes `Batuta.exe`.
