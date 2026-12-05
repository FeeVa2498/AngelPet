using System;
using System.Collections.Generic;
using AngelPet.Core;
using AngelPet.Visual;

namespace AngelPet.Logic;

/// <summary>Trạng thái hình ảnh do hành vi hiện tại điều khiển (reset khi đổi hành vi).</summary>
public sealed class AnimState
{
    public string Pose = "stand";
    public int Gait;               // 0 đứng, 1 đi, 2 chạy
    public double Wag = 0.3;       // 0..1 mức vẫy đuôi
    public int Flap;               // 0 cánh nghỉ, 1 vỗ nhẹ, 2 vỗ mạnh
    public bool Look = true;       // nhìn theo chuột
    public string? Eyes, Mouth;
    public double Shake;           // giây còn lại của lắc mình
    public bool Spin, Dig, Scratch, Chomp, Lap, Wiggle, Wave, Sleeping, EarsDown;
    public double Tilt;            // nghiêng đầu (độ)
    public RectD? ClipExclude;     // ẩn phần nằm sau vùng này (trốn sau icon)
    public double? LookAtX, LookAtY;
}

/// <summary>Con pet: vị trí, vật lý, điều hướng, animation. Hành vi nằm trong Pet.Behaviors.cs.</summary>
public sealed partial class Pet
{
    readonly Game G;
    SaveData S => G.S;
    World W => G.World;
    readonly Random R = new();

    public double X, Y;                // vị trí chân (toạ độ thế giới, DIP)
    public int Facing = 1;
    public Platform? On;               // đang đứng trên đâu (null = đang bay/rơi)
    double _relX;
    int _seenVersion = -1;

    public double Time;
    double Dt;
    public AnimState A = new();
    IEnumerator<object?>? _routine;
    public int Prio;
    public string Activity = "";
    readonly Dictionary<string, double> _cooldowns = new();

    // animation
    double _walkPhase, _blinkTimer = 3, _blinkLeft, _lookRot, _squash, _earTwitch, _chompT;
    double _lastPetTime = -10, _petAccum;
    public double Size => S.Size;
    public bool Grounded => On != null;
    public bool InHouse;
    public bool HouseClip;             // đang chui vào/ra nhà: che phần thân sau tường

    public const double Gravity = 1900;

    public Pet(Game g) { G = g; }

    public void Place(double x, Platform p)
    {
        X = x; Y = p.Y; On = p; _seenVersion = -1;
    }

    // ================================================================ vòng lặp

    public void Tick(double dt)
    {
        Dt = dt;
        Time += dt;
        UpdateNeeds(dt);
        Revalidate();
        AutoReactions();

        if (_routine == null || !_routine.MoveNext())
        {
            _routine = null;
            Prio = 0;
            Activity = "";
            ChooseAutonomous();
        }

        if (On != null && On.Kind != PlatKind.Ground) _relX = X - On.Rect.X;
        if (_squash > 0) _squash = Math.Max(0, _squash - dt * 3.5);
    }

    public bool CanStart(int prio) => _routine == null || prio >= Prio;

    /// <summary>Dừng hành vi tự do hiện tại để chọn lại ngay (vd. khi bạn rời máy).</summary>
    public void Nudge()
    {
        if (Prio > 0 || _routine == null) return;
        var old = _routine;
        _routine = null;
        old.Dispose();
    }

    public void Start(IEnumerable<object?> routine, int prio, string name)
    {
        var old = _routine;
        _routine = null;
        old?.Dispose();
        A = new AnimState();
        // đang nằm trong nhà mà làm việc khác thì phải bước ra trước
        if (InHouse && prio < 4) routine = Concat(ExitHouse(), routine);
        if (prio >= 4) InHouse = false;
        HouseClip = InHouse;   // bị ngắt giữa chừng khi đang chui ra/vào thì bỏ che
        _routine = routine.GetEnumerator();
        Prio = prio;
        Activity = name;
    }

    static IEnumerable<object?> Concat(IEnumerable<object?> a, IEnumerable<object?> b)
    {
        foreach (var x in a) yield return x;
        foreach (var x in b) yield return x;
    }

    bool Ready(string key, double cooldown)
    {
        if (_cooldowns.TryGetValue(key, out double t) && Time - t < cooldown) return false;
        _cooldowns[key] = Time;
        return true;
    }

    // ================================================================ nhu cầu

    void UpdateNeeds(double dt)
    {
        double m = dt / 60.0;
        S.Hunger -= 0.85 * m;
        S.Thirst -= 1.0 * m;
        if (A.Sleeping) S.Energy += 4.5 * m;
        else S.Energy -= (G.Night ? 1.1 : 0.55) * m + (A.Gait == 2 ? 1.8 * m : 0);
        double sad = (S.Hunger < 25 ? 0.4 : 0) + (S.Thirst < 25 ? 0.4 : 0);
        S.Happy -= (0.4 + sad) * m;
        // bé là thiên thần: không bao giờ ốm hay biến mất, chỉ hơi buồn thôi
        S.Hunger = Math.Max(S.Hunger, 5); S.Thirst = Math.Max(S.Thirst, 5);
        S.Energy = Math.Clamp(S.Energy, 5, 100); S.Happy = Math.Clamp(S.Happy, 10, 100);
        S.Clamp();
    }

    // ================================================================ platform

    void Revalidate()
    {
        if (On == null || W.Version == _seenVersion) return;
        _seenVersion = W.Version;

        if (On.Kind == PlatKind.Ground)
        {
            var g = W.GroundAt(X);
            On = g;
            X = Math.Clamp(X, g.X1 + 20, g.X2 - 20);
            if (g.Y > Y + 1) StartFall();
            else Y = g.Y;
            return;
        }

        var any = W.FindAny(On.Kind, On.Key);
        if (any == null) { StartFall(); return; }
        double nx = any.Rect.X + _relX;
        var seg = W.FindSegment(On.Kind, On.Key, nx, 2);
        X = nx;
        if (seg == null) { StartFall(); return; }
        Y = seg.Y;
        On = seg;
    }

    void StartFall()
    {
        On = null;
        if (Prio >= 5) return;
        Start(Fall(0, 0), 4, "fall");
    }

    Platform Refresh(Platform p)
    {
        if (p.Kind == PlatKind.Ground) return W.GroundAt(p.Center);
        return W.FindSegment(p.Kind, p.Key, p.Center, 0) ?? W.FindAny(p.Kind, p.Key) ?? W.GroundAt(p.Center);
    }

    static bool Same(Platform a, Platform b) =>
        a.Kind == b.Kind && a.Key == b.Key && Math.Abs(a.Y - b.Y) < 1.5 && Math.Abs(a.X1 - b.X1) < 1.5;

    double Margin(Platform p) => p.Kind == PlatKind.Ground ? 40 * Size : p.Kind == PlatKind.Icon ? 4 : 18;

    // ================================================================ di chuyển cơ bản

    IEnumerable<object?> Wait(double seconds)
    {
        double t = 0;
        while (t < seconds) { t += Dt; yield return null; }
    }

    IEnumerable<object?> WalkTo(double tx, double speed = 75, int gait = 1)
    {
        A.Gait = gait;
        while (On != null)
        {
            double m = Margin(On);
            double lo = On.X1 + m, hi = On.X2 - m;
            if (hi < lo) lo = hi = On.Center;
            double target = Math.Clamp(tx, lo, hi);
            double d = target - X;
            if (Math.Abs(d) < 1.5) break;
            Facing = d > 0 ? 1 : -1;
            X += Math.Sign(d) * Math.Min(Math.Abs(d), speed * Dt);
            yield return null;
        }
        A.Gait = 0;
    }

    IEnumerable<object?> HopTo(double tx, double ty, Platform? land, bool fly = false)
    {
        double x0 = X, y0 = Y, dx = tx - x0, dy = ty - y0;
        double rise = Math.Max(0, -dy);
        bool wings = fly || rise > 130 || Math.Abs(dx) > 420;
        double dur = 0.32 + Math.Abs(dx) / 700 + rise / 520 + Math.Max(0, dy) / 1100 + (wings ? 0.25 : 0);
        double h = 24 + rise * 0.22 + Math.Abs(dx) * 0.07;
        if (Math.Abs(dx) > 2) Facing = dx > 0 ? 1 : -1;

        string prevPose = A.Pose;
        A.Gait = 0;
        A.Pose = "pounce";
        foreach (var _ in Wait(0.12)) yield return null;

        On = null;
        A.Pose = "jump";
        A.Flap = wings ? 2 : 1;
        double t = 0;
        while (t < 1)
        {
            t = Math.Min(1, t + Dt / dur);
            X = x0 + dx * t;
            Y = y0 + dy * t - 4 * h * t * (1 - t);
            yield return null;
        }
        X = tx; Y = ty;
        On = land ?? W.GroundAt(tx);
        _seenVersion = -1;
        A.Flap = 0;
        A.Pose = prevPose == "pounce" || prevPose == "jump" ? "stand" : prevPose;
        _squash = 1;
    }

    /// <summary>Đi tới hoành độ tx trên platform đích (mặc định: mặt đất). Tự nhảy lên/xuống nếu cần.</summary>
    IEnumerable<object?> GoTo(double tx, Platform? target = null, bool run = false)
    {
        target ??= W.GroundAt(tx);
        double speed = run ? 230 : 80;
        int gait = run ? 2 : 1;
        for (int guard = 0; guard < 6 && On != null; guard++)
        {
            target = Refresh(target);
            if (Same(On, target))
            {
                foreach (var _ in WalkTo(tx, speed, gait)) yield return null;
                yield break;
            }
            double tm = Margin(target);
            double landX = Math.Clamp(tx, target.X1 + tm, Math.Max(target.X1 + tm, target.X2 - tm));
            double om = Margin(On);
            double dir = Math.Sign(landX - X);
            double launch = Math.Clamp(landX - dir * 70, On.X1 + om, Math.Max(On.X1 + om, On.X2 - om));
            foreach (var _ in WalkTo(launch, speed, gait)) yield return null;
            if (On == null) yield break;
            target = Refresh(target);
            landX = Math.Clamp(tx, target.X1 + tm, Math.Max(target.X1 + tm, target.X2 - tm));
            foreach (var _ in HopTo(landX, target.Y, target)) yield return null;
        }
    }

    IEnumerable<object?> GoToGround(double tx, bool run = false)
    {
        foreach (var _ in GoTo(tx, W.GroundAt(tx), run)) yield return null;
    }

    IEnumerable<object?> FlyTo(double tx, double ty)
    {
        On = null;
        A.Flap = 2; A.Pose = "jump"; A.Gait = 0;
        double x0 = X, y0 = Y;
        double dist = Math.Sqrt((tx - x0) * (tx - x0) + (ty - y0) * (ty - y0));
        double dur = 0.5 + dist / 420;
        if (Math.Abs(tx - x0) > 3) Facing = tx > x0 ? 1 : -1;
        double t = 0;
        while (t < 1)
        {
            t = Math.Min(1, t + Dt / dur);
            double e = t * t * (3 - 2 * t);
            X = x0 + (tx - x0) * e;
            Y = y0 + (ty - y0) * e - Math.Sin(t * Math.PI) * 30;
            yield return null;
        }
    }

    /// <summary>Rơi tự do (sau khi bị thả/ném hoặc chỗ đứng biến mất). Rơi cao sẽ có đệm đỡ.</summary>
    IEnumerable<object?> Fall(double vx, double vy)
    {
        On = null;
        A.Pose = "fall"; A.Flap = 2; A.Look = false;
        var vb = W.VirtualBounds;
        var ground = W.GroundAt(X);
        double height = ground.Y - Y;

        bool cushion = false;
        double cushionX = 0;
        if (height > 220)
        {
            double h = Math.Max(0, height);
            double t = (-vy + Math.Sqrt(vy * vy + 2 * Gravity * h)) / Gravity;
            cushionX = X + vx * t * 0.7;
            var wa = W.WorkAreaAt(cushionX);
            cushionX = Math.Clamp(cushionX, wa.X + 80, wa.Right - 80);
            var landWa = W.WorkAreaAt(cushionX);
            G.SpawnCushion(cushionX, landWa.Bottom);
            cushion = true;
        }

        int bounces = 0;
        try
        {
        while (true)
        {
            // khi rơi xa trên đệm: hơi lượn về phía đệm cho chắc
            if (cushion && bounces == 0 && vy > 0)
                vx += (cushionX - X) * 2.2 * Dt;

            vy = Math.Min(vy + Gravity * Dt, 1250);
            vx *= 1 - 0.5 * Dt;
            double nx = X + vx * Dt, ny = Y + vy * Dt;

            var wa = W.WorkAreaAt(nx);
            if (nx < vb.X + 30) { nx = vb.X + 30; vx = Math.Abs(vx) * 0.4; }
            if (nx > vb.Right - 30) { nx = vb.Right - 30; vx = -Math.Abs(vx) * 0.4; }
            if (ny < wa.Y + 130 && vy < 0) { ny = wa.Y + 130; vy = 0; }

            Platform? land = vy > 0 ? W.Landing(nx, Y, ny) : null;
            X = nx;
            if (land != null)
            {
                Y = land.Y;
                bool onCushion = cushion && land.Kind == PlatKind.Ground && Math.Abs(X - cushionX) < 95;
                if (onCushion && bounces < 2)
                {
                    bounces++;
                    G.CushionBounce();
                    vy = bounces == 1 ? -430 : -190;
                    vx *= 0.3;
                    Y -= 1;
                    if (bounces == 1) { G.Play("boing"); A.Eyes = "happy"; }
                    yield return null;
                    continue;
                }
                On = land;
                _seenVersion = -1;
                break;
            }
            Y = ny;
            if (Y > vb.Bottom + 300) { var g = W.GroundAt(X); X = g.Center; Y = g.Y; On = g; break; }
            A.Pose = vy < 0 ? "jump" : "fall";
            yield return null;
        }
        }
        finally
        {
            // bị chộp lên giữa chừng thì đệm cũng tự biến mất
            if (cushion) G.ReleaseCushion(0.8, onlyIfPinned: true);
        }

        _squash = 1;
        A.Flap = 0;
        A.Pose = "stand";
        A.Look = true;
        if (cushion)
        {
            G.ReleaseCushion(1.4);
            Say(Lines.Pick(S.Name, Lines.Cushion));
            A.Eyes = "happy"; A.Wag = 0.8;
        }
        foreach (var _ in Wait(0.5)) yield return null;
    }

    // ================================================================ tương tác của người dùng

    /// <summary>Người dùng nhấn chuột lên pet: bắt đầu cầm lên (hoặc là một cú "boop" nếu không kéo).</summary>
    public void BeginHold()
    {
        double gx = G.CursorX - X, gy = G.CursorY - Y;
        Start(Held(gx, gy), 5, "held");
    }

    IEnumerable<object?> Held(double grabDx, double grabDy)
    {
        var prevOn = On;
        double startX = X, startY = Y, startT = Time;
        double sx = G.CursorX, sy = G.CursorY;
        bool moved = false;
        var hist = new List<(double t, double x, double y)>();
        if (InHouse) InHouse = false;

        while (Native.IsKeyDown(Native.VK_LBUTTON))
        {
            if (!moved && (Math.Abs(G.CursorX - sx) > 6 || Math.Abs(G.CursorY - sy) > 6)) moved = true;
            if (moved)
            {
                On = null;
                A.Pose = "held"; A.Flap = 1; A.Look = false; A.Wag = 0.7;
                X = G.CursorX - grabDx;
                Y = G.CursorY - grabDy;
                hist.Add((Time, X, Y));
                while (hist.Count > 2 && Time - hist[0].t > 0.1) hist.RemoveAt(0);
            }
            yield return null;
            if (Time - startT > 30) break;
        }

        if (!moved)
        {
            // chỉ là cú nhấp: bé sủa và nhảy lên vui vẻ
            On = prevOn; X = startX; Y = startY;
            foreach (var _ in Boop()) yield return null;
            yield break;
        }

        double vx = 0, vy = 0;
        if (hist.Count >= 2)
        {
            var a = hist[0]; var b = hist[^1];
            double dtt = Math.Max(0.016, b.t - a.t);
            vx = Math.Clamp((b.x - a.x) / dtt, -1600, 1600);
            vy = Math.Clamp((b.y - a.y) / dtt, -1600, 1600);
        }
        foreach (var _ in Fall(vx, vy)) yield return null;
    }

    public void OnHover(double wx, double wy)
    {
        if (On == null || Prio >= 3) return;
        _petAccum += 1;
        if (_petAccum > 14)
        {
            _lastPetTime = Time;
            if (Activity != "petted" && CanStart(2)) Start(Petted(), 2, "petted");
        }
    }

    public void OnRightClick()
    {
        if (On == null || !CanStart(2)) return;
        Start(Trick(), 2, "trick");
    }

    public void OnFiles(string[] files)
    {
        if (On == null || !CanStart(2)) return;
        Start(SniffFiles(files), 2, "files");
    }

    public void OnDownload(string name)
    {
        if (On == null || !CanStart(2) || A.Sleeping) return;
        Start(HeadTilt($"Huh? A new file: {name}"), 2, "tilt");
    }

    // ================================================================ phản xạ tự động

    void AutoReactions()
    {
        _petAccum = Math.Max(0, _petAccum - Dt * 10);
        if (On == null || Prio >= 1 || A.Sleeping) return;

        // vồ chuột khi chuột lướt nhanh sát bé
        double hx = X + 40 * Facing * Size, hy = Y - 50 * Size;
        double dx = G.CursorX - hx, dy = G.CursorY - hy;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist < 150 && G.CursorSpeed > 1300 && Ready("pounce", 7))
        {
            Start(Pounce(), 1, "pounce");
            return;
        }
        // chuột ở phía sau gần đó: quay lại nhìn
        if (A.Look && A.Gait == 0 && dist < 260 && Math.Sign(dx) != Facing && Math.Abs(dx) > 50 && Ready("turn", 2.5))
            Facing = -Facing;
    }

    // ================================================================ animation

    public void Animate(DogRig rig, double dt)
    {
        rig.Coat = G.Winter;
        rig.Hat = G.Birthday;
        rig.EyesOverride = A.Eyes;
        rig.MouthOverride = A.Mouth;

        // đi / chạy
        if (A.Gait > 0)
        {
            double amp = A.Gait == 2 ? 38 : 22;
            _walkPhase += dt * (A.Gait == 2 ? 17 : 9.5);
            double s = Math.Sin(_walkPhase);
            rig.AddRot("legFN", s * amp); rig.AddRot("legBF", s * amp);
            rig.AddRot("legFF", -s * amp); rig.AddRot("legBN", -s * amp);
            rig.AddPos("body", 0, -Math.Abs(s) * (A.Gait == 2 ? 3.5 : 1.5));
            rig.AddPos("head", 0, -Math.Abs(Math.Cos(_walkPhase)) * (A.Gait == 2 ? 3 : 1.2));
            if (A.Gait == 2) rig.AddRot("body", Math.Sin(_walkPhase * 2) * 3);
        }

        // thở
        double br = A.Sleeping ? 1.6 : 2.6, ba = A.Sleeping ? 0.03 : 0.012;
        rig.MulScale("body", 1, 1 + ba * Math.Sin(Time * br));

        // đuôi
        double wagAmp = 5 + 24 * A.Wag, wagFreq = 5 + 13 * A.Wag;
        if (A.Sleeping) { wagAmp = 2; wagFreq = 1.5; }
        rig.AddRot("tail", Math.Sin(Time * wagFreq) * wagAmp);

        // cánh
        if (A.Flap == 2) { rig.AddRot("wingN", Math.Sin(Time * 19) * 30 - 8); rig.AddRot("wingF", Math.Sin(Time * 19 + 0.3) * 26 - 8); }
        else if (A.Flap == 1) { rig.AddRot("wingN", Math.Sin(Time * 10) * 16); rig.AddRot("wingF", Math.Sin(Time * 10 + 0.3) * 14); }
        else { rig.AddRot("wingN", Math.Sin(Time * 1.7) * 3); rig.AddRot("wingF", Math.Sin(Time * 1.7 + 0.5) * 3); }

        // halo bồng bềnh
        rig.AddPos("halo", 0, Math.Sin(Time * 2.2) * 1.6);

        // nhìn theo chuột
        double targetLook = 0;
        if (A.Look && !A.Sleeping)
        {
            double lx = A.LookAtX ?? G.CursorX, ly = A.LookAtY ?? G.CursorY;
            double hx = X + 30 * Facing * Size, hy = Y - 60 * Size;
            double ldx = (lx - hx) * Facing, ldy = ly - hy;
            if (ldx > 10 && Math.Sqrt(ldx * ldx + ldy * ldy) < 700)
                targetLook = Math.Clamp(Math.Atan2(ldy, ldx) * 180 / Math.PI, -28, 22);
        }
        _lookRot += (targetLook - _lookRot) * Math.Min(1, dt * 6);
        rig.AddRot("head", _lookRot + A.Tilt);

        // tai
        if (A.EarsDown || S.Happy < 30) { rig.AddRot("earN", -24); rig.AddRot("earF", -24); }
        _earTwitch -= dt;
        if (_earTwitch < -R.Next(3, 9)) _earTwitch = 0.15;
        if (_earTwitch > 0) rig.AddRot("earN", -12);

        // chớp mắt
        _blinkTimer -= dt;
        if (_blinkTimer <= 0) { _blinkLeft = 0.13; _blinkTimer = 2.5 + R.NextDouble() * 3.5; }
        bool blink = false;
        if (_blinkLeft > 0) { _blinkLeft -= dt; blink = true; }

        // các động tác đặc biệt
        if (A.Shake > 0)
        {
            A.Shake -= dt;
            rig.AddRot("root", Math.Sin(Time * 48) * 9 * Math.Min(1, A.Shake * 2));
            rig.AddRot("head", Math.Sin(Time * 48 + 1) * 10);
            rig.AddRot("earN", Math.Sin(Time * 48) * 20); rig.AddRot("earF", Math.Sin(Time * 48 + 1) * 20);
        }
        if (A.Spin) rig.AddPos("root", 0, -Math.Abs(Math.Sin(Time * 16)) * 7);
        if (A.Dig)
        {
            rig.AddRot("legFN", Math.Sin(Time * 26) * 32);
            rig.AddRot("legFF", -Math.Sin(Time * 26) * 32);
        }
        if (A.Scratch)
        {
            rig.AddRot("legBN", Math.Sin(Time * 32) * 14);
            rig.AddRot("head", Math.Sin(Time * 32) * 2.5);
        }
        if (A.Wiggle)
        {
            rig.AddRot("legFN", Math.Sin(Time * 9) * 18); rig.AddRot("legFF", Math.Sin(Time * 9 + 1) * 18);
            rig.AddRot("legBN", Math.Sin(Time * 9 + 2) * 18); rig.AddRot("legBF", Math.Sin(Time * 9 + 3) * 18);
            rig.AddRot("root", Math.Sin(Time * 4.5) * 4);
        }
        if (A.Wave) rig.AddRot("legFN", -95 + Math.Sin(Time * 9) * 15);
        if (A.Chomp || A.Lap)
        {
            _chompT += dt;
            double period = A.Lap ? 0.16 : 0.22;
            bool open = (_chompT % period) < period / 2;
            rig.MouthOverride = open ? (A.Lap ? "tongue" : "open") : "closed";
            rig.AddPos("head", 0, open ? 1.5 : 0);
        }

        // nhún khi tiếp đất
        if (_squash > 0)
        {
            double k = Math.Sin(_squash * Math.PI);
            rig.MulScale("root", 1 + 0.12 * k, 1 - 0.14 * k);
            rig.AddPos("root", 0, 30 * 0.14 * k);
        }

        rig.Update(A.Pose, dt, blink);
    }

    public void Say(string text, double seconds = 3.5) => G.PW.Say(text, seconds);
}
