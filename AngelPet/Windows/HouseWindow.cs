using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AngelPet.Core;
using AngelPet.Visual;

namespace AngelPet.Windows;

/// <summary>Nhà của bé ở góc màn hình + bát ăn, bát nước, bánh sinh nhật và menu bong bóng.</summary>
public sealed class HouseWindow : OverlayWindow
{
    public const double W = 520, H = 345;
    const double HouseLeft = W - 140, HouseTop = H - Art.HouseH;
    const double WaterLeft = HouseLeft - 55, FoodLeft = HouseLeft - 108, CakeLeft = HouseLeft - 168;
    const double MenuCx = HouseLeft + 65, MenuCy = HouseTop + 5;

    public readonly Fx Fx = new();
    readonly TextBlock _namePlate;
    readonly UIElement _foodFill, _waterFill;
    readonly ScaleTransform _foodScale = new(1, 1, 23, 10), _waterScale = new(1, 1, 23, 9);
    readonly Canvas _cake;
    readonly UIElement[] _cakeSlices;
    readonly UIElement _flame;
    readonly Canvas _house;
    readonly ScaleTransform _houseSquash = new(1, 1, Art.HouseW / 2, Art.HouseH);
    readonly List<(Canvas el, ScaleTransform sc, double delay)> _menu = new();
    double _menuTime, _menuAge;
    double _shownFood, _shownWater, _t, _squash;

    public double OriginX, OriginY;
    public event Action<string>? MenuChosen;
    public event Action? HouseClicked;

    public HouseWindow() : base(W, H)
    {
        _house = Art.House(out _namePlate);
        _house.RenderTransform = _houseSquash;
        Canvas.SetLeft(_house, HouseLeft); Canvas.SetTop(_house, HouseTop);
        _house.Cursor = Cursors.Hand;
        _house.MouseLeftButtonDown += (_, e) => { e.Handled = true; _squash = 1; HouseClicked?.Invoke(); };

        var food = Art.FoodBowl(out _foodFill);
        _foodFill.RenderTransform = _foodScale;
        Canvas.SetLeft(food, FoodLeft); Canvas.SetTop(food, H - Art.BowlH);
        food.Cursor = Cursors.Hand;
        food.MouseLeftButtonDown += (_, e) => { e.Handled = true; MenuChosen?.Invoke("feed"); };

        var water = Art.WaterBowl(out _waterFill);
        _waterFill.RenderTransform = _waterScale;
        Canvas.SetLeft(water, WaterLeft); Canvas.SetTop(water, H - Art.BowlH);
        water.Cursor = Cursors.Hand;
        water.MouseLeftButtonDown += (_, e) => { e.Handled = true; MenuChosen?.Invoke("feed"); };

        _cake = Art.Cake(out _cakeSlices, out _flame);
        Canvas.SetLeft(_cake, CakeLeft); Canvas.SetTop(_cake, H - Art.CakeH);
        _cake.Visibility = Visibility.Collapsed;
        _cake.Cursor = Cursors.Hand;
        _cake.MouseLeftButtonDown += (_, e) => { e.Handled = true; MenuChosen?.Invoke("cake"); };

        Root.Children.Add(food);
        Root.Children.Add(water);
        Root.Children.Add(_cake);
        Root.Children.Add(_house);
        Root.Children.Add(Fx.Layer);
    }

    public void SetName(string name) => _namePlate.Text = name;

    public void Place(RectD work, double scale)
    {
        OriginX = work.Right - W - 4;
        OriginY = work.Bottom - H;
        MoveTo(OriginX, OriginY, scale);
    }

    // ---------------------------------------------------------- toạ độ thế giới
    public double GroundY => OriginY + H;
    public double DoorX => OriginX + HouseLeft + Art.DoorRect.X + Art.DoorRect.Width / 2;
    public double HouseLeftX => OriginX + HouseLeft;
    public double HouseRightX => OriginX + HouseLeft + Art.HouseW;
    public double FoodX => OriginX + FoodLeft + Art.BowlW / 2;
    public double WaterX => OriginX + WaterLeft + Art.BowlW / 2;
    public double CakeX => OriginX + CakeLeft + Art.CakeW / 2;
    public RectD DoorWorld => new(OriginX + HouseLeft + Art.DoorRect.X, OriginY + HouseTop + Art.DoorRect.Y,
                                  Art.DoorRect.Width, Art.DoorRect.Height);
    public RectD HouseRectWorld => new(OriginX + HouseLeft - 2, OriginY + HouseTop + 2, Art.HouseW + 4, Art.HouseH - 2);
    public Point Local(double wx, double wy) => new(wx - OriginX, wy - OriginY);

    // ---------------------------------------------------------- bánh
    public bool CakeVisible => _cake.Visibility == Visibility.Visible;

    public void ShowCake(bool show, int slices = 3)
    {
        _cake.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        SetCakeSlices(slices);
    }

    public void SetCakeSlices(int n)
    {
        for (int i = 0; i < _cakeSlices.Length; i++)
            _cakeSlices[i].Visibility = i < n ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---------------------------------------------------------- menu bong bóng hình vòng cung
    public bool MenuOpen => _menu.Count > 0;

    public void OpenMenu(bool birthday, bool update)
    {
        CloseMenu();
        var items = new List<(string key, Canvas icon, string label, Color ring)>
        {
            ("feed", Art.IconFood(), "Feed", Color.FromRgb(0xE0, 0x4E, 0x5A)),
            ("treat", Art.IconBone(), "Treat", Color.FromRgb(0xD9, 0x95, 0x5F)),
            ("home", Art.IconHome(), "Home", Color.FromRgb(0x8E, 0x6C, 0xD8)),
            ("fetch", Art.IconBall(), "Fetch", Color.FromRgb(0x9E, 0xB0, 0x1E)),
        };
        items.Add(("settings", Art.IconGear(), "Settings", Color.FromRgb(0x6C, 0x7A, 0x89)));
        if (birthday) items.Add(("cake", Art.IconCake(), "Cake", Color.FromRgb(0xFF, 0x6B, 0x8E)));
        if (update) items.Add(("update", Art.IconUpdate(), "Update!", Color.FromRgb(0x2E, 0xB8, 0x72)));

        // nhiều bong bóng thì vòng cung rộng hơn để không chồng lên nhau
        double a0 = -178, a1 = -76;
        double MenuR = items.Count <= 5 ? 135 : items.Count == 6 ? 160 : 185;
        for (int i = 0; i < items.Count; i++)
        {
            var (key, icon, label, ring) = items[i];
            double a = (items.Count == 1 ? (a0 + a1) / 2 : a0 + (a1 - a0) * i / (items.Count - 1)) * Math.PI / 180;
            double cx = MenuCx + MenuR * Math.Cos(a), cy = MenuCy + MenuR * Math.Sin(a);
            var bubble = Art.MenuBubble(icon, label, ring);
            var sc = new ScaleTransform(0, 0, 42, 28);
            bubble.RenderTransform = sc;
            Canvas.SetLeft(bubble, cx - 42); Canvas.SetTop(bubble, cy - 28);
            string k = key;
            bubble.MouseLeftButtonDown += (_, e) => { e.Handled = true; CloseMenu(); MenuChosen?.Invoke(k); };
            bubble.MouseEnter += (_, _) => { sc.ScaleX = sc.ScaleY = 1.12; };
            bubble.MouseLeave += (_, _) => { sc.ScaleX = sc.ScaleY = 1.0; };
            Root.Children.Add(bubble);
            _menu.Add((bubble, sc, i * 0.05));
        }
        _menuTime = 9;
        _menuAge = 0;
    }

    public void CloseMenu()
    {
        foreach (var m in _menu) Root.Children.Remove(m.el);
        _menu.Clear();
    }

    // ---------------------------------------------------------- cập nhật mỗi khung hình
    public void Tick(double dt, double food, double water)
    {
        _t += dt;
        Fx.Update(dt);

        _shownFood += (food - _shownFood) * Math.Min(1, dt * 4);
        _shownWater += (water - _shownWater) * Math.Min(1, dt * 4);
        _foodFill.Opacity = _shownFood < 2 ? 0 : 1;
        _foodScale.ScaleX = 0.55 + 0.45 * _shownFood / 100;
        _foodScale.ScaleY = 0.3 + 0.7 * _shownFood / 100;
        _waterFill.Opacity = _shownWater < 2 ? 0 : 0.35 + 0.65 * _shownWater / 100;
        _waterScale.ScaleX = 0.6 + 0.4 * _shownWater / 100;

        // ngọn nến lung linh
        _flame.Opacity = 0.75 + 0.25 * Math.Sin(_t * 23) * Math.Sin(_t * 7);

        // nhà nhún khi bấm
        if (_squash > 0)
        {
            _squash = Math.Max(0, _squash - dt * 4);
            double s = Math.Sin(_squash * Math.PI) * 0.08;
            _houseSquash.ScaleX = 1 + s; _houseSquash.ScaleY = 1 - s;
        }

        if (_menu.Count > 0)
        {
            _menuAge += dt;
            foreach (var (el, sc, delay) in _menu)
            {
                double t = Math.Clamp((_menuAge - delay) / 0.28, 0, 1);
                if (t < 1)
                {
                    double s = 1 + 2.70158 * Math.Pow(t - 1, 3) + 1.70158 * Math.Pow(t - 1, 2); // easeOutBack
                    sc.ScaleX = sc.ScaleY = s;
                }
                el.Opacity = Math.Clamp((_menuTime - 0) / 0.6, 0, 1);
            }
            _menuTime -= dt;
            if (_menuTime <= 0) CloseMenu();
        }
    }
}
