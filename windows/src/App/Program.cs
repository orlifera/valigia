using System;
using System.Windows;
using Kit;

namespace Valigia;

static class Program
{
    static MainWindow window = null!;

    [STAThread]
    static int Main(string[] a) { _ = Here.DataFolder; return Command.Run(a) ?? Host.Run("Valigia", Start, () => window.Front()); }

    static void Start()
    {
        if (Host.Env("LOOK") != null) Application.Current.ThemeMode = Theme.Dark ? ThemeMode.Dark : ThemeMode.Light;
        var engine = new Engine(); window = new MainWindow(engine);
        if (Here.File("SNAPSHOT") is { } path) { Sample.Fill(engine, window); Shot.Save(Host.Env("SHOW") == "look" ? Sample.Look() : window.Detach(), 820, path); return; }
        window.Closed += (_, _) => Host.Quit(); window.Show(); engine.Start();
        if (Here.File("OPEN") is { } folder && Host.CustomData != null) { window.Unpacking = true; engine.Open(folder); }
    }
}
