using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Batuta.Application;
using Batuta.Infrastructure;

namespace Batuta.Presentation
{
    // Icons from the Segoe icon font that ships with Windows 10 and 11.
    public static class Glyph
    {
        public const string Add = "\uE710";
        public const string Back = "\uE72B";
        public const string Check = "\uE73E";
        public const string Clock = "\uE823";
        public const string Close = "\uE711";
        public const string Copy = "\uE8C8";
        public const string Delete = "\uE74D";
        public const string Export = "\uEDE1";
        public const string Import = "\uE8B5";
        public const string Keyboard = "\uE765";
        public const string Link = "\uE71B";
        public const string Minus = "\uE738";
        public const string Note = "\uEC4F";
        public const string Notes = "\uE8D6";
        public const string Pause = "\uE769";
        public const string Pin = "\uE718";
        public const string Play = "\uE768";
        public const string Search = "\uE721";
        public const string Settings = "\uE713";
        public const string Speed = "\uEC4A";
        public const string Stop = "\uE71A";
        public const string Sustain = "\uE9D9";
        public const string Tag = "\uE8EC";
        public const string Transpose = "\uE8CB";
        public const string Unpin = "\uE77A";
        public const string Warning = "\uE7BA";
    }

    // Small pieces the views share.
    public static class Ui
    {
        public static readonly DependencyProperty RadiusProperty = DependencyProperty.RegisterAttached(
            "Radius", typeof(CornerRadius), typeof(Ui), new PropertyMetadata(new CornerRadius(8)));

        public static readonly DependencyProperty HintProperty = DependencyProperty.RegisterAttached(
            "Hint", typeof(string), typeof(Ui), new PropertyMetadata(""));

        public static CornerRadius GetRadius(DependencyObject element)
        {
            return (CornerRadius)element.GetValue(RadiusProperty);
        }

        public static void SetRadius(DependencyObject element, CornerRadius value)
        {
            element.SetValue(RadiusProperty, value);
        }

        public static string GetHint(DependencyObject element)
        {
            return (string)element.GetValue(HintProperty);
        }

        public static void SetHint(DependencyObject element, string value)
        {
            element.SetValue(HintProperty, value);
        }

        // Windows' "show animations" setting, the desktop counterpart of prefers-reduced-motion.
        public static bool Animations
        {
            get { return SystemParameters.ClientAreaAnimation; }
        }

        public static bool IsDark { get; private set; }

        public static void ApplyTheme(ThemeChoice choice)
        {
            bool dark = choice == ThemeChoice.Dark || (choice == ThemeChoice.System && SystemTheme.PrefersDark());
            IsDark = dark;
            var tokens = new ResourceDictionary
            {
                Source = new Uri("/Batuta;component/Presentation/Themes/" + (dark ? "Dark" : "Light") + ".xaml", UriKind.Relative)
            };
            System.Windows.Application.Current.Resources.MergedDictionaries[0] = tokens;
        }

        public static TextBlock Icon(string glyph, double size)
        {
            var icon = new TextBlock { Text = glyph, FontSize = size, VerticalAlignment = VerticalAlignment.Center };
            icon.SetResourceReference(TextBlock.FontFamilyProperty, "FontIcon");
            return icon;
        }

        // A pill with an icon and a short fact, such as "120 BPM".
        public static Border Chip(string glyph, string text, string tooltip, bool accent)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            if (glyph != null)
            {
                TextBlock icon = Icon(glyph, 12);
                icon.Margin = new Thickness(0, 1, 6, 0);
                icon.SetResourceReference(TextBlock.ForegroundProperty, accent ? "AccentText" : "TextMuted");
                row.Children.Add(icon);
            }
            var label = new TextBlock { Text = text, FontSize = 12 };
            if (accent) label.SetResourceReference(TextBlock.ForegroundProperty, "AccentText");
            row.Children.Add(label);

            var chip = new Border { Child = row, ToolTip = tooltip };
            chip.SetResourceReference(FrameworkElement.StyleProperty, "Chip");
            if (accent) chip.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
            return chip;
        }

        // The words behind the difficulty symbol, for tooltips.
        public static string LevelName(int level)
        {
            if (level <= 1) return "Nível 1 de 3: o mais fácil";
            return level == 2 ? "Nível 2 de 3" : "Nível 3 de 3: o mais difícil";
        }

        public static string Plural(int count, string one, string many)
        {
            return count + " " + (count == 1 ? one : many);
        }

        // A caption under a field: what the field is and why it is worth filling.
        public static TextBlock Caption(string text)
        {
            var caption = new TextBlock { Text = text };
            caption.SetResourceReference(FrameworkElement.StyleProperty, "Caption");
            return caption;
        }

        public static void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // no browser or folder handler registered; nothing useful to do
            }
        }

        public static T FindParent<T>(DependencyObject child) where T : DependencyObject
        {
            for (DependencyObject parent = VisualTreeHelper.GetParent(child); parent != null; parent = VisualTreeHelper.GetParent(parent))
            {
                var found = parent as T;
                if (found != null) return found;
            }
            return null;
        }
    }
}
