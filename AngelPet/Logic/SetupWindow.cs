using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AngelPet.Core;
using AngelPet.Visual;

namespace AngelPet.Logic;

/// <summary>Cửa sổ đặt tên và ngày sinh cho bé (hiện ở lần chạy đầu tiên, hoặc từ menu khay).</summary>
public sealed class SetupWindow : Window
{
    readonly TextBox _name;
    readonly DatePicker _date;
    readonly CheckBox _noBirthday, _noYear;

    public string PetName { get; private set; } = "";
    public int Day { get; private set; }
    public int Month { get; private set; }
    public int Year { get; private set; }

    public SetupWindow(SaveData s, bool firstRun = false)
    {
        Title = "Angel Pet";
        Width = 420;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Art.B(0xFB, 0xF7, 0xFF);
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 14;
        Topmost = true;

        var stack = new StackPanel { Margin = new Thickness(26, 18, 26, 22) };

        // hình bé ngồi vẫy đuôi
        var rig = new DogRig();
        rig.Update("sit", 0, false, true);
        var host = new Canvas { Width = 1, Height = 1 };
        rig.Canvas.RenderTransform = new MatrixTransform(1.5, 0, 0, 1.5, 0, 0);
        host.Children.Add(rig.Canvas);
        var holder = new Grid { Height = 175, HorizontalAlignment = HorizontalAlignment.Center, Width = 1 };
        host.Margin = new Thickness(0, 168, 0, 0);
        holder.Children.Add(host);
        stack.Children.Add(holder);

        stack.Children.Add(new TextBlock
        {
            Text = firstRun ? "Welcome back, little angel ♥" : $"{s.Name}'s profile ♥", FontSize = 20, FontWeight = FontWeights.Bold,
            Foreground = Art.B(0x4A, 0x3A, 0x6B), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 14),
        });

        stack.Children.Add(Label("Pet's name"));
        _name = new TextBox { Text = s.Name, Padding = new Thickness(6, 4, 6, 4), MaxLength = 24 };
        stack.Children.Add(_name);

        stack.Children.Add(Label("Pet's birthday"));
        DateTime? initial = null;
        if (s.HasBirthday)
        {
            try { initial = new DateTime(s.BirthYear > 0 ? s.BirthYear : 2000, s.BirthMonth, s.BirthDay); } catch { }
        }
        _date = new DatePicker { SelectedDate = initial, DisplayDateEnd = DateTime.Today, Padding = new Thickness(4, 3, 4, 3) };
        stack.Children.Add(_date);

        _noYear = new CheckBox
        {
            Content = "I don't remember the year (only day and month)", Margin = new Thickness(0, 8, 0, 0),
            IsChecked = s.HasBirthday && s.BirthYear == 0,
        };
        _noBirthday = new CheckBox { Content = "I don't know the birthday", Margin = new Thickness(0, 4, 0, 0), IsChecked = false };
        stack.Children.Add(_noYear);
        stack.Children.Add(_noBirthday);

        var ok = new Button
        {
            Content = firstRun ? "Start ♥" : "Save ♥", IsDefault = true, Margin = new Thickness(0, 18, 0, 0), Padding = new Thickness(10, 7, 10, 7),
            Background = Art.B(0x8E, 0x6C, 0xD8), Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, BorderThickness = new Thickness(0),
        };
        ok.Click += (_, _) => Confirm();
        stack.Children.Add(ok);

        Content = stack;
        Loaded += (_, _) => { _name.Focus(); _name.SelectAll(); };
    }

    static TextBlock Label(string text) => new()
    {
        Text = text, FontWeight = FontWeights.SemiBold, Foreground = Art.B(0x4A, 0x3A, 0x6B), Margin = new Thickness(0, 10, 0, 4),
    };

    void Confirm()
    {
        string name = _name.Text.Trim();
        if (name.Length == 0)
        {
            MessageBox.Show(this, "Please give your pet a name!", Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        PetName = name;
        if (_noBirthday.IsChecked == true || _date.SelectedDate is not DateTime d)
        {
            if (_noBirthday.IsChecked != true)
            {
                var r = MessageBox.Show(this, "You haven't picked a birthday. Skip it?", Title,
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (r != MessageBoxResult.Yes) return;
            }
            Day = Month = Year = 0;
        }
        else
        {
            Day = d.Day; Month = d.Month; Year = _noYear.IsChecked == true ? 0 : d.Year;
        }
        DialogResult = true;
    }
}
