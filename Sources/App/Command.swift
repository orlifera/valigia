import Foundation

/// `Valigia pack <new folder>` and `Valigia show <folder>`, for scripts. Unpacking needs the window, where you see the changes.
enum Command {
    static func run(_ a: [String]) -> Int32? {
        guard let verb = a.first, ["pack", "show"].contains(verb) else { return nil }
        guard a.count == 2 else { return fail("Use: Valigia \(verb) <folder>") }
        let u = URL(fileURLWithPath: (a[1] as NSString).expandingTildeInPath).standardizedFileURL
        do {
            if verb == "pack" {
                let s = store.state, all = Suitcase.candidates(home: packHome, added: s.added), take = all.filter { $0.byDefault ? !s.off.contains($0.id) : s.on.contains($0.id) }
                let m = try Suitcase.pack(Engine.chosen(Inventory.look()) { !s.off.contains($0) }, files: take.map(\.path), home: packHome, to: u)
                print("Packed \(m.files.count) files, \(m.casks.count) apps, \(m.formulae.count) programs, \(m.extensions.count) extensions and \(m.settings.count) settings")
                for c in all where !take.contains(c) { print("Held back ~/\(c.path)" + (c.findings.first.map { ": line \($0.line) looks like it holds \($0.what)" } ?? "")) }
            } else {
                let m = try Suitcase.open(u); print("Packed \(m.made.formatted(date: .long, time: .shortened))")
                for x in Suitcase.arrivals(m, from: u, home: unpackHome) { print("\(x.change)\t~/\(x.path)") }
            }
            return 0
        } catch { return fail(error.localizedDescription) }
    }
    private static func fail(_ s: String) -> Int32 { FileHandle.standardError.write(Data((s + "\n").utf8)); return 1 }
}
