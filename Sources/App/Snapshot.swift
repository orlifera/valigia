#if DEBUG
import AppKit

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
        let w = MainWindow.make(); w.appearance = NSAppearance(named: env["VALIGIA_UNPACK"] == nil ? .aqua : .darkAqua)
        DispatchQueue.main.asyncAfter(deadline: .now() + 1.2) {
            let v = w.contentView!.superview!; v.layoutSubtreeIfNeeded()
            let r = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: Int(v.bounds.width * 2), pixelsHigh: Int(v.bounds.height * 2), bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
            r.size = v.bounds.size; v.cacheDisplay(in: v.bounds, to: r); try? r.representation(using: .png, properties: [:])?.write(to: URL(fileURLWithPath: path)); exit(0)
        }
    }
}
#endif
