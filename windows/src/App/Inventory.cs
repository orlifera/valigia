using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Kit;
using Microsoft.Win32;
using Valigia.Core;

namespace Valigia;

/// What is installed on this PC, and the way to install more.
static class Inventory
{
    static string Folder(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
    /// The full path, so that a file next to Valigia with the same name is never run. VALIGIA_WINGET=file is for tests; "none" means a PC without it.
    public static string? Winget => Here.CustomData != null && Here.Env("WINGET") is { } w ? (w == "none" ? null : Here.File("WINGET")) : Find(Path.Combine(Folder(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe")) ?? OnPath("winget.exe");
    static string? Code => Here.CustomData != null && Here.File("CODE") is { } c ? c : Find(Path.Combine(Folder(Environment.SpecialFolder.LocalApplicationData), @"Programs\Microsoft VS Code\bin\code.cmd")) ?? Find(Path.Combine(Folder(Environment.SpecialFolder.ProgramFiles), @"Microsoft VS Code\bin\code.cmd")) ?? OnPath("code.cmd");
    static string? Find(string file) => File.Exists(file) ? file : null;
    /// Only full paths from PATH, never the current folder: that may be Downloads.
    static string? OnPath(string name) => (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Where(Path.IsPathFullyQualified).Select(d => Path.Combine(d, name)).FirstOrDefault(File.Exists);

    /// Runs a program without a window. Null when it could not be started or took too long.
    static (int Code, string Output)? Run(string tool, IEnumerable<string> arguments, TimeSpan patience)
    {
        var start = new ProcessStartInfo(tool) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, WorkingDirectory = Environment.SystemDirectory };
        if (tool.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase))
        {
            // cmd reads the line once more, so only plain words may be in it.
            var words = arguments.ToList(); if (tool.IndexOfAny(['"', '%']) >= 0 || !words.All(w => w.All(c => char.IsAsciiLetterOrDigit(c) || "-_.".Contains(c)))) return null;
            start.FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"); start.Arguments = $"/d /s /c \"\"{tool}\" {string.Join(' ', words)}\"";
        }
        else foreach (var a in arguments) start.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(start); if (p == null) return null; p.StandardInput.Close();
            var output = p.StandardOutput.ReadToEndAsync(); var errors = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(patience)) { try { p.Kill(true); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException) { } Here.Log($"{Path.GetFileName(tool)} took too long"); return null; }
            // A program that it started can keep the pipe open, so this doesn't wait forever either.
            Task.WaitAll([output, errors], TimeSpan.FromSeconds(5)); return (p.ExitCode, output.IsCompletedSuccessfully ? output.Result : "");
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { Here.Log($"could not run {tool}: {e.Message}"); return null; }
    }

    public static Manifest Look(Home home, ISettings settings)
    {
        var (programs, unknown, works) = FromWinget(Installed());
        var hand = unknown.Select(n => new Manifest.App(n)).Concat(programs.Where(p => !Programs.IsId(p)).Select(p => new Manifest.App(p))).Concat(FromStore()).Concat(FromScoop(home));
        return new Manifest
        {
            Winget = works, Programs = [.. programs.Where(Programs.IsId)], Extensions = Programs.Extensions(Disk.Read(home.At(".vscode/extensions/extensions.json")) is { } d ? Encoding.UTF8.GetString(d) : null),
            ByHand = [.. hand.DistinctBy(a => a.Name).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)], Settings = [.. Preference.All.Select(p => (p, settings.Get(p).Value)).Where(x => x.Value != null).Select(x => new Manifest.Setting(x.p.Key, x.p.Name, x.Value!.Value))],
        };
    }
    static (IReadOnlyList<string> Programs, IReadOnlyList<string> Unknown, bool Works) FromWinget(IReadOnlyList<string> installed)
    {
        if (Winget is not { } winget) return ([], installed, false);
        var file = Path.Combine(Path.GetTempPath(), $"valigia-{Guid.NewGuid():N}.json");
        try
        {
            if (Run(winget, Programs.Export(file), TimeSpan.FromMinutes(3)) is not { } r) return ([], installed, false);
            if (!File.Exists(file)) { Here.Log($"winget export stopped with 0x{r.Code:X8}"); return ([], installed, false); }
            return (Programs.Read(File.ReadAllText(file)), Programs.Unknown(r.Output, installed), true);
        }
        catch (Exception e) when (Disk.IsTrouble(e)) { Here.Log("winget export: " + e.Message); return ([], installed, false); }
        finally { try { File.Delete(file); } catch (Exception e) when (Disk.IsTrouble(e)) { } }
    }
    /// The names in Settings > Apps, without parts of Windows and updates.
    static IReadOnlyList<string> Installed()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Default) })
        {
            using var root = RegistryKey.OpenBaseKey(hive, view); using var all = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall"); if (all == null) continue;
            foreach (var n in all.GetSubKeyNames())
            {
                try
                {
                    using var k = all.OpenSubKey(n); if (k?.GetValue("DisplayName") is not string name || name.Trim() == "" || k.GetValue("UninstallString") is null || k.GetValue("SystemComponent") is 1 || k.GetValue("ParentKeyName") != null) continue;
                    names.Add(name.Trim());
                }
                catch (Exception e) when (Disk.IsTrouble(e)) { }
            }
        }
        return [.. names];
    }
    /// Apps from the Microsoft Store by others than Microsoft: its own ones are part of Windows, or known to winget.
    static List<Manifest.App> FromStore()
    {
        var apps = new List<Manifest.App>();
        try
        {
            foreach (var p in new Windows.Management.Deployment.PackageManager().FindPackagesForUser(""))
            {
                try { if (p.SignatureKind == Windows.ApplicationModel.PackageSignatureKind.Store && !p.IsFramework && !p.IsResourcePackage && !p.Id.Publisher.Contains("O=Microsoft Corporation") && p.DisplayName is { Length: > 0 } n) apps.Add(new(n, "Microsoft Store", p.Id.FamilyName)); }
                catch (Exception e) { Here.Log("a Store app without a name: " + e.Message); }
            }
        }
        catch (Exception e) { Here.Log("could not list Store apps: " + e.Message); }
        return apps;
    }
    static IEnumerable<Manifest.App> FromScoop(Home home)
    {
        var apps = home.At("scoop/apps"); try { return Directory.Exists(apps) ? [.. Directory.GetDirectories(apps).Select(d => Path.GetFileName(d)).Where(n => n != "scoop").Select(n => new Manifest.App(n, "Scoop"))] : []; } catch (Exception e) when (Disk.IsTrouble(e)) { return []; }
    }

    /// Null when it worked, otherwise the reason in a few words. One at a time, so that one failure doesn't stop the rest.
    /// VALIGIA_VERSION asks for one version, so that the live test always installs the same thing.
    public static string? Install(string id)
    {
        if (id.StartsWith("program:") && id[8..] is var program && Programs.IsId(program))
            return Winget is not { } winget ? "winget isn’t on this PC" : Run(winget, Here.CustomData != null && Here.Env("VERSION") is { } one ? [.. Programs.Install(program), "--version", one] : Programs.Install(program), TimeSpan.FromMinutes(45)) is not { } r ? "It took too long" : Programs.Trouble(r.Code);
        if (id.StartsWith("ext:") && id[4..] is var extension && Programs.IsExtension(extension))
            return Code is not { } code ? "VS Code isn’t on this PC" : Run(code, ["--install-extension", extension], TimeSpan.FromMinutes(5)) is not { } r ? "It took too long" : r.Code == 0 ? null : "VS Code could not install it";
        return "That is not a name";
    }
}
