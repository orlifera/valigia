using System.Globalization;
using System.Text;

namespace Valigia.Core;

/// Two versions of a file, line by line. Every line is in it, so that nothing goes unseen.
public static class Diff
{
    public enum Kind { Same, Gone, New }
    public sealed record Line(Kind Kind, string Text);
    /// Larger ones are shown as all of the old and all of the new.
    const long Cells = 9_000_000;

    /// Null when the new file is not text.
    public static IReadOnlyList<Line>? Of(byte[]? old, byte[] now)
    {
        if (Lines(now) is not { } b) return null; var a = old == null ? [] : Lines(old) ?? ["(not plain text)"];
        int start = 0; while (start < a.Length && start < b.Length && a[start] == b[start]) start++;
        int end = 0; while (end < a.Length - start && end < b.Length - start && a[^(end + 1)] == b[^(end + 1)]) end++;
        var x = a[start..^end]; var y = b[start..^end]; var middle = new List<Line>();
        if ((long)x.Length * y.Length > Cells) { middle.AddRange(x.Select(l => new Line(Kind.Gone, l))); middle.AddRange(y.Select(l => new Line(Kind.New, l))); }
        else
        {
            // The longest common part, counted from the end.
            var n = new int[x.Length + 1, y.Length + 1]; for (int i = x.Length - 1; i >= 0; i--) for (int j = y.Length - 1; j >= 0; j--) n[i, j] = x[i] == y[j] ? n[i + 1, j + 1] + 1 : Math.Max(n[i + 1, j], n[i, j + 1]);
            for (int i = 0, j = 0; i < x.Length || j < y.Length;)
                if (i < x.Length && j < y.Length && x[i] == y[j]) { middle.Add(new(Kind.Same, x[i])); i++; j++; }
                else if (i < x.Length && (j == y.Length || n[i + 1, j] >= n[i, j + 1])) middle.Add(new(Kind.Gone, x[i++])); else middle.Add(new(Kind.New, y[j++]));
        }
        return [.. a[..start].Select(l => new Line(Kind.Same, l)), .. middle, .. a[^end..].Select(l => new Line(Kind.Same, l))];
    }
    static string[]? Lines(byte[] d)
    {
        if (Scanner.Text(d) is not { } t || t.Text.Contains('\0')) return null; var l = t.Text.ReplaceLineEndings("\n").Split('\n'); return [.. (l[^1] == "" ? l[..^1] : l).Select(Plain)];
    }
    /// Characters that hide or reorder text are written out, so that a line reads as what it is.
    static string Plain(string s)
    {
        if (s.All(c => c is >= ' ' and <= '~' or '\t')) return s; var b = new StringBuilder();
        foreach (var r in s.EnumerateRunes()) if (r.Value == '\t' || Rune.GetUnicodeCategory(r) is not (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)) b.Append(r.ToString()); else b.Append($"[U+{r.Value:X4}]");
        return b.ToString();
    }
}
