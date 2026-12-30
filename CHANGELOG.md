# Changelog

What changed in each version of Batuta, newest first. Versions follow [Semantic Versioning](https://semver.org).

## [1.0.0] - 2026-12-30

The first public release. Batuta replaces PianoMacro, the small macro it grew out of.

### Added

- A new app, redesigned from scratch: one `Batuta.exe` of about 285 KB with no installer, dark and light themes, and a caption on every field and setting.
- Songs with a title, an artist, a genre and a source, and up to three levels each. Every level has its own sheet and its own optional BPM, transposition and sustain. Levels show as one, two or three bars.
- A song card with the number of notes, the duration, the BPM, how many keys go down at once and where the sheet came from, plus a button to copy the sheet.
- Two ways to watch a song play: the sheet with the current note lit, or falling notes over a keyboard.
- A start point anywhere in the song: click a note in the sheet or a spot on the timeline.
- Tempo changes inside a song with `{bpm N}` marks, and a button in the editor that writes the mark at the cursor.
- Speed control in steps of 5% while a song plays, with the option to save the new speed to the song.
- Transposition applied by the app, so the piano in the game stays at 0. A setting leaves it to the game instead.
- A target window: Roblox is found automatically, or the game window is picked from a list. The song waits while the game is not in front and carries on from the same note when it comes back.
- An experimental background mode that sends the notes to the game window while other windows are in use.
- A compact, always-on-top bar with optional transparency.
- Global shortcuts for play, pause and stop (F8 and F7 by default), a countdown before the first note, and automatic resume.
- Import of `.txt` sheets by drag and drop, from the settings or from the command line, reading the level, the transposition and the artist from the file name. Export of a song to a single text file.
- Four example songs, all public-domain tunes: Ode to Joy, Für Elise, Jingle Bells and Twinkle, Twinkle, Little Star.

### Changed

- Songs and settings now live in `%AppData%\Batuta` instead of next to the exe. On its first run, Batuta imports a `songs` folder it finds next to itself, which is how PianoMacro sheets move over.
- Deleted songs go to the Recycle Bin.

[1.0.0]: https://github.com/matheusbatista1/batuta/releases/tag/v1.0.0
