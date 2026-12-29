using System;
using System.Windows;
using System.Windows.Media;

namespace MoveBreak
{
    /// <summary>Circular countdown ring.</summary>
    public sealed class ProgressRing : FrameworkElement
    {
        public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
            nameof(Progress), typeof(double), typeof(ProgressRing),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
            nameof(Accent), typeof(Color), typeof(ProgressRing),
            new FrameworkPropertyMetadata(Colors.White, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
            nameof(Thickness), typeof(double), typeof(ProgressRing),
            new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public double Progress { get => (double)GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }
        public Color Accent { get => (Color)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
        public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }

        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size <= 0) return;

            var center = new Point(ActualWidth / 2, ActualHeight / 2);
            double r = size / 2 - Thickness / 2 - 1;

            var track = new Pen(new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)), Thickness);
            dc.DrawEllipse(null, track, center, r, r);

            double p = Math.Clamp(Progress, 0, 1);
            if (p <= 0.0005) return;

            var c = Accent;
            var brush = new LinearGradientBrush(StickFigure.Mix(c, Colors.White, 0.45), c, 90);
            var pen = new Pen(brush, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

            if (p >= 0.9995)
            {
                dc.DrawEllipse(null, pen, center, r, r);
                return;
            }

            double a = p * 2 * Math.PI;
            var start = new Point(center.X, center.Y - r);
            var end = new Point(center.X + r * Math.Sin(a), center.Y - r * Math.Cos(a));
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(start, false, false);
                g.ArcTo(end, new Size(r, r), 0, p > 0.5, SweepDirection.Clockwise, true, true);
            }
            geo.Freeze();
            dc.DrawGeometry(null, pen, geo);
        }
    }
}
