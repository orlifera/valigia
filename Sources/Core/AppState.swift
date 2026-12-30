import CryptoKit
import Foundation

/// What the app remembers. A key that is missing from the file keeps its default.
struct AppState: Codable, Equatable {
    /// Files the user added to the list, relative to the home folder.
    var added: [String] = []
    /// Items the user switched off or on, against their default.
    var off: Set<String> = [], on: Set<String> = []

    /// Files taken although a line looked like a key: a seal of the content that was on show. If the file changes, the yes is gone.
    var despite: [String: String] = [:]
    /// Makes the seals useless to anyone who guesses at the content of a short file.
    var salt = ""

    private func seal(_ sha: String) -> String { HMAC<SHA256>.authenticationCode(for: Data(sha.utf8), using: SymmetricKey(data: Data(salt.utf8))).map { String(format: "%02x", $0) }.joined() }
    /// `risk` is the checksum of a file with a suspicious line. A yes to one belongs to that content and no other.
    func takes(_ id: String, byDefault: Bool, risk: String? = nil) -> Bool {
        if let risk { return !salt.isEmpty && despite[id] == seal(risk) }
        return byDefault ? !off.contains(id) : on.contains(id)
    }
    mutating func set(_ id: String, byDefault: Bool, risk: String? = nil, _ v: Bool) {
        if let risk {
            if salt.isEmpty { salt = SymmetricKey(size: .bits128).withUnsafeBytes { $0.map { String(format: "%02x", $0) }.joined() } }
            despite[id] = v ? seal(risk) : nil
        } else if byDefault { if v { off.remove(id) } else { off.insert(id) } } else { if v { on.insert(id) } else { on.remove(id) } }
    }

    init() {}
    init(from d: Decoder) throws {
        let c = try d.container(keyedBy: CodingKeys.self)
        added = try c.decodeIfPresent([String].self, forKey: .added) ?? []
        off = try c.decodeIfPresent(Set<String>.self, forKey: .off) ?? []
        on = try c.decodeIfPresent(Set<String>.self, forKey: .on) ?? []
        despite = try c.decodeIfPresent([String: String].self, forKey: .despite) ?? [:]
        salt = try c.decodeIfPresent(String.self, forKey: .salt) ?? ""
    }
}
