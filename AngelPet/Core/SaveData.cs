using System;
using System.IO;
using System.Text.Json;

namespace AngelPet.Core;

/// <summary>Mọi thứ cần nhớ giữa các lần mở app. Lưu ở %AppData%\AngelPet\save.json</summary>
public sealed class SaveData
{
    public string Name { get; set; } = "";
    public int BirthDay { get; set; }      // 0 = chưa đặt
    public int BirthMonth { get; set; }
    public int BirthYear { get; set; }     // 0 = không rõ năm

    public double Hunger { get; set; } = 80;   // 100 = no
    public double Thirst { get; set; } = 80;
    public double Energy { get; set; } = 90;
    public double Happy { get; set; } = 85;
    public double Food { get; set; } = 60;     // lượng thức ăn trong bát 0..100
    public double Water { get; set; } = 60;

    public bool Muted { get; set; }
    public bool AutoStart { get; set; }
    public int CoatMode { get; set; }          // 0 = tự động theo mùa, 1 = luôn mặc, 2 = không mặc
    public double Size { get; set; } = 1.0;
    public bool WalkOnWindows { get; set; } = true;
    public bool PlayWithIcons { get; set; } = true;

    public string LastCakeDate { get; set; } = "";
    public DateTime LastSaved { get; set; } = DateTime.Now;
    public DateTime FirstMet { get; set; } = DateTime.Now;
    public int Pets { get; set; }
    public int Treats { get; set; }
    public int Fetches { get; set; }

    public bool HasBirthday => BirthDay > 0 && BirthMonth > 0;

    public bool IsBirthday(DateTime d) => HasBirthday && d.Day == BirthDay && d.Month == BirthMonth;

    public void Clamp()
    {
        Hunger = Math.Clamp(Hunger, 0, 100); Thirst = Math.Clamp(Thirst, 0, 100);
        Energy = Math.Clamp(Energy, 0, 100); Happy = Math.Clamp(Happy, 0, 100);
        Food = Math.Clamp(Food, 0, 100); Water = Math.Clamp(Water, 0, 100);
        Size = Math.Clamp(Size, 0.6, 1.6);
    }
}

public static class SaveStore
{
    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AngelPet");
    static string FilePath => Path.Combine(Dir, "save.json");
    static string BackupPath => Path.Combine(Dir, "save.backup.json");
    static readonly JsonSerializerOptions Opt = new() { WriteIndented = true };

    public static bool Exists => File.Exists(FilePath);

    public static SaveData Load()
    {
        // thử file chính trước, hỏng thì lấy bản sao lưu
        foreach (var path in new[] { FilePath, BackupPath })
        {
            try
            {
                if (!File.Exists(path)) continue;
                var d = JsonSerializer.Deserialize<SaveData>(File.ReadAllText(path), Opt);
                if (d != null && !string.IsNullOrWhiteSpace(d.Name)) { d.Clamp(); return d; }
            }
            catch (Exception ex) { Log($"Load {Path.GetFileName(path)}: " + ex.Message); }
        }
        return new SaveData();
    }

    public static void Save(SaveData d)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            d.LastSaved = DateTime.Now;
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(d, Opt));
            File.Copy(tmp, FilePath, true);
            File.Delete(tmp);
            // sao lưu mỗi ngày một lần
            if (!string.IsNullOrWhiteSpace(d.Name) &&
                (!File.Exists(BackupPath) || (DateTime.Now - File.GetLastWriteTime(BackupPath)).TotalHours > 24))
                File.Copy(FilePath, BackupPath, true);
        }
        catch (Exception ex) { Log("Save: " + ex.Message); }
    }

    public static void Log(string msg)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.AppendAllText(Path.Combine(Dir, "log.txt"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {msg}{Environment.NewLine}");
        }
        catch { }
    }
}
