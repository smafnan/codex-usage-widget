import Foundation

struct Limit: Decodable {
    let used_percent: Double
    let window_minutes: Int
    let resets_at: Double
    var remaining: Double { 100 - used_percent }
    var reset: Date { Date(timeIntervalSince1970: resets_at) }
    var label: String {
        switch window_minutes {
        case 300: return "5-hour"
        case 10080: return "Weekly"
        default: return "\(window_minutes) min"
        }
    }
    func pace(_ now: Date) -> Double {
        remaining - min(100, max(0, reset.timeIntervalSince(now) / (Double(window_minutes) * 60) * 100))
    }
}

struct Snapshot {
    let date: Date
    let limits: [Limit]

    private struct Event: Decodable {
        let type, timestamp: String
        let payload: Payload
        struct Payload: Decodable {
            let type: String
            let rate_limits: Limits
            struct Limits: Decodable {
                let limit_id: String?
                let primary, secondary: Limit?
            }
        }
    }

    static func parse(_ line: Data) -> Snapshot? {
        guard let event = try? JSONDecoder().decode(Event.self, from: line),
              event.type == "event_msg", event.payload.type == "token_count" else { return nil }
        let rates = event.payload.rate_limits
        guard rates.limit_id == nil || rates.limit_id == "codex" else { return nil }
        let limits = [rates.primary, rates.secondary].compactMap { $0 }.filter {
            (0...100).contains($0.used_percent) && $0.window_minutes > 0 &&
                (0...253402300799).contains($0.resets_at)
        }
        let formatter = ISO8601DateFormatter()
        formatter.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
        guard !limits.isEmpty, let date = formatter.date(from: event.timestamp) ??
                ISO8601DateFormatter().date(from: event.timestamp) else { return nil }
        return Snapshot(date: date, limits: limits)
    }
}

// Only invoked on the serial file queue. Cache extracted numbers, never session text.
final class Reader {
    private struct Entry: Equatable {
        let url: URL
        let modified: Date
        let size: Int
    }
    private var previous: [Entry] = []
    private var cached: Snapshot?

    func load(force: Bool) -> Snapshot? {
        let fm = FileManager.default
        let base = ProcessInfo.processInfo.environment["CODEX_HOME"].map { URL(fileURLWithPath: $0) }
            ?? fm.homeDirectoryForCurrentUser.appendingPathComponent(".codex")
        let keys: Set<URLResourceKey> = [.contentModificationDateKey, .isRegularFileKey, .isSymbolicLinkKey, .fileSizeKey]
        guard let files = fm.enumerator(at: base.appendingPathComponent("sessions"),
            includingPropertiesForKeys: Array(keys), options: [.skipsHiddenFiles]) else { return nil }
        var entries: [Entry] = []
        for case let url as URL in files where url.pathExtension == "jsonl" {
            guard let values = try? url.resourceValues(forKeys: keys),
                  values.isRegularFile == true, values.isSymbolicLink == false,
                  let date = values.contentModificationDate, let size = values.fileSize else { continue }
            entries.append(Entry(url: url, modified: date, size: size))
        }
        let recent = Array(entries.sorted { $0.modified > $1.modified }.prefix(12))
        if !force && recent == previous { return cached }
        var best: Snapshot?
        for entry in recent {
            if let date = best?.date, date.timeIntervalSince(entry.modified) > 2 { break }
            guard let handle = try? FileHandle(forReadingFrom: entry.url) else { continue }
            defer { try? handle.close() }
            let cap = 2 * 1024 * 1024
            do {
                try handle.seek(toOffset: UInt64(max(0, entry.size - cap)))
                let bytes = try handle.read(upToCount: cap) ?? Data()
                for line in bytes.split(separator: 10).reversed() {
                    guard line.range(of: Data("\"rate_limits\"".utf8)) != nil,
                          let snapshot = Snapshot.parse(Data(line)) else { continue }
                    if snapshot.date > (best?.date ?? .distantPast) { best = snapshot }
                    break
                }
            } catch { continue }
        }
        previous = recent
        cached = best
        return best
    }
}
