using System.Text;
using System.Text.RegularExpressions;

namespace Valigia.Core;

/// Line 0 stands for the whole file.
public sealed record Finding(int Line, string What)
{
    public string Words => Line == 0 ? What : $"line {Line} " + (What.StartsWith("is ") ? What : "looks like it holds " + What);
}

/// Looks for keys and passwords in a file that is allowed to travel. The rules are the Mac app's, and a few for PowerShell and .NET.
public static class Scanner
{
    const string Names = "(?:token|secret|passw(?:or)?d|passphrase|api[_-]?key|access[_-]?key|account[_-]?key|auth[_-]?key|private[_-]?key|credentials?)";
    /// Eight characters or more that are not a whole true/false/null, a variable, a command, a path, a colour, a placeholder or the start of a list.
    const string Value = """(?:'(?=\$)|["']?(?!\$[A-Za-z_({]))(?!(?:true|false|null|none|undefined)(?![^\s"',;}\])])|~/|\.{0,2}/[A-Za-z.][\w.-]*(?:/|["'\s]|$)|#[0-9a-fA-F]{3,8}(?![^\s"',;}\])])|<[^>]*>|[\[{(]+(?:["'\s]|$)|\()[^\s"']{8,}""";
    static readonly (Regex Rule, string What)[] Known = [.. new (string, string)[]
    {
        ("-----BEGIN [A-Z ]*PRIVATE KEY", "a private key"), (@"\b(sk|rk|pk)[-_](live|test|proj|ant|or)[-_][A-Za-z0-9_-]{8,}", "an API key"), (@"\bsk-[A-Za-z0-9_-]{20,}", "an API key"),
        (@"\b(gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|glpat-[A-Za-z0-9_-]{16,}|npm_[A-Za-z0-9]{20,}|sbp_[a-f0-9]{20,}|xox[abprs]-[A-Za-z0-9-]{10,}|ph[xc]_[A-Za-z0-9]{20,}|whsec_[A-Za-z0-9]{16,}|nfp_[A-Za-z0-9]{20,}|sntrys_[A-Za-z0-9_=+/-]{20,})", "an access token"),
        (@"\b(AKIA|ASIA)[A-Z0-9]{16}\b", "an AWS key"), (@"\bAIza[A-Za-z0-9_-]{30,}", "a Google key"), (@"\beyJ[A-Za-z0-9_-]{8,}\.eyJ[A-Za-z0-9_-]{8,}\.", "a signed token"),
        ("""://[^/\s:@"']+:[^/\s@"'$]{3,}@""", "a password in an address"),
        ("(?i)" + Names + """[A-Za-z0-9_]*["']?\s*[:=]\s*""" + Value, "a password or key"),
        // PowerShell and cmd: ${env:NAME} = value, SetEnvironmentVariable("NAME", "value"), Set-Item env:NAME value, setx NAME value
        ("(?i)" + Names + """\w*(?:\}\s*=\s*|["']\s*,\s*|["']?\s+-value\s+)""" + Value, "a password or key"),
        (@"(?i)\benv:\w*" + Names + """\w*["']?\s+""" + Value, "a password or key"),
        (@"(?i)\bset(?:env|x|-environment|-item)?\s+(?:[-/]\S+\s+)*[""']?\w*" + Names + """\w*["']?\s+""" + Value, "a password or key"),
        ("""(?i)convertto-securestring\s+(?:-(?:string|asplaintext|force)\s+)*""" + Value, "a password or key"),
        // XML: key="Password" value="..."
        ("(?i)" + Names + """\w*["']\s+value\s*=\s*""" + Value, "a password or key"),
        ("(?i)(?:--?|/)" + Names + @"[\s=:]+" + Value, "a password or key"),
        ("""(?i)authorization["']?\s*[:=]\s*["']?(?:bearer|basic|token)\s+""" + Value, "a login"),
    }.Select(k => (new Regex(k.Item1, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)), k.Item2))];

    /// A file that can't be read as text can't be checked, so it is held back.
    public static IReadOnlyList<Finding> Look(byte[]? data)
    {
        if (data == null) return [new(0, "it could not be read")];
        return Text(data) is { } t && !t.Text.Contains('\0') ? Look(t.Text) : [new(0, "it is not plain text, so it can't be checked")];
    }
    public static IReadOnlyList<Finding> Look(string text)
    {
        var found = new List<Finding>(); int n = 0;
        foreach (var l in Regex.Split(text, "\r\n|[\n\v\f\r\u0085\u2028\u2029]"))
        {
            n++; if (l.Length >= 20_000) { found.Add(new(n, "is too long to be checked")); continue; }
            try { foreach (var (rule, what) in Known) if (rule.IsMatch(l)) { found.Add(new(n, what)); break; } }
            catch (RegexMatchTimeoutException) { found.Add(new(n, "is too long to be checked")); }
        }
        return found;
    }
    /// UTF-8, or UTF-16 with its mark, as old PowerShell writes it. The encoding is for writing it back the same way.
    public static (string Text, Encoding Encoding)? Text(byte[] d)
    {
        Encoding e = d is [0xFF, 0xFE, ..] ? new UnicodeEncoding(false, true, true) : d is [0xFE, 0xFF, ..] ? new UnicodeEncoding(true, true, true) : new UTF8Encoding(d is [0xEF, 0xBB, 0xBF, ..], true);
        try { return (e.GetString(d, e.Preamble.Length, d.Length - e.Preamble.Length), e); } catch (ArgumentException) { return null; }
    }
}
