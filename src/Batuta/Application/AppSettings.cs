namespace Batuta.Application
{
    public enum SendMode
    {
        Foreground,   // type into the game while it is the focused window
        Background    // post the keys to the game's window, focused or not
    }

    public enum ThemeChoice
    {
        Dark,
        Light,
        System
    }

    public enum Visualizer
    {
        Sheet,
        FallingNotes
    }

    public sealed class AppSettings
    {
        public const int MinLeadInMs = 0;
        public const int MaxLeadInMs = 5000;
        public const int MinOpacity = 35;

        public string PlayKey = "F8";
        public string StopKey = "F7";
        public int LeadInMs = 800;
        public bool AutoResume = true;
        public SendMode SendMode = SendMode.Foreground;
        public bool AppTransposes = true;     // false: the player sets the transposition in the game

        public ThemeChoice Theme = ThemeChoice.Dark;
        public bool AlwaysOnTop = true;
        public int MiniOpacity = 100;
        public Visualizer Visualizer = Visualizer.Sheet;
        public bool MiniVisualizer = true;

        public string LastSong = "";
        public int LastLevel = 2;
        public bool DemosSeeded;
        public bool GuideSeen;                // the three-step "how to play" card was dismissed

        public double Left = double.NaN;      // NaN lets Windows place the window
        public double Top = double.NaN;
        public double Width = 460;
        public double Height = 700;
        public double MiniLeft = double.NaN;
        public double MiniTop = double.NaN;
    }
}
