using System.Text;
using Valigia.Core;
using Xunit;

sealed class Fake : ISettings
{
    public readonly Dictionary<string, int> V = []; public readonly HashSet<string> Odd = [];
    public (int? Value, bool Odd) Get(Preference p) => Odd.Contains(p.Id) ? (null, true) : (V.TryGetValue(p.Id, out int v) ? v : null, false);
    public void Set(Preference p, int? v) { if (v is { } n) V[p.Id] = n; else V.Remove(p.Id); }
}

public sealed class CoreTests : IDisposable
{
    readonly string root = Disk.Real(Directory.CreateTempSubdirectory("valigia").FullName)!;
    readonly Home old, now; string Bag => Path.Combine(root, "bag"); string Saved => Path.Combine(root, "saved");
    const string Rc = ".bashrc", Vim = ".vimrc", Git = ".gitconfig";
    public CoreTests() { old = new(Path.Combine(root, "Users", "ann")); now = new(Path.Combine(root, "Users", "bob")); Directory.CreateDirectory(old.Root); Directory.CreateDirectory(now.Root); }
    public void Dispose() => Directory.Delete(root, true);

    static void Put(Home h, string p, string t) => PutBytes(h, p, Encoding.UTF8.GetBytes(t));
    static void PutBytes(Home h, string p, byte[] d) { var f = h.At(p); Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllBytes(f, d); }
    static string? Text(Home h, string p) => File.Exists(h.At(p)) ? File.ReadAllText(h.At(p)) : null;
    static void Link(Home h, string from, string to) { Directory.CreateDirectory(Path.GetDirectoryName(h.At(from))!); if (Directory.Exists(h.At(to))) Directory.CreateSymbolicLink(h.At(from), h.At(to)); else File.CreateSymbolicLink(h.At(from), h.At(to)); }
    Report Unpacked(Manifest m, params string[] ids) => Do(m, new Fake(), ids);
    Report Do(Manifest m, ISettings s, params string[] ids) => Unpack.Run(m, Bag, now, ids.Select(i => i.StartsWith("pref:") ? i : "file:" + i).ToHashSet(), s, Saved);
    Manifest Pack(params string[] files) => Suitcase.Pack(new Manifest(), files, old, Bag);
    IEnumerable<string> Offered(params string[] added) => Suitcase.Candidates(old, added).Select(c => c.Path);
    IEnumerable<Change> Changes(Manifest m) => Suitcase.Arrivals(m, Bag, now).Select(a => a.Change);

    static readonly string[] Secret = [".ssh/id_ed25519", ".ssh/known_hosts", ".ssh/work.pub", ".ssh/config.d/work", "Documents/PowerShell/ConsoleHost_history.txt", ".bash_history", ".npmrc", "AppData/Roaming/GitHub CLI/hosts.yml", ".work.env", ".env", ".env.local", "AppData/Roaming/Code/User/mcp.json", "AppData/Roaming/Mensola/supabase.json",
        ".aws/credentials", ".claude.json", ".git-credentials", "_netrc", "keys/server.ppk", "AppData/Roaming/NuGet/NuGet.Config", "AppData/Roaming/Microsoft/Credentials/ABC", "AppData/Roaming/Microsoft/Protect/x", "AppData/Roaming/Microsoft/Windows/Start Menu/Programs/Startup/go.cmd", "AppData/Roaming/gcloud/x.json", "id_rsa_old", "NTUSER.DAT"];

    [Fact]
    public void LoginsAreNeverOffered()
    {
        foreach (var p in Secret) Put(old, p, "x"); Put(old, Rc, "alias ll='ls -l'"); Put(old, "notes/plan.txt", "x");
        Assert.Equal([Rc], Offered());
        Assert.Equal([Rc, "notes/plan.txt"], Offered([.. Secret, "../bob/x", "/etc/hosts", "notes/plan.txt"]));
        Assert.Equal([Rc], Pack([.. Secret, "../bob/x", Rc]).Files.Select(f => f.Path)); Assert.Equal([Rc], Directory.GetFiles(Path.Combine(Bag, "files"), "*", SearchOption.AllDirectories).Select(Path.GetFileName));
    }
    [Fact]
    public void TheSshConfigTravelsOnlyWhenTicked()
    {
        Put(old, ".ssh/config", "Host box\n  HostName box.example.com"); Put(old, ".ssh/id_rsa", "x"); var c = Assert.Single(Suitcase.Candidates(old)); Assert.Equal((Rules.Ssh, false, 0), (c.Path, c.ByDefault, c.Findings.Count));
        var m = Pack(Rules.Ssh); var a = Assert.Single(Suitcase.Arrivals(m, Bag, now)); Assert.Equal((Change.New, false), (a.Change, a.ByDefault)); Assert.Equal(1, Unpacked(m, Rules.Ssh).Done); Assert.StartsWith("Host box", Text(now, Rules.Ssh));
        foreach (var p in new[] { ".ssh/config/x", "x/.ssh/config", ".ssh/Config2", ".ssh" }) Assert.True(Rules.Refused(p), p);
    }
    [Fact]
    public void ALinkToALoginIsNotFollowed()
    {
        Put(old, ".ssh/id_rsa", "x"); Put(old, ".ssh/config", "x"); Put(old, "dotfiles/vimrc", "set nu"); Link(old, Rc, ".ssh/id_rsa"); Link(old, Vim, "dotfiles/vimrc"); Link(old, ".profile", ".ssh/config"); Link(old, ".inputrc", "nowhere");
        Assert.Equal([Rules.Ssh, Vim], Offered());
        File.Delete(old.At(".ssh/config")); Link(old, ".ssh/config", ".ssh/id_rsa"); Assert.Equal([Vim], Offered());
        Put(old, "keys/.ssh/a.txt", "x"); Link(old, "odd", "keys/.ssh"); Assert.Equal([Vim], Offered("odd/a.txt"));
    }
    [Fact]
    public void KeysAreFound()
    {
        // Put together here, so that no tool takes this file for a leak.
        static string Many(string s, int n) => string.Concat(Enumerable.Repeat(s, n));
        string[] bad = ["export OPENAI_API_KEY=" + "sk-" + Many("a1", 14), "token: \"" + "ghp_" + Many("Z9", 14) + "\"", "PASSWORD='hunter2hunter2'", "-----BEGIN OPENSSH " + "PRIVATE KEY-----", "url = https://me:" + "pa55word@example.com/x", "AWS=" + "AKIA" + "ABCDEFGHIJKLMNOP", "\"secret\": \"abcdefgh12345\""];
        foreach (var b in bad) Assert.True(Scanner.Look("a\n" + b).Select(f => f.Line).SequenceEqual([2]), b);
        foreach (var ok in new[] { "export PATH=$HOME/bin:$PATH", "export TOKEN=$(security find-generic-password -w)", "API_KEY=\"$KEY\"", "# set your password first", "tokenizer = fast", "secretFile = ~/.secrets/file", "password: true", "https://example.com:8080/x", "bindkey '^R' history" }) Assert.True(Scanner.Look(ok).Count == 0, ok);
        Put(old, Rc, "x\r\n" + bad[0]); var c = Suitcase.Candidates(old)[0]; Assert.False(c.ByDefault); Assert.Equal(2, c.Findings[0].Line);
    }
    [Fact]
    public void KeysInEveryKindOfFile()
    {
        var k = "abcd1234" + "efgh5678";
        foreach (var b in new[] { $"set -gx GITHUB_TOKEN {k}", $"set -U my_secret '{k}'", $"set-environment -g API_KEY {k}", $"setenv API_KEY {k}", $"Authorization: Bearer {k}", $"extraheader = AUTHORIZATION: basic {k}", $"alias x='tool --token {k}'", $"--password={k}", $"password=true{k}", $"password = null{k}", $"SECRET='${k}'", $"secret=/{k}+x", $"api-key: {k}",
            $"$env:GITHUB_TOKEN = \"{k}\"", $"$env:GITHUB_TOKEN='{k}'", $"${{env:API_KEY}} = '{k}'", $"[Environment]::SetEnvironmentVariable(\"API_KEY\", \"{k}\", \"User\")", $"Set-Item env:API_KEY {k}", $"Set-Item -Path Env:API_KEY -Value {k}", $"setx API_KEY {k}", $"setx /M API_KEY \"{k}\"", $"set API_KEY={k}", $"ConvertTo-SecureString \"{k}\" -AsPlainText -Force", $"ConvertTo-SecureString -String '{k}'", $"<add key=\"ClearTextPassword\" value=\"{k}\" />", $"net use x: /password:{k}", $"$password = '{k}'", $"AccountKey={k}" })
            Assert.True(Scanner.Look(b).Count == 1, b);
        foreach (var ok in new[] { "set -gx API_KEY $OTHER_KEY", "set -gx API_KEY (security find-generic-password -w)", "\"tokenColors\": [{\"scope\": 1}]", "\"tokenColor\": \"#a1b2c3d4\"", "\"token\": undefined,", "docker login --password-stdin", "secret = \"/etc/keys/file\"", "secret = <your-secret-here>", "Authorization: Bearer $TOKEN",
            "$env:API_KEY = $env:OTHER_KEY", "$env:API_KEY = (Get-Secret work)", "Set-PSReadLineOption -Colors @{ Command = 'Yellow' }", "$env:EDITOR = 'code --wait'", "Import-Module posh-git", "Set-Alias ll Get-ChildItem" }) Assert.True(Scanner.Look(ok).Count == 0, ok);
    }
    [Fact]
    public void WhatCantBeCheckedIsHeldBack()
    {
        var line = "PASSWORD=" + "hunter2hunter2"; byte[] Wide(bool big) => [.. new UnicodeEncoding(big, true).GetPreamble(), .. new UnicodeEncoding(big, true).GetBytes(line)];
        Assert.Equal(1, Assert.Single(Scanner.Look(Wide(false))).Line); Assert.Equal(1, Assert.Single(Scanner.Look(Wide(true))).Line); Assert.Equal(0, Assert.Single(Scanner.Look(Encoding.Unicode.GetBytes(line))).Line); Assert.Equal(0, Assert.Single(Scanner.Look([0x61, 0xFF, 0x62])).Line); Assert.Single(Scanner.Look((byte[]?)null));
        Assert.Equal("line 1 is too long to be checked", Assert.Single(Scanner.Look(new string('a', 20_000))).Words);
        PutBytes(old, Rc, [.. Encoding.UTF8.GetBytes(line), 0xFF]); Assert.False(Assert.Single(Suitcase.Candidates(old)).ByDefault);
        var slow = System.Diagnostics.Stopwatch.StartNew(); Scanner.Look("set " + new string('a', 19_900)); Scanner.Look("set " + string.Concat(Enumerable.Repeat("-a ", 6_000))); Assert.True(slow.Elapsed.TotalSeconds < 15);
    }
    [Fact]
    public void LookAlikePathsAreRefused()
    {
        foreach (var p in new[] { ".ſſh/authorized_keys", ".SSH/x", ".s\u200Bsh/x", "\uFF0Essh/x", "AppData/Roaming/Microsoft/Windows/Start Menu/Programs/\u017Ftartup/a.cmd", ".ssh/\u0301x", ".ssh\\x", ".SSH/ID_RSA", "a/\uD800" }) Assert.True(Rules.Refused(p), p);
        foreach (var p in new[] { "", "/a", "a/../b", "..", "a//b", "./a", "a/", "a\\b", "C:/x", "C:x", ".gitconfig:hidden", "a./b", "a /b", " a", "NUL", "con.txt", "x/COM1", "PROGRA~1/x", ".SSH~1/config", "a\nb", "a\0b", "a?b", "a*", "\uD800", new string('a', 1001) }) Assert.False(Rules.IsInside(p), p);
        foreach (var p in new[] { "Pictures/Wallpapers/cafe\u0301.jpg", "AppData/Local/Microsoft/Windows Terminal/settings.json", "console.txt", "a~b", "😀.md", ".config/x" }) { Assert.True(Rules.IsInside(p), p); Assert.False(Rules.Refused(p), p); }
    }
    [Fact]
    public void AFolderThatLeadsToKeysIsLeftAlone()
    {
        Put(now, ".ssh/x", "mine"); Link(now, "odd", ".ssh"); Put(old, "odd/new", "evil"); var m = Pack("odd/new");
        Assert.Equal([Change.Blocked], Changes(m)); Assert.Single(Unpacked(m, "odd/new").Problems); Assert.Null(Text(now, ".ssh/new"));
        Link(now, "gone", ".ssh/later"); Assert.Null(Rules.Open("gone", now)); Assert.Null(Rules.Open("gone/x", now));
    }
    [Fact]
    public void Patterns()
    {
        foreach (var (p, q, want) in new[] { ("a/nvim/lua/a/b.lua", "a/nvim/**/*.lua", true), ("a/nvim/init.lua", "a/nvim/**/*.lua", true), ("a/nvim/x.txt", "a/nvim/**/*.lua", false), ("a/alacritty/a.toml", "a/alacritty/*.toml", true), ("a/alacritty/x/a.toml", "a/alacritty/*.toml", false), ("Pictures/Wallpapers/A.JPG", "Pictures/Wallpapers/*.jpg", true), (Rc, Rc, true), (".BASHRC", Rc, true), (Rc + "/x", Rc, false), ("night.omp.json", "*.omp.json", true), ("x/night.omp.json", "*.omp.json", false) })
            Assert.True(Rules.Matches(p, q) == want, $"{p} {q}");
        Assert.All(Rules.Allowed.SelectMany(a => a.Paths), p => Assert.False(Rules.Refused(p), p));
        Assert.All(Rules.Allowed.SelectMany(a => a.Paths), p => Assert.True(Rules.IsInside(p.Replace("**", "a").Replace("*", "a")), p));
    }
    [Fact]
    public void ThereAndBack()
    {
        var s = Path.DirectorySeparatorChar; Put(old, Rc, $"source {old.Root}{s}x\ncd {old.Root}na"); Put(old, Git, "same"); Put(old, Vim, "new one"); Put(now, Git, "same"); Put(now, Rc, "mine");
        var m = Pack(Rc, Git, Vim); Assert.Equal(m.Files, Suitcase.Open(Bag).Files); Assert.Throws<Problem>(() => Pack());
        Assert.Equal([Change.Different, Change.Same, Change.New], Changes(m));
        var r = Unpacked(m, Rc, Git, Vim); Assert.Equal(2, r.Done); Assert.Empty(r.Problems); Assert.Equal($"source {now.Root}{s}x\ncd {old.Root}na", Text(now, Rc)); Assert.Equal("new one", Text(now, Vim));
        var copies = Assert.Single(Directory.GetDirectories(Saved)); Assert.Equal("mine", File.ReadAllText(Path.Combine(copies, "files", Rc)));
        Assert.Equal(0, Unpacked(m, Rc, Git, Vim).Done); Assert.Single(Directory.GetDirectories(Saved)); Assert.Empty(Directory.GetFiles(now.Root, "*valigia*"));
        Assert.Equal(2, Unpack.Undo(Unpack.Last(Saved)!, now, new Fake()).Done); Assert.Equal("mine", Text(now, Rc)); Assert.Null(Text(now, Vim)); Assert.Null(Unpack.Last(Saved));
    }
    [Fact]
    public void OnlyWhatWasChosenIsReplaced()
    {
        Put(old, Rc, "a"); Put(old, Vim, "b"); Put(now, Rc, "mine"); Put(now, Vim, "mine too"); var m = Pack(Rc, Vim);
        Assert.Equal(1, Unpacked(m, Vim).Done); Assert.Equal("mine", Text(now, Rc)); Assert.Equal("b", Text(now, Vim));
    }
    [Fact]
    public void UndoLeavesNewerWorkAlone()
    {
        Put(old, Rc, "a"); Put(old, Vim, "b"); Put(now, Rc, "mine"); Unpacked(Pack(Rc, Vim), Rc, Vim); Put(now, Rc, "edited later");
        var r = Unpack.Undo(Unpack.Last(Saved)!, now, new Fake()); Assert.Equal(1, r.Done); Assert.Single(r.Problems); Assert.Equal("edited later", Text(now, Rc));
    }
    [Fact]
    public void AnUntrustedSuitcase()
    {
        Put(old, Rc, "good"); Put(old, "odd.txt", "x"); var m = Pack(Rc, "odd.txt"); Assert.Equal([false, false], Suitcase.Arrivals(m, Bag, now).Select(a => a.ByDefault));
        var evil = m with { Files = [.. m.Files, .. new[] { "../evil", "/tmp/evil", "C:/evil", "..\\evil", ".ssh/authorized_keys", ".BASHRC", "AppData/Roaming/Microsoft/Windows/Start Menu/Programs/Startup/evil.cmd" }.Select(p => new Manifest.File(p, "", 1))] };
        Assert.Equal(2, Suitcase.Arrivals(evil, Bag, now).Count);
        var f = Path.Combine(Bag, "files", Rc); File.WriteAllText(f, "changed"); Assert.Equal(Change.Damaged, Suitcase.Arrivals(m, Bag, now)[0].Change); Assert.Single(Unpacked(m, Rc).Problems); Assert.Null(Text(now, Rc));
        File.Delete(f); File.CreateSymbolicLink(f, old.At(Rc)); Assert.Equal(Change.Damaged, Suitcase.Arrivals(m, Bag, now)[0].Change);
        foreach (var bad in new[] { "{\"version\":2}", "[]", "null", "oops", "{\"files\":3}" }) { File.WriteAllText(Path.Combine(Bag, Suitcase.List), bad); Assert.Throws<Problem>(() => Suitcase.Open(Bag)); }
        File.WriteAllText(Path.Combine(Bag, Suitcase.List), "{\"files\":[null,{\"path\":null}],\"programs\":null,\"home\":null,\"byHand\":[null,{}],\"settings\":[null]}"); var o = Suitcase.Open(Bag); Assert.Empty(o.Files); Assert.Empty(o.ByHand); Assert.Empty(Unpack.Settings(o));
    }
    [Fact]
    public void AMacSuitcaseGetsAKindWord()
    {
        // The shape that Valigia for the Mac writes.
        Directory.CreateDirectory(Bag); File.WriteAllText(Path.Combine(Bag, "valigia.json"), """{"version":1,"made":"2026-01-31T10:00:00Z","home":"/U""" + """sers/ann","casks":["ghostty"],"files":[]}""");
        Assert.Contains("comes from a Mac", Assert.Throws<Problem>(() => Suitcase.Open(Bag)).Message);
        Assert.Contains("not a suitcase", Assert.Throws<Problem>(() => Suitcase.Open(old.Root)).Message);
    }
    [Fact]
    public void TheMacAppDoesNotTakeThisOne() { Put(old, Rc, "x"); Pack(Rc); Assert.False(File.Exists(Path.Combine(Bag, "valigia.json"))); Assert.True(File.Exists(Path.Combine(Bag, Suitcase.List))); }
    [Fact]
    public void LinksStayLinks()
    {
        Put(old, Rc, "packed"); Put(now, "dotfiles/bashrc", "mine"); Link(now, Rc, "dotfiles/bashrc"); Unpacked(Pack(Rc), Rc);
        Assert.Equal("packed", Text(now, "dotfiles/bashrc")); Assert.NotNull(new FileInfo(now.At(Rc)).LinkTarget);
    }
    [Fact]
    public void SettingsMoveAndComeBack()
    {
        static Preference P(string n) => Preference.All.First(p => p.Name == n); Preference ext = P("HideFileExt"), align = P("TaskbarAl"), dark = P("AppsUseLightTheme"), speed = P("KeyboardSpeed");
        var s = new Fake(); s.V[ext.Id] = 1; s.Odd.Add(speed.Id); Manifest.Setting Of(Preference p, int v) => new(p.Key, p.Name, v);
        var m = Suitcase.Pack(new Manifest { Settings = [Of(ext, 0), Of(align, 0), Of(dark, 7), Of(speed, 20), new(@"Software\Microsoft\Windows\CurrentVersion\Run", "evil", 1)] }, [], old, Bag); Assert.Equal(m.Settings, Suitcase.Open(Bag).Settings);
        Assert.Equal([align.Id, ext.Id, speed.Id], Unpack.Settings(m).Select(x => x.Preference.Id)); var r = Do(m, s, ext.Id, align.Id, dark.Id, speed.Id); Assert.Equal(2, r.Done); Assert.Single(r.Problems);
        Assert.Equal((0, 0, 2), (s.V[ext.Id], s.V[align.Id], s.V.Count)); Assert.Equal(0, Do(m, s, ext.Id, align.Id).Done); Assert.Single(Directory.GetDirectories(Saved));
        Assert.Equal(2, Unpack.Undo(Unpack.Last(Saved)!, now, s).Done); Assert.Equal(1, Assert.Single(s.V).Value);
        Do(m, s, ext.Id); s.V[ext.Id] = 1; Assert.Single(Unpack.Undo(Unpack.Last(Saved)!, now, s).Problems);
        Assert.Equal(Preference.All.Count, Preference.All.Select(p => p.Id).Distinct().Count()); Assert.All(Preference.All, p => Assert.False(p.Accepts(-1) || p.Accepts(1000)));
    }
    [Fact]
    public void TheHomeFolderMovesInEverySpelling()
    {
        const string a = @"C:\Users\ann", b = @"D:\Users\bob smith"; string M(string t) => Suitcase.Move(t, a, b);
        Assert.Equal(@"D:\Users\bob smith\x", M(@"C:\Users\ann\x")); Assert.Equal(@"D:\Users\bob smith", M(@"c:\users\ANN")); Assert.Equal("\"D:\\\\Users\\\\bob smith\\\\x\"", M("\"C:\\\\Users\\\\ann\\\\x\"")); Assert.Equal("D:/" + "Users/bob smith/x", M("C:/" + "Users/ann/x")); Assert.Equal("cd /d/" + "Users/bob smith/x", M("cd /c/" + "Users/ann/x"));
        foreach (var same in new[] { @"C:\Users\anna\x", @"C:\Users\ann.old", @"C:\Users\ann-2", @"C:\Users\annè", @"D:\Users\ann" }) Assert.Equal(same, M(same));
    }
    [Fact]
    public void TheEncodingOfAFileStays()
    {
        const string ps = "Documents/WindowsPowerShell/profile.ps1"; var wide = new UnicodeEncoding(false, true); byte[] mark = [0xEF, 0xBB, 0xBF]; PutBytes(old, ps, [.. wide.GetPreamble(), .. wide.GetBytes("cd " + old.Root)]); PutBytes(old, Rc, [.. mark, .. Encoding.UTF8.GetBytes("cd " + old.Root)]);
        Unpacked(Pack(ps, Rc), ps, Rc); byte[] one = [.. wide.GetPreamble(), .. wide.GetBytes("cd " + now.Root)], two = [.. mark, .. Encoding.UTF8.GetBytes("cd " + now.Root)];
        Assert.Equal(one, File.ReadAllBytes(now.At(ps))); Assert.Equal(two, File.ReadAllBytes(now.At(Rc)));
    }
    [Fact]
    public void FoldersThatWindowsKeepsElsewhere()
    {
        const string ps = "Documents/PowerShell/profile.ps1"; var cloud = Path.Combine(root, "OneDrive", "Documents"); var h = new Home(now.Root, ("Documents", cloud)); Put(old, ps, "x"); var m = Pack(ps);
        Unpack.Run(m, Bag, h, new HashSet<string> { "file:" + ps }, new Fake(), Saved); var f = Path.Combine(cloud, "PowerShell", "profile.ps1"); Assert.True(File.Exists(f));
        Assert.Equal(ps, h.Name(f)); Assert.Equal("a/b", h.Name(Path.Combine(now.Root, "a", "b"))); Assert.Null(h.Name(Path.Combine(root, "x"))); Assert.Null(h.Name(now.Root + "by")); Assert.Equal([ps], Suitcase.Candidates(h).Select(c => c.Path));
    }
    [Fact]
    public void AFileThatChangedSinceTheListIsCheckedAgain()
    {
        Put(old, Rc, "PASSWORD=" + "hunter2hunter2"); Assert.Contains("line 1", Assert.Throws<Problem>(() => Pack(Rc)).Message); Assert.Equal(["Users"], Directory.GetFileSystemEntries(root).Select(Path.GetFileName));
        Assert.Single(Suitcase.Pack(new Manifest(), [Rc], old, Bag, new Dictionary<string, string> { [Rc] = Suitcase.Candidates(old)[0].Sha }).Files);
    }
    [Fact]
    public void AChoiceMeansTheSameFileOnBothPcs()
    {
        const string deep = "AppData/Local/nvim/lua/a/b.lua"; Put(old, deep, "x"); Put(old, "AppData/Local/nvim/notes.txt", "x"); Put(old, Rc, "x"); Put(old, Vim, "x"); Put(now, Rc, "mine"); Put(now, Vim, "x");
        var c = Suitcase.Candidates(old); Assert.Equal(["file:" + Rc, "file:" + Vim, "file:" + deep], c.Select(x => x.Id));
        var a = Suitcase.Arrivals(Pack([.. c.Select(x => x.Path)]), Bag, now); Assert.Equal(c.Select(x => x.Id), a.Select(x => x.Id)); Assert.Equal([Change.Different, Change.Same, Change.New], a.Select(x => x.Change));
    }
    [Fact]
    public void ADamagedFileIsKept()
    {
        var file = Path.Combine(root, "state.json"); File.WriteAllText(file, "oops"); var s = new Store<AppState>(root); Assert.Empty(s.State.Added); int told = 0; s.Changed += () => told++;
        s.Update(x => x with { Added = [Vim] }); s.Update(x => x with { Added = [Vim] }); Assert.Equal(1, told); Assert.Equal("oops", File.ReadAllText(file + ".damaged")); Assert.Equal([Vim], new Store<AppState>(root).State.Added);
        File.WriteAllText(file, "{\"off\":[\"a\"]}"); var t = new Store<AppState>(root).State; Assert.Equal(["a"], t.Off); Assert.Empty(t.On); Assert.Empty(t.Added);
    }
    [Fact]
    public void ChoicesAreRemembered()
    {
        Item yes = new("a", "a"), no = new("b", "b", On: false), stuck = new("c", "c", Fixed: true); var s = new AppState().Set([yes, no, stuck], false); Assert.Equal(["a"], s.Off); Assert.False(s.Takes("a", true)); Assert.False(s.Takes("b", false));
        s = s.Set([yes, no], true); Assert.Empty(s.Off); Assert.Equal(["b"], s.On); Assert.True(s.Takes("a", true)); Assert.True(s.Takes("b", false));
    }

    // From winget 1.11 on GitHub's machine, shortened.
    const string Exported = """{"$schema":"https://aka.ms/winget-packages.schema.2.0.json","Sources":[{"Packages":[{"PackageIdentifier":"Git.Git"},{"PackageIdentifier":"7zip.7zip"},{"PackageIdentifier":"Microsoft.VCRedist.2015+.x64"},{"PackageIdentifier":"Microsoft.UI.Xaml.2.8"},{"PackageIdentifier":"Microsoft.AppInstaller"},{"PackageIdentifier":"Microsoft.Edge"}],"SourceDetails":{"Name":"winget"}}],"WinGetVersion":"1.11.510"}""";
    const string Said = "\r\n   - \r\n  ██████████████████████████████  100%\r\nInstalled package is not available from any source: Mozilla Firefox (x64 en-US)\r\nInstalled package is not available from any source: Microsoft Edge\r\nInstalled package is not available from any source: Tide Tables\r\n";
    [Fact]
    public void WhatWingetSays()
    {
        Assert.Equal(["7zip.7zip", "Git.Git", "Microsoft.VCRedist.2015+.x64"], Programs.Read(Exported)); foreach (var bad in new[] { null, "", "oops", "[]", "{\"Sources\":3}", "{\"Sources\":[{\"Packages\":[{\"PackageIdentifier\":3},4]}]}" }) Assert.Empty(Programs.Read(bad));
        Assert.Equal(["Tide Tables", "Mozilla Firefox (x64 en-US)"], Programs.Unknown(Said, ["Tide Tables", "Tables", "Git", "Mozilla Firefox (x64 en-US)", "Microsoft Edge"]));
        foreach (int ok in new[] { 0, -1978335135, -1978334967 }) Assert.Null(Programs.Trouble(ok)); Assert.Contains("any more", Programs.Trouble(-1978335212)); Assert.Contains("0x80070005", Programs.Trouble(unchecked((int)0x80070005)));
    }
    [Fact]
    public void OnlyPlainNamesReachWinget()
    {
        foreach (var ok in new[] { "Git.Git", "Notepad++.Notepad++", "Microsoft.VCRedist.2015+.x64", "7zip.7zip" }) Assert.True(Programs.IsId(ok), ok);
        foreach (var bad in new[] { null, "", "Git", "-x.y", "--source.x", "a b.c", "a.b\n", "a..b", "a.b & calc", "../x.y", "a\".b" }) Assert.False(Programs.IsId(bad), bad);
        Assert.True(Programs.IsExtension("ms-python.python")); foreach (var bad in new[] { "a", "a.b&calc", "a.b%PATH%", "-a.b", "a.b\n", "a.vsix/x" }) Assert.False(Programs.IsExtension(bad), bad);
        var m = Suitcase.Pack(new Manifest { Programs = ["Git.Git", "x & calc"], Extensions = ["me.theme", "a b"], ByHand = [new("Tide Tables")] }, [], old, Bag); var o = Suitcase.Open(Bag); Assert.Equal(["Git.Git"], o.Programs); Assert.Equal(["me.theme"], o.Extensions); Assert.Equal(m.ByHand, o.ByHand);
        Assert.Equal(["Git.Git"], Programs.Read(File.ReadAllText(Path.Combine(Bag, Suitcase.WingetList)))); Assert.Contains("--exact", Programs.Install("Git.Git"));
        Assert.Equal(["a.b", "c.d"], Programs.Extensions("""[{"identifier":{"id":"c.d"}},{"identifier":{"id":"a.b"}},{"identifier":{"id":"x y"}},{},3]""")); Assert.Empty(Programs.Extensions("oops")); Assert.Empty(Programs.Extensions(null));
    }
    [Fact]
    public void TheListsForPacking()
    {
        var m = new Manifest { Programs = ["Git.Git"], ByHand = [new("Tide Tables")], Settings = [new(Preference.All[0].Key, Preference.All[0].Name, 0)] }; Candidate[] f = [new(Rc, Group.Shell, 3, []), new("Documents/PowerShell/profile.ps1", Group.Shell, 3, [new(4, "a password or key"), new(5, "an API key")]), new(Rules.Ssh, Group.Ssh, 3, [])];
        var s = Lists.Packing(m, f); Assert.Equal([Lists.Programs, "Shell", "SSH addresses", Lists.Windows, Lists.ByHand], s.Select(x => x.Title)); Assert.Equal("Dark", s[3].Items[0].Detail);
        Assert.Equal("Line 4 looks like it holds a password or key, and 1 more", s[1].Items[1].Warning); Assert.False(s[1].Items[1].On); Assert.Equal(@"Documents\PowerShell", s[1].Items[1].Detail); Assert.Null(s[1].Items[0].Detail); Assert.Equal([Rc], s[1].Easy.Select(i => i.Title)); Assert.False(s[2].Items[0].On);
        var without = Lists.Packing(new Manifest { Winget = false }, f); Assert.Equal(Lists.NoWinget, without[0].Note); Assert.Empty(without[0].Items); Assert.Equal("Shell", without[1].Title);
    }
    [Fact]
    public void TheListsForUnpacking()
    {
        var theme = Preference.All[0]; var ext = Preference.All.First(p => p.Name == "HideFileExt"); var fake = new Fake(); fake.V[theme.Id] = 0;
        var m = new Manifest { Programs = ["Git.Git", "7zip.7zip"], ByHand = [new("Tide Tables", "Microsoft Store", "Example.Tide_abcdefghjkmnp"), new("Evil", "Microsoft Store", "x&calc"), new("Here")], Settings = [new(theme.Key, theme.Name, 0), new(ext.Key, ext.Name, 0)] };
        Arrival[] a = [new(Rc, Group.Shell, Change.Different), new(Vim, Group.Tools, Change.Same), new("x.txt", Group.Yours, Change.New), new(Git, Group.Git, Change.Damaged), new(".gitignore", Group.Git, Change.New)];
        var (s, on) = Lists.Unpacking(m, a, new Manifest { Programs = ["git.git"], ByHand = [new("here")] }, fake); Assert.Equal(new[] { "program:7zip.7zip", "file:.gitignore", ext.Id }.Order(), on.Order());
        Item At(string id) => s.SelectMany(x => x.Items).Single(i => i.Id == id); Assert.True(At("program:Git.Git").Fixed); Assert.Equal("Replaces yours", At("file:" + Rc).State); Assert.True(At("file:" + Vim).Fixed); Assert.False(At("file:x.txt").Fixed); Assert.NotNull(At("file:" + Git).Warning);
        Assert.Equal(("Dark", "Same"), (At(theme.Id).Detail, At(theme.Id).State)); Assert.Equal("Default → Shown", At(ext.Id).Detail); Assert.Equal("Example.Tide_abcdefghjkmnp", At("app:Tide Tables").Store); Assert.Null(At("app:Evil").Store); Assert.Equal("Installed", At("app:Here").State);
    }
    [Fact]
    public void AYesToASecretIsForThatContentOnly()
    {
        var one = "PASSWORD=" + "hunter2hunter2"; Item Now() => Lists.Packing(new Manifest(), Suitcase.Candidates(old)).SelectMany(s => s.Items).Single(i => i.Id == "file:" + Rc);
        Put(old, Rc, one); var s = new AppState().Set([Now()], true); Assert.True(s.Takes(Now())); Assert.True(s.Takes(Suitcase.Candidates(old)[0])); Assert.Empty(s.On); Assert.False(new AppState().Takes(Now()));
        var seen = Suitcase.Candidates(old)[0].Sha; Put(old, Rc, one + "\nTOKEN=" + "another-secret-1"); Assert.False(s.Takes(Now())); Assert.False(s.Takes(Suitcase.Candidates(old)[0]));
        Assert.Contains("has changed", Assert.Throws<Problem>(() => Suitcase.Pack(new Manifest(), [Rc], old, Bag, new Dictionary<string, string> { [Rc] = seen })).Message);
        Put(old, Rc, one); Assert.True(s.Takes(Now())); Assert.False(s.Set([Now()], false).Takes(Now()));
        var store = new Store<AppState>(Path.Combine(root, "data")); store.Update(_ => s); var saved = File.ReadAllText(Path.Combine(root, "data", "state.json")); Assert.DoesNotContain("hunter2", saved); Assert.DoesNotContain(seen, saved); Assert.True(new Store<AppState>(Path.Combine(root, "data")).State.Takes(Now()));
    }
    [Fact]
    public void AYesToSshIsNotAYesToASecretInIt()
    {
        Item Now() => Lists.Packing(new Manifest(), Suitcase.Candidates(old)).SelectMany(x => x.Items).Single(i => i.Id == "file:" + Rules.Ssh);
        Put(old, Rules.Ssh, "Host box"); var s = new AppState().Set([Now()], true); Assert.True(s.Takes(Now())); Put(old, Rules.Ssh, "Host box\n# PASSWORD=" + "hunter2hunter2"); Assert.False(s.Takes(Now()));
        s = s.Set([Now()], true); Assert.True(s.Takes(Now())); Assert.Equal(["file:" + Rules.Ssh], s.On); Assert.Single(s.Despite);
    }
    [Fact]
    public void WhatCanRunCommandsWaitsForATickOfItsOwn()
    {
        foreach (var p in new[] { Rc, Git, Rules.Ssh, "Documents/PowerShell/profile.ps1", ".claude/settings.json", ".claude/CLAUDE.md", ".wezterm.lua", "AppData/Local/nvim/lua/a.lua", "AppData/Roaming/Code/User/settings.json", ".config/starship.toml", "AppData/Roaming/bat/config", "anything.txt" }) Assert.True(Rules.CanRun(p), p);
        foreach (var p in new[] { ".gitignore", ".EDITORCONFIG", "AppData/Roaming/Lanterna/state.json", "Pictures/Wallpapers/a.jpg", "AppData/Roaming/Code/User/snippets/a.json" }) Assert.False(Rules.CanRun(p), p);
        Put(old, Git, "x"); Put(old, ".gitignore", "x"); var a = Suitcase.Arrivals(Pack(Git, ".gitignore"), Bag, now); Assert.Equal([false, true], a.Select(x => x.ByDefault));
        var (s, on) = Lists.Unpacking(Suitcase.Open(Bag), a, new Manifest(), new Fake()); var git = Assert.Single(s); Assert.Equal(Lists.CanRun, git.Note); Assert.Equal(["file:.gitignore"], on); Assert.Equal([".gitignore"], git.Easy.Select(i => i.Title));
    }
    [Fact]
    public void TheMarkOfTheWebTravelsAlong()
    {
        const string stream = ":Zone.Identifier"; Put(old, Git, "new"); Put(old, ".gitignore", "x"); Put(now, Git, "mine"); var m = Pack(Git, ".gitignore") with { Programs = ["Git.Git"] }; Assert.Null(Suitcase.Mark(Bag, m));
        File.WriteAllText(Path.Combine(Bag, "files", Git) + stream, "[ZoneTransfer]\r\nZoneId=3\r\nHostUrl=https://example.com/x\r\n"); Assert.Equal(3, Suitcase.Mark(Bag, m));
        Unpacked(m, Git, ".gitignore"); Assert.Equal(3, Disk.Mark(now.At(Git))); Assert.DoesNotContain("example.com", File.ReadAllText(now.At(Git) + stream)); Assert.Null(Disk.Mark(now.At(".gitignore")));
        Unpack.Undo(Unpack.Last(Saved)!, now, new Fake()); Assert.Equal("mine", Text(now, Git)); Assert.Null(Disk.Mark(now.At(Git)));
        Assert.Contains("program:Git.Git", Lists.Unpacking(m, [], new Manifest(), new Fake()).Ticked); Assert.Empty(Lists.Unpacking(m, [], new Manifest(), new Fake(), true).Ticked);
        File.WriteAllText(Path.Combine(Bag, "files", Git) + stream, "ZoneId=1"); Assert.Null(Suitcase.Mark(Bag, m));
    }
    [Fact]
    public void EveryLineOfADifferenceIsShown()
    {
        static string Of(string? a, string b) => string.Join("|", Diff.Of(a == null ? null : Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b))!.Select(l => (l.Kind switch { Diff.Kind.New => "+", Diff.Kind.Gone => "-", _ => " " }) + l.Text));
        Assert.Equal("+a|+b", Of(null, "a\r\nb\r\n")); Assert.Equal(" a|-b|+x| c", Of("a\nb\nc", "a\nx\nc")); Assert.Equal(" a| b", Of("a\nb", "a\nb")); Assert.Equal("-a", Of("a", "")); Assert.Equal(" a|+n| b|-c| d|+e", Of("a\nb\nc\nd", "a\nn\nb\nd\ne"));
        Assert.Equal("+x[U+202E]y[U+001B]é", Of(null, "x\u202Ey\u001Bé")); Assert.Null(Diff.Of(null, [0xFF, 0x61])); Assert.Null(Diff.Of(null, [0x61, 0])); Assert.Equal(2, Diff.Of([0xFF, 0x61], [0x61])!.Count);
        var big = string.Join("\n", Enumerable.Range(0, 4000)); var d = Diff.Of(Encoding.UTF8.GetBytes(big), Encoding.UTF8.GetBytes(string.Join("\n", Enumerable.Range(5000, 4000))))!; Assert.Equal(8000, d.Count);
    }
    [Fact]
    public void SizesInWords() { Assert.Equal("104 bytes", Lists.Size(104)); Assert.Equal("1.5 KB", Lists.Size(1536)); Assert.Equal("2 MB", Lists.Size(2 << 20)); }
    [Fact]
    public void NothingToUndoOnANewPc() => Assert.Null(Unpack.Last(Saved));
    [Fact]
    public void ACrashBeforeTheFirstNoteIsSkipped() { Put(old, Rc, "a"); Unpacked(Pack(Rc), Rc); var good = Unpack.Last(Saved); Directory.CreateDirectory(Path.Combine(Saved, "99991231-000000-000")); Assert.Equal(good, Unpack.Last(Saved)); }
}
