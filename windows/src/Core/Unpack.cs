using System.Text.Json;

namespace Valigia.Core;

/// What was there before, so that an unpacking can be undone.
public sealed record Receipt
{
    public sealed record File(string Path, bool Existed, string Wrote);
    public sealed record Setting(string Key, string Name, int? Before, int Wrote);
    public DateTimeOffset Date { get; init; } = DateTimeOffset.Now;
    public List<File> Files { get; init; } = [];
    public List<Setting> Settings { get; init; } = [];
}
public sealed record Report(int Done, IReadOnlyList<string> Problems);

public static class Unpack
{
    const string Note = "receipt.json", Undone = "-undone";

    /// Puts the chosen files and settings in place. Everything it replaces goes to `backups` first.
    public static Report Run(Manifest m, string folder, Home home, IReadOnlySet<string> chosen, ISettings store, string backups)
    {
        var place = Path.Combine(backups, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture)); var r = new Receipt(); int done = 0; var problems = new List<string>();
        for (int i = 2; Path.Exists(place); i++) place = $"{place}-{i}";
        Directory.CreateDirectory(place); m = m.Clean(); var mark = Suitcase.Mark(folder, m);
        // The receipt is written before every change, so that a crash in between can be undone too.
        void Write() => Disk.Write(Path.Combine(place, Note), JsonSerializer.SerializeToUtf8Bytes(r, Store<Receipt>.Json));
        foreach (var a in Suitcase.Arrivals(m, folder, home).Where(a => chosen.Contains(a.Id) && a.Change != Change.Same))
        {
            var name = Suitcase.Windows(a.Path);
            if (a.Change == Change.Damaged || Suitcase.Content(m.Files.First(f => f.Path == a.Path), m, folder, home) is not { } d) { problems.Add($"{name} is damaged in the suitcase, so it was left out."); continue; }
            if (Rules.Open(a.Path, home) is not { } to || a.Change == Change.Blocked) { problems.Add($"{name} leads somewhere that Valigia doesn’t touch, so it was left out."); continue; } // a link stays a link, and its target changes
            try
            {
                bool old = File.Exists(to); if (old) { var copy = Copy(place, a.Path); Directory.CreateDirectory(Path.GetDirectoryName(copy)!); File.Copy(to, copy); }
                r.Files.Add(new(a.Path, old, Suitcase.Sha(d))); Write();
                Directory.CreateDirectory(Path.GetDirectoryName(to)!); Disk.Write(to, d); done++;
                if (mark != null && a.CanRun) try { Disk.SetMark(to, mark); } catch (Exception e) when (Disk.IsTrouble(e)) { problems.Add($"{name} could not be marked as coming from the internet."); }
            }
            catch (Exception e) when (Disk.IsTrouble(e)) { problems.Add($"{name}: {e.Message}"); }
        }
        foreach (var (p, v) in Settings(m).Where(s => chosen.Contains(s.Preference.Id)))
        {
            try
            {
                var (before, odd) = store.Get(p); if (odd) { problems.Add($"“{p.Title}” has a value that Valigia doesn’t know, so it was left as it is."); continue; }
                if (before == v) continue;
                r.Settings.Add(new(p.Key, p.Name, before, v)); Write(); store.Set(p, v); done++;
            }
            catch (Exception e) when (Disk.IsTrouble(e)) { problems.Add($"“{p.Title}” could not be changed: {e.Message}"); }
        }
        if (r.Files.Count == 0 && r.Settings.Count == 0) Directory.Delete(place, true);
        return new(done, problems);
    }
    static string Copy(string place, string path) => Path.Combine(place, "files", Path.Combine(path.Split('/')));

    /// Only settings that Valigia knows, with a value that Windows knows.
    public static IReadOnlyList<(Preference Preference, int Value)> Settings(Manifest m) =>
        [.. from p in Preference.All let s = m.Settings.LastOrDefault(s => s.Key == p.Key && s.Name == p.Name) where s != null && p.Accepts(s.Value) select (p, s.Value)];

    /// The latest unpacking that can still be undone.
    public static string? Last(string backups) => !Directory.Exists(backups) ? null : Directory.GetDirectories(backups).Where(d => !d.EndsWith(Undone) && File.Exists(Path.Combine(d, Note))).Max(StringComparer.Ordinal);

    /// Brings back what was there. Whatever changed after the unpacking is left alone and reported.
    public static Report Undo(string place, Home home, ISettings store)
    {
        Receipt r; try { r = JsonSerializer.Deserialize<Receipt>(File.ReadAllBytes(Path.Combine(place, Note)), Store<Receipt>.Json) ?? throw new JsonException(); } catch (JsonException) { throw new Problem("The list of what was replaced can’t be read. The copies are in " + place); }
        int done = 0; var problems = new List<string>();
        foreach (var f in Enumerable.Reverse(r.Files))
        {
            var name = Suitcase.Windows(f.Path);
            if (Rules.Open(f.Path, home) is not { } to || Disk.Read(to) is not { } now || Suitcase.Sha(now) != f.Wrote) { problems.Add($"{name} changed since, so it was left as it is."); continue; }
            try { if (f.Existed) { var copy = Copy(place, f.Path); Disk.Write(to, File.ReadAllBytes(copy)); if (Disk.Mark(to) != Disk.Mark(copy)) Disk.SetMark(to, Disk.Mark(copy)); } else File.Delete(to); done++; }
            catch (Exception e) when (Disk.IsTrouble(e)) { problems.Add($"{name}: {e.Message}"); }
        }
        foreach (var s in Enumerable.Reverse(r.Settings))
        {
            if (Preference.All.FirstOrDefault(p => p.Key == s.Key && p.Name == s.Name) is not { } p) continue;
            try { if (store.Get(p).Value != s.Wrote) { problems.Add($"“{p.Title}” changed since, so it was left as it is."); continue; } store.Set(p, s.Before); done++; }
            catch (Exception e) when (Disk.IsTrouble(e)) { problems.Add($"“{p.Title}” could not be changed: {e.Message}"); }
        }
        Directory.Move(place, place + Undone); return new(done, problems);
    }
}
