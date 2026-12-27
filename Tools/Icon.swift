// Run with "swift Tools/Icon.swift" followed by
// iconutil -c icns build/AppHiLite.iconset -o AppHiLite/AppHiLite.icns
import AppKit

func color(_ rgb: Int) -> NSColor {
    NSColor(srgbRed: CGFloat(rgb >> 16) / 255, green: CGFloat((rgb >> 8) & 255) / 255,
            blue: CGFloat(rgb & 255) / 255, alpha: 1)
}

func draw() {
    func box(_ x: CGFloat, _ y: CGFloat, _ w: CGFloat, _ h: CGFloat, _ r: CGFloat) -> NSBezierPath {
        NSBezierPath(roundedRect: NSRect(x: x, y: y, width: w, height: h), xRadius: r, yRadius: r)
    }
    func shadow(_ rgb: Int, _ blur: CGFloat, _ dy: CGFloat = 0) {
        let s = NSShadow()
        s.shadowColor = color(rgb)
        s.shadowOffset = NSSize(width: 0, height: dy)
        s.shadowBlurRadius = blur
        s.set()
    }
    let base = box(100, 100, 824, 824, 190)
    NSGraphicsContext.saveGraphicsState()
    shadow(0x111D36, 22, -9)
    color(0x172454).setFill()
    base.fill()
    NSGraphicsContext.restoreGraphicsState()
    NSGradient(starting: color(0x1D3773), ending: color(0x02091C))!.draw(in: base, angle: -65)
    color(0x314978).setStroke()
    base.lineWidth = 5
    base.stroke()

    let rear = box(241, 406, 448, 342, 66)
    color(0x596FC3).setStroke()
    rear.lineWidth = 28
    rear.stroke()
    let front = box(346, 298, 438, 344, 62)
    NSGraphicsContext.saveGraphicsState()
    shadow(0x006FFF, 55)
    color(0x075AFF).setStroke()
    front.lineWidth = 55
    front.stroke()
    NSGraphicsContext.restoreGraphicsState()
    NSGradient(starting: color(0x0D358B), ending: color(0x04143B))!.draw(in: front, angle: -90)
    color(0x52EAFF).setStroke()
    front.lineWidth = 21
    front.stroke()
    for x in [402, 443, 484] {
        color(0x94E6FF).setFill()
        box(CGFloat(x), 569, 22, 22, 11).fill()
    }
    let cursor = NSBezierPath()
    cursor.move(to: NSPoint(x: 521, y: 522))
    for (x, y) in [(807, 411), (690, 377), (796, 264), (739, 210), (634, 325), (588, 215)] {
        cursor.line(to: NSPoint(x: x, y: y))
    }
    cursor.close()
    cursor.lineJoinStyle = .round
    cursor.lineWidth = 29
    color(0x06163B).setStroke()
    cursor.stroke()
    NSColor.white.setFill()
    cursor.fill()
}

let folder = URL(fileURLWithPath: "build/AppHiLite.iconset", isDirectory: true)
try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
for size in [16, 32, 128, 256, 512] {
    for scale in 1...2 {
        let pixels = size * scale
        let image = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: pixels, pixelsHigh: pixels,
            bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
            colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: image)
        NSGraphicsContext.current!.cgContext.scaleBy(x: CGFloat(pixels) / 1024, y: CGFloat(pixels) / 1024)
        draw()
        NSGraphicsContext.restoreGraphicsState()
        let file = "icon_\(size)x\(size)" + (scale == 2 ? "@2x" : "") + ".png"
        try image.representation(using: .png, properties: [:])!.write(to: folder.appendingPathComponent(file))
    }
}
