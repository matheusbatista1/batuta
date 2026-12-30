using System.Collections.Generic;
using Batuta.Application;
using Batuta.Infrastructure;

namespace Batuta.Presentation
{
    // What the views need from the rest of the app, wired once at startup.
    public sealed class Session
    {
        public AppPaths Paths;
        public AppSettings Settings;
        public ISettingsStore SettingsStore;
        public SongLibrary Library;
        public PlaybackEngine Engine;
        public GlobalHotkeys Hotkeys;

        public void Save()
        {
            SettingsStore.Save(Settings);
        }

        // Adds the songs that ship inside the app. The ones the library already has are skipped.
        public ImportReport AddDemoSongs()
        {
            var report = new ImportReport();
            foreach (KeyValuePair<string, string> demo in DemoSongs.All()) Library.Import(demo.Value, demo.Key, report);
            return report;
        }
    }
}
