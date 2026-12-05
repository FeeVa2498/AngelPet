using System;
using Microsoft.Win32;
using AngelPet.Core;
using Forms = System.Windows.Forms;

namespace AngelPet.Logic;

/// <summary>Icon ở khay hệ thống (góc phải taskbar) với menu cài đặt.</summary>
public sealed class Tray : IDisposable
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    readonly Game G;
    readonly Forms.NotifyIcon _icon;
    readonly Forms.ToolStripMenuItem _header, _mute, _autostart, _windows, _icons, _hide, _update;
    readonly Forms.ToolStripMenuItem[] _coat, _size;

    public Tray(Game g)
    {
        G = g;
        var menu = new Forms.ContextMenuStrip();

        _header = new Forms.ToolStripMenuItem(g.S.Name) { Enabled = false };
        menu.Items.Add(_header);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(new Forms.ToolStripMenuItem("Feed", null, (_, _) => G.CmdFeed()));
        menu.Items.Add(new Forms.ToolStripMenuItem("Give a treat", null, (_, _) => G.CmdTreat()));
        menu.Items.Add(new Forms.ToolStripMenuItem("Play fetch", null, (_, _) => G.CmdFetch()));
        menu.Items.Add(new Forms.ToolStripMenuItem("Call home", null, (_, _) => G.CmdHome()));
        menu.Items.Add(new Forms.ToolStripSeparator());

        _windows = new Forms.ToolStripMenuItem("Walk on windows", null, (_, _) =>
        {
            G.S.WalkOnWindows = !G.S.WalkOnWindows; Sync();
        });
        _icons = new Forms.ToolStripMenuItem("Play with desktop icons", null, (_, _) =>
        {
            G.S.PlayWithIcons = !G.S.PlayWithIcons; Sync();
        });
        menu.Items.Add(_windows);
        menu.Items.Add(_icons);

        var coat = new Forms.ToolStripMenuItem("Coat");
        string[] coatNames = { "Auto (by season)", "Always wear", "Never wear" };
        _coat = new Forms.ToolStripMenuItem[3];
        for (int i = 0; i < 3; i++)
        {
            int mode = i;
            _coat[i] = new Forms.ToolStripMenuItem(coatNames[i], null, (_, _) => { G.S.CoatMode = mode; G.ForceDateCheck(); Sync(); });
            coat.DropDownItems.Add(_coat[i]);
        }
        menu.Items.Add(coat);

        var size = new Forms.ToolStripMenuItem("Size");
        (string name, double v)[] sizes = { ("Small", 0.8), ("Medium", 1.0), ("Large", 1.25), ("Extra large", 1.5) };
        _size = new Forms.ToolStripMenuItem[sizes.Length];
        for (int i = 0; i < sizes.Length; i++)
        {
            double v = sizes[i].v;
            _size[i] = new Forms.ToolStripMenuItem(sizes[i].name, null, (_, _) => { G.S.Size = v; Sync(); }) { Tag = v };
            size.DropDownItems.Add(_size[i]);
        }
        menu.Items.Add(size);

        _mute = new Forms.ToolStripMenuItem("Mute", null, (_, _) => { G.S.Muted = !G.S.Muted; Sync(); });
        _autostart = new Forms.ToolStripMenuItem("Start with Windows", null, (_, _) =>
        {
            G.S.AutoStart = !G.S.AutoStart; ApplyAutoStart(G.S.AutoStart); Sync();
        });
        menu.Items.Add(_mute);
        menu.Items.Add(_autostart);
        menu.Items.Add(new Forms.ToolStripMenuItem("Change name & birthday...", null, (_, _) => G.OpenSettings()));
        _update = new Forms.ToolStripMenuItem("Check for updates", null, (_, _) =>
        {
            if (G.Update != null) _ = G.ApplyUpdate();
            else _ = G.CheckForUpdate(true);
        });
        menu.Items.Add(_update);
        _hide = new Forms.ToolStripMenuItem("Hide pet", null, (_, _) => { G.UserHidden = !G.UserHidden; Sync(); });
        menu.Items.Add(_hide);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(new Forms.ToolStripMenuItem("Exit", null, (_, _) => G.Shutdown()));

        System.Drawing.Icon? icon = null;
        try { if (Environment.ProcessPath is string p) icon = System.Drawing.Icon.ExtractAssociatedIcon(p); } catch { }

        _icon = new Forms.NotifyIcon
        {
            Icon = icon ?? System.Drawing.SystemIcons.Application,
            Text = g.S.Name,
            Visible = true,
            ContextMenuStrip = menu,
        };
        _icon.DoubleClick += (_, _) => { if (G.UserHidden) { G.UserHidden = false; Sync(); } else G.CmdHome(); };
        if (G.S.AutoStart) ApplyAutoStart(true);   // cập nhật đường dẫn nếu file exe đã bị di chuyển
        Sync();
    }

    public void SetUpdate(UpdateInfo u)
    {
        _update.Text = $"Update to {u.Tag} ★";
        try { _icon.ShowBalloonTip(6000, "Angel Pet", $"A new version ({u.Tag}) is available! Click {G.S.Name}'s house to update.", Forms.ToolTipIcon.Info); }
        catch { }
    }

    public void Sync()
    {
        _header.Text = $"♥ {G.S.Name}  ({Updater.CurrentText})";
        _mute.Checked = G.S.Muted;
        _autostart.Checked = G.S.AutoStart;
        _windows.Checked = G.S.WalkOnWindows;
        _icons.Checked = G.S.PlayWithIcons;
        _hide.Text = G.UserHidden ? "Show pet" : "Hide pet";
        for (int i = 0; i < _coat.Length; i++) _coat[i].Checked = G.S.CoatMode == i;
        foreach (var s in _size) s.Checked = s.Tag is double v && Math.Abs(v - G.S.Size) < 0.01;
        SaveStore.Save(G.S);
        UpdateTooltip();
    }

    public void UpdateTooltip()
    {
        var s = G.S;
        string text = $"{s.Name} – food {s.Hunger:0}% · water {s.Thirst:0}% · joy {s.Happy:0}%";
        _icon.Text = text.Length > 63 ? text[..63] : text;
    }

    static void ApplyAutoStart(bool on)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
            if (on && Environment.ProcessPath is string path) key.SetValue("AngelPet", $"\"{path}\"");
            else key.DeleteValue("AngelPet", false);
        }
        catch (Exception ex) { SaveStore.Log("AutoStart: " + ex.Message); }
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
