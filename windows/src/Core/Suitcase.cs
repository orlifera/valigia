using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Valigia.Core;

/// The list inside a suitcase: `valigia-windows.json`. A Mac's suitcase has a `valigia.json` instead, so neither app takes the other's for its own.
public sealed record Manifest
{
    public sealed record File(string Path, string Sha, long Size);
    public sealed record Setting(string Key, string Name, int Value);
    /// From is null, "Scoop", or "Microsoft Store" with the app's name there.
    public sealed record App(string Name, string? From = null, string? Store = null);

    public string System { get; init; } = "Windows";
    public int Version { get; init; } = 1;
    public DateTimeOffset Made { get; init; } = DateTimeOffset.Now;
    /// The home folder it came from, so that paths inside files can be moved to the new one.
    public string Home { get; init; } = "";
    /// False when winget was missing, so that the other PC can say so too.
    public bool Winget { get; init; } = true;
    public IReadOnlyList<string> Programs { get; init; } = [];
    public IReadOnlyList<string> Extensions { get; init; } = [];
    /// Programs that winget doesn't know.
    public IReadOnlyList<App> ByHand { get; init; } = [];
    public IReadOnlyList<File> Files { get; init; } = [];
    public IReadOnlyList<Setting> Settings { get; init; } = [];

    /// A suitcase can come from anywhere: what isn't a plain name goes.
    public Manifest Clean() => this with
    {
        Home = Home ?? "", Programs = [.. (Programs ?? []).Where(Core.Programs.IsId).Distinct(StringComparer.OrdinalIgnoreCase)], Extensions = [.. (Extensions ?? []).Where(Core.Programs.IsExtension).Distinct(StringComparer.OrdinalIgnoreCase)],
        ByHand = [.. (ByHand ?? []).Where(a => a?.Name is { Length: > 0 and < 300 }).DistinctBy(a => a.Name)], Settings = [.. (Settings ?? []).Where(s => s is { Key: not null, Name: not null })],
        Files = [.. (Files ?? []).Where(f => f is { Path: not null, Sha: not null } && Rules.IsInside(f.Path) && !Rules.Refused(f.Path)).DistinctBy(f => f.Path, StringComparer.OrdinalIgnoreCase)],
    };
    /// The list, without what was switched off.
    public Manifest Only(Func<string, bool> on) => this with
    {
        Programs = [.. Programs.Where(p => on("program:" + p))], Extensions = [.. Extensions.Where(x => on("ext:" + x))], ByHand = [.. ByHand.Where(a => on("app:" + a.Name))], Settings = [.. Settings.Where(s => on($"pref:{s.Key}:{s.Name}"))],
    };
}

public sealed class Problem(string words) : Exception(words);

/// A file on this PC that may travel.
public sealed record Candidate(string Path, Group Group, long Size, IReadOnlyList<Finding> Findings, string Sha = "")
{
    public string Id => "file:" + Path;
    public bool ByDefault => Findings.Count == 0 && Group != Group.Ssh;
    /// What a yes to a file with a suspicious line belongs to: this content and no other.
    public string? Risk => Findings.Count == 0 ? null : Sha;
}
public enum Change { New, Same, Different, Damaged, Blocked }
/// A file in a suitcase, compared with this PC.
public sealed record Arrival(string Path, Group Group, Change Change)
{
    public string Id => "file:" + Path;
    public bool Usable => Change is Change.New or Change.Different;
    /// A suitcase can come from someone else, so what can run commands is only put in place if you say so, file by file.
    public bool CanRun => Rules.CanRun(Path);
    public bool ByDefault => Usable && !CanRun;
}

public static class Suitcase
{
    public const string List = "valigia-windows.json", WingetList = "winget.json";
    public const long Limit = 60_000_000;
    public static string Sha(byte[] d) => Convert.ToHexStringLower(SHA256.HashData(d));

    static IReadOnlyList<Finding> Check(Group g, byte[]? d) => g == Group.Wallpapers ? [] : Scanner.Look(d);
    /// The files that may travel. A link is followed, and what it leads to has to be allowed as well.
    public static IReadOnlyList<Candidate> Candidates(Home home, IEnumerable<string>? added = null)
    {
        var found = new List<Candidate>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Offer(string path, Group g)
        {
            if (Rules.Open(path, home) is not { } real || new FileInfo(real) is not { Exists: true, Length: <= Limit } f || !seen.Add(path)) return;
            var d = g == Group.Wallpapers ? null : Disk.Read(real); found.Add(new(path, g, f.Length, Check(g, d), d == null ? "" : Sha(d)));
        }
        foreach (var (g, patterns) in Rules.Allowed) foreach (var p in patterns) foreach (var f in Expand(p, home)) Offer(f, g);
        foreach (var p in added ?? []) Offer(p, Group.Yours);
        return found;
    }
    static IEnumerable<string> Expand(string pattern, Home home)
    {
        int star = pattern.IndexOf('*'); if (star < 0) return [pattern];
        var folder = pattern[..star].TrimEnd('/'); var root = home.At(folder); bool deep = pattern.Contains("**");
        try
        {
            if (!Directory.Exists(root)) return [];
            return [.. Directory.EnumerateFiles(root, "*", new EnumerationOptions { RecurseSubdirectories = deep, MaxRecursionDepth = 6, IgnoreInaccessible = true, AttributesToSkip = 0 }).Take(3000)
                .Select(f => (folder == "" ? "" : folder + "/") + Path.GetRelativePath(root, f).Replace(Path.DirectorySeparatorChar, '/')).Where(f => Rules.Matches(f, pattern)).Order(StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception e) when (Disk.IsTrouble(e)) { return []; }
    }

    /// Writes a new folder. Never writes into one that is there already. `despite` has the files someone ticked although a line looked like a key, with the checksum of what they saw.
    public static Manifest Pack(Manifest m, IEnumerable<string> files, Home home, string folder, IReadOnlyDictionary<string, string>? despite = null)
    {
        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)); if (Path.Exists(folder)) throw new Problem("There is already something with that name. Choose another.");
        var part = Path.Combine(Path.GetDirectoryName(folder)!, $".{Path.GetFileName(folder)}.part-{Guid.NewGuid().ToString("N")[..6]}");
        try
        {
            Directory.CreateDirectory(part); var packed = new List<Manifest.File>();
            foreach (var p in files.Where(p => Rules.IsInside(p) && !Rules.Refused(p)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (Rules.Open(p, home) is not { } from || Disk.Read(from) is not { } d) throw new Problem($"{Windows(p)} could not be read.");
                // The file may have changed since the list was made.
                if ((despite?.TryGetValue(p, out var seen) != true || seen != Sha(d)) && Check(Rules.GroupOf(p) ?? Group.Yours, d) is [var bad, ..]) throw new Problem($"Nothing was packed. {Windows(p)} has changed: {bad.Words}. Press F5 to look again.");
                var to = Path.Combine(part, "files", Path.Combine(p.Split('/'))); Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.WriteAllBytes(to, d); packed.Add(new(p, Sha(d), d.Length));
            }
            m = m.Clean() with { Home = home.Root, Files = packed };
            File.WriteAllText(Path.Combine(part, List), JsonSerializer.Serialize(m, Store<Manifest>.Json)); if (m.Programs.Count > 0) File.WriteAllText(Path.Combine(part, WingetList), Programs.File(m.Programs));
            Directory.Move(part, folder); return m;
        }
        finally { if (Directory.Exists(part)) Directory.Delete(part, true); }
    }
    public static Manifest Open(string folder)
    {
        if (Disk.Read(Path.Combine(folder, List)) is not { } raw)
            throw new Problem(File.Exists(Path.Combine(folder, "valigia.json")) ? "This suitcase comes from a Mac. Its apps and settings are for macOS, so there is nothing to unpack here. Valigia for Windows moves from one PC to another." : $"This folder is not a suitcase: it has no {List} that can be read.");
        try
        {
            using var d = JsonDocument.Parse(raw); if (d.RootElement.TryGetProperty("version", out var v) && v.TryGetInt32(out int n) && n > 1) throw new Problem("This suitcase was packed by a newer Valigia.");
            return (JsonSerializer.Deserialize<Manifest>(raw, Store<Manifest>.Json) ?? throw new JsonException()).Clean();
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { throw new Problem($"This folder is not a suitcase: its {List} can’t be read."); }
    }

    public static IReadOnlyList<Arrival> Arrivals(Manifest m, string folder, Home home) => [.. m.Clean().Files.Select(f =>
    {
        var g = Rules.GroupOf(f.Path) ?? Group.Yours; if (Content(f, m, folder, home) is not { } d) return new Arrival(f.Path, g, Change.Damaged);
        if (Rules.Open(f.Path, home) is not { } to || Directory.Exists(to)) return new(f.Path, g, Change.Blocked);
        return new(f.Path, g, !File.Exists(to) ? Change.New : Disk.Read(to) is { } old && old.AsSpan().SequenceEqual(d) ? Change.Same : Change.Different);
    })];
    /// The mark of the web on a suitcase, when its list or any of its files has one.
    public static int? Mark(string folder, Manifest m) => m.Files.Select(f => Path.Combine(folder, "files", Path.Combine(f.Path.Split('/')))).Prepend(Path.Combine(folder, List)).Max(Disk.Mark);
    /// The file as it will be on this PC. Null if it is not what was packed.
    public static byte[]? Content(Manifest.File f, Manifest m, string folder, Home home)
    {
        if (Disk.Real(Path.Combine(folder, "files")) is not { } root) return null;
        var file = Path.Combine(root, Path.Combine(f.Path.Split('/'))); if (Disk.Real(file) is not { } real || !real.Equals(file, StringComparison.OrdinalIgnoreCase)) return null; // a link inside a suitcase
        try { if (new FileInfo(file) is not { Exists: true, Length: <= Limit }) return null; } catch (Exception e) when (Disk.IsTrouble(e)) { return null; }
        if (Disk.Read(file) is not { } d || Sha(d) != f.Sha) return null;
        if (m.Home.Length < 4 || m.Home.Equals(home.Root, StringComparison.OrdinalIgnoreCase) || Rules.GroupOf(f.Path) == Group.Wallpapers || Scanner.Text(d) is not { } t || t.Text.Contains('\0')) return d;
        var moved = Move(t.Text, m.Home, home.Root); return moved == t.Text ? d : [.. t.Encoding.GetPreamble(), .. t.Encoding.GetBytes(moved)];
    }
    /// "C:\Users\ann\x" becomes "C:\Users\bob\x", but "C:\Users\anna" stays. Also with single slashes, with the double ones of JSON, and as Git Bash writes it, with /c in front.
    public static string Move(string text, string from, string to)
    {
        static string[] Ways(string h) => [h.Replace(@"\", @"\\"), h, h.Replace('\\', '/'), h is [_, ':', '\\', ..] ? $"/{char.ToLowerInvariant(h[0])}{h[2..].Replace('\\', '/')}" : h];
        string[] old = Ways(from), now = Ways(to);
        return Regex.Replace(text, "(?:" + string.Join("|", old.Select(w => $"({Regex.Escape(w)})")) + @")(?![\p{L}\p{N}._-])", x => now[Enumerable.Range(0, 4).First(i => x.Groups[i + 1].Success)], RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
    public static string Windows(string path) => path.Replace('/', '\\');
}
