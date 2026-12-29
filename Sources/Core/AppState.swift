import Foundation

/// What the app remembers. A key that is missing from the file keeps its default.
struct AppState: Codable, Equatable {
    /// Files the user added to the list, relative to the home folder.
    var added: [String] = []
    /// Items the user switched off or on, against their default.
    var off: Set<String> = [], on: Set<String> = []

    init() {}
    init(from d: Decoder) throws {
        let c = try d.container(keyedBy: CodingKeys.self)
        added = try c.decodeIfPresent([String].self, forKey: .added) ?? []
        off = try c.decodeIfPresent(Set<String>.self, forKey: .off) ?? []
        on = try c.decodeIfPresent(Set<String>.self, forKey: .on) ?? []
    }
}
