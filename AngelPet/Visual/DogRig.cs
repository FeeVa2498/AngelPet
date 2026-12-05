using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace AngelPet.Visual;

/// <summary>Tham số biến đổi của một nhóm (chân, đầu, đuôi...).</summary>
public struct Tf
{
    public double Rot, Dx, Dy, Sx, Sy;
    public static Tf Identity => new() { Sx = 1, Sy = 1 };
}

/// <summary>
/// Hình con chó vẽ bằng vector, đọc từ Assets/rig.json (sinh bởi tools/rig_build.py).
/// Gốc toạ độ là điểm giữa hai chân trên mặt đất, mặt quay sang phải.
/// </summary>
public sealed class DogRig
{
    sealed class GroupDef
    {
        public string Name = "";
        public int Parent = -1;
        public Point Pivot;
        public double Scale = 1;
        public Point? Anchor;
    }

    sealed class PartView
    {
        public Path Path = null!;
        public int Group;
        public string? When;
        public MatrixTransform Tf = new();
    }

    sealed class PoseDef
    {
        public Tf[] G = Array.Empty<Tf>();
        public string Eyes = "open";
        public string Mouth = "closed";
        public Point? HaloFixed;
    }

    public readonly Canvas Canvas = new() { IsHitTestVisible = true };

    readonly List<GroupDef> _groups = new();
    readonly Dictionary<string, int> _gIndex = new();
    readonly List<PartView> _parts = new();
    readonly Dictionary<string, PoseDef> _poses = new();

    readonly Tf[] _cur;       // giá trị hiện tại (đã làm mượt)
    readonly Tf[] _eff;       // cur + anim
    readonly Matrix[] _mats;
    readonly bool[] _done;
    public readonly Tf[] Add; // phần cộng thêm cho animation, reset mỗi khung hình

    public string PoseName { get; private set; } = "stand";
    public string? EyesOverride;
    public string? MouthOverride;
    public bool Coat, Hat;
    public double Smooth = 14;

    public DogRig()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("AngelPet.rig.json")
                           ?? throw new InvalidOperationException("Missing rig.json resource");
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;

        // nhóm
        var parents = new List<string?>();
        foreach (var g in root.GetProperty("groups").EnumerateObject())
        {
            var def = new GroupDef { Name = g.Name };
            var piv = g.Value.GetProperty("pivot");
            def.Pivot = new Point(piv[0].GetDouble(), piv[1].GetDouble());
            if (g.Value.TryGetProperty("scale", out var sc)) def.Scale = sc.GetDouble();
            if (g.Value.TryGetProperty("anchor", out var an)) def.Anchor = new Point(an[0].GetDouble(), an[1].GetDouble());
            var par = g.Value.GetProperty("parent");
            parents.Add(par.ValueKind == JsonValueKind.Null ? null : par.GetString());
            _gIndex[g.Name] = _groups.Count;
            _groups.Add(def);
        }
        for (int i = 0; i < _groups.Count; i++)
            _groups[i].Parent = parents[i] is string p ? _gIndex[p] : -1;

        int n = _groups.Count;
        _cur = new Tf[n]; _eff = new Tf[n]; _mats = new Matrix[n]; _done = new bool[n]; Add = new Tf[n];
        for (int i = 0; i < n; i++) _cur[i] = Tf.Identity;

        // các mảnh hình
        var brushCache = new Dictionary<string, Brush>();
        foreach (var pe in root.GetProperty("parts").EnumerateArray())
        {
            var path = new Path
            {
                Data = Geometry.Parse(pe.GetProperty("d").GetString()),
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
            };
            if (pe.GetProperty("fill").GetString() is string fill)
                path.Fill = fill == "houndstooth" ? Houndstooth() : GetBrush(brushCache, fill);
            if (pe.GetProperty("stroke").GetString() is string stroke)
            {
                path.Stroke = GetBrush(brushCache, stroke);
                path.StrokeThickness = pe.GetProperty("sw").GetDouble();
            }
            if (pe.TryGetProperty("glow", out var glow) && glow.GetBoolean())
                path.Effect = new DropShadowEffect { Color = Color.FromRgb(255, 226, 110), BlurRadius = 12, ShadowDepth = 0, Opacity = 1 };

            var view = new PartView
            {
                Path = path,
                Group = _gIndex[pe.GetProperty("group").GetString()!],
                When = pe.GetProperty("when").ValueKind == JsonValueKind.String ? pe.GetProperty("when").GetString() : null,
            };
            path.RenderTransform = view.Tf;
            _parts.Add(view);
            Canvas.Children.Add(path);
        }

        // tư thế
        foreach (var pp in root.GetProperty("poses").EnumerateObject())
        {
            var pose = new PoseDef { G = new Tf[n] };
            for (int i = 0; i < n; i++) pose.G[i] = Tf.Identity;
            foreach (var f in pp.Value.EnumerateObject())
            {
                if (f.Name == "eyes") pose.Eyes = f.Value.GetString() ?? "open";
                else if (f.Name == "mouth") pose.Mouth = f.Value.GetString() ?? "closed";
                else if (f.Name == "haloFixed") pose.HaloFixed = new Point(f.Value[0].GetDouble(), f.Value[1].GetDouble());
                else if (_gIndex.TryGetValue(f.Name, out int gi))
                {
                    var v = f.Value;
                    pose.G[gi] = new Tf
                    {
                        Rot = v.GetProperty("rot").GetDouble(),
                        Dx = v.GetProperty("dx").GetDouble(),
                        Dy = v.GetProperty("dy").GetDouble(),
                        Sx = v.GetProperty("sx").GetDouble(),
                        Sy = v.GetProperty("sy").GetDouble(),
                    };
                }
            }
            _poses[pp.Name] = pose;
        }
        ResetAdd();
    }

    static Brush GetBrush(Dictionary<string, Brush> cache, string hex)
    {
        if (cache.TryGetValue(hex, out var b)) return b;
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        cache[hex] = brush;
        return brush;
    }

    /// <summary>Vải kẻ caro "houndstooth" giống áo khoác trong ảnh.</summary>
    static Brush Houndstooth()
    {
        var dark = new SolidColorBrush(Color.FromRgb(0x26, 0x24, 0x2A));
        var light = new SolidColorBrush(Color.FromRgb(0xF4, 0xF1, 0xEA));
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(light, null, new RectangleGeometry(new Rect(0, 0, 6, 6))));
        group.Children.Add(new GeometryDrawing(dark, null, Geometry.Parse("M0,0 h3 v3 h-3 Z M3,3 h3 v3 h-3 Z M3,0 L6,-1 L6,1 Z M0,3 L-1,6 L1,6 Z")));
        var brush = new DrawingBrush(group)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 6, 6),
            ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, 6, 6),
            ViewboxUnits = BrushMappingMode.Absolute,
        };
        brush.Freeze();
        return brush;
    }

    public int G(string name) => _gIndex[name];
    public bool HasPose(string name) => _poses.ContainsKey(name);

    public void ResetAdd()
    {
        for (int i = 0; i < Add.Length; i++) Add[i] = Tf.Identity;
    }

    public void AddRot(string g, double deg) => Add[_gIndex[g]].Rot += deg;
    public void AddPos(string g, double dx, double dy) { int i = _gIndex[g]; Add[i].Dx += dx; Add[i].Dy += dy; }
    public void MulScale(string g, double sx, double sy) { int i = _gIndex[g]; Add[i].Sx *= sx; Add[i].Sy *= sy; }

    /// <summary>Cập nhật hình theo tư thế + animation. Gọi mỗi khung hình.</summary>
    public void Update(string pose, double dt, bool blink, bool snap = false)
    {
        if (!_poses.TryGetValue(pose, out var pd)) { pose = "stand"; pd = _poses["stand"]; }
        PoseName = pose;
        double k = snap ? 1 : 1 - Math.Exp(-dt * Smooth);

        for (int i = 0; i < _cur.Length; i++)
        {
            var t = pd.G[i];
            ref var c = ref _cur[i];
            c.Rot += (t.Rot - c.Rot) * k;
            c.Dx += (t.Dx - c.Dx) * k;
            c.Dy += (t.Dy - c.Dy) * k;
            c.Sx += (t.Sx - c.Sx) * k;
            c.Sy += (t.Sy - c.Sy) * k;
            var a = Add[i];
            _eff[i] = new Tf { Rot = c.Rot + a.Rot, Dx = c.Dx + a.Dx, Dy = c.Dy + a.Dy, Sx = c.Sx * a.Sx, Sy = c.Sy * a.Sy };
            _done[i] = false;
        }

        // halo đi theo đỉnh đầu (không xoay)
        int haloIdx = _gIndex.TryGetValue("halo", out int hi) ? hi : -1;
        for (int i = 0; i < _groups.Count; i++) Compute(i);
        if (haloIdx >= 0)
        {
            var hd = _groups[haloIdx];
            Vector delta;
            if (pd.HaloFixed is Point fixedPt) delta = new Vector(fixedPt.X, fixedPt.Y);
            else
            {
                var anchor = hd.Anchor ?? hd.Pivot;
                var moved = _mats[_gIndex["head"]].Transform(anchor);
                delta = moved - anchor;
            }
            var m = _mats[haloIdx];
            m.Translate(delta.X, delta.Y);
            _mats[haloIdx] = m;
        }

        string eyes = EyesOverride ?? pd.Eyes;
        if (blink && eyes == "open") eyes = "closed";
        string mouth = MouthOverride ?? pd.Mouth;
        string eyesKey = "eyes:" + eyes, mouthKey = "mouth:" + mouth;

        foreach (var p in _parts)
        {
            string? w = p.When;
            bool vis = w == null
                || (w == "coat" && Coat)
                || (w == "hat" && Hat)
                || w == eyesKey
                || w == mouthKey;
            p.Path.Visibility = vis ? Visibility.Visible : Visibility.Collapsed;
            if (vis) p.Tf.Matrix = _mats[p.Group];
        }
        ResetAdd();
    }

    Matrix Compute(int i)
    {
        if (_done[i]) return _mats[i];
        var d = _groups[i];
        var e = _eff[i];
        var m = Matrix.Identity;
        m.ScaleAt(e.Sx * d.Scale, e.Sy * d.Scale, d.Pivot.X, d.Pivot.Y);
        m.RotateAt(e.Rot, d.Pivot.X, d.Pivot.Y);
        m.Translate(e.Dx, e.Dy);
        if (d.Parent >= 0) m = Matrix.Multiply(m, Compute(d.Parent));
        _mats[i] = m;
        _done[i] = true;
        return m;
    }

    /// <summary>Vị trí hiện tại của mõm (để gắn bóng/treat vào miệng). Toạ độ rig, chưa lật.</summary>
    public Point MouthPoint() => _mats[_gIndex["head"]].Transform(new Point(58, -55));
    public Point HeadTop() => _mats[_gIndex["head"]].Transform(new Point(35, -84));
}
