using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Batuta.Presentation.Controls
{
    // The difficulty symbol: three rising bars, as many filled as the level. A symbol reads the
    // same on every sheet site, whatever each one calls its levels.
    public sealed class LevelBars : FrameworkElement
    {
        public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(
            "Level", typeof(int), typeof(LevelBars), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
            "Fill", typeof(Brush), typeof(LevelBars), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(
            "Track", typeof(Brush), typeof(LevelBars), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(
            "Unit", typeof(double), typeof(LevelBars), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        public LevelBars()
        {
            SetResourceReference(FillProperty, "AccentText");
            SetResourceReference(TrackProperty, "HairlineStrong");
            VerticalAlignment = VerticalAlignment.Center;
            SnapsToDevicePixels = true;
        }

        public int Level
        {
            get { return (int)GetValue(LevelProperty); }
            set { SetValue(LevelProperty, value); }
        }

        public Brush Fill
        {
            get { return (Brush)GetValue(FillProperty); }
            set { SetValue(FillProperty, value); }
        }

        public Brush Track
        {
            get { return (Brush)GetValue(TrackProperty); }
            set { SetValue(TrackProperty, value); }
        }

        public double Unit
        {
            get { return (double)GetValue(UnitProperty); }
            set { SetValue(UnitProperty, value); }
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            return new Size(16 * Unit, 13 * Unit);
        }

        protected override void OnRender(DrawingContext drawing)
        {
            double unit = Unit;
            for (int bar = 0; bar < 3; bar++)
            {
                double height = (5 + bar * 4) * unit;
                var shape = new Rect(bar * 6 * unit, 13 * unit - height, 4 * unit, height);
                drawing.DrawRoundedRectangle(bar < Level ? Fill : Track, null, shape, unit, unit);
            }
        }
    }

    // The song's timeline. Click or drag to choose where to play from.
    public sealed class SeekBar : FrameworkElement
    {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
            "Value", typeof(double), typeof(SeekBar), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty StartProperty = DependencyProperty.Register(
            "Start", typeof(double), typeof(SeekBar), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
            "TrackBrush", typeof(Brush), typeof(SeekBar), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty FillBrushProperty = DependencyProperty.Register(
            "FillBrush", typeof(Brush), typeof(SeekBar), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty ThumbBrushProperty = DependencyProperty.Register(
            "ThumbBrush", typeof(Brush), typeof(SeekBar), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        private IList<double> _marks = new double[0];

        // Raised while dragging (final = false) and when the mouse lets go (final = true).
        public event Action<double, bool> Seeking;

        public SeekBar()
        {
            SetResourceReference(TrackBrushProperty, "HairlineStrong");
            SetResourceReference(FillBrushProperty, "Accent");
            SetResourceReference(ThumbBrushProperty, "Text");
            Height = 20;
            Cursor = Cursors.Hand;
            Focusable = false;
        }

        // Played fraction, 0 to 1.
        public double Value
        {
            get { return (double)GetValue(ValueProperty); }
            set { SetValue(ValueProperty, value); }
        }

        // Where playback starts from, 0 to 1. Drawn as a notch when it is not the beginning.
        public double Start
        {
            get { return (double)GetValue(StartProperty); }
            set { SetValue(StartProperty, value); }
        }

        public bool IsDragging
        {
            get { return IsMouseCaptured; }
        }

        // Points where the tempo changes, as fractions of the song.
        public IList<double> Marks
        {
            get { return _marks; }
            set
            {
                _marks = value ?? new double[0];
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext drawing)
        {
            double width = ActualWidth;
            double middle = Math.Round(ActualHeight / 2);
            if (width <= 12) return;

            const double inset = 6;
            double span = width - inset * 2;
            double value = Math.Max(0, Math.Min(1, Value));
            Brush fill = (Brush)GetValue(FillBrushProperty);
            Brush track = (Brush)GetValue(TrackBrushProperty);

            drawing.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, ActualHeight));
            drawing.DrawRoundedRectangle(track, null, new Rect(inset, middle - 2, span, 4), 2, 2);
            if (value > 0) drawing.DrawRoundedRectangle(fill, null, new Rect(inset, middle - 2, span * value, 4), 2, 2);

            foreach (double mark in _marks)
            {
                drawing.DrawRectangle(fill, null, new Rect(inset + span * mark - 1, middle - 6, 2, 3));
            }
            if (Start > 0.0005)
            {
                drawing.DrawRectangle(fill, null, new Rect(inset + span * Start - 1, middle + 4, 2, 4));
            }
            if (IsMouseOver || IsMouseCaptured)
            {
                drawing.DrawEllipse((Brush)GetValue(ThumbBrushProperty), null, new Point(inset + span * value, middle), 6, 6);
            }
        }

        protected override void OnMouseEnter(MouseEventArgs e)
        {
            InvalidateVisual();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            CaptureMouse();
            Report(e, false);
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (IsMouseCaptured) Report(e, false);
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (!IsMouseCaptured) return;
            ReleaseMouseCapture();
            Report(e, true);
            e.Handled = true;
        }

        private void Report(MouseEventArgs e, bool final)
        {
            double span = Math.Max(1, ActualWidth - 12);
            double fraction = Math.Max(0, Math.Min(1, (e.GetPosition(this).X - 6) / span));
            Value = fraction;
            Action<double, bool> seeking = Seeking;
            if (seeking != null) seeking(fraction, final);
        }
    }

    // A number with minus and plus buttons. Empty means "not set".
    public sealed class NumberBox : StackPanel
    {
        private readonly TextBox _box = new TextBox();
        private bool _writing;

        public event EventHandler ValueChanged;

        public NumberBox()
        {
            Orientation = Orientation.Horizontal;
            Minimum = 0;
            Maximum = 100;
            Step = 1;
            Fallback = 0;

            _box.Width = 64;
            _box.Padding = new Thickness(4, 0, 4, 0);
            _box.TextAlignment = TextAlignment.Center;
            _box.TextChanged += (sender, e) =>
            {
                if (!_writing) Raise();
            };
            _box.LostKeyboardFocus += (sender, e) => Normalize();
            _box.PreviewKeyDown += OnKeyDown;
            // Screen readers and the UI tests find the inner box by the control's own name.
            Loaded += (sender, e) => AutomationProperties.SetAutomationId(_box, Name);

            Children.Add(MakeButton(Glyph.Minus, -1, "Diminuir"));
            Children.Add(_box);
            Children.Add(MakeButton(Glyph.Add, +1, "Aumentar"));
        }

        public double Minimum { get; set; }
        public double Maximum { get; set; }
        public double Step { get; set; }
        public int Decimals { get; set; }
        public bool ShowSign { get; set; }

        // The value the buttons start from while the box is empty.
        public double Fallback { get; set; }

        public string Hint
        {
            get { return Ui.GetHint(_box); }
            set { Ui.SetHint(_box, value); }
        }

        public double BoxWidth
        {
            get { return _box.Width; }
            set { _box.Width = value; }
        }

        public double? Value
        {
            get
            {
                double parsed;
                string text = _box.Text.Trim().Replace(',', '.');
                if (text.Length == 0 || !double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)) return null;
                return Math.Max(Minimum, Math.Min(Maximum, parsed));
            }
            set
            {
                _writing = true;
                _box.Text = value.HasValue ? Format(value.Value) : "";
                _writing = false;
            }
        }

        private string Format(double value)
        {
            // Shown with a decimal comma, the way the app's language writes numbers.
            string text = Math.Round(value, Decimals).ToString(Decimals == 0 ? "0" : "0." + new string('#', Decimals), CultureInfo.InvariantCulture);
            return (ShowSign && value > 0 ? "+" : "") + text.Replace('.', ',');
        }

        private RepeatButton MakeButton(string glyph, int direction, string tooltip)
        {
            var button = new RepeatButton { Content = Ui.Icon(glyph, 11), ToolTip = tooltip, Width = 30, Focusable = false, Delay = 350, Interval = 70 };
            button.SetResourceReference(StyleProperty, "IconButton");
            button.Click += (sender, e) => Nudge(direction);
            return button;
        }

        private void Nudge(int direction)
        {
            double current = Value ?? Fallback - direction * Step;
            Value = Math.Max(Minimum, Math.Min(Maximum, current + direction * Step));
            Raise();
        }

        private void Normalize()
        {
            double? value = Value;
            string normalized = value.HasValue ? Format(value.Value) : "";
            if (_box.Text == normalized) return;
            Value = value;
            Raise();
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Up) Nudge(+1);
            else if (e.Key == Key.Down) Nudge(-1);
            else if (e.Key == Key.Enter) Normalize();
            else return;
            e.Handled = true;
        }

        private void Raise()
        {
            EventHandler changed = ValueChanged;
            if (changed != null) changed(this, EventArgs.Empty);
        }
    }
}
