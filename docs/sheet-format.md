# Sheet format

Batuta reads the letter notation that Virtual Piano sheets use. You can paste a sheet exactly as you copied it from a site. This page explains what each symbol means, what Batuta adds on top, and how songs are stored.

## The keyboard

Each key of the piano is a key of your keyboard. From the lowest note to the highest:

```
1!2@34$5%6^78*9(0qQwWeErtTyYuiIoOpPasSdDfgGhHjJklLzZxcCvVbBnm
```

Lowercase letters and digits are the white keys. Uppercase letters and the symbols `! @ $ % ^ * (` are the black keys: Batuta holds Shift for those.

## Notes and timing

| You write | It plays |
| --- | --- |
| `asdf` | Notes in quick succession (a quarter of a beat apart) |
| `a s d f` | One note per space (half a beat apart) |
| `a\|s` or `a-s` | A pause of one beat. Every extra `\|` or `-`, or a space next to it, makes the pause longer |
| `[asd]` | Notes played together, as a chord |
| `[a s d]` or `{asd}` | A fast roll, one note right after the other |
| line break | Layout only. A line break alone between two notes counts as one space |

The notation carries no exact rhythm, so these lengths are a convention. When a sheet sounds too tight or too loose, change them for that sheet with comment lines:

```
# pipe: 1
# space: 0.5
# fast: 0.25
```

Those are the defaults, in beats. They apply from the line where they appear.

Anything that is neither a key nor notation is ignored, and the editor tells you how many characters it skipped.

## Tempo

The BPM field of the song sets the tempo at the start. To change it in the middle, write a mark at the point where the song speeds up or slows down:

```
f D f a d s
{bpm 104} a| u s a
{bpm 84} p
```

A line that says `Tempo: 104`, or a comment `# bpm: 104`, does the same. In the editor, the button "Mudar velocidade a partir do cursor" writes the mark for you. Tempo goes from 10 to 999 BPM.

## Transposition

Some sheets ask you to transpose the piano, for example "Transpose: -2". Fill the transposition field of the song, or write the mark inside the sheet when it changes along the way:

```
{transpose 2}
```

A line that says `Transpose: 2` does the same. Values go from -24 to 24.

By default Batuta does the transposing: the notes already come out in the right key and the piano in the game stays at 0. If you would rather set the transposition in the game, turn off "O Batuta cuida da transposição" in the settings; the notes are then played as written. A note pushed off either end of the keyboard is moved by octaves until it fits.

## Comments

A line that starts with `#` is a comment. Use it for section names or reminders:

```
# refrain
[8u]|u|i|o|
```

## How a song is stored

Each song is one text file in `%AppData%\Batuta\songs`. It opens in Notepad:

```
# Batuta song
# title: Ode to Joy
# artist: Beethoven
# genre: Classical
# source: Public domain

# level: 1
# bpm: 120
u|u|i|o|o|i|u|y|

# level: 2
# bpm: 120
# transpose: -2
# sustain: on
[8u]|u|i|o|[wo]|i|u|y|
```

- `title` is the only required field. `artist`, `genre` and `source` are optional; `source` is where you credit whoever transcribed the sheet.
- A song has up to three levels, from the easiest (1) to the hardest (3). Each level has its own sheet and its own optional `bpm`, `transpose` and `sustain` (`on` or `off`).
- A plain sheet with no `# level:` line is read as a single level, so a `.txt` with nothing but the pasted sheet opens too.

## Importing files

Drop `.txt` files or a folder on the Batuta window, or use "Importar partituras" in the settings. For a plain sheet, Batuta reads what it can from the file name:

| File name | Becomes |
| --- | --- |
| `Beethoven - Moonlight.txt` | Title "Moonlight", artist "Beethoven" |
| `Ode to Joy easy.txt` | Level 1 of "Ode to Joy" |
| `Ode to Joy hard -2.txt` | Level 3 of "Ode to Joy", transposition -2 |

Words such as easy, medium, intermediate, hard and expert choose the level; a number at the end is the transposition. Two files with the same title become two levels of one song.
