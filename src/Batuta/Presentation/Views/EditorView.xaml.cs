using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Batuta.Application;
using Batuta.Domain;
using Batuta.Presentation.Controls;

namespace Batuta.Presentation.Views
{
    // Creates or edits a song: its name and credits, and one sheet per difficulty level.
    public partial class EditorView : UserControl
    {
        private static readonly string[] GenreSuggestions = { "Pop", "Rock", "Clássica", "Anime", "Games", "Filmes", "Sertanejo", "Funk" };

        private readonly SongLevel[] _levels = new SongLevel[Song.LevelCount];
        private MainWindow _shell;
        private Session _session;
        private Song _original;      // null while creating a song
        private int _level = SongFile.DefaultLevel;
        private bool _loading;
        private bool _dirty;

        public EditorView()
        {
            InitializeComponent();
            for (int i = 0; i < _levels.Length; i++) _levels[i] = new SongLevel();

            foreach (string genre in GenreSuggestions)
            {
                string suggestion = genre;
                var chip = new Button { Content = suggestion, Margin = new Thickness(0, 0, 6, 6) };
                chip.SetResourceReference(StyleProperty, "ChipButton");
                chip.Click += (sender, e) => GenreBox.Text = suggestion;
                GenreChips.Children.Add(chip);
            }
        }

        public void Attach(MainWindow shell, Session session)
        {
            _shell = shell;
            _session = session;
        }

        // `song` is null to create a new one.
        public void Open(Song song, int level)
        {
            _original = song;
            _level = level >= 1 && level <= Song.LevelCount ? level : SongFile.DefaultLevel;

            _loading = true;
            HeaderText.Text = song == null ? "Nova música" : "Editar música";
            TitleBox.Text = song == null ? "" : song.Title;
            ArtistBox.Text = song == null ? "" : song.Artist;
            GenreBox.Text = song == null ? "" : song.Genre;
            SourceBox.Text = song == null ? "" : song.Source;
            for (int i = 0; i < _levels.Length; i++)
            {
                SongLevel saved = song == null ? null : song.Level(i + 1);
                _levels[i] = saved == null ? new SongLevel() : saved.Clone();
            }
            TitleError.Visibility = Visibility.Collapsed;
            SheetError.Visibility = Visibility.Collapsed;
            TransposeCaption.Text = _session.Settings.AppTransposes
                ? "Algumas partituras pedem, por exemplo, “Transpose +2”. Coloque o número aqui e o Batuta já toca no tom certo: no jogo, deixe a transposição em 0. Vazio ou 0 quer dizer sem transposição."
                : "Algumas partituras pedem, por exemplo, “Transpose +2”. Anote o número aqui para o Batuta lembrar você de ajustar a transposição no jogo antes de tocar.";

            RadioButton[] tabs = { Tab1, Tab2, Tab3 };
            tabs[_level - 1].IsChecked = true;
            ShowLevel();
            _loading = false;
            _dirty = false;

            Scroll.ScrollToTop();
            if (song == null) TitleBox.Focus();
        }

        private SongLevel Current
        {
            get { return _levels[_level - 1]; }
        }

        // Puts the current level's values on screen.
        private void ShowLevel()
        {
            bool wasLoading = _loading;
            _loading = true;
            SheetBox.Text = Current.Sheet;
            BpmBox.Value = Current.Bpm;
            TransposeBox.Value = Current.Transpose;
            SustainUnset.IsChecked = Current.Sustain == Sustain.Unset;
            SustainOn.IsChecked = Current.Sustain == Sustain.On;
            SustainOff.IsChecked = Current.Sustain == Sustain.Off;
            _loading = wasLoading;
            UpdateStats();
        }

        // What the sheet adds up to, so a typo shows before the song is saved.
        private void UpdateStats()
        {
            ParsedSheet sheet = Current.Parse(_session.Settings.AppTransposes);

            Tab1Mark.Visibility = _levels[0].IsEmpty ? Visibility.Collapsed : Visibility.Visible;
            Tab2Mark.Visibility = _levels[1].IsEmpty ? Visibility.Collapsed : Visibility.Visible;
            Tab3Mark.Visibility = _levels[2].IsEmpty ? Visibility.Collapsed : Visibility.Visible;

            if (sheet.Events.Count == 0)
            {
                StatsText.Text = Current.IsEmpty ? "Este nível ainda não tem partitura." : "Nenhuma nota reconhecida nesta partitura.";
                WarningText.Text = "";
                WarningText.Visibility = Visibility.Collapsed;
                if (!DurationBox.IsKeyboardFocused) DurationBox.Text = "";
                return;
            }

            var facts = new List<string>();
            facts.Add(Ui.Plural(sheet.NoteCount, "nota", "notas"));
            facts.Add("dura " + SongText.FormatTime(sheet.DurationMs));
            if (sheet.MaxChord > 1) facts.Add("até " + sheet.MaxChord + " teclas juntas");
            if (sheet.HasTempoChanges) facts.Add("a velocidade muda no meio");
            StatsText.Text = string.Join("  ·  ", facts);
            if (!DurationBox.IsKeyboardFocused) DurationBox.Text = SongText.FormatTime(sheet.DurationMs);

            var warnings = new List<string>();
            if (sheet.IgnoredChars > 0)
            {
                warnings.Add(Ui.Plural(sheet.IgnoredChars, "caractere não é tecla do piano e foi ignorado.", "caracteres não são teclas do piano e foram ignorados."));
            }
            if (sheet.FoldedNotes > 0)
            {
                warnings.Add(Ui.Plural(sheet.FoldedNotes, "nota sai do teclado com esta transposição e toca uma oitava ao lado.",
                    "notas saem do teclado com esta transposição e tocam uma oitava ao lado."));
            }
            WarningText.Text = string.Join(" ", warnings);
            WarningText.Visibility = warnings.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // ----- edits -----

        private void OnFieldChanged(object sender, TextChangedEventArgs e)
        {
            if (_loading) return;
            _dirty = true;
            if (TitleBox.Text.Trim().Length > 0) TitleError.Visibility = Visibility.Collapsed;
        }

        private void OnTabChecked(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _level = int.Parse((string)((RadioButton)sender).Tag, CultureInfo.InvariantCulture);
            ShowLevel();
        }

        private void OnSheetChanged(object sender, TextChangedEventArgs e)
        {
            if (_loading) return;
            Current.Sheet = SheetBox.Text;
            _dirty = true;
            SheetError.Visibility = Visibility.Collapsed;
            UpdateStats();
        }

        private void OnBpmChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            Current.Bpm = BpmBox.Value;
            _dirty = true;
            UpdateStats();
        }

        private void OnTransposeChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            double? value = TransposeBox.Value;
            Current.Transpose = value.HasValue && value.Value != 0 ? (int?)Math.Round(value.Value) : null;
            _dirty = true;
            UpdateStats();
        }

        private void OnSustainChecked(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            Current.Sustain = SustainOn.IsChecked == true ? Sustain.On : SustainOff.IsChecked == true ? Sustain.Off : Sustain.Unset;
            _dirty = true;
        }

        private void OnDurationKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            ApplyDuration();
            e.Handled = true;
        }

        private void OnDurationCommitted(object sender, KeyboardFocusChangedEventArgs e)
        {
            ApplyDuration();
        }

        // Stretches or squeezes the tempo so the song lasts what the player typed.
        private void ApplyDuration()
        {
            if (_loading) return;
            ParsedSheet sheet = Current.Parse(false);
            double wanted;
            bool typed = SongText.TryParseTime(DurationBox.Text, out wanted);
            bool same = typed && SongText.FormatTime(wanted) == SongText.FormatTime(sheet.DurationMs);
            if (sheet.Events.Count > 0 && typed && !same)
            {
                SongText.ScaleTempo(Current, sheet.DurationMs / wanted);
                _dirty = true;
                ShowLevel();
                return;
            }
            DurationBox.Text = sheet.Events.Count > 0 ? SongText.FormatTime(sheet.DurationMs) : "";
        }

        private void OnPaste(object sender, RoutedEventArgs e)
        {
            string text;
            try
            {
                text = Clipboard.GetText();
            }
            catch (COMException)
            {
                text = "";
            }
            if (string.IsNullOrWhiteSpace(text))
            {
                _shell.ShowToast("Não há texto copiado. Copie a partitura no site e tente de novo.");
                return;
            }
            SheetBox.Focus();
            SheetBox.SelectedText = text;
            SheetBox.CaretIndex = SheetBox.SelectionStart + SheetBox.SelectionLength;
        }

        private void OnClearSheet(object sender, RoutedEventArgs e)
        {
            if (SheetBox.Text.Length == 0) return;
            _shell.Confirm("Limpar a partitura deste nível?", "Os outros níveis e os dados da música continuam como estão.", "Limpar", true,
                () => SheetBox.Clear());
        }

        // Writes "{bpm N}" where the cursor is: from there on the song plays at that tempo.
        private void OnTempoMark(object sender, RoutedEventArgs e)
        {
            int caret = MarkPosition(SheetBox.Text, SheetBox.CaretIndex);
            ParsedSheet sheet = Current.Parse(false);
            double bpm = Current.Bpm ?? SheetOptions.DefaultBpm;
            int at = sheet.Events.Count == 0 ? -1 : sheet.EventIndexAt(caret);
            if (at >= 0) bpm = sheet.Events[at].Bpm;

            var box = new NumberBox { Minimum = SheetOptions.MinBpm, Maximum = SheetOptions.MaxBpm, Fallback = bpm, HorizontalAlignment = HorizontalAlignment.Left };
            box.Value = Math.Round(bpm);
            var content = new StackPanel();
            content.Children.Add(box);
            TextBlock caption = Ui.Caption("O novo BPM vale do cursor até o fim da música, ou até a próxima mudança. No texto ele aparece assim: {bpm 140}. Para desfazer, basta apagar esse trecho.");
            caption.Margin = new Thickness(0, 8, 0, 0);
            content.Children.Add(caption);

            _shell.ShowDialog("Mudar a velocidade a partir do cursor",
                "Clique antes na partitura, no ponto em que a música acelera ou desacelera.", content, "Inserir", false, () =>
                {
                    double? value = box.Value;
                    if (!value.HasValue) return;
                    string mark = "{bpm " + SongFile.FormatNumber(value.Value) + "}";
                    SheetBox.Text = SheetBox.Text.Insert(caret, mark);
                    SheetBox.Focus();
                    SheetBox.CaretIndex = caret + mark.Length;
                });
        }

        // A mark cannot sit inside "[...]": there it would split the chord. It goes before it.
        private static int MarkPosition(string text, int caret)
        {
            caret = Math.Max(0, Math.Min(text.Length, caret));
            for (int i = caret - 1; i >= 0 && text[i] != '\n'; i--)
            {
                if (text[i] == ']') break;
                if (text[i] == '[') return i;
            }
            return caret;
        }

        private void OnNotationHelp(object sender, RoutedEventArgs e)
        {
            var rows = new StackPanel();
            AddHelpRow(rows, "a s d f", "Letras e números são as teclas do piano. Com espaço entre elas, é uma nota por vez, no ritmo.");
            AddHelpRow(rows, "asdf", "Coladas, as notas saem rápidas, uma atrás da outra.");
            AddHelpRow(rows, "a|s   a-s", "A barra ou o traço é uma pausa. Quanto mais barras, maior a pausa.");
            AddHelpRow(rows, "[asd]", "Entre colchetes, as teclas são apertadas juntas (um acorde).");
            AddHelpRow(rows, "T  Y  !  @", "Maiúsculas e símbolos são as teclas pretas: o Batuta aperta Shift por você.");
            AddHelpRow(rows, "{bpm 140}", "Muda a velocidade daquele ponto em diante.");
            AddHelpRow(rows, "# texto", "Linha de anotação: não toca nada.");
            _shell.ShowDialog("Como ler uma partitura", "É o formato do Virtual Piano, usado na maioria dos sites.", rows, null, false, null);
        }

        private static void AddHelpRow(StackPanel rows, string sample, string meaning)
        {
            var code = new TextBlock { Text = sample, FontSize = 13, Margin = new Thickness(0, 8, 0, 2) };
            code.SetResourceReference(TextBlock.FontFamilyProperty, "FontMono");
            code.SetResourceReference(TextBlock.ForegroundProperty, "AccentText");
            rows.Children.Add(code);
            rows.Children.Add(Ui.Caption(meaning));
        }

        // ----- leaving -----

        private void OnSave(object sender, RoutedEventArgs e)
        {
            var song = new Song
            {
                Id = _original == null ? null : _original.Id,
                Title = TitleBox.Text.Trim(),
                Artist = ArtistBox.Text.Trim(),
                Genre = GenreBox.Text.Trim(),
                Source = SourceBox.Text.Trim()
            };
            for (int i = 0; i < _levels.Length; i++)
            {
                SongLevel level = _levels[i].Clone();
                level.Sheet = SongFile.NormalizeSheet(level.Sheet);
                song.SetLevel(i + 1, level);
            }

            SongProblem problem = SongLibrary.Check(song);
            if (problem == SongProblem.MissingTitle)
            {
                TitleError.Visibility = Visibility.Visible;
                Scroll.ScrollToTop();
                TitleBox.Focus();
                return;
            }
            if (problem == SongProblem.MissingSheet)
            {
                SheetError.Visibility = Visibility.Visible;
                SheetBox.Focus();
                return;
            }
            if (!_shell.TrySave(song)) return;

            _dirty = false;
            _shell.ShowPlayer(song, _level);
            _shell.ShowToast(_original == null ? "Música criada." : "Alterações salvas.");
        }

        private void OnCancel(object sender, RoutedEventArgs e)
        {
            if (!_dirty)
            {
                Leave();
                return;
            }
            _shell.Confirm("Sair sem salvar?", "O que você mudou nesta tela será perdido.", "Sair sem salvar", true, Leave);
        }

        private void Leave()
        {
            _dirty = false;
            if (_original != null) _shell.ShowPlayer(_original, _level);
            else _shell.ShowLibrary();
        }
    }
}
