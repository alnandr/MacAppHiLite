import AppKit

/// A transparent, non-interactive border above the Dock and normal windows.
final class OutlinePanel: NSPanel {
    enum Style { case window, icon, faintIcon }

    private var glow: OuterGlow!
    private var lastStyle: Style?
    private var lastStart: CFTimeInterval?
    private var lastScale: CGFloat = 0
    private var reducedMotion = false
    private let halo = CAShapeLayer()
    private let edge = CAShapeLayer()
    private let core = CAShapeLayer()

    init(color: HighlightColor) {
        super.init(contentRect: .zero, styleMask: [.borderless, .nonactivatingPanel],
                   backing: .buffered, defer: true)
        isOpaque = false
        backgroundColor = .clear
        colorSpace = .sRGB
        hasShadow = false
        ignoresMouseEvents = true
        hidesOnDeactivate = false
        isExcludedFromWindowsMenu = true
        animationBehavior = .none
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        level = NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.dockWindow)) + 1)

        let canvas = NSView()
        canvas.setAccessibilityElement(false)
        canvas.wantsLayer = true
        canvas.layer?.contentsFormat = .RGBA8Uint
        contentView = canvas
        glow = OuterGlow(in: canvas.layer!, color: color)
        for shape in [halo, edge, core] {
            shape.fillColor = nil
            canvas.layer?.addSublayer(shape)
        }

        let palette = color.palette
        halo.strokeColor = palette.halo
        halo.shadowColor = palette.edge
        halo.shadowOpacity = 1
        halo.shadowOffset = .zero
        edge.strokeColor = palette.edge
        core.strokeColor = palette.core
    }

    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }

    func outline(_ target: CGRect, style: Style, start: CFTimeInterval, reduceMotion: Bool) {
        let icon = style != .window
        let faint = style == .faintIcon
        // Keep the entire solid stroke visible even on maximized windows.
        let reach = icon ? OuterGlow.iconReach(width: target.width) : OuterGlow.windowReach
        let padding: CGFloat = max(16, ceil(reach))
        let scale = Self.backingScale(for: target)
        let outer = Geometry.pixelAlign(target.insetBy(dx: -padding, dy: -padding), scale: scale)
        if frame != outer || !isVisible || lastStart != start || lastStyle != style
            || reducedMotion != reduceMotion || lastScale != scale {
            lastStart = start
            lastStyle = style
            lastScale = scale
            reducedMotion = reduceMotion
            setFrame(outer, display: false)
            contentView?.layer?.contentsScale = scale
            let width: CGFloat = icon ? min(3, target.width * 0.07) : 5
            let inset = padding + width / 2 + 1
            // Round only the panel, keeping the path on the actual artwork edge.
            let rect = icon
                ? target.offsetBy(dx: -outer.minX, dy: -outer.minY)
                : CGRect(origin: .zero, size: outer.size).insetBy(dx: inset, dy: inset)
            let radius = min(icon ? rect.width * 0.24 : 13, min(rect.width, rect.height) / 2)
            let path = CGPath(roundedRect: rect, cornerWidth: radius, cornerHeight: radius, transform: nil)
            CATransaction.begin()
            CATransaction.setDisableActions(true)
            if faint {
                glow.hide()
            } else {
                glow.layout(around: rect, radius: radius, reach: reach, start: start, reduceMotion: reduceMotion)
            }
            halo.isHidden = faint
            core.isHidden = faint
            edge.opacity = faint ? 0.4 : 1
            for shape in [halo, edge, core] {
                shape.frame = CGRect(origin: .zero, size: outer.size)
                shape.contentsScale = scale
                shape.path = path
            }
            halo.lineWidth = width + (icon ? 1 : 2)
            halo.shadowRadius = icon ? 2.5 : 5
            halo.shadowPath = path.copy(strokingWithWidth: halo.lineWidth, lineCap: .round, lineJoin: .round, miterLimit: 1)
            edge.lineWidth = faint ? width * 0.7 : width
            core.lineWidth = width * 0.38
            CATransaction.commit()
            if !isVisible { orderFrontRegardless() }
        }
    }

    /// Use the destination display's scale. A panel created on the primary
    /// screen otherwise keeps that scale after moving to a 1x 3440x1440 OLED
    /// or a Retina laptop panel.
    private static func backingScale(for target: CGRect) -> CGFloat {
        let screens = NSScreen.screens
        if let index = Geometry.screenIndex(containing: target, screens: screens.map(\.frame)),
           screens.indices.contains(index) {
            return screens[index].backingScaleFactor
        }
        return NSScreen.main?.backingScaleFactor ?? 1
    }
}
