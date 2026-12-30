namespace Valigia.Core;

/// What the app remembers. The lists are replaced, never changed in place.
public sealed record AppState
{
    /// Files the user added to the list, relative to the home folder.
    public IReadOnlyList<string> Added { get; init; } = [];
    /// Items the user switched off or on, against their default.
    public IReadOnlyList<string> Off { get; init; } = [];
    public IReadOnlyList<string> On { get; init; } = [];

    public bool Takes(string id, bool byDefault) => byDefault ? !Off.Contains(id) : On.Contains(id);
    public AppState Set(IEnumerable<Item> items, bool on)
    {
        HashSet<string> no = [.. Off], yes = [.. On];
        foreach (var i in items.Where(i => !i.Fixed)) if (i.On) { if (on) no.Remove(i.Id); else no.Add(i.Id); } else { if (on) yes.Add(i.Id); else yes.Remove(i.Id); }
        return this with { Off = [.. no.Order(StringComparer.Ordinal)], On = [.. yes.Order(StringComparer.Ordinal)] };
    }
}
