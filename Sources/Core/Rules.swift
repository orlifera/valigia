import Foundation

/// Which files may travel. Only files named here are offered, one by one: never a whole folder, because tools keep
/// their logins next to their settings.
enum Rules {
    enum Group: String, Codable, CaseIterable { case shell = "Shell", git = "Git", terminal = "Terminal", tools = "Command line tools", editor = "Editors", agents = "Claude Code", looks = "Bars, light and themes", wallpapers = "Wallpapers", fonts = "Fonts", yours = "Added by you" }
    /// "*" stands for any name inside one folder, "**" for any folders in between.
    static let allowed: [(group: Group, paths: [String])] = [
        (.shell, [".zshrc", ".zprofile", ".zshenv", ".zlogin", ".bashrc", ".bash_profile", ".profile", ".inputrc", ".hushlogin", ".aliases", ".p10k.zsh", ".config/starship.toml", ".config/fish/config.fish", ".config/fish/functions/*.fish", ".config/fish/conf.d/*.fish"]),
        (.git, [".gitconfig", ".gitignore_global", ".config/git/config", ".config/git/ignore", ".config/git/attributes"]),
        (.terminal, [".config/ghostty/*", ".config/ghostty/themes/*", ".config/kitty/*.conf", ".config/alacritty/*.toml", ".config/wezterm/*.lua", ".wezterm.lua", ".warp/themes/*.yaml", ".tmux.conf", ".config/tmux/*.conf"]),
        (.tools, [".config/bat/config", ".config/bat/themes/*.tmTheme", ".config/btop/btop.conf", ".config/btop/themes/*.theme", ".config/lsd/*.yaml", ".config/eza/*.yml", ".config/atuin/config.toml", ".config/lazygit/config.yml", ".config/ripgrep/config", ".config/fd/ignore", ".config/theme/*", ".config/tavolozza/*", ".vimrc", ".config/nvim/**/*.lua", ".config/nvim/init.vim", ".config/helix/*.toml", ".aerospace.toml", ".config/aerospace/*.toml", ".config/sketchybar/**/*.sh", ".config/sketchybar/sketchybarrc"]),
        (.editor, ["Library/Application Support/Code/User/settings.json", "Library/Application Support/Code/User/keybindings.json", "Library/Application Support/Code/User/snippets/*", "Library/Application Support/Cursor/User/settings.json", "Library/Application Support/Cursor/User/keybindings.json", "Library/Application Support/Cursor/User/snippets/*", ".config/zed/settings.json", ".config/zed/keymap.json"]),
        (.agents, [".claude/CLAUDE.md", ".claude/settings.json", ".claude/commands/*.md", ".claude/agents/*.md"]),
        // Not Timbro: its file says which folders were stamped, and those are not on the other Mac.
        (.looks, ["Cornice", "Tavolozza", "Lanterna", "Oblo", "Persiana", "Vetrata", "Portineria"].map { "Library/Application Support/\($0)/state.json" }),
        (.wallpapers, ["jpg", "jpeg", "png", "heic", "webp", "tiff"].map { "Pictures/Wallpapers/*.\($0)" }),
        (.fonts, ["ttf", "otf", "ttc"].map { "Library/Fonts/*.\($0)" })]

    /// Files on the list that are only data. Any other can run commands, or tell a program to: a shell profile, a Git alias, an
    /// editor's terminal, instructions for Claude Code. Those wait for a tick of their own when they arrive.
    private static let harmless = [".hushlogin", ".gitignore_global", ".config/git/ignore", ".config/git/attributes", ".config/fd/ignore", ".config/lsd/*.yaml", ".config/eza/*.yml", ".config/bat/themes/*.tmTheme", ".config/btop/themes/*.theme", "Library/Application Support/Code/User/snippets/*", "Library/Application Support/Cursor/User/snippets/*"]
    static func canRun(_ path: String) -> Bool { switch group(of: path) { case .looks, .wallpapers, .fonts: false; default: !harmless.contains { matches(path, $0) } } }

    static func group(of path: String) -> Group? { allowed.first { $0.paths.contains { matches(path, $0) } }?.group }
    static func matches(_ path: String, _ pattern: String) -> Bool { fits(ArraySlice(path.split(separator: "/", omittingEmptySubsequences: false)), ArraySlice(pattern.split(separator: "/"))) }
    private static func fits(_ p: ArraySlice<Substring>, _ q: ArraySlice<Substring>) -> Bool {
        guard let want = q.first else { return p.isEmpty }
        if want == "**" { return (0...min(p.count, 6)).contains { fits(p.dropFirst($0), q.dropFirst()) } }
        guard let have = p.first else { return false }
        if want.hasPrefix("*") { return have != ".DS_Store" && have.count >= want.count && have.lowercased().hasSuffix(want.dropFirst().lowercased()) && fits(p.dropFirst(), q.dropFirst()) }
        return have == want && fits(p.dropFirst(), q.dropFirst())
    }

    private static let sealed: Set<String> = [".ssh", ".gnupg", ".aws", ".azure", ".kube", ".docker", ".netrc", ".npmrc", ".pypirc", ".git-credentials", "hosts.yml", "mcp.json", "keychains", "cookies", "launchagents", "launchdaemons", "login data", "id_rsa", "id_ed25519", "supabase.json", ".claude.json"]
    /// Files that hold keys or logins, or that run by themselves. They never travel, not even when added by hand, in either direction.
    static func refused(_ path: String) -> Bool {
        let parts = plain(path).utf8.split(separator: 0x2F).compactMap(String.init); guard let last = parts.last else { return true }
        return parts.contains(where: sealed.contains) || last.contains("history") || last.contains("credential") || last.contains("session") || last == ".env" || last.hasPrefix(".env.") || ["env", "pem", "key", "p12", "pfx", "keychain", "keychain-db", "kdbx"].contains((last as NSString).pathExtension)
    }
    /// The disk takes ".ſsh" for ".ssh", so names are compared without case, look-alike forms and invisible characters.
    private static func plain(_ s: String) -> String {
        var t = s.precomposedStringWithCompatibilityMapping.folding(options: [.caseInsensitive, .widthInsensitive], locale: nil); t.unicodeScalars.removeAll { $0.properties.isDefaultIgnorableCodePoint }
        return t.precomposedStringWithCompatibilityMapping.lowercased()
    }
    /// Asks the disk for the real name of the closest folder that exists, and checks that too.
    static func isSealed(_ u: URL) -> Bool {
        var up = u, rest: [String] = []
        while up.path != "/", !FileManager.default.fileExists(atPath: up.path) {
            if (try? FileManager.default.destinationOfSymbolicLink(atPath: up.path)) != nil { return true } // a link to nowhere: no telling what it would create
            rest.insert(up.lastPathComponent, at: 0); up.deleteLastPathComponent()
        }
        guard let c = realpath(up.path, nil) else { return true }; defer { free(c) }; let real = String(cString: c)
        return refused(u.path) || refused(([real] + rest).joined(separator: "/"))
    }
    /// A path from a suitcase is only used if it stays inside the home folder.
    static func isInside(_ path: String) -> Bool { !path.isEmpty && !path.hasPrefix("/") && !path.unicodeScalars.contains { $0.properties.generalCategory == .control }
        // A mark that joins the slash before it hides that slash from Swift, but not from the disk.
        && path.utf8.count { $0 == 0x2F } == path.count { $0 == "/" } && !path.split(separator: "/", omittingEmptySubsequences: false).contains { $0.isEmpty || $0 == "." || $0 == ".." } }
}

/// Looks for keys and passwords in a file that is allowed to travel.
enum Scanner {
    /// Line 0 stands for the whole file.
    struct Finding: Equatable { var line: Int, what: String; var words: String { line == 0 ? what : "line \(line) " + (what.hasPrefix("is ") ? what : "looks like it holds " + what) } }
    private static let names = "(?:token|secret|passw(?:or)?d|passphrase|api[_-]?key|access[_-]?key|auth[_-]?key|private[_-]?key|credentials?)"
    /// Eight characters or more that are not a whole true/false/null, a variable, a command, a path, a colour, a placeholder or the start of a list.
    private static let value = #"(?:'(?=\$)|["']?(?!\$[A-Za-z_({]))(?!(?:true|false|null|none|undefined)(?![^\s"',;}\])])|~/|\.{0,2}/[A-Za-z.][\w.-]*(?:/|["'\s]|$)|#[0-9a-fA-F]{3,8}(?![^\s"',;}\])])|<[^>]*>|[\[{(]+(?:["'\s]|$)|\()[^\s"']{8,}"#
    private static let known: [(String, String)] = [
        (#"-----BEGIN [A-Z ]*PRIVATE KEY"#, "a private key"), (#"\b(sk|rk|pk)[-_](live|test|proj|ant|or)[-_][A-Za-z0-9_-]{8,}"#, "an API key"), (#"\bsk-[A-Za-z0-9_-]{20,}"#, "an API key"),
        (#"\b(gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|glpat-[A-Za-z0-9_-]{16,}|npm_[A-Za-z0-9]{20,}|sbp_[a-f0-9]{20,}|xox[abprs]-[A-Za-z0-9-]{10,}|ph[xc]_[A-Za-z0-9]{20,}|whsec_[A-Za-z0-9]{16,}|nfp_[A-Za-z0-9]{20,}|sntrys_[A-Za-z0-9_=+/-]{20,})"#, "an access token"),
        (#"\b(AKIA|ASIA)[A-Z0-9]{16}\b"#, "an AWS key"), (#"\bAIza[A-Za-z0-9_-]{30,}"#, "a Google key"), (#"\beyJ[A-Za-z0-9_-]{8,}\.eyJ[A-Za-z0-9_-]{8,}\."#, "a signed token"),
        (#"://[^/\s:@"']+:[^/\s@"'$]{3,}@"#, "a password in an address"),
("(?i)" + names + #"[A-Za-z0-9_]*["']?\s*[:=]\s*"# + value, "a password or key"),
        // fish and tmux: set -gx NAME value, set-environment -g NAME value
        (#"(?i)\bset(?:env|-environment)?\s+(?:-\S+\s+)*\w*"# + names + #"\w*\s+"# + value, "a password or key"),
        ("(?i)--?" + names + #"[\s=]+"# + value, "a password or key"),
        (#"(?i)authorization["']?\s*[:=]\s*["']?(?:bearer|basic|token)\s+"# + value, "a login")]
    private static let rules = known.map { (try! NSRegularExpression(pattern: $0.0), $0.1) }
    static func text(_ data: Data) -> String? {
        let wide = data.starts(with: [0xFF, 0xFE]) || data.starts(with: [0xFE, 0xFF])
        return String(data: data, encoding: wide ? .utf16 : .utf8).flatMap { $0.contains("\0") ? nil : $0 }
    }
    /// A file that can't be read as text can't be checked, so it is held back.
    static func look(_ data: Data?) -> [Finding] {
        guard let data else { return [Finding(line: 0, what: "it could not be read")] }
        guard let t = text(data) else { return [Finding(line: 0, what: "it is not plain text, so it can't be checked")] }
        return look(t)
    }
    static func look(_ text: String) -> [Finding] {
        text.components(separatedBy: .newlines).enumerated().compactMap { i, l in
            guard l.utf16.count < 20_000 else { return Finding(line: i + 1, what: "is too long to be checked") }
            return rules.first { $0.0.firstMatch(in: l, range: NSRange(l.startIndex..., in: l)) != nil }.map { Finding(line: i + 1, what: $0.1) }
        }
    }
}
