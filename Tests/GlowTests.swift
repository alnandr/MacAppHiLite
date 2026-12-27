import AppKit
import XCTest

final class GlowTests: XCTestCase {
    @MainActor
    func testWindowlessIconStopsPulseAndRestoresItWhenWindowsReturn() throws {
        let canvas = CALayer()
        let glow = OuterGlow(in: canvas)
        let box = CGRect(x: 26, y: 26, width: 43, height: 43)
        let layers = try XCTUnwrap(canvas.sublayers as? [CAGradientLayer])
        XCTAssertEqual(layers.count, 8)
        for _ in 0..<2 {
            glow.layout(around: box, radius: 10, reach: 26, start: CACurrentMediaTime(), reduceMotion: false)
            XCTAssertTrue(layers.allSatisfy { !$0.isHidden && $0.animation(forKey: "pulse") != nil })
            glow.hide()
            XCTAssertTrue(layers.allSatisfy { $0.isHidden && $0.animation(forKey: "pulse") == nil })
        }
    }

    @MainActor
    func testHighlightColors() throws {
        for color in HighlightColor.allCases {
            let canvas = CALayer()
            let glow = OuterGlow(in: canvas, color: color)
            let layer = try XCTUnwrap(canvas.sublayers?.first as? CAGradientLayer)
            let wave = try XCTUnwrap(layer.colors as? [CGColor])
            XCTAssertEqual(wave.count, 6)
            XCTAssertEqual(wave, color.palette.wave)
            for cgColor in [color.palette.edge, color.palette.core, color.palette.halo, wave[2]] {
                let rgb = try XCTUnwrap(NSColor(cgColor: cgColor)?.usingColorSpace(.sRGB))
                XCTAssertEqual(rgb.redComponent > rgb.blueComponent, color == .red)
            }
            withExtendedLifetime(glow) {}
        }
    }

    @MainActor
    func testPulseStaysOutsideAndUsesOneClock() throws {
        let canvas = CALayer()
        let glow = OuterGlow(in: canvas)
        let reach = OuterGlow.windowReach
        let box = CGRect(x: reach, y: reach, width: 2048, height: 1000)
        let start = CACurrentMediaTime()
        glow.layout(around: box, radius: 13, reach: reach, start: start, reduceMotion: false)

        let layers = try XCTUnwrap(canvas.sublayers as? [CAGradientLayer])
        XCTAssertEqual(layers.count, 8)
        XCTAssertEqual(layers.map(\.frame).reduce(CGRect.null) { $0.union($1) },
                       box.insetBy(dx: -70, dy: -70))
        XCTAssertEqual(layers.filter { $0.type == .radial }.count, 4)
        for layer in layers {
            XCTAssertFalse(layer.frame.contains(CGPoint(x: box.midX, y: box.midY)))
            let group = try XCTUnwrap(layer.animation(forKey: "pulse") as? CAAnimationGroup)
            XCTAssertEqual(start, group.beginTime)
            XCTAssertEqual(group.duration, 1.30)
            XCTAssertTrue(group.animations?.allSatisfy { $0.duration == group.duration } == true)
            let wave = try XCTUnwrap(group.animations?.first as? CABasicAnimation)
            let from = try XCTUnwrap(wave.fromValue as? [NSNumber])
            let to = try XCTUnwrap(wave.toValue as? [NSNumber])
            let offset = layer.type == .radial ? 13.0 / (13 + reach) : 0
            XCTAssertEqual(from[0].doubleValue, offset, accuracy: 0.001)
            XCTAssertGreaterThan(to[2].doubleValue, from[2].doubleValue)
            XCTAssertEqual(to.last?.doubleValue, 1)
        }
    }

    @MainActor
    func testReduceMotionStopsAnimationButKeepsGlow() throws {
        let canvas = CALayer()
        let glow = OuterGlow(in: canvas)
        let box = CGRect(x: 26, y: 26, width: 43, height: 43)
        let reach = OuterGlow.iconReach(width: box.width)
        XCTAssertEqual(reach, 25.8, accuracy: 0.01)
        XCTAssertEqual(OuterGlow.iconReach(width: 128), 40)
        for reduceMotion in [false, true] {
            glow.layout(around: box, radius: 10, reach: reach, start: CACurrentMediaTime(),
                        reduceMotion: reduceMotion)
        }
        let layers = try XCTUnwrap(canvas.sublayers as? [CAGradientLayer])
        XCTAssertEqual(layers.count, 8)
        for layer in layers {
            XCTAssertNil(layer.animation(forKey: "pulse"))
            XCTAssertGreaterThan(layer.opacity, 0)
            XCTAssertEqual(layer.locations?.count, layer.colors?.count)
        }
    }

    @MainActor
    func testReduceMotionUsesDimmerSteadyGlowForOLED() throws {
        let canvas = CALayer()
        let glow = OuterGlow(in: canvas)
        let box = CGRect(x: 70, y: 70, width: 3440, height: 1440)
        glow.layout(around: box, radius: 13, reach: OuterGlow.windowReach,
                    start: CACurrentMediaTime(), reduceMotion: true)
        let layers = try XCTUnwrap(canvas.sublayers as? [CAGradientLayer])
        XCTAssertEqual(layers.count, 8)
        for layer in layers {
            XCTAssertNil(layer.animation(forKey: "pulse"))
            XCTAssertEqual(layer.opacity, 0.68, accuracy: 0.001)
        }
        glow.layout(around: box, radius: 13, reach: OuterGlow.windowReach,
                    start: CACurrentMediaTime(), reduceMotion: false)
        for layer in layers {
            XCTAssertNotNil(layer.animation(forKey: "pulse"))
            XCTAssertEqual(layer.opacity, 0.82, accuracy: 0.001)
        }
    }
}
