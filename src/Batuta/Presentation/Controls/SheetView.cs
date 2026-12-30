using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Batuta.Domain;

namespace Batuta.Presentation.Controls
{
    // The sheet as text that follows the music: the sounding note is highlighted, what was
    // already played fades, and a click on any note chooses where to play from.
    // Lives inside a ScrollViewer and scrolls it to keep the current note in view.
    public sealed class SheetView : FrameworkElement
    {
        private const double Pad = 14;
        private const double LineGap = 7;
        private const double FontSize = 15;
        private static readonly TimeSpan HandsOff = TimeSpan.FromSeconds(3);

        public static readonly DependencyProperty TextBrushProperty = BrushProperty("TextBrush");
        public static readonly DependencyProperty CommentBrushProperty = BrushProperty("CommentBrush");
        public static readonly DependencyProperty MarkBrushProperty = BrushProperty("MarkBrush");
        public static readonly DependencyProperty CurrentBrushProperty = BrushProperty("CurrentBrush");
        public static readonly DependencyProperty VeilBrushProperty = BrushProperty("VeilBrush");
        public static readonly DependencyProperty StartBrushProperty = BrushProperty("StartBrush");
        public static readonly DependencyProperty HoverBrushProperty = BrushProperty("HoverBrush");

        private struct Line
        {
            public int Start;
            public int Length;
        }

        private readonly List<Line> _lines = new List<Line>();
        private readonly DispatcherTimer _glide = new DispatcherTimer(DispatcherPriority.Render);
        private FormattedText[] _formatted = new FormattedText[0];
        private string _text = "";
        private ParsedSheet _sheet = ParsedSheet.Empty;
        private ScrollViewer _scroll;
        private double _layoutWidth = -1;
        private double _charWidth = 8;
        private double _lineHeight = 18;
        private int _highlight = -1;
        private int _start;
        private int _hover = -1;
        private double _glideTo;
        private DateTime _userScrolledAt = DateTime.MinValue;

        public event Action<int> NoteClicked;

        public SheetView()
        {
            SetResourceReference(TextBrushProperty, "Text");
            SetResourceReference(CommentBrushProperty, "TextFaint");
            SetResourceReference(MarkBrushProperty, "AccentText");
            SetResourceReference(CurrentBrushProperty, "AccentSoft");
            SetResourceReference(VeilBrushProperty, "Veil");
            SetResourceReference(StartBrushProperty, "Accent");
            SetResourceReference(HoverBrushProperty, "HairlineStrong");

            _glide.Interval = TimeSpan.FromMilliseconds(16);
            _glide.Tick += OnGlide;
            Loaded += OnLoaded;
            Unloaded += (sender, e) => _glide.Stop();
        }

        private static DependencyProperty BrushProperty(string name)
        {
            return DependencyProperty.Register(name, typeof(Brush), typeof(SheetView),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnBrushChanged));
        }

        private static void OnBrushChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var view = (SheetView)sender;
            view._formatted = new FormattedText[view._lines.Count];   // colors are baked into the cached lines
        }

        private Brush Paint(DependencyProperty property)
        {
            return (Brush)GetValue(property);
        }

        public void SetSheet(string text, ParsedSheet sheet)
        {
            _text = (text ?? "").Replace('\t', ' ');
            _sheet = sheet ?? ParsedSheet.Empty;
            _highlight = -1;
            _hover = -1;
            _start = 0;
            _layoutWidth = -1;
            InvalidateMeasure();
            InvalidateVisual();
            if (_scroll != null) _scroll.ScrollToVerticalOffset(0);
        }

        // `next` is the next event to play. While playing, the note before it is the one sounding.
        public void SetProgress(int next, bool playing)
        {
            int count = _sheet.Events.Count;
            int highlight = count == 0 ? -1 : Math.Max(0, Math.Min(count - 1, playing ? next - 1 : next));
            if (highlight == _highlight) return;

            _highlight = highlight;
            InvalidateVisual();
            FollowHighlight();
        }

        public int StartIndex
        {
            get { return _start; }
            set
            {
                if (_start == value) return;
                _start = value;
                InvalidateVisual();
            }
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_scroll != null) return;
            _scroll = Ui.FindParent<ScrollViewer>(this);
            if (_scroll == null) return;
            _scroll.ScrollChanged += (s, args) => InvalidateVisual();
            _scroll.PreviewMouseWheel += (s, args) =>
            {
                _userScrolledAt = DateTime.UtcNow;
                _glide.Stop();
            };
        }

        private double LineStep
        {
            get { return _lineHeight + LineGap; }
        }

        private double PixelsPerDip
        {
            get { return VisualTreeHelper.GetDpi(this).PixelsPerDip; }
        }

        private Typeface Typeface
        {
            get { return new Typeface((FontFamily)FindResource("FontMono"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal); }
        }

        private FormattedText Format(string text, Brush brush)
        {
            return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface, FontSize, brush,
                null, TextFormattingMode.Display, PixelsPerDip);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            double width = double.IsInfinity(availableSize.Width) ? 400 : availableSize.Width;
            if (Math.Abs(width - _layoutWidth) > 0.5) Wrap(width);
            return new Size(width, _lines.Count == 0 ? 0 : Pad * 2 + _lines.Count * LineStep - LineGap);
        }

        // Breaks the text into lines that fit, after a pause or a group when there is one.
        private void Wrap(double width)
        {
            _layoutWidth = width;
            FormattedText probe = Format("0", Brushes.Black);
            _charWidth = probe.WidthIncludingTrailingWhitespace;
            _lineHeight = probe.Height;
            int columns = Math.Max(8, (int)Math.Floor((width - Pad * 2) / _charWidth));

            _lines.Clear();
            int position = 0;
            while (position <= _text.Length)
            {
                int end = _text.IndexOf('\n', position);
                if (end < 0) end = _text.Length;
                int contentEnd = end > position && _text[end - 1] == '\r' ? end - 1 : end;

                if (contentEnd == position) _lines.Add(new Line { Start = position, Length = 0 });
                while (position < contentEnd)
                {
                    int cut = Math.Min(contentEnd, position + columns);
                    if (cut < contentEnd) cut = BreakBefore(position, cut);
                    _lines.Add(new Line { Start = position, Length = cut - position });
                    position = cut;
                }
                position = end + 1;
            }
            if (_text.Length == 0) _lines.Clear();
            _formatted = new FormattedText[_lines.Count];
        }

        private int BreakBefore(int from, int limit)
        {
            int best = -1;
            bool inGroup = false;
            for (int i = from; i < limit; i++)
            {
                char c = _text[i];
                if (c == '[' || c == '{') inGroup = true;
                else if (c == ']' || c == '}') inGroup = false;
                if (!inGroup && (c == ' ' || c == '|' || c == '-' || c == ']' || c == '}')) best = i + 1;
            }
            return best > from ? best : limit;
        }

        private FormattedText Formatted(int index)
        {
            FormattedText formatted = _formatted[index];
            if (formatted != null) return formatted;

            Line line = _lines[index];
            formatted = Format(_text.Substring(line.Start, line.Length), Paint(TextBrushProperty));
            foreach (TextSpan comment in _sheet.Comments) Tint(formatted, line, comment.Start, comment.Length, Paint(CommentBrushProperty), false);
            foreach (SheetMark mark in _sheet.Marks) Tint(formatted, line, mark.SourceStart, mark.SourceLength, Paint(MarkBrushProperty), true);
            _formatted[index] = formatted;
            return formatted;
        }

        private static void Tint(FormattedText formatted, Line line, int start, int length, Brush brush, bool bold)
        {
            int from = Math.Max(start, line.Start);
            int to = Math.Min(start + length, line.Start + line.Length);
            if (to <= from) return;
            formatted.SetForegroundBrush(brush, from - line.Start, to - from);
            if (bold) formatted.SetFontWeight(FontWeights.SemiBold, from - line.Start, to - from);
        }

        protected override void OnRender(DrawingContext drawing)
        {
            drawing.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
            if (_lines.Count == 0) return;

            double top = _scroll != null ? _scroll.VerticalOffset : 0;
            double bottom = _scroll != null ? top + _scroll.ViewportHeight : ActualHeight;
            int first = Math.Max(0, (int)((top - Pad) / LineStep) - 1);
            int last = Math.Min(_lines.Count - 1, (int)((bottom - Pad) / LineStep) + 1);

            if (_highlight >= 0) DrawEvent(drawing, _highlight, Paint(CurrentBrushProperty), null, first, last);
            if (_hover >= 0 && _hover != _highlight) DrawEvent(drawing, _hover, null, new Pen(Paint(HoverBrushProperty), 1), first, last);

            for (int i = first; i <= last; i++)
            {
                if (_lines[i].Length > 0) drawing.DrawText(Formatted(i), new Point(Pad, LineTop(i)));
            }

            if (_highlight > 0)
            {
                int playedEnd = _sheet.Events[_highlight].SourceStart;
                Brush veil = Paint(VeilBrushProperty);
                for (int i = first; i <= last; i++)
                {
                    Line line = _lines[i];
                    if (line.Start >= playedEnd) break;
                    double right = line.Start + line.Length <= playedEnd ? ActualWidth : Pad + (playedEnd - line.Start) * _charWidth - 2;
                    if (right > 0) drawing.DrawRectangle(veil, null, new Rect(0, LineTop(i) - LineGap / 2, right, LineStep));
                }
            }

            if (_start > 0 && _start < _sheet.Events.Count)
            {
                SheetEvent start = _sheet.Events[_start];
                int index = LineOf(start.SourceStart);
                if (index >= first && index <= last)
                {
                    double x = Pad + (start.SourceStart - _lines[index].Start) * _charWidth;
                    double y = LineTop(index);
                    var flag = new StreamGeometry();
                    using (StreamGeometryContext path = flag.Open())
                    {
                        path.BeginFigure(new Point(x - 8, y + 3), true, true);
                        path.LineTo(new Point(x - 2, y + _lineHeight / 2), true, false);
                        path.LineTo(new Point(x - 8, y + _lineHeight - 3), true, false);
                    }
                    drawing.DrawGeometry(Paint(StartBrushProperty), null, flag);
                }
            }
        }

        private double LineTop(int index)
        {
            return Pad + index * LineStep;
        }

        private void DrawEvent(DrawingContext drawing, int eventIndex, Brush fill, Pen pen, int first, int last)
        {
            SheetEvent note = _sheet.Events[eventIndex];
            int from = note.SourceStart;
            int to = from + note.SourceLength;
            for (int i = Math.Max(first, LineOf(from)); i <= last; i++)
            {
                Line line = _lines[i];
                if (line.Start >= to) break;
                int a = Math.Max(from, line.Start);
                int b = Math.Min(to, line.Start + line.Length);
                if (b <= a) continue;
                var box = new Rect(Pad + (a - line.Start) * _charWidth - 2, LineTop(i) - 2, (b - a) * _charWidth + 4, _lineHeight + 4);
                drawing.DrawRoundedRectangle(fill, pen, box, 4, 4);
            }
        }

        // The wrapped line that holds a text position.
        private int LineOf(int textPosition)
        {
            int low = 0;
            int high = _lines.Count - 1;
            int found = 0;
            while (low <= high)
            {
                int middle = (low + high) / 2;
                if (_lines[middle].Start <= textPosition)
                {
                    found = middle;
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }
            return found;
        }

        private int EventAt(Point point)
        {
            if (_lines.Count == 0 || _sheet.Events.Count == 0) return -1;
            int index = Math.Max(0, Math.Min(_lines.Count - 1, (int)((point.Y - Pad + LineGap / 2) / LineStep)));
            Line line = _lines[index];
            int column = Math.Max(0, Math.Min(line.Length, (int)((point.X - Pad) / _charWidth)));
            return _sheet.EventIndexAt(line.Start + column);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int hover = EventAt(e.GetPosition(this));
            Cursor = hover >= 0 ? Cursors.Hand : Cursors.Arrow;
            if (hover == _hover) return;
            _hover = hover;
            InvalidateVisual();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            if (_hover < 0) return;
            _hover = -1;
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            int clicked = EventAt(e.GetPosition(this));
            Action<int> handler = NoteClicked;
            if (clicked >= 0 && handler != null) handler(clicked);
        }

        // Keeps the highlighted note in the upper part of the view, unless the player has just
        // scrolled by hand.
        private void FollowHighlight()
        {
            if (_scroll == null || _highlight < 0 || _lines.Count == 0) return;
            if (DateTime.UtcNow - _userScrolledAt < HandsOff) return;

            double y = LineTop(LineOf(_sheet.Events[_highlight].SourceStart));
            double top = _scroll.VerticalOffset;
            double view = _scroll.ViewportHeight;
            if (y >= top + view * 0.12 && y <= top + view * 0.6) return;

            _glideTo = Math.Max(0, Math.Min(_scroll.ScrollableHeight, y - view * 0.3));
            if (Ui.Animations) _glide.Start();
            else _scroll.ScrollToVerticalOffset(_glideTo);
        }

        private void OnGlide(object sender, EventArgs e)
        {
            double offset = _scroll.VerticalOffset;
            double step = (_glideTo - offset) * 0.22;
            if (Math.Abs(step) < 0.5)
            {
                _scroll.ScrollToVerticalOffset(_glideTo);
                _glide.Stop();
            }
            else
            {
                _scroll.ScrollToVerticalOffset(offset + step);
            }
        }
    }
}
