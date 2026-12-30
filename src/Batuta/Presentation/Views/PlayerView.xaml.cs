using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Batuta.Application;
using Batuta.Domain;
using Batuta.Infrastructure;
using Microsoft.Win32;

namespace Batuta.Presentation.Views
{
    // One song, ready to play: its facts, the live sheet or the falling notes, the transport,
    // and the compact bar that sits on top of the game.
    public partial class PlayerView : UserControl
    {
        private const double SpeedStep = 0.05;
        private const double MinSpeed = 0.25;
        private const double MaxSpeed = 3.0;
        private const double MiniBarHeight = 48;
        private const double MiniSeekHeight = 34;
        private const double MiniStageHeight = 132;
        private const double StageCorner = 11;
        private const int TargetRefreshTicks = 8;      // the window list is re-read every 8 polls
        private const int MaxTargetNameLength = 26;
        private static readonly TimeSpan FlashTime = TimeSpan.FromSeconds(4);

        private readonly DispatcherTimer _poll = new DispatcherTimer();
        private MainWindow _shell;
        private Session _session;
        private Song _song;
        private int _level;
        private SongLevel _arrangement;
        private ParsedSheet _sheet = ParsedSheet.Empty;
        private IntPtr _chosenWindow;      // zero: pick the game automatically
        private string _targetName;        // null while no game window is known
        private bool _loading;
        private bool _animating;
        private bool _mini;
        private int _ticks;
        private int _finishedSeen;
        private string _flash;
        private DateTime _flashUntil;
        private bool _dragging;
        private Native.Point _dragCursor;
        private Point _dragWindow;

        public PlayerView()
        {
            InitializeComponent();
            SheetText.NoteClicked += SetStart;
            Seek.Seeking += OnSeeking;
            StageContent.SizeChanged += (sender, e) =>
                StageContent.Clip = new RectangleGeometry(new Rect(e.NewSize), StageCorner, StageCorner);

            _poll.Interval = TimeSpan.FromMilliseconds(150);
            _poll.Tick += (sender, e) => Refresh();
        }

        public Song Song
        {
            get { return _song; }
        }

        public double MiniHeight
        {
            get { return MiniBarHeight + MiniSeekHeight + (_session.Settings.MiniVisualizer ? MiniStageHeight : 0); }
        }

        public void Attach(MainWindow shell, Session session)
        {
            _shell = shell;
            _session = session;
            _finishedSeen = session.Engine.FinishedCount;

            _loading = true;
            ShowSheet.IsChecked = session.Settings.Visualizer == Visualizer.Sheet;
            ShowFalling.IsChecked = session.Settings.Visualizer == Visualizer.FallingNotes;
            _loading = false;
            ApplyVisualizer();
            SetSpeed(1.0);
            _poll.Start();
        }

        // ----- loading a song -----

        // Shows `song` at `level`, or at the closest level it has. A song that is already loaded
        // and playing is left alone.
        public void Open(Song song, int level)
        {
            int wanted = song.ClosestLevel(level);
            if (ReferenceEquals(song, _song) && wanted == _level && _session.Engine.State != PlaybackState.Stopped) return;
            Load(song, wanted);
        }

        // Parses the loaded song again, after a setting that changes how sheets are read.
        public void Reload()
        {
            if (_song != null) Load(_song, _level);
        }

        public void Clear()
        {
            _session.Engine.Load(ParsedSheet.Empty);
            _song = null;
            _arrangement = null;
            _sheet = ParsedSheet.Empty;
            _session.Settings.LastSong = "";
            _session.Save();
        }

        private void Load(Song song, int level)
        {
            _song = song;
            _level = level;
            _arrangement = song.Level(level);
            _sheet = _arrangement.Parse(_session.Settings.AppTransposes);

            _session.Engine.Load(_sheet);
            SetSpeed(1.0);
            SheetText.SetSheet(_arrangement.Sheet, _sheet);
            Falling.SetSheet(_sheet);
            Seek.Marks = TempoMarks();
            ShowStart(0);

            TitleText.Text = song.Title;
            ArtistText.Text = "por " + song.Artist;
            ArtistText.Visibility = song.Artist.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            MiniTitle.Text = song.Title;
            MiniLevel.Level = level;

            _loading = true;
            RadioButton[] levels = { Level1, Level2, Level3 };
            for (int i = 0; i < levels.Length; i++)
            {
                bool has = song.HasLevel(i + 1);
                levels[i].IsEnabled = has;
                levels[i].IsChecked = i + 1 == level;
                levels[i].ToolTip = has
                    ? Ui.LevelName(i + 1)
                    : Ui.LevelName(i + 1) + ". Esta música ainda não tem partitura neste nível: clique em Editar para adicionar.";
            }
            _loading = false;

            BuildChips();
            _flash = null;
            _session.Settings.LastSong = song.Id ?? "";
            _session.Settings.LastLevel = level;
            _session.Save();

            UpdateTarget();
            Refresh();
        }

        // The song's facts, as the row of chips under its title.
        private void BuildChips()
        {
            Chips.Children.Clear();
            if (_song.Genre.Length > 0) Chips.Children.Add(Ui.Chip(Glyph.Tag, _song.Genre, "Gênero", false));

            Chips.Children.Add(Ui.Chip(Glyph.Note, Ui.Plural(_sheet.NoteCount, "nota", "notas"), "Quantas notas a partitura tem.", false));
            Chips.Children.Add(Ui.Chip(Glyph.Clock, SongText.FormatTime(_sheet.DurationMs), "Duração na velocidade da partitura.", false));

            string bpm = SongFile.FormatNumber(_sheet.StartBpm) + " BPM" + (_sheet.HasTempoChanges ? " (varia)" : "");
            string bpmNote = "Batidas por minuto: a velocidade da música.";
            if (_sheet.HasTempoChanges) bpmNote += " Esta partitura muda de velocidade no meio; os tracinhos na linha do tempo mostram onde.";
            else if (!_arrangement.Bpm.HasValue) bpmNote += " A partitura não informa o BPM, então vale o padrão de 120. Ajuste em Editar.";
            Chips.Children.Add(Ui.Chip(Glyph.Speed, bpm, bpmNote, false));

            if (_sheet.MaxChord > 1)
            {
                Chips.Children.Add(Ui.Chip(Glyph.Keyboard, "Até " + _sheet.MaxChord + " teclas juntas", "O maior acorde da partitura.", false));
            }

            int transpose = _arrangement.Transpose ?? 0;
            if (transpose != 0)
            {
                string amount = transpose.ToString("+0;-0", CultureInfo.InvariantCulture);
                string note = _session.Settings.AppTransposes
                    ? "O Batuta já toca as notas transpostas. Deixe a transposição do piano do jogo em 0."
                    : "Antes de tocar, ajuste a transposição do piano do jogo para " + amount + ".";
                Chips.Children.Add(Ui.Chip(Glyph.Transpose, "Transposição " + amount, note, true));
            }
            if (_sheet.FoldedNotes > 0)
            {
                Chips.Children.Add(Ui.Chip(Glyph.Warning, Ui.Plural(_sheet.FoldedNotes, "nota dobrada", "notas dobradas"),
                    "Com a transposição, essas notas sairiam das 61 teclas do piano. Elas tocam uma oitava acima ou abaixo.", false));
            }

            if (_arrangement.Sustain == Sustain.On)
            {
                Chips.Children.Add(Ui.Chip(Glyph.Sustain, "Sustain ligado",
                    "Ligue o sustain no piano do jogo. O Batuta também segura cada tecla até a próxima nota.", true));
            }
            else if (_arrangement.Sustain == Sustain.Off)
            {
                Chips.Children.Add(Ui.Chip(Glyph.Sustain, "Sustain desligado", "Desligue o sustain no piano do jogo antes de tocar.", false));
            }

            if (_song.Source.Length > 0)
            {
                Chips.Children.Add(Ui.Chip(Glyph.Link, Shorten(_song.Source, 28), "De onde veio a partitura: " + _song.Source, false));
            }
        }

        private IList<double> TempoMarks()
        {
            var marks = new List<double>();
            foreach (SheetMark mark in _sheet.Marks)
            {
                bool inside = mark.EventIndex > 0 && mark.EventIndex < _sheet.Events.Count;
                if (mark.Kind == SheetMarkKind.Tempo && inside) marks.Add(_sheet.Events[mark.EventIndex].TimeMs / _sheet.DurationMs);
            }
            return marks;
        }

        // ----- playing -----

        public void TogglePlay()
        {
            if (_song == null)
            {
                _shell.ShowToast("Escolha uma música na lista primeiro.");
                return;
            }
            if (_session.Engine.IsActive) _session.Engine.Pause();
            else StartPlayback();
            Refresh();
        }

        public void StopPlayback()
        {
            _session.Engine.Stop();
            _flash = null;
            Refresh();
        }

        public void Shutdown()
        {
            _poll.Stop();
            SetAnimating(false);
            _session.Engine.Stop();
        }

        private void StartPlayback()
        {
            AppSettings settings = _session.Settings;
            IntPtr target = ResolveTarget();
            IKeyOutput output;

            if (settings.SendMode == SendMode.Background)
            {
                if (target == IntPtr.Zero)
                {
                    ShowTargetPicker();
                    return;
                }
                output = new BackgroundOutput(target);
            }
            else
            {
                output = new ForegroundOutput(target);
                // A click on Tocar leaves this window in front, so the game gets the focus back.
                if (target != IntPtr.Zero && WindowCatalog.HasFocus) WindowCatalog.Activate(target);
            }

            _flash = null;
            _session.Engine.Play(output, new PlaybackOptions
            {
                LeadInMs = settings.LeadInMs,
                AutoResume = settings.AutoResume,
                Legato = _arrangement.Sustain == Sustain.On
            });
        }

        // The start point: where Tocar begins, and where Parar and the end of the song return to.
        private void SetStart(int index)
        {
            if (_sheet.Events.Count == 0) return;
            index = Math.Max(0, Math.Min(_sheet.Events.Count - 1, index));
            _session.Engine.StartIndex = index;
            _session.Engine.Seek(index);
            ShowStart(index);
            Refresh();
        }

        private void ShowStart(int index)
        {
            bool moved = index > 0 && index < _sheet.Events.Count;
            double time = moved ? _sheet.Events[index].TimeMs : 0;
            SheetText.StartIndex = moved ? index : 0;
            Seek.Start = moved ? time / _sheet.DurationMs : 0;
            StartChipText.Text = "Começa em " + SongText.FormatTime(time / _session.Engine.Speed);
            StartChip.Visibility = moved && !_mini ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnSeeking(double fraction, bool final)
        {
            if (_sheet.Events.Count == 0) return;
            double time = fraction * _sheet.DurationMs;
            int index = _sheet.EventIndexAtTime(time);
            if (final)
            {
                SetStart(index);
                return;
            }
            TimeNow.Text = SongText.FormatTime(time / _session.Engine.Speed);
            SheetText.SetProgress(index, false);
            Falling.PositionMs = _sheet.Events[index].TimeMs;
        }

        private void SetSpeed(double speed)
        {
            speed = Math.Round(Math.Max(MinSpeed, Math.Min(MaxSpeed, speed)) / SpeedStep) * SpeedStep;
            _session.Engine.Speed = speed;
            SpeedLabel.Content = Math.Round(speed * 100).ToString(CultureInfo.InvariantCulture) + "%";

            bool changed = Math.Abs(speed - 1) > 0.001 && _sheet.Events.Count > 0;
            SpeedSaveRow.Visibility = changed ? Visibility.Visible : Visibility.Collapsed;
            if (changed)
            {
                SpeedSaveText.Text = string.Format(CultureInfo.InvariantCulture, "Assim a música fica com {0} BPM e dura {1}.",
                    SongFile.FormatNumber(Math.Round(_sheet.StartBpm * speed)), SongText.FormatTime(_sheet.DurationMs / speed));
            }
            TimeTotal.Text = SongText.FormatTime(_sheet.DurationMs / speed);
            ShowStart(_session.Engine.StartIndex);
        }

        // ----- the target window -----

        private IntPtr ResolveTarget()
        {
            if (_chosenWindow != IntPtr.Zero)
            {
                if (WindowCatalog.Exists(_chosenWindow)) return _chosenWindow;
                _chosenWindow = IntPtr.Zero;   // the chosen window was closed
            }
            WindowInfo roblox = WindowCatalog.FindRoblox();
            return roblox != null ? roblox.Handle : IntPtr.Zero;
        }

        private void UpdateTarget()
        {
            IntPtr target = ResolveTarget();
            if (target == IntPtr.Zero)
            {
                _targetName = null;
                TargetText.Text = "Automática";
                return;
            }
            _targetName = Shorten(WindowCatalog.Describe(target).Title, MaxTargetNameLength);
            TargetText.Text = _targetName;
        }

        private void ShowTargetPicker()
        {
            bool background = _session.Settings.SendMode == SendMode.Background;
            var options = new StackPanel();
            options.Children.Add(TargetOption(IntPtr.Zero, "Automática (recomendado)", background
                ? "Usa o Roblox quando ele está aberto. Com outro jogo, escolha a janela dele nesta lista."
                : "Usa o Roblox quando ele está aberto. Sem ele, vale a primeira janela em que você clicar depois de mandar tocar."));
            foreach (WindowInfo window in WindowCatalog.List())
            {
                options.Children.Add(TargetOption(window.Handle, window.Title, window.Process));
            }

            var scroll = new ScrollViewer { Content = options, MaxHeight = 290, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
            string body = background
                ? "No modo em segundo plano, as notas vão direto para a janela escolhida, mesmo com outra janela na frente."
                : "As notas só saem enquanto esta janela está na frente. Se você clicar fora, a música espera você voltar.";
            _shell.ShowDialog("Em qual janela tocar?", body, scroll, null, false, null);
        }

        private Button TargetOption(IntPtr window, string title, string detail)
        {
            var name = new TextBlock { Text = title, TextTrimming = TextTrimming.CharacterEllipsis };
            name.SetResourceReference(StyleProperty, "Label");
            TextBlock note = Ui.Caption(detail);
            note.Margin = new Thickness(0, 2, 0, 0);

            var text = new StackPanel();
            text.Children.Add(name);
            text.Children.Add(note);

            var option = new Button { Content = text, Margin = new Thickness(0, 0, 10, 6) };
            option.SetResourceReference(StyleProperty, "Card");
            AutomationProperties.SetName(option, title);
            if (window == _chosenWindow) option.SetResourceReference(BorderBrushProperty, "Accent");
            option.Click += (sender, e) =>
            {
                _chosenWindow = window;
                _shell.CloseDialog();
                UpdateTarget();
                Refresh();
            };
            return option;
        }

        // ----- keeping the screen in step with the engine -----

        private void Refresh()
        {
            if (_song == null) return;
            PlaybackEngine engine = _session.Engine;
            PlaybackState state = engine.State;
            bool active = engine.IsActive;

            if (++_ticks % TargetRefreshTicks == 0) UpdateTarget();
            if (engine.FinishedCount != _finishedSeen)
            {
                _finishedSeen = engine.FinishedCount;
                _flash = "Fim da música.";
                _flashUntil = DateTime.UtcNow + FlashTime;
            }

            string playGlyph = active ? Glyph.Pause : Glyph.Play;
            PlayIcon.Text = playGlyph;
            MiniPlayIcon.Text = playGlyph;
            PlayLabel.Text = active ? "Pausar" : state == PlaybackState.Paused ? "Continuar" : "Tocar";
            MiniPlay.ToolTip = PlayLabel.Text;

            string status = Describe(state);
            StatusText.Text = status;
            MiniStatus.Text = DescribeShort(state);
            string dot = engine.SendFailed ? "Danger" : active ? "Accent" : "TextFaint";
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, dot);

            SetAnimating(active && IsVisible);
            UpdateProgress();
        }

        private string Describe(PlaybackState state)
        {
            PlaybackEngine engine = _session.Engine;
            string play = _shell.PlayKey.ToString();
            string stop = _shell.StopKey.ToString();
            bool background = _session.Settings.SendMode == SendMode.Background;

            if (engine.SendFailed)
            {
                return "O Windows bloqueou as teclas. Se o jogo foi aberto como administrador, abra o Batuta como administrador também.";
            }
            switch (state)
            {
                case PlaybackState.Waiting:
                    return (_targetName != null ? "Esperando “" + _targetName + "” ficar na frente." : "Esperando o jogo.")
                        + " Clique na janela do jogo e a música segue sozinha.";
                case PlaybackState.CountingIn:
                    return string.Format(CultureInfo.GetCultureInfo("pt-BR"), "Prepare-se: começa em {0:0.0} s.", engine.CountInRemainingMs / 1000.0);
                case PlaybackState.Playing:
                    return background && _targetName != null
                        ? "Tocando em segundo plano em “" + _targetName + "”. " + stop + " para."
                        : "Tocando. " + play + " pausa, " + stop + " para.";
                case PlaybackState.Paused:
                    return engine.FocusLost
                        ? "Pausou porque você saiu do jogo. Aperte " + play + " para continuar."
                        : "Pausado. Aperte " + play + " ou clique em Continuar.";
            }

            if (_flash != null && DateTime.UtcNow < _flashUntil) return _flash + " Aperte " + play + " para tocar de novo.";
            if (!_shell.HotkeysBound) return "Outro programa já usa o atalho " + play + " ou " + stop + ". Troque os atalhos nos ajustes.";
            if (background)
            {
                return _targetName != null
                    ? "Pronto. As notas vão direto para “" + _targetName + "”, mesmo com outra janela na frente."
                    : "Escolha a janela do jogo ao lado para tocar em segundo plano.";
            }
            return "Pronto. Aperte " + play + " dentro do jogo, ou clique em Tocar.";
        }

        private string DescribeShort(PlaybackState state)
        {
            PlaybackEngine engine = _session.Engine;
            if (engine.SendFailed) return "Teclas bloqueadas pelo Windows";
            switch (state)
            {
                case PlaybackState.Waiting:
                    return "Clique no jogo para tocar";
                case PlaybackState.CountingIn:
                    return "Começando…";
                case PlaybackState.Playing:
                    return "Tocando";
                case PlaybackState.Paused:
                    return "Pausado";
                default:
                    return "Pronto  ·  " + _shell.PlayKey + " toca";
            }
        }

        private void UpdateProgress()
        {
            if (Seek.IsDragging) return;
            PlaybackEngine engine = _session.Engine;
            double position = engine.PositionMs;
            double duration = _sheet.DurationMs;
            bool playing = engine.State == PlaybackState.Playing;

            Seek.Value = duration > 0 ? position / duration : 0;
            TimeNow.Text = SongText.FormatTime(position / engine.Speed);
            // While a note sounds, the engine already points at the next one.
            SheetText.SetProgress(playing ? _sheet.EventIndexAtTime(position) + 1 : engine.Index, playing);
            Falling.PositionMs = position;
        }

        // Frame-by-frame updates only run while something moves.
        private void SetAnimating(bool on)
        {
            if (on == _animating) return;
            _animating = on;
            if (on) CompositionTarget.Rendering += OnFrame;
            else CompositionTarget.Rendering -= OnFrame;
        }

        private void OnFrame(object sender, EventArgs e)
        {
            UpdateProgress();
        }

        public void RefreshHotkeys()
        {
            PlayKeyHint.Text = _shell.PlayKey.ToString();
            StopButton.ToolTip = "Parar e voltar ao ponto de início (" + _shell.StopKey + ")";
            Refresh();
        }

        // ----- layout modes -----

        private void ApplyVisualizer()
        {
            bool falling = _session.Settings.Visualizer == Visualizer.FallingNotes;
            Falling.Visibility = falling ? Visibility.Visible : Visibility.Collapsed;
            SheetScroll.Visibility = falling ? Visibility.Collapsed : Visibility.Visible;
        }

        public void SetMini(bool mini)
        {
            _mini = mini;
            Visibility full = mini ? Visibility.Collapsed : Visibility.Visible;
            TopBar.Visibility = full;
            Header.Visibility = full;
            StageBar.Visibility = full;
            Transport.Visibility = full;
            Footer.Visibility = full;
            MiniBar.Visibility = mini ? Visibility.Visible : Visibility.Collapsed;
            Stage.Visibility = !mini || _session.Settings.MiniVisualizer ? Visibility.Visible : Visibility.Collapsed;
            Stage.Margin = mini ? new Thickness(8, 0, 8, 0) : new Thickness(18, 0, 18, 0);
            SeekRow.Margin = mini ? new Thickness(4, 6, 4, 0) : new Thickness(12, 8, 12, 0);
            ShowStart(_session.Engine.StartIndex);
        }

        // The compact bar never has the focus, and Windows only moves a window by its title bar
        // while it is the active one, so the drag is done by hand.
        private void OnMiniDragStart(object sender, MouseButtonEventArgs e)
        {
            _dragCursor = Native.CursorPosition();
            _dragWindow = new Point(_shell.Left, _shell.Top);
            _dragging = MiniBar.CaptureMouse();
        }

        private void OnMiniDragMove(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            Native.Point cursor = Native.CursorPosition();
            DpiScale dpi = VisualTreeHelper.GetDpi(this);
            _shell.Left = _dragWindow.X + (cursor.X - _dragCursor.X) / dpi.DpiScaleX;
            _shell.Top = _dragWindow.Y + (cursor.Y - _dragCursor.Y) / dpi.DpiScaleY;
        }

        private void OnMiniDragEnd(object sender, MouseButtonEventArgs e)
        {
            if (!_dragging) return;
            _dragging = false;
            MiniBar.ReleaseMouseCapture();
        }

        // ----- buttons -----

        private void OnPlay(object sender, RoutedEventArgs e)
        {
            TogglePlay();
        }

        private void OnStop(object sender, RoutedEventArgs e)
        {
            StopPlayback();
        }

        private void OnSlower(object sender, RoutedEventArgs e)
        {
            SetSpeed(_session.Engine.Speed - SpeedStep);
        }

        private void OnFaster(object sender, RoutedEventArgs e)
        {
            SetSpeed(_session.Engine.Speed + SpeedStep);
        }

        private void OnSpeedReset(object sender, RoutedEventArgs e)
        {
            SetSpeed(1.0);
        }

        // Turns the session speed into the song's own tempo, tempo marks included.
        private void OnSaveSpeed(object sender, RoutedEventArgs e)
        {
            Song changed = _song.Clone();
            SongLevel level = changed.Level(_level);
            SongText.ScaleTempo(level, _session.Engine.Speed);
            if (!_shell.TrySave(changed)) return;

            Load(changed, _level);
            _shell.ShowToast("Velocidade salva: agora a música tem " + SongFile.FormatNumber(level.Bpm ?? SheetOptions.DefaultBpm) + " BPM.");
        }

        private void OnClearStart(object sender, RoutedEventArgs e)
        {
            SetStart(0);
        }

        private void OnLevelChecked(object sender, RoutedEventArgs e)
        {
            if (_loading || _song == null) return;
            int level = int.Parse((string)((RadioButton)sender).Tag, CultureInfo.InvariantCulture);
            if (level != _level) Load(_song, level);
        }

        private void OnVisualizerChecked(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _session.Settings.Visualizer = ShowFalling.IsChecked == true ? Visualizer.FallingNotes : Visualizer.Sheet;
            _session.Save();
            ApplyVisualizer();
        }

        private void OnChooseTarget(object sender, RoutedEventArgs e)
        {
            ShowTargetPicker();
        }

        private void OnCopySheet(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(_arrangement.Sheet.Replace("\r\n", "\n").Replace("\n", "\r\n"));
                _shell.ShowToast("Partitura copiada.");
            }
            catch (COMException)
            {
                _shell.ShowToast("Outro programa está usando a área de transferência. Tente de novo.");
            }
        }

        private void OnBack(object sender, RoutedEventArgs e)
        {
            _shell.ShowLibrary();
        }

        private void OnEdit(object sender, RoutedEventArgs e)
        {
            _session.Engine.Stop();
            _shell.ShowEditor(_song, _level);
        }

        private void OnMini(object sender, RoutedEventArgs e)
        {
            bool mini = !_shell.IsMini;
            _shell.SetMini(mini);
            if (!mini) return;

            IntPtr target = ResolveTarget();
            if (target != IntPtr.Zero) WindowCatalog.Activate(target);
        }

        private void OnExport(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Title = "Exportar música",
                FileName = FileSongStore.FileName(_song.Title) + SongFile.Extension,
                Filter = "Música do Batuta (*.txt)|*.txt",
                AddExtension = true
            };
            if (dialog.ShowDialog(_shell) != true) return;

            try
            {
                File.WriteAllText(dialog.FileName, _session.Library.Export(_song), new UTF8Encoding(false));
                _shell.ShowToast("Arquivo salvo. Quem receber só precisa arrastar para o Batuta.");
            }
            catch (IOException error)
            {
                _shell.ShowDialog("Não foi possível salvar o arquivo", error.Message, null, null, false, null);
            }
            catch (UnauthorizedAccessException error)
            {
                _shell.ShowDialog("Não foi possível salvar o arquivo", error.Message, null, null, false, null);
            }
        }

        private void OnDelete(object sender, RoutedEventArgs e)
        {
            Song song = _song;
            _shell.Confirm("Excluir “" + song.Title + "”?",
                "A música vai para a Lixeira do Windows, com as partituras de todos os níveis. Dá para restaurar por lá.",
                "Excluir", true, () =>
                {
                    if (!_shell.TryDelete(song)) return;
                    Clear();
                    _shell.ShowLibrary();
                    _shell.ShowToast("Música excluída. Ela está na Lixeira.");
                });
        }

        private static string Shorten(string text, int length)
        {
            text = (text ?? "").Trim();
            return text.Length <= length ? text : text.Substring(0, length - 1).TrimEnd() + "…";
        }
    }
}
