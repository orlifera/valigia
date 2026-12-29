import AppKit

@MainActor final class AppDelegate: NSObject, NSApplicationDelegate {
    func applicationDidFinishLaunching(_ n: Notification) {
        #if DEBUG
        if let p = ProcessInfo.processInfo.environment["VALIGIA_SNAPSHOT"], customData != nil { Snapshot.take(to: p); return }
        #endif
        #if DEBUG
        if let p = ProcessInfo.processInfo.environment["VALIGIA_OPEN"], customData != nil { Navigation.shared.unpacking = true; Engine.shared.open(URL(fileURLWithPath: p)) }
        #endif
        NSApp.mainMenu = Self.mainMenu(); MainWindow.show(); Engine.shared.look()
    }
    func applicationShouldHandleReopen(_ s: NSApplication, hasVisibleWindows: Bool) -> Bool { MainWindow.show(); return false }
    func applicationShouldTerminateAfterLastWindowClosed(_ s: NSApplication) -> Bool { true }
    @objc private func again() { Engine.shared.look() }
    private static func mainMenu() -> NSMenu {
        let main = NSMenu()
        for (title, items) in [("Valigia", [("About Valigia", #selector(NSApplication.orderFrontStandardAboutPanel(_:)), ""), ("Hide Valigia", #selector(NSApplication.hide), "h"), ("Quit Valigia", #selector(NSApplication.terminate), "q")]), ("File", [("Look Again", #selector(again), "r"), ("Close", #selector(NSWindow.performClose), "w")]), ("Edit", [("Cut", #selector(NSText.cut(_:)), "x"), ("Copy", #selector(NSText.copy(_:)), "c"), ("Paste", #selector(NSText.paste(_:)), "v"), ("Select All", #selector(NSText.selectAll), "a")]), ("Window", [("Minimise", #selector(NSWindow.performMiniaturize), "m")])] {
            let m = NSMenu(title: title); for (t, a, k) in items { m.addItem(withTitle: t, action: a, keyEquivalent: k) }
            let i = NSMenuItem(title: title, action: nil, keyEquivalent: ""); i.submenu = m; main.addItem(i)
        }
        return main
    }
}
