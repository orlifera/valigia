import Foundation

/// What a file from a suitcase would change, line by line, so that people can read it before it goes in place.
enum Compare {
    enum Kind: Equatable { case same, new, gone, skipped }
    struct Line: Equatable { var kind: Kind, text: String }
    static let limit = 1_000_000

    /// nil if it can't be shown as text.
    static func lines(_ old: Data?, _ new: Data) -> [Line]? {
        guard new.count <= limit, (old?.count ?? 0) <= limit, let b = Scanner.text(new) else { return nil }
        // Something else that can't be read as text is there now: show all of the new one.
        let a = split(old.flatMap(Scanner.text) ?? ""), n = split(b)
        var head = 0; while head < min(a.count, n.count), a[head] == n[head] { head += 1 }
        var tail = 0; while tail < min(a.count, n.count) - head, a[a.count - 1 - tail] == n[n.count - 1 - tail] { tail += 1 }
        let was = Array(a[head..<a.count - tail]), now = Array(n[head..<n.count - tail]); var middle: [Line] = []
        if was.count + now.count > 2000 { middle = was.map { Line(kind: .gone, text: $0) } + now.map { Line(kind: .new, text: $0) } } else {
            let d = now.difference(from: was); var gone: Set<Int> = [], added: Set<Int> = []
            for c in d { switch c { case .remove(let i, _, _): gone.insert(i); case .insert(let i, _, _): added.insert(i) } }
            var i = 0, j = 0
            while i < was.count || j < now.count {
                if i < was.count, gone.contains(i) { middle.append(Line(kind: .gone, text: was[i])); i += 1 } else if added.contains(j) { middle.append(Line(kind: .new, text: now[j])); j += 1 } else { middle.append(Line(kind: .same, text: now[j])); i += 1; j += 1 }
            }
        }
        return short(n[..<head].map { Line(kind: .same, text: $0) } + middle + n[(n.count - tail)...].map { Line(kind: .same, text: $0) }).map { Line(kind: $0.kind, text: visible($0.text)) }
    }
    private static func split(_ t: String) -> [String] {
        var l = t.unicodeScalars.split(separator: "\n", omittingEmptySubsequences: false).map { String($0.last == "\r" ? $0.dropLast() : $0) }
        if l.last == "" { l.removeLast() }; return l
    }
    /// Three lines around each change are enough. How many were left out is said.
    private static func short(_ l: [Line]) -> [Line] {
        var near = Array(repeating: false, count: l.count)
        for (i, x) in l.enumerated() where x.kind != .same { for k in max(0, i - 3)...min(l.count - 1, i + 3) { near[k] = true } }
        var out: [Line] = [], left = 0
        func say() { if left > 0 { out.append(Line(kind: .skipped, text: left == 1 ? "1 line is the same" : "\(left) lines are the same")); left = 0 } }
        for (i, x) in l.enumerated() { if near[i] { say(); out.append(x) } else { left += 1 } }
        say(); return out
    }
    /// Characters that hide or turn round what follows are written out.
    static func visible(_ s: String) -> String {
        var out = ""
        for u in s.unicodeScalars {
            let p = u.properties, odd = u != "\t" && (p.isDefaultIgnorableCodePoint || [.control, .format, .lineSeparator, .paragraphSeparator].contains(p.generalCategory))
            if odd { out += "‹U+" + String(format: "%04X", u.value) + "›" } else { out.unicodeScalars.append(u) }
        }
        return out
    }
}
