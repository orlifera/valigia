import AppKit

/// Set VALIGIA_DATA to run against another folder, for example while developing. Such a copy unpacks into `home` inside
/// that folder and keeps macOS settings in a file there, so your own Mac is not changed. Packing still reads your Mac,
/// unless VALIGIA_HOME names another home folder.
let customData = ProcessInfo.processInfo.environment["VALIGIA_DATA"]
let dataFolder = customData.map { URL(fileURLWithPath: $0, isDirectory: true) }
    ?? FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0].appendingPathComponent("Valigia", isDirectory: true)
let realHome = FileManager.default.homeDirectoryForCurrentUser
let packHome = customData == nil ? realHome : ProcessInfo.processInfo.environment["VALIGIA_HOME"].map { URL(fileURLWithPath: $0, isDirectory: true) } ?? realHome
let unpackHome = customData == nil ? realHome : dataFolder.appendingPathComponent("home", isDirectory: true)
let backups = dataFolder.appendingPathComponent("Backups", isDirectory: true)
let store = Store(folder: dataFolder)
