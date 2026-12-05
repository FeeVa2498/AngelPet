using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace AngelPet.Visual;

/// <summary>Đồ hoạ vector cho nhà, bát, bánh, bóng, treat, đệm...</summary>
public static class Art
{
    public static SolidColorBrush B(byte r, byte g, byte b, byte a = 255)
    {
        var br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        br.Freeze();
        return br;
    }

    public static Path P(string d, Brush? fill, Brush? stroke = null, double sw = 0)
    {
        return new Path
        {
            Data = Geometry.Parse(d),
            Fill = fill,
            Stroke = stroke,
            StrokeThickness = sw,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        };
    }

    static Canvas C(double w, double h) => new() { Width = w, Height = h };

    public static string Ellipse(double cx, double cy, double rx, double ry) =>
        $"M {cx - rx},{cy} A {rx},{ry} 0 1 1 {cx + rx},{cy} A {rx},{ry} 0 1 1 {cx - rx},{cy} Z";

    // ------------------------------------------------------------------ nhà

    public const double HouseW = 130, HouseH = 120;
    public static readonly Rect DoorRect = new(34, 69, 62, 51);

    public static Canvas House(out TextBlock namePlate)
    {
        var c = C(HouseW, HouseH);
        var wood = B(0xD9, 0x95, 0x5F); var woodDark = B(0x9E, 0x62, 0x37); var line = B(0x7A, 0x4A, 0x2A);
        // bóng đổ
        c.Children.Add(P(Ellipse(65, 119, 66, 4), B(0, 0, 0, 40)));
        // tường
        c.Children.Add(P("M 10,48 L 120,48 L 120,120 L 10,120 Z", wood, line, 2));
        for (int i = 0; i < 4; i++)
            c.Children.Add(P($"M 12,{64 + i * 16} L 118,{64 + i * 16}", null, woodDark, 1.2));
        // cửa vòm
        c.Children.Add(P("M 34,120 L 34,100 A 31,31 0 0 1 96,100 L 96,120 Z", B(0x3A, 0x28, 0x1E), line, 2));
        c.Children.Add(P("M 38,120 L 38,101 A 27,27 0 0 1 92,101 L 92,120", null, B(0x5C, 0x40, 0x2E), 2));
        // mái
        c.Children.Add(P("M -4,52 L 65,4 L 134,52 L 124,58 L 65,17 L 6,58 Z", B(0xC2, 0x4B, 0x4E), B(0x82, 0x2B, 0x2E), 2));
        c.Children.Add(P("M 65,17 L 124,58 L 120,58 L 65,21 L 10,58 L 6,58 Z", B(0xA3, 0x3A, 0x3D)));
        // trái tim + halo nhỏ trên mái
        c.Children.Add(P("M 65,40 C 58,33 52,38 58,44 L 65,50 L 72,44 C 78,38 72,33 65,40 Z", B(0xFF, 0x8F, 0xA3), B(0xC8, 0x55, 0x66), 1.2));
        var halo = P(Ellipse(65, 0, 12, 3.4), null, B(0xFF, 0xD8, 0x4D), 2.6);
        halo.Effect = new DropShadowEffect { Color = Color.FromRgb(255, 226, 110), BlurRadius = 10, ShadowDepth = 0 };
        c.Children.Add(halo);
        // bảng tên
        var plate = new Border
        {
            Width = 64, Height = 15, CornerRadius = new CornerRadius(4),
            Background = B(0xFB, 0xF4, 0xE8), BorderBrush = line, BorderThickness = new Thickness(1.2),
        };
        namePlate = new TextBlock
        {
            FontSize = 10, FontWeight = FontWeights.Bold, Foreground = B(0x6B, 0x3F, 0x22),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            FontFamily = new FontFamily("Segoe UI"),
        };
        plate.Child = namePlate;
        Canvas.SetLeft(plate, 33); Canvas.SetTop(plate, 52);
        c.Children.Add(plate);
        return c;
    }

    // ------------------------------------------------------------------ bát

    public const double BowlW = 46, BowlH = 22;

    /// <summary>Bát thức ăn. fill = phần thức ăn (ẩn/hiện theo mức).</summary>
    public static Canvas FoodBowl(out UIElement fill)
    {
        var c = C(BowlW, BowlH);
        var kib = new Canvas { Width = BowlW, Height = BowlH };
        var brown = B(0xA0, 0x62, 0x30); var brown2 = B(0x7E, 0x48, 0x22);
        double[,] k = { { 12, 7 }, { 18, 5 }, { 24, 6 }, { 30, 5 }, { 35, 7 }, { 15, 9 }, { 21, 8 }, { 28, 9 }, { 33, 9 }, { 25, 3.5 } };
        for (int i = 0; i < k.GetLength(0); i++)
            kib.Children.Add(P(Ellipse(k[i, 0], k[i, 1], 3.2, 2.4), i % 2 == 0 ? brown : brown2));
        c.Children.Add(P(Ellipse(23, 9, 20, 4.5), B(0x55, 0x2A, 0x2A)));
        c.Children.Add(kib);
        c.Children.Add(P("M 2,9 Q 4,21 23,21 Q 42,21 44,9 Q 23,15 2,9 Z", B(0xE0, 0x4E, 0x5A), B(0x9E, 0x2A, 0x35), 1.5));
        c.Children.Add(P("M 10,15 Q 23,18 36,15", null, B(0xFF, 0xFF, 0xFF, 120), 1.5));
        fill = kib;
        return c;
    }

    public static Canvas WaterBowl(out UIElement fill)
    {
        var c = C(BowlW, BowlH);
        c.Children.Add(P(Ellipse(23, 9, 20, 4.5), B(0x2E, 0x4A, 0x66)));
        var water = P(Ellipse(23, 9, 18, 3.6), B(0x7F, 0xD1, 0xF5));
        c.Children.Add(water);
        c.Children.Add(P("M 2,9 Q 4,21 23,21 Q 42,21 44,9 Q 23,15 2,9 Z", B(0x4F, 0x9B, 0xE0), B(0x2C, 0x63, 0x9E), 1.5));
        c.Children.Add(P("M 10,15 Q 23,18 36,15", null, B(0xFF, 0xFF, 0xFF, 120), 1.5));
        fill = water;
        return c;
    }

    // ------------------------------------------------------------------ bánh sinh nhật

    public const double CakeW = 50, CakeH = 56;

    public static Canvas Cake(out UIElement[] slices, out UIElement flame)
    {
        var c = C(CakeW, CakeH);
        c.Children.Add(P(Ellipse(25, 52, 24, 4), B(0xF2, 0xF2, 0xF2), B(0xBB, 0xBB, 0xBB), 1)); // đĩa
        var s1 = new Canvas(); // tầng dưới
        s1.Children.Add(P("M 5,34 L 45,34 L 45,50 Q 25,54 5,50 Z", B(0xFF, 0xB6, 0xC8), B(0xD4, 0x6A, 0x86), 1.2));
        s1.Children.Add(P("M 5,36 Q 10,41 15,36 Q 20,41 25,36 Q 30,41 35,36 Q 40,41 45,36", null, B(0xFF, 0xFF, 0xFF), 2));
        var s2 = new Canvas(); // tầng trên
        s2.Children.Add(P("M 11,22 L 39,22 L 39,34 L 11,34 Z", B(0xFF, 0xE6, 0xA7), B(0xC9, 0x9A, 0x3C), 1.2));
        s2.Children.Add(P(Ellipse(18, 27, 2, 2), B(0xE8, 0x3A, 0x55)));
        s2.Children.Add(P(Ellipse(31, 28, 2, 2), B(0x5B, 0xC0, 0xEB)));
        var s3 = new Canvas(); // nến
        s3.Children.Add(P("M 23.5,10 L 26.5,10 L 26.5,22 L 23.5,22 Z", B(0x9B, 0xD3, 0xFF), B(0x4A, 0x8E, 0xC2), 1));
        var fl = P("M 25,2 Q 29,7 25,10 Q 21,7 25,2 Z", B(0xFF, 0xC1, 0x3B));
        fl.Effect = new DropShadowEffect { Color = Color.FromRgb(255, 200, 60), BlurRadius = 10, ShadowDepth = 0 };
        s3.Children.Add(fl);
        c.Children.Add(s1); c.Children.Add(s2); c.Children.Add(s3);
        slices = new UIElement[] { s1, s2, s3 };
        flame = fl;
        return c;
    }

    // ------------------------------------------------------------------ đồ chơi

    public static Canvas TennisBall(double size = 26)
    {
        var c = C(size, size);
        double r = size / 2;
        c.Children.Add(P(Ellipse(r, r, r - 1, r - 1), B(0xD8, 0xEC, 0x3C), B(0x9E, 0xB0, 0x1E), 1.2));
        c.Children.Add(P($"M {r * 0.25},{r * 0.35} Q {r * 0.95},{r} {r * 0.25},{r * 1.65}", null, B(0xFF, 0xFF, 0xFF), 1.8));
        c.Children.Add(P($"M {r * 1.75},{r * 0.35} Q {r * 1.05},{r} {r * 1.75},{r * 1.65}", null, B(0xFF, 0xFF, 0xFF), 1.8));
        return c;
    }

    public static Canvas Bone(double scale = 1)
    {
        var c = C(32 * scale, 16 * scale);
        var bone = P("M 7,4 C 2,0 -1,6 3,8 C -1,10 2,16 7,12 L 25,12 C 30,16 33,10 29,8 C 33,6 30,0 25,4 Z",
            B(0xF6, 0xE3, 0xC2), B(0xB0, 0x8A, 0x5A), 1.4);
        bone.RenderTransform = new ScaleTransform(scale, scale);
        c.Children.Add(bone);
        return c;
    }

    public static Canvas TreatBag()
    {
        var c = C(44, 52);
        c.Children.Add(P("M 6,12 L 38,12 L 41,50 L 3,50 Z", B(0xE7, 0xC0, 0x8A), B(0x9A, 0x70, 0x40), 1.6));
        c.Children.Add(P("M 6,12 L 9,4 L 35,4 L 38,12 Z", B(0xD2, 0xA4, 0x68), B(0x9A, 0x70, 0x40), 1.6));
        c.Children.Add(P("M 9,6 L 12,10 L 15,6 L 18,10 L 21,6 L 24,10 L 27,6 L 30,10 L 33,6", null, B(0x9A, 0x70, 0x40), 1));
        c.Children.Add(P(Ellipse(22, 31, 13, 10), B(0xE0, 0x4E, 0x5A)));
        var bone = Bone(0.6);
        Canvas.SetLeft(bone, 12.5); Canvas.SetTop(bone, 26);
        c.Children.Add(bone);
        return c;
    }

    public static Canvas Cushion()
    {
        var c = C(150, 46);
        c.Children.Add(P(Ellipse(75, 42, 72, 4), B(0, 0, 0, 45)));
        c.Children.Add(P("M 8,22 Q 0,8 18,6 Q 75,-2 132,6 Q 150,8 142,22 Q 150,38 132,40 Q 75,46 18,40 Q 0,38 8,22 Z",
            B(0xFF, 0xB3, 0xC7), B(0xD9, 0x6A, 0x8C), 2));
        c.Children.Add(P("M 20,12 Q 75,6 130,12", null, B(0xFF, 0xFF, 0xFF, 150), 3));
        foreach (var x in new[] { 45.0, 75.0, 105.0 })
            c.Children.Add(P(Ellipse(x, 24, 3, 2.4), B(0xE0, 0x7C, 0x9C)));
        return c;
    }

    // ------------------------------------------------------------------ icon menu

    public static Canvas IconFood()
    {
        var c = C(32, 32);
        c.Children.Add(P(Ellipse(16, 15, 13, 3.5), B(0x55, 0x2A, 0x2A)));
        foreach (var (x, y) in new[] { (10.0, 13.0), (15.0, 11.5), (20.0, 12.5), (13.0, 15.0), (18.0, 15.0), (23.0, 14.5) })
            c.Children.Add(P(Ellipse(x, y, 2.6, 2), B(0xA0, 0x62, 0x30)));
        c.Children.Add(P("M 3,15 Q 4,27 16,27 Q 28,27 29,15 Q 16,20 3,15 Z", B(0xE0, 0x4E, 0x5A), B(0x9E, 0x2A, 0x35), 1.3));
        c.Children.Add(P("M 24,4 Q 29,8 24,11 Q 19,8 24,4 Z", B(0x4F, 0x9B, 0xE0)));
        return c;
    }

    public static Canvas IconHome()
    {
        var c = C(32, 32);
        c.Children.Add(P("M 6,15 L 26,15 L 26,29 L 6,29 Z", B(0xD9, 0x95, 0x5F), B(0x7A, 0x4A, 0x2A), 1.4));
        c.Children.Add(P("M 2,16 L 16,4 L 30,16 L 27,18 L 16,9 L 5,18 Z", B(0xC2, 0x4B, 0x4E), B(0x82, 0x2B, 0x2E), 1.2));
        c.Children.Add(P("M 12,29 L 12,23 A 4,4 0 0 1 20,23 L 20,29 Z", B(0x3A, 0x28, 0x1E)));
        return c;
    }

    public static Canvas IconBone()
    {
        var c = C(32, 32);
        var b = Bone(0.9);
        Canvas.SetLeft(b, 2); Canvas.SetTop(b, 9);
        c.Children.Add(b);
        return c;
    }

    public static Canvas IconBall()
    {
        var c = C(32, 32);
        var b = TennisBall(26);
        Canvas.SetLeft(b, 3); Canvas.SetTop(b, 3);
        c.Children.Add(b);
        return c;
    }

    public static Canvas IconCake()
    {
        var c = C(32, 32);
        c.Children.Add(P("M 4,18 L 28,18 L 28,28 Q 16,31 4,28 Z", B(0xFF, 0xB6, 0xC8), B(0xD4, 0x6A, 0x86), 1.2));
        c.Children.Add(P("M 8,11 L 24,11 L 24,18 L 8,18 Z", B(0xFF, 0xE6, 0xA7), B(0xC9, 0x9A, 0x3C), 1.2));
        c.Children.Add(P("M 15,4 L 17,4 L 17,11 L 15,11 Z", B(0x9B, 0xD3, 0xFF)));
        c.Children.Add(P("M 16,0 Q 19,3 16,5 Q 13,3 16,0 Z", B(0xFF, 0xC1, 0x3B)));
        return c;
    }

    public static Canvas IconGear()
    {
        var c = C(32, 32);
        var gear = B(0x6C, 0x7A, 0x89);
        var g = new System.Text.StringBuilder();
        // 8 răng cưa quanh tâm (16,16)
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4, w = 0.22, r1 = 10.5, r2 = 14.5;
            double x1 = 16 + r1 * Math.Cos(a - w), y1 = 16 + r1 * Math.Sin(a - w);
            double x2 = 16 + r2 * Math.Cos(a - w * 0.7), y2 = 16 + r2 * Math.Sin(a - w * 0.7);
            double x3 = 16 + r2 * Math.Cos(a + w * 0.7), y3 = 16 + r2 * Math.Sin(a + w * 0.7);
            double x4 = 16 + r1 * Math.Cos(a + w), y4 = 16 + r1 * Math.Sin(a + w);
            g.Append($"M {x1:0.##},{y1:0.##} L {x2:0.##},{y2:0.##} L {x3:0.##},{y3:0.##} L {x4:0.##},{y4:0.##} Z ");
        }
        c.Children.Add(P(g.ToString(), gear));
        c.Children.Add(P(Ellipse(16, 16, 11, 11), gear));
        c.Children.Add(P(Ellipse(16, 16, 4.5, 4.5), B(0xFF, 0xFF, 0xFF)));
        return c;
    }

    public static Canvas IconUpdate()
    {
        var c = C(32, 32);
        var green = B(0x2E, 0xB8, 0x72);
        c.Children.Add(P("M 12,3 L 20,3 L 20,14 L 26,14 L 16,25 L 6,14 L 12,14 Z", green, B(0x1E, 0x84, 0x51), 1.2));
        c.Children.Add(P("M 5,28 L 27,28", null, green, 3));
        return c;
    }

    /// <summary>Bong bóng tròn của menu, gồm icon và nhãn.</summary>
    public static Canvas MenuBubble(Canvas icon, string label, Color ring)
    {
        var c = C(84, 78);
        var circle = new Ellipse
        {
            Width = 56, Height = 56, Fill = B(0xFF, 0xFF, 0xFF, 245),
            Stroke = new SolidColorBrush(ring), StrokeThickness = 3,
            Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 1.5, Opacity = 0.35 },
        };
        Canvas.SetLeft(circle, 14); Canvas.SetTop(circle, 0);
        c.Children.Add(circle);
        Canvas.SetLeft(icon, 26); Canvas.SetTop(icon, 12);
        c.Children.Add(icon);
        var pill = new Border
        {
            Background = B(0x33, 0x2A, 0x3D, 225), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(6, 1, 6, 2), HorizontalAlignment = HorizontalAlignment.Center,
            Child = new TextBlock
            {
                Text = label, Foreground = Brushes.White, FontSize = 11, FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Segoe UI"),
            },
        };
        var holder = new Grid { Width = 84 };
        holder.Children.Add(pill);
        Canvas.SetLeft(holder, 0); Canvas.SetTop(holder, 58);
        c.Children.Add(holder);
        c.Cursor = System.Windows.Input.Cursors.Hand;
        return c;
    }
}
