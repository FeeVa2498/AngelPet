using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using AngelPet.Core;

namespace AngelPet.Windows;

/// <summary>
/// Cửa sổ trong suốt, không viền, luôn trên cùng, không chiếm focus, không hiện trên taskbar/Alt+Tab.
/// Pixel trong suốt tự động cho click xuyên qua.
/// </summary>
public class OverlayWindow : Window
{
    public readonly Canvas Root = new() { ClipToBounds = false };
    public IntPtr Hwnd { get; private set; }
    readonly bool _clickThrough;
    int _lastX = int.MinValue, _lastY = int.MinValue;

    public OverlayWindow(double width, double height, bool clickThrough = false)
    {
        _clickThrough = clickThrough;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = width;
        Height = height;
        Left = -20000;
        Top = -20000;
        Focusable = false;
        Content = Root;
        Title = "AngelPet";
        SourceInitialized += OnSourceInitialized;
    }

    void OnSourceInitialized(object? sender, EventArgs e)
    {
        Hwnd = new WindowInteropHelper(this).Handle;
        long ex = Native.GetExStyle(Hwnd) | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
        if (_clickThrough) ex |= Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED;
        Native.SetExStyle(Hwnd, ex);
    }

    /// <summary>Di chuyển cửa sổ (toạ độ DIP góc trên-trái).</summary>
    public void MoveTo(double left, double top, double scale)
    {
        if (Hwnd == IntPtr.Zero) { Left = left; Top = top; return; }
        int x = (int)Math.Round(left * scale), y = (int)Math.Round(top * scale);
        if (x == _lastX && y == _lastY) return;
        _lastX = x; _lastY = y;
        Native.MoveWindow(Hwnd, x, y);
    }

    public void KeepOnTop()
    {
        if (Hwnd != IntPtr.Zero) Native.BringTopmost(Hwnd);
    }
}
