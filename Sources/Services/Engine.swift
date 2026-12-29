import AppKit
import Observation

struct Item: Identifiable, Equatable { var id, title: String; var detail: String?; var warning: String?; var on = true; var fixed = false }
struct Section: Identifiable, Equatable { var title: String, items: [Item]; var note: String?; var id: String { title } }

@MainActor @Observable final class Engine {
    static let shared = Engine()
    // Packing
    private(set) var sections: [Section] = []
    private(set) var loading = false
    private(set) var busy = false
    var message: String?
    @ObservationIgnored private var mac = Manifest()
    @ObservationIgnored private var files: [Suitcase.Candidate] = []
    // Unpacking
    private(set) var folder: URL?
    private(set) var incoming: [Section] = []
    private(set) var arrived: Manifest?
    private(set) var ticked: Set<String> = []
    private(set) var canUndo = Unpack.last(backups) != nil

    func isOn(_ i: Item) -> Bool { i.on ? !store.state.off.contains(i.id) : store.state.on.contains(i.id) }
    func set(_ items: [Item], _ v: Bool) { store.update { s in for i in items where !i.fixed { if i.on { if v { s.off.remove(i.id) } else { s.off.insert(i.id) } } else { if v { s.on.insert(i.id) } else { s.on.remove(i.id) } } } } }
    var size: Int { let on = Set(sections.flatMap(\.items).filter(isOn).map(\.id)); return files.filter { on.contains($0.id) }.reduce(0) { $0 + $1.size } }

    func look() {
        guard !loading else { return }; loading = true; let added = store.state.added
        Task {
            let (m, f) = await Task.detached(priority: .userInitiated) { (Inventory.look(), Suitcase.candidates(home: packHome, added: added)) }.value
            show(m, f); loading = false
        }
    }
    func show(_ m: Manifest, _ f: [Suitcase.Candidate]) { mac = m; files = f; sections = Self.sections(m, f) }
    private static func sections(_ m: Manifest, _ f: [Suitcase.Candidate]) -> [Section] {
        func names(_ t: String, _ k: String, _ n: [String]) -> Section { Section(title: t, items: n.map { Item(id: k + ":" + $0, title: $0) }) }
        var out = [names("Apps from Homebrew", "cask", m.casks), names("Command line programs", "formula", m.formulae), names("VS Code extensions", "ext", m.extensions)]
        out += Rules.Group.allCases.map { g in Section(title: g.rawValue, items: f.filter { $0.group == g }.map { c in
            Item(id: c.id, title: (c.path as NSString).lastPathComponent, detail: "~/" + c.path, warning: c.findings.first.map { $0.words.prefix(1).uppercased() + $0.words.dropFirst() + (c.findings.count > 1 ? ", and \(c.findings.count - 1) more" : "") }, on: c.byDefault) }) }
        out.append(Section(title: "macOS settings", items: Unpack.settings(m, home: packHome).map { Item(id: $0.0.id, title: $0.0.title, detail: words($0.1)) }))
        out.append(Section(title: "Apps to install by hand", items: m.byHand.map { Item(id: "app:" + $0.name, title: $0.name, detail: $0.store == nil ? nil : "App Store") }, note: "Homebrew didn’t install these. Valigia packs their names as a reminder, not the apps."))
        return out.filter { !$0.items.isEmpty }
    }
    nonisolated static func words(_ v: Value) -> String { switch v { case .flag(let b): b ? "On" : "Off"; case .number(let n): n.formatted(.number.precision(.fractionLength(0...1))); case .text(let t): t } }

    /// The list, without what was switched off.
    nonisolated static func chosen(_ m: Manifest, _ on: (String) -> Bool) -> Manifest {
        var m = m; m.casks.removeAll { !on("cask:" + $0) }; m.formulae.removeAll { !on("formula:" + $0) }; m.extensions.removeAll { !on("ext:" + $0) }; m.byHand.removeAll { !on("app:" + $0.name) }; m.settings.removeAll { !on("pref:\($0.domain):\($0.key)") }; return m
    }
    func pack(to u: URL) {
        let on = Set(sections.flatMap(\.items).filter(isOn).map(\.id)), m = Self.chosen(mac, on.contains), list = files.filter { on.contains($0.id) }.map(\.path)
        busy = true; message = nil
        Task {
            let r = await Task.detached { Result { try Suitcase.pack(m, files: list, home: packHome, to: u) } }.value; busy = false
            switch r { case .success(let m): message = "Packed \(m.files.count) files into “\(u.lastPathComponent)”."; if customData == nil { NSWorkspace.shared.activateFileViewerSelecting([u]) }; case .failure(let e): message = e.localizedDescription }
        }
    }
    func add(_ urls: [URL]) {
        var no: [String] = []
        store.update { s in for u in urls { let p = u.path.hasPrefix(packHome.path + "/") ? String(u.path.dropFirst(packHome.path.count + 1)) : ""; if Rules.isInside(p), !Rules.refused(p) { if !s.added.contains(p) { s.added.append(p) } } else { no.append(u.lastPathComponent) } } }
        message = no.isEmpty ? nil : "Left out \(no.joined(separator: ", ")): Valigia doesn’t pack keys, logins or files outside your home folder."; look()
    }
    func forget(_ id: String) { store.update { $0.added.removeAll { "file:" + $0 == id } }; look() }

    func open(_ u: URL, quiet: Bool = false) {
        busy = true; if !quiet { message = nil }
        Task {
            let r = await Task.detached { Result { let m = try Suitcase.open(u); return (m, Suitcase.arrivals(m, from: u, home: unpackHome), Inventory.look()) } }.value; busy = false
            switch r { case .success(let (m, a, here)): receive(m, a, here, from: u); case .failure(let e): message = e.localizedDescription }
        }
    }
    func receive(_ m: Manifest, _ a: [Suitcase.Arrival], _ here: Manifest, from u: URL) {
        folder = u; arrived = m; var out: [Section] = [], on: Set<String> = []
        func names(_ t: String, _ k: String, _ all: [String], _ have: [String]) { let h = Set(have); out.append(Section(title: t, items: all.map { Item(id: k + ":" + $0, title: $0, detail: h.contains($0) ? "Installed" : "New", fixed: h.contains($0)) })); on.formUnion(all.filter { !h.contains($0) }.map { k + ":" + $0 }) }
        names("Apps from Homebrew", "cask", m.casks, here.casks); names("Command line programs", "formula", m.formulae, here.formulae); names("VS Code extensions", "ext", m.extensions, here.extensions)
        for g in Rules.Group.allCases { out.append(Section(title: g.rawValue, items: a.filter { $0.group == g }.map { x in
            if x.byDefault { on.insert(x.id) }
            return Item(id: x.id, title: (x.path as NSString).lastPathComponent, detail: "~/" + x.path, warning: x.change == .damaged ? "Not what was packed, so it can’t be used" : nil, on: x.byDefault, fixed: x.change == .same || x.change == .damaged)
        })) }
        changes = Dictionary(uniqueKeysWithValues: a.map { ($0.id, $0.change) })
        out.append(Section(title: "macOS settings", items: Unpack.settings(m, home: unpackHome).map { p, v in
            let old = unpackSettings.get(p); if old != v { on.insert(p.id) }
            return Item(id: p.id, title: p.title, detail: old == v ? Self.words(v) + ", same" : "\(old.map(Self.words) ?? "Default") → \(Self.words(v))", fixed: old == v)
        }))
        let have = Set(here.byHand.map(\.name)); out.append(Section(title: "Apps to install by hand", items: m.byHand.map { Item(id: "app:" + $0.name, title: $0.name, detail: have.contains($0.name) ? "Installed" : $0.store == nil ? "Look for it on the web" : "App Store", fixed: true) }))
        incoming = out.filter { !$0.items.isEmpty }; ticked = on
    }
    private(set) var changes: [String: Suitcase.Change] = [:]
    func tick(_ items: [Item], _ v: Bool) { for i in items where !i.fixed { if v { ticked.insert(i.id) } else { ticked.remove(i.id) } } }
    var toInstall: Manifest? { arrived.map { m in var x = Self.chosen(m, ticked.contains); x.settings = []; return x }.flatMap { $0.casks.isEmpty && $0.formulae.isEmpty && $0.extensions.isEmpty ? nil : $0 } }
    var toPlace: Int { ticked.filter { $0.hasPrefix("file:") || $0.hasPrefix("pref:") }.count }
    func shop(_ id: String) -> URL? { arrived?.byHand.first { "app:" + $0.name == id }?.store.flatMap { URL(string: "macappstore://apps.apple.com/app/id\($0)") } }

    func place() {
        guard let m = arrived, let u = folder else { return }; let f = Set(ticked.filter { $0.hasPrefix("file:") }.map { String($0.dropFirst(5)) }), p = ticked; busy = true
        Task {
            let r = await Task.detached { Result { try Unpack.run(m, from: u, home: unpackHome, files: f, settings: p, settings: unpackSettings, backups: backups) } }.value; finish(r, "Put \(r.done) things in place. Log out and in to see all of them.")
        }
    }
    func undo() {
        guard let b = Unpack.last(backups) else { return }; busy = true
        Task { let r = await Task.detached { Result { try Unpack.undo(b, home: unpackHome, settings: unpackSettings) } }.value; finish(r, "Brought back \(r.done) things.") }
    }
    private func finish(_ r: Result<Unpack.Report, Error>, _ good: String) {
        busy = false; canUndo = Unpack.last(backups) != nil; if let folder { open(folder, quiet: true) }
        switch r { case .success(let x): message = ([good] + x.problems.prefix(3)).joined(separator: " "); case .failure(let e): message = e.localizedDescription }
    }
    func install() { guard customData == nil, let m = toInstall else { return }; do { try Inventory.install(m) } catch { message = error.localizedDescription } }
}
private extension Result where Success == Unpack.Report { var done: Int { (try? get().done) ?? 0 } }
