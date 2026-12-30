using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Kit;
using Microsoft.Win32;
using Valigia.Core;

namespace Valigia;

/// The real settings of Windows, for this user.
sealed class WindowsSettings : ISettings
{
    public (int? Value, bool Odd) Get(Preference p)
    {
        using var k = Registry.CurrentUser.OpenSubKey(p.Key); if (k?.GetValue(p.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not { } raw) return (null, false);
        int? v = p.Text ? raw is string s && int.TryParse(s, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n) ? n : null : raw is int i ? i : null;
        return v is { } x && p.Accepts(x) ? (x, false) : (null, true);
    }
    public void Set(Preference p, int? v)
    {
        if (v is not { } n) { using var old = Registry.CurrentUser.OpenSubKey(p.Key, true); old?.DeleteValue(p.Name, false); return; }
        using var k = Registry.CurrentUser.CreateSubKey(p.Key, true); if (p.Text) k.SetValue(p.Name, n.ToString(System.Globalization.CultureInfo.InvariantCulture), RegistryValueKind.String); else k.SetValue(p.Name, n, RegistryValueKind.DWord);
    }
}
/// A stand-in for development copies.
sealed class FileSettings : ISettings
{
    static string File => Path.Combine(Here.DataFolder, "settings.json");
    static Dictionary<string, int> All { get { try { return JsonSerializer.Deserialize<Dictionary<string, int>>(System.IO.File.ReadAllText(File)) ?? []; } catch (Exception e) when (e is IOException or JsonException) { return []; } } }
    public (int? Value, bool Odd) Get(Preference p) => (All.TryGetValue(p.Id, out int v) ? v : null, false);
    public void Set(Preference p, int? v) { var a = All; if (v is { } n) a[p.Id] = n; else a.Remove(p.Id); System.IO.File.WriteAllText(File, JsonSerializer.Serialize(a)); }
}
