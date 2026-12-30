namespace Valigia.Core;

/// A line in the window. Fixed means that there is nothing to choose. Alone means that it wants a tick of its own.
public sealed record Item(string Id, string Title, string? Detail = null, string? Warning = null, bool On = true, bool Fixed = false, string? State = null, string? Store = null, string? Risk = null, bool Alone = false);
public sealed record Section(string Title, IReadOnlyList<Item> Items, string? Note = null)
{
    /// What the box of the whole section ticks: not what was held back, that takes a tick of its own.
    public IEnumerable<Item> Free => Items.Where(i => !i.Fixed);
    public IEnumerable<Item> Easy => Free.Where(i => i.Warning == null && !i.Alone);
}

/// Turns what was found into the lists of the window.
public static class Lists
{
    public const string Programs = "Programs from winget", Extensions = "VS Code extensions", Windows = "Windows settings", ByHand = "Programs to install by hand";
    public const string NoWinget = "winget isn’t on this PC, so programs can’t be packed by name. Everything else can. winget comes with App Installer, from the Microsoft Store.";
    public const string CanRun = "Files like these can run commands on this PC. Look at each one, then tick it if you want it.";
    public const string FromWeb = "This suitcase came from the internet. Only go on if you know who packed it.";
    const string SshNote = "The names and addresses of your servers. The keys in that folder never travel.";

    public static IReadOnlyList<Section> Packing(Manifest m, IReadOnlyList<Candidate> files)
    {
        List<Section> all = [new(Programs, [.. m.Programs.Select(p => new Item("program:" + p, p))], m.Winget ? null : NoWinget), new(Extensions, [.. m.Extensions.Select(x => new Item("ext:" + x, x))])];
        all.AddRange(Enum.GetValues<Group>().Select(g => new Section(g.Title(), [.. files.Where(f => f.Group == g).Select(f => new Item(f.Id, File(f.Path), Folder(f.Path), Warning(f.Findings), f.ByDefault, Risk: f.Risk))], g == Group.Ssh ? SshNote : null)));
        all.Add(new(Windows, [.. Unpack.Settings(m).Select(s => new Item(s.Preference.Id, s.Preference.Title, s.Preference.Words(s.Value)))]));
        all.Add(new(ByHand, [.. m.ByHand.Select(a => new Item("app:" + a.Name, a.Name, a.From))], (m.Winget ? "winget doesn’t know these. " : "") + "Valigia packs their names as a reminder, not the programs."));
        return [.. all.Where(s => s.Items.Count > 0 || s.Title == Programs && !m.Winget)];
    }
    static string? Warning(IReadOnlyList<Finding> f) => f.Count == 0 ? null : char.ToUpperInvariant(f[0].Words[0]) + f[0].Words[1..] + (f.Count > 1 ? $", and {f.Count - 1} more" : "");
    static string File(string path) => path[(path.LastIndexOf('/') + 1)..];
    static string? Folder(string path) => path.Contains('/') ? Suitcase.Windows(path[..path.LastIndexOf('/')]) : null;

    /// The lists for unpacking, and what is ticked at first. `here` is what this PC has.
    public static (IReadOnlyList<Section> Sections, IReadOnlySet<string> Ticked) Unpacking(Manifest m, IReadOnlyList<Arrival> files, Manifest here, ISettings store, bool fromWeb = false)
    {
        var on = new HashSet<string>(); List<Section> all = [];
        void Names(string title, string kind, IReadOnlyList<string> names, IReadOnlyList<string> have, string? note)
        {
            all.Add(new(title, [.. names.Select(n => { bool there = have.Contains(n, StringComparer.OrdinalIgnoreCase); if (!there && !fromWeb) on.Add(kind + n); return new Item(kind + n, n, Fixed: there, State: there ? "Installed" : "New"); })], note));
        }
        Names(Programs, "program:", m.Programs, here.Programs, here.Winget ? null : "winget isn’t on this PC. Get App Installer from the Microsoft Store, then open this suitcase again."); Names(Extensions, "ext:", m.Extensions, here.Extensions, null);
        foreach (var g in Enum.GetValues<Group>()) all.Add(new(g.Title(), [.. files.Where(f => f.Group == g).Select(f =>
        {
            if (f.ByDefault) on.Add(f.Id);
            return new Item(f.Id, File(f.Path), Folder(f.Path), f.Change switch { Change.Damaged => "Not what was packed, so it can’t be used", Change.Blocked => "Leads somewhere that Valigia doesn’t touch", _ => null }, f.ByDefault, !f.Usable,
                f.Change switch { Change.New => "New", Change.Same => "Same", Change.Different => "Replaces yours", _ => null }, Alone: f.CanRun);
        })], !files.Any(f => f.Group == g && f.Usable && f.CanRun) ? null : (g == Group.Yours ? "These are not on Valigia’s own list. " : "") + CanRun));
        all.Add(new(Windows, [.. Unpack.Settings(m).Select(s =>
        {
            var (p, v) = s; var (old, odd) = store.Get(p); if (old != v && !odd) on.Add(p.Id);
            return new Item(p.Id, p.Title, old == v ? p.Words(v) : $"{(odd ? "Unknown" : old is { } o ? p.Words(o) : "Default")} → {p.Words(v)}", odd ? "Has a value that Valigia doesn’t know" : null, Fixed: old == v || odd, State: old == v ? "Same" : null);
        })]));
        var names = here.ByHand.Select(a => a.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        all.Add(new(ByHand, [.. m.ByHand.Select(a => new Item("app:" + a.Name, a.Name, a.From ?? "Look for it on the web", Fixed: true, State: names.Contains(a.Name) ? "Installed" : null, Store: !names.Contains(a.Name) && Core.Programs.IsStoreName(a.Store) ? a.Store : null))]));
        return ([.. all.Where(s => s.Items.Count > 0)], on);
    }
    public static string Size(long n) => n < 1024 ? $"{n} bytes" : n < 1024 * 1024 ? FormattableString.Invariant($"{n / 1024.0:0.#} KB") : FormattableString.Invariant($"{n / 1048576.0:0.#} MB");
}
