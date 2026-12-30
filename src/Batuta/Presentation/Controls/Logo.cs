using System;
using System.Windows;
using System.Windows.Media;

namespace Batuta.Presentation.Controls
{
    // The app's mark: a gold tile cut like three piano keys. tools/make-icon.ps1 draws the same
    // shape for the .ico, so keep the proportions in step.
    public sealed class Logo : FrameworkElement
    {
        public static readonly DependencyProperty TileProperty = BrushProperty("Tile");
        public static readonly DependencyProperty KeysProperty = BrushProperty("Keys");
        public static readonly DependencyProperty LinesProperty = BrushProperty("Lines");

        public Logo()
        {
            SetResourceReference(TileProperty, "Accent");
            SetResourceReference(KeysProperty, "OnAccent");
            SetResourceReference(LinesProperty, "AccentDeep");
        }

        private static DependencyProperty BrushProperty(string name)
        {
            return DependencyProperty.Register(name, typeof(Brush), typeof(Logo),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        }

        protected override void OnRender(DrawingContext drawing)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size <= 0) return;

            var tile = new Rect(0, 0, size, size);
            double corner = size * 0.24;
            double keyWidth = Math.Max(2, Math.Round(size * 0.2));
            double keyHeight = Math.Round(size * 0.58);
            double keyCorner = size * 0.05;
            double line = Math.Max(1, Math.Round(size * 0.045));

            drawing.DrawRoundedRectangle((Brush)GetValue(TileProperty), null, tile, corner, corner);
            drawing.PushClip(new RectangleGeometry(tile, corner, corner));
            double first = Math.Round(size / 3 - keyWidth / 2);
            foreach (double left in new[] { first, size - first - keyWidth })
            {
                drawing.DrawRectangle((Brush)GetValue(LinesProperty), null,
                    new Rect(Math.Floor(left + (keyWidth - line) / 2), keyHeight, line, size - keyHeight));
                drawing.DrawRoundedRectangle((Brush)GetValue(KeysProperty), null,
                    new Rect(left, -keyCorner, keyWidth, keyHeight + keyCorner), keyCorner, keyCorner);
            }
            drawing.Pop();
        }
    }
}
