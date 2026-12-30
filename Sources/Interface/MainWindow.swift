import SwiftUI
import UniformTypeIdentifiers

@MainActor enum MainWindow {
    private static var window: NSWindow?
    static func make() -> NSWindow {
        let w = NSWindow(contentRect: CGRect(x: 0, y: 0, width: 820, height: 640), styleMask: [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView], backing: .buffered, defer: false)
        w.title = "Valigia"; w.titleVisibility = .hidden; w.titlebarAppearsTransparent = true; w.isReleasedWhenClosed = false
        w.contentView = NSHostingView(rootView: MainView()); w.setContentSize(CGSize(width: 820, height: 640)); w.contentMinSize = CGSize(width: 680, height: 480); w.center(); return w
    }
    static func show() { if window == nil { window = make() }; NSApp.activate(); window?.makeKeyAndOrderFront(nil) }
}
@MainActor @Observable final class Navigation { static let shared = Navigation(); var unpacking = false; var open: Set<String> = [] }

struct MainView: View {
    private var e: Engine { .shared }
    private var nav: Navigation { .shared }
    var body: some View {
        VStack(spacing: 0) {
            HStack(alignment: .center) {
                VStack(alignment: .leading, spacing: 3) {
                    Text(nav.unpacking ? "Unpack" : "Pack").font(.system(size: 28, weight: .semibold))
                    Text(nav.unpacking ? "Look first, then choose what goes in place." : "Choose what comes along. Nothing leaves this Mac.").foregroundStyle(.secondary)
                }
                Spacer()
                Picker("Pack or unpack", selection: Binding(get: { nav.unpacking }, set: { nav.unpacking = $0; e.message = nil })) { Text("Pack").tag(false); Text("Unpack").tag(true) }.pickerStyle(.segmented).labelsHidden().fixedSize()
            }.padding(EdgeInsets(top: 38, leading: 28, bottom: 18, trailing: 28))
            Divider()
            if nav.unpacking { UnpackView() } else { PackView() }
        }.frame(minWidth: 680, minHeight: 480).ignoresSafeArea()
    }
}
private struct Bar<Content: View>: View {
    @ViewBuilder var buttons: Content
    var body: some View {
        let e = Engine.shared
        Divider()
        HStack(spacing: 12) { if e.busy { ProgressView().controlSize(.small) }; Text(e.message ?? "").font(.callout).foregroundStyle(.secondary).lineLimit(3).textSelection(.enabled); Spacer(); buttons }.padding(.horizontal, 28).padding(.vertical, 16)
    }
}
private struct PackView: View {
    private var e: Engine { .shared }
    var body: some View {
        if e.sections.isEmpty { ProgressView("Looking around this Mac…").frame(maxWidth: .infinity, maxHeight: .infinity) } else {
            ScrollView { VStack(alignment: .leading, spacing: 0) { ForEach(e.sections) { SectionView(section: $0, isOn: e.isOn, set: e.set) } }.padding(.horizontal, 20).padding(.vertical, 10) }
                .dropDestination(for: URL.self) { u, _ in e.add(u); return true }
        }
        Bar {
            Button("Add a file…") { let p = NSOpenPanel(); p.allowsMultipleSelection = true; p.showsHiddenFiles = true; p.directoryURL = packHome; if p.runModal() == .OK { e.add(p.urls) } }
            Button("Pack \(Int64(e.size).formatted(.byteCount(style: .file)))…") {
                let p = NSSavePanel(); p.nameFieldStringValue = "Valigia " + Date.now.formatted(.iso8601.year().month().day()); p.message = "Valigia makes a folder here. Keep it somewhere private: it describes your Mac."; p.prompt = "Pack"
                if p.runModal() == .OK, let u = p.url { e.pack(to: u) }
            }.buttonStyle(.borderedProminent).disabled(e.busy || e.loading)
        }
    }
}
private struct UnpackView: View {
    private var e: Engine { .shared }
    private func choose() { let p = NSOpenPanel(); p.canChooseDirectories = true; p.canChooseFiles = false; p.prompt = "Open"; p.message = "Choose a folder that Valigia packed."; if p.runModal() == .OK, let u = p.url { e.open(u) } }
    var body: some View {
        if e.arrived == nil {
            ContentUnavailableView { Label("Open a suitcase", systemImage: "suitcase") } description: { Text("Choose a folder that Valigia packed. You see every change before it happens.") } actions: { Button("Choose…", action: choose).buttonStyle(.borderedProminent) }.frame(maxHeight: .infinity)
        } else {
            ScrollView { VStack(alignment: .leading, spacing: 0) { ForEach(e.incoming) { SectionView(section: $0, isOn: { e.ticked.contains($0.id) }, set: e.tick, unpacking: true) } }.padding(.horizontal, 20).padding(.vertical, 10) }
                .sheet(item: Binding(get: { e.preview }, set: { e.preview = $0 })) { LookView(file: $0) { e.preview = nil } }
        }
        Bar {
            if e.canUndo { Button("Undo last") { e.undo() }.disabled(e.busy) }
            if e.arrived != nil {
                Button("Other…", action: choose)
                if e.toInstall != nil { if Inventory.brew == nil { Button("Get Homebrew…") { NSWorkspace.shared.open(URL(string: "https://brew.sh")!) } } else { Button("Install in Terminal…") { e.install() } } }
                Button("Put \(e.toPlace) in place") { e.place() }.buttonStyle(.borderedProminent).disabled(e.busy || e.toPlace == 0)
            }
        }
    }
}
/// What would change in one file, before it does.
struct LookView: View {
    let file: Preview, close: () -> Void
    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            VStack(alignment: .leading, spacing: 3) {
                Text((file.id as NSString).lastPathComponent).font(.system(size: 17, weight: .semibold))
                Text(file.isNew ? "~/\(file.id) is new on this Mac." : "~/\(file.id): − is yours now, + is what would replace it.").foregroundStyle(.secondary).lineLimit(2).truncationMode(.middle)
            }.padding(20)
            Divider()
            if let l = file.lines {
                ScrollView {
                    LazyVStack(alignment: .leading, spacing: 0) {
                        ForEach(Array(l.enumerated()), id: \.offset) { _, x in
                            HStack(alignment: .firstTextBaseline, spacing: 8) {
                                Text(x.kind == .new ? "+" : x.kind == .gone ? "−" : " ").frame(width: 12).accessibilityLabel(x.kind == .new ? "New" : x.kind == .gone ? "Gone" : "")
                                Text(x.text.isEmpty ? " " : x.text).italic(x.kind == .skipped).frame(maxWidth: .infinity, alignment: .leading).fixedSize(horizontal: false, vertical: true)
                            }.font(.system(size: 12, design: .monospaced)).foregroundStyle(x.kind == .same || x.kind == .skipped ? .secondary : .primary)
                                .padding(.horizontal, 14).padding(.vertical, 2).background(x.kind == .new ? Color.green.opacity(0.16) : x.kind == .gone ? Color.red.opacity(0.14) : .clear)
                        }
                    }.padding(.vertical, 8).textSelection(.enabled)
                }
            } else { ContentUnavailableView("This file can’t be shown as text", systemImage: "doc.questionmark", description: Text("Only put it in place if you know what it is.")).frame(maxHeight: .infinity) }
            Divider()
            HStack { Spacer(); Button("Done", action: close).keyboardShortcut(.defaultAction) }.padding(16)
        }.frame(width: 640, height: 460)
    }
}
private struct SectionView: View {
    let section: Section, isOn: (Item) -> Bool, set: ([Item], Bool) -> Void; var unpacking = false
    var body: some View {
        let nav = Navigation.shared, open = nav.open.contains(section.title), free = section.items.filter { !$0.fixed }, on = free.filter(isOn).count, held = free.filter { $0.alone && !isOn($0) }.count, together = free.filter { !$0.alone || isOn($0) }
        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 10) {
                if free.isEmpty { Image(systemName: unpacking && section.title.hasSuffix("by hand") ? "hand.raised" : "checkmark").foregroundStyle(.secondary).frame(width: 16) } else if together.isEmpty { Toggle(section.title, isOn: .constant(false)).toggleStyle(.checkbox).labelsHidden().disabled(true).frame(width: 16) } else {
                    Toggle(sources: together.map { i in Binding(get: { isOn(i) }, set: { set([i], $0) }) }, isOn: \.self) { Text(section.title) }.toggleStyle(.checkbox).labelsHidden().frame(width: 16)
                }
                Button { if open { nav.open.remove(section.title) } else { nav.open.insert(section.title) } } label: {
                    HStack { Text(section.title).font(.system(size: 15, weight: .semibold)); if held > 0 { Label(unpacking ? "\(held) to look at" : "\(held) held back", systemImage: unpacking ? "eye" : "key.fill").font(.callout).foregroundStyle(.orange) }; Spacer(); Text(free.isEmpty ? (unpacking && !section.title.hasSuffix("by hand") ? "All here" : "\(section.items.count)") : "\(on) of \(section.items.count)").foregroundStyle(.secondary).monospacedDigit(); Image(systemName: "chevron.right").font(.system(size: 11, weight: .bold)).foregroundStyle(.secondary).rotationEffect(.degrees(open ? 90 : 0)) }.contentShape(.rect)
                }.buttonStyle(.plain).accessibilityValue(open ? "Open" : "Closed")
            }.padding(.horizontal, 8).padding(.vertical, 10)
            if open {
                VStack(alignment: .leading, spacing: 7) {
                    if let n = section.note { Text(n).font(.callout).foregroundStyle(.secondary) }
                    ForEach(section.items) { row($0) }
                }.padding(EdgeInsets(top: 2, leading: 34, bottom: 14, trailing: 8))
            }
            Divider()
        }
    }
    @ViewBuilder private func row(_ i: Item) -> some View {
        HStack(alignment: .firstTextBaseline, spacing: 10) {
            if i.id.hasPrefix("app:"), unpacking { Text(i.title) } else { Toggle(i.title, isOn: Binding(get: { isOn(i) || i.fixed && i.warning == nil }, set: { set([i], $0) })).toggleStyle(.checkbox).disabled(i.fixed) }
            if let d = i.detail { Text(d).font(.callout).foregroundStyle(.secondary).lineLimit(1).truncationMode(.middle) }
            Spacer(minLength: 0)
            if let w = i.warning { Label(w, systemImage: !unpacking ? "key.fill" : i.alone ? "terminal" : "exclamationmark.triangle").font(.callout).foregroundStyle(.orange) }
            if unpacking, let c = Engine.shared.changes[i.id] { Text(c == .new ? "New" : c == .same ? "Same" : c == .different ? "Replaces yours" : "Damaged").font(.callout).foregroundStyle(c == .different ? .primary : .secondary) }
            if unpacking, i.id.hasPrefix("file:"), !i.fixed, ![.wallpapers, .fonts].contains(Rules.group(of: String(i.id.dropFirst(5)))) { Button("Look") { Engine.shared.look(i) }.controlSize(.small).accessibilityLabel("Look at \(i.title)") }
            if unpacking, i.detail == "App Store", let u = Engine.shared.shop(i.id) { Button("Open App Store") { NSWorkspace.shared.open(u) }.controlSize(.small) }
            if !unpacking, section.title == Rules.Group.yours.rawValue { Button("Remove") { Engine.shared.forget(i.id) }.controlSize(.small) }
        }
    }
}
