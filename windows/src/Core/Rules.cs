using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Valigia.Core;

public enum Group { Shell, Git, Ssh, Terminal, Tools, Editor, Agents, Looks, Wallpapers, Yours }

/// Which files may travel. Only files named here are offered, one by one: never a whole folder, because tools keep
/// their logins next to their settings.
public static partial class Rules
{
    public static string Title(this Group g) => g switch { Group.Ssh => "SSH addresses", Group.Tools => "Command line tools", Group.Editor => "Editors", Group.Agents => "Claude Code", Group.Looks => "Bars, light and themes", Group.Yours => "Added by you", _ => g.ToString() };
    /// The one file of .ssh that may travel. It only does when someone ticks it, on both sides.
    public const string Ssh = ".ssh/config";
    const string Packages = "AppData/Local/Packages/";

    /// "*" stands for any name inside one folder, "**" for any folders in between.
    public static readonly IReadOnlyList<(Group Group, string[] Paths)> Allowed =
    [
        (Group.Shell, [.. from d in new[] { "PowerShell", "WindowsPowerShell" } from f in new[] { "profile", "Microsoft.PowerShell_profile", "Microsoft.VSCode_profile" } select $"Documents/{d}/{f}.ps1",
            ".bashrc", ".bash_profile", ".bash_aliases", ".profile", ".inputrc", ".minttyrc", ".aliases", ".wslconfig", ".config/starship.toml", "*.omp.json", ".config/ohmyposh/*.json", "AppData/Roaming/nushell/config.nu", "AppData/Roaming/nushell/env.nu"]),
        (Group.Git, [".gitconfig", ".gitignore", ".gitignore_global", ".gitattributes", ".gitmessage", ".config/git/config", ".config/git/ignore", ".config/git/attributes"]),
        (Group.Ssh, [Ssh]),
        (Group.Terminal, [Packages + "Microsoft.WindowsTerminal_8wekyb3d8bbwe/LocalState/settings.json", Packages + "Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe/LocalState/settings.json", "AppData/Local/Microsoft/Windows Terminal/settings.json",
            "AppData/Roaming/alacritty/*.toml", ".wezterm.lua", ".config/wezterm/*.lua"]),
        (Group.Tools, [Packages + "Microsoft.DesktopAppInstaller_8wekyb3d8bbwe/LocalState/settings.json", "AppData/Roaming/bat/config", "AppData/Roaming/bat/themes/*.tmTheme", "AppData/Roaming/lsd/*.yaml", "AppData/Roaming/fd/ignore", "AppData/Local/lazygit/config.yml", "AppData/Roaming/lazygit/config.yml", ".config/ripgrep/config",
            ".vimrc", "_vimrc", "AppData/Local/nvim/**/*.lua", "AppData/Local/nvim/init.vim", "AppData/Roaming/helix/*.toml", ".glzr/glazewm/config.yaml", "komorebi.json", ".config/whkdrc", ".editorconfig"]),
        (Group.Editor, [.. from e in new[] { "Code", "Cursor" } from f in new[] { "settings.json", "keybindings.json", "snippets/*" } select $"AppData/Roaming/{e}/User/{f}", "AppData/Roaming/Zed/settings.json", "AppData/Roaming/Zed/keymap.json"]),
        (Group.Agents, [".claude/CLAUDE.md", ".claude/settings.json", ".claude/commands/*.md", ".claude/agents/*.md"]),
        // Not Timbro: its file says which folders were stamped, and those are not on the other PC.
        (Group.Looks, [.. new[] { "Cornice", "Tavolozza", "Lanterna", "Oblo", "Persiana", "Vetrata", "Portineria" }.Select(n => $"AppData/Roaming/{n}/state.json")]),
        (Group.Wallpapers, [.. new[] { "jpg", "jpeg", "png", "heic", "webp", "tiff" }.Select(x => "Pictures/Wallpapers/*." + x)]),
    ];

    /// Files on the list that are only data. Any other can run commands, or tell a program to: a shell profile, a Git alias, an
    /// editor's terminal, instructions for Claude Code. Those wait for a tick of their own when they arrive.
    static readonly string[] Harmless = [".gitignore", ".gitignore_global", ".gitattributes", ".gitmessage", ".config/git/ignore", ".config/git/attributes", ".editorconfig", "AppData/Roaming/fd/ignore", "AppData/Roaming/lsd/*.yaml", "AppData/Roaming/bat/themes/*.tmTheme", Packages + "Microsoft.DesktopAppInstaller_8wekyb3d8bbwe/LocalState/settings.json", "AppData/Roaming/Code/User/snippets/*", "AppData/Roaming/Cursor/User/snippets/*"];
    public static bool CanRun(string path) => GroupOf(path) is not (Group.Looks or Group.Wallpapers) && !Harmless.Any(h => Matches(path, h));

    public static Group? GroupOf(string path) => Allowed.Where(a => a.Paths.Any(p => Matches(path, p))).Select(a => (Group?)a.Group).FirstOrDefault();
    public static bool Matches(string path, string pattern) => Fits(path.Split('/'), pattern.Split('/'));
    static bool Fits(ReadOnlySpan<string> p, ReadOnlySpan<string> q)
    {
        if (q.Length == 0) return p.Length == 0;
        if (q[0] == "**") { for (int i = 0; i <= Math.Min(p.Length, 6); i++) if (Fits(p[i..], q[1..])) return true; return false; }
        if (p.Length == 0) return false;
        bool ok = q[0].StartsWith('*') ? !Same(p[0], "desktop.ini") && p[0].Length >= q[0].Length && p[0].EndsWith(q[0][1..], StringComparison.OrdinalIgnoreCase) : Same(p[0], q[0]);
        return ok && Fits(p[1..], q[1..]);
    }
    static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

    static readonly HashSet<string> Sealed = [".ssh", ".gnupg", "gnupg", ".aws", ".azure", ".kube", ".docker", ".netrc", "_netrc", ".npmrc", ".pypirc", ".git-credentials", "hosts.yml", "mcp.json", "cookies", "login data", "web data", "local state", "supabase.json", ".claude.json", "nuget.config", "rclone.conf", "gcloud", "keychains", "authorized_keys", "known_hosts",
        // What starts by itself when you sign in.
        "startup", "launchagents", "launchdaemons"];
    /// Where Windows keeps its own passwords and keys, inside a folder named Microsoft.
    static readonly HashSet<string> SealedByWindows = ["credentials", "protect", "vault", "crypto", "systemcertificates", "identitycrl", "tokenbroker", "ngc"];
    static readonly HashSet<string> Endings = [".env", ".pem", ".key", ".p12", ".pfx", ".ppk", ".jks", ".keystore", ".gpg", ".kdbx", ".keychain", ".keychain-db"];

    /// Files that hold keys or logins, or that run by themselves. They never travel, not even when added by hand, in either direction.
    public static bool Refused(string path) => Plain(path) is not { } p || p != Ssh && Refuses(p);
    static bool Refuses(string plain)
    {
        var parts = plain.Split('/', StringSplitOptions.RemoveEmptyEntries); if (parts.Length == 0) return true;
        for (int i = 0; i < parts.Length; i++) if (Sealed.Contains(parts[i]) || i > 0 && parts[i - 1] == "microsoft" && SealedByWindows.Contains(parts[i])) return true;
        var last = parts[^1];
        return last.Contains("history") || last.Contains("credential") || last.Contains("session") || last.StartsWith(".env.") || last.StartsWith("id_") || last.StartsWith("ntuser.") || Endings.Contains(Path.GetExtension(last));
    }
    /// Names are compared without case, look-alike forms and invisible characters. Null when it is no proper text.
    static string? Plain(string s)
    {
        try
        {
            var b = new StringBuilder(); foreach (var r in s.Replace('\\', '/').Normalize(NormalizationForm.FormKC).EnumerateRunes()) if (!Invisible(r)) b.Append(r.ToString());
            return b.ToString().ToLowerInvariant().Normalize(NormalizationForm.FormKC).Replace('\\', '/');
        }
        catch (ArgumentException) { return null; }
    }
    static bool Invisible(Rune r) => Rune.GetUnicodeCategory(r) == UnicodeCategory.Format || r.Value is 0x34F or 0x115F or 0x1160 or 0x17B4 or 0x17B5 or 0x3164 or 0xFFA0 or (>= 0x180B and <= 0x180F) or (>= 0xFE00 and <= 0xFE0F) or (>= 0xE0000 and <= 0xE0FFF);

    /// Finds the real file behind a path, and checks that too: a link must not lead to a key. Null when it may not be touched.
    public static string? Open(string path, Home home)
    {
        if (!IsInside(path) || Refused(path) || Disk.Real(home.At(path)) is not { } real || Plain(real) is not { } p) return null;
        // .ssh/config itself may be used, but only under that name, not through a link from another file.
        if (Plain(path) == Ssh && p.EndsWith("/" + Ssh)) p = p[..^Ssh.Length] + "config";
        return Refuses(p) ? null : real;
    }
    /// A path from a suitcase is only used if it stays inside the home folder and Windows takes it for what it says:
    /// no drives, no streams, no short names (PROGRA~1), no endings that Windows drops, no devices.
    public static bool IsInside(string path)
    {
        if (path is "" or null || path.Length > 1000 || path.Any(c => char.IsControl(c) || "\\:*?\"<>|".Contains(c))) return false;
        for (int i = 0; i < path.Length; i++) if (char.IsSurrogate(path[i])) { if (i + 1 < path.Length && char.IsSurrogatePair(path[i], path[i + 1])) i++; else return false; }
        return path.Split('/').All(s => s != "" && s[^1] is not ('.' or ' ') && s[0] != ' ' && !Short().IsMatch(s) && !Device().IsMatch(s));
    }
    [GeneratedRegex(@"~[0-9]+(\.|$)")] private static partial Regex Short();
    [GeneratedRegex(@"^(con|prn|aux|nul|conin\$|conout\$|(com|lpt)[0-9¹²³])\s*(\.|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)] private static partial Regex Device();
}
