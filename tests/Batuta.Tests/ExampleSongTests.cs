using System.Collections.Generic;
using System.IO;
using Batuta.Domain;

namespace Batuta.Tests
{
    // The songs built into the app are the first thing a new player opens.
    public sealed class ExampleSongTests
    {
        private static List<Song> Examples()
        {
            var songs = new List<Song>();
            string folder = Path.Combine(ArchitectureTests.SourceRoot(), "Assets", "Demo");
            foreach (string file in Directory.GetFiles(folder, "*.txt"))
            {
                songs.Add(SongFile.Read(File.ReadAllText(file), Path.GetFileNameWithoutExtension(file)));
            }
            return songs;
        }

        private static ParsedSheet Parse(SongLevel level)
        {
            return SheetParser.Parse(level.Sheet, new SheetOptions
            {
                Bpm = level.Bpm ?? SheetOptions.DefaultBpm,
                Transpose = level.Transpose ?? 0
            });
        }

        [Test]
        public void every_example_song_reads_cleanly()
        {
            List<Song> songs = Examples();
            Check.True(songs.Count >= 4, "the example songs are found");

            foreach (Song song in songs)
            {
                Check.True(song.Title.Length > 0 && song.Artist.Length > 0 && song.Source.Length > 0, song.Title + " says what it is and where it comes from");

                int levels = 0;
                for (int number = 1; number <= Song.LevelCount; number++)
                {
                    SongLevel level = song.Level(number);
                    if (level == null) continue;
                    levels++;

                    ParsedSheet sheet = Parse(level);
                    string where = song.Title + ", level " + number;
                    Check.True(sheet.NoteCount > 0, where + " has notes");
                    Check.Equal(0, sheet.IgnoredChars, where + ": characters that are not notation");
                    Check.Equal(0, sheet.FoldedNotes, where + ": notes off the keyboard");
                }
                Check.True(levels > 0, song.Title + " has a level");
            }
        }
    }
}
