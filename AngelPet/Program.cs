using System;
using System.Globalization;
using System.Threading;
using System.Windows;
using AngelPet.Core;
using AngelPet.Logic;

namespace AngelPet;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Giữ định dạng ngày theo máy nhưng dùng dấu chấm thập phân (cần cho chuỗi đường vẽ vector)
        var culture = (CultureInfo)CultureInfo.CurrentCulture.Clone();
        culture.NumberFormat = CultureInfo.InvariantCulture.NumberFormat;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.CurrentCulture = culture;

        using var mutex = new Mutex(true, "AngelPet_SingleInstance_v1", out bool first);
        if (!first)
        {
            // vừa cập nhật xong: chờ bản cũ thoát hẳn rồi chạy tiếp
            bool updated = Array.IndexOf(args, "--updated") >= 0;
            bool got = false;
            if (updated)
            {
                try { got = mutex.WaitOne(TimeSpan.FromSeconds(20)); }
                catch (AbandonedMutexException) { got = true; }
            }
            if (!got) return;   // đã có một bé đang chạy rồi
        }
        Updater.CleanupOld();

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) =>
        {
            SaveStore.Log("Unhandled: " + e.Exception);
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => SaveStore.Log("Fatal: " + e.ExceptionObject);

        app.Startup += (_, _) =>
        {
            var data = SaveStore.Load();
            if (string.IsNullOrWhiteSpace(data.Name))
            {
                var setup = new SetupWindow(data, true);
                if (setup.ShowDialog() != true) { app.Shutdown(); return; }
                data.Name = setup.PetName;
                data.BirthDay = setup.Day; data.BirthMonth = setup.Month; data.BirthYear = setup.Year;
                data.FirstMet = DateTime.Now;
                data.LastSaved = DateTime.Now;
                SaveStore.Save(data);
            }
            var game = new Game(data);
            game.Start();
        };
        app.Run();
    }
}
