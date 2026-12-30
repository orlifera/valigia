#if DEBUG
import AppKit
import SwiftUI

/// Draws the window into a file without showing it, for the pictures in the README, with an invented Mac.
/// VALIGIA_HOME has to name a made-up home folder. Not part of release builds.
@MainActor enum Snapshot {
    static func take(to path: String) {
        let e = Engine.shared, env = ProcessInfo.processInfo.environment; guard env["VALIGIA_HOME"] != nil else { exit(1) }
        var m = Manifest(); m.casks = ["figma", "ghostty", "obsidian", "raycast", "visual-studio-code"]; m.formulae = ["bat", "btop", "fzf", "gh", "node", "xcodegen"]; m.extensions = ["bradlc.vscode-tailwindcss", "dbaeumer.vscode-eslint", "esbenp.prettier-vscode"]
        m.byHand = [.init(name: "Pages", store: 1), .init(name: "Tide Tables")]; m.settings = [.init(domain: "com.apple.dock", key: "autohide", value: .flag(true)), .init(domain: "com.apple.dock", key: "tilesize", value: .number(44)), .init(domain: "com.apple.finder", key: "ShowPathbar", value: .flag(true)), .init(domain: Preference.global, key: "KeyRepeat", value: .number(2))]
        e.show(m, Suitcase.candidates(home: packHome)); Navigation.shared.open = ["Shell", "Terminal"]
        if env["VALIGIA_UNPACK"] != nil {
            let bag = dataFolder.appendingPathComponent("bag"); try? FileManager.default.removeItem(at: bag); let all = Suitcase.candidates(home: packHome).filter(\.byDefault).map(\.path)
            do { let p = try Suitcase.pack(m, files: all, home: packHome, to: bag); var here = Manifest(); here.casks = ["raycast"]; here.byHand = [.init(name: "Pages", store: 1)]; e.receive(p, Suitcase.arrivals(p, from: bag, home: unpackHome), here, from: bag) } catch { print(error); exit(1) }
            Navigation.shared.unpacking = true; Navigation.shared.open = ["Shell", "macOS settings"]
        }
        if env["VALIGIA_LOOK"] != nil, let m = e.arrived, let u = e.folder, let f = m.files.first(where: { $0.path == ".zshrc" }) {
            let v = NSHostingView(rootView: LookView(file: Engine.preview(f, m, u)) {}.background(Color(nsColor: .windowBackgroundColor))), w = NSWindow(contentRect: CGRect(x: 0, y: 0, width: 640, height: 460), styleMask: [.titled], backing: .buffered, defer: false); w.isReleasedWhenClosed = false; w.contentView = v; w.appearance = NSAppearance(named: .aqua)
            Shot.save(w, to: path); return
        }
        let w = MainWindow.make(); w.appearance = NSAppearance(named: env["VALIGIA_UNPACK"] == nil ? .aqua : .darkAqua)
        Shot.save(w, to: path, frame: true)
    }
}
#endif
