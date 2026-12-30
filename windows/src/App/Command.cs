using System;
using System.IO;
using System.Linq;
using Kit;
using Valigia.Core;

namespace Valigia;

/// `Valigia pack <new folder>` and `Valigia show <folder>`, for scripts. Unpacking needs the window, where you see the changes.
static class Command
{
    public static int? Run(string[] a)
    {
        if (a is not [("pack" or "show") and var verb, ..]) return null;
        Native.AttachConsole(uint.MaxValue); // a program with windows has no console of its own
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        try { return Do(verb, a); } catch (Exception e) when (e is Problem || Disk.IsTrouble(e)) { Console.Error.WriteLine(e.Message); return 1; }
    }
    static int Do(string verb, string[] a)
    {
        if (a.Length != 2) { Console.Error.WriteLine($"Use: Valigia {verb} <folder>"); return 1; }
        var e = new Engine(); var folder = Path.GetFullPath(a[1]);
        if (verb == "pack")
        {
            var all = Suitcase.Candidates(e.From, e.Store.State.Added); var take = all.Where(c => e.Store.State.Takes(c.Id, c.ByDefault)).ToList();
            var found = Inventory.Look(e.From, new WindowsSettings()); if (!found.Winget) Console.WriteLine("winget isn’t on this PC, so no programs are packed");
            var m = Suitcase.Pack(found.Only(id => e.Store.State.Takes(id, true)), take.Select(c => c.Path), e.From, folder, take.Where(c => c.Findings.Count > 0).Select(c => c.Path).ToHashSet());
            Console.WriteLine($"Packed {m.Files.Count} files, {m.Programs.Count} programs, {m.Extensions.Count} extensions and {m.Settings.Count} settings");
            foreach (var c in all.Except(take)) Console.WriteLine($"Held back {Suitcase.Windows(c.Path)}" + (c.Findings is [var f, ..] ? ": " + f.Words : ""));
        }
        else
        {
            var m = Suitcase.Open(folder); Console.WriteLine($"Packed {m.Made.LocalDateTime:yyyy-MM-dd HH:mm}");
            foreach (var x in Suitcase.Arrivals(m, folder, e.To)) Console.WriteLine($"{x.Change.ToString().ToLowerInvariant()}\t{Suitcase.Windows(x.Path)}");
        }
        return 0;
    }
}
