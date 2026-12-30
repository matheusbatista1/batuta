using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Batuta.Application;
using Batuta.Infrastructure;

namespace Batuta.Presentation.Views
{
    // Every preference, each with a caption that says what it does. Changes apply at once.
    public partial class SettingsView : UserControl
    {
        private MainWindow _shell;
        private Session _session;
        private bool _loading;
        private Button _capturing;   // the shortcut button that is waiting for a key, if any

        public SettingsView()
        {
            InitializeComponent();
        }

        public void Attach(MainWindow shell, Session session)
        {
            _shell = shell;
            _session = session;
            AboutName.Text = AppInfo.Name + " " + AppInfo.Version;
            AboutAuthor.Text = "Feito por " + AppInfo.Author + "  ·  ";
            AuthorLink.Content = "@" + AppInfo.AuthorHandle;
        }

        public void Open()
        {
            AppSettings settings = _session.Settings;
            _loading = true;
            ShowKeys();
            LeadInBox.Value = settings.LeadInMs / 1000.0;
            AutoResumeSwitch.IsChecked = settings.AutoResume;
            SendForeground.IsChecked = settings.SendMode == SendMode.Foreground;
            SendBackground.IsChecked = settings.SendMode == SendMode.Background;
            AppTransposesSwitch.IsChecked = settings.AppTransposes;
            ThemeDark.IsChecked = settings.Theme == ThemeChoice.Dark;
            ThemeLight.IsChecked = settings.Theme == ThemeChoice.Light;
            ThemeSystem.IsChecked = settings.Theme == ThemeChoice.System;
            TopmostSwitch.IsChecked = settings.AlwaysOnTop;
            OpacityBox.Value = settings.MiniOpacity;
            MiniVisualizerSwitch.IsChecked = settings.MiniVisualizer;
            FolderText.Text = _session.Library.Location;
            _loading = false;
            Scroll.ScrollToTop();
        }

        private void ShowKeys()
        {
            PlayKeyButton.Content = _shell.PlayKey.ToString();
            StopKeyButton.Content = _shell.StopKey.ToString();
        }

        // ----- shortcuts -----

        private void OnCaptureKey(object sender, RoutedEventArgs e)
        {
            var button = (Button)sender;
            if (_capturing == button)
            {
                EndCapture();
                return;
            }
            EndCapture();
            _capturing = button;
            button.Focus();   // the key is read on its way to this button
            button.Content = "Aperte a tecla…";
            _session.Hotkeys.Clear();   // otherwise the current shortcut would fire instead of being read
        }

        private void OnCaptureLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (_capturing == sender) EndCapture();
        }

        private void EndCapture()
        {
            if (_capturing == null) return;
            _capturing = null;
            _shell.BindHotkeys();
            ShowKeys();
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (_capturing == null) return;
            e.Handled = true;

            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape)
            {
                EndCapture();
                return;
            }
            if (IsModifier(key)) return;   // wait for the key that goes with it

            AppSettings settings = _session.Settings;
            bool forPlay = _capturing == PlayKeyButton;
            var chosen = new HotkeySpec(Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift), key);
            HotkeySpec other = forPlay ? _shell.StopKey : _shell.PlayKey;

            if (chosen.ClashesWithPiano)
            {
                _shell.ShowToast("Essa tecla faz parte do piano. Escolha outra, como F1 a F12.");
                return;
            }
            if (chosen.ToString() == other.ToString())
            {
                _shell.ShowToast("Esse atalho já é usado pelo outro botão. Escolha outro.");
                return;
            }

            string previous = forPlay ? settings.PlayKey : settings.StopKey;
            SetKey(forPlay, chosen.ToString());
            _capturing = null;
            if (_shell.BindHotkeys())
            {
                _session.Save();
            }
            else
            {
                SetKey(forPlay, previous);
                _shell.BindHotkeys();
                _shell.ShowToast("Outro programa já usa " + chosen + ". Escolha outro atalho.");
            }
            ShowKeys();
        }

        private void SetKey(bool forPlay, string key)
        {
            if (forPlay) _session.Settings.PlayKey = key;
            else _session.Settings.StopKey = key;
        }

        private static bool IsModifier(Key key)
        {
            return key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftAlt || key == Key.RightAlt
                || key == Key.LeftShift || key == Key.RightShift || key == Key.LWin || key == Key.RWin;
        }

        // ----- switches and numbers -----

        private void OnLeadInChanged(object sender, EventArgs e)
        {
            if (_loading || !LeadInBox.Value.HasValue) return;
            _session.Settings.LeadInMs = (int)Math.Round(LeadInBox.Value.Value * 1000);
            _session.Save();
        }

        private void OnAutoResume(object sender, RoutedEventArgs e)
        {
            _session.Settings.AutoResume = AutoResumeSwitch.IsChecked == true;
            _session.Save();
        }

        private void OnSendModeChecked(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _session.Settings.SendMode = SendBackground.IsChecked == true ? SendMode.Background : SendMode.Foreground;
            _session.Save();
            _shell.StopPlayback();
        }

        private void OnAppTransposes(object sender, RoutedEventArgs e)
        {
            _session.Settings.AppTransposes = AppTransposesSwitch.IsChecked == true;
            _session.Save();
            _shell.ReloadPlayer();
        }

        private void OnThemeChecked(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _session.Settings.Theme = ThemeLight.IsChecked == true ? ThemeChoice.Light
                : ThemeSystem.IsChecked == true ? ThemeChoice.System : ThemeChoice.Dark;
            _session.Save();
            _shell.ApplyTheme();
        }

        private void OnTopmost(object sender, RoutedEventArgs e)
        {
            _session.Settings.AlwaysOnTop = TopmostSwitch.IsChecked == true;
            _session.Save();
            _shell.ApplyWindowSettings();
        }

        private void OnOpacityChanged(object sender, EventArgs e)
        {
            if (_loading || !OpacityBox.Value.HasValue) return;
            _session.Settings.MiniOpacity = (int)Math.Round(OpacityBox.Value.Value);
            _session.Save();
        }

        private void OnMiniVisualizer(object sender, RoutedEventArgs e)
        {
            _session.Settings.MiniVisualizer = MiniVisualizerSwitch.IsChecked == true;
            _session.Save();
        }

        // ----- songs and links -----

        private void OnOpenFolder(object sender, RoutedEventArgs e)
        {
            Ui.OpenUrl(_session.Library.Location);
        }

        private void OnImport(object sender, RoutedEventArgs e)
        {
            _shell.PickAndImport();
        }

        private void OnRestoreDemos(object sender, RoutedEventArgs e)
        {
            ImportReport report = _session.AddDemoSongs();
            _shell.ShowToast(report.Total == 0
                ? "As músicas de exemplo já estão na sua lista."
                : Ui.Plural(report.Total, "música de exemplo restaurada.", "músicas de exemplo restauradas."));
        }

        private void OnBack(object sender, RoutedEventArgs e)
        {
            EndCapture();
            _shell.ShowLibrary();
        }

        private void OnAuthor(object sender, RoutedEventArgs e)
        {
            Ui.OpenUrl(AppInfo.AuthorUrl);
        }

        private void OnRepository(object sender, RoutedEventArgs e)
        {
            Ui.OpenUrl(AppInfo.RepositoryUrl);
        }

        private void OnReleases(object sender, RoutedEventArgs e)
        {
            Ui.OpenUrl(AppInfo.ReleasesUrl);
        }

        private void OnIssues(object sender, RoutedEventArgs e)
        {
            Ui.OpenUrl(AppInfo.IssuesUrl);
        }
    }
}
