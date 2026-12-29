// Draws the app icon: swift scripts/icon.swift   (writes Resources/icon.icns and site/icon.png)
import AppKit

func draw(_ px: Int) -> Data {
    let r = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: px, pixelsHigh: px, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    NSGraphicsContext.saveGraphicsState(); NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: r)
    let t = NSAffineTransform(); t.scale(by: CGFloat(px) / 1024); t.concat()
    func c(_ v: Int, _ a: CGFloat = 1) -> NSColor { NSColor(srgbRed: CGFloat(v >> 16) / 255, green: CGFloat(v >> 8 & 255) / 255, blue: CGFloat(v & 255) / 255, alpha: a) }
    func box(_ x: CGFloat, _ y: CGFloat, _ w: CGFloat, _ h: CGFloat, _ q: CGFloat) -> NSBezierPath { NSBezierPath(roundedRect: NSRect(x: x, y: y, width: w, height: h), xRadius: q, yRadius: q) }
    box(100, 100, 824, 824, 186).addClip()
    NSGradient(colors: [c(0xd9e8cc), c(0x9fc095)])!.draw(in: NSRect(x: 100, y: 100, width: 824, height: 824), angle: -90)
    // A leather suitcase with two straps and a tag.
    NSGraphicsContext.saveGraphicsState()
    let shade = NSShadow(); shade.shadowColor = c(0x16301f, 0.4); shade.shadowBlurRadius = 40; shade.shadowOffset = NSSize(width: 0, height: -16); shade.set()
    c(0x5a2c14).setStroke(); let grip = box(402, 640, 220, 130, 44); grip.lineWidth = 40; grip.stroke()
    NSGradient(colors: [c(0xcf7d42), c(0xa9562a)])!.draw(in: box(212, 262, 600, 420, 64), angle: -90); NSGraphicsContext.restoreGraphicsState()
    c(0x7a3d1c).setFill(); box(212, 478, 600, 12, 0).fill()
    for x in [318, 640] as [CGFloat] { c(0x5a2c14).setFill(); box(x, 262, 66, 420, 0).fill(); c(0xf3d27a).setFill(); box(x - 8, 440, 82, 88, 18).fill(); c(0x5a2c14).setFill(); box(x + 14, 462, 38, 44, 8).fill() }
    c(0xfdf7e6).setFill(); box(442, 326, 140, 96, 16).fill(); c(0x16301f, 0.7).setFill(); box(464, 380, 96, 14, 7).fill(); box(464, 352, 62, 14, 7).fill()
    NSGraphicsContext.restoreGraphicsState(); return r.representation(using: .png, properties: [:])!
}
let set = FileManager.default.temporaryDirectory.appendingPathComponent("valigia.iconset"); try? FileManager.default.removeItem(at: set); try! FileManager.default.createDirectory(at: set, withIntermediateDirectories: true)
for s in [16, 32, 128, 256, 512] { try! draw(s).write(to: set.appendingPathComponent("icon_\(s)x\(s).png")); try! draw(s * 2).write(to: set.appendingPathComponent("icon_\(s)x\(s)@2x.png")) }
let p = Process(); p.executableURL = URL(fileURLWithPath: "/usr/bin/iconutil"); p.arguments = ["-c", "icns", set.path, "-o", "Resources/icon.icns"]; try! p.run(); p.waitUntilExit()
try! draw(256).write(to: URL(fileURLWithPath: "site/icon.png"))
