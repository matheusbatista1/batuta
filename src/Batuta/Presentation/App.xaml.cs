using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Batuta.Application;
using Batuta.Infrastructure;

namespace Batuta.Presentation
{
    // Startup: reads the command line, wires the layers together and opens the window.
    //
    //   Batuta.exe [--data <folder>] [file or folder to import]...
    //
    // --data keeps songs and settings in another folder (the tests use it). Any other argument
    // is imported, which is also what dropping files on the app's icon does.
    public partial class App : System.Windows.Application
    {
        private const string BetaSongsFolder = "songs";   // where the first version kept its sheets

        private Mutex _instance;
        private AppPaths _paths;
        private Session _session;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            DispatcherUnhandledException += OnCrash;

            string data = null;
            var imports = new List<string>();
            for (int i = 0; i < e.Args.Length; i++)
            {
                if (e.Args[i] == "--data" && i + 1 < e.Args.Length) data = e.Args[++i];
                else imports.Add(e.Args[i]);
            }
            _paths = new AppPaths(data);

            bool first;
            string name = "Batuta." + _paths.Root.ToUpperInvariant().GetHashCode().ToString("X8", CultureInfo.InvariantCulture);
            _instance = new Mutex(true, name, out first);
            if (!first)
            {
                ShowRunningInstance();
                Shutdown();
                return;
            }

            _session = new Session
            {
                Paths = _paths,
                SettingsStore = new FileSettingsStore(_paths.Settings),
                Library = new SongLibrary(new FileSongStore(_paths.Songs)),
                Engine = new PlaybackEngine(new SystemClock()),
                Hotkeys = new GlobalHotkeys()
            };
            _session.Settings = _session.SettingsStore.Load();

            if (!_session.Settings.DemosSeeded)
            {
                _session.AddDemoSongs();
                _session.Settings.DemosSeeded = true;
                _session.Save();

                string beta = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, BetaSongsFolder);
                if (Directory.Exists(beta)) imports.Add(beta);
            }

            Ui.ApplyTheme(_session.Settings.Theme);
            var window = new MainWindow(_session);
            MainWindow = window;
            window.Show();
            if (imports.Count > 0) window.ImportFiles(imports);
        }

        // A second copy would fight the first one for the shortcuts, so it hands over instead.
        private static void ShowRunningInstance()
        {
            using (Process current = Process.GetCurrentProcess())
            {
                foreach (Process other in Process.GetProcessesByName(current.ProcessName))
                {
                    using (other)
                    {
                        if (other.Id != current.Id && other.MainWindowHandle != IntPtr.Zero) WindowCatalog.Activate(other.MainWindowHandle);
                    }
                }
            }
        }

        private void OnCrash(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;
            if (_session != null) _session.Engine.Stop();   // never leave a key held down in the game

            string log = Path.Combine(_paths != null ? _paths.Root : Path.GetTempPath(), "crash.log");
            try
            {
                File.WriteAllText(log, string.Format(CultureInfo.InvariantCulture, "{0:u}\r\n{1} {2}\r\n{3}\r\n",
                    DateTime.Now, AppInfo.Name, AppInfo.Version, e.Exception));
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            MessageBox.Show(
                "O Batuta encontrou um erro e precisa fechar.\n\nOs detalhes foram salvos em:\n" + log +
                "\n\nSe puder, conte o que aconteceu em:\n" + AppInfo.IssuesUrl,
                AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}
