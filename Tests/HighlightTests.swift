import XCTest

final class HighlightTests: XCTestCase {
    func testMultipleDisplays() {
        let left = CGRect(x: -1720, y: 120, width: 800, height: 400)
        XCTAssertEqual(Geometry.flip(left, primaryHeight: 1620), CGRect(x: -1720, y: 1100, width: 800, height: 400))
        let above = CGRect(x: 110, y: -600, width: 300, height: 200)
        XCTAssertEqual(Geometry.flip(above, primaryHeight: 1620).minY, 2020)
        let below = CGRect(x: 500, y: 1840, width: 400, height: 200)
        XCTAssertEqual(Geometry.flip(below, primaryHeight: 1620).minY, -420)
    }

    func testDockEdges() {
        let screens = [CGRect(x: 0, y: 0, width: 3840, height: 1620),
                       CGRect(x: -1920, y: 540, width: 1920, height: 1080)]
        for pt in [CGPoint(x: -1200, y: 600), CGPoint(x: -1919, y: 1030),
                   CGPoint(x: 3830, y: 500), CGPoint(x: 1000, y: 2)] {
            XCTAssertTrue(Geometry.nearDock(pt, screens: screens))
        }
        XCTAssertFalse(Geometry.nearDock(CGPoint(x: 1900, y: 1500), screens: screens))
        XCTAssertFalse(Geometry.nearDock(CGPoint(x: -800, y: 500), screens: screens))
    }

    func testTileSizing() {
        for frame in [CGRect(x: 868.35, y: 1537, width: 57, height: 73),
                      CGRect(x: 0, y: 300, width: 144, height: 128),
                      CGRect(x: 100, y: 100, width: 32, height: 32)] {
            let ring = DockItem(url: nil, title: "", frame: frame).iconFrame
            XCTAssertTrue(frame.contains(ring))
            XCTAssertEqual(ring.width, ring.height)
            XCTAssertEqual(ring.width, min(frame.width, frame.height) * 0.75)
        }
    }

    func testFinderArtworkOnFloatingDock() throws {
        guard #available(macOS 26, *) else { throw XCTSkip("Floating Dock requires macOS 26") }
        let tile = CGRect(x: 839.85, y: 1537, width: 57, height: 73)
        let ring = DockItem(url: nil, title: "Finder", frame: tile).iconFrame
        // Edges measured in points from a 2x Finder tile.
        XCTAssertEqual(ring.minX, 847, accuracy: 0.5)
        XCTAssertEqual(ring.maxX, 890, accuracy: 0.5)
        XCTAssertEqual(ring.minY, 1557, accuracy: 0.5)
        XCTAssertEqual(ring.maxY, 1600, accuracy: 0.5)
    }

    func testApplicationIdentity() {
        let url = URL(fileURLWithPath: "/Applications/Test.app")
        let item = DockItem(url: url, title: "Test", frame: .zero)
        let apps = [
            RunningApp(pid: 12, url: url, bundleID: "demo", name: "Test"),
            RunningApp(pid: 18, url: url, bundleID: "demo", name: "Test"),
            RunningApp(pid: 22, url: URL(fileURLWithPath: "/Other/Test.app"), bundleID: "demo", name: "Test")
        ]
        XCTAssertEqual(RunningApp.owners(of: item, among: apps), [12, 18])
        let byName = DockItem(url: nil, title: "Test", frame: .zero)
        XCTAssertTrue(RunningApp.owners(of: byName, among: apps).isEmpty)
        XCTAssertEqual(RunningApp.owners(of: byName, among: [apps[0]]), [12])
    }

    func testWindowFiltering() {
        func entry(_ x: Int, pid: pid_t = 1, layer: Int = 0, opacity: Double = 1) -> [String: Any] {
            [kCGWindowOwnerPID as String: pid, kCGWindowLayer as String: layer,
             kCGWindowAlpha as String: opacity,
             kCGWindowBounds as String: CGRect(x: x, y: 10, width: 500, height: 300).dictionaryRepresentation]
        }
        let entries = [entry(20), entry(5, pid: 2), entry(30, layer: 24), entry(60, opacity: 0),
                       entry(20), [:], entry(-1200), entry(300, pid: 3, layer: Int(CGWindowLevelForKey(.floatingWindow)))]
        XCTAssertEqual(Geometry.windows(in: entries, owners: [1, 3]).map(\.minX), [20, -1200, 300])
        XCTAssertTrue(Geometry.windows(in: entries, owners: []).isEmpty)
    }

    func testUltrawidePrimaryCoordinates() {
        // 34" 3440x1440 at 1x: AppKit and WindowServer share a 1440-point height.
        let primaryHeight: CGFloat = 1440
        let maximized = CGRect(x: 0, y: 0, width: 3440, height: 1440)
        XCTAssertEqual(Geometry.flip(maximized, primaryHeight: primaryHeight), maximized)

        let leftHalf = CGRect(x: 0, y: 25, width: 1720, height: 1415)
        XCTAssertEqual(Geometry.flip(leftHalf, primaryHeight: primaryHeight),
                       CGRect(x: 0, y: 0, width: 1720, height: 1415))

        // Secondary 1920x1080 to the right of the ultrawide, bottoms aligned.
        let secondary = CGRect(x: 3440, y: 200, width: 800, height: 500)
        XCTAssertEqual(Geometry.flip(secondary, primaryHeight: primaryHeight).minY, 740)
    }

    func testUltrawideScaledHiDPILooksLike() {
        // "Looks like 1720x720" is 2x on a 3440x1440 panel; geometry stays in points.
        let primaryHeight: CGFloat = 720
        let window = CGRect(x: 40, y: 30, width: 1640, height: 660)
        XCTAssertEqual(Geometry.flip(window, primaryHeight: primaryHeight),
                       CGRect(x: 40, y: 30, width: 1640, height: 660))
        XCTAssertEqual(Geometry.pixelAlign(window, scale: 2), window)
    }

    func testUltrawideDockEdges() {
        let screens = [CGRect(x: 0, y: 0, width: 3440, height: 1440),
                       CGRect(x: 3440, y: 180, width: 1920, height: 1080)]
        for pt in [CGPoint(x: 20, y: 8), CGPoint(x: 1720, y: 4), CGPoint(x: 3430, y: 40),
                   CGPoint(x: 3450, y: 200), CGPoint(x: 5350, y: 220)] {
            XCTAssertTrue(Geometry.nearDock(pt, screens: screens), "\(pt)")
        }
        XCTAssertFalse(Geometry.nearDock(CGPoint(x: 1720, y: 720), screens: screens))
        XCTAssertFalse(Geometry.nearDock(CGPoint(x: 4400, y: 900), screens: screens))
    }

    func testPixelAlignAndScreenOwnership() {
        XCTAssertEqual(Geometry.pixelAlign(10.4, scale: 1), 10)
        XCTAssertEqual(Geometry.pixelAlign(10.6, scale: 1), 11)
        XCTAssertEqual(Geometry.pixelAlign(10.25, scale: 2), 10.5)
        XCTAssertEqual(Geometry.pixelAlign(CGRect(x: 1.2, y: 2.6, width: 10.3, height: 8.1), scale: 1),
                       CGRect(x: 1, y: 3, width: 11, height: 8))

        let screens = [CGRect(x: 0, y: 0, width: 3440, height: 1440),
                       CGRect(x: -1920, y: 200, width: 1920, height: 1080)]
        XCTAssertEqual(Geometry.screenIndex(containing: CGRect(x: 100, y: 100, width: 800, height: 600),
                                            screens: screens), 0)
        XCTAssertEqual(Geometry.screenIndex(containing: CGRect(x: -1800, y: 300, width: 640, height: 400),
                                            screens: screens), 1)
        // A window straddling both displays belongs to the screen with the larger overlap.
        XCTAssertEqual(Geometry.screenIndex(containing: CGRect(x: -200, y: 400, width: 500, height: 300),
                                            screens: screens), 0)
    }

    func testUltrawideWindowFilteringKeepsFarRightWindows() {
        func entry(_ x: Int, width: Int = 500) -> [String: Any] {
            [kCGWindowOwnerPID as String: pid_t(1), kCGWindowLayer as String: 0,
             kCGWindowAlpha as String: 1.0,
             kCGWindowBounds as String: CGRect(x: x, y: 40, width: width, height: 300).dictionaryRepresentation]
        }
        let entries = [entry(20), entry(2900, width: 520), entry(20), entry(3440)]
        XCTAssertEqual(Geometry.windows(in: entries, owners: [1]).map(\.minX), [20, 2900, 3440])
    }
}

final class HoverTimingTests: XCTestCase {
    func testSwitchingBeforeFirstHighlightRestartsDelay() {
        var hover = HoverTiming.idle
        hover.enter(at: 0)
        XCTAssertFalse(hover.shouldHighlight(at: 0.499))
        hover.enter(at: 0.5)
        XCTAssertFalse(hover.shouldHighlight(at: 0.999))
        XCTAssertTrue(hover.shouldHighlight(at: 1))
    }

    func testLeavingEarlyCancelsPendingHighlight() {
        var hover = HoverTiming.idle
        hover.enter(at: 0)
        hover.leave(at: 0.3)
        XCTAssertFalse(hover.shouldHighlight(at: 0.51))
        hover.enter(at: 0.6)
        XCTAssertFalse(hover.shouldHighlight(at: 0.61))
    }

    func testContinuousSwitchingAndShortGapsStayInstant() {
        var hover = HoverTiming.idle
        hover.enter(at: 0)
        XCTAssertTrue(hover.shouldHighlight(at: 0.5))
        hover.enter(at: 0.6)
        XCTAssertTrue(hover.shouldHighlight(at: 0.6))
        hover.enter(at: 5)
        XCTAssertTrue(hover.shouldHighlight(at: 5))
        hover.leave(at: 6)
        XCTAssertFalse(hover.shouldHighlight(at: 6.4))
        hover.enter(at: 6.999)
        XCTAssertTrue(hover.shouldHighlight(at: 6.999))
        hover.leave(at: 7)
        hover.enter(at: 7.8)
        XCTAssertTrue(hover.shouldHighlight(at: 7.8))
    }

    func testFullSecondAwayResetsEvenAfterRepeatedMisses() {
        var hover = HoverTiming.idle
        hover.enter(at: 0)
        XCTAssertTrue(hover.shouldHighlight(at: 0.5))
        hover.leave(at: 1)
        hover.leave(at: 1.9)
        hover.enter(at: 2)
        XCTAssertFalse(hover.shouldHighlight(at: 2.499))
        XCTAssertTrue(hover.shouldHighlight(at: 2.5))
    }

    func testHoverStartsAtHalfASecondEvenWithOnlyAnIcon() {
        var hover = HoverTiming.idle
        hover.enter(at: 0)
        XCTAssertFalse(hover.shouldHighlight(at: 0))
        XCTAssertFalse(hover.shouldHighlight(at: 0.499))
        XCTAssertTrue(hover.shouldHighlight(at: 0.5))
        hover.enter(at: 0.6)
        XCTAssertTrue(hover.shouldHighlight(at: 0.6))
    }
}
