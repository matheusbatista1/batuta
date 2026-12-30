using System.Collections.Generic;
using System.Linq;
using Batuta.Application;
using Batuta.Domain;

namespace Batuta.Tests.Application
{
    internal sealed class MemorySongStore : ISongStore
    {
        public readonly Dictionary<string, Song> Saved = new Dictionary<string, Song>();
        private int _next;

        public string Location
        {
            get { return "memory"; }
        }

        public IList<Song> LoadAll()
        {
            return Saved.Values.Select(song => song.Clone()).ToList();
        }

        public void Save(Song song)
        {
            if (song.Id == null) song.Id = "song-" + (++_next);
            Saved[song.Id] = song.Clone();
        }

        public void Delete(Song song)
        {
            Saved.Remove(song.Id);
        }
    }

    public sealed class SongLibraryTests
    {
        private readonly MemorySongStore _store = new MemorySongStore();
        private readonly SongLibrary _library;

        public SongLibraryTests()
        {
            _library = new SongLibrary(_store);
        }

        private static Song Make(string title, string artist, int level, string sheet)
        {
            var song = new Song { Title = title, Artist = artist };
            song.SetLevel(level, new SongLevel { Sheet = sheet });
            return song;
        }

        private string Titles()
        {
            return string.Join(",", _library.Songs.Select(song => song.Title));
        }

        [Test]
        public void songs_are_kept_sorted_by_title_ignoring_accents_and_case()
        {
            _library.Save(Make("zelda", "", 1, "a"));
            _library.Save(Make("Óbito", "", 1, "a"));
            _library.Save(Make("numb", "", 1, "a"));
            Check.Equal("numb,Óbito,zelda", Titles(), "order");
        }

        [Test]
        public void a_song_needs_a_title_and_a_sheet()
        {
            Check.Equal(SongProblem.MissingTitle, _library.Save(Make("  ", "", 1, "a")), "blank title");
            Check.Equal(SongProblem.MissingSheet, _library.Save(new Song { Title = "T" }), "no sheet");
            Check.Equal(0, _store.Saved.Count, "nothing stored");
        }

        [Test]
        public void saving_again_replaces_the_song()
        {
            Song song = Make("Numb", "", 2, "a");
            _library.Save(song);
            Song edited = song.Clone();
            edited.Title = "Numb (live)";
            _library.Save(edited);

            Check.Equal("Numb (live)", Titles(), "one song, renamed");
            Check.Equal(1, _store.Saved.Count, "one stored");
        }

        [Test]
        public void deleting_removes_the_song_from_the_store()
        {
            Song song = Make("Numb", "", 2, "a");
            _library.Save(song);
            _library.Delete(song);
            Check.Equal(0, _library.Songs.Count + _store.Saved.Count, "gone");
        }

        [Test]
        public void search_matches_every_word_in_title_artist_or_genre()
        {
            _library.Save(Make("Nothing Else Matters", "Metallica", 2, "a"));
            _library.Save(Make("Óbito's Theme", "Naruto", 2, "a"));

            Check.Equal("Óbito's Theme", string.Join(",", _library.Search("obito").Select(s => s.Title)), "accent");
            Check.Equal("Nothing Else Matters", string.Join(",", _library.Search("metal nothing").Select(s => s.Title)), "two words, two fields");
            Check.Equal(0, _library.Search("metallica naruto").Count, "no song has both");
            Check.Equal(2, _library.Search("  ").Count, "blank query lists everything");
        }

        [Test]
        public void a_plain_sheet_takes_its_details_from_the_file_name()
        {
            ImportReport report = _library.Import("# bpm: 75\nasdf", "Nothing Else Matters intermadiate -5");

            Song song = _library.Songs.Single();
            Check.Equal(1, report.Added, "added");
            Check.Equal("Nothing Else Matters", song.Title, "title");
            Check.Equal(75.0, song.Level(2).Bpm.Value, "bpm from the file");
            Check.Equal(-5, song.Level(2).Transpose.Value, "transposition from the name");
        }

        [Test]
        public void a_second_difficulty_becomes_another_level_of_the_same_song()
        {
            _library.Import("asdf", "My Heart Will Go On (Titanic) 4");
            ImportReport report = _library.Import("ghjk", "My Heart Will Go On (Titanic) expert");

            Song song = _library.Songs.Single();
            Check.Equal(1, report.Merged, "merged");
            Check.Equal("asdf", song.Level(2).Sheet, "level 2");
            Check.Equal(4, song.Level(2).Transpose.Value, "level 2 keeps its transposition");
            Check.Equal("ghjk", song.Level(3).Sheet, "level 3");
        }

        [Test]
        public void another_arrangement_at_the_same_level_becomes_its_own_song()
        {
            _library.Import("asdf", "Obito’s Theme INTERMEDIATE -5");
            ImportReport report = _library.Import("ghjk", "Obito’s Theme INTERMEDIATE");

            Check.Equal(1, report.Added, "added");
            Check.Equal("Obito’s Theme,Obito’s Theme (2)", Titles(), "two songs");
        }

        [Test]
        public void the_same_sheet_twice_is_skipped()
        {
            _library.Import("asdf\n", "You're Beautiful");
            ImportReport report = _library.Import("asdf  \r\n\r\n", "You're Beautiful");

            Check.Equal(1, report.Skipped, "skipped");
            Check.Equal(1, _library.Songs.Count, "still one song");
        }

        [Test]
        public void a_file_written_by_the_app_keeps_its_own_details()
        {
            Song original = Make("Ode to Joy", "Beethoven", 1, "u|u|i|o");
            original.Level(1).Transpose = 2;
            ImportReport report = _library.Import(SongFile.Write(original), "whatever 7");

            Song song = _library.Songs.Single();
            Check.Equal(1, report.Added, "added");
            Check.Equal("Ode to Joy", song.Title, "title");
            Check.Equal("Beethoven", song.Artist, "artist");
            Check.Equal(2, song.Level(1).Transpose.Value, "the name does not override the file");
        }

        [Test]
        public void an_empty_file_is_skipped()
        {
            ImportReport report = _library.Import("# bpm: 90\n\n", "Nothing here");
            Check.Equal(1, report.Skipped, "skipped");
            Check.Equal(0, _library.Songs.Count, "nothing added");
        }

        [Test]
        public void songs_with_the_same_title_by_different_artists_stay_apart()
        {
            _library.Save(Make("Angel", "Massive Attack", 2, "a"));
            _library.Import("# title: Angel\n# artist: Sarah McLachlan\n# level: 2\nsdf", "angel");
            Check.Equal(2, _library.Songs.Count, "two songs");
        }
    }
}
