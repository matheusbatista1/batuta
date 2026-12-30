using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Batuta.Domain;

namespace Batuta.Presentation.Controls
{
    // Notes fall towards a keyboard and light the key they land on.
    public sealed class FallingNotesView : FrameworkElement
    {
        private const double LookAheadMs = 2600;   // how far ahead of the music the top edge is
        private const double GlowMs = 160;         // how long a key stays lit after its note
        private const int MinKeys = 24;

        public static readonly DependencyProperty NoteBrushProperty = BrushProperty("NoteBrush");
        public static readonly DependencyProperty SharpBrushProperty = BrushProperty("SharpBrush");
        public static readonly DependencyProperty WhiteBrushProperty = BrushProperty("WhiteBrush");
        public static readonly DependencyProperty BlackBrushProperty = BrushProperty("BlackBrush");
        public static readonly DependencyProperty EdgeBrushProperty = BrushProperty("EdgeBrush");
        public static readonly DependencyProperty LabelBrushProperty = BrushProperty("LabelBrush");
        public static readonly DependencyProperty LaneBrushProperty = BrushProperty("LaneBrush");

        private ParsedSheet _sheet = ParsedSheet.Empty;
        private double _position;
        private int _low;                // first key shown
        private int _high = 61;          // one past the last key shown
        private readonly bool[] _lit = new bool[PianoKeyboard.KeyCount];
        private FormattedText[] _labels;
        private double _labelsFor = -1;

        public FallingNotesView()
        {
            SetResourceReference(NoteBrushProperty, "Accent");
            SetResourceReference(SharpBrushProperty, "AccentDeep");
            SetResourceReference(WhiteBrushProperty, "KeyWhite");
            SetResourceReference(BlackBrushProperty, "KeyBlack");
            SetResourceReference(EdgeBrushProperty, "KeyEdge");
            SetResourceReference(LabelBrushProperty, "OnKeyWhite");
            SetResourceReference(LaneBrushProperty, "Hairline");
            ClipToBounds = true;
        }

        private static DependencyProperty BrushProperty(string name)
        {
            return DependencyProperty.Register(name, typeof(Brush), typeof(FallingNotesView),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (sender, e) => ((FallingNotesView)sender)._labels = null));
        }

        private Brush Paint(DependencyProperty property)
        {
            return (Brush)GetValue(property);
        }

        // Shows only the octaves the song uses, so the keys are as wide as they can be.
        public void SetSheet(ParsedSheet sheet)
        {
            _sheet = sheet ?? ParsedSheet.Empty;
            int low = PianoKeyboard.KeyCount;
            int high = 0;
            foreach (SheetEvent note in _sheet.Events)
            {
                foreach (int key in note.Keys)
                {
                    if (key < low) low = key;
                    if (key > high) high = key;
                }
            }
            if (low > high)
            {
                low = 24;
                high = 47;
            }

            _low = low / 12 * 12;
            _high = Math.Min(PianoKeyboard.KeyCount, (high / 12 + 1) * 12);
            while (_high - _low < MinKeys)
            {
                if (_low >= 12) _low -= 12;
                else _high = Math.Min(PianoKeyboard.KeyCount, _high + 12);
            }
            if (_high >= 60) _high = PianoKeyboard.KeyCount;   // the top C has no octave of its own

            _labels = null;
            _position = 0;
            InvalidateVisual();
        }

        public double PositionMs
        {
            get { return _position; }
            set
            {
                if (Math.Abs(_position - value) < 0.01) return;
                _position = value;
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext drawing)
        {
            double width = ActualWidth;
            double height = ActualHeight;
            if (width < 60 || height < 70) return;

            int whiteOffset = PianoKeyboard.WhiteKeysBefore(_low);
            int whites = PianoKeyboard.WhiteKeysBefore(_high) - whiteOffset;
            double keyWidth = width / whites;
            double keyboardHeight = Math.Round(Math.Min(74, Math.Max(40, height * 0.24)));
            double fall = height - keyboardHeight;
            double blackWidth = Math.Max(4, keyWidth * 0.6);
            double pixelsPerMs = fall / LookAheadMs;

            Brush lane = Paint(LaneBrushProperty);
            for (int key = _low; key < _high; key += 12)
            {
                double x = Math.Round((PianoKeyboard.WhiteKeysBefore(key) - whiteOffset) * keyWidth);
                if (x > 0) drawing.DrawRectangle(lane, null, new Rect(x, 0, 1, fall));
            }

            Array.Clear(_lit, 0, _lit.Length);
            List<SheetEvent> events = _sheet.Events;
            int first = Math.Max(0, _sheet.EventIndexAtTime(_position - GlowMs));

            drawing.PushClip(new RectangleGeometry(new Rect(0, 0, width, fall)));
            for (int i = first; i < events.Count; i++)
            {
                SheetEvent note = events[i];
                double ahead = note.TimeMs - _position;
                if (ahead > LookAheadMs) break;

                double gap = i + 1 < events.Count ? events[i + 1].TimeMs - note.TimeMs : 400;
                double length = Math.Max(9, Math.Min(64, gap * pixelsPerMs * 0.85));
                double bottom = fall - ahead * pixelsPerMs;
                bool sounding = ahead <= 0 && ahead >= -GlowMs;

                foreach (int key in note.Keys)
                {
                    if (key < _low || key >= _high) continue;
                    if (sounding) _lit[key] = true;
                    if (ahead < 0) continue;

                    bool black = PianoKeyboard.IsBlack(key);
                    double x = (PianoKeyboard.WhiteKeysBefore(key) - whiteOffset) * keyWidth;
                    Rect shape = black
                        ? new Rect(x - blackWidth / 2, bottom - length, blackWidth, length)
                        : new Rect(x + 1.5, bottom - length, Math.Max(3, keyWidth - 3), length);
                    drawing.DrawRoundedRectangle(Paint(black ? SharpBrushProperty : NoteBrushProperty), null, shape, 3, 3);
                }
            }
            drawing.Pop();

            DrawKeyboard(drawing, fall, keyboardHeight, keyWidth, blackWidth, whiteOffset);
        }

        private void DrawKeyboard(DrawingContext drawing, double top, double height, double keyWidth, double blackWidth, int whiteOffset)
        {
            Brush note = Paint(NoteBrushProperty);
            var edge = new Pen(Paint(EdgeBrushProperty), 1);
            bool showLabels = keyWidth >= 12;
            if (showLabels && (_labels == null || Math.Abs(_labelsFor - keyWidth) > 0.01)) BuildLabels(keyWidth);

            for (int key = _low; key < _high; key++)
            {
                if (PianoKeyboard.IsBlack(key)) continue;
                double x = Math.Round((PianoKeyboard.WhiteKeysBefore(key) - whiteOffset) * keyWidth);
                double right = Math.Round((PianoKeyboard.WhiteKeysBefore(key) - whiteOffset + 1) * keyWidth);
                var shape = new Rect(x + 0.5, top + 0.5, Math.Max(1, right - x - 1), height - 1);
                drawing.DrawRoundedRectangle(_lit[key] ? note : Paint(WhiteBrushProperty), edge, shape, 2, 2);
                if (showLabels && !_lit[key])
                {
                    FormattedText label = _labels[key];
                    drawing.DrawText(label, new Point(x + (right - x - label.Width) / 2, top + height - label.Height - 3));
                }
            }

            double blackHeight = Math.Round(height * 0.6);
            for (int key = _low; key < _high; key++)
            {
                if (!PianoKeyboard.IsBlack(key)) continue;
                double x = (PianoKeyboard.WhiteKeysBefore(key) - whiteOffset) * keyWidth;
                var shape = new Rect(Math.Round(x - blackWidth / 2), top, Math.Round(blackWidth), blackHeight);
                drawing.DrawRoundedRectangle(_lit[key] ? note : Paint(BlackBrushProperty), null, shape, 2, 2);
            }

            drawing.DrawRectangle(note, null, new Rect(0, top - 1, ActualWidth, 2));
        }

        // The character that plays each white key, so the view doubles as a legend.
        private void BuildLabels(double keyWidth)
        {
            var typeface = new Typeface((FontFamily)FindResource("FontMono"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            double size = Math.Max(9, Math.Min(12, keyWidth * 0.62));
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            _labels = new FormattedText[PianoKeyboard.KeyCount];
            for (int key = 0; key < _labels.Length; key++)
            {
                _labels[key] = new FormattedText(PianoKeyboard.CharAt(key).ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    typeface, size, Paint(LabelBrushProperty), null, TextFormattingMode.Display, pixelsPerDip);
            }
            _labelsFor = keyWidth;
        }
    }
}
