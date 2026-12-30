using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Batuta.Domain;
using Batuta.Presentation.Controls;

namespace Batuta.Presentation.Views
{
    // The song list: search, create, import, and one card per song.
    public partial class LibraryView : UserControl
    {
        private const string EasterEggWord = "batista";

        private MainWindow _shell;
        private Session _session;

        public LibraryView()
        {
            InitializeComponent();
        }

        public void Attach(MainWindow shell, Session session)
        {
            _shell = shell;
            _session = session;
            VersionText.Text = AppInfo.Name + " " + AppInfo.Version + "  ·  feito por ";
            AuthorLink.Content = "@" + AppInfo.AuthorHandle;
        }

        public void Refresh()
        {
            string query = SearchBox.Text.Trim();
            IList<Song> songs = _session.Library.Search(query);
            int total = _session.Library.Songs.Count;

            SongList.Children.Clear();
            if (!_session.Settings.GuideSeen && query.Length == 0 && total > 0) SongList.Children.Add(BuildGuideCard());
            if (SongText.Fold(query).Contains(EasterEggWord)) SongList.Children.Add(BuildCreditCard());
            foreach (Song song in songs) SongList.Children.Add(BuildCard(song));

            CountText.Text = total == 0
                ? "Nenhuma música salva"
                : query.Length == 0 ? Ui.Plural(total, "música", "músicas") : songs.Count + " de " + Ui.Plural(total, "música", "músicas");

            bool empty = SongList.Children.Count == 0;
            EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            Scroll.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            if (!empty) return;

            if (total == 0)
            {
                EmptyTitle.Text = "Sua lista está vazia";
                EmptyBody.Text = "Crie a primeira música, ou arraste para esta janela os arquivos .txt com as partituras.";
                EmptyAction.Visibility = Visibility.Visible;
            }
            else
            {
                EmptyTitle.Text = "Nada encontrado para “" + query + "”";
                EmptyBody.Text = "Confira a escrita, ou busque por outro pedaço do título, do artista ou do gênero.";
                EmptyAction.Visibility = Visibility.Collapsed;
            }
        }

        private Button BuildCard(Song song)
        {
            int level = song.ClosestLevel(_session.Settings.LastLevel);
            ParsedSheet sheet = song.Level(level).Parse(false);

            var title = new TextBlock { Text = song.Title };
            title.SetResourceReference(StyleProperty, "Title");

            var details = new List<string>();
            if (song.Artist.Length > 0) details.Add("por " + song.Artist);
            if (song.Genre.Length > 0) details.Add(song.Genre);
            var subtitle = new TextBlock { Text = string.Join("  ·  ", details), FontSize = 12, Margin = new Thickness(0, 3, 0, 0) };
            subtitle.SetResourceReference(StyleProperty, "Muted");
            if (details.Count == 0) subtitle.Visibility = Visibility.Collapsed;

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            if (ReferenceEquals(song, _shell.LoadedSong))
            {
                var loaded = new StackPanel { Orientation = Orientation.Horizontal };
                TextBlock mark = Ui.Icon(Glyph.Play, 10);
                mark.Margin = new Thickness(0, 1, 7, 0);
                mark.SetResourceReference(TextBlock.ForegroundProperty, "AccentText");
                mark.ToolTip = "É a música carregada: o atalho de tocar vale para ela.";
                loaded.Children.Add(mark);
                loaded.Children.Add(title);
                text.Children.Add(loaded);
            }
            else
            {
                text.Children.Add(title);
            }
            text.Children.Add(subtitle);

            var levels = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            for (int number = 1; number <= Song.LevelCount; number++)
            {
                if (!song.HasLevel(number)) continue;
                levels.Children.Add(new LevelBars { Level = number, Margin = new Thickness(9, 0, 0, 0), ToolTip = Ui.LevelName(number) });
            }
            var duration = new TextBlock
            {
                Text = SongText.FormatTime(sheet.DurationMs),
                FontSize = 12,
                Margin = new Thickness(0, 5, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            duration.SetResourceReference(StyleProperty, "Muted");

            var facts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            facts.Children.Add(levels);
            facts.Children.Add(duration);

            var layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition());
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(facts, 1);
            layout.Children.Add(text);
            layout.Children.Add(facts);

            var card = new Button { Content = layout, Margin = new Thickness(0, 0, 0, 8) };
            card.SetResourceReference(StyleProperty, "Card");
            AutomationProperties.SetName(card, song.Title);
            card.Click += (sender, e) => _shell.ShowPlayer(song, _session.Settings.LastLevel);
            return card;
        }

        // The whole app in three steps, shown until the player dismisses it.
        private Border BuildGuideCard()
        {
            var title = new TextBlock { Text = "Como tocar" };
            title.SetResourceReference(StyleProperty, "Label");

            var content = new StackPanel();
            content.Children.Add(title);
            string[] steps =
            {
                "Escolha uma música da lista, ou crie a sua em “Nova”.",
                "Abra o piano dentro do jogo.",
                "Aperte " + _shell.PlayKey + " para tocar e " + _shell.StopKey + " para parar."
            };
            for (int i = 0; i < steps.Length; i++)
            {
                TextBlock step = Ui.Caption((i + 1) + ".  " + steps[i]);
                step.Margin = new Thickness(0, i == 0 ? 6 : 3, 0, 0);
                step.SetResourceReference(TextBlock.ForegroundProperty, "Text");
                content.Children.Add(step);
            }

            var dismiss = new Button { Content = "Entendi", Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            dismiss.SetResourceReference(StyleProperty, "ChipButton");
            AutomationProperties.SetAutomationId(dismiss, "GuideDismiss");
            dismiss.Click += (sender, e) =>
            {
                _session.Settings.GuideSeen = true;
                _session.Save();
                Refresh();
            };
            content.Children.Add(dismiss);

            var card = new Border { Child = content, Margin = new Thickness(0, 0, 0, 8) };
            card.SetResourceReference(StyleProperty, "Panel");
            card.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
            card.SetResourceReference(Border.BorderBrushProperty, "AccentSoft");
            return card;
        }

        // Shown to whoever searches for the author's surname.
        private Border BuildCreditCard()
        {
            var title = new TextBlock { Text = "Você encontrou o maestro  \u266A", TextWrapping = TextWrapping.Wrap };
            title.SetResourceReference(StyleProperty, "Label");

            TextBlock body = Ui.Caption(AppInfo.Name + " foi criado por " + AppInfo.Author + ". Se ele ajudou no seu show, deixe uma estrela no GitHub.");
            body.Margin = new Thickness(0, 4, 0, 8);
            body.SetResourceReference(TextBlock.ForegroundProperty, "Text");

            var link = new Button { Content = "github.com/" + AppInfo.AuthorHandle };
            link.SetResourceReference(StyleProperty, "Link");
            link.Click += OnAuthor;

            var content = new StackPanel();
            content.Children.Add(title);
            content.Children.Add(body);
            content.Children.Add(link);

            var card = new Border { Child = content, Margin = new Thickness(0, 0, 0, 8) };
            card.SetResourceReference(StyleProperty, "Panel");
            card.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
            return card;
        }

        private void OnSearchChanged(object sender, TextChangedEventArgs e)
        {
            if (_session != null) Refresh();
        }

        private void OnSearchKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || SearchBox.Text.Length == 0) return;
            SearchBox.Clear();
            e.Handled = true;
        }

        private void OnNew(object sender, RoutedEventArgs e)
        {
            _shell.ShowEditor(null, SongFile.DefaultLevel);
        }

        private void OnSettings(object sender, RoutedEventArgs e)
        {
            _shell.ShowSettings();
        }

        private void OnImport(object sender, RoutedEventArgs e)
        {
            _shell.PickAndImport();
        }

        private void OnAuthor(object sender, RoutedEventArgs e)
        {
            Ui.OpenUrl(AppInfo.AuthorUrl);
        }
    }
}
