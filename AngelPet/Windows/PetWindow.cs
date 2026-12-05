using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using AngelPet.Core;
using AngelPet.Visual;

namespace AngelPet.Windows;

/// <summary>Cửa sổ chứa con pet, bong bóng thoại và hiệu ứng quanh pet.</summary>
public sealed class PetWindow : OverlayWindow
{
    public const double W = 320, H = 300, FeetX = 160, FeetY = 282;

    public readonly DogRig Rig = new();
    public readonly Fx Fx = new();
    readonly Canvas _rigHost = new();
    readonly MatrixTransform _rigTf = new();
    readonly Ellipse _shadow;
    readonly Border _bubble;
    readonly TextBlock _bubbleText;
    readonly Path _bubbleTail;
    double _bubbleLeft = double.NaN;
    double _bubbleTimer;

    public double OriginX, OriginY;   // toạ độ thế giới (DIP) của góc trên-trái cửa sổ

    public event Action<MouseButtonEventArgs>? PetPressed;
    public event Action? PetRightClicked;
    public event Action<Point>? PetHovered;
    public event Action<string[]>? FilesDropped;

    public PetWindow() : base(W, H)
    {
        _shadow = new Ellipse { Width = 70, Height = 9, Fill = Art.B(0, 0, 0, 38), IsHitTestVisible = false };
        Root.Children.Add(_shadow);

        _rigHost.Children.Add(Rig.Canvas);
        _rigHost.RenderTransform = _rigTf;
        _rigHost.Background = null;
        Root.Children.Add(_rigHost);

        Root.Children.Add(Fx.Layer);

        _bubbleText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, MaxWidth = 230, FontSize = 12.5,
            FontFamily = new FontFamily("Segoe UI"), Foreground = Art.B(0x33, 0x2A, 0x3D), FontWeight = FontWeights.SemiBold,
            TextAlignment = TextAlignment.Center,
        };
        _bubble = new Border
        {
            Background = Art.B(0xFF, 0xFF, 0xFF, 246), BorderBrush = Art.B(0xC9, 0xB8, 0xE8), BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 5, 10, 6), Child = _bubbleText,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false,
            Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 1, Opacity = 0.25 },
        };
        _bubbleTail = Art.P("M 0,0 L 14,0 L 5,10 Z", Art.B(0xFF, 0xFF, 0xFF, 246), Art.B(0xC9, 0xB8, 0xE8), 2);
        _bubbleTail.Visibility = Visibility.Collapsed;
        _bubbleTail.IsHitTestVisible = false;
        Root.Children.Add(_bubbleTail);
        Root.Children.Add(_bubble);

        _rigHost.MouseLeftButtonDown += (_, e) => { PetPressed?.Invoke(e); e.Handled = true; };
        _rigHost.MouseRightButtonUp += (_, e) => { PetRightClicked?.Invoke(); e.Handled = true; };
        _rigHost.MouseMove += (_, e) =>
        {
            var p = e.GetPosition(this);
            PetHovered?.Invoke(new Point(OriginX + p.X, OriginY + p.Y));
        };

        AllowDrop = true;
        Drop += (_, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files)
                FilesDropped?.Invoke(files);
        };
    }

    public void Say(string text, double seconds = 4)
    {
        _bubbleText.Text = text;
        _bubble.Visibility = Visibility.Visible;
        _bubbleTail.Visibility = Visibility.Visible;
        _bubbleTimer = seconds;
        _bubbleLeft = double.NaN;
    }

    public void HideBubble()
    {
        _bubbleTimer = 0;
        _bubble.Visibility = Visibility.Collapsed;
        _bubbleTail.Visibility = Visibility.Collapsed;
    }

    public bool BubbleVisible => _bubbleTimer > 0;

    /// <summary>Đặt cửa sổ theo vị trí chân pet (toạ độ thế giới) và vẽ.</summary>
    public void Render(double x, double y, int facing, double size, double scale, bool grounded, double shadowY)
    {
        OriginX = x - FeetX;
        OriginY = y - FeetY;
        MoveTo(OriginX, OriginY, scale);

        var m = Matrix.Identity;
        m.Scale(facing * size, size);
        m.Translate(FeetX, FeetY);
        _rigTf.Matrix = m;

        // bóng dưới chân (chỉ khi gần mặt đất)
        double gap = shadowY - y;
        bool showShadow = grounded || (gap >= 0 && gap < FeetY - H + 20 + 18);
        _shadow.Visibility = showShadow ? Visibility.Visible : Visibility.Collapsed;
        if (showShadow)
        {
            _shadow.Width = 74 * size; _shadow.Height = 9 * size;
            Canvas.SetLeft(_shadow, FeetX - _shadow.Width / 2 - 2 * facing);
            Canvas.SetTop(_shadow, FeetY - _shadow.Height / 2 + Math.Max(0, gap));
        }

        // bong bóng thoại phía trên đầu
        if (_bubbleTimer > 0)
        {
            var head = Rig.HeadTop();
            double hx = FeetX + head.X * facing * size;
            double hy = FeetY + head.Y * size;
            double bw = _bubble.ActualWidth > 0 ? _bubble.ActualWidth : 120;
            double bh = _bubble.ActualHeight > 0 ? _bubble.ActualHeight : 30;
            double target = Math.Clamp(hx - bw / 2, 4, W - bw - 4);
            _bubbleLeft = double.IsNaN(_bubbleLeft) ? target : _bubbleLeft + (target - _bubbleLeft) * 0.25;
            double top = Math.Max(2, hy - 46 * size - bh);
            Canvas.SetLeft(_bubble, _bubbleLeft);
            Canvas.SetTop(_bubble, top);
            Canvas.SetLeft(_bubbleTail, Math.Clamp(hx - 7, _bubbleLeft + 10, _bubbleLeft + bw - 24));
            Canvas.SetTop(_bubbleTail, top + bh - 2);
        }
    }

    public void Tick(double dt)
    {
        Fx.Update(dt);
        if (_bubbleTimer > 0)
        {
            _bubbleTimer -= dt;
            if (_bubbleTimer <= 0) HideBubble();
        }
    }

    /// <summary>Chuyển toạ độ rig (đã lật/scale) sang toạ độ thế giới.</summary>
    public Point RigToWorld(Point p, int facing, double size) =>
        new(OriginX + FeetX + p.X * facing * size, OriginY + FeetY + p.Y * size);

    /// <summary>Vị trí trong cửa sổ để sinh hiệu ứng ứng với toạ độ thế giới.</summary>
    public Point WorldToLocal(double wx, double wy) => new(wx - OriginX, wy - OriginY);

    /// <summary>
    /// Che một phần hình pet (toạ độ thế giới): ẩn phần nằm trong 'exclude', trừ phần nằm trong 'hole'.
    /// Dùng để bé trốn sau icon, hoặc chui vào nhà (chỉ thấy qua ô cửa).
    /// </summary>
    public void SetClip(RectD? exclude, RectD? hole)
    {
        if (exclude is not RectD ex) { _rigHost.Clip = null; return; }
        Geometry hidden = new RectangleGeometry(ToLocal(ex));
        if (hole is RectD h)
            hidden = new CombinedGeometry(GeometryCombineMode.Exclude, hidden, new RectangleGeometry(ToLocal(h)));
        var full = new RectangleGeometry(ToLocal(new RectD(OriginX - 50, OriginY - 50, W + 100, H + 100)));
        _rigHost.Clip = new CombinedGeometry(GeometryCombineMode.Exclude, full, hidden);
    }

    // Clip của _rigHost nằm trong hệ toạ độ đã biến đổi của _rigHost, nên phải đổi ngược
    Rect ToLocal(RectD r)
    {
        var inv = _rigTf.Matrix;
        if (!inv.HasInverse) return new Rect(r.X - OriginX, r.Y - OriginY, r.W, r.H);
        inv.Invert();
        var a = inv.Transform(new Point(r.X - OriginX, r.Y - OriginY));
        var b = inv.Transform(new Point(r.Right - OriginX, r.Bottom - OriginY));
        return new Rect(a, b);
    }
}
