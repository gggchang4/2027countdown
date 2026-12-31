import AppKit
import CoreText
import ImageIO

// The atlas is shared with the Windows renderer. Each list in Clawd.txt holds
// the first cell, clip length and change points on a 24 Hz timeline.
private final class ClawdAtlas {
    private let sheet: CGImage
    private let walk: [Int]
    private let inspect: [Int]
    private let jump: [Int]
    private var lastIndex = -1
    private var lastDark = false
    private var lastCell: CGImage?

    init?(bundle: Bundle = .main) {
        let options = [kCGImageSourceShouldCacheImmediately: true] as CFDictionary
        guard let png = bundle.url(forResource: "Clawd", withExtension: "png"),
              let txt = bundle.url(forResource: "Clawd", withExtension: "txt"),
              let source = CGImageSourceCreateWithURL(png as CFURL, nil),
              let image = CGImageSourceCreateImageAtIndex(source, 0, options),
              let table = try? String(contentsOf: txt, encoding: .utf8),
              image.width == 16 * 88, image.height % 60 == 0 else { return nil }
        let capacity = image.height / 60 * 16
        var tracks = [String: [Int]]()
        for row in table.split(whereSeparator: { $0.isNewline }) {
            let fields = row.split(whereSeparator: { $0.isWhitespace })
            let values = fields.dropFirst().compactMap { Int($0) }
            guard fields.count == values.count + 1, values.count >= 3,
                  values[0] >= 0, values[0] <= capacity - (values.count - 2),
                  (1...624).contains(values[1]), values[2] == 0 else { return nil }
            var clip = [Int]()
            for i in 2..<values.count {
                let end = i + 1 == values.count ? values[1] : values[i + 1]
                guard values[i] < end, end <= values[1] else { return nil }
                clip.append(contentsOf: repeatElement(values[0] + i - 2, count: end - values[i]))
            }
            tracks[String(fields[0])] = clip
        }
        guard let loop = tracks["loop"], let lens = tracks["inspect"], let leap = tracks["jump"],
              loop.count == 624, lens.count == 240, leap.count == 42 else { return nil }
        sheet = image
        walk = loop
        inspect = lens
        jump = leap
    }

    private func index(delta: Int64, motion: Bool) -> Int {
        if !motion { return inspect[0] }
        if delta >= 0 { return jump[Int(min(delta, 1_749) * 24 / 1_000)] }
        if delta >= -10_000 { return inspect[Int((delta + 10_000) * 24 / 1_000)] }
        // Put the feet in the matching pose when the final ten seconds start.
        let phase = ((delta + 22_125) % 26_000 + 26_000) % 26_000
        return walk[Int(phase * 24 / 1_000)]
    }

    // Lift the hat and lens against the dark terminal. Only convert one
    // 88 × 60 cell at a time and reuse it while the pose is held.
    private func nightCell(_ cell: CGImage) -> CGImage {
        let format = CGImageAlphaInfo.premultipliedLast.rawValue | CGBitmapInfo.byteOrder32Big.rawValue
        guard let space = CGColorSpace(name: CGColorSpace.sRGB),
              let bitmap = CGContext(data: nil, width: 88, height: 60, bitsPerComponent: 8,
                                     bytesPerRow: 88 * 4, space: space, bitmapInfo: format),
              let p = bitmap.data?.assumingMemoryBound(to: UInt8.self) else { return cell }
        bitmap.draw(cell, in: CGRect(x: 0, y: 0, width: 88, height: 60))
        for i in stride(from: 0, to: 88 * 60 * 4, by: 4) {
            switch (p[i], p[i + 1], p[i + 2]) {
            case (20, 20, 19): p[i] = 83; p[i + 1] = 83; p[i + 2] = 89
            case (62, 56, 125): p[i] = 146; p[i + 1] = 136; p[i + 2] = 225
            default: break
            }
        }
        return bitmap.makeImage() ?? cell
    }

    func draw(_ context: CGContext, delta: Int64, motion: Bool, dark: Bool, offset: CGFloat) {
        let frame = index(delta: delta, motion: motion)
        if frame != lastIndex || dark != lastDark {
            let rect = CGRect(x: CGFloat(frame % 16 * 88), y: CGFloat(frame / 16 * 60),
                              width: 88, height: 60)
            guard let cell = sheet.cropping(to: rect) else { return }
            lastCell = dark ? nightCell(cell) : cell
            lastIndex = frame
            lastDark = dark
        }
        guard let cell = lastCell else { return }
        context.saveGState()
        context.interpolationQuality = .none
        context.translateBy(x: 39, y: 129 + offset)
        context.scaleBy(x: 1, y: -1)
        context.draw(cell, in: CGRect(x: 0, y: 0, width: 88, height: 60))
        context.restoreGState()
    }
}

private func rgb(_ value: Int) -> NSColor {
    NSColor(srgbRed: CGFloat((value >> 16) & 255) / 255,
            green: CGFloat((value >> 8) & 255) / 255,
            blue: CGFloat(value & 255) / 255, alpha: 1)
}

class WidgetView: NSView {
    enum Hit: Equatable { case none, status, config, usage, details }

    var dark = true
    var transparent = false
    var expanded = false
    var showStatus = false
    var motion = true
    var zoom: CGFloat = 1
    private(set) var usage = YearUsage(now: Date())
    var now = Date() { didSet { usage = YearUsage(now: now) } }
    var clockState = "System time"
    var hover: Hit = .none
    override var isFlipped: Bool { true }
    // Grow the native backing store before a reveal and shrink it only
    // after the closing frame. Keep glyphs and pixel art at their real size.
    private var targetExtra: CGFloat { expanded && !showStatus ? 144 : 0 }
    private var targetStatus: CGFloat { showStatus ? 1 : 0 }
    private var transition: (start: TimeInterval, extra: CGFloat, status: CGFloat)?
    private var progress: CGFloat = 1
    var transitioning: Bool { transition != nil }
    var logicalHeight: CGFloat { targetExtra > 0 || extra > 0 ? 354 : 210 }
    var drawnHeight: CGFloat { 210 + extra }

    private func interpolate(_ initial: CGFloat?, _ target: CGFloat) -> CGFloat {
        guard let initial = initial else { return target }
        return initial + (target - initial) * progress
    }

    private var extra: CGFloat { interpolate(transition?.extra, targetExtra) }
    private var statusMix: CGFloat { interpolate(transition?.status, targetStatus) }

    func select(_ action: Hit, at time: TimeInterval) {
        let height = extra, status = statusMix
        switch action {
        case .status: showStatus = true
        case .usage: showStatus = false
        case .details:
            expanded = showStatus || !expanded
            showStatus = false
        default: return
        }
        hover = .none
        transition = nil
        if motion && (height != targetExtra || status != targetStatus) {
            transition = (time, height, status)
            progress = 0
        }
    }

    func advance(at time: TimeInterval) {
        guard let origin = transition else { return }
        let duration: TimeInterval = origin.extra == targetExtra ? 0.17 : 0.26
        let t = CGFloat(max(0, min(1, (time - origin.start) / duration)))
        progress = t * t * (3 - 2 * t)
        if !motion || t >= 1 { transition = nil }
    }

    private let atlas = ClawdAtlas()
    var assetsLoaded: Bool { atlas != nil }
    private let tabs: [(name: String, x: CGFloat, hit: Hit)] = [
        ("Status", 268, .status), ("Config", 350, .config), ("Usage", 433, .usage)
    ]
    private var selected: Hit { showStatus ? .status : .usage }
    private var ink: NSColor { rgb(dark ? 0xe3e3e5 : 0x141413) }
    private var strong: NSColor { dark ? rgb(0xfafafa) : ink }
    private var soft: NSColor {
        if transparent { return (dark ? NSColor.white : ink).withAlphaComponent(0.88) }
        return rgb(dark ? 0x9e9ea0 : 0x73726c)
    }
    private var accent: NSColor { rgb(dark ? 0xe28b6a : 0xb64f2d) }
    private var violet: NSColor { rgb(dark ? 0xb1b9f9 : 0x5059aa) }

    func hit(_ point: NSPoint) -> Hit {
        let x = point.x / zoom, y = point.y / zoom
        if y >= 50 && y < 79 {
            for tab in tabs where tab.hit != selected {
                if x >= tab.x - 12 && x < tab.x + CGFloat(tab.name.count) * 8.4 + 12 { return tab.hit }
            }
        }
        if !showStatus && ((x >= 166 && x < 493 && y >= 86 && y < 151 + extra) ||
                            (x >= 9 && x < 101 && y >= 174 + extra && y < 202 + extra)) {
            return .details
        }
        return .none
    }

    // Core Text draws against the specified baseline. The local inversion
    // keeps text upright in the top-down, flipped NSView.
    private func text(_ g: CGContext, _ value: String, _ x: CGFloat, _ baseline: CGFloat,
                      _ size: CGFloat, _ color: NSColor, bold: Bool = false,
                      align: NSTextAlignment = .left) {
        let font = NSFont(name: bold ? "Menlo-Bold" : "Menlo-Regular", size: size)
            ?? NSFont.monospacedSystemFont(ofSize: size, weight: bold ? .bold : .regular)
        let string = NSAttributedString(string: value, attributes: [.font: font, .foregroundColor: color])
        let line = CTLineCreateWithAttributedString(string as CFAttributedString)
        let width = CGFloat(CTLineGetTypographicBounds(line, nil, nil, nil))
        let origin = x - (align == .center ? width / 2 : align == .right ? width : 0)
        g.textMatrix = CGAffineTransform(scaleX: 1, y: -1)
        g.textPosition = CGPoint(x: origin, y: baseline)
        CTLineDraw(line, g)
    }

    // Start the new loop in Clawd's centered landing pose and end in the
    // matching pose for the final ten seconds. Spread the partial loop over
    // the full year so a restart or wake always samples the same position.
    var mascotTime: Int64 {
        let delta = usage.msSinceTarget - usage.msLeft
        guard usage.year >= 2027, delta < -10_000 else { return delta }
        let length = Int64(usage.span.duration * 1_000) - NewYearShow.duration - 10_000
        return delta - (delta + 10_000) * (length % 26_000) / length
    }

    override func draw(_ dirtyRect: NSRect) {
        guard let g = NSGraphicsContext.current?.cgContext else { return }
        g.saveGState()
        let oldMatrix = g.textMatrix
        defer { g.restoreGState(); g.textMatrix = oldMatrix }
        g.clear(dirtyRect)
        g.scaleBy(x: zoom, y: zoom)
        let u = usage
        let arrived = u.msLeft == 0
        drawShell(g, targetYear: u.targetYear)
        text(g, arrived ? NewYearShow.greeting : "Welcome back!", 83, (arrived ? 65 : 69) + extra / 2,
             arrived ? 13 : 14, strong, bold: true, align: .center)
        if arrived && motion {
            NewYearShow.draw(g, ms: u.msSinceTarget, dark: dark, pixel: true, offset: extra / 2)
        }
        atlas?.draw(g, delta: mascotTime, motion: motion, dark: dark, offset: extra / 2)
        if arrived {
            text(g, String(u.targetYear), 83, 146 + extra / 2, 15, accent, bold: true, align: .center)
            for x: CGFloat in [53, 113] {
                NewYearShow.star(g, at: CGPoint(x: x, y: 141 + extra / 2),
                                 radius: 4, color: accent, pixel: true)
            }
        } else {
            text(g, u.timeText, 83, 146 + extra / 2, 14, ink, align: .center)
        }
        drawPanel(g, u, arrived)
        drawFooter(g, arrived)
    }

    private func drawShell(_ g: CGContext, targetYear: Int) {
        if !transparent {
            let rect = CGRect(x: 0.5, y: 0.5, width: 511, height: drawnHeight - 1)
            let path = CGPath(roundedRect: rect, cornerWidth: 10, cornerHeight: 10, transform: nil)
            g.saveGState()
            g.addPath(path)
            g.clip()
            g.setFillColor(rgb(dark ? 0x1e1e1f : 0xfaf9f5).cgColor)
            g.fill(rect)
            let colors = [rgb(dark ? 0x303034 : 0xf4f3f2).cgColor, rgb(dark ? 0x29292d : 0xecebe9).cgColor]
            if let gradient = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB),
                                         colors: colors as CFArray, locations: nil) {
                g.drawLinearGradient(gradient, start: .zero, end: CGPoint(x: 0, y: 27), options: [])
            }
            g.restoreGState()
            g.setStrokeColor((dark ? NSColor.white : NSColor.black).withAlphaComponent(dark ? 0.18 : 0.11).cgColor)
            g.addPath(path)
            g.strokePath()
        }
        for (i, color) in [0xff5f57, 0xfebc2e, 0x28c840].enumerated() {
            g.setFillColor(rgb(color).cgColor)
            g.fillEllipse(in: CGRect(x: CGFloat(12 + i * 16), y: 9, width: 9, height: 9))
        }
        text(g, "✳︎", 67.6, 18, 12, soft, align: .center)
        text(g, "Terminal", 78.4, 18, 12, soft)
        let bottom: CGFloat = 161 + extra
        let border = transparent ? accent : rgb(dark ? 0x995e49 : 0xc28266)
        g.setStrokeColor(border.cgColor)
        g.move(to: CGPoint(x: 27, y: 41))
        g.addLine(to: CGPoint(x: 14, y: 41))
        g.addQuadCurve(to: CGPoint(x: 10, y: 45), control: CGPoint(x: 10, y: 41))
        g.addLine(to: CGPoint(x: 10, y: bottom - 4))
        g.addQuadCurve(to: CGPoint(x: 14, y: bottom), control: CGPoint(x: 10, y: bottom))
        g.addLine(to: CGPoint(x: 498, y: bottom))
        g.addQuadCurve(to: CGPoint(x: 502, y: bottom - 4), control: CGPoint(x: 502, y: bottom))
        g.addLine(to: CGPoint(x: 502, y: 45))
        g.addQuadCurve(to: CGPoint(x: 498, y: 41), control: CGPoint(x: 502, y: 41))
        g.addLine(to: CGPoint(x: 159, y: 41))
        g.strokePath()
        g.setStrokeColor((transparent ? border : rgb(dark ? 0x59433a : 0xdcc5b9)).cgColor)
        g.move(to: CGPoint(x: 155, y: 48))
        g.addLine(to: CGPoint(x: 155, y: bottom - 7))
        g.strokePath()
        text(g, "Countdown", 34, 46, 14, accent)
        text(g, String(targetYear), 118, 46, 14, soft)
    }

    private func drawPanel(_ g: CGContext, _ u: YearUsage, _ arrived: Bool) {
        text(g, "Settings:", 171, 69, 14, violet, bold: true)
        for tab in tabs {
            let active = tab.hit == selected
            if active || hover == tab.hit {
                g.setFillColor(violet.withAlphaComponent(active ? 1 : dark ? 0.17 : 0.125).cgColor)
                g.fill(CGRect(x: tab.x - 8, y: 55, width: CGFloat(tab.name.count) * 8.4 + 16, height: 19))
            }
            let color = active ? (dark ? rgb(0x0b0b10) : NSColor.white) : strong
            text(g, tab.name, tab.x, 69, 14, color, bold: active)
        }
        // Move each set of labels in its own part of the panel so that the
        // outgoing text never shows through the incoming content.
        let width: CGFloat = 335
        let shift = (statusMix * width).rounded()
        let clip = CGRect(x: 162, y: 80, width: width, height: 72 + extra)
        if shift > 0 {
            g.saveGState()
            g.clip(to: clip)
            g.translateBy(x: shift - width, y: 0)
            text(g, arrived ? "Countdown complete" : "Countdown to \(u.targetYear)", 171, 103, 14, strong, bold: true)
            text(g, "Target   Jan 1, \(u.targetYear) 00:00 (\(u.zone))", 171, 124, 13, ink)
            text(g, "Clock    " + clockState, 171, 145, 13, soft)
            g.restoreGState()
        }
        guard shift < width else { return }
        g.saveGState()
        defer { g.restoreGState() }
        g.clip(to: clip)
        g.translateBy(x: shift, y: 0)
        let prefix = arrived ? "Ended " : "Resets "
        row(g, 103, arrived ? "\(u.year) complete" : "Current year (\(u.year))", u.annualLeft,
            prefix + "Jan 1, \(u.targetYear) at 00:00 (\(u.zone))")
        if extra > 0 {
            row(g, 175, arrived ? "\(u.monthName) \(u.year)" : "Current month (\(u.monthName))", u.monthlyLeft,
                prefix + u.nextMonth + " at 00:00")
            row(g, 247, arrived ? "\(u.dayLabel), \(u.year)" : "Current day (\(u.dayLabel))", u.dailyLeft,
                prefix + u.nextDay + " at 00:00")
        }
    }

    private func row(_ g: CGContext, _ y: CGFloat, _ title: String, _ fraction: Double, _ reset: String) {
        text(g, title, 171, y, 14, strong, bold: true)
        let track = rgb(dark ? 0x505370 : 0xd8daf1)
        let scale = abs(g.ctm.a)
        let left = (171 * scale).rounded()
        let width = (379 * scale).rounded() - left
        let top = ((y + 7) * scale).rounded()
        let height = ((y + 22) * scale).rounded() - top
        func fill(_ start: CGFloat, _ length: CGFloat, _ color: NSColor) {
            g.setFillColor(color.cgColor)
            g.fill(CGRect(x: (left + start) / scale, y: top / scale, width: length / scale, height: height / scale))
        }
        g.saveGState()
        g.setShouldAntialias(false)
        fill(0, width, track)
        if fraction > 0 {
            let lit = min(width, max(1, (width * CGFloat(fraction)).rounded()))
            fill(0, lit, violet)
            for i in 1..<26 {
                let seam = (CGFloat(i * 8) * scale).rounded()
                if seam >= lit { break }
                fill(seam, 1, track.withAlphaComponent(0.17))
            }
        }
        g.restoreGState()
        text(g, YearUsage.percent(fraction) + " left", 483, y + 19, 13.5, strong, align: .right)
        text(g, reset, 171, y + 42, 13.3, soft)
    }

    private func drawFooter(_ g: CGContext, _ arrived: Bool) {
        let rule = transparent ? ink.withAlphaComponent(0.63) : rgb(dark ? 0x515156 : 0xc9c8c5)
        g.setStrokeColor(rule.cgColor)
        for y in [173 + extra, 202 + extra] {
            g.move(to: CGPoint(x: 9, y: y))
            g.addLine(to: CGPoint(x: 503, y: y))
        }
        g.strokePath()
        let y: CGFloat = 188 + extra
        g.setFillColor(strong.cgColor)
        g.move(to: CGPoint(x: 14, y: y - 5.5))
        g.addLine(to: CGPoint(x: 17.8, y: y - 5.5))
        g.addLine(to: CGPoint(x: 22.5, y: y))
        g.addLine(to: CGPoint(x: 17.8, y: y + 5.5))
        g.addLine(to: CGPoint(x: 14, y: y + 5.5))
        g.addLine(to: CGPoint(x: 18.6, y: y))
        g.fillPath()
        let statusVisible = statusMix >= 0.5
        text(g, statusVisible ? "/status" : "/usage", 30, y + 5, 15, strong)
        let caret: CGFloat = statusVisible ? 95 : 86
        let ms = max(0, Int(now.timeIntervalSinceReferenceDate * 1_000))
        if !transitioning && !showStatus && hover == .details {
            text(g, expanded ? "(click to collapse)" : "(click to expand)", caret + 20, y + 4, 12.5, soft)
        }
        if arrived {
            text(g, "✓", 452, y + 5, 16, accent, align: .center)
            text(g, "Done", 496, y + 5, 13, ink, align: .right)
            return
        }
        if motion {
            let phase = (ms + 250) % 1000 - 250
            let opacity = max(0, min(1, 0.5 + CGFloat(min(phase, 500 - phase)) / 160))
            g.setFillColor(ink.withAlphaComponent(opacity * abs(1 - 2 * statusMix)).cgColor)
            g.fill(CGRect(x: caret, y: y - 8, width: 8, height: 15))
        }
        let phase = (ms / 120) % 10
        let symbols = ["·", "✢", "✳︎", "✶", "✻", "✽"]
        let mark = symbols[motion ? min(phase, 10 - phase) : 4]
        let title = "Counting down…"
        let start = 496 - CGFloat(title.count) * 7.8
        text(g, mark, start - 13, y + 5, 16, accent, align: .center)
        let base = transparent ? ink : rgb(dark ? 0xbabac0 : 0x646469)
        let glow = rgb(dark ? 0xffbc99 : 0xa84221)
        let sweep = Double(title.count + 3) - Double(ms % 4_000) / 200
        for (i, c) in title.enumerated() where c != " " {
            let d = abs(Double(i) + 0.5 - sweep) / 3
            let mix = motion && d < 1 ? 0.5 + 0.5 * cos(d * Double.pi) : 0
            let color = base.blended(withFraction: CGFloat(mix), of: glow) ?? base
            text(g, String(c), start + CGFloat(i) * 7.8, y + 5, 13, color)
        }
    }
}
