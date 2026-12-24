using System;
using CatTaskManager.Core;
using WinForms = System.Windows.Forms;

namespace CatTaskManager;

/// <summary>Tray icon whose cat face follows the mood. Right-click for Open / Start with Windows / Quit.</summary>
sealed class Tray : IDisposable
{
    readonly WinForms.NotifyIcon icon;
    System.Drawing.Icon? current;
    Mood shown = (Mood)(-1);
    bool hinted;

    public Tray(Action open, Action quit)
    {
        icon = new WinForms.NotifyIcon { Text = "Cat Task Manager", Visible = true };
        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("Open Cat Task Manager", null, (_, _) => open());
        var startup = new WinForms.ToolStripMenuItem("Start with Windows") { CheckOnClick = true, Checked = StartupRegistry.IsOn() };
        startup.CheckedChanged += (_, _) => { try { StartupRegistry.Set(startup.Checked); } catch { startup.Checked = StartupRegistry.IsOn(); } };
        menu.Items.Add(startup);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Quit", null, (_, _) => quit());
        icon.ContextMenuStrip = menu;
        icon.DoubleClick += (_, _) => open();
        SetMood(Mood.Normal);
    }

    public bool HasIcon => icon.Icon != null;

    public void SetMood(Mood m)
    {
        if (m == shown) return;
        shown = m;
        var old = current;
        current = CatRenderer.TrayIcon(m);
        icon.Icon = current;
        CatRenderer.FreeIcon(old);
    }

    public void SetStats(double cpu, double ram)
    {
        var t = $"Cat Task Manager  ·  CPU {cpu:0}%  ·  RAM {ram:0}%";
        icon.Text = t.Length > 63 ? t[..63] : t;
    }

    public void HintOnce()
    {
        if (hinted) return;
        hinted = true;
        icon.ShowBalloonTip(3000, "Cat Task Manager", "I'm still here in the tray. Right-click me to quit.", WinForms.ToolTipIcon.Info);
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        CatRenderer.FreeIcon(current);
        current = null;
    }
}
