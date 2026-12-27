import AppKit

struct Highlight {
    let item: DockItem
    let windows: [CGRect]
}

/// All AX and WindowServer queries run serially off the main thread.
actor HoverLookup {
    private let dock = DockReader()
    private var last: Highlight?
    private var refreshAt: TimeInterval = 0

    func lookup(at point: CGPoint) -> Highlight? {
        guard let item = dock.item(at: point) else {
            last = nil
            return nil
        }
        let now = ProcessInfo.processInfo.systemUptime
        if let last, now < refreshAt, last.item.url == item.url, last.item.title == item.title {
            return Highlight(item: item, windows: last.windows)
        }

        let apps = NSWorkspace.shared.runningApplications.compactMap { app -> RunningApp? in
            guard app.activationPolicy == .regular, !app.isTerminated else { return nil }
            return RunningApp(pid: app.processIdentifier, url: app.bundleURL,
                              bundleID: app.bundleIdentifier, name: app.localizedName)
        }
        let owners = RunningApp.owners(of: item, among: apps)
        var windows: [CGRect] = []
        if !owners.isEmpty,
           let entries = CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements],
                                                     kCGNullWindowID) as? [[String: Any]] {
            windows = Geometry.windows(in: entries, owners: owners)
        }
        refreshAt = now + 0.15
        last = Highlight(item: item, windows: windows)
        return last
    }
}

@MainActor
final class HoverMonitor {
    private let lookup = HoverLookup()
    private var timer: Timer?
    private var busy = false
    private var icon: OutlinePanel?
    private var hoveredItem: DockItem?
    private var timing = HoverTiming.idle
    var color: HighlightColor = .red {
        didSet { if oldValue != color { clear() } }
    }
    private var pulseStart: CFTimeInterval = 0
    private var outlines: [OutlinePanel] = []
    private var lastPoint: CGPoint?
    private var trackUntil: TimeInterval = 0
    private var nextPoll: TimeInterval = 0
    private var screenObserver: NSObjectProtocol?

    func start() {
        guard timer == nil else { return }
        let timer = Timer(timeInterval: 1.0 / 30, target: self, selector: #selector(tick),
                          userInfo: nil, repeats: true)
        self.timer = timer
        RunLoop.main.add(timer, forMode: .common)
        screenObserver = NotificationCenter.default.addObserver(
            forName: NSApplication.didChangeScreenParametersNotification,
            object: nil, queue: .main) { [weak self] _ in
                Task { @MainActor in
                    self?.handleScreenChange()
                }
            }
    }

    func stop() {
        timer?.invalidate()
        timer = nil
        if let screenObserver {
            NotificationCenter.default.removeObserver(screenObserver)
            self.screenObserver = nil
        }
        clear()
        timing = .idle
    }

    private func handleScreenChange() {
        // Resolution, arrangement, or HiDPI scale changes invalidate frames.
        clear()
        timing = .idle
    }

    @objc private func tick() {
        guard !busy else { return }
        let mouse = NSEvent.mouseLocation
        let now = ProcessInfo.processInfo.systemUptime
        if mouse != lastPoint {
            lastPoint = mouse
            // Continue tracking while magnification and auto-hide settle.
            trackUntil = now + 0.4
        } else if now < nextPoll {
            return
        }
        nextPoll = now < trackUntil ? now : now + 0.16
        let screens = NSScreen.screens.map(\.frame)
        // screens[0] is the menu-bar display, including a 3440x1440 ultrawide
        // used as the primary panel. Height is in points for both 1x and HiDPI.
        guard let primary = screens.first, Geometry.nearDock(mouse, screens: screens),
              NSEvent.pressedMouseButtons == 0 else {
            clear()
            return
        }

        busy = true
        let point = CGPoint(x: mouse.x, y: primary.height - mouse.y)
        Task {
            let result = await lookup.lookup(at: point)
            busy = false
            guard timer != nil, let result,
                  Geometry.flip(result.item.frame, primaryHeight: primary.height).contains(NSEvent.mouseLocation),
                  NSEvent.pressedMouseButtons == 0 else {
                clear()
                return
            }
            show(result, height: primary.height, sampledAt: now)
        }
    }

    private func show(_ result: Highlight, height: CGFloat, sampledAt now: TimeInterval) {
        let changed = hoveredItem?.url != result.item.url || hoveredItem?.title != result.item.title
        if changed {
            hoveredItem = result.item
            timing.enter(at: now)
        }
        guard timing.shouldHighlight(at: now) else {
            // Keep the first hover responsive even when the pointer stops moving.
            if case .waiting(let deadline) = timing { nextPoll = min(nextPoll, deadline) }
            return
        }
        let windows = result.windows
        if changed || icon == nil || windows.isEmpty != outlines.isEmpty {
            pulseStart = CACurrentMediaTime()
        }
        let reduceMotion = NSWorkspace.shared.accessibilityDisplayShouldReduceMotion
        if icon == nil { icon = OutlinePanel(color: color) }
        icon?.outline(Geometry.flip(result.item.iconFrame, primaryHeight: height),
                      style: windows.isEmpty ? .faintIcon : .icon,
                      start: pulseStart, reduceMotion: reduceMotion)
        while outlines.count > windows.count { outlines.removeLast().orderOut(nil) }
        for (index, frame) in windows.enumerated() {
            if index == outlines.count { outlines.append(OutlinePanel(color: color)) }
            outlines[index].outline(Geometry.flip(frame, primaryHeight: height), style: .window,
                                    start: pulseStart, reduceMotion: reduceMotion)
        }
    }

    private func clear() {
        guard hoveredItem != nil else { return }
        timing.leave(at: ProcessInfo.processInfo.systemUptime)
        icon?.orderOut(nil)
        icon = nil
        hoveredItem = nil
        outlines.forEach { $0.orderOut(nil) }
        outlines.removeAll()
    }
}
