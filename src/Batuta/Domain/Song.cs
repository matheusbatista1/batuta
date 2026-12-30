namespace Batuta.Domain
{
    public enum Sustain
    {
        Unset,
        On,
        Off
    }

    // One arrangement of a song: its sheet and how the sheet asks to be played.
    public sealed class SongLevel
    {
        public string Sheet = "";
        public double? Bpm;
        public int? Transpose;
        public Sustain Sustain;

        public bool IsEmpty
        {
            get { return string.IsNullOrWhiteSpace(Sheet); }
        }

        public SheetOptions Options(bool applyTranspose)
        {
            return new SheetOptions
            {
                Bpm = Bpm ?? SheetOptions.DefaultBpm,
                Transpose = Transpose ?? 0,
                ApplyTranspose = applyTranspose
            };
        }

        public ParsedSheet Parse(bool applyTranspose)
        {
            return SheetParser.Parse(Sheet, Options(applyTranspose));
        }

        public SongLevel Clone()
        {
            return new SongLevel { Sheet = Sheet, Bpm = Bpm, Transpose = Transpose, Sustain = Sustain };
        }
    }

    // A song holds up to three arrangements, one per difficulty level.
    public sealed class Song
    {
        public const int LevelCount = 3;

        public string Id;              // identity in the store; null until the song is first saved
        public string Title = "";
        public string Artist = "";
        public string Genre = "";
        public string Source = "";     // where the sheet came from, to credit whoever transcribed it

        private readonly SongLevel[] _levels = new SongLevel[LevelCount];

        // Levels are numbered 1 (easiest) to 3. Returns null when the song has no sheet for it.
        public SongLevel Level(int level)
        {
            if (level < 1 || level > LevelCount) return null;
            SongLevel found = _levels[level - 1];
            return found == null || found.IsEmpty ? null : found;
        }

        public void SetLevel(int level, SongLevel value)
        {
            _levels[level - 1] = value == null || value.IsEmpty ? null : value;
        }

        public bool HasLevel(int level)
        {
            return Level(level) != null;
        }

        // The easiest level that has a sheet, or 0 when the song has none.
        public int FirstLevel
        {
            get
            {
                for (int level = 1; level <= LevelCount; level++)
                {
                    if (HasLevel(level)) return level;
                }
                return 0;
            }
        }

        // `preferred` when the song has it, otherwise the closest level that exists.
        public int ClosestLevel(int preferred)
        {
            if (HasLevel(preferred)) return preferred;
            for (int distance = 1; distance < LevelCount; distance++)
            {
                if (HasLevel(preferred - distance)) return preferred - distance;
                if (HasLevel(preferred + distance)) return preferred + distance;
            }
            return 0;
        }

        public Song Clone()
        {
            var copy = new Song { Id = Id, Title = Title, Artist = Artist, Genre = Genre, Source = Source };
            for (int i = 0; i < LevelCount; i++)
            {
                copy._levels[i] = _levels[i] == null ? null : _levels[i].Clone();
            }
            return copy;
        }
    }
}
