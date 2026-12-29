import Foundation

/// What was there before, so that an unpacking can be undone.
struct Receipt: Codable, Equatable {
    struct File: Codable, Equatable { var path: String; var existed: Bool; var wrote: String }
    struct Setting: Codable, Equatable { var domain, key: String; var before: Value?; var wrote: Value }
    var date = Date.now, files: [File] = [], settings: [Setting] = []
}

enum Unpack {
    struct Report: Equatable { var done = 0; var problems: [String] = [] }

    /// Puts the chosen files and settings in place. Everything it replaces goes to `backups` first.
    static func run(_ m: Manifest, from folder: URL, home: URL, files: Set<String>, settings chosen: Set<String>, settings store: Settings, backups: URL) throws -> Report {
        let fm = FileManager.default, stamp = DateFormatter(); stamp.locale = Locale(identifier: "en_US_POSIX"); stamp.dateFormat = "yyyyMMdd-HHmmss-SSS"
        let place = backups.appendingPathComponent(stamp.string(from: .now)); var r = Receipt(), out = Report()
        try fm.createDirectory(at: place, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
        // The receipt is written before every change, so that a crash in between can be undone too.
        func note() throws { let e = JSONEncoder(); e.dateEncodingStrategy = .iso8601; e.outputFormatting = [.prettyPrinted, .sortedKeys]; try e.encode(r).write(to: place.appendingPathComponent("receipt.json"), options: .atomic) }
        for a in Suitcase.arrivals(m, from: folder, home: home) where files.contains(a.path) && a.change != .same {
            guard a.change != .damaged, let f = m.files.first(where: { $0.path == a.path }), let d = Suitcase.content(f, m, folder, home) else { out.problems.append("\(a.path) is damaged in the suitcase, so it was left out."); continue }
            let to = home.appendingPathComponent(a.path).resolvingSymlinksInPath() // a link stays a link, and its target changes
            do {
                guard !Rules.isSealed(to) else { throw Suitcase.Problem.taken(a.path) }
                let old = fm.fileExists(atPath: to.path); if old {
                    let b = place.appendingPathComponent("files/" + a.path); try fm.createDirectory(at: b.deletingLastPathComponent(), withIntermediateDirectories: true); try fm.copyItem(at: to, to: b)
                }
                let mode = old ? (try fm.attributesOfItem(atPath: to.path)[.posixPermissions]) : (f.runs ? 0o755 : 0o644)
                r.files.append(.init(path: a.path, existed: old, wrote: Suitcase.sha(d))); try note()
                try fm.createDirectory(at: to.deletingLastPathComponent(), withIntermediateDirectories: true)
                try d.write(to: to, options: .atomic); if let mode { try fm.setAttributes([.posixPermissions: mode], ofItemAtPath: to.path) }
                out.done += 1
            } catch { out.problems.append("\(a.path): \(error.localizedDescription)") }
        }
        for (p, v) in self.settings(m, home: home) where chosen.contains(p.id) {
            let before = store.get(p); guard before != v else { continue }
            r.settings.append(.init(domain: p.domain, key: p.key, before: before, wrote: v)); try note(); store.set(p, v); out.done += 1
        }
        if r.files.isEmpty, r.settings.isEmpty { try? fm.removeItem(at: place) }
        return out
    }
    /// Only settings that Valigia knows, with a value of the right kind.
    static func settings(_ m: Manifest, home: URL) -> [(Preference, Value)] {
        Preference.all.compactMap { p in
            guard let v = m.settings.last(where: { $0.domain == p.domain && $0.key == p.key })?.value, p.accepts(v) else { return nil }
            if case .text(let t) = v, m.home.count > 1 { return (p, .text(Suitcase.move(t, from: m.home, to: home.path))) }
            return (p, v)
        }
    }
    static func last(_ backups: URL) -> URL? { ((try? FileManager.default.contentsOfDirectory(atPath: backups.path)) ?? []).filter { !$0.hasSuffix("-undone") }.sorted().last.map(backups.appendingPathComponent).flatMap { FileManager.default.fileExists(atPath: $0.appendingPathComponent("receipt.json").path) ? $0 : nil } }
    /// Brings back what was there. Whatever changed after the unpacking is left alone and reported.
    static func undo(_ place: URL, home: URL, settings store: Settings) throws -> Report {
        let d = JSONDecoder(); d.dateDecodingStrategy = .iso8601; let r = try d.decode(Receipt.self, from: Data(contentsOf: place.appendingPathComponent("receipt.json"))), fm = FileManager.default; var out = Report()
        for f in r.files.reversed() where Rules.isInside(f.path) && !Rules.refused(f.path) {
            let to = home.appendingPathComponent(f.path).resolvingSymlinksInPath(), now = try? Data(contentsOf: to)
            guard let now, Suitcase.sha(now) == f.wrote else { out.problems.append("\(f.path) changed since, so it was left as it is."); continue }
            do {
                if f.existed { let b = place.appendingPathComponent("files/" + f.path), mode = try fm.attributesOfItem(atPath: b.path)[.posixPermissions]; try Data(contentsOf: b).write(to: to, options: .atomic); if let mode { try fm.setAttributes([.posixPermissions: mode], ofItemAtPath: to.path) } } else { try fm.removeItem(at: to) }
                out.done += 1
            } catch { out.problems.append("\(f.path): \(error.localizedDescription)") }
        }
        for s in r.settings.reversed() {
            guard let p = Preference.all.first(where: { $0.domain == s.domain && $0.key == s.key }) else { continue }
            guard store.get(p) == s.wrote else { out.problems.append("“\(p.title)” changed since, so it was left as it is."); continue }
            store.set(p, s.before); out.done += 1
        }
        try fm.moveItem(at: place, to: URL(fileURLWithPath: place.path + "-undone")); return out
    }
}
