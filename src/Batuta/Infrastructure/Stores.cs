using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Batuta.Application;
using Batuta.Domain;
using Microsoft.VisualBasic.FileIO;

namespace Batuta.Infrastructure
{
    // Where the app keeps the player's songs and settings: %AppData%\Batuta, or the folder
    // given with --data.
    public sealed class AppPaths
    {
        public readonly string Root;
        public readonly string Songs;
        public readonly string Settings;

        public AppPaths(string root)
        {
            Root = string.IsNullOrWhiteSpace(root)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppInfo.Name)
                : Path.GetFullPath(root);
            Songs = Path.Combine(Root, "songs");
            Settings = Path.Combine(Root, "settings.ini");
            Directory.CreateDirectory(Songs);
        }
    }

    // One text file per song, named after its title, so the folder stays browsable by hand.
    public sealed class FileSongStore : ISongStore
    {
        private const int MaxNameLength = 80;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private readonly string _folder;

        public FileSongStore(string folder)
        {
            _folder = folder;
        }

        public string Location
        {
            get { return _folder; }
        }

        public IList<Song> LoadAll()
        {
            var songs = new List<Song>();
            foreach (string path in Directory.GetFiles(_folder, "*" + SongFile.Extension))
            {
                try
                {
                    string name = Path.GetFileNameWithoutExtension(path);
                    Song song = SongFile.Read(File.ReadAllText(path, Encoding.UTF8), name);
                    if (song.FirstLevel == 0) continue;
                    song.Id = name;
                    songs.Add(song);
                }
                catch (IOException)
                {
                    // a file another program is holding is skipped; the rest of the library still loads
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
            return songs;
        }

        public void Save(Song song)
        {
            string wanted = FileName(song.Title);
            string id = KeepsName(song.Id, wanted) ? song.Id : FreeName(wanted);

            File.WriteAllText(PathOf(id), SongFile.Write(song), Utf8);
            if (song.Id != null && !string.Equals(song.Id, id, StringComparison.OrdinalIgnoreCase)) File.Delete(PathOf(song.Id));
            song.Id = id;
        }

        // Deleted songs go to the Recycle Bin, so a wrong click can be undone.
        public void Delete(Song song)
        {
            string path = PathOf(song.Id);
            if (File.Exists(path)) FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }

        private string PathOf(string id)
        {
            return Path.Combine(_folder, id + SongFile.Extension);
        }

        private static bool KeepsName(string id, string wanted)
        {
            if (id == null) return false;
            return string.Equals(id, wanted, StringComparison.OrdinalIgnoreCase)
                || id.StartsWith(wanted + " (", StringComparison.OrdinalIgnoreCase);
        }

        private string FreeName(string wanted)
        {
            if (!File.Exists(PathOf(wanted))) return wanted;
            for (int n = 2; ; n++)
            {
                string candidate = string.Format(CultureInfo.InvariantCulture, "{0} ({1})", wanted, n);
                if (!File.Exists(PathOf(candidate))) return candidate;
            }
        }

        public static string FileName(string title)
        {
            var name = new StringBuilder();
            foreach (char c in (title ?? "").Trim())
            {
                bool invalid = c < 32 || Array.IndexOf(Path.GetInvalidFileNameChars(), c) >= 0;
                name.Append(invalid ? ' ' : c);
            }
            string clean = name.ToString().Trim(' ', '.');
            while (clean.Contains("  ")) clean = clean.Replace("  ", " ");
            if (clean.Length > MaxNameLength) clean = clean.Substring(0, MaxNameLength).Trim(' ', '.');
            if (clean.Length == 0) clean = "song";

            // CON, NUL, COM1 and friends are not usable as file names on Windows.
            string upper = clean.ToUpperInvariant();
            if (upper == "CON" || upper == "PRN" || upper == "AUX" || upper == "NUL"
                || (upper.Length == 4 && (upper.StartsWith("COM") || upper.StartsWith("LPT")) && char.IsDigit(upper[3])))
            {
                clean = "_" + clean;
            }
            return clean;
        }
    }

    // settings.ini: one "key=value" per line. Anything unreadable falls back to its default.
    public sealed class FileSettingsStore : ISettingsStore
    {
        private readonly string _path;

        public FileSettingsStore(string path)
        {
            _path = path;
        }

        public AppSettings Load()
        {
            var settings = new AppSettings();
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(_path))
                {
                    foreach (string line in File.ReadAllLines(_path, Encoding.UTF8))
                    {
                        int separator = line.IndexOf('=');
                        if (separator > 0) values[line.Substring(0, separator).Trim()] = line.Substring(separator + 1).Trim();
                    }
                }
            }
            catch (IOException)
            {
                return settings;
            }
            catch (UnauthorizedAccessException)
            {
                return settings;
            }

            settings.PlayKey = Text(values, "playkey", settings.PlayKey);
            settings.StopKey = Text(values, "stopkey", settings.StopKey);
            settings.LeadInMs = (int)Number(values, "leadin", settings.LeadInMs, AppSettings.MinLeadInMs, AppSettings.MaxLeadInMs);
            settings.AutoResume = Flag(values, "autoresume", settings.AutoResume);
            settings.SendMode = Choice(values, "sendmode", settings.SendMode);
            settings.AppTransposes = Flag(values, "apptransposes", settings.AppTransposes);
            settings.Theme = Choice(values, "theme", settings.Theme);
            settings.AlwaysOnTop = Flag(values, "alwaysontop", settings.AlwaysOnTop);
            settings.MiniOpacity = (int)Number(values, "miniopacity", settings.MiniOpacity, AppSettings.MinOpacity, 100);
            settings.Visualizer = Choice(values, "visualizer", settings.Visualizer);
            settings.MiniVisualizer = Flag(values, "minivisualizer", settings.MiniVisualizer);
            settings.LastSong = Text(values, "lastsong", settings.LastSong);
            settings.LastLevel = (int)Number(values, "lastlevel", settings.LastLevel, 1, Song.LevelCount);
            settings.DemosSeeded = Flag(values, "demosseeded", settings.DemosSeeded);
            settings.GuideSeen = Flag(values, "guideseen", settings.GuideSeen);
            settings.Left = Number(values, "left", settings.Left, -100000, 100000);
            settings.Top = Number(values, "top", settings.Top, -100000, 100000);
            settings.Width = Number(values, "width", settings.Width, 200, 10000);
            settings.Height = Number(values, "height", settings.Height, 200, 10000);
            settings.MiniLeft = Number(values, "minileft", settings.MiniLeft, -100000, 100000);
            settings.MiniTop = Number(values, "minitop", settings.MiniTop, -100000, 100000);
            return settings;
        }

        public void Save(AppSettings settings)
        {
            var text = new StringBuilder();
            Append(text, "playkey", settings.PlayKey);
            Append(text, "stopkey", settings.StopKey);
            Append(text, "leadin", settings.LeadInMs);
            Append(text, "autoresume", settings.AutoResume);
            Append(text, "sendmode", settings.SendMode);
            Append(text, "apptransposes", settings.AppTransposes);
            Append(text, "theme", settings.Theme);
            Append(text, "alwaysontop", settings.AlwaysOnTop);
            Append(text, "miniopacity", settings.MiniOpacity);
            Append(text, "visualizer", settings.Visualizer);
            Append(text, "minivisualizer", settings.MiniVisualizer);
            Append(text, "lastsong", settings.LastSong);
            Append(text, "lastlevel", settings.LastLevel);
            Append(text, "demosseeded", settings.DemosSeeded);
            Append(text, "guideseen", settings.GuideSeen);
            Append(text, "left", settings.Left);
            Append(text, "top", settings.Top);
            Append(text, "width", settings.Width);
            Append(text, "height", settings.Height);
            Append(text, "minileft", settings.MiniLeft);
            Append(text, "minitop", settings.MiniTop);

            try
            {
                File.WriteAllText(_path, text.ToString(), new UTF8Encoding(false));
            }
            catch (IOException)
            {
                // losing a preference is better than crashing on exit
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private static void Append(StringBuilder text, string key, object value)
        {
            string written = value is double
                ? (double.IsNaN((double)value) ? "" : ((double)value).ToString("0.##", CultureInfo.InvariantCulture))
                : Convert.ToString(value, CultureInfo.InvariantCulture);
            text.Append(key).Append('=').Append(written).Append("\r\n");
        }

        private static string Text(Dictionary<string, string> values, string key, string fallback)
        {
            string value;
            return values.TryGetValue(key, out value) ? value : fallback;
        }

        private static bool Flag(Dictionary<string, string> values, string key, bool fallback)
        {
            string value;
            bool parsed;
            return values.TryGetValue(key, out value) && bool.TryParse(value, out parsed) ? parsed : fallback;
        }

        private static double Number(Dictionary<string, string> values, string key, double fallback, double min, double max)
        {
            string value;
            double parsed;
            if (!values.TryGetValue(key, out value)) return fallback;
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)) return fallback;
            return parsed < min || parsed > max ? fallback : parsed;
        }

        private static T Choice<T>(Dictionary<string, string> values, string key, T fallback) where T : struct
        {
            string value;
            T parsed;
            return values.TryGetValue(key, out value) && Enum.TryParse(value, true, out parsed) && Enum.IsDefined(typeof(T), parsed) ? parsed : fallback;
        }
    }

    // The public-domain songs that ship inside the app, so a first run has something to play.
    public static class DemoSongs
    {
        private const string Prefix = "Batuta.Assets.Demo.";

        public static IList<KeyValuePair<string, string>> All()
        {
            var songs = new List<KeyValuePair<string, string>>();
            Assembly assembly = typeof(DemoSongs).Assembly;
            foreach (string resource in assembly.GetManifestResourceNames())
            {
                if (!resource.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                using (var reader = new StreamReader(assembly.GetManifestResourceStream(resource), Encoding.UTF8))
                {
                    string name = Path.GetFileNameWithoutExtension(resource.Substring(Prefix.Length));
                    songs.Add(new KeyValuePair<string, string>(name, reader.ReadToEnd()));
                }
            }
            return songs;
        }
    }
}
