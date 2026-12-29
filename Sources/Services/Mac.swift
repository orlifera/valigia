import AppKit

/// The real settings of macOS.
struct MacSettings: Settings {
    private func domain(_ p: Preference) -> CFString { p.domain == Preference.global ? kCFPreferencesAnyApplication : p.domain as CFString }
    func get(_ p: Preference) -> Value? {
        CFPreferencesSynchronize(domain(p), kCFPreferencesCurrentUser, kCFPreferencesAnyHost)
        guard let v = CFPreferencesCopyValue(p.key as CFString, domain(p), kCFPreferencesCurrentUser, kCFPreferencesAnyHost) else { return nil }
        switch p.kind { case .flag: return (v as? NSNumber).map { .flag($0.boolValue) } ?? (v as? NSString).map { .flag($0.boolValue) }; case .number: return (v as? NSNumber).map { .number($0.doubleValue) }; case .text: return (v as? String).map { .text($0) } }
    }
    func set(_ p: Preference, _ v: Value?) {
        let raw: CFPropertyList? = switch v { case .flag(let b): b as CFBoolean; case .number(let n): (n == n.rounded() ? NSNumber(value: Int(n)) : NSNumber(value: n)); case .text(let t): t as CFString; case nil: nil }
        CFPreferencesSetValue(p.key as CFString, raw, domain(p), kCFPreferencesCurrentUser, kCFPreferencesAnyHost); CFPreferencesSynchronize(domain(p), kCFPreferencesCurrentUser, kCFPreferencesAnyHost)
    }
}
/// A stand-in for development copies.
struct FileSettings: Settings {
    private var file: URL { dataFolder.appendingPathComponent("settings.json") }
    private var all: [String: Value] { (try? Data(contentsOf: file)).flatMap { try? JSONDecoder().decode([String: Value].self, from: $0) } ?? [:] }
    func get(_ p: Preference) -> Value? { all[p.id] }
    func set(_ p: Preference, _ v: Value?) { var a = all; a[p.id] = v; try? FileManager.default.createDirectory(at: dataFolder, withIntermediateDirectories: true); try? JSONEncoder().encode(a).write(to: file) }
}
let unpackSettings: Settings = customData == nil ? MacSettings() : FileSettings()

/// What is installed on this Mac.
enum Inventory {
    static var brew: String? { ["/opt/homebrew/bin/brew", "/usr/local/bin/brew"].first { FileManager.default.isExecutableFile(atPath: $0) } }
    private static let editors = ["/Applications/Visual Studio Code.app/Contents/Resources/app/bin/code", "/opt/homebrew/bin/code", "/usr/local/bin/code"]

    static func run(_ tool: String, _ arguments: [String]) -> String? {
        let p = Process(), out = Pipe(); p.executableURL = URL(fileURLWithPath: tool); p.arguments = arguments; p.standardOutput = out; p.standardError = FileHandle.nullDevice; p.standardInput = FileHandle.nullDevice
        var e = ProcessInfo.processInfo.environment; e["PATH"] = "/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin:/usr/sbin:/sbin"; e["HOMEBREW_NO_AUTO_UPDATE"] = "1"; e["HOMEBREW_NO_ANALYTICS"] = "1"; p.environment = e
        guard (try? p.run()) != nil else { return nil }
        let d = out.fileHandleForReading.readDataToEndOfFile(); p.waitUntilExit(); return p.terminationStatus == 0 ? String(decoding: d, as: UTF8.self) : nil
    }
    private static func lines(_ s: String?) -> [String] { (s ?? "").split(separator: "\n").map { $0.trimmingCharacters(in: .whitespaces) }.filter(Manifest.isName) }

    static func look() -> Manifest {
        var m = Manifest(), fromCasks: Set<String> = []
        if let brew {
            m.formulae = lines(run(brew, ["leaves", "--installed-on-request"])).sorted(); m.casks = lines(run(brew, ["list", "--cask", "--full-name", "-1"])).sorted(); m.taps = lines(run(brew, ["tap"])).sorted()
            if !m.casks.isEmpty, let j = run(brew, ["info", "--json=v2", "--cask"] + m.casks), let all = (try? JSONSerialization.jsonObject(with: Data(j.utf8)) as? [String: Any])?["casks"] as? [[String: Any]] {
                for c in all { for a in c["artifacts"] as? [[String: Any]] ?? [] { for case let n as String in a["app"] as? [Any] ?? [] { fromCasks.insert((n as NSString).lastPathComponent) } } }
            }
        }
        if let code = editors.first(where: { FileManager.default.isExecutableFile(atPath: $0) }) { m.extensions = lines(run(code, ["--list-extensions"])).sorted() }
        for n in ((try? FileManager.default.contentsOfDirectory(atPath: "/Applications")) ?? []).sorted(by: { $0.localizedStandardCompare($1) == .orderedAscending }) where n.hasSuffix(".app") && !fromCasks.contains(n) && n != "Safari.app" {
            let u = URL(fileURLWithPath: "/Applications/" + n), receipt = FileManager.default.fileExists(atPath: u.path + "/Contents/_MASReceipt/receipt")
            let id = receipt ? MDItemCreate(nil, u.path as CFString).flatMap { MDItemCopyAttribute($0, "kMDItemAppStoreAdamID" as CFString) as? Int } : nil
            m.byHand.append(.init(name: String(n.dropLast(4)), store: id))
        }
        let mac = MacSettings(); m.settings = Preference.all.compactMap { p in mac.get(p).map { .init(domain: p.domain, key: p.key, value: $0) } }
        return m
    }
    /// Hands the list to Homebrew in a Terminal window, where you see what happens and can type your password.
    static func install(_ m: Manifest) throws {
        guard let brew else { return }
        let dir = dataFolder.appendingPathComponent("Install", isDirectory: true); try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        let list = dir.appendingPathComponent("Brewfile"), go = dir.appendingPathComponent("install.command"); try m.brewfile.write(to: list, atomically: true, encoding: .utf8)
        func q(_ s: String) -> String { "'" + s.replacingOccurrences(of: "'", with: "'\\''") + "'" }
        try "#!/bin/bash\ncat \(q(list.path))\necho; read -r -p 'Install all of this with Homebrew? [y/N] ' a\n[ \"$a\" = y ] || exit 0\n\(q(brew)) bundle install --no-upgrade --file=\(q(list.path))\n".write(to: go, atomically: true, encoding: .utf8)
        try FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: go.path); NSWorkspace.shared.open(go)
    }
}
