using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AngelPet.Core;

namespace AngelPet.Logic;

public sealed partial class Pet
{
    // ================================================================ tiện ích

    (double x, double y) HeadPos => (X + 44 * Facing * Size, Y - 72 * Size);

    void Hearts(int n = 3) { var p = G.PW.WorldToLocal(HeadPos.x, HeadPos.y - 20); G.PW.Fx.Hearts(p.X, p.Y, n); }
    void Word(string w) { var p = G.PW.WorldToLocal(HeadPos.x, HeadPos.y - 30); G.PW.Fx.Word(w, p.X - 10, p.Y); }
    void Zzz() { var p = G.PW.WorldToLocal(HeadPos.x, HeadPos.y - 10); G.PW.Fx.Zzz(p.X, p.Y); }

    void FaceToward(double x) { if (Math.Abs(x - X) > 4) Facing = x > X ? 1 : -1; }

    void Bark(bool word = true)
    {
        G.Play("bark");
        if (word) Word(R.Next(3) == 0 ? "Woof woof!" : "Woof!");
    }

    void Joy(double amount) => S.Happy = Math.Min(100, S.Happy + amount);

    // ================================================================ chọn hành vi tự động

    void ChooseAutonomous()
    {
        if (On == null) { Start(Fall(0, 0), 4, "fall"); return; }
        // đang chơi dở (vd. bị nhấc lên giữa chừng) thì chơi tiếp
        if (G.Treat != null) { Start(ChaseTreat(), 3, "treat"); return; }
        if (G.Ball != null) { Start(PlayFetch(), 3, "fetch"); return; }
        if (G.UserAway) { Start(Away(), 1, "away"); return; }

        if (S.Hunger < 35 && S.Food > 4 && Ready("eat", 25)) { Start(EatFromBowl(true, false), 1, "eat"); return; }
        if (S.Thirst < 35 && S.Water > 4 && Ready("drink", 25)) { Start(EatFromBowl(false, true), 1, "drink"); return; }
        if (((S.Hunger < 30 && S.Food <= 4) || (S.Thirst < 30 && S.Water <= 4)) && Ready("begfood", 100))
        { Start(BegAtBowl(), 1, "begfood"); return; }
        if (S.Energy < 22 && Ready("tired", 40)) { Start(R.Next(2) == 0 ? SleepInHouse(60 + R.Next(60)) : Nap(), 1, "nap"); return; }
        if (S.Happy < 32 && Ready("lonely", 150)) { Start(Lonely(), 1, "lonely"); return; }

        bool night = G.Night, morning = G.Morning;
        var icons = S.PlayWithIcons ? W.VisibleIcons() : new List<Platform>();
        var wins = S.WalkOnWindows ? W.Platforms.Where(p => p.Kind == PlatKind.Window && p.Width > 150).ToList() : new List<Platform>();

        var options = new List<(double w, Func<IEnumerable<object?>> make, string name)>
        {
            (3.0, Wander, "wander"),
            (2.0, SitLook, "sit"),
            (night ? 2.5 : 1.2, LieDown, "lie"),
            (night ? 4.0 : S.Energy < 50 ? 1.6 : 0.6, Nap, "nap"),
            (1.0, Sniff, "sniff"),
            (0.6, Dig, "dig"),
            (0.7, ScratchEar, "scratch"),
            (0.6, ShakeOff, "shake"),
            (0.8, Stretch, "stretch"),
            (night ? 0.1 : 0.6, ChaseTail, "spin"),
            (night ? 0.0 : morning ? 1.4 : 0.5, Zoomies, "zoomies"),
            (0.25, Sneeze, "sneeze"),
            (0.4, BellyRoll, "belly"),
            (1.2, WatchCursor, "watch"),
            (0.5, VisitHouse, "house"),
        };
        if (icons.Count > 0) { options.Add((2.2, ClimbIcons, "climb")); options.Add((1.4, HideBehindIcon, "hide")); }
        if (wins.Count > 0) options.Add((1.8, WindowWalk, "window"));
        if (On.Kind != PlatKind.Ground) options.Add((3.0, () => GoToGround(X + R.Next(-150, 150)), "down"));

        double total = options.Sum(o => o.w);
        double pick = R.NextDouble() * total;
        foreach (var o in options)
        {
            pick -= o.w;
            if (pick <= 0) { Start(o.make(), 0, o.name); return; }
        }
        Start(Wander(), 0, "wander");
    }

    // ================================================================ hành vi thường ngày

    IEnumerable<object?> Wander()
    {
        double range = 80 + R.NextDouble() * 340;
        double tx = X + (R.Next(2) == 0 ? -1 : 1) * range;
        A.Wag = 0.4;
        foreach (var _ in WalkTo(tx)) yield return null;
        A.Pose = "stand";
        foreach (var _ in Wait(1 + R.NextDouble() * 2.5)) yield return null;
    }

    IEnumerable<object?> SitLook()
    {
        A.Pose = "sit"; A.Wag = 0.25;
        foreach (var _ in Wait(2 + R.NextDouble() * 3)) yield return null;
        if (R.Next(3) == 0) foreach (var _ in Yawn()) yield return null;
        foreach (var _ in Wait(1.5 + R.NextDouble() * 2.5)) yield return null;
    }

    IEnumerable<object?> Yawn()
    {
        A.Mouth = "open"; A.Eyes = "closed";
        foreach (var _ in Wait(0.9)) yield return null;
        A.Mouth = null; A.Eyes = null;
    }

    IEnumerable<object?> LieDown()
    {
        A.Pose = "lie"; A.Wag = 0.15;
        foreach (var _ in Wait(4 + R.NextDouble() * 6)) yield return null;
        if (S.Energy < 55)
            foreach (var _ in SleepFor(10 + R.NextDouble() * 15)) yield return null;
    }

    IEnumerable<object?> SleepFor(double seconds)
    {
        A.Pose = "sleep"; A.Sleeping = true; A.Look = false;
        double z = 0, t = 0;
        while (t < seconds)
        {
            t += Dt; z += Dt;
            if (z > 1.3) { z = 0; Zzz(); }
            yield return null;
        }
        A.Sleeping = false; A.Look = true;
        A.Pose = "lie";
        foreach (var _ in Yawn()) yield return null;
        foreach (var _ in Stretch()) yield return null;
    }

    IEnumerable<object?> Nap()
    {
        if (R.Next(2) == 0) Say(Lines.Pick(S.Name, Lines.Sleepy), 2.5);
        A.Pose = "lie";
        foreach (var _ in Wait(1.5)) yield return null;
        foreach (var _ in SleepFor(G.Night ? 40 + R.Next(50) : 20 + R.Next(35))) yield return null;
    }

    IEnumerable<object?> Sniff()
    {
        A.Pose = "sniff"; A.Look = false;
        double tx = X + (R.Next(2) == 0 ? -1 : 1) * (40 + R.Next(80));
        foreach (var _ in WalkTo(tx, 32)) yield return null;
        A.Pose = "sniff";
        foreach (var _ in Wait(1.2 + R.NextDouble())) yield return null;
        A.Pose = "stand"; A.Look = true;
        foreach (var _ in Wait(0.8)) yield return null;
    }

    IEnumerable<object?> Dig()
    {
        A.Pose = "sniff"; A.Look = false;
        foreach (var _ in Wait(0.9)) yield return null;
        A.Pose = "dig"; A.Dig = true; A.Wag = 0.8;
        double t = 0, d = 0;
        while (t < 2.4)
        {
            t += Dt; d += Dt;
            if (d > 0.18) { d = 0; var p = G.PW.WorldToLocal(X + 30 * Facing * Size, Y - 4); G.PW.Fx.Dirt(p.X, p.Y, Facing); }
            yield return null;
        }
        A.Dig = false;
        foreach (var _ in ShakeOff()) yield return null;
    }

    IEnumerable<object?> ScratchEar()
    {
        A.Pose = "scratch"; A.Scratch = true; A.Look = false;
        foreach (var _ in Wait(1.8 + R.NextDouble())) yield return null;
        A.Scratch = false; A.Pose = "sit"; A.Look = true;
        foreach (var _ in Wait(0.8)) yield return null;
    }

    IEnumerable<object?> ShakeOff()
    {
        A.Pose = "stand"; A.Shake = 0.9; A.Look = false;
        G.Play("jingle");
        var p = G.PW.WorldToLocal(X, Y - 40 * Size);
        G.PW.Fx.FurPuffs(p.X, p.Y);
        foreach (var _ in Wait(1.0)) yield return null;
        A.Look = true;
    }

    IEnumerable<object?> Stretch()
    {
        A.Pose = "bow"; A.Wag = 0.6; A.Eyes = "closed";
        foreach (var _ in Wait(1.4)) yield return null;
        A.Pose = "stand"; A.Eyes = null;
        foreach (var _ in Yawn()) yield return null;
    }

    IEnumerable<object?> ChaseTail()
    {
        A.Pose = "run"; A.Spin = true; A.Wag = 1; A.Look = false; A.Mouth = "tongue";
        double t = 0, flip = 0;
        double dur = 2 + R.NextDouble() * 1.5;
        while (t < dur)
        {
            t += Dt; flip += Dt;
            if (flip > 0.17) { flip = 0; Facing = -Facing; }
            yield return null;
        }
        A.Spin = false;
        var p = G.PW.WorldToLocal(HeadPos.x, HeadPos.y - 30);
        G.PW.Fx.Dizzy(p.X, p.Y);
        A.Pose = "sit"; A.Eyes = "closed"; A.Mouth = "tongue";
        foreach (var _ in Wait(1.2)) yield return null;
        A.Eyes = null;
        Bark();
        foreach (var _ in Wait(0.8)) yield return null;
    }

    IEnumerable<object?> Zoomies()
    {
        if (On == null) yield break;
        if (G.Morning && R.Next(2) == 0) Say(Lines.Pick(S.Name, Lines.Morning), 2.5);
        A.Mouth = "tongue"; A.Wag = 1; A.Look = false;
        G.Play("jingle");
        int laps = 2 + R.Next(2);
        for (int i = 0; i < laps && On != null; i++)
        {
            double edge = (i % 2 == 0) == (Facing > 0) ? On.X2 : On.X1;
            double tx = X + Math.Clamp(edge - X, -600, 600);
            foreach (var _ in WalkTo(tx, 330, 2)) yield return null;
            Facing = -Facing;
        }
        A.Pose = "sit"; A.Look = true;
        foreach (var _ in Wait(2)) yield return null;
    }

    IEnumerable<object?> Sneeze()
    {
        A.Pose = "stand"; A.Look = false;
        A.Tilt = -14; A.Eyes = "closed";
        foreach (var _ in Wait(0.5)) yield return null;
        A.Tilt = 16; A.Mouth = "open";
        Word(Lines.Pick(S.Name, Lines.Sneeze));
        foreach (var _ in Wait(0.25)) yield return null;
        A.Tilt = 0; A.Mouth = null; A.Eyes = null; A.Look = true;
        A.Shake = 0.4;
        foreach (var _ in Wait(1)) yield return null;
    }

    IEnumerable<object?> BellyRoll()
    {
        A.Pose = "lie";
        foreach (var _ in Wait(0.5)) yield return null;
        A.Pose = "bellyup"; A.Wiggle = true; A.Wag = 0.9;
        foreach (var _ in Wait(2.5 + R.NextDouble() * 2)) yield return null;
        A.Wiggle = false; A.Pose = "lie";
        foreach (var _ in Wait(0.6)) yield return null;
    }

    IEnumerable<object?> WatchCursor()
    {
        FaceToward(G.CursorX);
        A.Pose = "sit"; A.Wag = 0.5;
        double t = 0;
        while (t < 3 + R.NextDouble() * 3)
        {
            t += Dt;
            if (Math.Abs(G.CursorX - X) > 60) FaceToward(G.CursorX);
            A.Wag = G.CursorSpeed > 200 ? 0.9 : 0.4;
            yield return null;
        }
    }

    IEnumerable<object?> Lonely()
    {
        foreach (var _ in GoToGround(Math.Clamp(G.CursorX, X - 400, X + 400))) yield return null;
        FaceToward(G.CursorX);
        A.Pose = "beg"; A.EarsDown = true; A.Wag = 0.2;
        G.Play("whine");
        Say(Lines.Pick(S.Name, Lines.Lonely), 4);
        foreach (var _ in Wait(4)) yield return null;
    }

    IEnumerable<object?> Away()
    {
        // bạn rời máy: bé ra giữa màn hình nằm chờ rồi ngủ
        var work = W.PrimaryWork;
        foreach (var _ in GoToGround(work.CenterX + R.Next(-120, 120))) yield return null;
        A.Pose = "lie";
        foreach (var _ in Wait(3)) yield return null;
        A.Pose = "sleep"; A.Sleeping = true; A.Look = false;
        double z = 0;
        while (G.UserAway)
        {
            z += Dt;
            if (z > 1.4) { z = 0; Zzz(); }
            yield return null;
        }
        A.Sleeping = false;
    }

    public void StartGreet()
    {
        if (CanStart(2)) Start(Greet(), 2, "greet");
    }

    IEnumerable<object?> Greet()
    {
        A.Pose = "lie"; A.Look = true; A.Sleeping = false;
        foreach (var _ in Wait(0.4)) yield return null;
        A.Pose = "stand"; A.Wag = 1; A.Mouth = "tongue";
        Bark();
        Say(Lines.Pick(S.Name, Lines.Greet), 4);
        foreach (var _ in GoTo(Math.Clamp(G.CursorX, X - 500, X + 500), On, true)) yield return null;
        FaceToward(G.CursorX);
        for (int i = 0; i < 2 && On != null; i++)
        {
            foreach (var _ in HopTo(X, Y, On)) yield return null;
            Hearts(2);
        }
        Bark();
        Joy(10);
        A.Pose = "sit";
        foreach (var _ in Wait(1.5)) yield return null;
    }

    // ================================================================ khám phá desktop

    IEnumerable<object?> ClimbIcons()
    {
        var icons = W.VisibleIcons();
        if (icons.Count == 0) yield break;
        // chọn icon thấp nhất gần bé
        var first = icons.Where(i => Math.Abs(i.Center - X) < 1200)
                         .OrderByDescending(i => i.Y + R.NextDouble() * 120).FirstOrDefault() ?? icons[R.Next(icons.Count)];
        foreach (var _ in GoTo(first.Center, first)) yield return null;
        if (On == null || On.Kind != PlatKind.Icon) yield break;

        A.Pose = "sit"; A.Wag = 0.7;
        foreach (var _ in Wait(1.5 + R.NextDouble() * 2)) yield return null;

        // trèo lên các icon phía trên
        for (int k = 0; k < 3 && On != null && On.Kind == PlatKind.Icon; k++)
        {
            var cur = On;
            var next = W.VisibleIcons()
                .Where(i => i.Key != cur.Key && i.Y < cur.Y - 30 && cur.Y - i.Y < 170 && Math.Abs(i.Center - cur.Center) < 150)
                .OrderByDescending(i => i.Y).FirstOrDefault();
            if (next == null) break;
            A.Pose = "stand";
            foreach (var _ in Wait(0.3)) yield return null;
            foreach (var _ in HopTo(next.Center, next.Y, next)) yield return null;
            A.Pose = "sit";
            if (k == 1) Say(Lines.Pick(S.Name, Lines.Window), 2.5);
            foreach (var _ in Wait(1.2 + R.NextDouble() * 1.5)) yield return null;
        }
        A.Pose = "stand";
        foreach (var _ in Wait(0.5)) yield return null;
        foreach (var _ in GoToGround(X + R.Next(-120, 120))) yield return null;
    }

    IEnumerable<object?> HideBehindIcon()
    {
        var icons = W.VisibleIcons().Where(i => Math.Abs(i.Center - X) < 1300).ToList();
        if (icons.Count == 0) yield break;
        var ic = icons[R.Next(icons.Count)];
        var rect = ic.Rect;

        foreach (var _ in FlyTo(rect.CenterX - 6 * Facing, rect.CenterY + 38 * Size)) yield return null;
        A.ClipExclude = rect.Inflate(2);
        A.Pose = "stand"; A.Flap = 1; A.Wag = 0.6;
        Say(Lines.Pick(S.Name, Lines.Hide), 3);
        double t = 0, dur = 5 + R.NextDouble() * 4;
        double baseX = X, baseY = Y;
        bool found = false;
        while (t < dur)
        {
            t += Dt;
            // nhô đầu ra rồi rụt vào
            double peek = Math.Sin(t * 1.4);
            X = baseX + peek * 14 * Facing;
            Y = baseY + Math.Sin(t * 3.1) * 3;
            if (!W.IsUncovered(rect)) break;   // có cửa sổ che mất icon
            double cdx = G.CursorX - rect.CenterX, cdy = G.CursorY - rect.CenterY;
            if (t > 1 && cdx * cdx + cdy * cdy < 70 * 70) { found = true; break; }
            yield return null;
        }
        A.ClipExclude = null;
        if (found) { Say(Lines.Pick(S.Name, Lines.Found), 2); Bark(false); Hearts(3); Joy(6); }
        else Word("Peekaboo!");
        var g = W.GroundAt(X + 60 * Facing);
        foreach (var _ in HopTo(Math.Clamp(X + 70 * Facing, g.X1 + 50, g.X2 - 50), g.Y, g, true)) yield return null;
    }

    IEnumerable<object?> WindowWalk()
    {
        var wins = W.Platforms.Where(p => p.Kind == PlatKind.Window && p.Width > 150 && Math.Abs(p.Center - X) < 1500).ToList();
        if (wins.Count == 0) yield break;
        var target = wins[R.Next(wins.Count)];
        double tx = target.X1 + 40 + R.NextDouble() * Math.Max(1, target.Width - 80);
        foreach (var _ in GoTo(tx, target)) yield return null;
        if (On == null || On.Kind != PlatKind.Window) yield break;

        if (R.Next(2) == 0) Say(Lines.Pick(S.Name, Lines.Window), 2.5);
        A.Wag = 0.5;
        for (int i = 0; i < 2 && On != null && On.Kind == PlatKind.Window; i++)
        {
            double nx = On.X1 + 30 + R.NextDouble() * Math.Max(1, On.Width - 60);
            foreach (var _ in WalkTo(nx, 60)) yield return null;
            A.Pose = R.Next(2) == 0 ? "sit" : "sniff";
            foreach (var _ in Wait(1 + R.NextDouble() * 1.5)) yield return null;
            A.Pose = "stand";
        }
        if (On != null && On.Kind == PlatKind.Window)
        {
            // ngồi ở mép nhìn xuống
            bool right = R.Next(2) == 0;
            foreach (var _ in WalkTo(right ? On.X2 : On.X1, 60)) yield return null;
            A.Pose = "sit"; A.LookAtX = X + 200 * Facing; A.LookAtY = Y + 400;
            foreach (var _ in Wait(3 + R.NextDouble() * 3)) yield return null;
            A.LookAtX = A.LookAtY = null;
        }
        if (On != null && On.Kind == PlatKind.Window)
            foreach (var _ in GoToGround(X + 80 * Facing)) yield return null;
    }

    IEnumerable<object?> VisitHouse()
    {
        foreach (var _ in GoToGround(G.House.FoodX - 70)) yield return null;
        A.Pose = "sit"; A.Wag = 0.4;
        foreach (var _ in Wait(3 + R.NextDouble() * 3)) yield return null;
    }

    // ================================================================ ăn uống, nhà

    IEnumerable<object?> EnterHouse()
    {
        double door = G.House.DoorX;
        foreach (var _ in GoToGround(door - 70)) yield return null;
        Facing = 1;
        HouseClip = true;
        foreach (var _ in WalkTo(door + 18, 55)) yield return null;
        InHouse = true;
        Facing = -1;
        A.Pose = "lie";
    }

    IEnumerable<object?> ExitHouse()
    {
        if (!InHouse && !HouseClip) yield break;
        InHouse = false;
        HouseClip = true;
        A.Pose = "stand";
        Facing = -1;
        foreach (var _ in WalkTo(G.House.DoorX - 95, 70)) yield return null;
        HouseClip = false;
    }

    IEnumerable<object?> SleepInHouse(double seconds)
    {
        foreach (var _ in EnterHouse()) yield return null;
        foreach (var _ in Wait(1.5)) yield return null;
        A.Pose = "sleep"; A.Sleeping = true; A.Look = false;
        double z = 0, t = 0;
        while (t < seconds)
        {
            t += Dt; z += Dt;
            if (z > 1.5) { z = 0; Zzz(); }
            yield return null;
        }
        A.Sleeping = false; A.Look = true;
        A.Pose = "lie";
        foreach (var _ in Yawn()) yield return null;
        foreach (var _ in ExitHouse()) yield return null;
    }

    public IEnumerable<object?> GoHome()
    {
        Say(Lines.Pick(S.Name, Lines.Home), 2.5);
        foreach (var _ in EnterHouse()) yield return null;
        A.Wag = 0.5;
        foreach (var _ in Wait(4)) yield return null;
        // ở trong nhà một lúc, buồn ngủ thì ngủ luôn
        double t = 0, z = 0, stay = 40 + R.Next(50);
        A.Pose = S.Energy < 70 ? "sleep" : "lie";
        A.Sleeping = A.Pose == "sleep";
        while (t < stay)
        {
            t += Dt; z += Dt;
            if (A.Sleeping && z > 1.5) { z = 0; Zzz(); }
            yield return null;
        }
        A.Sleeping = false;
        foreach (var _ in ExitHouse()) yield return null;
    }

    IEnumerable<object?> EatAt(double bowlX, bool drink, double seconds)
    {
        foreach (var _ in ExitHouse()) yield return null;
        foreach (var _ in GoToGround(bowlX - 50 * Size)) yield return null;
        Facing = 1;
        A.Pose = "eat"; A.Look = false; A.Wag = 0.7;
        if (drink) A.Lap = true; else A.Chomp = true;
        double t = 0, fx = 0;
        while (t < seconds)
        {
            t += Dt; fx += Dt;
            if (fx > (drink ? 0.35 : 0.5))
            {
                fx = 0;
                var p = G.House.Local(bowlX, Y - 12);
                if (drink) G.House.Fx.Water(p.X, p.Y); else { G.House.Fx.Crumbs(p.X, p.Y); G.Play("chomp"); }
            }
            yield return null;
        }
        A.Lap = false; A.Chomp = false; A.Pose = "stand"; A.Look = true;
    }

    public IEnumerable<object?> EatFromBowl(bool eat, bool drink)
    {
        if (eat && S.Food > 2)
        {
            foreach (var _ in EatAt(G.House.FoodX, false, 3.5)) yield return null;
            double take = Math.Min(S.Food, 35);
            S.Food -= take; S.Hunger = Math.Min(100, S.Hunger + take * 1.8);
        }
        if (drink && S.Water > 2)
        {
            foreach (var _ in EatAt(G.House.WaterX, true, 2.6)) yield return null;
            double take = Math.Min(S.Water, 35);
            S.Water -= take; S.Thirst = Math.Min(100, S.Thirst + take * 1.8);
        }
        A.Mouth = "tongue"; A.Wag = 1;
        Say(Lines.Pick(S.Name, Lines.Ate), 2.5);
        Hearts(2);
        Joy(8);
        A.Pose = "sit";
        foreach (var _ in Wait(1.8)) yield return null;
    }

    IEnumerable<object?> BegAtBowl()
    {
        foreach (var _ in ExitHouse()) yield return null;
        bool food = S.Food <= 4 && S.Hunger < 30;
        double bx = food ? G.House.FoodX : G.House.WaterX;
        foreach (var _ in GoToGround(bx - 60 * Size)) yield return null;
        Facing = -1;
        A.Pose = "beg"; A.EarsDown = true; A.Wag = 0.3;
        G.Play("whine");
        Say(Lines.Pick(S.Name, food ? Lines.Hungry : Lines.Thirsty), 4.5);
        foreach (var _ in Wait(5)) yield return null;
    }

    // ================================================================ phản ứng với người dùng

    IEnumerable<object?> Boop()
    {
        A.Pose = "stand"; A.Wag = 1; A.Eyes = "happy";
        Bark();
        if (On != null) foreach (var _ in HopTo(X, Y, On)) yield return null;
        Hearts(2);
        Joy(3);
        A.Eyes = null;
        A.Pose = "sit";
        foreach (var _ in Wait(1)) yield return null;
    }

    IEnumerable<object?> Petted()
    {
        A.Pose = "sit";
        A.Eyes = "happy"; A.Wag = 1; A.Look = false; A.Mouth = "tongue";
        double t = 0, h = 0;
        S.Pets++;
        while (Time - _lastPetTime < 0.8)
        {
            t += Dt; h += Dt;
            if (h > 0.45) { h = 0; Hearts(1); }
            if (t > 3.2 && A.Pose != "bellyup") { A.Pose = "bellyup"; A.Wiggle = true; }
            Joy(Dt * 2.5);
            yield return null;
        }
        A.Wiggle = false;
        Say(Lines.Pick(S.Name, Lines.Pet), 2.5);
        A.Pose = "sit";
        foreach (var _ in Wait(1.5)) yield return null;
    }

    IEnumerable<object?> Trick()
    {
        A.Pose = "sit"; A.Wag = 0.8;
        FaceToward(G.CursorX);
        foreach (var _ in Wait(0.4)) yield return null;
        A.Pose = "beg"; A.Wave = true;
        Say(Lines.Pick(S.Name, Lines.Paw), 2.5);
        foreach (var _ in Wait(2)) yield return null;
        A.Wave = false; A.Pose = "sit";
        Hearts(2); Joy(4);
        foreach (var _ in Wait(0.8)) yield return null;
    }

    IEnumerable<object?> SniffFiles(string[] files)
    {
        A.Pose = "sniff"; A.Look = false;
        foreach (var _ in Wait(1.2)) yield return null;
        string first = files[0];
        string msg;
        try
        {
            if (Directory.Exists(first))
            {
                int count = Directory.EnumerateFileSystemEntries(first).Take(10000).Count();
                msg = $"Sniff sniff... folder \"{Path.GetFileName(first)}\" has {count} items!";
            }
            else
            {
                var info = new FileInfo(first);
                msg = $"Sniff sniff... {info.Name} ({FormatSize(info.Length)}) smells nice!";
            }
        }
        catch { msg = "Sniff sniff... what a strange smell!"; }
        if (files.Length > 1) msg += $" And {files.Length - 1} more!";
        A.Pose = "sit"; A.Look = true; A.Wag = 0.8;
        Say(msg, 4.5);
        foreach (var _ in Wait(2)) yield return null;
    }

    static string FormatSize(long bytes)
    {
        string[] u = { "B", "KB", "MB", "GB", "TB" };
        double s = bytes; int i = 0;
        while (s >= 1024 && i < u.Length - 1) { s /= 1024; i++; }
        return $"{s:0.#} {u[i]}";
    }

    IEnumerable<object?> HeadTilt(string text)
    {
        A.Pose = "sit"; A.Tilt = -18; A.Wag = 0.5;
        Word("?");
        Say(text, 4);
        foreach (var _ in Wait(1.6)) yield return null;
        A.Tilt = 10;
        foreach (var _ in Wait(0.7)) yield return null;
        A.Tilt = 0;
        foreach (var _ in Wait(0.6)) yield return null;
    }

    IEnumerable<object?> Pounce()
    {
        if (On == null) yield break;
        FaceToward(G.CursorX);
        A.Pose = "pounce"; A.Wag = 1; A.Look = true;
        double t = 0;
        while (t < 0.45) { t += Dt; A.Tilt = Math.Sin(t * 30) * 3; yield return null; }
        A.Tilt = 0;
        double tx = Math.Clamp(G.CursorX - 30 * Facing, X - 140, X + 140);
        tx = Math.Clamp(tx, On.X1 + Margin(On), On.X2 - Margin(On));
        foreach (var _ in HopTo(tx, On.Y, On)) yield return null;
        Bark();
        A.Pose = "bow";
        foreach (var _ in Wait(1)) yield return null;
    }

    // ================================================================ lệnh từ menu nhà

    public IEnumerable<object?> Feed()
    {
        foreach (var _ in Wait(0.4)) yield return null;
        foreach (var _ in EatFromBowl(true, true)) yield return null;
    }

    public IEnumerable<object?> ChaseTreat()
    {
        if (InHouse) foreach (var _ in ExitHouse()) yield return null;
        if (On != null && On.Kind != PlatKind.Ground)
            foreach (var _ in GoToGround(X)) yield return null;
        A.Wag = 1; A.Mouth = "tongue";
        Say(Lines.Pick(S.Name, Lines.Treat), 3);
        Bark();
        double barkT = 0, jumpT = 0.6;
        int jumps = 0;
        bool caught = false;
        while (G.Treat != null && On != null)
        {
            var tr = G.Treat;
            barkT += Dt; jumpT += Dt;
            if (tr.Phase == TreatPhase.Bag)
            {
                double tx = tr.X - 46 * Facing * Size;
                double d = tx - X;
                double reach = Y - tr.Y;          // độ cao của treat so với chân bé
                A.LookAtX = tr.X; A.LookAtY = tr.Y;
                if (Math.Abs(d) > 24)
                {
                    A.Gait = 2; A.Pose = "run";
                    Facing = d > 0 ? 1 : -1;
                    X = Math.Clamp(X + Math.Sign(d) * Math.Min(Math.Abs(d), 270 * Dt), On.X1 + Margin(On), On.X2 - Margin(On));
                    if (Math.Abs(tr.X - X) < 30) FaceToward(tr.X);
                }
                else
                {
                    A.Gait = 0;
                    FaceToward(tr.X);
                    if (reach < 230 * Size && reach > 0)
                    {
                        A.Pose = "beg";
                        if (jumpT > 0.9)
                        {
                            jumpT = 0; jumps++;
                            double h = Math.Clamp(reach - 70 * Size, 20, 150);
                            foreach (var _ in JumpInPlace(h)) yield return null;
                            if (jumps >= 3 && G.Treat != null) { G.CatchTreat(); caught = true; break; }
                        }
                    }
                    else
                    {
                        A.Pose = "beg";
                        if (barkT > 1.6) { barkT = 0; Bark(); }
                    }
                }
                if (barkT > 2.2) { barkT = 0; Bark(); }
                yield return null;
            }
            else if (tr.Phase == TreatPhase.Falling || tr.Phase == TreatPhase.Ground)
            {
                A.LookAtX = tr.X; A.LookAtY = tr.Y;
                if (tr.Phase == TreatPhase.Ground)
                {
                    foreach (var _ in GoToGround(tr.X - 40 * Size, true)) yield return null;
                    FaceToward(tr.X);
                    if (G.Treat != null) { G.CatchTreat(); caught = true; }
                    break;
                }
                A.Pose = "beg";
                yield return null;
            }
            else break;
        }
        A.LookAtX = A.LookAtY = null;
        A.Gait = 0;
        if (!caught)
        {
            A.Pose = "sit"; A.EarsDown = true; A.Mouth = null;
            Say("Huh... where did the treat go?", 2.5);
            foreach (var _ in Wait(2)) yield return null;
            yield break;
        }
        // ăn treat
        A.Pose = "eat"; A.Chomp = true; A.Look = false;
        G.Play("chomp");
        double t = 0;
        while (t < 1.3) { t += Dt; yield return null; }
        A.Chomp = false; A.Pose = "sit"; A.Look = true; A.Eyes = "happy"; A.Wag = 1;
        S.Treats++;
        S.Hunger = Math.Min(100, S.Hunger + 6);
        Joy(15);
        Say(Lines.Pick(S.Name, Lines.GotTreat), 3);
        Hearts(4);
        foreach (var _ in Wait(2)) yield return null;
    }

    IEnumerable<object?> JumpInPlace(double h)
    {
        var plat = On;
        double y0 = Y;
        A.Pose = "pounce";
        foreach (var _ in Wait(0.08)) yield return null;
        On = null; A.Pose = "jump"; A.Flap = 1;
        double dur = 0.35 + h / 600, t = 0;
        while (t < 1)
        {
            t = Math.Min(1, t + Dt / dur);
            Y = y0 - 4 * h * t * (1 - t);
            yield return null;
        }
        Y = y0; On = plat; _seenVersion = -1; A.Flap = 0; _squash = 0.8;
        A.Pose = "beg";
    }

    public IEnumerable<object?> PlayFetch()
    {
        if (InHouse) foreach (var _ in ExitHouse()) yield return null;
        A.Wag = 1; A.Mouth = "tongue";
        double barkT = 0, idle = 0;
        bool told = false;
        while (G.Ball != null && On != null)
        {
            var b = G.Ball;
            barkT += Dt;
            A.LookAtX = b.X; A.LookAtY = b.Y;
            switch (b.State)
            {
                case BallState.Held:
                    idle = 0;
                    if (On.Kind != PlatKind.Ground) { foreach (var _ in GoToGround(X)) yield return null; yield return null; break; }
                    FaceToward(b.X);
                    A.Gait = 0; A.Pose = "pounce"; A.Wag = 1;
                    if (barkT > 1.8) { barkT = 0; Bark(); if (!told) { told = true; Say(Lines.Pick(S.Name, Lines.Fetch), 2); } }
                    yield return null;
                    break;

                case BallState.Flying:
                case BallState.Resting when !b.NearPet:
                    idle = 0;
                    if (On.Kind != PlatKind.Ground) { foreach (var _ in GoToGround(b.X, true)) yield return null; yield return null; break; }
                    {
                        double d = b.X - X - 38 * Facing * Size;
                        A.Gait = 2; A.Pose = "run";
                        if (Math.Abs(b.X - X) > 20) Facing = b.X > X ? 1 : -1;
                        X = Math.Clamp(X + Math.Sign(d) * Math.Min(Math.Abs(d), 300 * Dt), On.X1 + Margin(On), On.X2 - Margin(On));
                        var mouth = HeadPos;
                        bool low = b.Y > Y - 95 * Size;
                        if (Math.Abs(b.X - mouth.x) < 34 && low)
                        {
                            G.PickUpBall();
                            A.Gait = 0;
                            foreach (var _ in ReturnBall()) yield return null;
                        }
                        else if (b.State == BallState.Flying && Math.Abs(b.X - mouth.x) < 60 && b.Y < Y - 95 * Size && b.Y > Y - 220 * Size && b.Vy > 0)
                        {
                            // bắt bóng trên không!
                            A.Gait = 0;
                            double h = Math.Clamp(Y - b.Y - 60 * Size, 30, 150);
                            foreach (var _ in JumpInPlace(h))
                            {
                                if (G.Ball != null && G.Ball.State == BallState.Flying && Math.Abs(G.Ball.X - HeadPos.x) < 45 && Math.Abs(G.Ball.Y - HeadPos.y) < 45)
                                    G.PickUpBall();
                                yield return null;
                            }
                            if (G.Ball != null && G.Ball.State == BallState.Carried)
                            {
                                Word("Got it!");
                                foreach (var _ in ReturnBall()) yield return null;
                            }
                        }
                    }
                    yield return null;
                    break;

                case BallState.Resting:
                    // bóng nằm cạnh bé, chờ bạn ném tiếp
                    idle += Dt;
                    A.Gait = 0;
                    FaceToward(G.CursorX);
                    if (idle < 25)
                    {
                        A.Pose = "beg"; A.Wag = 1;
                        if (barkT > 3.5) { barkT = 0; Bark(); }
                    }
                    else { A.Pose = "lie"; A.Wag = 0.3; }
                    yield return null;
                    break;

                default:
                    yield return null;
                    break;
            }
        }
        A.LookAtX = A.LookAtY = null;
        A.Gait = 0;
    }

    IEnumerable<object?> ReturnBall()
    {
        A.Mouth = "closed";
        double tx = Math.Clamp(G.CursorX, X - 700, X + 700);
        foreach (var _ in GoToGround(tx, true)) yield return null;
        FaceToward(G.CursorX);
        A.Pose = "sit";
        foreach (var _ in Wait(0.3)) yield return null;
        G.DropBall();
        S.Fetches++;
        Joy(6);
        A.Mouth = "tongue"; A.Wag = 1;
        if (R.Next(2) == 0) Say(Lines.Pick(S.Name, Lines.Fetch), 2.2);
        Bark();
    }

    public IEnumerable<object?> EatCake()
    {
        foreach (var _ in ExitHouse()) yield return null;
        foreach (var _ in GoToGround(G.House.CakeX - 50 * Size, true)) yield return null;
        Facing = 1;
        A.Pose = "eat"; A.Chomp = true; A.Look = false; A.Wag = 1;
        for (int s = 3; s > 0; s--)
        {
            G.Play("chomp");
            double t = 0;
            while (t < 1.8)
            {
                t += Dt;
                yield return null;
            }
            G.House.SetCakeSlices(s - 1);
            var p = G.House.Local(G.House.CakeX, Y - 20);
            G.House.Fx.Crumbs(p.X, p.Y);
        }
        A.Chomp = false;
        G.CakeFinished();
        A.Pose = "sit"; A.Eyes = "happy"; A.Mouth = "tongue"; A.Look = true;
        Say($"Yummy cake! {S.Name} thanks you so much ♥", 4);
        Hearts(5);
        Joy(30);
        S.Hunger = Math.Min(100, S.Hunger + 20);
        foreach (var _ in Wait(1.5)) yield return null;
        foreach (var _ in ChaseTail()) yield return null;
    }

    public IEnumerable<object?> Celebrate(string text)
    {
        A.Pose = "sit"; A.Wag = 1; A.Mouth = "tongue"; A.Eyes = "happy";
        Say(text, 5);
        Hearts(4);
        foreach (var _ in Wait(0.6)) yield return null;
        if (On != null) foreach (var _ in HopTo(X, Y, On)) yield return null;
        Bark();
        foreach (var _ in Wait(2)) yield return null;
    }

    public IEnumerable<object?> SayHello(string text)
    {
        A.Pose = "sit"; A.Wag = 1; A.Mouth = "tongue";
        G.Play("sparkle");
        var p = G.PW.WorldToLocal(X, Y - 60 * Size);
        G.PW.Fx.Sparkles(p.X, p.Y, 8, 50);
        Say(text, 4.5);
        foreach (var _ in Wait(2.5)) yield return null;
    }
}
