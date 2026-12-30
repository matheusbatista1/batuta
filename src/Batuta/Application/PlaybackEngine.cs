using System;
using System.Collections.Generic;
using System.Threading;
using Batuta.Domain;

namespace Batuta.Application
{
    public enum PlaybackState
    {
        Stopped,
        Waiting,      // the game is not ready to receive keys yet
        CountingIn,   // the short countdown before the first note
        Playing,
        Paused
    }

    public sealed class PlaybackOptions
    {
        public int LeadInMs = 800;
        public int ResumeDelayMs = 700;   // countdown after the game comes back
        public bool AutoResume = true;    // false: losing the game pauses until the player resumes
        public bool Legato;               // hold every key until just before the next note
    }

    // Plays a sheet on a background thread. Load, Play, Pause, Stop and Seek are meant to be
    // called from a single thread (the UI); the read-only properties are safe from any thread.
    public sealed class PlaybackEngine
    {
        public const int HoldMs = 45;            // how long a tapped key stays down
        public const int ShiftStaggerMs = 20;    // see PlayEvent
        private const int ReleaseLeadMs = 12;    // a held key goes up this long before the next note
        private const int MaxHoldMs = 2500;
        private const int PollMs = 30;

        private static readonly char[] NoKeys = new char[0];

        private readonly IClock _clock;
        private readonly object _anchorLock = new object();

        private ParsedSheet _sheet = ParsedSheet.Empty;
        private char[][] _plain = new char[0][];
        private char[][] _sharp = new char[0][];
        private Thread _thread;
        private IKeyOutput _output;
        private PlaybackOptions _options = new PlaybackOptions();

        private volatile bool _cancel;
        private volatile int _index;                 // next event to play
        private volatile int _startIndex;
        private volatile PlaybackState _state = PlaybackState.Stopped;
        private volatile bool _focusLost;
        private volatile bool _sendFailed;
        private volatile int _finishedCount;
        private double _countInUntil;

        // The song position follows the clock: position = anchorPosition + (now - anchorWall) * speed.
        private double _anchorWall;
        private double _anchorPosition;
        private double _speed = 1.0;

        public PlaybackEngine(IClock clock)
        {
            _clock = clock;
        }

        public ParsedSheet Sheet { get { return _sheet; } }
        public PlaybackState State { get { return _state; } }
        public int Index { get { return _index; } }

        // True while the game is out of reach: before the first note, or after it lost the focus.
        public bool FocusLost { get { return _focusLost; } }

        // True when the system refused key presses since the last Play.
        public bool SendFailed { get { return _sendFailed; } }

        // Counts the songs played to the end, so a caller can notice that one just finished.
        public int FinishedCount { get { return _finishedCount; } }

        public bool IsActive
        {
            get
            {
                PlaybackState state = _state;
                return state == PlaybackState.Playing || state == PlaybackState.Waiting || state == PlaybackState.CountingIn;
            }
        }

        public double CountInRemainingMs
        {
            get { return _state == PlaybackState.CountingIn ? Math.Max(0, Volatile.Read(ref _countInUntil) - Now) : 0; }
        }

        // 1.0 plays the sheet as written. Takes effect at once, also while playing.
        public double Speed
        {
            get { lock (_anchorLock) return _speed; }
            set
            {
                double speed = Math.Max(0.25, Math.Min(3.0, value));
                lock (_anchorLock)
                {
                    double now = Now;
                    _anchorPosition = _anchorPosition + (now - _anchorWall) * _speed;
                    _anchorWall = now;
                    _speed = speed;
                }
            }
        }

        // Where playback starts, and where it returns to after the song ends or is stopped.
        public int StartIndex
        {
            get { return _startIndex; }
            set
            {
                _startIndex = Clamp(value);
                if (_state == PlaybackState.Stopped) _index = _startIndex;
            }
        }

        public double PositionMs
        {
            get
            {
                List<SheetEvent> events = _sheet.Events;
                if (events.Count == 0) return 0;

                if (_state == PlaybackState.Playing)
                {
                    double position;
                    lock (_anchorLock) position = _anchorPosition + (Now - _anchorWall) * _speed;
                    return Math.Max(0, Math.Min(_sheet.DurationMs, position));
                }
                int index = _index;
                return index < events.Count ? events[index].TimeMs : _sheet.DurationMs;
            }
        }

        public void Load(ParsedSheet sheet)
        {
            Halt();
            _sheet = sheet ?? ParsedSheet.Empty;

            int count = _sheet.Events.Count;
            _plain = new char[count][];
            _sharp = new char[count][];
            var plain = new List<char>();
            var sharp = new List<char>();
            for (int i = 0; i < count; i++)
            {
                plain.Clear();
                sharp.Clear();
                foreach (int key in _sheet.Events[i].Keys)
                {
                    (PianoKeyboard.IsBlack(key) ? sharp : plain).Add(PianoKeyboard.PhysicalKey(key));
                }
                _plain[i] = plain.Count == 0 ? NoKeys : plain.ToArray();
                _sharp[i] = sharp.Count == 0 ? NoKeys : sharp.ToArray();
            }

            _startIndex = 0;
            _index = 0;
            _focusLost = false;
            _state = PlaybackState.Stopped;
        }

        // Starts, or resumes, typing into `output`. When the game is not ready the engine waits
        // for it, and it stops typing as soon as the game goes away, so keys never land elsewhere.
        public void Play(IKeyOutput output, PlaybackOptions options)
        {
            Halt();
            if (_sheet.Events.Count == 0 || output == null) return;
            if (_index >= _sheet.Events.Count) _index = _startIndex;

            _output = output;
            _options = options ?? new PlaybackOptions();
            Start(_options.LeadInMs);
        }

        public void Pause()
        {
            if (!IsActive) return;
            Halt();
            // The worker may have finished the song in the meantime; then it stays stopped.
            if (IsActive) _state = PlaybackState.Paused;
        }

        public void Stop()
        {
            Halt();
            _index = _startIndex;
            _focusLost = false;
            _state = PlaybackState.Stopped;
        }

        // Jumps to an event. Playback carries on from there when it was running.
        public void Seek(int index)
        {
            bool wasActive = IsActive;
            Halt();
            _index = Clamp(index);
            if (wasActive && _output != null) Start(0);
            else if (_state != PlaybackState.Stopped) _state = PlaybackState.Paused;
        }

        private int Clamp(int index)
        {
            return Math.Max(0, Math.Min(Math.Max(0, _sheet.Events.Count - 1), index));
        }

        private double Now
        {
            get { return _clock.NowMs; }
        }

        private void Start(int leadInMs)
        {
            _cancel = false;
            _focusLost = false;
            _sendFailed = false;
            _state = _output.CanSend() ? PlaybackState.CountingIn : PlaybackState.Waiting;
            Volatile.Write(ref _countInUntil, Now + leadInMs);

            IKeyOutput output = _output;
            PlaybackOptions options = _options;
            _thread = new Thread(() => Run(output, options, leadInMs));
            _thread.IsBackground = true;
            _thread.Priority = ThreadPriority.AboveNormal;
            _thread.Start();
        }

        private void Halt()
        {
            Thread thread = _thread;
            if (thread == null) return;
            _cancel = true;
            thread.Join();
            _thread = null;
        }

        private void Run(IKeyOutput output, PlaybackOptions options, int leadInMs)
        {
            _clock.Begin();
            try
            {
                List<SheetEvent> events = _sheet.Events;
                int i = _index;
                int leadIn = leadInMs;

                while (true)
                {
                    if (!output.CanSend())
                    {
                        _focusLost = true;
                        _state = PlaybackState.Waiting;
                        while (!output.CanSend())
                        {
                            if (_cancel) return;
                            _clock.Sleep(PollMs);
                        }
                        leadIn = Math.Max(leadIn, options.ResumeDelayMs);
                    }
                    _focusLost = false;

                    if (leadIn > 0)
                    {
                        double until = Now + leadIn;
                        Volatile.Write(ref _countInUntil, until);
                        _state = PlaybackState.CountingIn;
                        if (!SleepUntil(until)) return;
                        leadIn = 0;
                        if (!output.CanSend()) continue;
                    }

                    lock (_anchorLock)
                    {
                        _anchorPosition = events[i].TimeMs;
                        _anchorWall = Now;
                    }
                    _state = PlaybackState.Playing;

                    bool lost = false;
                    for (; i < events.Count; i++)
                    {
                        if (!WaitForEvent(events[i])) return;
                        if (!output.CanSend())
                        {
                            lost = true;
                            break;
                        }
                        bool finished = PlayEvent(events, i, output, options.Legato);
                        _index = i + 1;
                        if (!finished) return;
                    }

                    if (!lost)
                    {
                        _index = _startIndex;
                        _state = PlaybackState.Stopped;
                        _finishedCount++;
                        return;
                    }

                    _focusLost = true;
                    if (!options.AutoResume)
                    {
                        _state = PlaybackState.Paused;
                        return;
                    }
                    leadIn = options.ResumeDelayMs;
                }
            }
            finally
            {
                _clock.End();
            }
        }

        // Presses and releases one event. Returns false when playback was cancelled meanwhile.
        private bool PlayEvent(List<SheetEvent> events, int i, IKeyOutput output, bool legato)
        {
            char[] plain = _plain[i];
            char[] sharp = _sharp[i];

            if (plain.Length > 0) Note(output.Press(plain));
            bool sharpDown = false;
            if (sharp.Length > 0)
            {
                bool reachable = true;
                if (plain.Length > 0)
                {
                    // A game that samples Shift once per frame would turn the white keys of a mixed
                    // chord into black ones if Shift went down in the same frame as them.
                    bool waited = SleepUntil(Now + ShiftStaggerMs);
                    // Long enough for the focus to have moved; the next note will notice and wait.
                    reachable = waited && output.CanSend();
                }
                if (reachable)
                {
                    Note(output.Shift(true));
                    Note(output.Press(sharp));
                    sharpDown = true;
                }
            }

            double pressedAt = Now;
            double nextDue = i + 1 < events.Count ? WallDue(events[i + 1].TimeMs) : pressedAt + HoldMs * 2;
            double tapUntil = pressedAt + Math.Min(HoldMs, Math.Max(0, nextDue - pressedAt) / 2);
            double holdUntil = legato
                ? Math.Max(tapUntil, Math.Min(nextDue - ReleaseLeadMs, pressedAt + MaxHoldMs))
                : tapUntil;

            bool cancelled = !SleepUntil(tapUntil);
            if (sharpDown && holdUntil > tapUntil && !cancelled)
            {
                Note(output.Shift(false));   // Shift only matters while the key goes down
                cancelled = !SleepUntil(holdUntil);
                Note(output.Release(sharp));
            }
            else
            {
                if (holdUntil > tapUntil && !cancelled) cancelled = !SleepUntil(holdUntil);
                if (sharpDown)
                {
                    Note(output.Release(sharp));
                    Note(output.Shift(false));
                }
            }
            if (plain.Length > 0) Note(output.Release(plain));
            return !cancelled;
        }

        private void Note(bool sent)
        {
            if (!sent) _sendFailed = true;
        }

        private double WallDue(double positionMs)
        {
            lock (_anchorLock) return _anchorWall + (positionMs - _anchorPosition) / _speed;
        }

        // Every note is due relative to the anchor, not to when the previous one was actually
        // sent, so small delays do not add up over the song.
        private bool WaitForEvent(SheetEvent next)
        {
            while (true)
            {
                if (_cancel) return false;
                double remaining = WallDue(next.TimeMs) - Now;
                if (remaining <= 0) return true;
                Nap(remaining);
            }
        }

        private bool SleepUntil(double wallMs)
        {
            while (true)
            {
                if (_cancel) return false;
                double remaining = wallMs - Now;
                if (remaining <= 0) return true;
                Nap(remaining);
            }
        }

        private void Nap(double remainingMs)
        {
            if (remainingMs > 20) _clock.Sleep(10);
            else if (remainingMs > 2) _clock.Sleep(1);
            else _clock.Spin();   // a sleep is too coarse for the last couple of milliseconds
        }
    }
}
