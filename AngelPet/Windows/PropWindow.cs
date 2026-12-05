using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AngelPet.Windows;

/// <summary>Cửa sổ nhỏ cho một đồ vật: bóng, túi treat, khúc xương, đệm.</summary>
public sealed class PropWindow : OverlayWindow
{
    readonly FrameworkElement _content;
    readonly ScaleTransform _scale = new(1, 1);
    readonly RotateTransform _rot = new();
    public readonly double PropW, PropH;
    public double CenterX, CenterY;

    public PropWindow(FrameworkElement content, double w, double h, bool clickThrough, double pad = 20)
        : base(w + pad * 2, h + pad * 2, clickThrough)
    {
        PropW = w; PropH = h;
        _content = content;
        var g = new TransformGroup();
        g.Children.Add(_scale);
        g.Children.Add(_rot);
        content.RenderTransform = g;
        content.RenderTransformOrigin = new Point(0.5, 0.5);
        Canvas.SetLeft(content, pad); Canvas.SetTop(content, pad);
        Root.Children.Add(content);
    }

    public FrameworkElement Content2 => _content;

    /// <summary>Đặt tâm đồ vật tại toạ độ thế giới.</summary>
    public void Place(double cx, double cy, double scale)
    {
        CenterX = cx; CenterY = cy;
        MoveTo(cx - Width / 2, cy - Height / 2, scale);
    }

    public void SetLook(double sx, double sy, double angle, double opacity = 1)
    {
        _scale.ScaleX = sx; _scale.ScaleY = sy; _rot.Angle = angle;
        _content.Opacity = opacity;
    }
}
