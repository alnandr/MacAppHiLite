import AppKit
import ApplicationServices

/// Confined to the hover queue. Query the Dock directly so our own panels
/// never participate in the accessibility hit test.
final class DockReader {
    private var process: NSRunningApplication?
    private var dock: AXUIElement?

    func item(at point: CGPoint) -> DockItem? {
        if process?.isTerminated != false {
            process = NSRunningApplication.runningApplications(withBundleIdentifier: "com.apple.dock").first
            dock = process.map { AXUIElementCreateApplication($0.processIdentifier) }
            if let dock { AXUIElementSetMessagingTimeout(dock, 0.08) }
        }
        guard let dock else { return nil }
        var hit: AXUIElement?
        guard AXUIElementCopyElementAtPosition(dock, Float(point.x), Float(point.y), &hit) == .success,
              let hit else { return nil }

        let keys = [kAXSubroleAttribute, kAXURLAttribute, kAXTitleAttribute,
                    kAXPositionAttribute, kAXSizeAttribute]
        var response: CFArray?
        guard AXUIElementCopyMultipleAttributeValues(hit, keys as CFArray, [], &response) == .success,
              let values = response as? [AnyObject], values.count == keys.count,
              values[0] as? String == kAXApplicationDockItemSubrole,
              CFGetTypeID(values[3]) == AXValueGetTypeID(),
              CFGetTypeID(values[4]) == AXValueGetTypeID() else { return nil }

        var origin = CGPoint.zero
        var size = CGSize.zero
        guard AXValueGetValue(values[3] as! AXValue, .cgPoint, &origin),
              AXValueGetValue(values[4] as! AXValue, .cgSize, &size),
              size.width > 0, size.height > 0 else { return nil }
        let frame = CGRect(origin: origin, size: size)
        guard frame.insetBy(dx: -1, dy: -1).contains(point) else { return nil }
        return DockItem(url: values[1] as? URL, title: values[2] as? String ?? "", frame: frame)
    }
}
