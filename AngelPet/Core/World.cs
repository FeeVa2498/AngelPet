using System;
using System.Collections.Generic;
using System.Text;

namespace AngelPet.Core;

/// <summary>Hình chữ nhật theo đơn vị DIP (độc lập với WPF để dễ kiểm thử).</summary>
public readonly record struct RectD(double X, double Y, double W, double H)
{
    public double Right => X + W;
    public double Bottom => Y + H;
    public double CenterX => X + W / 2;
    public double CenterY => Y + H / 2;
    public bool Contains(double px, double py) => px >= X && px <= Right && py >= Y && py <= Bottom;
    public bool Intersects(RectD o) => o.X < Right && o.Right > X && o.Y < Bottom && o.Bottom > Y;
    public RectD Inflate(double d) => new(X - d, Y - d, W + 2 * d, H + 2 * d);
}

public enum PlatKind { Ground, Window, Icon }

/// <summary>Một "mặt đất" bé có thể đứng lên: taskbar, mép trên cửa sổ, đỉnh icon desktop.</summary>
public sealed class Platform
{
    public PlatKind Kind;
    public long Key;          // ground: chỉ số màn hình, window: hwnd, icon: chỉ số icon
    public double X1, X2, Y;  // đoạn có thể đứng [X1, X2] tại độ cao Y
    public RectD Rect;        // bounds của cửa sổ / icon (để tính độ dời và che khuất)
    public double Width => X2 - X1;
    public double Center => (X1 + X2) / 2;
    public bool Covers(double x, double margin = 0) => x >= X1 + margin && x <= X2 - margin;
    public override string ToString() => $"{Kind}:{Key} [{X1:0}-{X2:0}]@{Y:0}";
}

public sealed class WinInfo
{
    public IntPtr Hwnd;
    public RectD Bounds;
    public bool Maximized;
}

/// <summary>Quét cửa sổ đang mở và icon trên desktop, quy ra platform theo DIP.</summary>
public sealed class World
{
    public double Scale = 1.0;                       // px / DIP
    public readonly List<RectD> WorkAreas = new();   // vùng làm việc từng màn hình (trên taskbar)
    public readonly List<RectD> ScreenBounds = new();
    public int PrimaryIndex;
    public readonly List<Platform> Platforms = new();
    public readonly List<WinInfo> Windows = new();   // thứ tự Z, trên cùng trước
    public readonly List<RectD> Icons = new();
    public int Version;                               // tăng mỗi lần làm mới
    public bool DesktopIconsVisible;

    readonly uint _myPid = (uint)Environment.ProcessId;

    static readonly HashSet<string> IgnoredClasses = new()
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow",
        "Windows.UI.Core.CoreWindow", "TopLevelWindowForOverflowXamlIsland", "Xaml_WindowedPopupClass",
        "tooltips_class32", "SysShadow", "IME", "MSCTFIME UI",
    };

    public RectD PrimaryWork => WorkAreas.Count > 0 ? WorkAreas[PrimaryIndex] : new RectD(0, 0, 1280, 720);

    public RectD VirtualBounds
    {
        get
        {
            if (WorkAreas.Count == 0) return new RectD(0, 0, 1280, 720);
            double l = double.MaxValue, t = double.MaxValue, r = double.MinValue, b = double.MinValue;
            foreach (var w in ScreenBounds) { l = Math.Min(l, w.X); t = Math.Min(t, w.Y); r = Math.Max(r, w.Right); b = Math.Max(b, w.Bottom); }
            return new RectD(l, t, r - l, b - t);
        }
    }

    public void SetScreens(IEnumerable<(RectD work, RectD bounds, bool primary)> screens)
    {
        WorkAreas.Clear(); ScreenBounds.Clear();
        int i = 0;
        foreach (var s in screens)
        {
            WorkAreas.Add(s.work); ScreenBounds.Add(s.bounds);
            if (s.primary) PrimaryIndex = i;
            i++;
        }
    }

    // ------------------------------------------------------------------ quét

    public void ScanWindows()
    {
        Windows.Clear();
        Native.EnumWindows((h, _) =>
        {
            try
            {
                if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
                Native.GetWindowThreadProcessId(h, out uint pid);
                if (pid == _myPid) return true;
                if (Native.DwmGetWindowAttribute(h, Native.DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0) return true;
                long ex = Native.GetExStyle(h);
                if ((ex & Native.WS_EX_TRANSPARENT) != 0) return true;           // overlay xuyên chuột
                if (Native.GetWindowTextLength(h) == 0) return true;
                if ((ex & Native.WS_EX_TOOLWINDOW) != 0) return true;
                if (IgnoredClasses.Contains(Native.ClassName(h))) return true;

                Native.RECT r;
                if (Native.DwmGetWindowAttribute(h, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out r, 16) != 0)
                    Native.GetWindowRect(h, out r);
                if (r.Width < 100 || r.Height < 50) return true;

                Windows.Add(new WinInfo
                {
                    Hwnd = h,
                    Bounds = new RectD(r.Left / Scale, r.Top / Scale, r.Width / Scale, r.Height / Scale),
                    Maximized = Native.IsZoomed(h),
                });
            }
            catch { /* bỏ qua cửa sổ lỗi */ }
            return Windows.Count < 40;
        }, IntPtr.Zero);
    }

    public void ScanIcons()
    {
        Icons.Clear();
        DesktopIconsVisible = false;
        IntPtr lv = FindDesktopListView();
        if (lv == IntPtr.Zero || !Native.IsWindowVisible(lv)) return;
        DesktopIconsVisible = true;

        int count = (int)Native.SendMessage(lv, Native.LVM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero);
        if (count <= 0) return;
        count = Math.Min(count, 300);

        Native.GetWindowThreadProcessId(lv, out uint pid);
        IntPtr proc = Native.OpenProcess(Native.PROCESS_VM_OPERATION | Native.PROCESS_VM_READ | Native.PROCESS_VM_WRITE, false, pid);
        if (proc == IntPtr.Zero) return;
        IntPtr mem = IntPtr.Zero;
        try
        {
            mem = Native.VirtualAllocEx(proc, IntPtr.Zero, (UIntPtr)64, Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_READWRITE);
            if (mem == IntPtr.Zero) return;
            for (int i = 0; i < count; i++)
            {
                var rc = new Native.RECT { Left = Native.LVIR_ICON };
                Native.WriteProcessMemory(proc, mem, ref rc, (IntPtr)16, out _);
                if (Native.SendMessage(lv, Native.LVM_GETITEMRECT, (IntPtr)i, mem) == IntPtr.Zero) continue;
                if (!Native.ReadProcessMemory(proc, mem, out rc, (IntPtr)16, out _)) continue;
                var tl = new Native.POINT { X = rc.Left, Y = rc.Top };
                var br = new Native.POINT { X = rc.Right, Y = rc.Bottom };
                Native.ClientToScreen(lv, ref tl);
                Native.ClientToScreen(lv, ref br);
                if (br.X - tl.X < 8) continue;
                Icons.Add(new RectD(tl.X / Scale, tl.Y / Scale, (br.X - tl.X) / Scale, (br.Y - tl.Y) / Scale));
            }
        }
        catch { /* explorer có thể vừa khởi động lại */ }
        finally
        {
            if (mem != IntPtr.Zero) Native.VirtualFreeEx(proc, mem, UIntPtr.Zero, Native.MEM_RELEASE);
            Native.CloseHandle(proc);
        }
    }

    static IntPtr FindDesktopListView()
    {
        IntPtr progman = Native.FindWindow("Progman", null);
        IntPtr defView = Native.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (defView == IntPtr.Zero)
        {
            IntPtr w = IntPtr.Zero;
            while ((w = Native.FindWindowEx(IntPtr.Zero, w, "WorkerW", null)) != IntPtr.Zero)
            {
                defView = Native.FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (defView != IntPtr.Zero) break;
            }
        }
        return defView == IntPtr.Zero ? IntPtr.Zero : Native.FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
    }

    // ------------------------------------------------------------------ dựng platform

    public void Rebuild(bool useWindows, bool useIcons)
    {
        Platforms.Clear();
        for (int i = 0; i < WorkAreas.Count; i++)
        {
            var w = WorkAreas[i];
            Platforms.Add(new Platform { Kind = PlatKind.Ground, Key = i, X1 = w.X, X2 = w.Right, Y = w.Bottom, Rect = w });
        }

        if (useWindows)
        {
            for (int k = 0; k < Windows.Count; k++)
            {
                var win = Windows[k];
                if (win.Maximized) continue;
                var b = win.Bounds;
                var work = WorkAreaAt(b.CenterX);
                if (b.Y < work.Y + 110 || b.Y > work.Bottom - 40) continue;   // không đủ chỗ phía trên
                // trừ đi phần mép trên bị cửa sổ cao hơn che
                var segs = new List<(double a, double b)> { (b.X + 8, b.Right - 8) };
                for (int j = 0; j < k; j++)
                {
                    var o = Windows[j].Bounds;
                    if (o.Y <= b.Y + 2 && o.Bottom >= b.Y - 2) segs = Subtract(segs, o.X, o.Right);
                    if (segs.Count == 0) break;
                }
                foreach (var s in segs)
                    if (s.b - s.a >= 70)
                        Platforms.Add(new Platform { Kind = PlatKind.Window, Key = win.Hwnd.ToInt64(), X1 = s.a, X2 = s.b, Y = b.Y, Rect = b });
            }
        }

        if (useIcons)
        {
            for (int i = 0; i < Icons.Count; i++)
            {
                var ic = Icons[i];
                if (!IsUncovered(ic)) continue;
                var work = WorkAreaAt(ic.CenterX);
                if (ic.Y < work.Y + 110) continue;
                Platforms.Add(new Platform { Kind = PlatKind.Icon, Key = i, X1 = ic.X, X2 = ic.Right, Y = ic.Y + 2, Rect = ic });
            }
        }
        Version++;
    }

    static List<(double a, double b)> Subtract(List<(double a, double b)> segs, double x1, double x2)
    {
        var res = new List<(double a, double b)>();
        foreach (var s in segs)
        {
            if (x2 <= s.a || x1 >= s.b) { res.Add(s); continue; }
            if (x1 > s.a) res.Add((s.a, x1));
            if (x2 < s.b) res.Add((x2, s.b));
        }
        return res;
    }

    /// <summary>Icon không bị cửa sổ nào che (desktop đang hiện ở chỗ đó).</summary>
    public bool IsUncovered(RectD r)
    {
        foreach (var w in Windows)
        {
            var b = w.Bounds;
            if (b.Contains(r.CenterX, r.CenterY) || b.Contains(r.CenterX, r.Y + 2)) return false;
        }
        return true;
    }

    public List<Platform> VisibleIcons()
    {
        var list = new List<Platform>();
        foreach (var p in Platforms) if (p.Kind == PlatKind.Icon) list.Add(p);
        return list;
    }

    // ------------------------------------------------------------------ truy vấn

    public int ScreenIndexAt(double x)
    {
        int best = PrimaryIndex; double bestD = double.MaxValue;
        for (int i = 0; i < WorkAreas.Count; i++)
        {
            var w = WorkAreas[i];
            double d = x < w.X ? w.X - x : x > w.Right ? x - w.Right : 0;
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    public RectD WorkAreaAt(double x) => WorkAreas.Count == 0 ? new RectD(0, 0, 1280, 720) : WorkAreas[ScreenIndexAt(x)];

    public Platform GroundAt(double x)
    {
        int idx = ScreenIndexAt(x);
        foreach (var p in Platforms) if (p.Kind == PlatKind.Ground && p.Key == idx) return p;
        var w = WorkAreaAt(x);
        return new Platform { Kind = PlatKind.Ground, Key = idx, X1 = w.X, X2 = w.Right, Y = w.Bottom, Rect = w };
    }

    /// <summary>Tìm lại platform cùng loại/khoá. Trả về null nếu đã biến mất.</summary>
    public Platform? FindAny(PlatKind kind, long key)
    {
        foreach (var p in Platforms)
            if (p.Kind == kind && p.Key == key) return p;
        return null;
    }

    public Platform? FindSegment(PlatKind kind, long key, double x, double margin)
    {
        foreach (var p in Platforms)
            if (p.Kind == kind && p.Key == key && p.Covers(x, margin)) return p;
        return null;
    }

    /// <summary>Platform đầu tiên bé chạm vào khi rơi từ y0 xuống y1 tại hoành độ x.</summary>
    public Platform? Landing(double x, double y0, double y1)
    {
        Platform? best = null;
        foreach (var p in Platforms)
        {
            if (!p.Covers(x, p.Kind == PlatKind.Ground ? 0 : 6)) continue;
            if (p.Y >= y0 - 0.5 && p.Y <= y1 && (best == null || p.Y < best.Y)) best = p;
        }
        return best;
    }

    public string Describe()
    {
        var sb = new StringBuilder();
        foreach (var p in Platforms) sb.AppendLine(p.ToString());
        return sb.ToString();
    }
}
