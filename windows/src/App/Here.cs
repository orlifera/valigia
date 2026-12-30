using System;
using System.IO;

namespace Valigia;

/// The data folder and the test settings, as in Kit.Host. The commands need them too, and those run without Host,
/// so that they also work while the window is open.
static class Here
{
    public static string? Env(string key) => Environment.GetEnvironmentVariable("VALIGIA_" + key) is { Length: > 0 } v ? v : null;
    /// Host.Run changes the current folder, so paths are made absolute with the one from the start.
    static readonly string start = Environment.CurrentDirectory;
    public static string? File(string key) => Env(key) is { } v ? Path.GetFullPath(v, start) : null;
    public static readonly string? CustomData = File("DATA");
    public static readonly string DataFolder = CustomData ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Valigia");
    public static void Log(string line) { if (Kit.Host.DataFolder != "") Kit.Host.Log(line); }
}
