using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Burmidoro.Core;

namespace Burmidoro.UI
{
    public static class Palette
    {
        public static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
        public static SolidColorBrush B(string hex) { var b = new SolidColorBrush(C(hex)); b.Freeze(); return b; }
        public static SolidColorBrush B(Color c, byte a) { var b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B)); b.Freeze(); return b; }

        public static readonly Color Gold = C("#C9A24A"), GoldBright = C("#EBCB7A"), GoldDim = C("#8A6B38");
        public static readonly Color Ivory = C("#EDE3CF"), Muted = C("#968874"), Line = C("#3B2D24");
        public static readonly Color Bg0 = C("#0B0809"), Bg1 = C("#151011"), Bg2 = C("#201818");

        public static (Color A, Color B, Color Hi) PhaseColors(Phase p) => p switch
        {
            Phase.Work => (C("#B0172F"), C("#701024"), C("#FF6075")),
            Phase.ShortBreak => (C("#2E58B8"), C("#1C3880"), C("#86AAFF")),
            _ => (C("#6E3FAE"), C("#47287C"), C("#B892FF")),
        };

        public static Color PhaseAccent(Phase p) => p switch
        {
            Phase.Work => C("#DC2F4B"),
            Phase.ShortBreak => C("#5C86E6"),
            _ => C("#9B6FD6"),
        };
    }

    /// <summary>Reloj de animación compartido (~30 cuadros por segundo) que se apaga cuando no hace falta.</summary>
    public static class AnimClock
    {
        static bool _hooked;
        static TimeSpan _last;
        static readonly System.Diagnostics.Stopwatch Watch = System.Diagnostics.Stopwatch.StartNew();
        static readonly List<Action<double, double>> Subs = new List<Action<double, double>>();
        public static bool Enabled = true;

        public static double Time => Watch.Elapsed.TotalSeconds;

        public static void Subscribe(Action<double, double> a) { Subs.Add(a); Update(); }
        public static void Unsubscribe(Action<double, double> a) { Subs.Remove(a); Update(); }

        public static void Update()
        {
            bool want = Enabled && Subs.Count > 0;
            if (want && !_hooked) { System.Windows.Media.CompositionTarget.Rendering += OnRendering; _hooked = true; _last = Watch.Elapsed; }
            else if (!want && _hooked) { System.Windows.Media.CompositionTarget.Rendering -= OnRendering; _hooked = false; }
        }

        static void OnRendering(object sender, EventArgs e)
        {
            var now = Watch.Elapsed;
            var dt = (now - _last).TotalSeconds;
            if (dt < 1.0 / 32) return;
            _last = now;
            dt = Math.Min(dt, 0.1);
            foreach (var s in Subs.ToArray()) s(now.TotalSeconds, dt);
        }
    }

    /// <summary>El temporizador: un rosetón de catedral cuyos pétalos de vitral se encienden con el tiempo.</summary>
    public class RoseWindow : FrameworkElement
    {
        public int PetalCount { get; set; } = 12;
        public double Progress { get; private set; }
        public Phase Phase { get; private set; } = Phase.Work;
        public RunState State { get; private set; } = RunState.Idle;
        public double Pulse { get; set; }
        public bool Simplified { get; set; }

        Size _builtFor;
        readonly List<Geometry> _petals = new List<Geometry>();
        readonly List<Point> _oculi = new List<Point>();
        readonly List<Point> _trefoils = new List<Point>();
        double _R, _r0;
        Point _c;
        Phase _brushPhase = (Phase)(-1);
        Brush _litA, _litB, _unlit, _glow, _ocLit, _ocUnlit;
        static readonly Pen Tracery = MakePen("#A3824A", 1.3);
        static readonly Pen TraceryThin = MakePen("#7A5E32", 0.9);
        static readonly Pen GoldPen = MakePen("#C9A24A", 2.0);
        static readonly Pen GoldThin = MakePen("#B08D4E", 1.0);

        static Pen MakePen(string hex, double t) { var p = new Pen(Palette.B(hex), t) { LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }

        public void Set(double progress, Phase phase, RunState state)
        {
            if (Math.Abs(progress - Progress) < 0.0005 && phase == Phase && state == State) return;
            Progress = progress; Phase = phase; State = state;
            InvalidateVisual();
        }

        static Point Polar(Point c, double r, double angDeg)
        {
            var a = angDeg * Math.PI / 180;
            return new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a));
        }

        void Build(Size size)
        {
            _builtFor = size;
            _petals.Clear(); _oculi.Clear(); _trefoils.Clear();
            var s = Math.Min(size.Width, size.Height);
            _c = new Point(size.Width / 2, size.Height / 2);
            _R = s / 2 - 3;
            _r0 = _R * 0.47;
            double r1 = _R * 0.885, rs = _R * 0.69;
            double step = 360.0 / PetalCount, a0 = step * 0.30, a1 = step * 0.36;
            for (int i = 0; i < PetalCount; i++)
            {
                double th = i * step;
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    var bl = Polar(_c, _r0 + 3, th - a0);
                    ctx.BeginFigure(bl, true, true);
                    ctx.LineTo(Polar(_c, rs, th - a1), true, true);
                    ctx.BezierTo(Polar(_c, rs + (r1 - rs) * 0.55, th - a1 * 0.98), Polar(_c, r1 - (r1 - rs) * 0.10, th - a1 * 0.40), Polar(_c, r1, th), true, true);
                    ctx.BezierTo(Polar(_c, r1 - (r1 - rs) * 0.10, th + a1 * 0.40), Polar(_c, rs + (r1 - rs) * 0.55, th + a1 * 0.98), Polar(_c, rs, th + a1), true, true);
                    ctx.LineTo(Polar(_c, _r0 + 3, th + a0), true, true);
                    ctx.ArcTo(bl, new Size(_r0 + 3, _r0 + 3), 0, false, SweepDirection.Counterclockwise, true, true);
                }
                g.Freeze();
                _petals.Add(g);
                _oculi.Add(Polar(_c, _R * 0.83, th + step / 2));
                _trefoils.Add(Polar(_c, rs + (r1 - rs) * 0.28, th));
            }
        }

        void BuildBrushes()
        {
            _brushPhase = Phase;
            var (a, b, hi) = Palette.PhaseColors(Phase);
            RadialGradientBrush Rad(Color c0, Color c1, Color c2)
            {
                var r = new RadialGradientBrush { GradientOrigin = new Point(0.5, 0.3), Center = new Point(0.5, 0.45), RadiusX = 0.75, RadiusY = 0.75 };
                r.GradientStops.Add(new GradientStop(c0, 0)); r.GradientStops.Add(new GradientStop(c1, 0.45)); r.GradientStops.Add(new GradientStop(c2, 1));
                r.Freeze(); return r;
            }
            _litA = Rad(hi, a, b);
            _litB = Rad(Color.FromArgb(255, (byte)((hi.R + a.R) / 2), (byte)((hi.G + a.G) / 2), (byte)((hi.B + a.B) / 2)), b, Color.FromArgb(255, (byte)(b.R * 0.6), (byte)(b.G * 0.6), (byte)(b.B * 0.6)));
            _unlit = Rad(Color.FromArgb(70, a.R, a.G, a.B), Color.FromArgb(255, 0x1C, 0x13, 0x15), Color.FromArgb(255, 0x12, 0x0C, 0x0E));
            var glow = new RadialGradientBrush();
            glow.GradientStops.Add(new GradientStop(Color.FromArgb(120, a.R, a.G, a.B), 0.55));
            glow.GradientStops.Add(new GradientStop(Color.FromArgb(40, a.R, a.G, a.B), 0.78));
            glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, a.R, a.G, a.B), 1));
            glow.Freeze(); _glow = glow;
            _ocLit = Rad(Palette.C("#FFE7A6"), Palette.C("#D9A441"), Palette.C("#7A5520"));
            _ocUnlit = Palette.B("#1A1314");
        }

        protected override void OnRender(DrawingContext dc)
        {
            var size = RenderSize;
            if (size.Width < 10) return;
            if (size != _builtFor) Build(size);
            if (_brushPhase != Phase) BuildBrushes();

            bool idle = State == RunState.Idle;
            double glowOp = idle ? 0.35 : (State == RunState.Paused ? 0.3 : 0.55 + 0.35 * Pulse);
            dc.PushOpacity(glowOp);
            dc.DrawEllipse(_glow, null, _c, _R * 1.22, _R * 1.22);
            dc.Pop();

            // fondo del rosetón
            dc.DrawEllipse(Palette.B("#100B0C"), null, _c, _R, _R);

            double lit = idle ? 0 : Progress * PetalCount;
            int full = (int)Math.Floor(lit);
            double frac = lit - full;

            for (int i = 0; i < _petals.Count; i++)
            {
                var g = _petals[i];
                dc.DrawGeometry(_unlit, null, g);
                double amount = i < full ? 1 : (i == full ? frac : 0);
                if (amount > 0.001)
                {
                    dc.PushOpacity(Math.Min(1, 0.12 + amount * 0.88));
                    dc.DrawGeometry(i % 2 == 0 ? _litA : _litB, null, g);
                    dc.Pop();
                }
                dc.DrawGeometry(null, Tracery, g);
                if (!Simplified)
                {
                    var tp = _trefoils[i];
                    dc.DrawEllipse(amount >= 1 ? _ocLit : _ocUnlit, TraceryThin, tp, _R * 0.032, _R * 0.032);
                }
            }

            // óculos entre pétalos: se encienden de oro cuando sus dos vecinos están completos
            for (int i = 0; i < _oculi.Count; i++)
            {
                bool on = !idle && (i + 1) < lit + 0.0001;
                dc.DrawEllipse(on ? _ocLit : _ocUnlit, TraceryThin, _oculi[i], _R * 0.058, _R * 0.058);
            }

            // anillo exterior y banda de progreso
            double band = _R * 0.955;
            dc.DrawEllipse(null, new Pen(Palette.B("#1E1617"), _R * 0.05), _c, band, band);
            if (!idle && Progress > 0.0005)
            {
                var (_, _, hi) = Palette.PhaseColors(Phase);
                var pen = new Pen(new SolidColorBrush(Palette.GoldBright), _R * 0.03) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                dc.DrawGeometry(null, pen, Arc(_c, band, 0, Math.Min(359.99, Progress * 360)));
            }
            dc.DrawEllipse(null, GoldPen, _c, _R, _R);
            dc.DrawEllipse(null, GoldThin, _c, _R * 0.91, _R * 0.91);

            // medallón central (detrás del número)
            var med = new RadialGradientBrush(Palette.C("#1C1416"), Palette.C("#0C0809"));
            dc.DrawEllipse(med, GoldPen, _c, _r0, _r0);
            dc.DrawEllipse(null, TraceryThin, _c, _r0 - 5, _r0 - 5);
        }

        static Geometry Arc(Point c, double r, double fromDeg, double toDeg)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(Polar(c, r, fromDeg), false, false);
                ctx.ArcTo(Polar(c, r, toDeg), new Size(r, r), 0, toDeg - fromDeg > 180, SweepDirection.Clockwise, true, true);
            }
            g.Freeze();
            return g;
        }
    }

    /// <summary>Vela con llama que titila.</summary>
    public class Candle : FrameworkElement
    {
        readonly double _seed;
        double _flick = 1, _sway;
        public Candle() { _seed = new Random().NextDouble() * 100; Width = 40; Height = 150; IsHitTestVisible = false; }

        public void Animate(double t)
        {
            double n = Math.Sin(t * 7.3 + _seed) * 0.5 + Math.Sin(t * 13.1 + _seed * 2) * 0.3 + Math.Sin(t * 2.1 + _seed * 3) * 0.6;
            _flick = 1 + n * 0.06;
            _sway = Math.Sin(t * 1.7 + _seed) * 1.2 + Math.Sin(t * 5.3 + _seed) * 0.5;
            InvalidateVisual();
        }

        static readonly Brush Wax = MakeWax();
        static Brush MakeWax()
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            b.GradientStops.Add(new GradientStop(Palette.C("#9C8F78"), 0));
            b.GradientStops.Add(new GradientStop(Palette.C("#F2E9D6"), 0.38));
            b.GradientStops.Add(new GradientStop(Palette.C("#D8CBB0"), 0.65));
            b.GradientStops.Add(new GradientStop(Palette.C("#7E725E"), 1));
            b.Freeze(); return b;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight, cx = w / 2;
            double bodyTop = 58, bodyW = 14;

            // halo de luz
            var halo = new RadialGradientBrush();
            halo.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(70 * _flick), 255, 190, 100), 0));
            halo.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 160, 60), 1));
            dc.DrawEllipse(halo, null, new Point(cx, 40), 46 * _flick, 52 * _flick);

            // cuerpo de cera
            dc.DrawRectangle(Wax, null, new Rect(cx - bodyW / 2, bodyTop, bodyW, h - bodyTop - 14));
            dc.DrawEllipse(Palette.B("#F6EEDC"), null, new Point(cx, bodyTop), bodyW / 2, 2.2);
            // chorreadura
            var drip = new StreamGeometry();
            using (var c = drip.Open())
            {
                c.BeginFigure(new Point(cx + 1, bodyTop), true, true);
                c.BezierTo(new Point(cx + 3, bodyTop + 8), new Point(cx + 5.5, bodyTop + 10), new Point(cx + 5, bodyTop + 17), true, true);
                c.BezierTo(new Point(cx + 4, bodyTop + 20), new Point(cx + 2.5, bodyTop + 14), new Point(cx + 2, bodyTop + 6), true, true);
            }
            dc.DrawGeometry(Palette.B("#FBF4E6"), null, drip);

            // candelero dorado
            var holder = new StreamGeometry();
            using (var c = holder.Open())
            {
                double y = h - 14;
                c.BeginFigure(new Point(cx - 11, y), true, true);
                c.LineTo(new Point(cx + 11, y), true, true);
                c.LineTo(new Point(cx + 6, y + 5), true, true);
                c.LineTo(new Point(cx + 4, y + 10), true, true);
                c.LineTo(new Point(cx + 12, y + 14), true, true);
                c.LineTo(new Point(cx - 12, y + 14), true, true);
                c.LineTo(new Point(cx - 4, y + 10), true, true);
                c.LineTo(new Point(cx - 6, y + 5), true, true);
            }
            var gold = new LinearGradientBrush(Palette.C("#F3DC9C"), Palette.C("#6E5229"), 90);
            dc.DrawGeometry(gold, null, holder);

            // pabilo
            dc.DrawLine(new Pen(Palette.B("#2A1D14"), 1.4), new Point(cx, bodyTop - 1), new Point(cx + _sway * 0.15, bodyTop - 7));

            // llama
            double fh = 26 * _flick, fw = 6.5 * (2 - _flick);
            double baseY = bodyTop - 5, tipX = cx + _sway, tipY = baseY - fh;
            var flame = new StreamGeometry();
            using (var c = flame.Open())
            {
                c.BeginFigure(new Point(tipX, tipY), true, true);
                c.BezierTo(new Point(cx + fw * 0.6 + _sway * 0.4, baseY - fh * 0.55), new Point(cx + fw, baseY - 2), new Point(cx, baseY + 1.5), true, true);
                c.BezierTo(new Point(cx - fw, baseY - 2), new Point(cx - fw * 0.6 + _sway * 0.4, baseY - fh * 0.55), new Point(tipX, tipY), true, true);
            }
            var fb = new RadialGradientBrush { GradientOrigin = new Point(0.5, 0.78), Center = new Point(0.5, 0.7), RadiusX = 0.6, RadiusY = 0.75 };
            fb.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 255, 240), 0));
            fb.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 228, 150), 0.3));
            fb.GradientStops.Add(new GradientStop(Color.FromArgb(230, 255, 160, 60), 0.65));
            fb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 220, 90, 20), 1));
            dc.DrawGeometry(fb, null, flame);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(90, 90, 120, 255)), null, new Point(cx, baseY - 1), 2.2, 3);
        }
    }

    /// <summary>Humo de incienso: partículas suaves que suben y se mecen.</summary>
    public class IncenseSmoke : FrameworkElement
    {
        class P { public double X, Y, Vx, Vy, Age, Life, Size, Phase, Freq, Amp, Op; }
        readonly List<P> _ps = new List<P>();
        readonly Random _rng = new Random();
        double _spawn;
        static readonly RadialGradientBrush Puff = MakePuff();
        public double Intensity { get; set; } = 1.0;
        public List<Point> Sources { get; } = new List<Point>();

        public IncenseSmoke() { IsHitTestVisible = false; }

        static RadialGradientBrush MakePuff()
        {
            var b = new RadialGradientBrush();
            b.GradientStops.Add(new GradientStop(Color.FromArgb(255, 214, 202, 184), 0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(120, 190, 176, 156), 0.45));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 160, 146, 128), 1));
            b.Freeze(); return b;
        }

        public void Step(double t, double dt)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 10) return;
            _spawn += dt * 3.2 * Intensity;
            while (_spawn >= 1 && _ps.Count < 60)
            {
                _spawn -= 1;
                Point src = Sources.Count > 0 ? Sources[_rng.Next(Sources.Count)] : new Point(w * (0.15 + _rng.NextDouble() * 0.7), h + 20);
                _ps.Add(new P
                {
                    X = src.X + (_rng.NextDouble() - 0.5) * 30, Y = src.Y,
                    Vx = (_rng.NextDouble() - 0.5) * 4, Vy = -(14 + _rng.NextDouble() * 12),
                    Life = 10 + _rng.NextDouble() * 7, Size = 14 + _rng.NextDouble() * 12,
                    Phase = _rng.NextDouble() * 6.28, Freq = 0.25 + _rng.NextDouble() * 0.35, Amp = 10 + _rng.NextDouble() * 18,
                    Op = 0.05 + _rng.NextDouble() * 0.06
                });
            }
            if (_spawn > 1) _spawn = 1;
            for (int i = _ps.Count - 1; i >= 0; i--)
            {
                var p = _ps[i];
                p.Age += dt;
                if (p.Age > p.Life) { _ps.RemoveAt(i); continue; }
                p.X += p.Vx * dt; p.Y += p.Vy * dt;
                p.Vy *= 1 - 0.02 * dt;
            }
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            foreach (var p in _ps)
            {
                double k = p.Age / p.Life;
                double op = p.Op * Intensity * (k < 0.15 ? k / 0.15 : 1) * (1 - Math.Pow(k, 1.6));
                if (op <= 0.002) continue;
                double x = p.X + Math.Sin(p.Age * p.Freq * 6.28 + p.Phase) * p.Amp * k;
                double s = p.Size * (1 + k * 3.2);
                dc.PushOpacity(op);
                dc.DrawEllipse(Puff, null, new Point(x, p.Y), s, s * 1.25);
                dc.Pop();
            }
        }
    }

    /// <summary>Geometrías de íconos (en una caja de 24×24).</summary>
    public static class Icons
    {
        public const string Play = "M 8,5 L 19,12 L 8,19 Z";
        public const string Pause = "M 7,5 H 10.5 V 19 H 7 Z M 13.5,5 H 17 V 19 H 13.5 Z";
        public const string Skip = "M 5,6 L 13,12 L 5,18 Z M 13,6 L 21,12 L 13,18 Z M 21,5.5 H 22.5 V 18.5 H 21 Z";
        public const string Reset = "M 12,4 A 8,8 0 1 1 4.6,9 L 2.5,7.8 L 3.5,13.5 L 9,11.5 L 6.9,10.3 A 5.6,5.6 0 1 0 12,6.4 Z";
        public const string Tasks = "M 4,5 H 6 V 7 H 4 Z M 9,5.3 H 20 V 6.7 H 9 Z M 4,11 H 6 V 13 H 4 Z M 9,11.3 H 20 V 12.7 H 9 Z M 4,17 H 6 V 19 H 4 Z M 9,17.3 H 20 V 18.7 H 9 Z";
        public const string Book = "M 12,6 C 9.5,4.2 6,4 3,4.6 V 19 C 6,18.4 9.5,18.6 12,20.4 C 14.5,18.6 18,18.4 21,19 V 4.6 C 18,4 14.5,4.2 12,6 Z M 12,7.6 V 18.4 M 12,7.6 Z";
        public const string BookSpine = "M 11.4,7.4 H 12.6 V 18.6 H 11.4 Z";
        public const string Bell = "M 12,2.5 C 12.8,2.5 13.3,3 13.3,3.7 C 16.4,4.4 18,7 18,10.5 V 15 L 20,17.5 V 18.5 H 4 V 17.5 L 6,15 V 10.5 C 6,7 7.6,4.4 10.7,3.7 C 10.7,3 11.2,2.5 12,2.5 Z M 10,19.5 H 14 A 2,2 0 0 1 10,19.5 Z";
        public const string Gear = "M 12,8.5 A 3.5,3.5 0 1 0 12,15.5 A 3.5,3.5 0 1 0 12,8.5 Z M 10.6,2.5 H 13.4 L 13.9,5.2 L 15.9,6.1 L 18.2,4.6 L 20.2,6.6 L 18.7,8.9 L 19.6,10.9 L 22.3,11.4 V 14.2 L 19.6,14.7 L 18.7,16.7 L 20.2,19 L 18.2,21 L 15.9,19.5 L 13.9,20.4 L 13.4,23.1 H 10.6 L 10.1,20.4 L 8.1,19.5 L 5.8,21 L 3.8,19 L 5.3,16.7 L 4.4,14.7 L 1.7,14.2 V 11.4 L 4.4,10.9 L 5.3,8.9 L 3.8,6.6 L 5.8,4.6 L 8.1,6.1 L 10.1,5.2 Z";
        public const string Mini = "M 3,4 H 21 V 20 H 3 Z M 12,11 H 19 V 18 H 12 Z";
        public const string Close = "M 6,6 L 18,18 M 18,6 L 6,18";
        public const string Minimize = "M 5,12 H 19";
        public const string Expand = "M 4,4 H 10 M 4,4 V 10 M 20,20 H 14 M 20,20 V 14 M 4,4 L 10,10 M 20,20 L 14,14";
        public const string Mute = "M 3,9 H 7 L 12,4.5 V 19.5 L 7,15 H 3 Z M 15,9 L 21,15 M 21,9 L 15,15";
        public const string Speaker = "M 3,9 H 7 L 12,4.5 V 19.5 L 7,15 H 3 Z M 15.5,8.5 C 17,10 17,14 15.5,15.5 M 18,6 C 21,9 21,15 18,18";
        public const string Cross = "M 11,2 H 13 V 7 H 18 V 9 H 13 V 22 H 11 V 9 H 6 V 7 H 11 Z";
        public const string Trash = "M 5,7 H 19 M 9,7 V 4.5 H 15 V 7 M 7,7 L 8,20 H 16 L 17,7";
        public const string Check = "M 5,12.5 L 10,17.5 L 19.5,7";
        public const string Plus = "M 12,5 V 19 M 5,12 H 19";
        public const string Back = "M 15,5 L 8,12 L 15,19";
        public const string Left = "M 14,6 L 8,12 L 14,18";
        public const string Right = "M 10,6 L 16,12 L 10,18";
    }
}
