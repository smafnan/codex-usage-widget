import AppKit
import SwiftUI

let mint = Color(red: 0.44, green: 0.95, blue: 0.8)
let lilac = Color(red: 0.72, green: 0.65, blue: 1)

func duration(_ seconds: Double) -> String {
    let mins = max(1, Int(seconds / 60))
    if mins >= 1440 { return "\(mins / 1440)d \(mins / 60 % 24)h" }
    if mins >= 60 { return "\(mins / 60)h \(mins % 60)m" }
    return "\(mins)m"
}

final class StateModel: ObservableObject {
    @Published var snapshot: Snapshot?
    @Published var now = Date()
    @Published var compact = UserDefaults.standard.bool(forKey: "compact")
    @Published var pinned = !UserDefaults.standard.bool(forKey: "unpinned")
    @Published var absolute = UserDefaults.standard.bool(forKey: "absolute")
    private let queue = DispatchQueue(label: "local.codexpulse.sessions", qos: .utility)
    private let reader = Reader()
    private var loading = false
    var layout: () -> Void = {}

    func refresh(_ force: Bool = false) {
        guard !loading else { return }
        loading = true
        queue.async {
            let result = self.reader.load(force: force)
            DispatchQueue.main.async {
                self.snapshot = result
                self.now = Date()
                self.loading = false
                self.layout()
            }
        }
    }
    func save() {
        UserDefaults.standard.set(compact, forKey: "compact")
        UserDefaults.standard.set(!pinned, forKey: "unpinned")
        UserDefaults.standard.set(absolute, forKey: "absolute")
        layout()
    }
}

struct Meter: View {
    let limit: Limit
    let now: Date
    let absolute: Bool
    let tint: Color
    var body: some View {
        let valid = limit.reset > now
        let color = limit.remaining <= 10 ? Color.red : (limit.remaining <= 25 ? .orange : tint)
        VStack(spacing: 8) {
            HStack {
                VStack(alignment: .leading, spacing: 3) {
                    Text(limit.label + " remaining").font(.headline)
                    Text(valid ? (absolute ? "Resets " + limit.reset.formatted(date: .abbreviated, time: .shortened) :
                        "Resets in " + duration(limit.reset.timeIntervalSince(now))) : "Awaiting next snapshot")
                        .foregroundStyle(.secondary).font(.caption)
                }
                Spacer()
                Text(valid ? String(format: "%.0f%%", limit.remaining) : "—")
                    .font(.system(size: 23, weight: .semibold)).foregroundColor(color)
            }
            HStack(spacing: 2) {
                ForEach(0..<34, id: \.self) { i in
                    RoundedRectangle(cornerRadius: 2)
                        .fill(valid && Double(i) < (limit.remaining * 0.34).rounded() ? color : Color.white.opacity(0.14))
                }
            }.frame(height: 13).accessibilityHidden(true)
        }.help(limit.reset.formatted())
    }
}

struct Card: View {
    @ObservedObject var model: StateModel
    var body: some View {
        VStack(spacing: 15) {
            HStack(spacing: 12) {
                Image(systemName: "terminal.fill").font(.title).foregroundColor(mint)
                if model.compact, let s = model.snapshot {
                    ForEach(s.limits.indices, id: \.self) { i in
                        let l = s.limits[i]
                        Text(l.label + (l.reset > model.now ? String(format: " %.0f%%", l.remaining) : " —"))
                            .foregroundColor(i == 0 ? mint : lilac).font(.headline)
                    }
                } else {
                    Text("Codex Pulse").font(.system(size: 16, weight: .semibold))
                }
                Spacer()
                Button { model.pinned.toggle(); model.save() } label: {
                    Image(systemName: model.pinned ? "pin.fill" : "pin").foregroundColor(model.pinned ? mint : .white)
                }.help("Keep on top")
                Button { model.compact.toggle(); model.save() } label: {
                    Image(systemName: model.compact ? "chevron.down" : "chevron.up")
                }.help("Toggle compact view")
                Menu {
                    Button(model.absolute ? "Show countdowns" : "Show local reset times") {
                        model.absolute.toggle(); model.save()
                    }
                    Button("Hide") { NSApp.windows.first(where: { $0.title == "Codex Pulse" })?.orderOut(nil) }
                    Button("Quit") { NSApp.terminate(nil) }
                } label: { Image(systemName: "ellipsis") }.menuStyle(.borderlessButton).fixedSize()
            }
            if !model.compact {
                Divider()
                if let snapshot = model.snapshot {
                    ForEach(snapshot.limits.indices, id: \.self) { i in
                        Meter(limit: snapshot.limits[i], now: model.now, absolute: model.absolute, tint: i == 0 ? mint : lilac)
                    }
                    if let week = snapshot.limits.first(where: { $0.window_minutes == 10080 && $0.reset > model.now }) {
                        let diff = week.pace(model.now)
                        Label(abs(diff) < 1 ? "On track for the weekly reset" :
                            "\(Int(abs(diff).rounded())) pts \(diff > 0 ? "under" : "over") weekly usage pace",
                            systemImage: "chart.line.uptrend.xyaxis")
                            .frame(maxWidth: .infinity, alignment: .leading).padding(10)
                            .background(lilac.opacity(0.1), in: RoundedRectangle(cornerRadius: 9))
                            .help("Compares usage with the fraction of the week elapsed.")
                    }
                } else {
                    Text("Run a Codex turn to record your limits.")
                }
                HStack {
                    if let snapshot = model.snapshot {
                        let age = model.now.timeIntervalSince(snapshot.date)
                        Circle().fill(age > 900 ? Color.orange : mint).frame(width: 7, height: 7)
                        Text(age < 60 ? "Snapshot · just now" : "Snapshot · \(duration(age)) ago")
                    } else { Text("No local limits found") }
                    Spacer()
                    Button { model.refresh(true) } label: { Image(systemName: "arrow.clockwise") }.help("Refresh")
                }.font(.caption).foregroundStyle(.secondary)
            }
        }
        .buttonStyle(.plain).padding(16).frame(width: 344)
        .background(LinearGradient(colors: [Color(red: 0.09, green: 0.16, blue: 0.19),
            Color(red: 0.09, green: 0.09, blue: 0.15)], startPoint: .topLeading, endPoint: .bottomTrailing))
        .clipShape(RoundedRectangle(cornerRadius: 19))
        .overlay(RoundedRectangle(cornerRadius: 19).stroke(.white.opacity(0.16)))
        .preferredColorScheme(.dark).environment(\.colorScheme, .dark)
    }
}

final class Delegate: NSObject, NSApplicationDelegate {
    let model = StateModel()
    var item: NSStatusItem!
    var window: NSWindow!
    var host: NSHostingView<Card>!

    func applicationDidFinishLaunching(_ notification: Notification) {
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        item.button?.image = NSImage(systemSymbolName: "terminal", accessibilityDescription: "Codex Pulse")
        let menu = NSMenu()
        for (label, action) in [("Show / Hide", #selector(toggle)), ("Refresh", #selector(refresh)), ("Quit Codex Pulse", #selector(quit))] {
            menu.addItem(withTitle: label, action: action, keyEquivalent: "").target = self
        }
        item.menu = menu
        window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 344, height: 150),
                          styleMask: [.borderless], backing: .buffered, defer: false)
        window.title = "Codex Pulse"
        window.backgroundColor = .clear
        window.isOpaque = false
        window.hasShadow = true
        window.isMovableByWindowBackground = true
        window.isReleasedWhenClosed = false
        host = NSHostingView(rootView: Card(model: model))
        host.sizingOptions = [.intrinsicContentSize]
        window.contentView = host
        window.center()
        window.setFrameAutosaveName("PulsePanel")
        model.layout = { [weak self] in
            DispatchQueue.main.async { self?.resize() }
        }
        resize()
        window.orderFrontRegardless()
        model.refresh()
        Timer.scheduledTimer(withTimeInterval: 10, repeats: true) { [weak self] _ in
            if self?.window.isVisible == true { self?.model.refresh() }
        }
    }

    func resize() {
        window.level = model.pinned ? .floating : .normal
        var frame = window.frame
        host.layoutSubtreeIfNeeded()
        let height = host.intrinsicContentSize.height
        frame.origin.y = frame.maxY - height
        frame.size = NSSize(width: 344, height: height)
        if let area = (window.screen ?? NSScreen.main)?.visibleFrame {
            frame.origin.x = min(max(frame.minX, area.minX), area.maxX - frame.width)
            frame.origin.y = min(max(frame.minY, area.minY), area.maxY - frame.height)
        }
        window.setFrame(frame, display: true)
    }
    @objc func toggle() {
        if window.isVisible { window.orderOut(nil) }
        else { resize(); window.orderFrontRegardless(); refresh() }
    }
    @objc func refresh() { model.refresh(true) }
    @objc func quit() { NSApp.terminate(nil) }
}

if CommandLine.arguments.contains("--check") {
    let event = #"{"type":"event_msg","timestamp":"2026-01-01T12:00:00.000Z","payload":{"type":"token_count","rate_limits":{"limit_id":"codex","primary":{"used_percent":25,"window_minutes":300,"resets_at":1800000000}}}}"#
    let limit = Snapshot.parse(Data(event.utf8))!.limits[0]
    precondition(limit.remaining == 75 && limit.pace(limit.reset.addingTimeInterval(-9000)) == 25)
    precondition(Snapshot.parse(Data(event.dropLast().utf8)) == nil)
    precondition(Snapshot.parse(Data(event.replacingOccurrences(of: "codex", with: "other").utf8)) == nil)
    exit(0)
}
let app = NSApplication.shared
let delegate = Delegate()
app.setActivationPolicy(.accessory)
app.delegate = delegate
if CommandLine.arguments.contains("--test-panel") {
    DispatchQueue.main.asyncAfter(deadline: .now() + 1) {
        let expanded = delegate.window.frame.height
        NSLog("Expanded height %f visible %d", expanded, delegate.window.isVisible ? 1 : 0)
        precondition(delegate.window.isVisible && expanded > 100)
        delegate.model.compact = true
        delegate.model.layout()
        DispatchQueue.main.asyncAfter(deadline: .now() + 1) {
            NSLog("Compact height %f", delegate.window.frame.height)
            precondition(delegate.window.frame.height < expanded && delegate.window.frame.height > 30)
            exit(0)
        }
    }
}
app.run()
