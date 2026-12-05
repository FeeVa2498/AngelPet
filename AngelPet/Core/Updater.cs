using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AngelPet.Core;

public sealed class UpdateInfo
{
    public Version Version = new(0, 0, 0);
    public string Tag = "";
    public string DownloadUrl = "";
    public string PageUrl = "";
    public string Notes = "";
}

/// <summary>
/// Tự cập nhật từ GitHub Releases. Repo được GitHub Actions gắn vào lúc build (-p:UpdateRepo=owner/repo).
/// Dữ liệu của bé nằm ở %AppData%, không nằm cạnh file exe, nên cập nhật không làm mất tiến trình.
/// </summary>
public static class Updater
{
    public static string? Repo
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "UpdateRepo")?.Value;
            return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        }
    }

    public static Version Current => Normalize(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0));

    public static string CurrentText => $"v{Current.Major}.{Current.Minor}.{Current.Build}";

    static Version Normalize(Version v) => new(v.Major, Math.Max(0, v.Minor), Math.Max(0, v.Build));

    static HttpClient Http()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("AngelPet-Updater");
        return http;
    }

    /// <summary>Trả về bản mới hơn nếu có, ngược lại null.</summary>
    public static async Task<UpdateInfo?> CheckAsync()
    {
        var repo = Repo;
        if (repo == null) return null;
        try
        {
            using var http = Http();
            var json = await http.GetStringAsync($"https://api.github.com/repos/{repo}/releases/latest");
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            string tag = root.GetProperty("tag_name").GetString() ?? "";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var ver)) return null;
            ver = Normalize(ver);
            if (ver <= Current) return null;

            string url = "";
            foreach (var a in root.GetProperty("assets").EnumerateArray())
                if (string.Equals(a.GetProperty("name").GetString(), "AngelPet.exe", StringComparison.OrdinalIgnoreCase))
                    url = a.GetProperty("browser_download_url").GetString() ?? "";
            if (url.Length == 0) return null;   // bản release chưa build xong

            return new UpdateInfo
            {
                Version = ver,
                Tag = tag,
                DownloadUrl = url,
                PageUrl = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "",
                Notes = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "",
            };
        }
        catch (Exception ex)
        {
            SaveStore.Log("Update check: " + ex.Message);
            return null;
        }
    }

    /// <summary>
    /// Tải exe mới, đổi tên exe đang chạy thành .old (Windows cho phép), đặt exe mới vào chỗ cũ rồi mở nó.
    /// Trả về true nếu đã khởi động bản mới; khi đó app hiện tại cần thoát.
    /// </summary>
    public static async Task<bool> ApplyAsync(UpdateInfo info)
    {
        string? exe = Environment.ProcessPath;
        if (exe == null) return false;
        string newPath = exe + ".new", oldPath = exe + ".old";
        try
        {
            using (var http = Http())
            using (var resp = await http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                resp.EnsureSuccessStatusCode();
                await using var src = await resp.Content.ReadAsStreamAsync();
                await using var dst = File.Create(newPath);
                await src.CopyToAsync(dst);
            }
            if (new FileInfo(newPath).Length < 1_000_000) throw new IOException("File tải về quá nhỏ");

            if (File.Exists(oldPath)) File.Delete(oldPath);
            File.Move(exe, oldPath);
            File.Move(newPath, exe);
            Process.Start(new ProcessStartInfo(exe, "--updated") { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            SaveStore.Log("Update apply: " + ex.Message);
            try
            {
                if (!File.Exists(exe) && File.Exists(oldPath)) File.Move(oldPath, exe);   // khôi phục nếu lỗi giữa chừng
                if (File.Exists(newPath)) File.Delete(newPath);
            }
            catch { }
            return false;
        }
    }

    /// <summary>Xoá file .old còn sót lại sau lần cập nhật trước (thử vài lần vì bản cũ có thể chưa thoát hẳn).</summary>
    public static void CleanupOld()
    {
        string? exe = Environment.ProcessPath;
        if (exe == null) return;
        string oldPath = exe + ".old";
        if (!File.Exists(oldPath)) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            for (int i = 0; i < 20; i++)
            {
                try { File.Delete(oldPath); return; }
                catch { Thread.Sleep(1000); }
            }
        });
    }

    public static void OpenPage(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }
}
