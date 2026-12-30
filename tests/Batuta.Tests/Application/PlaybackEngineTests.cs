using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Batuta.Application;
using Batuta.Domain;

namespace Batuta.Tests.Application
{
    // Time that only moves when the engine waits: a whole song plays in an instant and every key
    // lands at an exact, repeatable moment. StopAt freezes it mid-song, for the tests that pause,
    // seek or take the game away.
    internal sealed class TestClock : IClock
    {
        private readonly object _lock = new object();
        private double _now;
        private double _horizon = double.MaxValue;

        public double NowMs
        {
            get { lock (_lock) return _now; }
        }

        public bool Frozen
        {
            get { lock (_lock) return _now >= _horizon; }
        }

        public void StopAt(double ms)
        {
            lock (_lock) _horizon = ms;
        }

        public void Resume()
        {
            lock (_lock) _horizon = double.MaxValue;
        }

        public void Sleep(int milliseconds)
        {
            Pass(milliseconds);
        }

        public void Spin()
        {
            Pass(1.0 / 64);   // a power of two, so the sums stay exact
        }

        public void Begin()
        {
        }

        public void End()
        {
        }

        private void Pass(double ms)
        {
            lock (_lock)
            {
                if (_now < _horizon)
                {
                    _now = Math.Min(_now + ms, _horizon);
                    return;
                }
            }
            Thread.Sleep(1);   // frozen: real time passes instead, and the engine keeps noticing a cancel
        }
    }

    // Records what the engine types, and when.
    internal sealed class FakeOutput : IKeyOutput
    {
        private readonly IClock _clock;
        private readonly List<KeyValuePair<double, string>> _log = new List<KeyValuePair<double, string>>();
        public volatile bool Reachable = true;
        public volatile bool Accepts = true;
        public volatile int LoseFocusAfterPresses = -1;
        private int _presses;

        public FakeOutput(IClock clock)
        {
            _clock = clock;
        }

        public bool CanSend()
        {
            return Reachable;
        }

        public bool Press(char[] keys)
        {
            Add("+" + new string(keys));
            if (++_presses == LoseFocusAfterPresses) Reachable = false;
            return Accepts;
        }

        public bool Release(char[] keys)
        {
            Add("-" + new string(keys));
            return Accepts;
        }

        public bool Shift(bool down)
        {
            Add(down ? "+Shift" : "-Shift");
            return Accepts;
        }

        private void Add(string action)
        {
            lock (_log) _log.Add(new KeyValuePair<double, string>(_clock.NowMs, action));
        }

        public string Actions
        {
            get { lock (_log) return string.Join(" ", _log.Select(entry => entry.Value)); }
        }

        public string Presses
        {
            get { lock (_log) return string.Join(" ", _log.Where(e => e.Value[0] == '+' && e.Value != "+Shift").Select(e => e.Value.Substring(1))); }
        }

        public double TimeOf(string action)
        {
            lock (_log) return _log.First(entry => entry.Value == action).Key;
        }
    }

    public sealed class PlaybackEngineTests
    {
        private readonly TestClock _clock = new TestClock();
        private readonly PlaybackEngine _engine;
        private readonly FakeOutput _output;
        private int _finished;

        public PlaybackEngineTests()
        {
            _engine = new PlaybackEngine(_clock);
            _output = new FakeOutput(_clock);
        }

        private static PlaybackOptions Fast()
        {
            return new PlaybackOptions { LeadInMs = 0, ResumeDelayMs = 20 };
        }

        private static PlaybackOptions Legato()
        {
            PlaybackOptions options = Fast();
            options.Legato = true;
            return options;
        }

        private void Load(string sheet, double bpm)
        {
            _engine.Load(SheetParser.Parse(sheet, new SheetOptions { Bpm = bpm }));
        }

        // The engine works on a thread of its own; this is how a test lets it get somewhere.
        private static bool WaitFor(Func<bool> condition)
        {
            Stopwatch waited = Stopwatch.StartNew();
            while (!condition())
            {
                if (waited.ElapsedMilliseconds > 5000) return false;
                Thread.Sleep(1);
            }
            return true;
        }

        private void Play(PlaybackOptions options)
        {
            _finished = _engine.FinishedCount;
            _engine.Play(_output, options);
        }

        private void WaitForTheEnd()
        {
            Check.True(WaitFor(() => _engine.FinishedCount > _finished), "the song ends");
        }

        private void PlayToTheEnd(PlaybackOptions options)
        {
            Play(options);
            WaitForTheEnd();
        }

        // Plays until the clock stops at `ms`. From there on the engine stands still, mid-song.
        private void PlayUntil(double ms, PlaybackOptions options)
        {
            _clock.StopAt(ms);
            Play(options);
            Check.True(WaitFor(() => _clock.Frozen), "the song gets to where time stops");
        }

        [Test]
        public void notes_are_pressed_and_released_in_order()
        {
            Load("as[df]", 600);
            PlayToTheEnd(Fast());
            Check.Equal("+a -a +s -s +df -df", _output.Actions, "actions");
            Check.Equal(PlaybackState.Stopped, _engine.State, "state after the last note");
        }

        [Test]
        public void a_black_key_is_wrapped_in_shift()
        {
            Load("T", 600);
            PlayToTheEnd(Fast());
            Check.Equal("+Shift +t -t -Shift", _output.Actions, "actions");
        }

        [Test]
        public void a_mixed_chord_presses_the_white_keys_before_shift()
        {
            Load("[aS]", 600);
            PlayToTheEnd(Fast());
            Check.Equal("+a +Shift +s -s -Shift -a", _output.Actions, "actions");
            Check.Near(PlaybackEngine.ShiftStaggerMs, _output.TimeOf("+Shift") - _output.TimeOf("+a"), "Shift waits for the white keys");
        }

        [Test]
        public void notes_start_exactly_on_the_beat()
        {
            Load("a|s|d", 600);   // one beat is 100 ms
            PlayToTheEnd(Fast());
            Check.Near(0, _output.TimeOf("+a"), "first note");
            Check.Near(100, _output.TimeOf("+s"), "second note");
            Check.Near(200, _output.TimeOf("+d"), "third note");
        }

        [Test]
        public void a_delay_inside_one_note_does_not_push_the_next()
        {
            Load("[aS]|d", 600);
            PlayToTheEnd(Fast());
            Check.Near(100, _output.TimeOf("+d") - _output.TimeOf("+a"), "the next note, despite the wait for Shift");
        }

        [Test]
        public void a_tapped_key_is_released_long_before_the_next_note()
        {
            Load("a|s", 300);   // 200 ms apart
            PlayToTheEnd(Fast());
            Check.Near(PlaybackEngine.HoldMs, _output.TimeOf("-a") - _output.TimeOf("+a"), "hold");
        }

        [Test]
        public void a_fast_run_holds_each_key_for_half_the_gap()
        {
            Load("as", 300);   // 50 ms apart
            PlayToTheEnd(Fast());
            Check.Near(25, _output.TimeOf("-a") - _output.TimeOf("+a"), "hold");
        }

        [Test]
        public void legato_holds_a_key_until_just_before_the_next_note()
        {
            Load("a|s", 300);
            PlayToTheEnd(Legato());
            Check.Equal("+a -a +s -s", _output.Actions, "released before the next note");
            Check.Near(188, _output.TimeOf("-a") - _output.TimeOf("+a"), "held for the 200 ms gap, less 12 ms to let go");
        }

        [Test]
        public void legato_lets_go_of_shift_while_the_black_key_stays_down()
        {
            Load("T|a", 300);
            PlayToTheEnd(Legato());
            Check.Equal("+Shift +t -Shift -t +a -a", _output.Actions, "actions");
            Check.Near(PlaybackEngine.HoldMs, _output.TimeOf("-Shift"), "Shift goes up after a tap");
            Check.Near(188, _output.TimeOf("-t"), "the key outlasts it");
        }

        [Test]
        public void speed_scales_the_whole_song()
        {
            Load("a|s", 300);
            _engine.Speed = 2;
            PlayToTheEnd(Fast());
            Check.Near(100, _output.TimeOf("+s") - _output.TimeOf("+a"), "200 ms at double speed");
        }

        [Test]
        public void the_position_follows_the_clock_while_playing()
        {
            Load("a|s|d", 300);
            _engine.Speed = 2;
            PlayUntil(60, Fast());
            Check.Near(120, _engine.PositionMs, "60 ms at double speed");
            _engine.Stop();
        }

        [Test]
        public void the_countdown_delays_the_first_note()
        {
            Load("a", 600);
            PlayUntil(100, new PlaybackOptions { LeadInMs = 150 });
            Check.Equal(PlaybackState.CountingIn, _engine.State, "state during the countdown");
            Check.Near(50, _engine.CountInRemainingMs, "what is left of the countdown");
            Check.Equal("", _output.Actions, "nothing typed yet");

            _clock.Resume();
            WaitForTheEnd();
            Check.Near(150, _output.TimeOf("+a"), "first note");
        }

        [Test]
        public void playback_waits_for_the_game_before_the_first_note()
        {
            Load("as", 600);
            _output.Reachable = false;
            PlayUntil(100, Fast());

            Check.Equal(PlaybackState.Waiting, _engine.State, "state");
            Check.True(_engine.FocusLost, "reports the game is out of reach");
            Check.Equal("", _output.Actions, "nothing typed");

            _output.Reachable = true;
            Check.True(WaitFor(() => _engine.State == PlaybackState.CountingIn), "counts in once the game is there");
            _clock.Resume();
            WaitForTheEnd();
            Check.Equal("a s", _output.Presses, "presses");
            Check.Near(120, _output.TimeOf("+a"), "first note, after the short countdown");
        }

        [Test]
        public void losing_the_game_waits_and_then_carries_on_from_the_same_note()
        {
            Load("a|s|d|f", 600);
            _output.LoseFocusAfterPresses = 2;
            PlayUntil(250, Fast());

            Check.Equal(PlaybackState.Waiting, _engine.State, "state");
            Check.Equal(2, _engine.Index, "the next note is the third");
            Check.Equal("a s", _output.Presses, "nothing typed while away");

            _output.Reachable = true;
            Check.True(WaitFor(() => _engine.State == PlaybackState.CountingIn), "counts in once the game is back");
            _clock.Resume();
            WaitForTheEnd();
            Check.Equal("a s d f", _output.Presses, "every note exactly once");
            Check.Near(270, _output.TimeOf("+d"), "third note, after the short countdown");
        }

        [Test]
        public void without_auto_resume_losing_the_game_pauses()
        {
            Load("a|s|d", 600);
            _output.LoseFocusAfterPresses = 1;
            PlaybackOptions options = Fast();
            options.AutoResume = false;
            Play(options);

            Check.True(WaitFor(() => _engine.State == PlaybackState.Paused), "pauses");
            Check.True(_engine.FocusLost, "says why");

            _output.Reachable = true;
            PlayToTheEnd(options);
            Check.Equal("a s d", _output.Presses, "every note exactly once");
        }

        [Test]
        public void pause_keeps_the_place_and_play_resumes()
        {
            Load("a|s|d", 300);
            PlayUntil(250, Fast());
            _engine.Pause();

            Check.Equal(PlaybackState.Paused, _engine.State, "state");
            Check.Equal(2, _engine.Index, "index");
            Check.Near(400, _engine.PositionMs, "position is the next note");

            _clock.Resume();
            PlayToTheEnd(Fast());
            Check.Equal("a s d", _output.Presses, "every note exactly once");
        }

        [Test]
        public void pause_releases_the_keys_it_holds()
        {
            Load("[aS]|d", 60);
            PlayUntil(30, Legato());   // the chord just went down, Shift included
            _engine.Pause();
            Check.Equal("+a +Shift +s -s -Shift -a", _output.Actions, "everything released");
        }

        [Test]
        public void pause_releases_a_key_that_outlasted_shift()
        {
            Load("[aS]|d", 60);
            PlayUntil(500, Legato());
            _engine.Pause();
            Check.Equal("+a +Shift +s -Shift -s -a", _output.Actions, "everything released");
        }

        [Test]
        public void stop_goes_back_to_the_start()
        {
            Load("a|s|d", 300);
            PlayUntil(250, Fast());
            _engine.Stop();

            Check.Equal(PlaybackState.Stopped, _engine.State, "state");
            Check.Equal(0, _engine.Index, "index");
            Check.Equal("a s", _output.Presses, "the third note never played");
        }

        [Test]
        public void playback_starts_from_the_chosen_note()
        {
            Load("a|s|d|f", 600);
            _engine.StartIndex = 2;
            PlayToTheEnd(Fast());

            Check.Equal("d f", _output.Presses, "presses");
            Check.Equal(2, _engine.Index, "returns to the chosen start");
        }

        [Test]
        public void seeking_while_playing_jumps_without_stopping()
        {
            Load("a|s|d|f|g", 200);
            PlayUntil(100, Fast());
            _engine.Seek(3);
            Check.True(_engine.IsActive, "still playing");

            _clock.Resume();
            WaitForTheEnd();
            Check.Equal("a f g", _output.Presses, "skipped to the fourth note");
            Check.Near(100, _output.TimeOf("+f"), "the note it jumped to plays at once");
        }

        [Test]
        public void seeking_while_paused_moves_the_place()
        {
            Load("a|s|d", 600);
            PlayUntil(50, Fast());
            _engine.Pause();
            _engine.Seek(2);

            Check.Equal(PlaybackState.Paused, _engine.State, "state");
            Check.Equal(2, _engine.Index, "index");
        }

        [Test]
        public void a_refused_key_press_is_reported()
        {
            Load("a", 600);
            _output.Accepts = false;
            PlayToTheEnd(Fast());
            Check.True(_engine.SendFailed, "send failed");
        }

        [Test]
        public void an_empty_sheet_does_not_play()
        {
            Load("# nothing", 120);
            _engine.Play(_output, Fast());
            Check.Equal(PlaybackState.Stopped, _engine.State, "state");
            Check.Near(0, _engine.PositionMs, "position");
        }

        [Test]
        public void loading_a_sheet_stops_the_one_playing()
        {
            Load("a|s|d", 60);
            PlayUntil(20, Fast());   // the first key is still down
            Load("f", 60);

            Check.Equal(PlaybackState.Stopped, _engine.State, "state");
            Check.Equal(0, _engine.Index, "index");
            Check.Equal("+a -a", _output.Actions, "the held key was released");
        }
    }
}
