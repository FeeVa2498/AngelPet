using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Media;
using AngelPet.Core;
using AngelPet.Visual;
using AngelPet.Windows;

namespace AngelPet.Logic;

public enum BallState { Resting, Flying, Held, Carried }
public enum TreatPhase { Bag, Falling, Ground }

public sealed class BallProp
{
    public PropWindow Win = null!;
    public double X, Y, Vx, Vy, Angle;
    public BallState State;
    public bool NearPet;
    public readonly List<(double t, double x, double y)> Hist = new();
}

public sealed class TreatProp
{
    public PropWindow Bag = null!;
    public PropWindow? Bone;
    public double X, Y, Vy, Age;
    public TreatPhase Phase;
}

/// <summary>Điều phối toàn bộ: các cửa sổ, vòng lặp, đồ vật, thời gian, âm thanh.</summary>
public sealed class Game
{
    public readonly SaveData S;
    public readonly World World = new();
    public PetWindow PW = null!;
    public HouseWindow House = null!;
    public Pet Pet = null!;
    public BallProp? Ball;
    public TreatProp? Treat;

    public double CursorX, CursorY, CursorSpeed;
    double _prevCx = double.NaN, _prevCy;
    public bool UserAway, Night, Morning, Winter, Birthday;
    public UpdateInfo? Update;
    bool _updating;
    double _tUpdate = 15;

    PropWindow? _cushion;
    double _cushionX, _cushionY, _cushionLife, _cushionPop, _cushionSquash;

    readonly Stopwatch _clock = Stopwatch.StartNew();
    double _last, _now;
    int _errors;
    double _tWin, _tIcons, _tScreens, _tZ, _tSave, _tDate, _tFull, _tTray;
    bool _lmbPrev = true;
    bool _userHidden, _fullscreenHidden;
    string _today = "";
    bool _birthdayAnnounced;
    double _lastNightMsg = -9999;

    readonly Dictionary<string, SoundPlayer> _sounds = new();
    readonly Dictionary<string, double> _soundLast = new();
    Tray? _tray;
    FileSystemWatcher? _watcher;

    public Game(SaveData s) { S = s; }

    // ================================================================ khởi động

    public void Start()
    {
        World.Scale = Native.SystemScale();
        RefreshScreens();
        SafeScan(true);

        House = new HouseWindow();
        House.SetName(S.Name);
        House.Show();
        House.Place(World.PrimaryWork, World.Scale);
        House.MenuChosen += OnMenu;
        House.HouseClicked += () =>
        {
            if (House.MenuOpen) House.CloseMenu();
            else { House.OpenMenu(Birthday && House.CakeVisible, Update != null); Play("pop"); }
        };

        PW = new PetWindow();
        PW.Show();
        Pet = new Pet(this);
        var ground = World.GroundAt(House.DoorX - 220);
        Pet.Place(House.DoorX - 220, ground);
        Pet.Facing = -1;

        PW.PetPressed += _ => Pet.BeginHold();
        PW.PetRightClicked += () => Pet.OnRightClick();
        PW.PetHovered += p => { if (!Native.IsKeyDown(Native.VK_LBUTTON)) Pet.OnHover(p.X, p.Y); };
        PW.FilesDropped += files => Pet.OnFiles(files);

        LoadSounds();
        ApplyOfflineTime();
        CheckDate();
        _tray = new Tray(this);
        StartWatcher();

        if (!Birthday)
            Pet.Start(Pet.SayHello(Lines.Pick(S.Name, Winter ? Lines.Coat : Lines.Hello)), 1, "hello");
        CompositionTarget.Rendering += OnRendering;
    }

    void ApplyOfflineTime()
    {
        double minutes = Math.Clamp((DateTime.Now - S.LastSaved).TotalMinutes, 0, 8 * 60);
        S.Hunger = Math.Max(Math.Min(S.Hunger, 40), S.Hunger - minutes * 0.4);
        S.Thirst = Math.Max(Math.Min(S.Thirst, 40), S.Thirst - minutes * 0.5);
        S.Energy = Math.Min(100, S.Energy + minutes * 0.5);
        S.Happy = Math.Max(Math.Min(S.Happy, 50), S.Happy - minutes * 0.2);
        S.Clamp();
    }

    void RefreshScreens()
    {
        var list = new List<(RectD, RectD, bool)>();
        double sc = World.Scale;
        foreach (var s in System.Windows.Forms.Screen.AllScreens)
        {
            var w = s.WorkingArea; var b = s.Bounds;
            list.Add((new RectD(w.X / sc, w.Y / sc, w.Width / sc, w.Height / sc),
                      new RectD(b.X / sc, b.Y / sc, b.Width / sc, b.Height / sc), s.Primary));
        }
        World.SetScreens(list);
    }

    void SafeScan(bool icons)
    {
        try
        {
            World.ScanWindows();
            if (icons) World.ScanIcons();
            World.Rebuild(S.WalkOnWindows, S.PlayWithIcons);
        }
        catch (Exception ex) { SaveStore.Log("Scan: " + ex.Message); }
    }

    void StartWatcher()
    {
        try
        {
            var dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (!Directory.Exists(dl)) return;
            _watcher = new FileSystemWatcher(dl) { NotifyFilter = NotifyFilters.FileName, EnableRaisingEvents = true };
            void Report(string? name)
            {
                if (string.IsNullOrEmpty(name)) return;
                var ext = Path.GetExtension(name).ToLowerInvariant();
                if (ext is ".crdownload" or ".part" or ".tmp" or ".partial") return;
                PW.Dispatcher.BeginInvoke(new Action(() => Pet.OnDownload(name)));
            }
            _watcher.Created += (_, e) => Report(e.Name);
            _watcher.Renamed += (_, e) => Report(e.Name);
        }
        catch (Exception ex) { SaveStore.Log("Watcher: " + ex.Message); }
    }

    // ================================================================ âm thanh

    void LoadSounds()
    {
        void Add(string key, byte[] wav)
        {
            try
            {
                var p = new SoundPlayer(new MemoryStream(wav));
                p.Load();
                _sounds[key] = p;
            }
            catch { }
        }
        Add("bark", SoundSynth.Bark());
        Add("jingle", SoundSynth.Jingle());
        Add("boing", SoundSynth.Boing());
        Add("pop", SoundSynth.Pop());
        Add("chomp", SoundSynth.Chomp());
        Add("sparkle", SoundSynth.Sparkle());
        Add("whine", SoundSynth.Whine());
    }

    public void Play(string key)
    {
        if (S.Muted || !_sounds.TryGetValue(key, out var p)) return;
        if (_soundLast.TryGetValue(key, out double t) && _now - t < 0.15) return;
        _soundLast[key] = _now;
        try { p.Play(); } catch { }
    }

    // ================================================================ vòng lặp

    void OnRendering(object? sender, EventArgs e)
    {
        _now = _clock.Elapsed.TotalSeconds;
        double dt = _now - _last;
        if (dt < 1.0 / 62) return;
        _last = _now;
        dt = Math.Min(dt, 0.05);
        try { Frame(dt); }
        catch (Exception ex) { if (_errors++ < 20) SaveStore.Log("Frame: " + ex); }
    }

    void Frame(double dt)
    {
        PollCursor(dt);

        if ((_tScreens -= dt) <= 0)
        {
            _tScreens = 5;
            World.Scale = Native.SystemScale();
            RefreshScreens();
            House.Place(World.PrimaryWork, World.Scale);
        }
        if ((_tWin -= dt) <= 0)
        {
            // bé đang đứng trên cửa sổ thì quét nhanh hơn để bé đi theo khi bạn kéo cửa sổ
            _tWin = Pet.On != null && Pet.On.Kind == PlatKind.Window ? 0.06 : 0.25;
            bool icons = (_tIcons -= _tWin) <= 0;
            if (icons) _tIcons = 2.5;
            SafeScan(icons);
        }

        // người dùng rời máy / quay lại
        double idle = Native.IdleSeconds();
        if (!UserAway && idle > 300) { UserAway = true; Pet.Nudge(); }
        else if (UserAway && idle < 2) { UserAway = false; Pet.StartGreet(); }

        Pet.Tick(dt);
        UpdateBall(dt);
        UpdateTreat(dt);
        UpdateCushion(dt);

        // vẽ pet
        Pet.Animate(PW.Rig, dt);
        double groundY = World.GroundAt(Pet.X).Y;
        PW.Render(Pet.X, Pet.Y, Pet.Facing, S.Size, World.Scale, Pet.Grounded, groundY);
        UpdatePetClip();
        PW.Tick(dt);
        House.Tick(dt, S.Food, S.Water);

        if ((_tZ -= dt) <= 0) { _tZ = 1.2; KeepOrder(); }
        if ((_tSave -= dt) <= 0) { _tSave = 30; SaveStore.Save(S); }
        if ((_tDate -= dt) <= 0) { _tDate = 20; CheckDate(); }
        if ((_tFull -= dt) <= 0) { _tFull = 1; CheckFullscreen(); }
        if ((_tTray -= dt) <= 0) { _tTray = 5; _tray?.UpdateTooltip(); }
        if ((_tUpdate -= dt) <= 0) { _tUpdate = 6 * 3600; _ = CheckForUpdate(false); }
    }

    void PollCursor(double dt)
    {
        Native.GetCursorPos(out var p);
        double x = p.X / World.Scale, y = p.Y / World.Scale;
        if (!double.IsNaN(_prevCx))
        {
            double v = Math.Sqrt((x - _prevCx) * (x - _prevCx) + (y - _prevCy) * (y - _prevCy)) / dt;
            CursorSpeed += (v - CursorSpeed) * Math.Min(1, dt * 12);
        }
        _prevCx = x; _prevCy = y;
        CursorX = x; CursorY = y;
    }

    void UpdatePetClip()
    {
        RectD? exclude = Pet.A.ClipExclude;
        RectD? hole = null;
        if (exclude == null && Pet.HouseClip && Pet.On != null && Pet.On.Kind == PlatKind.Ground
            && Math.Abs(Pet.Y - House.GroundY) < 3)
        {
            exclude = House.HouseRectWorld;
            hole = House.DoorWorld;
        }
        PW.SetClip(exclude, hole);
    }

    void KeepOrder()
    {
        if (_userHidden || _fullscreenHidden) return;
        House.KeepOnTop();
        _cushion?.KeepOnTop();
        Ball?.Win.KeepOnTop();
        Treat?.Bone?.KeepOnTop();
        PW.KeepOnTop();
        if (Treat != null && Treat.Phase == TreatPhase.Bag) Treat.Bag.KeepOnTop();
    }

    void CheckFullscreen()
    {
        bool full = false;
        try
        {
            var fg = Native.GetForegroundWindow();
            if (fg != IntPtr.Zero)
            {
                Native.GetWindowThreadProcessId(fg, out uint pid);
                string cls = Native.ClassName(fg);
                if (pid != (uint)Environment.ProcessId && cls != "Progman" && cls != "WorkerW" && Native.GetWindowRect(fg, out var r))
                {
                    foreach (var s in System.Windows.Forms.Screen.AllScreens)
                    {
                        var b = s.Bounds;
                        if (r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom) { full = true; break; }
                    }
                }
            }
        }
        catch { }
        if (full != _fullscreenHidden)
        {
            _fullscreenHidden = full;
            ApplyVisibility();
        }
    }

    public bool UserHidden
    {
        get => _userHidden;
        set { _userHidden = value; ApplyVisibility(); }
    }

    void ApplyVisibility()
    {
        bool show = !_userHidden && !_fullscreenHidden;
        var bag = Treat != null && Treat.Phase == TreatPhase.Bag ? Treat.Bag : null;
        foreach (var w in new Window?[] { PW, House, _cushion, Ball?.Win, bag, Treat?.Bone })
        {
            if (w == null) continue;
            if (show) { if (!w.IsVisible) w.Show(); }
            else if (w.IsVisible) w.Hide();
        }
    }

    // ================================================================ ngày giờ, mùa, sinh nhật

    void CheckDate()
    {
        var now = DateTime.Now;
        Night = now.Hour >= 22 || now.Hour < 6;
        Morning = now.Hour >= 6 && now.Hour < 10;
        Winter = S.CoatMode switch { 1 => true, 2 => false, _ => now.Month is 12 or 1 or 2 };

        string today = now.ToString("yyyy-MM-dd");
        if (today != _today)
        {
            _today = today;
            _birthdayAnnounced = false;
        }
        Birthday = S.IsBirthday(now);
        if (Night && Pet != null && Pet.Prio == 0 && _now - _lastNightMsg > 1800 && !UserAway)
        {
            _lastNightMsg = _now;
            Pet.Say(Lines.Pick(S.Name, Lines.Night), 4);
        }
        House.ShowCake(Birthday && S.LastCakeDate != today, 3);

        if (Birthday && !_birthdayAnnounced && Pet != null)
        {
            _birthdayAnnounced = true;
            string text = S.BirthYear > 0 && now.Year > S.BirthYear
                ? $"{S.Name} turns {now.Year - S.BirthYear} today! Happy birthday, {S.Name} ♥"
                : $"Happy birthday, {S.Name}! ♥";
            Pet.Start(Pet.Celebrate(text), 3, "birthday");
            Play("sparkle");
            var hp = House.Local(House.CakeX, House.GroundY - 50);
            House.Fx.ConfettiBurst(hp.X, hp.Y, 60, 300);
            var pp = PW.WorldToLocal(Pet.X, Pet.Y - 80);
            PW.Fx.ConfettiBurst(pp.X, pp.Y, 40, 220);
        }
    }

    // ================================================================ menu nhà

    void OnMenu(string key)
    {
        switch (key)
        {
            case "feed": CmdFeed(); break;
            case "treat": CmdTreat(); break;
            case "home": CmdHome(); break;
            case "fetch": CmdFetch(); break;
            case "settings": OpenSettings(); break;
            case "update": _ = ApplyUpdate(); break;
            case "cake":
                if (Birthday && House.CakeVisible) Pet.Start(Pet.EatCake(), 3, "cake");
                break;
        }
    }

    public void CmdFeed()
    {
        S.Food = 100; S.Water = 100;
        Play("pop");
        var a = House.Local(House.FoodX, House.GroundY - 14);
        var b = House.Local(House.WaterX, House.GroundY - 14);
        House.Fx.Sparkles(a.X, a.Y, 4, 18);
        House.Fx.Sparkles(b.X, b.Y, 4, 18);
        EndFetch(); CancelTreat();
        Pet.Start(Pet.Feed(), 3, "feed");
    }

    public void CmdHome()
    {
        EndFetch(); CancelTreat();
        Pet.Start(Pet.GoHome(), 3, "home");
    }

    public void CmdTreat()
    {
        EndFetch();
        if (Treat != null) return;
        var bag = new PropWindow(Art.TreatBag(), 44, 52, true, 8);
        bag.Show();
        Treat = new TreatProp { Bag = bag, Phase = TreatPhase.Bag, X = CursorX + 20, Y = CursorY + 26 };
        bag.Place(Treat.X, Treat.Y, World.Scale);
        _lmbPrev = true;
        Play("pop");
        Pet.Start(Pet.ChaseTreat(), 3, "treat");
    }

    public void CmdFetch()
    {
        if (Ball != null) { EndFetch(); return; }
        CancelTreat();
        var win = new PropWindow(Art.TennisBall(26), 26, 26, false, 8);
        win.Show();
        var ball = new BallProp
        {
            Win = win, X = House.DoorX - 20, Y = House.GroundY - 70, Vx = -260, Vy = -320, State = BallState.Flying,
        };
        win.Root.MouseLeftButtonDown += (_, e) => { e.Handled = true; GrabBall(); };
        win.Cursor = System.Windows.Input.Cursors.Hand;
        Ball = ball;
        win.Place(ball.X, ball.Y, World.Scale);
        Play("pop");
        Pet.Start(Pet.PlayFetch(), 3, "fetch");
    }

    // ================================================================ treat

    void UpdateTreat(double dt)
    {
        bool lmb = Native.IsKeyDown(Native.VK_LBUTTON);
        bool pressed = lmb && !_lmbPrev;
        _lmbPrev = lmb;

        var t = Treat;
        if (t == null) return;
        t.Age += dt;

        if (t.Phase == TreatPhase.Bag)
        {
            t.X = CursorX + 20; t.Y = CursorY + 26;
            double near = Math.Abs(t.X - Pet.X) < 120 ? 1 : 0;
            t.Bag.Place(t.X, t.Y, World.Scale);
            t.Bag.SetLook(1, 1, near * Math.Sin(t.Age * 18) * 8);

            if (Native.IsKeyDown(Native.VK_ESCAPE) || Native.IsKeyDown(Native.VK_RBUTTON) || t.Age > 45) { CancelTreat(); return; }
            if (pressed && t.Age > 0.3)
            {
                // thả một khúc xương xuống cho bé
                t.Phase = TreatPhase.Falling;
                t.Vy = -120;
                t.Bag.Close();
                var bone = new PropWindow(Art.Bone(1), 32, 16, true, 8);
                bone.Show();
                t.Bone = bone;
                bone.Place(t.X, t.Y, World.Scale);
                Play("pop");
            }
        }
        else if (t.Bone != null)
        {
            double ground = World.GroundAt(t.X).Y - 8;
            if (t.Phase == TreatPhase.Falling)
            {
                t.Vy += 1700 * dt;
                t.Y += t.Vy * dt;
                if (t.Y >= ground) { t.Y = ground; t.Phase = TreatPhase.Ground; }
            }
            else t.Y = ground;
            t.Bone.Place(t.X, t.Y, World.Scale);
            t.Bone.SetLook(1, 1, t.Phase == TreatPhase.Falling ? t.Age * 400 : 0);
        }
    }

    public void CatchTreat()
    {
        var t = Treat;
        if (t == null) return;
        Treat = null;
        if (t.Phase == TreatPhase.Bag) t.Bag.Close();
        t.Bone?.Close();
        Play("sparkle");
    }

    public void CancelTreat()
    {
        var t = Treat;
        if (t == null) return;
        Treat = null;
        if (t.Phase == TreatPhase.Bag) t.Bag.Close();
        t.Bone?.Close();
    }

    // ================================================================ bóng tennis

    void GrabBall()
    {
        var b = Ball;
        if (b == null) return;
        b.State = BallState.Held;
        b.NearPet = false;
        b.Hist.Clear();
    }

    public void PickUpBall()
    {
        if (Ball == null) return;
        Ball.State = BallState.Carried;
        Ball.NearPet = false;
        Play("chomp");
    }

    public void DropBall()
    {
        var b = Ball;
        if (b == null || b.State != BallState.Carried) return;
        b.State = BallState.Resting;
        b.NearPet = true;
        b.Vx = Pet.Facing * 40; b.Vy = 0;
        b.Y = World.GroundAt(b.X).Y - 13;
    }

    public void EndFetch()
    {
        if (Ball == null) return;
        Ball.Win.Close();
        Ball = null;
    }

    void UpdateBall(double dt)
    {
        var b = Ball;
        if (b == null) return;
        const double r = 13;
        var vb = World.VirtualBounds;
        switch (b.State)
        {
            case BallState.Held:
                b.X = CursorX; b.Y = CursorY;
                b.Hist.Add((_now, b.X, b.Y));
                while (b.Hist.Count > 2 && _now - b.Hist[0].t > 0.09) b.Hist.RemoveAt(0);
                if (!Native.IsKeyDown(Native.VK_LBUTTON))
                {
                    var a = b.Hist[0]; var z = b.Hist[^1];
                    double d = Math.Max(0.016, z.t - a.t);
                    b.Vx = Math.Clamp((z.x - a.x) / d, -2200, 2200);
                    b.Vy = Math.Clamp((z.y - a.y) / d, -2200, 2200);
                    b.State = BallState.Flying;
                }
                break;

            case BallState.Flying:
            {
                b.Vy += 1500 * dt;
                b.X += b.Vx * dt; b.Y += b.Vy * dt;
                if (b.X < vb.X + r) { b.X = vb.X + r; b.Vx = Math.Abs(b.Vx) * 0.7; }
                if (b.X > vb.Right - r) { b.X = vb.Right - r; b.Vx = -Math.Abs(b.Vx) * 0.7; }
                var wa = World.WorkAreaAt(b.X);
                if (b.Y < wa.Y + r && b.Vy < 0) { b.Y = wa.Y + r; b.Vy = -b.Vy * 0.5; }
                double ground = World.GroundAt(b.X).Y - r;
                if (b.Y >= ground)
                {
                    b.Y = ground;
                    if (b.Vy > 140) { b.Vy = -b.Vy * 0.58; b.Vx *= 0.88; }
                    else
                    {
                        b.Vy = 0;
                        b.Vx *= 1 - Math.Min(1, 2.2 * dt);
                        if (Math.Abs(b.Vx) < 10) { b.Vx = 0; b.State = BallState.Resting; }
                    }
                }
                break;
            }

            case BallState.Carried:
            {
                var m = PW.RigToWorld(PW.Rig.MouthPoint(), Pet.Facing, S.Size);
                b.X = m.X; b.Y = m.Y;
                b.Vx = b.Vy = 0;
                break;
            }

            case BallState.Resting:
                b.Y = World.GroundAt(b.X).Y - r;
                if (Math.Abs(b.Vx) > 1)
                {
                    b.X += b.Vx * dt;
                    b.Vx *= 1 - Math.Min(1, 3 * dt);
                }
                break;
        }
        b.Angle += b.Vx * dt * 4.4;
        b.Win.Place(b.X, b.Y, World.Scale);
        b.Win.SetLook(1, 1, b.Angle);
    }

    // ================================================================ đệm đỡ khi rơi cao

    public void SpawnCushion(double x, double groundY)
    {
        if (_cushion == null)
        {
            _cushion = new PropWindow(Art.Cushion(), 150, 46, true, 10);
            _cushion.Show();
        }
        _cushionX = x; _cushionY = groundY - 22;
        _cushionLife = 999; _cushionPop = 0; _cushionSquash = 0;
        _cushion.Place(_cushionX, _cushionY, World.Scale);
        _cushion.SetLook(0.01, 0.01, 0);
        Play("pop");
        PW.KeepOnTop();
    }

    public void CushionBounce() => _cushionSquash = 1;

    public void ReleaseCushion(double seconds, bool onlyIfPinned = false)
    {
        if (onlyIfPinned && _cushionLife < 900) return;
        _cushionLife = seconds;
    }

    void UpdateCushion(double dt)
    {
        if (_cushion == null) return;
        _cushionPop = Math.Min(1, _cushionPop + dt * 4);
        double p = _cushionPop;
        double pop = 1 + 2.70158 * Math.Pow(p - 1, 3) + 1.70158 * Math.Pow(p - 1, 2);
        _cushionSquash = Math.Max(0, _cushionSquash - dt * 3);
        double sq = Math.Sin(_cushionSquash * Math.PI) * (_cushionSquash > 0 ? 1 : 0);
        double opacity = 1;
        if (_cushionLife < 900)
        {
            _cushionLife -= dt;
            opacity = Math.Clamp(_cushionLife / 0.5, 0, 1);
        }
        _cushion.SetLook(pop * (1 + 0.18 * sq), pop * (1 - 0.32 * sq), 0, opacity);
        _cushion.Place(_cushionX, _cushionY + 6 * sq, World.Scale);
        if (_cushionLife <= 0)
        {
            _cushion.Close();
            _cushion = null;
        }
    }

    // ================================================================ bánh sinh nhật

    public void CakeFinished()
    {
        S.LastCakeDate = DateTime.Now.ToString("yyyy-MM-dd");
        House.ShowCake(false);
        Play("sparkle");
        var hp = House.Local(House.CakeX, House.GroundY - 40);
        House.Fx.ConfettiBurst(hp.X, hp.Y, 50, 260);
        SaveStore.Save(S);
    }

    // ================================================================ cài đặt

    public void Rename(string name, int day, int month, int year)
    {
        S.Name = name; S.BirthDay = day; S.BirthMonth = month; S.BirthYear = year;
        House.SetName(name);
        _birthdayAnnounced = false;
        CheckDate();
        SaveStore.Save(S);
    }

    public void ForceDateCheck() => CheckDate();

    public void OpenSettings()
    {
        House.CloseMenu();
        var dlg = new SetupWindow(S);
        if (dlg.ShowDialog() == true)
        {
            Rename(dlg.PetName, dlg.Day, dlg.Month, dlg.Year);
            _tray?.Sync();
            if (Pet.CanStart(2)) Pet.Start(Pet.SayHello($"{S.Name}! I love my name ♥"), 2, "renamed");
        }
    }

    // ================================================================ cập nhật từ GitHub

    public async System.Threading.Tasks.Task CheckForUpdate(bool manual)
    {
        if (Updater.Repo == null)
        {
            if (manual)
                MessageBox.Show("Automatic updates only work in versions downloaded from GitHub Releases.",
                    "Angel Pet", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var u = await Updater.CheckAsync();
        if (u == null)
        {
            if (manual)
                MessageBox.Show($"You already have the latest version ({Updater.CurrentText}).",
                    "Angel Pet", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        bool isNew = Update == null || u.Version > Update.Version;
        Update = u;
        _tray?.SetUpdate(u);
        if (isNew && !UserAway)
        {
            Pet.Say(Lines.Pick(S.Name, Lines.Update), 6);
            var p = House.Local(House.DoorX, House.GroundY - 130);
            House.Fx.Sparkles(p.X, p.Y, 8, 40);
            Play("sparkle");
        }
        if (manual) await ApplyUpdate();
    }

    public async System.Threading.Tasks.Task ApplyUpdate()
    {
        var u = Update;
        if (u == null || _updating) return;
        House.CloseMenu();
        string notes = u.Notes.Length > 500 ? u.Notes[..500] + "..." : u.Notes;
        var r = MessageBox.Show(
            $"Update Angel Pet from {Updater.CurrentText} to {u.Tag}?\n\n{S.Name}'s name, birthday and progress are kept." +
            (notes.Length > 0 ? $"\n\nWhat's new:\n{notes}" : ""),
            "Angel Pet update", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (r != MessageBoxResult.Yes) return;

        _updating = true;
        Pet.Say("Downloading the update...", 30);
        SaveStore.Save(S);
        if (await Updater.ApplyAsync(u))
        {
            Shutdown();
            return;
        }
        _updating = false;
        Pet.Say("Oops, the update didn't work...", 4);
        MessageBox.Show("The automatic update failed. The download page will open so you can get the new version manually.",
            "Angel Pet update", MessageBoxButton.OK, MessageBoxImage.Warning);
        Updater.OpenPage(u.PageUrl);
    }

    public void Shutdown()
    {
        CompositionTarget.Rendering -= OnRendering;
        SaveStore.Save(S);
        _watcher?.Dispose();
        _tray?.Dispose();
        Application.Current.Shutdown();
    }
}
