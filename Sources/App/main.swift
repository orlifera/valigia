import AppKit

if let code = Command.run(Array(CommandLine.arguments.dropFirst())) { exit(code) }

let app = NSApplication.shared
let delegate = MainActor.assumeIsolated { AppDelegate() }
app.delegate = delegate
app.setActivationPolicy(.regular)
app.run()
