using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Batuta.Domain
{
    // What a file name such as "Nothing Else Matters intermediate -5" says about the song in it.
    public sealed class NameGuess
    {
        public string Title = "";
        public string Artist = "";
        public int Level = SongFile.DefaultLevel;
        public int? Transpose;
    }

    public static class SongText
    {
        private static readonly Regex TrailingNumber = new Regex(@"\s+(?<n>[+-]?\d{1,2})\s*$", RegexOptions.CultureInvariant);
        private static readonly Regex Easy = new Regex(@"\b(eas\w*|f[aá]cil|begin\w*|inician\w*|simple\w*)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Medium = new Regex(@"\b(interm\w*|medium|m[eé]dio|normal)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Hard = new Regex(@"\b(hard\w*|expert\w*|advanc\w*|avan[cç]\w*|dif[ií]cil|master\w*|insane)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // People name their sheet files after the song, its difficulty and its transposition.
        public static NameGuess GuessFromFileName(string name)
        {
            var guess = new NameGuess();
            string text = (name ?? "").Trim();

            Match number = TrailingNumber.Match(text);
            int transpose;
            if (number.Success && int.TryParse(number.Groups["n"].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out transpose)
                && Math.Abs(transpose) <= 12)
            {
                guess.Transpose = transpose;
                text = text.Substring(0, number.Index);
            }

            if (TakeWord(ref text, Easy)) guess.Level = 1;
            else if (TakeWord(ref text, Hard)) guess.Level = 3;
            else if (TakeWord(ref text, Medium)) guess.Level = 2;

            text = Regex.Replace(text, @"\(\s*\)|\[\s*\]", " ");
            text = Regex.Replace(text, @"\s{2,}", " ").Trim(' ', '-', '_', ',', '.');

            int dash = text.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0 && dash < text.Length - 3)
            {
                guess.Artist = text.Substring(0, dash).Trim();
                text = text.Substring(dash + 3).Trim();
            }

            guess.Title = text;
            return guess;
        }

        private static bool TakeWord(ref string text, Regex word)
        {
            Match match = word.Match(text);
            if (!match.Success) return false;
            text = text.Remove(match.Index, match.Length);
            return true;
        }

        // Lowercase and without accents, so "obito" finds "Óbito".
        public static string Fold(string text)
        {
            string decomposed = (text ?? "").Normalize(NormalizationForm.FormD);
            var folded = new StringBuilder(decomposed.Length);
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) folded.Append(char.ToLowerInvariant(c));
            }
            return folded.ToString();
        }

        // "1:46" for 106 000 ms.
        public static string FormatTime(double milliseconds)
        {
            int seconds = (int)Math.Round(Math.Max(0, milliseconds) / 1000.0);
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", seconds / 60, seconds % 60);
        }

        // Accepts "2:22", "2m22" or plain seconds.
        public static bool TryParseTime(string text, out double milliseconds)
        {
            milliseconds = 0;
            Match match = Regex.Match((text ?? "").Trim(), @"^(?:(?<m>\d{1,3})\s*[:m]\s*)?(?<s>\d{1,5})\s*s?$");
            if (!match.Success) return false;

            int minutes = match.Groups["m"].Success ? int.Parse(match.Groups["m"].Value, CultureInfo.InvariantCulture) : 0;
            int seconds = int.Parse(match.Groups["s"].Value, CultureInfo.InvariantCulture);
            milliseconds = (minutes * 60 + seconds) * 1000.0;
            return milliseconds > 0;
        }

        // Multiplies the level's tempo, and every tempo mark inside its sheet, by `factor`.
        public static void ScaleTempo(SongLevel level, double factor)
        {
            ParsedSheet parsed = level.Parse(false);
            var marks = new List<SheetMark>();
            foreach (SheetMark mark in parsed.Marks)
            {
                if (mark.Kind == SheetMarkKind.Tempo) marks.Add(mark);
            }

            var sheet = new StringBuilder(level.Sheet);
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                string scaled = SongFile.FormatNumber(SheetParser.ClampBpm(Math.Round(marks[i].Value * factor)));
                sheet.Remove(marks[i].ValueStart, marks[i].ValueLength).Insert(marks[i].ValueStart, scaled);
            }
            level.Sheet = sheet.ToString();
            level.Bpm = SheetParser.ClampBpm(Math.Round((level.Bpm ?? SheetOptions.DefaultBpm) * factor));
        }
    }
}
