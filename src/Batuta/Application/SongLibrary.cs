using System;
using System.Collections.Generic;
using Batuta.Domain;

namespace Batuta.Application
{
    public enum SongProblem
    {
        None,
        MissingTitle,
        MissingSheet
    }

    public sealed class ImportReport
    {
        public int Added;      // new songs
        public int Merged;     // sheets added as another level of a song already in the library
        public int Skipped;    // empty files and sheets the library already has
        public Song Last;

        public int Total
        {
            get { return Added + Merged; }
        }
    }

    // The player's songs, kept sorted by title.
    public sealed class SongLibrary
    {
        private readonly ISongStore _store;
        private readonly List<Song> _songs = new List<Song>();

        public SongLibrary(ISongStore store)
        {
            _store = store;
            Reload();
        }

        public IList<Song> Songs
        {
            get { return _songs; }
        }

        public string Location
        {
            get { return _store.Location; }
        }

        public void Reload()
        {
            _songs.Clear();
            _songs.AddRange(_store.LoadAll());
            Sort();
        }

        public Song Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (Song song in _songs)
            {
                if (string.Equals(song.Id, id, StringComparison.OrdinalIgnoreCase)) return song;
            }
            return null;
        }

        // Every word of the query has to appear in the title, the artist or the genre.
        public IList<Song> Search(string query)
        {
            string[] words = SongText.Fold(query).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return new List<Song>(_songs);

            var found = new List<Song>();
            foreach (Song song in _songs)
            {
                string haystack = SongText.Fold(song.Title + " " + song.Artist + " " + song.Genre);
                bool all = true;
                foreach (string word in words)
                {
                    if (haystack.IndexOf(word, StringComparison.Ordinal) < 0)
                    {
                        all = false;
                        break;
                    }
                }
                if (all) found.Add(song);
            }
            return found;
        }

        public static SongProblem Check(Song song)
        {
            if (string.IsNullOrWhiteSpace(song.Title)) return SongProblem.MissingTitle;
            if (song.FirstLevel == 0) return SongProblem.MissingSheet;
            return SongProblem.None;
        }

        // Stores the song, replacing the saved one with the same Id.
        public SongProblem Save(Song song)
        {
            SongProblem problem = Check(song);
            if (problem != SongProblem.None) return problem;

            song.Title = song.Title.Trim();
            song.Artist = (song.Artist ?? "").Trim();
            song.Genre = (song.Genre ?? "").Trim();
            song.Source = (song.Source ?? "").Trim();

            Song saved = Find(song.Id);
            _store.Save(song);
            if (saved != null) _songs.Remove(saved);
            _songs.Add(song);
            Sort();
            return SongProblem.None;
        }

        public void Delete(Song song)
        {
            Song saved = Find(song.Id);
            if (saved == null) return;
            _store.Delete(saved);
            _songs.Remove(saved);
        }

        public string Export(Song song)
        {
            return SongFile.Write(song);
        }

        // Adds the song in `text`. A plain sheet takes its title, level and transposition from the
        // file name; a sheet for a song the library already has becomes another level of it.
        public ImportReport Import(string text, string fileName)
        {
            var report = new ImportReport();
            Import(text, fileName, report);
            return report;
        }

        public void Import(string text, string fileName, ImportReport report)
        {
            NameGuess guess = SongText.GuessFromFileName(fileName);
            bool native = SongFile.LooksNative(text);
            Song incoming = SongFile.Read(text, native ? fileName : guess.Title, guess.Level);

            if (!native)
            {
                if (incoming.Artist.Length == 0) incoming.Artist = guess.Artist;
                SongLevel only = incoming.Level(incoming.FirstLevel);
                if (only != null && !only.Transpose.HasValue) only.Transpose = guess.Transpose;
            }
            if (Check(incoming) != SongProblem.None)
            {
                report.Skipped++;
                return;
            }

            Song existing = FindByTitle(incoming.Title, incoming.Artist);
            if (existing == null)
            {
                Save(incoming);
                report.Added++;
                report.Last = incoming;
                return;
            }

            Song merged = existing.Clone();
            var leftover = new Song { Title = incoming.Title, Artist = incoming.Artist, Genre = incoming.Genre, Source = incoming.Source };
            bool changed = false;
            for (int level = 1; level <= Song.LevelCount; level++)
            {
                SongLevel sheet = incoming.Level(level);
                if (sheet == null) continue;

                SongLevel taken = merged.Level(level);
                if (taken == null)
                {
                    merged.SetLevel(level, sheet);
                    changed = true;
                }
                else if (SongFile.NormalizeSheet(taken.Sheet) != SongFile.NormalizeSheet(sheet.Sheet))
                {
                    leftover.SetLevel(level, sheet);   // another arrangement at the same level
                }
            }

            if (changed)
            {
                if (merged.Artist.Length == 0) merged.Artist = incoming.Artist;
                if (merged.Genre.Length == 0) merged.Genre = incoming.Genre;
                Save(merged);
                report.Merged++;
                report.Last = merged;
            }
            if (leftover.FirstLevel != 0)
            {
                leftover.Title = FreeTitle(leftover.Title, leftover.Artist);
                Save(leftover);
                report.Added++;
                report.Last = leftover;
            }
            else if (!changed)
            {
                report.Skipped++;
            }
        }

        private Song FindByTitle(string title, string artist)
        {
            string wanted = SongText.Fold(title).Trim();
            string wantedArtist = SongText.Fold(artist).Trim();
            foreach (Song song in _songs)
            {
                if (SongText.Fold(song.Title).Trim() != wanted) continue;
                string songArtist = SongText.Fold(song.Artist).Trim();
                if (wantedArtist.Length == 0 || songArtist.Length == 0 || songArtist == wantedArtist) return song;
            }
            return null;
        }

        private string FreeTitle(string title, string artist)
        {
            for (int n = 2; ; n++)
            {
                string candidate = string.Format("{0} ({1})", title, n);
                if (FindByTitle(candidate, artist) == null) return candidate;
            }
        }

        private void Sort()
        {
            _songs.Sort((a, b) =>
            {
                int byTitle = string.Compare(SongText.Fold(a.Title), SongText.Fold(b.Title), StringComparison.Ordinal);
                return byTitle != 0 ? byTitle : string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase);
            });
        }
    }
}
