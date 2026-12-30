using System.Linq;
using Batuta.Domain;

namespace Batuta.Tests.Domain
{
    public sealed class PianoKeyboardTests
    {
        [Test]
        public void the_layout_has_61_keys_from_c2_to_c7()
        {
            Check.Equal(PianoKeyboard.KeyCount, PianoKeyboard.Layout.Length, "keys");
            Check.Equal(24, PianoKeyboard.IndexOf('t'), "middle C, two octaves above the first key");
            Check.Equal(60, PianoKeyboard.IndexOf('m'), "the last key, five octaves above the first");
            Check.Equal(36, Enumerable.Range(0, 61).Count(key => !PianoKeyboard.IsBlack(key)), "white keys");
        }

        [Test]
        public void a_black_key_is_shift_plus_the_white_key_to_its_left()
        {
            Check.Equal('t', PianoKeyboard.PhysicalKey(PianoKeyboard.IndexOf('T')), "C sharp 4");
            Check.Equal('1', PianoKeyboard.PhysicalKey(PianoKeyboard.IndexOf('!')), "C sharp 2");
            Check.Equal('a', PianoKeyboard.PhysicalKey(PianoKeyboard.IndexOf('a')), "white keys press themselves");
        }

        [Test]
        public void shift_on_a_key_without_a_black_key_plays_the_next_white_key()
        {
            Check.Equal(PianoKeyboard.IndexOf('i'), PianoKeyboard.IndexOf('U'), "E sharp is F");
            Check.Equal(PianoKeyboard.IndexOf('8'), PianoKeyboard.IndexOf('&'), "B sharp is C");
            Check.Equal(-1, PianoKeyboard.IndexOf('M'), "nothing above the last key");
        }

        [Test]
        public void characters_outside_the_layout_are_not_keys()
        {
            Check.Sequence(new[] { -1, -1, -1, -1 }, " |[é".Select(PianoKeyboard.IndexOf), "indices");
        }

        [Test]
        public void white_keys_are_counted_from_the_left()
        {
            Check.Equal(0, PianoKeyboard.WhiteKeysBefore(0), "C2");
            Check.Equal(1, PianoKeyboard.WhiteKeysBefore(1), "C sharp 2 sits after one white key");
            Check.Equal(7, PianoKeyboard.WhiteKeysBefore(12), "C3");
            Check.Equal(35, PianoKeyboard.WhiteKeysBefore(60), "C7");
        }
    }

    public sealed class SongFileTests
    {
        private static Song Sample()
        {
            var song = new Song { Title = "Master of Puppets", Artist = "Metallica", Genre = "Rock", Source = "virtualpiano.net" };
            song.SetLevel(1, new SongLevel { Sheet = "a s d" });
            song.SetLevel(3, new SongLevel { Sheet = "[asd]|f\n# riff\n{bpm 150}g", Bpm = 120, Transpose = -5, Sustain = Sustain.On });
            return song;
        }

        [Test]
        public void a_song_survives_a_round_trip()
        {
            Song read = SongFile.Read(SongFile.Write(Sample()), "ignored");

            Check.Equal("Master of Puppets", read.Title, "title");
            Check.Equal("Metallica", read.Artist, "artist");
            Check.Equal("Rock", read.Genre, "genre");
            Check.Equal("virtualpiano.net", read.Source, "source");
            Check.Equal("a s d", read.Level(1).Sheet, "level 1 sheet");
            Check.True(!read.Level(1).Bpm.HasValue && !read.Level(1).Transpose.HasValue, "level 1 has no settings");
            Check.True(read.Level(2) == null, "level 2 is absent");
            Check.Equal("[asd]|f\n# riff\n{bpm 150}g", read.Level(3).Sheet, "level 3 sheet");
            Check.Equal(120.0, read.Level(3).Bpm.Value, "bpm");
            Check.Equal(-5, read.Level(3).Transpose.Value, "transpose");
            Check.Equal(Sustain.On, read.Level(3).Sustain, "sustain");
        }

        [Test]
        public void the_file_is_plain_text_with_windows_line_endings()
        {
            string text = SongFile.Write(Sample());
            Check.True(text.StartsWith("# Batuta song\r\n# title: Master of Puppets\r\n"), "header");
            Check.True(text.Contains("\r\n# level: 3\r\n# bpm: 120\r\n# transpose: -5\r\n# sustain: on\r\n[asd]|f\r\n"), "level block");
            Check.True(!text.Replace("\r\n", "").Contains("\n"), "no bare line feeds");
        }

        [Test]
        public void a_file_from_the_first_version_opens_as_one_level()
        {
            Song song = SongFile.Read("# bpm: 95\r\n[8f] w [tf]|\r\n[9d] e\r\n", "Day One");
            Check.Equal("Day One", song.Title, "title from the file name");
            Check.Equal(2, song.FirstLevel, "default level");
            Check.Equal(95.0, song.Level(2).Bpm.Value, "bpm");
            Check.Equal("[8f] w [tf]|\n[9d] e", song.Level(2).Sheet, "sheet without the header");
        }

        [Test]
        public void a_raw_sheet_opens_at_the_level_asked_for()
        {
            Song song = SongFile.Read("\n\nasdf\n", "Pasted", 3);
            Check.Equal(3, song.FirstLevel, "level");
            Check.Equal("asdf", song.Level(3).Sheet, "sheet");
        }

        [Test]
        public void comments_after_the_first_note_line_stay_in_the_sheet()
        {
            Song song = SongFile.Read("# bpm: 95\n# Ajuste fino do ritmo (em batidas):\n# pipe: 1\nasdf\n# bpm: 60\ng", "x");
            Check.Equal(95.0, song.Level(2).Bpm.Value, "the leading bpm is the level tempo");
            Check.Equal("# Ajuste fino do ritmo (em batidas):\n# pipe: 1\nasdf\n# bpm: 60\ng", song.Level(2).Sheet, "sheet");
        }

        [Test]
        public void settings_out_of_range_are_dropped()
        {
            Song song = SongFile.Read("# level: 1\n# bpm: 5000\n# transpose: 99\n# sustain: maybe\nasdf", "x");
            SongLevel level = song.Level(1);
            Check.True(!level.Bpm.HasValue && !level.Transpose.HasValue && level.Sustain == Sustain.Unset, "all dropped");
        }

        [Test]
        public void an_empty_level_is_not_kept()
        {
            Song song = SongFile.Read("# title: T\n# level: 1\n# bpm: 90\n\n# level: 2\nasdf", "x");
            Check.True(song.Level(1) == null, "level 1 had no sheet");
            Check.Equal(2, song.FirstLevel, "first level");
        }

        [Test]
        public void native_files_are_told_apart_from_raw_sheets()
        {
            Check.True(SongFile.LooksNative(SongFile.Write(Sample())), "written by the app");
            Check.True(!SongFile.LooksNative("# bpm: 95\nasdf"), "first-version file");
            Check.True(!SongFile.LooksNative(null), "nothing");
        }

        [Test]
        public void the_closest_level_is_offered_when_the_wanted_one_is_missing()
        {
            Song song = Sample();
            Check.Equal(1, song.ClosestLevel(2), "2 falls back to 1 before 3");
            Check.Equal(3, song.ClosestLevel(3), "exact");
            Check.Equal(0, new Song().ClosestLevel(2), "no levels");
        }

        [Test]
        public void a_clone_does_not_share_its_levels()
        {
            Song song = Sample();
            Song copy = song.Clone();
            copy.Level(1).Sheet = "changed";
            Check.Equal("a s d", song.Level(1).Sheet, "original");
        }
    }

    public sealed class SongTextTests
    {
        private static string Describe(string name)
        {
            NameGuess guess = SongText.GuessFromFileName(name);
            return string.Format("{0}|{1}|{2}|{3}", guess.Title, guess.Artist, guess.Level, guess.Transpose.HasValue ? guess.Transpose.Value.ToString() : "");
        }

        [Test]
        public void a_file_name_gives_title_level_and_transposition()
        {
            Check.Equal("Nothing Else Matters||2|-5", Describe("Nothing Else Matters intermadiate -5"), "typo and negative");
            Check.Equal("He’s A Pirate||2|5", Describe("He’s A Pirate (Intermediate) 5"), "level in brackets");
            Check.Equal("Skyscraper||1|", Describe("Skyscraper easy"), "easy");
            Check.Equal("Bohemian Rhapsody||3|", Describe("Bohemian Rhapsody expert"), "expert");
            Check.Equal("My Heart Will Go On (Titanic)||2|4", Describe("My Heart Will Go On (Titanic) 4"), "keeps the film");
            Check.Equal("You're Beautiful||2|", Describe("You're Beautiful"), "nothing to guess");
        }

        [Test]
        public void artist_dash_title_is_split()
        {
            Check.Equal("Through the Fire and Flames|DragonForce|2|3", Describe("DragonForce - Through the Fire and Flames 3"), "artist");
        }

        [Test]
        public void a_number_too_large_to_be_a_transposition_stays_in_the_title()
        {
            Check.Equal("Summer of 69||2|", Describe("Summer of 69"), "title");
        }

        [Test]
        public void folding_ignores_case_and_accents()
        {
            Check.Equal("obito's theme", SongText.Fold("Óbito's THEME"), "folded");
        }

        [Test]
        public void time_is_shown_as_minutes_and_seconds()
        {
            Check.Equal("0:00", SongText.FormatTime(0), "zero");
            Check.Equal("1:46", SongText.FormatTime(106000), "1:46");
            Check.Equal("2:00", SongText.FormatTime(119600), "rounds to the second");
        }

        [Test]
        public void time_is_read_in_the_ways_people_type_it()
        {
            double ms;
            Check.True(SongText.TryParseTime("2:22", out ms) && ms == 142000, "m:ss");
            Check.True(SongText.TryParseTime("02:05", out ms) && ms == 125000, "leading zero");
            Check.True(SongText.TryParseTime("95", out ms) && ms == 95000, "seconds");
            Check.True(SongText.TryParseTime("1m30", out ms) && ms == 90000, "1m30");
            Check.True(!SongText.TryParseTime("abc", out ms), "garbage");
            Check.True(!SongText.TryParseTime("0", out ms), "zero is not a length");
        }

        [Test]
        public void scaling_the_tempo_rewrites_the_level_and_its_marks()
        {
            var level = new SongLevel { Sheet = "a|s{bpm 100}d\n# bpm: 80\nf\nTempo: 60\ng", Bpm = 120 };
            SongText.ScaleTempo(level, 1.5);

            Check.Equal(180.0, level.Bpm.Value, "level bpm");
            Check.Equal("a|s{bpm 150}d\n# bpm: 120\nf\nTempo: 90\ng", level.Sheet, "marks");
        }

        [Test]
        public void scaling_keeps_the_relative_timing()
        {
            var level = new SongLevel { Sheet = "a|s{bpm 100}|d", Bpm = 50 };
            double before = level.Parse(true).DurationMs;
            SongText.ScaleTempo(level, 2);
            Check.Near(before / 2, level.Parse(true).DurationMs, 0.001, "twice as fast");
        }
    }
}
