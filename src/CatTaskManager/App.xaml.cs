using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace CatTaskManager;

public partial class App : Application
{
    public static bool Quitting;
    Mutex? single;
    Tray? tray;
    MainWindow? win;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Theme.Apply(Theme.SystemIsLight());
        DispatcherUnhandledException += OnCrash;

        var args = e.Args;
        if (args.Length > 0 && SelfTest.IsTestMode(args[0]))
        {
            Dispatcher.InvokeAsync(async () => Shutdown(await SelfTest.RunAsync(args)));
            return;
        }

        single = new Mutex(true, @"Local\CatTaskManager.dev129", out bool first);
        if (!first)
        {
            MessageBox.Show("Cat Task Manager is already running. Look for the cat in the tray.", "Cat Task Manager");
            Shutdown();
            return;
        }

        win = new MainWindow();
        tray = new Tray(() => win.ShowFromTray(), Quit);
        win.MoodChanged += tray.SetMood;
        win.StatsChanged += tray.SetStats;
        win.HiddenToTray += tray.HintOnce;
        tray.SetMood(win.CurrentMood);
        if (!args.Contains("--tray")) win.Show();
    }

    void Quit()
    {
        Quitting = true;
        tray?.Dispose();
        win?.Close();
        Shutdown();
    }

    void OnCrash(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CatTaskManager");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "crash.log"), $"{DateTime.Now:u} {e.Exception}\n\n");
        }
        catch { }
        if (SelfTest.Active) { Console.Error.WriteLine(e.Exception); e.Handled = true; Shutdown(3); }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        tray?.Dispose();
        single?.Dispose();
        base.OnExit(e);
    }
}
