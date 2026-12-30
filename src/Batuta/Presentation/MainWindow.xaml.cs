using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Batuta.Application;
using Batuta.Domain;
using Batuta.Infrastructure;
using Microsoft.Win32;

namespace Batuta.Presentation
{
    // The shell: one window that swaps between the library, the player, the editor and the
    // settings, and shrinks into a small always-on-top bar while a game is being played.
    public partial class MainWindow : Window
    {
        private const int PlayHotkey = 1;
        private const int StopHotkey = 2;
        private const int MaxImportBytes = 1024 * 1024;
        private const double MiniWidth = 400;
        private const double FullMinWidth = 380;
        private const double FullMinHeight = 480;
        private const double CaptionHeight = 42;
        private const int LogoClicksForCredit = 5;
        private static readonly HotkeySpec DefaultPlayKey = new HotkeySpec(ModifierKeys.None, Key.F8);
        private static readonly HotkeySpec DefaultStopKey = new HotkeySpec(ModifierKeys.None, Key.F7);

        private readonly Session _session;
        private readonly DispatcherTimer _toastTimer = new DispatcherTimer();
        private readonly Random _random = new Random();
        private UserControl _view;
        private Action _dialogConfirm;
        private IntPtr _handle;
        private bool _mini;
        private bool _translucent;
        private Rect _fullBounds;
        private int _logoClicks;
        private DateTime _lastLogoClick;

        public MainWindow(Session session)
        {
            _session = session;
            InitializeComponent();

            Library.Attach(this, session);
            Player.Attach(this, session);
            Editor.Attach(this, session);
            Settings.Attach(this, session);
            _view = Library;

            _toastTimer.Interval = TimeSpan.FromSeconds(3.2);
            _toastTimer.Tick += (sender, e) =>
            {
                _toastTimer.Stop();
                Toast.Visibility = Visibility.Collapsed;
            };

            PlaceWindow();
            ApplyWindowSettings();
            session.Hotkeys.Pressed += OnHotkey;
            BindHotkeys();

            SourceInitialized += OnSourceInitialized;
            Closing += OnClosing;
            PreviewKeyDown += OnPreviewKeyDown;

            Song last = session.Library.Find(session.Settings.LastSong);
            if (last != null) Player.Open(last, session.Settings.LastLevel);
            Library.Refresh();
        }

        public bool IsMini
        {
            get { return _mini; }
        }

        // False when another program already owns one of the shortcuts.
        public bool HotkeysBound { get; private set; }

        public HotkeySpec PlayKey
        {
            get { return HotkeySpec.Parse(_session.Settings.PlayKey, DefaultPlayKey); }
        }

        public HotkeySpec StopKey
        {
            get { return HotkeySpec.Parse(_session.Settings.StopKey, DefaultStopKey); }
        }

        // The song the shortcuts act on.
        public Song LoadedSong
        {
            get { return Player.Song; }
        }

        // ----- navigation -----

        public void ShowLibrary()
        {
            Library.Refresh();
            Switch(Library);
        }

        public void ShowPlayer(Song song, int level)
        {
            Player.Open(song, level);
            Switch(Player);
        }

        // `song` is null to create a new one.
        public void ShowEditor(Song song, int level)
        {
            Editor.Open(song, level);
            Switch(Editor);
        }

        public void ShowSettings()
        {
            Settings.Open();
            Switch(Settings);
        }

        public void StopPlayback()
        {
            Player.StopPlayback();
        }

        public void ReloadPlayer()
        {
            Player.Reload();
        }

        private void Switch(UserControl view)
        {
            if (_view == view) return;
            _view.Visibility = Visibility.Collapsed;
            _view = view;
            view.Visibility = Visibility.Visible;
            if (Ui.Animations)
            {
                view.Opacity = 0;
                view.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(140)));
            }
        }

        // ----- toast and dialog -----

        public void ShowToast(string text)
        {
            ToastText.Text = text;
            Toast.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        public void Confirm(string title, string body, string confirmLabel, bool danger, Action onConfirm)
        {
            ShowDialog(title, body, null, confirmLabel, danger, onConfirm);
        }

        // With no confirm label the dialog has a single "Fechar" button.
        public void ShowDialog(string title, string body, UIElement content, string confirmLabel, bool danger, Action onConfirm)
        {
            DialogTitle.Text = title;
            DialogBody.Text = body ?? "";
            DialogBody.Visibility = string.IsNullOrEmpty(body) ? Visibility.Collapsed : Visibility.Visible;
            DialogContent.Content = content;
            DialogContent.Visibility = content == null ? Visibility.Collapsed : Visibility.Visible;

            _dialogConfirm = onConfirm;
            DialogConfirm.Visibility = confirmLabel == null ? Visibility.Collapsed : Visibility.Visible;
            DialogConfirm.Content = confirmLabel;
            DialogConfirm.SetResourceReference(StyleProperty, danger ? "Destructive" : "Primary");
            DialogCancel.Content = confirmLabel == null ? "Fechar" : "Cancelar";
            DialogLayer.Visibility = Visibility.Visible;
            (confirmLabel == null ? DialogCancel : DialogConfirm).Focus();
        }

        public void CloseDialog()
        {
            DialogLayer.Visibility = Visibility.Collapsed;
            DialogContent.Content = null;
            _dialogConfirm = null;
        }

        private void OnDialogCancel(object sender, RoutedEventArgs e)
        {
            CloseDialog();
        }

        private void OnDialogConfirm(object sender, RoutedEventArgs e)
        {
            Action confirm = _dialogConfirm;
            CloseDialog();
            if (confirm != null) confirm();
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && DialogLayer.Visibility == Visibility.Visible)
            {
                CloseDialog();
                e.Handled = true;
            }
        }

        // ----- songs on disk -----

        public bool TrySave(Song song)
        {
            try
            {
                return _session.Library.Save(song) == SongProblem.None;
            }
            catch (IOException error)
            {
                ShowDialog("Não foi possível salvar a música", error.Message, null, null, false, null);
            }
            catch (UnauthorizedAccessException error)
            {
                ShowDialog("Não foi possível salvar a música", error.Message, null, null, false, null);
            }
            return false;
        }

        public bool TryDelete(Song song)
        {
            try
            {
                _session.Library.Delete(song);
                return true;
            }
            catch (IOException error)
            {
                ShowDialog("Não foi possível excluir a música", error.Message, null, null, false, null);
            }
            catch (UnauthorizedAccessException error)
            {
                ShowDialog("Não foi possível excluir a música", error.Message, null, null, false, null);
            }
            catch (OperationCanceledException)
            {
                // the player said no to the Recycle Bin prompt
            }
            return false;
        }

        public void PickAndImport()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Importar partituras",
                Filter = "Partituras em texto (*.txt)|*.txt|Todos os arquivos (*.*)|*.*",
                Multiselect = true
            };
            if (dialog.ShowDialog(this) == true) ImportFiles(dialog.FileNames);
        }

        // Imports text files, and every text file inside the folders given.
        public ImportReport ImportFiles(IEnumerable<string> paths)
        {
            var report = new ImportReport();
            foreach (string path in paths)
            {
                try
                {
                    if (Directory.Exists(path))
                    {
                        foreach (string file in Directory.GetFiles(path, "*" + SongFile.Extension)) ImportFile(file, report);
                    }
                    else
                    {
                        ImportFile(path, report);
                    }
                }
                catch (IOException)
                {
                    report.Skipped++;
                }
                catch (UnauthorizedAccessException)
                {
                    report.Skipped++;
                }
            }

            Library.Refresh();
            if (report.Total == 0) ShowToast("Nada novo para importar: essas partituras já estão na sua lista ou estão vazias.");
            else ShowToast(Ui.Plural(report.Total, "partitura importada.", "partituras importadas.") + " Confira o nível e a transposição de cada uma.");
            return report;
        }

        private void ImportFile(string path, ImportReport report)
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length > MaxImportBytes)
            {
                report.Skipped++;
                return;
            }
            _session.Library.Import(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path), report);
        }

        private void OnDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void OnFilesDropped(object sender, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null) return;
            ImportFiles(files);
            if (_view != Library && _view != Editor) ShowLibrary();
        }

        // ----- settings that shape the window -----

        public void ApplyWindowSettings()
        {
            bool pinned = _session.Settings.AlwaysOnTop;
            Topmost = _mini || pinned;
            PinIcon.Text = pinned ? Glyph.Pin : Glyph.Unpin;
            PinButton.SetResourceReference(ForegroundProperty, pinned ? "AccentText" : "TextMuted");
            PinButton.ToolTip = pinned
                ? "Por cima das outras janelas: ligado. Clique para desligar."
                : "Por cima das outras janelas: desligado. Clique para ligar.";
            ApplyOpacity();
        }

        public void ApplyTheme()
        {
            Ui.ApplyTheme(_session.Settings.Theme);
            ApplyFrame();
        }

        public bool BindHotkeys()
        {
            GlobalHotkeys hotkeys = _session.Hotkeys;
            hotkeys.Clear();
            bool play = hotkeys.Register(PlayHotkey, PlayKey);
            bool stop = hotkeys.Register(StopHotkey, StopKey);
            HotkeysBound = play && stop;
            Player.RefreshHotkeys();
            return HotkeysBound;
        }

        private void OnHotkey(int id)
        {
            if (DialogLayer.Visibility == Visibility.Visible || _view == Editor) return;
            if (id == PlayHotkey) Player.TogglePlay();
            else if (id == StopHotkey) Player.StopPlayback();
        }

        private void OnPinClick(object sender, RoutedEventArgs e)
        {
            _session.Settings.AlwaysOnTop = !_session.Settings.AlwaysOnTop;
            _session.Save();
            ApplyWindowSettings();
        }

        private void OnMinimizeClick(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        // ----- window frame -----

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(_handle).AddHook(OnWindowMessage);
            ApplyFrame();
            ApplyOpacity();
        }

        private void ApplyFrame()
        {
            if (_handle == IntPtr.Zero) return;
            // The layout is a phone-sized column; maximized it would only be stretched.
            Native.SetWindowFlag(_handle, Native.GwlStyle, Native.WsMaximizeBox, false);

            int dark = Ui.IsDark ? 1 : 0;
            int round = 2;
            Native.DwmSetWindowAttribute(_handle, Native.DwmUseImmersiveDarkMode, ref dark, sizeof(int));
            Native.DwmSetWindowAttribute(_handle, Native.DwmWindowCornerPreference, ref round, sizeof(int));
        }

        private void ApplyOpacity()
        {
            if (_handle == IntPtr.Zero) return;
            int percent = _mini ? _session.Settings.MiniOpacity : 100;
            _translucent = percent < 100;
            Native.SetWindowFlag(_handle, Native.GwlExStyle, Native.WsExLayered, _translucent);
            if (_translucent) Native.SetLayeredWindowAttributes(_handle, 0, (byte)Math.Round(percent * 2.55), Native.LwaAlpha);
        }

        // WPF takes the "layered" style off its windows every time a style changes, and the
        // compact bar needs that style to be see-through. While it does, the style is put back
        // into the change being made (lParam points at the old style followed by the new one).
        private IntPtr OnWindowMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (_translucent && message == Native.WmStyleChanging && (int)wParam.ToInt64() == Native.GwlExStyle)
            {
                Marshal.WriteInt32(lParam, sizeof(int), Marshal.ReadInt32(lParam, sizeof(int)) | Native.WsExLayered);
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void PlaceWindow()
        {
            AppSettings settings = _session.Settings;
            Width = Math.Max(MinWidth, settings.Width);
            Height = Math.Max(MinHeight, settings.Height);

            if (IsOnDesktop(settings.Left, settings.Top, Width, Height))
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = settings.Left;
                Top = settings.Top;
            }
            else
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
        }

        // Whether a remembered position still shows on some monitor: screens come and go.
        private static bool IsOnDesktop(double left, double top, double width, double height)
        {
            if (double.IsNaN(left) || double.IsNaN(top)) return false;
            var desktop = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            desktop.Inflate(-60, -60);
            return new Rect(left, top, width, height).IntersectsWith(desktop);
        }

        // ----- compact mode -----

        // The compact bar never takes the keyboard focus, so a click on it does not take the
        // game out of the foreground.
        public void SetMini(bool mini)
        {
            if (_mini == mini) return;
            _mini = mini;
            AppSettings settings = _session.Settings;

            if (mini)
            {
                _fullBounds = new Rect(Left, Top, Width, Height);
                TitleBar.Visibility = Visibility.Collapsed;
                Chrome.CaptionHeight = 0;
                Player.SetMini(true);
                ResizeMode = ResizeMode.NoResize;
                MinWidth = 0;
                MinHeight = 0;
                Width = MiniWidth;
                Height = Player.MiniHeight;

                Rect work = SystemParameters.WorkArea;
                bool remembered = IsOnDesktop(settings.MiniLeft, settings.MiniTop, Width, Height);
                Left = remembered ? settings.MiniLeft : work.Right - MiniWidth - 24;
                Top = remembered ? settings.MiniTop : work.Top + 24;
            }
            else
            {
                settings.MiniLeft = Left;
                settings.MiniTop = Top;
                _session.Save();
                TitleBar.Visibility = Visibility.Visible;
                Chrome.CaptionHeight = CaptionHeight;
                Player.SetMini(false);
                ResizeMode = ResizeMode.CanResize;
                Left = _fullBounds.Left;
                Top = _fullBounds.Top;
                Width = _fullBounds.Width;
                Height = _fullBounds.Height;
                MinWidth = FullMinWidth;
                MinHeight = FullMinHeight;
            }

            Native.SetWindowFlag(_handle, Native.GwlExStyle, Native.WsExNoActivate, mini);
            ApplyFrame();
            ApplyWindowSettings();
            if (!mini) Activate();
        }

        // ----- a thank-you for whoever clicks the logo five times -----

        private void OnLogoClick(object sender, MouseButtonEventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            _logoClicks = now - _lastLogoClick < TimeSpan.FromSeconds(1.5) ? _logoClicks + 1 : 1;
            _lastLogoClick = now;
            if (_logoClicks < LogoClicksForCredit) return;

            _logoClicks = 0;
            ShowToast("Batuta rege, Batista programa.  \u266A  github.com/" + AppInfo.AuthorHandle);
            if (Ui.Animations) RainNotes();
        }

        private void RainNotes()
        {
            for (int i = 0; i < 26; i++)
            {
                TextBlock note = Ui.Icon(i % 3 == 0 ? Glyph.Notes : Glyph.Note, 14 + _random.Next(12));
                note.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
                Canvas.SetLeft(note, _random.NextDouble() * Math.Max(40, ActualWidth - 30));
                Canvas.SetTop(note, -40);
                Confetti.Children.Add(note);

                var fall = new DoubleAnimation(-40, ActualHeight + 40, TimeSpan.FromMilliseconds(1700 + _random.Next(1500)))
                {
                    BeginTime = TimeSpan.FromMilliseconds(_random.Next(900)),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
                };
                TextBlock falling = note;
                fall.Completed += (sender, e) => Confetti.Children.Remove(falling);
                note.BeginAnimation(Canvas.TopProperty, fall);
            }
        }

        // ----- closing -----

        private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            Player.Shutdown();
            AppSettings settings = _session.Settings;
            if (_mini)
            {
                settings.MiniLeft = Left;
                settings.MiniTop = Top;
            }
            Rect bounds = _mini ? _fullBounds : RestoreBounds;
            if (!bounds.IsEmpty)
            {
                settings.Left = bounds.Left;
                settings.Top = bounds.Top;
                settings.Width = bounds.Width;
                settings.Height = bounds.Height;
            }
            _session.Save();
            _session.Hotkeys.Dispose();
        }
    }
}
