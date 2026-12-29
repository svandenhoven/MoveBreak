using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace MoveBreak
{
    /// <summary>
    /// A friendly animated figure that plays an <see cref="Exercise"/>'s key-frames in a loop.
    /// Drawn in a 240 x 300 design space and scaled to fit.
    /// </summary>
    public sealed class StickFigure : FrameworkElement
    {
        private const double DesignW = 240, DesignH = 300;
        private const double UpperArm = 40, Forearm = 36, Thigh = 52, Shin = 50;
        private const double TorsoLen = 72, HeadR = 19, ShoulderHalf = 17, HipHalf = 10;
        private const double FloorY = 278, BaseHipY = FloorY - 100, CenterX = 120;

        public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
            nameof(Accent), typeof(Color), typeof(StickFigure),
            new FrameworkPropertyMetadata(Color.FromRgb(0x5E, 0xEA, 0xD4), FrameworkPropertyMetadataOptions.AffectsRender));

        private readonly Stopwatch _clock = new();
        private Exercise? _current;
        private bool _hooked, _paused;

        private Color _cachedFor;
        private Pen? _bodyPen, _glowPen, _facePen;
        private Brush? _headBrush, _headGlow, _faceBrush, _shadowBrush;

        public StickFigure()
        {
            Loaded += (_, _) => Hook();
            Unloaded += (_, _) => Unhook();
        }

        public Color Accent
        {
            get => (Color)GetValue(AccentProperty);
            set => SetValue(AccentProperty, value);
        }

        public Exercise? Current
        {
            get => _current;
            set
            {
                _current = value;
                _clock.Restart();
                if (_paused) _clock.Stop();
                InvalidateVisual();
            }
        }

        public bool IsPaused
        {
            get => _paused;
            set
            {
                _paused = value;
                if (value) _clock.Stop(); else _clock.Start();
            }
        }

        private void Hook()
        {
            if (_hooked) return;
            CompositionTarget.Rendering += OnFrame;
            _hooked = true;
            if (!_paused) _clock.Start();
        }

        private void Unhook()
        {
            if (!_hooked) return;
            CompositionTarget.Rendering -= OnFrame;
            _hooked = false;
        }

        private void OnFrame(object? sender, EventArgs e)
        {
            if (!_paused) InvalidateVisual();
        }

        private Pose CurrentPose()
        {
            var ex = _current;
            if (ex == null || ex.Frames.Length == 0) return Pose.Stand;
            if (ex.Frames.Length == 1) return ex.Frames[0];

            double t = _clock.Elapsed.TotalSeconds / Math.Max(0.1, ex.CycleSeconds);
            t -= Math.Floor(t);
            int segments = ex.Loop ? ex.Frames.Length : ex.Frames.Length - 1;
            double p = t * segments;
            int i = Math.Min((int)Math.Floor(p), segments - 1);
            double f = p - i;
            if (ex.Smooth) f = f * f * (3 - 2 * f); // smoothstep easing
            return Pose.Lerp(ex.Frames[i], ex.Frames[(i + 1) % ex.Frames.Length], f);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;

            EnsureResources(Accent);
            double s = Math.Min(w / DesignW, h / DesignH);
            dc.PushTransform(new TranslateTransform((w - DesignW * s) / 2, (h - DesignH * s) / 2));
            dc.PushTransform(new ScaleTransform(s, s));

            var p = CurrentPose();

            bool seated = _current?.Type == ExerciseType.Desktop;
            bool profile = _current?.Type == ExerciseType.Training;
            if (profile)
            {
                // Centre the wider, lower side view in the coach area.
                dc.PushTransform(new TranslateTransform(0, -60));
                dc.PushTransform(new ScaleTransform(0.9, 0.9, CenterX, FloorY));
            }

            double lift = Math.Min(p.LFootLift, p.RFootLift);
            dc.DrawEllipse(_shadowBrush, null, new Point(CenterX + p.HipX * 0.4, FloorY + 6),
                           profile ? 115 : Math.Max(30, 64 - lift * 1.2), Math.Max(4, 10 - lift * 0.25));

            var hip = new Point(CenterX + p.HipX, BaseHipY + p.HipDrop + (seated ? 38 : 0));
            double tr = Deg(p.Torso);
            var up = new Vector(Math.Sin(tr), -Math.Cos(tr));
            var right = new Vector(Math.Cos(tr), Math.Sin(tr));
            var neck = hip + up * TorsoLen;
            var shoulderMid = hip + up * (TorsoLen - 8 + p.Shrug);
            var shL = profile ? shoulderMid : shoulderMid - right * ShoulderHalf;
            var shR = profile ? shoulderMid : shoulderMid + right * ShoulderHalf;
            var hipL = new Point(hip.X - HipHalf, hip.Y);
            var hipR = new Point(hip.X + HipHalf, hip.Y);

            var elL = shL + Limb(p.LUpper, UpperArm, profile ? 1 : -1);
            var haL = elL + Limb(p.LLower, Forearm, profile ? 1 : -1);
            var elR = shR + Limb(p.RUpper, UpperArm, 1);
            var haR = elR + Limb(p.RLower, Forearm, 1);

            var body = new StreamGeometry();
            using (var g = body.Open())
            {
                if (profile)
                {
                    var foot = new Point(CenterX - p.LFootX, FloorY);
                    if (p.StraightLegs)
                        Poly(g, hip, foot);
                    else
                    {
                        SolveLeg(hip, foot, -1, out var knee, out _);
                        Poly(g, hip, knee, foot, foot + new Vector(-9, 0));
                    }
                }
                else
                {
                    if (seated)
                    {
                        dc.DrawRoundedRectangle(null, _glowPen, new Rect(80, 158, 80, 67), 10, 10);
                        dc.DrawLine(_glowPen, new Point(120, 226), new Point(120, FloorY));
                        dc.DrawLine(_glowPen, new Point(94, FloorY), new Point(146, FloorY));
                        DrawSeatedLeg(g, hipL, -1, p.LFootLift);
                        DrawSeatedLeg(g, hipR, 1, p.RFootLift);
                    }
                    else
                    {
                        SolveLeg(hipL, new Point(CenterX - p.LFootX, FloorY - p.LFootLift), -1, out var knL, out var ftL);
                        SolveLeg(hipR, new Point(CenterX + p.RFootX, FloorY - p.RFootLift), 1, out var knR, out var ftR);
                        Poly(g, hipL, knL, ftL, ftL + new Vector(-9, 0));
                        Poly(g, hipR, knR, ftR, ftR + new Vector(9, 0));
                    }
                    Poly(g, hipL, hipR);
                    Poly(g, shL, shR);
                    Poly(g, shR, elR, haR);
                }
                Poly(g, hip, neck);
                Poly(g, shL, elL, haL);
            }
            body.Freeze();

            double hr = Deg(p.Torso + p.Head);
            var headC = neck + new Vector(Math.Sin(hr), -Math.Cos(hr)) * (HeadR + 5);

            // Soft glow pass, then the body
            dc.DrawGeometry(null, _glowPen, body);
            dc.DrawEllipse(_headGlow, null, headC, HeadR + 7, HeadR + 7);
            dc.DrawGeometry(null, _bodyPen, body);
            dc.DrawEllipse(_headBrush, null, headC, HeadR, HeadR);

            // Hands
            dc.DrawEllipse(_headBrush, null, haL, 6.5, 6.5);
            if (!profile) dc.DrawEllipse(_headBrush, null, haR, 6.5, 6.5);

            // Face (rotates with the head)
            dc.PushTransform(new RotateTransform(p.Torso + p.Head, headC.X, headC.Y));
            dc.DrawEllipse(_faceBrush, null, new Point(headC.X - 6.5, headC.Y - 3), 2.4, 2.6);
            dc.DrawEllipse(_faceBrush, null, new Point(headC.X + 6.5, headC.Y - 3), 2.4, 2.6);
            var smile = new StreamGeometry();
            using (var g = smile.Open())
            {
                g.BeginFigure(new Point(headC.X - 6, headC.Y + 5), false, false);
                g.ArcTo(new Point(headC.X + 6, headC.Y + 5), new Size(8, 7), 0, false,
                        SweepDirection.Counterclockwise, true, true);
            }
            smile.Freeze();
            dc.DrawGeometry(null, _facePen, smile);
            dc.Pop();

            if (profile)
            {
                dc.Pop();
                dc.Pop();
            }
            dc.Pop();
            dc.Pop();
        }

        private static void DrawSeatedLeg(StreamGeometryContext g, Point hip, int side, double lift)
        {
            double x = hip.X + side * 16;
            var knee = new Point(x, hip.Y + 8 - lift);
            var heel = new Point(x, FloorY - lift);
            var toe = new Point(x + side * 12, FloorY - Math.Max(0, lift - 9));
            Poly(g, hip, knee, heel, toe);
        }

        private void EnsureResources(Color accent)
        {
            if (_bodyPen != null && accent == _cachedFor) return;
            _cachedFor = accent;

            var bodyBrush = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = new Point(0, 60),
                EndPoint = new Point(0, FloorY),
            };
            bodyBrush.GradientStops.Add(new GradientStop(Colors.White, 0));
            bodyBrush.GradientStops.Add(new GradientStop(Mix(Colors.White, accent, 0.55), 0.45));
            bodyBrush.GradientStops.Add(new GradientStop(accent, 1));
            bodyBrush.Freeze();

            _bodyPen = RoundPen(bodyBrush, 12);
            _glowPen = RoundPen(Frozen(Color.FromArgb(60, accent.R, accent.G, accent.B)), 26);
            _headBrush = Frozen(Mix(Colors.White, accent, 0.12));
            _headGlow = Frozen(Color.FromArgb(55, accent.R, accent.G, accent.B));
            _faceBrush = Frozen(Color.FromRgb(0x1E, 0x1B, 0x4B));
            _facePen = RoundPen(_faceBrush, 2.4);

            var shadow = new RadialGradientBrush(Color.FromArgb(110, 0, 0, 0), Color.FromArgb(0, 0, 0, 0));
            shadow.Freeze();
            _shadowBrush = shadow;
        }

        private static void SolveLeg(Point hip, Point foot, int side, out Point knee, out Point footOut)
        {
            var d = foot - hip;
            double len = d.Length;
            double max = Thigh + Shin - 0.5;
            if (len > max)
            {
                d *= max / len;
                len = max;
            }
            len = Math.Max(len, 1);
            footOut = hip + d;

            double cos = (Thigh * Thigh + len * len - Shin * Shin) / (2 * Thigh * len);
            double ang = Math.Acos(Math.Clamp(cos, -1, 1));
            var dir = d / len;
            var k1 = hip + Rotate(dir, ang) * Thigh;
            var k2 = hip + Rotate(dir, -ang) * Thigh;
            // Knees track outward (front view)
            knee = side > 0 ? (k1.X >= k2.X ? k1 : k2) : (k1.X <= k2.X ? k1 : k2);
        }

        private static Vector Rotate(Vector v, double a) =>
            new(v.X * Math.Cos(a) - v.Y * Math.Sin(a), v.X * Math.Sin(a) + v.Y * Math.Cos(a));

        private static Vector Limb(double angleDeg, double length, int side)
        {
            double r = Deg(angleDeg);
            return new Vector(side * Math.Sin(r) * length, Math.Cos(r) * length);
        }

        private static void Poly(StreamGeometryContext g, params Point[] pts)
        {
            g.BeginFigure(pts[0], false, false);
            for (int i = 1; i < pts.Length; i++) g.LineTo(pts[i], true, true);
        }

        private static double Deg(double d) => d * Math.PI / 180.0;

        private static Pen RoundPen(Brush brush, double thickness)
        {
            var pen = new Pen(brush, thickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round,
            };
            pen.Freeze();
            return pen;
        }

        private static SolidColorBrush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        internal static Color Mix(Color a, Color b, double t) => Color.FromRgb(
            (byte)(a.R + (b.R - a.R) * t),
            (byte)(a.G + (b.G - a.G) * t),
            (byte)(a.B + (b.B - a.B) * t));
    }
}
