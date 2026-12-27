import AppKit

enum HighlightColor: String, CaseIterable {
    case red, blue

    struct Palette {
        let halo: CGColor
        let edge: CGColor
        let core: CGColor
        let wave: [CGColor]
    }

    var palette: Palette {
        func rgb(_ r: CGFloat, _ g: CGFloat, _ b: CGFloat, _ a: CGFloat = 1) -> CGColor {
            NSColor(srgbRed: r, green: g, blue: b, alpha: a).cgColor
        }
        switch self {
        case .red:
            return Palette(halo: rgb(0.66, 0, 0.03, 0.75), edge: rgb(1, 0.02, 0.04),
                           core: rgb(1, 0.55, 0.44), wave: [
                rgb(1, 0, 0.02, 0), rgb(1, 0.02, 0.02, 0.32),
                rgb(1, 0.12, 0.04, 0.86), rgb(1, 0, 0.08, 0.64),
                rgb(1, 0, 0.16, 0.19), rgb(1, 0, 0.16, 0)
            ])
        case .blue:
            return Palette(halo: rgb(0, 0.13, 0.66, 0.75), edge: rgb(0, 0.35, 1),
                           core: rgb(0.22, 0.89, 1), wave: [
                rgb(0.02, 0.20, 1, 0), rgb(0.01, 0.26, 1, 0.32),
                rgb(0.06, 0.52, 1, 0.86), rgb(0.24, 0.18, 1, 0.64),
                rgb(0.38, 0.04, 1, 0.19), rgb(0.38, 0.04, 1, 0)
            ])
        }
    }
}

/// Four linear gradients and four radial corners share a moving band of light.
/// Animating just the perimeter keeps the center of even a very large window clear.
@MainActor
final class OuterGlow {
    private let strips = (0..<8).map { _ in CAGradientLayer() }
    private static let duration: CFTimeInterval = 1.30
    static let windowReach: CGFloat = 70

    static func iconReach(width: CGFloat) -> CGFloat {
        min(40, width * 0.60)
    }

    init(in canvas: CALayer, color: HighlightColor = .red) {
        let colors = color.palette.wave
        for strip in strips {
            strip.colors = colors
            canvas.addSublayer(strip)
        }
    }

    func hide() {
        for strip in strips {
            strip.removeAnimation(forKey: "pulse")
            strip.isHidden = true
        }
    }

    func layout(around rect: CGRect, radius: CGFloat, reach: CGFloat,
                start: CFTimeInterval, reduceMotion: Bool) {
        let inner = rect.insetBy(dx: radius, dy: radius)
        let span = radius + reach
        let horizontal = CGSize(width: inner.width, height: reach)
        let vertical = CGSize(width: reach, height: inner.height)
        let corner = CGSize(width: span, height: span)
        let x = rect.minX - reach
        let y = rect.minY - reach

        func strip(_ index: Int, _ origin: CGPoint, _ size: CGSize, from: CGPoint) {
            let layer = strips[index]
            layer.isHidden = false
            let radial = index >= 4
            layer.type = radial ? .radial : .axial
            layer.frame = CGRect(origin: origin, size: size)
            layer.startPoint = from
            layer.endPoint = CGPoint(x: 1 - from.x, y: 1 - from.y)
            animate(layer, offset: radial ? radius / span : 0, start: start, reduceMotion: reduceMotion)
        }

        strip(0, CGPoint(x: inner.minX, y: y), horizontal, from: CGPoint(x: 0.5, y: 1))
        strip(1, CGPoint(x: inner.minX, y: rect.maxY), horizontal, from: CGPoint(x: 0.5, y: 0))
        strip(2, CGPoint(x: x, y: inner.minY), vertical, from: CGPoint(x: 1, y: 0.5))
        strip(3, CGPoint(x: rect.maxX, y: inner.minY), vertical, from: CGPoint(x: 0, y: 0.5))
        strip(4, CGPoint(x: x, y: y), corner, from: CGPoint(x: 1, y: 1))
        strip(5, CGPoint(x: inner.maxX, y: y), corner, from: CGPoint(x: 0, y: 1))
        strip(6, CGPoint(x: x, y: inner.maxY), corner, from: CGPoint(x: 1, y: 0))
        strip(7, CGPoint(x: inner.maxX, y: inner.maxY), corner, from: .zero)
    }

    private func animate(_ strip: CAGradientLayer, offset: CGFloat,
                         start: CFTimeInterval, reduceMotion: Bool) {
        // A corner starts at the center of the arc. Keep its interior transparent.
        func stops(_ distances: [CGFloat]) -> [NSNumber] {
            distances.map { NSNumber(value: Double(offset + $0 * (1 - offset))) }
        }
        strip.locations = stops([0, 0.05, 0.19, 0.34, 0.54, 0.76])
        // Steady Reduce Motion glow is dimmer so a static outline is less
        // likely to linger as a bright band on an OLED panel.
        strip.opacity = reduceMotion ? 0.68 : 0.82
        if reduceMotion {
            strip.removeAnimation(forKey: "pulse")
            return
        }
        let wave = CABasicAnimation(keyPath: "locations")
        wave.fromValue = stops([0, 0.015, 0.07, 0.20, 0.40, 0.60])
        wave.toValue = stops([0.08, 0.36, 0.68, 0.81, 0.94, 1])
        wave.duration = Self.duration
        let fade = CAKeyframeAnimation(keyPath: "opacity")
        fade.values = [0, 1, 0.95, 0.48, 0]
        fade.keyTimes = [0, 0.12, 0.42, 0.74, 1]
        fade.duration = Self.duration
        let pulse = CAAnimationGroup()
        pulse.animations = [wave, fade]
        pulse.beginTime = start
        pulse.duration = Self.duration
        pulse.repeatCount = .infinity
        strip.add(pulse, forKey: "pulse")
    }
}
