import CoreGraphics
import Foundation

/// One hover delay and grace period for both the icon and the windows.
enum HoverTiming {
    static let delay: TimeInterval = 0.5
    static let grace: TimeInterval = 1

    case idle
    case waiting(until: TimeInterval)
    case active
    case away(until: TimeInterval)

    mutating func enter(at now: TimeInterval) {
        switch self {
        case .active:
            break
        case .away(let deadline) where now < deadline:
            self = .active
        default:
            self = .waiting(until: now + Self.delay)
        }
    }

    mutating func leave(at now: TimeInterval) {
        switch self {
        case .active: self = .away(until: now + Self.grace)
        case .waiting: self = .idle
        case .idle, .away: break
        }
    }

    mutating func shouldHighlight(at now: TimeInterval) -> Bool {
        if case .waiting(let deadline) = self, now >= deadline { self = .active }
        if case .active = self { return true }
        return false
    }
}

struct DockItem: Equatable {
    var url: URL?
    var title: String
    var frame: CGRect

    // AX reports the tile, including spacing and the artwork's transparent margins.
    var iconFrame: CGRect {
        let side = min(frame.width, frame.height) * 0.75
        var center = CGPoint(x: frame.midX, y: frame.midY)
        if frame.height > frame.width {
            let extra = (frame.height - frame.width) / 2
            if #available(macOS 26, *) {
                // The floating bottom Dock reports a tile shifted above the artwork.
                center.y += min(5, extra)
            } else {
                center.y -= min(frame.width * 0.05, extra)
            }
        }
        return CGRect(x: center.x - side / 2, y: center.y - side / 2, width: side, height: side)
    }
}

struct RunningApp {
    let pid: pid_t
    let url: URL?
    let bundleID: String?
    let name: String?

    static func owners(of item: DockItem, among apps: [RunningApp]) -> Set<pid_t> {
        if let url = item.url {
            let exact = apps.filter { $0.url?.standardizedFileURL == url.standardizedFileURL }
            if !exact.isEmpty { return Set(exact.map(\.pid)) }
            if let id = Bundle(url: url)?.bundleIdentifier {
                return Set(apps.filter { $0.bundleID == id }.map(\.pid))
            }
        }
        // Only use the displayed name if there is no usable bundle identity.
        guard !item.title.isEmpty else { return [] }
        let matches = apps.filter { $0.name == item.title }
        return matches.count == 1 ? [matches[0].pid] : []
    }
}

enum Geometry {
    private static let windowLevels = [Int(CGWindowLevelForKey(.normalWindow)), Int(CGWindowLevelForKey(.floatingWindow))]

    // AX and WindowServer share a top-left origin. AppKit uses the lower-left
    // corner of the primary display, even for screens above or to its left.
    static func flip(_ frame: CGRect, primaryHeight: CGFloat) -> CGRect {
        CGRect(x: frame.minX, y: primaryHeight - frame.maxY, width: frame.width, height: frame.height)
    }

    static func nearDock(_ point: CGPoint, screens: [CGRect]) -> Bool {
        screens.contains { screen in
            screen.contains(point) && min(point.x - screen.minX, screen.maxX - point.x,
                                          point.y - screen.minY) <= 256
        }
    }

    /// Snap a point-space value to the backing pixel grid so 1x OLED and
    /// scaled HiDPI outlines stay sharp instead of straddling two pixels.
    static func pixelAlign(_ value: CGFloat, scale: CGFloat) -> CGFloat {
        guard scale > 0 else { return value }
        return (value * scale).rounded() / scale
    }

    static func pixelAlign(_ rect: CGRect, scale: CGFloat) -> CGRect {
        let minX = pixelAlign(rect.minX, scale: scale)
        let minY = pixelAlign(rect.minY, scale: scale)
        let maxX = pixelAlign(rect.maxX, scale: scale)
        let maxY = pixelAlign(rect.maxY, scale: scale)
        return CGRect(x: minX, y: minY, width: max(0, maxX - minX), height: max(0, maxY - minY))
    }

    /// Prefer the display that owns most of the window. Ultrawide panels and
    /// mixed-scale multi-monitor layouts otherwise pick the wrong backing scale.
    static func screenIndex(containing rect: CGRect, screens: [CGRect]) -> Int? {
        var best: (index: Int, area: CGFloat)?
        for (index, screen) in screens.enumerated() {
            let intersection = screen.intersection(rect)
            guard !intersection.isNull, !intersection.isEmpty else { continue }
            let area = intersection.width * intersection.height
            if best == nil || area > best!.area { best = (index, area) }
        }
        return best?.index ?? (screens.isEmpty ? nil : 0)
    }

    static func windows(in entries: [[String: Any]], owners: Set<pid_t>) -> [CGRect] {
        var seen = Set<NSValue>()
        return entries.compactMap { entry in
            guard let pid = entry[kCGWindowOwnerPID as String] as? pid_t,
                  owners.contains(pid),
                  let level = entry[kCGWindowLayer as String] as? Int,
                  windowLevels.contains(level),
                  (entry[kCGWindowAlpha as String] as? Double ?? 1) > 0,
                  let bounds = entry[kCGWindowBounds as String] as? NSDictionary,
                  let frame = CGRect(dictionaryRepresentation: bounds),
                  frame.width > 8, frame.height > 8,
                  seen.insert(NSValue(rect: frame)).inserted else { return nil }
            return frame
        }
    }
}
