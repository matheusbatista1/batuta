<!-- Template from matheusbatista1/ai-context (2026-09). Adapt freely. Never @import ai-context from a project. -->

# Batuta

Paste a Virtual Piano sheet, press F8, and Batuta plays it for you inside the game.

[![CI](https://github.com/matheusbatista1/batuta/actions/workflows/ci.yml/badge.svg)](https://github.com/matheusbatista1/batuta/actions/workflows/ci.yml)
[![Latest release](https://img.shields.io/github/v/release/matheusbatista1/batuta)](https://github.com/matheusbatista1/batuta/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](./LICENSE)

**[Download Batuta.exe](https://github.com/matheusbatista1/batuta/releases/latest/download/Batuta.exe)** · [Leia em português](./README.pt-BR.md)

<p align="center">
  <img src="docs/screenshots/library.png" width="270" alt="The song list, with a three-step guide for the first run">
  <img src="docs/screenshots/player.png" width="270" alt="A song playing, with the current note lit in the sheet">
  <img src="docs/screenshots/falling-notes.png" width="270" alt="The same song as falling notes over a keyboard">
</p>

The interface is in Brazilian Portuguese.

## Why it exists

Piano games on Roblox map every piano key to a key of your keyboard, and a song is a long string of letters known as a Virtual Piano sheet. Playing one by hand takes practice most people do not have. I wrote a small macro to play those sheets for me, people who saw it asked for a copy, and Batuta is that macro rebuilt as an app anyone can use: paste the sheet, pick the song, press play.

## Download

1. Get [`Batuta.exe`](https://github.com/matheusbatista1/batuta/releases/latest/download/Batuta.exe) from the latest release. It is a single file of about 285 KB. There is no installer and nothing else to download.
2. Put it wherever you like (the desktop is fine) and open it.
3. The first time, Windows may show "Windows protected your PC", because the file is new and not signed by a company. Click **More info**, then **Run anyway**. Each release lists the SHA-256 of the file, in case you want to check your download.

Batuta runs on Windows 10 (version 1903 or newer) and Windows 11, on the .NET Framework that already comes with Windows. Your songs and settings are kept in `%AppData%\Batuta`. To remove Batuta, delete the exe and that folder.

## How to play

1. Pick a song from the list, or click **Nova** and paste a sheet.
2. Open the piano inside the game.
3. Press **F8** to play and **F7** to stop. Both shortcuts work with the game in front, and you can change them in the settings.

Batuta comes with four example songs, so you can try it right away.

If nothing plays:

- Check the window named at the bottom of the player. It has to be your game; click the name to pick another window.
- The piano in the game has to be open and ready for the keyboard.
- If the game runs as administrator, start Batuta as administrator too. Windows does not let a normal program press keys in an elevated one.
- In background mode, go back to the default mode in the settings. Not every game accepts keys that way.

## Features

- **Reads sheets as they are.** Copy a Virtual Piano sheet from a site and paste it: letters, `[chords]`, pauses and all.
- **Three levels per song.** Keep the easy, the medium and the hard version of a song on the same card. Levels show as one, two or three bars, because every site names difficulty its own way.
- **A card that tells you what you are about to play:** artist, genre, number of notes, duration, BPM, how many keys go down at once and where the sheet came from.
- **Watch it play.** Follow the sheet with the current note lit, or switch to falling notes over a keyboard.
- **Start from any point.** Click a note in the sheet or a spot on the timeline, and the song starts there.
- **Tempo changes inside a song.** Write `{bpm 90}` where the song slows down, or let the editor write it at the cursor.
- **Speed on the fly.** Slow down or speed up in steps of 5% while it plays, and save the new speed to the song if you like it.
- **BPM, transposition and sustain per level,** all optional. Batuta transposes the notes itself, so the piano in the game stays at 0.
- **It types only into the game.** Batuta finds Roblox by itself, or you pick the game window from a list. Click outside the game and the song waits, so no note lands in your chat or your browser. Come back and it carries on from the same note.
- **Compact bar.** An always-on-top strip with play, stop and the notes, so the game stays in view. It can be see-through.
- **Background mode (experimental).** Sends the notes to the game window while you use other windows. It depends on the game: many ignore keys while they are not in front, and it has not been confirmed on Roblox yet.
- **Import and export.** Drop `.txt` files on the window; level and transposition are read from names like `Song name hard -2.txt`. Export a song to share it. Sheets from PianoMacro, the first version of this app, import the same way.
- **Made for people who are not technical.** Every field and every setting has a caption that says what it does and when it matters. Dark and light themes.

<p align="center">
  <img src="docs/screenshots/editor.png" width="270" alt="The song editor, with a caption under every field">
  <img src="docs/screenshots/light-theme.png" width="270" alt="The player in the light theme">
</p>
<p align="center">
  <img src="docs/screenshots/compact-bar.png" width="400" alt="The compact bar while a song plays">
</p>

## Sheet format

| You write | It plays |
| --- | --- |
| `asdf` | Notes in quick succession |
| `a s d f` | One note per space |
| `a\|s` or `a-s` | A pause; every extra `\|` or `-` makes it longer |
| `[asd]` | Notes played together |
| `{bpm 140}` | The tempo from this point on |
| `{transpose 2}` | The transposition from this point on |
| `# refrain` | A comment line |

Uppercase letters and `! @ $ % ^ * (` are the black keys. The full reference, including how songs are stored and how file names are read on import, is in [docs/sheet-format.md](./docs/sheet-format.md).

## Good to know

- **Play by the rules.** Some games and servers do not allow playing with the help of a program. Check the rules where you play and respect them.
- **Independent project.** Batuta is not affiliated with Roblox Corporation or with Virtual Piano. Those names belong to their owners.
- **Sheets belong to whoever transcribed them.** Batuta ships only its four example songs, all public-domain tunes arranged for this project. When you add a sheet from a site, credit the transcriber in the "Fonte da partitura" field.
- **Nothing leaves your computer.** No account, no telemetry, no network access. Batuta reads and writes text files in `%AppData%\Batuta` and presses keys. It does not update itself: new versions are on the [releases page](https://github.com/matheusbatista1/batuta/releases).

## Tech stack

| Layer | Choice |
| --- | --- |
| Platform | Windows 10 and 11, .NET Framework 4.8 (part of Windows) |
| UI | WPF with a custom title bar; dark and light themes built from design tokens |
| Language | C# 5 |
| Key output | `SendInput` with scan codes; `PostMessage` for the experimental background mode |
| Storage | Plain text files, one per song |
| Tests | Unit tests on a runner that lives in the repo; end-to-end tests over UI Automation |
| Build | The MSBuild that ships inside Windows |

Everything in that table is already on every Windows machine. That is deliberate: the app is one small file with nothing to install, and so is its build.

## Architecture

Clean Architecture with dependencies pointing inward. `Domain` is pure C# with no I/O; `Application` holds the playback engine, the song library and the ports they need; `Infrastructure` implements the ports on Windows; `Presentation` is the WPF layer on top.

```text
src/Batuta/
  Domain/          # keyboard layout, sheet parser, songs and their text format (pure, fully unit-tested)
  Application/     # playback engine, song library, settings + ports
  Infrastructure/  # key output, global hotkeys, window list, files, system clock
  Presentation/    # WPF: app startup, main window, views, controls, themes
  Assets/          # icon and the example songs embedded in the exe
tests/
  Batuta.Tests/    # unit tests; builds Domain and Application with no WPF reference
  e2e/             # drives the real exe and checks what reaches a stand-in game window
```

`CLAUDE.md` holds the full working agreement: layering, testing matrix, design rules and git flow.

## Getting started

```bat
git clone https://github.com/matheusbatista1/batuta.git
cd batuta
build.cmd
artifacts\bin\Batuta.exe
```

Requirements: Windows 10 or 11. No SDK, no Visual Studio, no packages to restore.

## Scripts

| Script | What it does |
| --- | --- |
| `build.cmd` | Builds `artifacts\bin\Batuta.exe` |
| `test.cmd` | Builds and runs the unit tests (`test.cmd legato` runs the ones with "legato" in the name) |
| `powershell -ExecutionPolicy Bypass -File tests\e2e\Run.ps1` | End-to-end tests on the built exe |
| `powershell -ExecutionPolicy Bypass -File tools\make-screenshots.ps1` | Retakes the screenshots in `docs\screenshots` |
| `powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1` | Redraws the app icon |

## Testing

Tests ship in the same PR as the code. The sheet parser, the song format and the import rules are covered by unit tests with no mocks. The playback engine runs on a test clock that jumps ahead instead of waiting, so its tests assert the exact millisecond of every key press and never depend on the machine. The end-to-end suite drives the real exe through UI Automation and reads every key that reaches a stand-in game window: order, timing, focus handling, shortcuts, the compact bar, import and delete.

```bat
test.cmd
powershell -ExecutionPolicy Bypass -File tests\e2e\Run.ps1
```

The end-to-end run takes the keyboard and the mouse for about two minutes. It never plays into a game that happens to be open: every scenario targets its own stand-in window first.

## Releases

A version tag (`v1.2.3`) on `main` starts the `Release` workflow: it runs the tests, builds `Batuta.exe` from that commit and publishes it with the matching section of [CHANGELOG.md](./CHANGELOG.md) as the release notes, plus the SHA-256 of the file. The exe people download is always built by CI from a tagged commit.

## Contributing

This is a personal project, and issues and PRs are welcome, in English or in Portuguese. Before opening one, read [CONTRIBUTING.md](./CONTRIBUTING.md) and `CLAUDE.md` (GitHub Flow, Conventional Commits, tests in the same PR), and use the PR template in `.github/PULL_REQUEST_TEMPLATE.md`. To report a security problem, see [SECURITY.md](./SECURITY.md).

## Credits

Made by [Matheus Batista](https://github.com/matheusbatista1).

- The example songs are public-domain tunes arranged for this project: Ode to Joy and Für Elise by Beethoven, Jingle Bells by James Pierpont, and Twinkle, Twinkle, Little Star.
- The sheet notation is the one made popular by [Virtual Piano](https://virtualpiano.net).
- The interface icons come from Segoe Fluent Icons and Segoe MDL2 Assets, the icon fonts installed with Windows. The app icon is drawn by `tools/make-icon.ps1`.

## License

[MIT](./LICENSE). Copyright (c) 2026 Matheus dos Santos Batista.
