using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Batuta.Domain
{
    public sealed class SheetOptions
    {
        public const double DefaultBpm = 120;
        public const double MinBpm = 10;
        public const double MaxBpm = 999;
        public const int MaxTranspose = 24;

        public double Bpm = DefaultBpm;      // tempo at the start of the sheet
        public int Transpose;                // transposition at the start of the sheet
        public bool ApplyTranspose = true;   // false keeps the written keys and only reports the marks
    }

    // One note or chord.
    public sealed class SheetEvent
    {
        public double Beat;        // onset, in beats from the start
        public double TimeMs;      // onset at normal speed
        public double Bpm;         // tempo in effect at the onset
        public int[] Keys;         // keyboard indices pressed together, already transposed
        public int SourceStart;    // where the note sits in the sheet text
        public int SourceLength;
    }

    public enum SheetMarkKind
    {
        Tempo,
        Transpose
    }

    // A tempo or transposition change written inside the sheet.
    public sealed class SheetMark
    {
        public SheetMarkKind Kind;
        public double Value;
        public int EventIndex;     // the first event the mark applies to
        public int SourceStart;
        public int SourceLength;
        public int ValueStart;     // where the number sits, so it can be rewritten
        public int ValueLength;
    }

    public struct TextSpan
    {
        public int Start;
        public int Length;
    }

    public sealed class ParsedSheet
    {
        public static readonly ParsedSheet Empty = new ParsedSheet();

        public readonly List<SheetEvent> Events = new List<SheetEvent>();
        public readonly List<SheetMark> Marks = new List<SheetMark>();
        public readonly List<TextSpan> Comments = new List<TextSpan>();

        public double DurationMs;    // last onset plus one beat for the note to ring
        public int NoteCount;
        public int MaxChord;
        public int IgnoredChars;     // characters that are neither keys nor notation
        public int FoldedNotes;      // notes the transposition pushed off the keyboard
        public double StartBpm;
        public int StartTranspose;

        public bool HasTempoChanges
        {
            get
            {
                foreach (SheetMark mark in Marks)
                {
                    if (mark.Kind == SheetMarkKind.Tempo && mark.EventIndex > 0 && mark.EventIndex < Events.Count) return true;
                }
                return false;
            }
        }

        // The event written at `textPosition`, or the next one after it. -1 when the sheet is empty.
        public int EventIndexAt(int textPosition)
        {
            int low = 0;
            int high = Events.Count - 1;
            int found = Events.Count - 1;
            while (low <= high)
            {
                int middle = (low + high) / 2;
                SheetEvent candidate = Events[middle];
                if (candidate.SourceStart + candidate.SourceLength > textPosition)
                {
                    found = middle;
                    high = middle - 1;
                }
                else
                {
                    low = middle + 1;
                }
            }
            return found;
        }

        // The last event that starts at or before `timeMs`. -1 when the sheet is empty.
        public int EventIndexAtTime(double timeMs)
        {
            int low = 0;
            int high = Events.Count - 1;
            int found = Events.Count > 0 ? 0 : -1;
            while (low <= high)
            {
                int middle = (low + high) / 2;
                if (Events[middle].TimeMs <= timeMs)
                {
                    found = middle;
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }
            return found;
        }
    }

    // Turns Virtual Piano notation into timed key presses.
    //
    //   asdf          notes in quick succession
    //   a s d f       one note per space
    //   a|s  a-s      a pause; every extra | or - (or a space next to it) makes it longer
    //   [asd]         notes played together
    //   [a s d] {asd} a fast roll
    //   {bpm 140}     the tempo from this point on; "# bpm: 140" or a line "Tempo: 140" do the same
    //   {transpose 2} the transposition from this point on; a line "Transpose: 2" does the same
    //   # ...         a comment line. "# pipe: 1", "# space: 0.5" and "# fast: 0.25" set how many
    //                 beats each separator lasts from that line on (those are the defaults)
    //
    // Uppercase letters and !@$%^*( are the black keys. Line breaks are layout only, except that a
    // line break alone between two notes counts as one space. The notation carries no exact
    // rhythm, so these weights are a convention, not a fact about the song.
    public sealed class SheetParser
    {
        private const double RollBeats = 0.125;
        private const double MaxSeparatorBeats = 16;

        private static readonly Regex Setting = new Regex(
            @"^\s*\(?\s*(?<name>[a-zçã]+)\s*[:=]?\s*(?<value>[+-]?\d+(?:[.,]\d+)?)\s*\)?\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private readonly string _text;
        private readonly bool _applyTranspose;
        private readonly ParsedSheet _sheet = new ParsedSheet();
        private readonly List<int> _keys = new List<int>();
        private double _pipeBeats = 1.0;
        private double _spaceBeats = 0.5;
        private double _fastBeats = 0.25;
        private double _bpm;
        private int _transpose;
        private double _beat;
        private double _timeMs;
        private int _pipes;
        private int _spaces;
        private int _lineBreaks;
        private double _carryBeats;     // pauses typed before a tempo mark, already timed at the old tempo
        private double _carryMs;
        private bool _explicitGap;

        private SheetParser(string text, SheetOptions options)
        {
            _text = text;
            _bpm = ClampBpm(options.Bpm);
            _transpose = options.Transpose;
            _applyTranspose = options.ApplyTranspose;
        }

        public static ParsedSheet Parse(string text)
        {
            return Parse(text, null);
        }

        public static ParsedSheet Parse(string text, SheetOptions options)
        {
            var parser = new SheetParser(text ?? "", options ?? new SheetOptions());
            parser.Run();
            return parser._sheet;
        }

        public static double ClampBpm(double bpm)
        {
            if (double.IsNaN(bpm)) return SheetOptions.DefaultBpm;
            return Math.Max(SheetOptions.MinBpm, Math.Min(SheetOptions.MaxBpm, bpm));
        }

        private double BeatMs
        {
            get { return 60000.0 / _bpm; }
        }

        private void Run()
        {
            int i = 0;
            bool atLineStart = true;

            while (i < _text.Length)
            {
                char c = _text[i];

                if (char.IsWhiteSpace(c))
                {
                    bool lineBreak = false;
                    for (; i < _text.Length && char.IsWhiteSpace(_text[i]); i++)
                    {
                        if (_text[i] == '\n') lineBreak = true;
                    }
                    if (lineBreak)
                    {
                        _lineBreaks++;
                        atLineStart = true;
                    }
                    else if (!atLineStart)
                    {
                        _spaces++;
                    }
                    continue;
                }

                if (atLineStart)
                {
                    int end = _text.IndexOf('\n', i);
                    if (end < 0) end = _text.Length;
                    int contentEnd = end > i && _text[end - 1] == '\r' ? end - 1 : end;

                    bool consumed;
                    if (c == '#')
                    {
                        _sheet.Comments.Add(new TextSpan { Start = i, Length = contentEnd - i });
                        ApplySetting(i + 1, contentEnd, i, contentEnd - i, true);
                        consumed = true;
                    }
                    else
                    {
                        consumed = ApplySetting(i, contentEnd, i, contentEnd - i, false);
                        if (consumed) _sheet.Comments.Add(new TextSpan { Start = i, Length = contentEnd - i });
                    }

                    if (consumed)
                    {
                        i = Math.Min(_text.Length, end + 1);   // the line's own break is not a pause
                        continue;
                    }
                }

                atLineStart = false;

                if (c == '|' || c == '-')
                {
                    _pipes++;
                    i++;
                }
                else if (c == '[')
                {
                    i = ReadChord(i);
                }
                else if (c == '{')
                {
                    i = ReadBraces(i);
                }
                else
                {
                    int key = PianoKeyboard.IndexOf(c);
                    if (key >= 0)
                    {
                        _keys.Clear();
                        AddKey(key);
                        Emit(i, 1, false);
                    }
                    else if (c != ']' && c != '}')
                    {
                        _sheet.IgnoredChars++;
                    }
                    i++;
                }
            }

            int count = _sheet.Events.Count;
            if (count == 0)
            {
                _sheet.StartBpm = _bpm;
                _sheet.StartTranspose = _transpose;
            }
            else
            {
                SheetEvent last = _sheet.Events[count - 1];
                _sheet.DurationMs = last.TimeMs + 60000.0 / last.Bpm;
            }
        }

        // Reads the "[...]" that opens at `open` and returns the index right after it.
        // An unclosed group ends with its line.
        private int ReadChord(int open)
        {
            int end = open + 1;
            while (end < _text.Length && _text[end] != ']' && _text[end] != '\n') end++;
            bool closed = end < _text.Length && _text[end] == ']';
            int next = closed ? end + 1 : end;

            _keys.Clear();
            bool rolling = false;
            for (int i = open + 1; i <= end; i++)
            {
                bool boundary = i == end || char.IsWhiteSpace(_text[i]);
                if (!boundary)
                {
                    int key = PianoKeyboard.IndexOf(_text[i]);
                    if (key >= 0) AddKey(key);
                    else _sheet.IgnoredChars++;
                    continue;
                }
                if (_keys.Count == 0) continue;

                Emit(open, next - open, rolling);
                _keys.Clear();
                rolling = true;
            }
            return next;
        }

        // "{bpm 140}" and "{transpose 2}" are marks; any other "{...}" is a fast run of notes.
        private int ReadBraces(int open)
        {
            int end = open + 1;
            while (end < _text.Length && _text[end] != '}' && _text[end] != '\n') end++;
            bool closed = end < _text.Length && _text[end] == '}';
            int next = closed ? end + 1 : end;

            if (closed && ApplySetting(open + 1, end, open, next - open, false)) return next;

            bool rolling = false;
            for (int i = open + 1; i < end; i++)
            {
                int key = PianoKeyboard.IndexOf(_text[i]);
                if (key < 0)
                {
                    if (!char.IsWhiteSpace(_text[i])) _sheet.IgnoredChars++;
                    continue;
                }
                _keys.Clear();
                AddKey(key);
                Emit(i, 1, rolling);
                rolling = true;
            }
            return next;
        }

        private void AddKey(int key)
        {
            if (_applyTranspose && _transpose != 0)
            {
                bool folded;
                key = PianoKeyboard.Transpose(key, _transpose, out folded);
                if (folded) _sheet.FoldedNotes++;
            }
            if (!_keys.Contains(key)) _keys.Add(key);
        }

        private void Emit(int start, int length, bool rolling)
        {
            if (_sheet.Events.Count > 0)
            {
                double beats;
                if (rolling) beats = RollBeats;
                else if (_pipes > 0 || _spaces > 0 || _explicitGap) beats = _pipes * _pipeBeats + _spaces * _spaceBeats;
                else beats = _lineBreaks > 0 ? _spaceBeats : _fastBeats;

                _beat += _carryBeats + beats;
                _timeMs += _carryMs + beats * BeatMs;
            }
            else
            {
                _sheet.StartBpm = _bpm;
                _sheet.StartTranspose = _transpose;
            }
            ResetGap();

            _sheet.Events.Add(new SheetEvent
            {
                Beat = _beat,
                TimeMs = _timeMs,
                Bpm = _bpm,
                Keys = _keys.ToArray(),
                SourceStart = start,
                SourceLength = length
            });
            _sheet.NoteCount += _keys.Count;
            if (_keys.Count > _sheet.MaxChord) _sheet.MaxChord = _keys.Count;
        }

        private void ResetGap()
        {
            _pipes = 0;
            _spaces = 0;
            _lineBreaks = 0;
            _carryBeats = 0;
            _carryMs = 0;
            _explicitGap = false;
        }

        // Reads "name: value" from _text[from..to). Comment lines may also tune the separators.
        // Returns false when the text is not a setting, so the caller can read it as notes.
        private bool ApplySetting(int from, int to, int markStart, int markLength, bool comment)
        {
            Match match = Setting.Match(_text.Substring(from, to - from));
            if (!match.Success) return false;

            string name = match.Groups["name"].Value.ToLowerInvariant().Replace('ç', 'c').Replace('ã', 'a');
            Group number = match.Groups["value"];
            double value;
            if (!double.TryParse(number.Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;

            if (name == "bpm" || name == "tempo" || name == "speed" || name == "velocidade")
            {
                if (value < SheetOptions.MinBpm || value > SheetOptions.MaxBpm) return false;
                SettleGap();
                _bpm = value;
                AddMark(SheetMarkKind.Tempo, value, markStart, markLength, from + number.Index, number.Length);
                return true;
            }
            if (name == "transpose" || name == "transposition" || name == "transposicao")
            {
                if (value != Math.Floor(value) || Math.Abs(value) > SheetOptions.MaxTranspose) return false;
                _transpose = (int)value;
                AddMark(SheetMarkKind.Transpose, value, markStart, markLength, from + number.Index, number.Length);
                return true;
            }
            if (!comment) return false;

            if (value > 0 && value <= MaxSeparatorBeats)
            {
                if (name == "pipe") _pipeBeats = value;
                else if (name == "space") _spaceBeats = value;
                else if (name == "fast") _fastBeats = value;
            }
            return true;
        }

        // Pauses typed before a tempo mark still run at the tempo they were written under.
        private void SettleGap()
        {
            if (_sheet.Events.Count > 0)
            {
                double beats = _pipes * _pipeBeats + _spaces * _spaceBeats;
                if (beats > 0)
                {
                    _carryBeats += beats;
                    _carryMs += beats * BeatMs;
                    _explicitGap = true;
                }
            }
            _pipes = 0;
            _spaces = 0;
        }

        private void AddMark(SheetMarkKind kind, double value, int start, int length, int valueStart, int valueLength)
        {
            _sheet.Marks.Add(new SheetMark
            {
                Kind = kind,
                Value = value,
                EventIndex = _sheet.Events.Count,
                SourceStart = start,
                SourceLength = length,
                ValueStart = valueStart,
                ValueLength = valueLength
            });
        }
    }
}
