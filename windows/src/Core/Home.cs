namespace Valigia.Core;

/// A home folder. Inside a suitcase paths are written with "/" and with the usual names, such as "Documents/PowerShell".
/// Windows can keep some of these folders elsewhere, for example Documents in OneDrive, so they are looked up.
public sealed class Home
{
    public string Root { get; }
    readonly List<(string Name, string Folder)> places;
    public Home(string root, params (string Name, string Folder)[] places)
    {
        Root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        this.places = [.. places.Where(p => p.Folder != "").Select(p => (p.Name, Path.TrimEndingDirectorySeparator(Path.GetFullPath(p.Folder))))];
    }
    /// Where a path from a suitcase is on this PC.
    public string At(string path)
    {
        foreach (var (name, folder) in places)
            if (path.Equals(name, StringComparison.OrdinalIgnoreCase)) return folder; else if (path.StartsWith(name + "/", StringComparison.OrdinalIgnoreCase)) return Join(folder, path[(name.Length + 1)..]);
        return Join(Root, path);
    }
    /// The other way round. Null for a file outside the home folder.
    public string? Name(string file)
    {
        file = Path.GetFullPath(file);
        foreach (var (name, folder) in places.Append(("", Root)))
            if (file.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return (name == "" ? "" : name + "/") + file[(folder.Length + 1)..].Replace(Path.DirectorySeparatorChar, '/');
        return null;
    }
    static string Join(string folder, string path) => path == "" ? folder : Path.Combine(folder, path.Replace('/', Path.DirectorySeparatorChar));
}

public static class Disk
{
    /// The real place of a file, with every link on the way followed (junctions too). What does not exist yet keeps its name.
    /// Null for a link to nowhere, or when that can't be found out.
    public static string? Real(string path)
    {
        try
        {
            path = Path.GetFullPath(path); int links = 0;
            restart:
            var root = Path.GetPathRoot(path) ?? ""; var now = root; var parts = path[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                now = Path.Combine(now, parts[i]); FileSystemInfo info = Directory.Exists(now) ? new DirectoryInfo(now) : new FileInfo(now);
                if (info.LinkTarget is not { } target) { if (!info.Exists) return Path.Combine([now, .. parts[(i + 1)..]]); continue; }
                if (!info.Exists || ++links > 40) return null;
                path = Path.GetFullPath(Path.Combine([Path.GetDirectoryName(now)!, target, .. parts[(i + 1)..]])); goto restart;
            }
            return now;
        }
        catch (Exception e) when (IsTrouble(e)) { return null; }
    }
    public static byte[]? Read(string path)
    {
        try
        {
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var m = new MemoryStream(); f.CopyTo(m); return m.ToArray();
        }
        catch (Exception e) when (IsTrouble(e)) { return null; }
    }
    /// Written next to the old file and then swapped in, so there is never half a file. The old one's permissions stay.
    public static void Write(string path, byte[] data)
    {
        var temporary = path + ".valigia-" + Guid.NewGuid().ToString("N")[..6];
        try { File.WriteAllBytes(temporary, data); if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    const string Stream = ":Zone.Identifier";
    /// The mark that Windows puts on what came from the internet: 3 for the internet, 4 for a place that is not trusted. Null for none.
    public static int? Mark(string path)
    {
        try { return File.ReadLines(path + Stream).Take(50).Select(l => l.Trim()).Where(l => l.StartsWith("ZoneId=", StringComparison.OrdinalIgnoreCase)).Select(l => int.TryParse(l[7..], out int n) && n is 3 or 4 ? n : (int?)null).FirstOrDefault(n => n != null); }
        catch (Exception e) when (IsTrouble(e)) { return null; }
    }
    public static void SetMark(string path, int? zone) { if (zone is { } n) File.WriteAllText(path + Stream, $"[ZoneTransfer]\r\nZoneId={n}\r\n"); else if (Mark(path) != null) File.Delete(path + Stream); }
    public static bool IsTrouble(Exception e) => e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException;
}
