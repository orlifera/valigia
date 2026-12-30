import CryptoKit
import Foundation

enum Value: Codable, Equatable {
    case flag(Bool), number(Double), text(String)
    init(from d: Decoder) throws {
        let c = try d.singleValueContainer()
        if let b = try? c.decode(Bool.self) { self = .flag(b) } else if let n = try? c.decode(Double.self) { self = .number(n) } else { self = .text(try c.decode(String.self)) }
    }
    func encode(to e: Encoder) throws { var c = e.singleValueContainer(); switch self { case .flag(let b): try c.encode(b); case .number(let n): try c.encode(n); case .text(let t): try c.encode(t) } }
}
/// A setting of macOS that may travel. Only these are read or written.
struct Preference: Identifiable, Equatable {
    enum Kind { case flag, number, text }
    var domain, key, title: String, kind: Kind
    var id: String { "pref:\(domain):\(key)" }
    static let global = "NSGlobalDomain"
    private static func p(_ d: String, _ k: String, _ t: String, _ kind: Kind = .flag) -> Preference { Preference(domain: d, key: k, title: t, kind: kind) }
    static let all: [Preference] = [
        p("com.apple.dock", "autohide", "Hide the Dock"), p("com.apple.dock", "tilesize", "Dock size", .number), p("com.apple.dock", "orientation", "Dock position", .text), p("com.apple.dock", "magnification", "Dock magnification"), p("com.apple.dock", "largesize", "Magnified size", .number),
        p("com.apple.dock", "show-recents", "Recent apps in the Dock"), p("com.apple.dock", "mineffect", "Minimise effect", .text), p("com.apple.dock", "minimize-to-application", "Minimise into the app’s icon"), p("com.apple.dock", "mru-spaces", "Reorder Spaces by use"),
        p("com.apple.finder", "ShowPathbar", "Finder path bar"), p("com.apple.finder", "ShowStatusBar", "Finder status bar"), p("com.apple.finder", "AppleShowAllFiles", "Hidden files in Finder"), p("com.apple.finder", "_FXSortFoldersFirst", "Folders first"), p("com.apple.finder", "FXPreferredViewStyle", "Finder view", .text), p("com.apple.finder", "FXDefaultSearchScope", "Finder search scope", .text),
        p(global, "AppleShowAllExtensions", "File extensions"), p(global, "KeyRepeat", "Key repeat speed", .number), p(global, "InitialKeyRepeat", "Delay until repeat", .number), p(global, "ApplePressAndHoldEnabled", "Accents when a key is held"), p(global, "com.apple.swipescrolldirection", "Natural scrolling"),
        p(global, "NSAutomaticSpellingCorrectionEnabled", "Correct spelling"), p(global, "NSAutomaticCapitalizationEnabled", "Capitalise words"), p(global, "NSAutomaticQuoteSubstitutionEnabled", "Smart quotes"), p(global, "NSAutomaticDashSubstitutionEnabled", "Smart dashes"), p(global, "NSAutomaticPeriodSubstitutionEnabled", "Full stop with double space"),
        p("com.apple.screencapture", "location", "Where screenshots go", .text), p("com.apple.screencapture", "type", "Screenshot format", .text), p("com.apple.screencapture", "disable-shadow", "No shadow in screenshots"), p("com.apple.screencapture", "show-thumbnail", "Screenshot thumbnail"),
        p("com.apple.WindowManager", "EnableStandardClickToShowDesktop", "Click wallpaper to show desktop")]
    func accepts(_ v: Value) -> Bool { switch (kind, v) { case (.flag, .flag), (.number, .number): true; case (.text, .text(let t)): t.count < 1000; default: false } }
}
/// Where macOS settings live. Tests and development copies use a stand-in.
protocol Settings { func get(_ p: Preference) -> Value?; func set(_ p: Preference, _ v: Value?) }

/// The list inside a suitcase: `valigia.json`.
struct Manifest: Codable, Equatable {
    struct File: Codable, Equatable { var path, sha: String, size: Int, runs: Bool }
    struct Setting: Codable, Equatable { var domain, key: String, value: Value }
    struct App: Codable, Hashable { var name: String; var store: Int? }
    var version = 1
    var made = Date.now
    /// The home folder it came from, so that paths inside files can be moved to the new one.
    var home = ""
    var taps: [String] = [], formulae: [String] = [], casks: [String] = [], extensions: [String] = []
    /// Apps that Homebrew did not install.
    var byHand: [App] = []
    var files: [File] = [], settings: [Setting] = []

    /// Names go into a file that Homebrew runs as code, so anything but a plain name is dropped.
    static func isName(_ s: String) -> Bool { s.count < 200 && s.range(of: #"^[A-Za-z0-9][A-Za-z0-9@+._-]*(/[A-Za-z0-9][A-Za-z0-9@+._-]*){0,2}$"#, options: .regularExpression) != nil && !s.contains("..") }
    /// From a collection that somebody else keeps, and not from Homebrew itself.
    static func isForeign(_ s: String) -> Bool { s.contains("/") && !["homebrew/core/", "homebrew/cask/"].contains { s.hasPrefix($0) } }
    var brewfile: String {
        let needed = taps.filter { t in (formulae + casks).contains { $0.hasPrefix(t + "/") } }
        return [("tap", needed), ("brew", formulae), ("cask", casks), ("vscode", extensions)].flatMap { k, n in n.filter(Self.isName).map { "\(k) \"\($0)\"" } }.joined(separator: "\n") + "\n"
    }
}

enum Suitcase {
    enum Problem: LocalizedError {
        case notOne, newer, exists, taken(String), changed(String, String)
        var errorDescription: String? { switch self { case .notOne: "This folder is not a suitcase: it has no valigia.json that can be read."; case .newer: "This suitcase was packed by a newer Valigia."; case .exists: "There is already something with that name. Choose another."; case .taken(let p): "\(p) could not be read."; case .changed(let p, let w): "Nothing was packed. ~/\(p) has changed: \(w)." } }
    }
    static let limit = 60_000_000
    static func sha(_ d: Data) -> String { SHA256.hash(data: d).map { String(format: "%02x", $0) }.joined() }

    struct Candidate: Identifiable, Equatable {
        var path: String, group: Rules.Group, size: Int, findings: [Scanner.Finding], sha: String
        var id: String { "file:" + path }
        var byDefault: Bool { findings.isEmpty }
        /// What a yes to a file with a suspicious line belongs to: this content and no other.
        var risk: String? { findings.isEmpty ? nil : sha }
    }
    private static func check(_ g: Rules.Group, _ d: Data?) -> [Scanner.Finding] { [.wallpapers, .fonts].contains(g) ? [] : Scanner.look(d) }
    /// The files on this Mac that may travel. A link is followed, and what it leads to has to be allowed as well.
    static func candidates(home: URL, added: [String] = []) -> [Candidate] {
        var out: [Candidate] = [], seen: Set<String> = []
        func offer(_ path: String, _ g: Rules.Group) {
            let u = home.appendingPathComponent(path), real = u.resolvingSymlinksInPath()
            guard Rules.isInside(path), !Rules.refused(path), !Rules.isSealed(real), seen.insert(path).inserted, let a = try? FileManager.default.attributesOfItem(atPath: real.path), a[.type] as? FileAttributeType == .typeRegular, let size = a[.size] as? Int, size <= limit else { return }
            let d = [.wallpapers, .fonts].contains(g) ? nil : try? Data(contentsOf: real)
            out.append(Candidate(path: path, group: g, size: size, findings: check(g, d), sha: d.map(sha) ?? ""))
        }
        for (g, patterns) in Rules.allowed { for p in patterns { for f in expand(p, home) { offer(f, g) } } }
        for p in added { offer(p, .yours) }
        return out
    }
    private static func expand(_ pattern: String, _ home: URL) -> [String] {
        guard let star = pattern.firstIndex(of: "*") else { return [pattern] }
        let base = pattern[..<star].split(separator: "/").joined(separator: "/"), root = home.appendingPathComponent(base)
        let names = pattern.contains("**") ? (FileManager.default.enumerator(atPath: root.path)?.prefix(3000).compactMap { $0 as? String } ?? []) : ((try? FileManager.default.contentsOfDirectory(atPath: root.path)) ?? [])
        return names.map { base + "/" + $0 }.filter { Rules.matches($0, pattern) }.sorted()
    }

    /// Writes a new folder. Never writes into one that is there already. `despite` has the files someone ticked although a line looked like a key, with the checksum of what they saw.
    static func pack(_ m: Manifest, files: [String], despite: [String: String] = [:], home: URL, to folder: URL) throws -> Manifest {
        let fm = FileManager.default; guard !fm.fileExists(atPath: folder.path) else { throw Problem.exists }
        let part = folder.deletingLastPathComponent().appendingPathComponent("." + folder.lastPathComponent + ".part-" + UUID().uuidString.prefix(6)); defer { try? fm.removeItem(at: part) }
        try fm.createDirectory(at: part, withIntermediateDirectories: true)
        var m = m; m.home = home.path; m.files = []
        for p in files where Rules.isInside(p) && !Rules.refused(p) {
            let from = home.appendingPathComponent(p).resolvingSymlinksInPath(), to = part.appendingPathComponent("files/" + p)
            guard !Rules.isSealed(from), let d = try? Data(contentsOf: from) else { throw Problem.taken(p) }
            // The file may have changed since the list was made.
            if despite[p] != sha(d), let bad = check(Rules.group(of: p) ?? .yours, d).first { throw Problem.changed(p, bad.words) }
            try fm.createDirectory(at: to.deletingLastPathComponent(), withIntermediateDirectories: true); try d.write(to: to)
            m.files.append(.init(path: p, sha: sha(d), size: d.count, runs: fm.isExecutableFile(atPath: from.path)))
        }
        let e = JSONEncoder(); e.outputFormatting = [.prettyPrinted, .sortedKeys, .withoutEscapingSlashes]; e.dateEncodingStrategy = .iso8601
        try e.encode(m).write(to: part.appendingPathComponent("valigia.json")); try Data(m.brewfile.utf8).write(to: part.appendingPathComponent("Brewfile"))
        try fm.setAttributes([.posixPermissions: 0o700], ofItemAtPath: part.path); try fm.moveItem(at: part, to: folder); return m
    }
    static func open(_ folder: URL) throws -> Manifest {
        let d = JSONDecoder(); d.dateDecodingStrategy = .iso8601
        guard let raw = try? Data(contentsOf: folder.appendingPathComponent("valigia.json")) else { throw Problem.notOne }
        if let v = (try? JSONSerialization.jsonObject(with: raw) as? [String: Any])?["version"] as? Int, v > 1 { throw Problem.newer }
        guard var m = try? d.decode(Manifest.self, from: raw) else { throw Problem.notOne }
        for k in [\Manifest.taps, \.formulae, \.casks, \.extensions] { m[keyPath: k] = m[keyPath: k].filter(Manifest.isName) }
        return m
    }

    enum Change: Equatable { case new, same, different, damaged }
    struct Arrival: Identifiable, Equatable {
        var path: String, group: Rules.Group, change: Change
        var id: String { "file:" + path }
        var usable: Bool { change == .new || change == .different }
        /// A suitcase can come from someone else, so what can run commands is only put in place if you say so, file by file. That goes for files outside Valigia's own list too.
        var canRun: Bool { Rules.canRun(path) }
        var byDefault: Bool { usable && !canRun }
    }
    static func arrivals(_ m: Manifest, from folder: URL, home: URL) -> [Arrival] {
        var seen: Set<String> = []
        return m.files.filter { Rules.isInside($0.path) && !Rules.refused($0.path) && seen.insert($0.path).inserted }.map { f in
            let g = Rules.group(of: f.path) ?? .yours; guard let d = content(f, m, folder, home) else { return Arrival(path: f.path, group: g, change: .damaged) }
            guard let old = try? Data(contentsOf: home.appendingPathComponent(f.path)) else { return Arrival(path: f.path, group: g, change: .new) }
            return Arrival(path: f.path, group: g, change: old == d ? .same : .different)
        }
    }
    /// The file as it will be on this Mac. nil if it is not what was packed.
    static func content(_ f: Manifest.File, _ m: Manifest, _ folder: URL, _ home: URL) -> Data? {
        let base = folder.appendingPathComponent("files").resolvingSymlinksInPath(), u = base.appendingPathComponent(f.path)
        guard u.resolvingSymlinksInPath().path == u.path, let d = try? Data(contentsOf: u), sha(d) == f.sha else { return nil }
        guard m.home.count > 1, m.home != home.path, let t = String(data: d, encoding: .utf8) else { return d }
        return Data(move(t, from: m.home, to: home.path).utf8)
    }
    /// "/Users/ann/x" becomes "/Users/bob/x", but "/Users/anna" stays.
    static func move(_ t: String, from old: String, to new: String) -> String {
        t.replacingOccurrences(of: NSRegularExpression.escapedPattern(for: old) + #"(?![A-Za-z0-9._-])"#, with: NSRegularExpression.escapedTemplate(for: new), options: .regularExpression)
    }
}
