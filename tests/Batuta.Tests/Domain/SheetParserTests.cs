using System.Linq;
using Batuta.Domain;

namespace Batuta.Tests.Domain
{
    public sealed class SheetParserTests
    {
        private static double[] Beats(string text)
        {
            return SheetParser.Parse(text).Events.Select(e => e.Beat).ToArray();
        }

        private static double[] Times(string text, double bpm)
        {
            return SheetParser.Parse(text, new SheetOptions { Bpm = bpm }).Events.Select(e => e.TimeMs).ToArray();
        }

        private static int Key(char c)
        {
            return PianoKeyboard.IndexOf(c);
        }

        [Test]
        public void adjacent_notes_are_a_quarter_beat_apart()
        {
            Check.Sequence(new[] { 0, 0.25, 0.5, 0.75 }, Beats("asdf"), "beats");
        }

        [Test]
        public void a_space_is_half_a_beat()
        {
            Check.Sequence(new[] { 0, 0.5, 1 }, Beats("a s d"), "beats");
        }

        [Test]
        public void a_run_of_spaces_counts_once()
        {
            Check.Sequence(new[] { 0, 0.5 }, Beats("a    s"), "beats");
        }

        [Test]
        public void a_pipe_is_one_beat_and_pipes_add_up()
        {
            Check.Sequence(new[] { 0, 1.0, 3 }, Beats("a|s||d"), "beats");
        }

        [Test]
        public void spaces_next_to_a_pipe_make_the_pause_longer()
        {
            Check.Sequence(new[] { 0, 1.5, 3.5 }, Beats("a| s | d"), "beats");
        }

        [Test]
        public void a_dash_pauses_like_a_pipe()
        {
            Check.Sequence(new[] { 0, 1.0, 3 }, Beats("a-s--d"), "beats");
        }

        [Test]
        public void a_line_break_alone_counts_as_one_space()
        {
            Check.Sequence(new[] { 0, 0.5, 1 }, Beats("a\ns\r\n\r\nd"), "beats");
        }

        [Test]
        public void a_line_break_next_to_a_pause_is_layout_only()
        {
            Check.Sequence(new[] { 0, 1.0, 1.5 }, Beats("a|\ns \n d"), "beats");
        }

        [Test]
        public void indentation_is_not_a_pause()
        {
            Check.Sequence(new[] { 0, 0.5 }, Beats("  a\n   s"), "beats");
        }

        [Test]
        public void brackets_play_notes_together()
        {
            ParsedSheet sheet = SheetParser.Parse("[asd]f");
            Check.Equal(2, sheet.Events.Count, "events");
            Check.Sequence(new[] { Key('a'), Key('s'), Key('d') }, sheet.Events[0].Keys, "chord keys");
            Check.Near(0.25, sheet.Events[1].Beat, "beat after the chord");
        }

        [Test]
        public void a_chord_does_not_repeat_a_key()
        {
            Check.Sequence(new[] { Key('a'), Key('s') }, SheetParser.Parse("[aas]").Events[0].Keys, "chord keys");
        }

        [Test]
        public void spaces_inside_brackets_make_a_fast_roll()
        {
            Check.Sequence(new[] { 0, 0.125, 0.25, 0.75 }, Beats("[a s d] f"), "beats");
        }

        [Test]
        public void an_unclosed_bracket_ends_with_its_line()
        {
            ParsedSheet sheet = SheetParser.Parse("[as\nd");
            Check.Equal(2, sheet.Events.Count, "events");
            Check.Equal(2, sheet.Events[0].Keys.Length, "keys in the unclosed chord");
        }

        [Test]
        public void braces_play_a_fast_run()
        {
            Check.Sequence(new[] { 0, 0.5, 0.625, 0.75 }, Beats("a {sdf}"), "beats");
        }

        [Test]
        public void uppercase_and_symbols_are_black_keys()
        {
            ParsedSheet sheet = SheetParser.Parse("tT!");
            Check.Sequence(new[] { 24, 25, 1 }, sheet.Events.Select(e => e.Keys[0]), "keys");
            Check.True(!PianoKeyboard.IsBlack(24) && PianoKeyboard.IsBlack(25) && PianoKeyboard.IsBlack(1), "black flags");
        }

        [Test]
        public void characters_that_are_not_notation_are_counted_and_skipped()
        {
            ParsedSheet sheet = SheetParser.Parse("a:s;d");
            Check.Equal(2, sheet.IgnoredChars, "ignored");
            Check.Sequence(new[] { 0, 0.25, 0.5 }, sheet.Events.Select(e => e.Beat), "beats");
        }

        [Test]
        public void comment_lines_do_not_play_and_do_not_pause()
        {
            ParsedSheet sheet = SheetParser.Parse("a\n# asdf\ns");
            Check.Sequence(new[] { 0, 0.5 }, sheet.Events.Select(e => e.Beat), "beats");
            Check.Equal(1, sheet.Comments.Count, "comment spans");
            Check.Equal(2, sheet.Comments[0].Start, "comment start");
            Check.Equal(6, sheet.Comments[0].Length, "comment length");
        }

        [Test]
        public void a_hash_in_the_middle_of_a_line_is_a_note()
        {
            Check.Equal(PianoKeyboard.IndexOf('4'), SheetParser.Parse("a#").Events[1].Keys[0], "E sharp plays F");
        }

        [Test]
        public void separator_weights_can_be_tuned_from_a_line_on()
        {
            Check.Sequence(new[] { 0, 1.0, 1.5, 3.5, 4.5, 4.75, 5 }, Beats("a|s\n# pipe: 2\n# fast: 1\nd|fg\n# space = 0,25\nh j"), "beats");
        }

        [Test]
        public void a_weight_out_of_range_is_ignored()
        {
            Check.Sequence(new[] { 0, 1.0 }, Beats("# pipe: 0\n# pipe: 99\n# pipe: x\na|s"), "beats");
        }

        [Test]
        public void time_follows_the_tempo()
        {
            Check.Sequence(new[] { 0, 500.0, 750 }, Times("a|s d", 120), "at 120");
            Check.Sequence(new[] { 0, 1000.0, 1500 }, Times("a|s d", 60), "at 60");
        }

        [Test]
        public void a_tempo_mark_changes_the_speed_from_that_point_on()
        {
            Check.Sequence(new[] { 0, 500.0, 1500, 2500 }, Times("a|s{bpm 60}|d|f", 120), "times");
        }

        [Test]
        public void a_pause_typed_before_a_tempo_mark_keeps_the_old_tempo()
        {
            Check.Sequence(new[] { 0, 1500.0 }, Times("a|{bpm 60}|s", 120), "pipe at 120 plus pipe at 60");
            Check.Sequence(new[] { 0, 500.0 }, Times("a|{bpm 60}s", 120), "only the pipe at 120");
        }

        [Test]
        public void notes_around_a_tempo_mark_with_no_pause_stay_adjacent()
        {
            Check.Sequence(new[] { 0, 250.0 }, Times("a{bpm 60}s", 120), "a quarter beat at the new tempo");
        }

        [Test]
        public void tempo_can_also_be_set_by_a_comment_or_a_plain_line()
        {
            Check.Sequence(new[] { 0, 500.0, 1500 }, Times("a|s\n# bpm: 60\n|d", 120), "comment form");
            Check.Sequence(new[] { 0, 500.0, 1500 }, Times("a|s\nTempo: 60\n|d", 120), "line form");
        }

        [Test]
        public void a_tempo_mark_before_the_first_note_sets_the_starting_tempo()
        {
            ParsedSheet sheet = SheetParser.Parse("# bpm: 95\na|s", new SheetOptions { Bpm = 120 });
            Check.Near(95, sheet.StartBpm, "start bpm");
            Check.True(!sheet.HasTempoChanges, "a mark before the first note is not a change");
            Check.Near(60000.0 / 95, sheet.Events[1].TimeMs, "second note");
        }

        [Test]
        public void tempo_changes_are_reported()
        {
            Check.True(SheetParser.Parse("a{bpm 90}s").HasTempoChanges, "mark between notes");
            Check.True(!SheetParser.Parse("as{bpm 90}").HasTempoChanges, "mark after the last note");
        }

        [Test]
        public void a_mark_remembers_where_its_number_is()
        {
            SheetMark mark = SheetParser.Parse("a{bpm 140}s").Marks[0];
            Check.Equal(SheetMarkKind.Tempo, mark.Kind, "kind");
            Check.Near(140, mark.Value, "value");
            Check.Equal(1, mark.EventIndex, "applies from the second note");
            Check.Equal(1, mark.SourceStart, "start");
            Check.Equal(9, mark.SourceLength, "length");
            Check.Equal(6, mark.ValueStart, "value start");
            Check.Equal(3, mark.ValueLength, "value length");
        }

        [Test]
        public void an_impossible_tempo_is_read_as_notes()
        {
            ParsedSheet sheet = SheetParser.Parse("{bpm 5}");
            Check.Equal(0, sheet.Marks.Count, "marks");
            Check.Equal(4, sheet.Events.Count, "b, p, m and 5 are keys");
        }

        [Test]
        public void transposition_moves_every_note()
        {
            ParsedSheet sheet = SheetParser.Parse("t[ts]", new SheetOptions { Transpose = 2 });
            Check.Equal(26, sheet.Events[0].Keys[0], "C4 up two semitones");
            Check.Sequence(new[] { 26, 38 }, sheet.Events[1].Keys, "chord");
            Check.Equal(2, sheet.StartTranspose, "start transposition");
        }

        [Test]
        public void transposition_can_be_left_to_the_game()
        {
            ParsedSheet sheet = SheetParser.Parse("t", new SheetOptions { Transpose = -5, ApplyTranspose = false });
            Check.Equal(24, sheet.Events[0].Keys[0], "written key");
            Check.Equal(-5, sheet.StartTranspose, "still reported");
        }

        [Test]
        public void a_note_pushed_off_the_keyboard_folds_by_an_octave()
        {
            ParsedSheet up = SheetParser.Parse("m", new SheetOptions { Transpose = 1 });
            Check.Equal(49, up.Events[0].Keys[0], "C7 plus one becomes C sharp 6");
            Check.Equal(1, up.FoldedNotes, "folded up");

            ParsedSheet down = SheetParser.Parse("1t", new SheetOptions { Transpose = -3 });
            Check.Equal(9, down.Events[0].Keys[0], "C2 minus three becomes A2");
            Check.Equal(1, down.FoldedNotes, "only the low note folds");
        }

        [Test]
        public void transposition_can_change_inside_the_sheet()
        {
            ParsedSheet sheet = SheetParser.Parse("t{transpose 1}t\nTranspose: -2\nt\n(Transposição +3)\nt");
            Check.Sequence(new[] { 24, 25, 22, 27 }, sheet.Events.Select(e => e.Keys[0]), "keys");
            Check.Equal(3, sheet.Marks.Count, "marks");
            Check.Equal(0, sheet.IgnoredChars, "setting lines are not noise");
        }

        [Test]
        public void a_line_that_only_looks_like_a_setting_is_played()
        {
            Check.Equal(2, SheetParser.Parse("t5").Events.Count, "two notes");
        }

        [Test]
        public void the_sheet_reports_its_size()
        {
            ParsedSheet sheet = SheetParser.Parse("a|[sdf]|[gh]", new SheetOptions { Bpm = 60 });
            Check.Equal(6, sheet.NoteCount, "notes");
            Check.Equal(3, sheet.MaxChord, "largest chord");
            Check.Near(3000, sheet.DurationMs, "last onset plus one beat");
        }

        [Test]
        public void an_empty_sheet_has_no_duration()
        {
            ParsedSheet sheet = SheetParser.Parse("  \n# nothing\n", new SheetOptions { Bpm = 80 });
            Check.Equal(0, sheet.Events.Count, "events");
            Check.Near(0, sheet.DurationMs, "duration");
            Check.Near(80, sheet.StartBpm, "start bpm");
            Check.Equal(-1, sheet.EventIndexAt(0), "no event to find");
        }

        [Test]
        public void a_text_position_finds_the_note_written_there_or_the_next_one()
        {
            ParsedSheet sheet = SheetParser.Parse("a [sd] f");
            Check.Sequence(new[] { 0, 1, 1, 1, 1, 1, 2, 2, 2 }, Enumerable.Range(0, 9).Select(sheet.EventIndexAt), "positions");
        }

        [Test]
        public void a_time_finds_the_note_sounding_then()
        {
            ParsedSheet sheet = SheetParser.Parse("a|s|d", new SheetOptions { Bpm = 60 });
            Check.Sequence(new[] { 0, 0, 1, 1, 2, 2 }, new[] { 0.0, 999, 1000, 1500, 2000, 9000 }.Select(sheet.EventIndexAtTime), "times");
        }

        [Test]
        public void every_note_knows_where_it_is_written()
        {
            ParsedSheet sheet = SheetParser.Parse("a [s d]{fg}");
            Check.Sequence(new[] { 0, 2, 2, 8, 9 }, sheet.Events.Select(e => e.SourceStart), "starts");
            Check.Sequence(new[] { 1, 5, 5, 1, 1 }, sheet.Events.Select(e => e.SourceLength), "lengths");
        }

        [Test]
        public void every_bar_of_a_real_sheet_has_the_same_length()
        {
            // Three bars from a real Virtual Piano sheet, one per line: each spans two beats.
            ParsedSheet sheet = SheetParser.Parse("[8f] w [tf]|\n[9d] e [yd]|\n[0s] r u");
            Check.Sequence(new[] { 0, 0.5, 1, 2, 2.5, 3, 4, 4.5, 5 }, sheet.Events.Select(e => e.Beat), "beats");
        }
    }
}
