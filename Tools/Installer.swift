// Draw the Finder backdrop at both resolutions. Finder supplies the draggable icons.
import AppKit

let width = 600
let height = 360

func draw(_ version: String) {
    func rgb(_ red: CGFloat, _ green: CGFloat, _ blue: CGFloat) -> NSColor {
        NSColor(srgbRed: red / 255, green: green / 255, blue: blue / 255, alpha: 1)
    }
    func label(_ text: String, y: CGFloat, size: CGFloat, weight: NSFont.Weight, color: NSColor) {
        let line = NSAttributedString(string: text, attributes: [
            .font: NSFont.systemFont(ofSize: size, weight: weight),
            .foregroundColor: color
        ])
        line.draw(at: CGPoint(x: (CGFloat(width) - line.size().width) / 2, y: y))
    }
    let navy = rgb(15, 32, 69)
    let blue = rgb(0, 92, 253)
    NSGradient(starting: rgb(251, 253, 255), ending: rgb(210, 228, 255))!
        .draw(in: CGRect(x: 0, y: 0, width: width, height: height), angle: -90)
    label("AppHiLite   ·   Beta " + version, y: 301, size: 27, weight: .bold, color: navy)
    label("Drag AppHiLite into Applications.", y: 270, size: 17, weight: .medium, color: navy)

    let arrow = NSBezierPath()
    arrow.lineCapStyle = .round
    arrow.lineJoinStyle = .round
    arrow.lineWidth = 7
    arrow.move(to: CGPoint(x: 258, y: 180))
    arrow.line(to: CGPoint(x: 342, y: 180))
    arrow.move(to: CGPoint(x: 321, y: 201))
    arrow.line(to: CGPoint(x: 342, y: 180))
    arrow.line(to: CGPoint(x: 321, y: 159))
    blue.setStroke()
    arrow.stroke()

    label("Open the app from Applications and allow Accessibility access.",
          y: 28, size: 14, weight: .medium, color: rgb(49, 76, 121))
}

let output = URL(fileURLWithPath: CommandLine.arguments[1], isDirectory: true)
for scale in 1...2 {
    let bitmap = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: width * scale,
        pixelsHigh: height * scale, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true,
        isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: bitmap)
    NSGraphicsContext.current!.cgContext.scaleBy(x: CGFloat(scale), y: CGFloat(scale))
    draw(CommandLine.arguments[2])
    NSGraphicsContext.restoreGraphicsState()
    let file = scale == 1 ? "install.png" : "install@2x.png"
    try bitmap.representation(using: .png, properties: [:])!.write(to: output.appendingPathComponent(file))
}
