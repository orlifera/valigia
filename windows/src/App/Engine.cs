using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Kit;
using Valigia.Core;

namespace Valigia;

/// What the window shows and does. Slow work happens elsewhere; everything here runs on the interface thread.
sealed class Engine
{
    public readonly Store<AppState> Store = new(Here.DataFolder) { Problem = m => Here.Log("could not save: " + m) };
    /// VALIGIA_DATA is for development copies: they unpack into "home" inside that folder and keep Windows settings in a file there,
    /// so your own PC is not changed. VALIGIA_HOME names another home folder, and VALIGIA_REGISTRY=1 uses the real settings.
    static readonly Home Real = new(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ("AppData/Roaming", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)), ("AppData/Local", Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),
        ("Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)), ("Pictures", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)));
    static readonly Home? Test = Here.CustomData != null && Here.File("HOME") is { } h ? new Home(h) : null;
    public readonly Home From = Test ?? Real, To = Test ?? (Here.CustomData is { } d ? new Home(Path.Combine(d, "home")) : Real);
    readonly ISettings here = new WindowsSettings(), settings = Here.CustomData == null || Here.Env("REGISTRY") != null ? new WindowsSettings() : new FileSettings();
    static string Backups => Path.Combine(Here.DataFolder, "Backups");

    /// The lists are new: draw them again.
    public event Action? Changed;
    /// Only ticks, the message or the buttons are new.
    public event Action? Touched;

    // Packing
    public IReadOnlyList<Section> Sections { get; private set; } = [];
    public bool Loading { get; private set; }
    Manifest found = new(); IReadOnlyList<Candidate> files = [];
    // Unpacking
    public string? Folder { get; private set; }
    public Manifest? Arrived { get; private set; }
    public bool FromWeb { get; private set; }
    public IReadOnlyList<Section> Incoming { get; private set; } = [];
    readonly HashSet<string> ticked = [];
    /// What the user ticked or unticked in this suitcase. It stays when the list is made again after a change.
    readonly Dictionary<string, bool> choices = [];
    /// What became of each program: null for installed.
    readonly Dictionary<string, string?> results = [];
    public bool CanUndo { get; private set; }

    public bool Busy { get; private set; }
    public bool Installing { get; private set; }
    bool stop;
    public string? Message { get; private set; }
    /// The programs that wait for a last yes.
    public IReadOnlyList<string>? Asking { get; private set; }

    public void Say(string? message) { Message = message; Touched?.Invoke(); }
    void Say(Exception e) { if (e is not Problem) Here.Log(e.ToString()); Say(e.Message); }

    public bool IsOn(Item i) => Store.State.Takes(i);
    public void Set(IEnumerable<Item> items, bool on) { Store.Update(s => s.Set(items, on)); Touched?.Invoke(); }
    HashSet<string> Taken => [.. Sections.SelectMany(s => s.Items).Where(IsOn).Select(i => i.Id)];
    public long Size { get { var on = Taken; return files.Where(f => on.Contains(f.Id)).Sum(f => f.Size); } }

    public void Start() { CanUndo = Unpack.Last(Backups) != null; Look(); }
    public async void Look()
    {
        if (Loading) return; Loading = true; Touched?.Invoke(); var added = Store.State.Added;
        try { var (m, f) = await Task.Run(() => (Inventory.Look(From, here), Suitcase.Candidates(From, added))); Loading = false; Show(m, f); }
        catch (Exception e) { Loading = false; Say(e); }
    }
    public void Show(Manifest m, IReadOnlyList<Candidate> f) { found = m; files = f; Sections = Lists.Packing(m, f); Changed?.Invoke(); }

    /// Makes "Valigia 2026-01-31" inside the folder that was chosen.
    public async void Pack(string parent)
    {
        var name = "Valigia " + DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); var to = Path.Combine(parent, name); for (int i = 2; Path.Exists(to); i++) to = Path.Combine(parent, $"{name} ({i})");
        var on = Taken; var take = files.Where(f => on.Contains(f.Id)).ToList(); Busy = true; Say((string?)null);
        try
        {
            var m = await Task.Run(() => Suitcase.Pack(found.Only(on.Contains), take.Select(f => f.Path), From, to, take.Where(f => f.Findings.Count > 0).ToDictionary(f => f.Path, f => f.Sha))); Busy = false;
            Say($"Packed {Count(m.Files.Count, "file")} and the names of {Count(m.Programs.Count, "program")} into “{Path.GetFileName(to)}”.");
            if (Here.CustomData == null) Host.Reveal(to);
        }
        catch (Exception e) { Busy = false; Say(e); Look(); }
    }
    static string Count(int n, string what) => $"{n} {what}{(n == 1 ? "" : "s")}";

    public void Add(IEnumerable<string> paths)
    {
        var no = new List<string>(); var yes = new List<string>();
        foreach (var p in paths) if (File.Exists(p) && From.Name(p) is { } n && Rules.Open(n, From) != null && new FileInfo(p).Length <= Suitcase.Limit) yes.Add(n); else no.Add(Path.GetFileName(p));
        Store.Update(s => s with { Added = [.. s.Added.Union(yes, StringComparer.OrdinalIgnoreCase)] });
        Say(no.Count == 0 ? null : $"Left out {string.Join(", ", no)}: Valigia doesn’t pack keys, logins, folders, very large files or anything outside your user folder."); Look();
    }
    public void Forget(string id) { Store.Update(s => s with { Added = [.. s.Added.Where(a => "file:" + a != id)] }); Look(); }

    public async void Open(string folder, bool quiet = false)
    {
        Busy = true; Asking = null; if (!quiet) { results.Clear(); choices.Clear(); Say((string?)null); }
        try
        {
            var (m, a, now, web) = await Task.Run(() => { var m = Suitcase.Open(folder); return (m, Suitcase.Arrivals(m, folder, To), Inventory.Look(To, here), Suitcase.Mark(folder, m) != null); });
            Busy = false; Receive(m, a, now, folder, web);
        }
        catch (Exception e) { Busy = false; Say(e); }
    }
    public void Receive(Manifest m, IReadOnlyList<Arrival> a, Manifest now, string folder, bool web)
    {
        Folder = folder; Arrived = m; var (sections, on) = Lists.Unpacking(m, a, now, settings, FromWeb = web); Incoming = sections; ticked.Clear(); ticked.UnionWith(on);
        foreach (var i in sections.SelectMany(s => s.Free)) if (choices.TryGetValue(i.Id, out bool yes)) { if (yes) ticked.Add(i.Id); else ticked.Remove(i.Id); }
        CanUndo = Unpack.Last(Backups) != null; Changed?.Invoke();
    }
    /// The lines of a file as it would be here, next to those of the one it replaces. Null when it is not text.
    public IReadOnlyList<Diff.Line>? Compare(Item i)
    {
        if (Arrived is not { } m || Folder is not { } from || m.Files.FirstOrDefault(f => "file:" + f.Path == i.Id) is not { } f || Suitcase.Content(f, m, from, To) is not { } d) return null;
        return Diff.Of(Rules.Open(f.Path, To) is { } to && File.Exists(to) ? Disk.Read(to) : null, d);
    }
    public bool IsTicked(Item i) => ticked.Contains(i.Id);
    public void Tick(IEnumerable<Item> items, bool on) { foreach (var i in items.Where(i => !i.Fixed)) { choices[i.Id] = on; if (on) ticked.Add(i.Id); else ticked.Remove(i.Id); } Asking = null; Touched?.Invoke(); }
    /// Why a program could not be installed.
    public string? Failure(Item i) => results.GetValueOrDefault(i.Id);
    /// For pictures.
    public void Pretend(string id, string trouble, string message) { results[id] = trouble; Message = message; }
    static bool IsProgram(string id) => id.StartsWith("program:") || id.StartsWith("ext:");
    public int ToPlace => ticked.Count(t => !IsProgram(t));
    IReadOnlyList<string> ToInstall => [.. Incoming.SelectMany(s => s.Items).Where(i => IsProgram(i.Id) && ticked.Contains(i.Id)).Select(i => i.Id)];
    public int Installable => ToInstall.Count;

    public async void Place()
    {
        if (Arrived is not { } m || Folder is not { } from || Busy) return; var chosen = ticked.ToHashSet(); Busy = true; Say((string?)null);
        try { var r = await Task.Run(() => { var r = Unpack.Run(m, from, To, chosen, settings, Backups); Tell(); return r; }); After(r, $"Put {Count(r.Done, "thing")} in place. Copies of what was replaced are kept. Sign out and in to see every change."); }
        catch (Exception e) { Busy = false; Say(e); }
    }
    public async void Undo()
    {
        if (Unpack.Last(Backups) is not { } last || Busy) return; Busy = true; Say((string?)null);
        try { var r = await Task.Run(() => { var r = Unpack.Undo(last, To, settings); Tell(); return r; }); After(r, $"Brought back {Count(r.Done, "thing")}."); }
        catch (Exception e) { Busy = false; CanUndo = Unpack.Last(Backups) != null; Say(e); }
    }
    void Tell() { if (settings is WindowsSettings) Native.SettingsChanged(); }
    void After(Report r, string good)
    {
        Busy = false; CanUndo = Unpack.Last(Backups) != null; foreach (var p in r.Problems) Here.Log(p);
        Say(string.Join(" ", r.Problems.Take(3).Prepend(good)) + (r.Problems.Count > 3 ? $" And {r.Problems.Count - 3} more, in log.txt." : "")); if (Folder is { } f) Open(f, true);
    }

    public void Ask() { Asking = ToInstall is { Count: > 0 } l && !Busy ? l : null; Touched?.Invoke(); }
    public void Cancel() { if (Installing) { stop = true; Say("Stops after this one."); } else { Asking = null; Touched?.Invoke(); } }
    public async void Install()
    {
        if (Asking is not { } list || Busy) return; Asking = null; Busy = Installing = true; stop = false; int done = 0; var failed = new List<string>(); results.Clear();
        for (int i = 0; i < list.Count && !stop; i++)
        {
            var id = list[i]; var name = id[(id.IndexOf(':') + 1)..]; Say($"Installing {i + 1} of {list.Count}: {name}");
            string? trouble; try { trouble = await Task.Run(() => Inventory.Install(id)); } catch (Exception e) { Here.Log(e.ToString()); trouble = e.Message; }
            Here.Log($"{name}: {trouble ?? "installed"}"); if (trouble == null) done++; else { failed.Add(name); results[id] = trouble; }
        }
        Busy = Installing = false; if (Folder is { } f) Open(f, true);
        Say($"Installed {Count(done, "program")}." + (failed.Count == 0 ? "" : $" {failed.Count} failed: {string.Join(", ", failed.Take(3))}{(failed.Count > 3 ? " and others" : "")}. The list says why.") + (stop ? " Stopped before the rest." : ""));
    }
}
