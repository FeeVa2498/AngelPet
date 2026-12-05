using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace AngelPet.Visual;

/// <summary>Hiệu ứng hạt đơn giản: tim, Zzz, lấp lánh, pháo giấy, chữ "Gâu!"...</summary>
public sealed class Fx
{
    sealed class Particle
    {
        public FrameworkElement El = null!;
        public double X, Y, Vx, Vy, Life, Age, Gravity, Spin, Angle, Scale0 = 1, Grow;
        public RotateTransform Rot = new();
        public ScaleTransform Sc = new();
    }

    public readonly Canvas Layer = new() { IsHitTestVisible = false };
    readonly List<Particle> _ps = new();
    static readonly Random R = new();

    static readonly FontFamily Sym = new("Segoe UI Symbol");
    static readonly FontFamily Ui = new("Segoe UI");
    static readonly Brush Pink = Art.B(0xFF, 0x6B, 0x8E);
    static readonly Brush Gold = Art.B(0xFF, 0xD3, 0x3F);
    static readonly Brush Ink = Art.B(0x3A, 0x30, 0x48);
    static readonly Brush Sky = Art.B(0x7C, 0x9C, 0xD8);
    static readonly Brush DirtBrush = Art.B(0x8B, 0x63, 0x3F);
    static readonly Brush Fur = Art.B(0xF0, 0xC9, 0x96);
    static readonly Color[] Confetti =
    {
        Color.FromRgb(0xFF, 0x5E, 0x78), Color.FromRgb(0xFF, 0xD3, 0x3F), Color.FromRgb(0x5B, 0xC0, 0xEB),
        Color.FromRgb(0x9B, 0xE5, 0x64), Color.FromRgb(0xC3, 0x8B, 0xFF), Color.FromRgb(0xFF, 0x9F, 0x43),
    };

    static TextBlock Text(string s, Brush b, double size, FontFamily f, bool bold = true)
    {
        return new TextBlock
        {
            Text = s, Foreground = b, FontSize = size, FontFamily = f,
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            Effect = new DropShadowEffect { Color = Colors.White, BlurRadius = 4, ShadowDepth = 0, Opacity = 0.95 },
        };
    }

    void Add(FrameworkElement el, double x, double y, double vx, double vy, double life,
             double gravity = 0, double spin = 0, double grow = 0)
    {
        var p = new Particle { El = el, X = x, Y = y, Vx = vx, Vy = vy, Life = life, Gravity = gravity, Spin = spin, Grow = grow };
        var g = new TransformGroup();
        g.Children.Add(p.Sc); g.Children.Add(p.Rot);
        el.RenderTransform = g;
        el.RenderTransformOrigin = new Point(0.5, 0.5);
        Layer.Children.Add(el);
        _ps.Add(p);
        Place(p);
    }

    static void Place(Particle p)
    {
        Canvas.SetLeft(p.El, p.X);
        Canvas.SetTop(p.El, p.Y);
    }

    public void Update(double dt)
    {
        for (int i = _ps.Count - 1; i >= 0; i--)
        {
            var p = _ps[i];
            p.Age += dt;
            if (p.Age >= p.Life)
            {
                Layer.Children.Remove(p.El);
                _ps.RemoveAt(i);
                continue;
            }
            p.Vy += p.Gravity * dt;
            p.X += p.Vx * dt; p.Y += p.Vy * dt;
            p.Angle += p.Spin * dt;
            p.Rot.Angle = p.Angle;
            double s = p.Scale0 + p.Grow * p.Age;
            p.Sc.ScaleX = p.Sc.ScaleY = Math.Max(0.05, s);
            double t = p.Age / p.Life;
            p.El.Opacity = t < 0.7 ? 1 : 1 - (t - 0.7) / 0.3;
            Place(p);
        }
    }

    public void Clear()
    {
        foreach (var p in _ps) Layer.Children.Remove(p.El);
        _ps.Clear();
    }

    // ------------------------------------------------------------------ các loại hiệu ứng

    public void Hearts(double x, double y, int n = 3)
    {
        for (int i = 0; i < n; i++)
            Add(Text("♥", Pink, 14 + R.Next(8), Sym), x + R.Next(-18, 18), y + R.Next(-6, 6),
                R.Next(-20, 20), -50 - R.Next(30), 1.3 + R.NextDouble() * 0.4, -10, R.Next(-30, 30));
    }

    public void Zzz(double x, double y)
    {
        Add(Text("z", Sky, 12 + R.Next(6), Ui), x, y, 14 + R.Next(10), -26, 2.2, 0, 0, 0.35);
    }

    public void Notes(double x, double y)
    {
        Add(Text(R.Next(2) == 0 ? "♪" : "♫", Ink, 15, Sym), x + R.Next(-10, 10), y, R.Next(-15, 15), -40, 1.3, 0, R.Next(-40, 40));
    }

    public void Word(string s, double x, double y, double size = 15)
    {
        Add(Text(s, Ink, size, Ui), x, y, 0, -36, 1.0, 0, 0, 0.15);
    }

    public void Sparkles(double x, double y, int n = 4, double spread = 30)
    {
        for (int i = 0; i < n; i++)
            Add(Text("✦", Gold, 9 + R.Next(8), Sym), x + (R.NextDouble() * 2 - 1) * spread, y + (R.NextDouble() * 2 - 1) * spread * 0.6,
                R.Next(-15, 15), -20 - R.Next(25), 0.9 + R.NextDouble() * 0.5, 0, R.Next(-120, 120), -0.4);
    }

    public void Dirt(double x, double y, int dir)
    {
        for (int i = 0; i < 3; i++)
            Add(new Ellipse { Width = 4, Height = 4, Fill = DirtBrush }, x, y, -dir * (60 + R.Next(80)), -90 - R.Next(70), 0.7, 500);
    }

    public void FurPuffs(double x, double y)
    {
        for (int i = 0; i < 6; i++)
            Add(new Ellipse { Width = 5, Height = 3, Fill = Fur }, x + R.Next(-25, 25), y + R.Next(-10, 10),
                R.Next(-120, 120), -R.Next(20, 90), 0.6, 200, R.Next(-200, 200));
    }

    public void Water(double x, double y)
    {
        for (int i = 0; i < 2; i++)
            Add(new Ellipse { Width = 4, Height = 5, Fill = Art.B(0x7F, 0xD1, 0xF5) }, x + R.Next(-6, 6), y,
                R.Next(-40, 40), -60 - R.Next(40), 0.5, 500);
    }

    public void Dizzy(double x, double y)
    {
        Add(Text("✦", Gold, 12, Sym), x - 12, y, 25, -5, 0.8, 0, 300);
        Add(Text("✦", Gold, 10, Sym), x + 12, y, -25, -5, 0.8, 0, -300);
    }

    public void ConfettiBurst(double x, double y, int n = 40, double power = 260)
    {
        for (int i = 0; i < n; i++)
        {
            var col = new SolidColorBrush(Confetti[R.Next(Confetti.Length)]);
            var rect = new Rectangle { Width = 4 + R.Next(4), Height = 3 + R.Next(5), Fill = col };
            double a = -Math.PI / 2 + (R.NextDouble() - 0.5) * 2.2;
            double v = power * (0.5 + R.NextDouble() * 0.7);
            Add(rect, x, y, Math.Cos(a) * v, Math.Sin(a) * v, 1.8 + R.NextDouble(), 420, R.Next(-400, 400));
        }
    }

    public void Crumbs(double x, double y)
    {
        for (int i = 0; i < 3; i++)
            Add(new Ellipse { Width = 3, Height = 3, Fill = Art.B(0xF6, 0xD9, 0xA8) }, x + R.Next(-5, 5), y,
                R.Next(-50, 50), -40 - R.Next(40), 0.6, 450);
    }
}
