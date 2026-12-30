namespace Valigia.Core;

/// What the app remembers. The lists are replaced, never changed in place.
public sealed record AppState
{
    /// Files the user added to the list, relative to the home folder.
    public IReadOnlyList<string> Added { get; init; } = [];
    /// Items the user switched off or on, against their default.
    public IReadOnlyList<string> Off { get; init; } = [];
    public IReadOnlyList<string> On { get; init; } = [];

    /// Files taken although a line looked like a key: a seal of the content that was on show. If the file changes, the yes is gone.
    public IReadOnlyDictionary<string, string> Despite { get; init; } = new Dictionary<string, string>();
    /// Makes the seals useless to anyone who guesses at the content of a short file.
    public string Salt { get; init; } = "";

    string Seal(string sha) => Convert.ToHexStringLower(System.Security.Cryptography.HMACSHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Salt), System.Text.Encoding.UTF8.GetBytes(sha)));
    public bool Takes(string id, bool byDefault, string? risk = null) => risk != null ? Salt != "" && Despite.TryGetValue(id, out var s) && s == Seal(risk) : byDefault ? !Off.Contains(id) : On.Contains(id);
    public bool Takes(Item i) => Takes(i.Id, i.On, i.Risk);
    public bool Takes(Candidate c) => Takes(c.Id, c.ByDefault, c.Risk);
    public AppState Set(IEnumerable<Item> items, bool on)
    {
        HashSet<string> no = [.. Off], yes = [.. On]; var despite = new Dictionary<string, string>(Despite); var s = Salt != "" ? this : this with { Salt = Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)) };
        foreach (var i in items.Where(i => !i.Fixed)) if (i.Risk is { } sha) { if (on) despite[i.Id] = s.Seal(sha); else despite.Remove(i.Id); } else if (i.On) { if (on) no.Remove(i.Id); else no.Add(i.Id); } else { if (on) yes.Add(i.Id); else yes.Remove(i.Id); }
        return s with { Despite = despite, Off = [.. no.Order(StringComparer.Ordinal)], On = [.. yes.Order(StringComparer.Ordinal)] };
    }
}
