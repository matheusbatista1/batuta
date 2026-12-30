using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Batuta.Domain
{
    // The text format a song is stored and shared in. It stays readable in Notepad:
    //
    //   # Batuta song
    //   # title: Ode to Joy
    //   # artist: Beethoven
    //
    //   # level: 1
    //   # bpm: 120
    //   u|u|i|o|...
    //
    // A plain sheet with no "# level:" line is read as one level, so files saved by the first
    // version of the app ("# bpm: 95" followed by the sheet) and raw pasted sheets still open.
    public static class SongFile
    {
        public const string Extension = ".txt";
        public const int DefaultLevel = 2;

        private const string Signature = "# Batuta song";
        private static readonly Regex Field = new Regex(@"^#\s*(?<key>[A-Za-z]+)\s*[:=]\s*(?<value>.*)$", RegexOptions.CultureInvariant);

        public static bool LooksNative(string text)
        {
            return text != null && Regex.IsMatch(text, @"^#\s*(level|title)\s*[:=]", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        }

        public static string Write(Song song)
        {
            var text = new StringBuilder();
            text.Append(Signature).Append("\r\n");
            AppendField(text, "title", song.Title);
            AppendField(text, "artist", song.Artist);
            AppendField(text, "genre", song.Genre);
            AppendField(text, "source", song.Source);

            for (int number = 1; number <= Song.LevelCount; number++)
            {
                SongLevel level = song.Level(number);
                if (level == null) continue;

                text.Append("\r\n");
                AppendField(text, "level", number.ToString(CultureInfo.InvariantCulture));
                if (level.Bpm.HasValue) AppendField(text, "bpm", FormatNumber(level.Bpm.Value));
                if (level.Transpose.HasValue) AppendField(text, "transpose", level.Transpose.Value.ToString(CultureInfo.InvariantCulture));
                if (level.Sustain != Sustain.Unset) AppendField(text, "sustain", level.Sustain == Sustain.On ? "on" : "off");
                text.Append(NormalizeSheet(level.Sheet).Replace("\n", "\r\n")).Append("\r\n");
            }
            return text.ToString();
        }

        public static Song Read(string text, string fallbackTitle)
        {
            return Read(text, fallbackTitle, DefaultLevel);
        }

        public static Song Read(string text, string fallbackTitle, int fallbackLevel)
        {
            var song = new Song();
            int number = 0;              // 0 while still in the song header
            SongLevel level = null;
            bool readingFields = false;  // a level opens with its "# bpm/transpose/sustain" lines
            var sheet = new StringBuilder();

            foreach (string raw in (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                string line = raw.Trim();
                Match field = Field.Match(line);
                string key = field.Success ? field.Groups["key"].Value.ToLowerInvariant() : null;
                string value = field.Success ? field.Groups["value"].Value.Trim() : null;

                if (key == "level")
                {
                    Commit(song, number, level, sheet);
                    int parsed;
                    number = int.TryParse(value, out parsed) ? Math.Max(1, Math.Min(Song.LevelCount, parsed)) : fallbackLevel;
                    level = new SongLevel();
                    readingFields = true;
                    continue;
                }

                if (number == 0)
                {
                    if (key == "title") { song.Title = value; continue; }
                    if (key == "artist") { song.Artist = value; continue; }
                    if (key == "genre") { song.Genre = value; continue; }
                    if (key == "source") { song.Source = value; continue; }
                    if (line.Length == 0 || line.StartsWith(Signature, StringComparison.OrdinalIgnoreCase)) continue;

                    number = Math.Max(1, Math.Min(Song.LevelCount, fallbackLevel));
                    level = new SongLevel();
                    readingFields = true;
                }

                if (readingFields)
                {
                    if (line.Length == 0) continue;
                    if (key == "bpm")
                    {
                        double bpm;
                        if (TryNumber(value, out bpm) && bpm >= SheetOptions.MinBpm && bpm <= SheetOptions.MaxBpm) level.Bpm = bpm;
                        continue;
                    }
                    if (key == "transpose")
                    {
                        double semitones;
                        if (TryNumber(value, out semitones) && Math.Abs(semitones) <= SheetOptions.MaxTranspose) level.Transpose = (int)semitones;
                        continue;
                    }
                    if (key == "sustain")
                    {
                        level.Sustain = ParseSustain(value);
                        continue;
                    }
                    readingFields = false;
                }

                sheet.Append(raw.TrimEnd()).Append('\n');
            }
            Commit(song, number, level, sheet);

            if (string.IsNullOrWhiteSpace(song.Title)) song.Title = (fallbackTitle ?? "").Trim();
            return song;
        }

        // Line endings as "\n", no blank lines around the sheet, no trailing spaces.
        public static string NormalizeSheet(string sheet)
        {
            string[] lines = (sheet ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            int first = 0;
            int last = lines.Length - 1;
            while (first <= last && lines[first].Trim().Length == 0) first++;
            while (last >= first && lines[last].Trim().Length == 0) last--;

            var text = new StringBuilder();
            for (int i = first; i <= last; i++)
            {
                if (i > first) text.Append('\n');
                text.Append(lines[i].TrimEnd());
            }
            return text.ToString();
        }

        public static string FormatNumber(double value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static void Commit(Song song, int number, SongLevel level, StringBuilder sheet)
        {
            if (level != null)
            {
                level.Sheet = NormalizeSheet(sheet.ToString());
                song.SetLevel(number, level);
            }
            sheet.Length = 0;
        }

        private static void AppendField(StringBuilder text, string key, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            text.Append("# ").Append(key).Append(": ").Append(value.Trim().Replace("\r", " ").Replace("\n", " ")).Append("\r\n");
        }

        private static bool TryNumber(string text, out double value)
        {
            return double.TryParse((text ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static Sustain ParseSustain(string value)
        {
            switch ((value ?? "").ToLowerInvariant())
            {
                case "on":
                case "yes":
                case "true":
                case "1":
                case "sim":
                    return Sustain.On;
                case "off":
                case "no":
                case "false":
                case "0":
                case "nao":
                case "não":
                    return Sustain.Off;
                default:
                    return Sustain.Unset;
            }
        }
    }
}
