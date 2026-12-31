import AppKit
import CoreText

private func rgb(_ value: Int) -> NSColor {
    NSColor(srgbRed: CGFloat((value >> 16) & 255) / 255,
            green: CGFloat((value >> 8) & 255) / 255,
            blue: CGFloat(value & 255) / 255, alpha: 1)
}

// Count calendar days, not 24-hour intervals. The time readout, in contrast,
// measures the actual number of seconds until local New Year.
struct Readout {
    let usage: YearUsage
    let elapsed: Int
    let days: Int
    let firstDay: Int
    let lengths: [Int]
    // A leap year starting on Sunday occupies 54 columns instead of 53.
    var gridX: CGFloat { days + firstDay > 53 * 7 ? 14 : 16 }
    let pulseStart: Date
    let percent: String

    init(_ now: Date, zone: TimeZone = .autoupdatingCurrent) {
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = zone
        usage = YearUsage(now: now, timeZone: zone)
        let start = usage.span.start
        days = calendar.range(of: .day, in: .year, for: start)!.count
        firstDay = (calendar.component(.weekday, from: start) + 5) % 7
        lengths = [31, days == 366 ? 29 : 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31]
        elapsed = now < start ? 0 : usage.msLeft == 0 ? days :
            (calendar.ordinality(of: .day, in: .year, for: now) ?? 1) - 1
        percent = YearUsage.percent(usage.annualLeft)
        pulseStart = usage.msLeft == 0 ? usage.span.end : calendar.startOfDay(for: now)
    }

    func clock(chinese: Bool) -> String {
        let s = (usage.msLeft + 999) / 1000
        let prefix = s < 86400 ? "" : String(s / 86400) + (chinese ? " 天 " : "d ")
        return prefix + String(format: "%02lld:%02lld:%02lld", s / 3600 % 24, s / 60 % 60, s % 60)
    }
}

final class WidgetView: NSView {
    static let small = NSSize(width: 324, height: 96)
    static let large = NSSize(width: 406, height: 199)
    private let atlas = DotAtlas()
    private var animation = DotMotion()
    private var uptime: TimeInterval = ProcessInfo.processInfo.systemUptime
    private var now = Date()
    private var sample = Readout(Date())
    var usage: YearUsage { sample.usage }
    private var age: TimeInterval { now.timeIntervalSince(sample.pulseStart) }
    private var sampledSecond: Int64?
    private let names = ["Jan", "Feb", "Mar", "Apr", "May", "Jun",
                         "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"]
    var dark = true
    var chinese = false
    var motion = true
    var hover: Int? { didSet { if oldValue != hover { needsDisplay = true } } }
    var zoom: CGFloat = 1
    var expanded: Bool { animation.expanded }
    var logicalSize: NSSize { expanded || animation.level > 0 ? Self.large : Self.small }
    override var isFlipped: Bool { true }

    private var bg: NSColor { rgb(dark ? 0x282828 : 0xffffff) }
    private var ink: NSColor { rgb(dark ? 0xdfdfdf : 0x1a1c1f) }
    private var muted: NSColor { (dark ? NSColor.white : ink).withAlphaComponent(0.7) }
    private var width: CGFloat { 214 + 82 * (1 - pow(1 - animation.level, 1.45)) }
    private var body: CGRect { CGRect(x: 96, y: 15, width: width, height: 66 + 104 * animation.level) }

    var transitioning: Bool { animation.moving }

    func toggle(at time: TimeInterval? = nil) {
        hover = nil
        animation.toggle(at: time ?? uptime, animated: motion)
    }

    func prepareNextLoop() {
        let (clip, frame) = pose
        if clip == .open || clip == .close || clip == .hop || (clip == .intro && frame >= 78) {
            atlas.prepare(expanded ? .watching : .idle)
        }
    }

    func replay() {
        motion = true
        animation.play(.intro, at: ProcessInfo.processInfo.systemUptime)
    }

    // Read the date on every frame, independently of the cached one-second text.
    private var celebrationMS: Int64 {
        guard motion, usage.msLeft == 0, age >= 0 else { return -1 }
        // Date can represent 680 ms as 679.99995 ms. Round only after arrival.
        return Int64((age * 1_000).rounded())
    }

    var pose: (DotClip, Int) {
        if let frame = NewYearShow.hopFrame(celebrationMS) { return (.hop, frame) }
        return animation.pose(at: uptime, animated: motion)
    }

    func update(now date: Date, time: TimeInterval, force: Bool = false) {
        let previous = animation.level
        animation.update(at: time, animated: motion)
        uptime = time
        let movedBack = date < now
        now = date
        let second = Int64(floor(date.timeIntervalSince1970))
        // The greeting ends between two whole seconds, so invalidate the
        // cached clock on that boundary as well as on a normal second tick.
        if force || movedBack || sampledSecond != second || date >= (usage.rollover ?? .distantFuture) {
            let previousUsage = usage
            let first = sampledSecond == nil
            sampledSecond = second
            sample = Readout(date)
            if previousUsage.year != usage.year { hover = nil }
            if usage.msLeft == 0 && (first || previousUsage.rollover != usage.rollover) {
                // Cancel an intro interrupted by midnight. Resume the appropriate
                // loop at its neutral frame on landing, without replaying the intro.
                animation.play(nil, at: time + max(0, Double(NewYearShow.landing) / 1_000 - age))
            }
            needsDisplay = true
        } else if previous != animation.level || (expanded && age >= 0 && age < 1) {
            needsDisplay = true
        } else {
            setNeedsDisplay(CGRect(x: 0, y: 0, width: 96 * zoom, height: 96 * zoom))
        }
    }

    func hitsBubble(_ p: NSPoint) -> Bool {
        body.contains(CGPoint(x: p.x / zoom, y: p.y / zoom))
    }

    func day(at p: NSPoint) -> Int? {
        guard expanded && animation.level == 1 else { return nil }
        let x = p.x / zoom - 96 - sample.gridX, y = p.y / zoom - 118
        guard x >= 0, x < 270, y >= 0, y < 35 else { return nil }
        let day = Int(x / 5) * 7 + Int(y / 5) - sample.firstDay
        return (0..<sample.days).contains(day) ? day : nil
    }

    @discardableResult
    private func label(_ g: CGContext, _ text: String, _ x: CGFloat, _ baseline: CGFloat,
                       _ size: CGFloat, _ color: NSColor, weight: NSFont.Weight = .regular,
                       align: NSTextAlignment = .left) -> CGFloat {
        let font = NSFont.monospacedDigitSystemFont(ofSize: size, weight: weight)
        let attributed = NSAttributedString(string: text, attributes: [.font: font, .foregroundColor: color])
        let line = CTLineCreateWithAttributedString(attributed as CFAttributedString)
        let span = CGFloat(CTLineGetTypographicBounds(line, nil, nil, nil))
        let left = x - (align == .center ? span / 2 : align == .right ? span : 0)
        g.textMatrix = CGAffineTransform(scaleX: 1, y: -1)
        g.textPosition = CGPoint(x: left, y: baseline)
        CTLineDraw(line, g)
        return left
    }

    override func draw(_ dirtyRect: NSRect) {
        guard let g = NSGraphicsContext.current?.cgContext else { return }
        g.saveGState()
        let oldMatrix = g.textMatrix
        defer { g.restoreGState(); g.textMatrix = oldMatrix }
        g.clear(dirtyRect)
        g.scaleBy(x: zoom, y: zoom)
        NewYearShow.draw(g, ms: celebrationMS, dark: dark, pixel: false)
        let (clip, index) = pose
        if let image = atlas.cell(clip, frame: index) {
            g.saveGState()
            g.translateBy(x: 0, y: 96)
            g.scaleBy(x: 1, y: -1)
            g.interpolationQuality = .high
            g.draw(image, in: CGRect(x: 0, y: 0, width: 96, height: 96))
            g.restoreGState()
        }
        g.translateBy(x: body.minX, y: body.minY)
        let rect = CGRect(origin: .zero, size: body.size)
        let bubble = CGPath(roundedRect: rect, cornerWidth: 17, cornerHeight: 17, transform: nil)
        g.saveGState()
        g.setShadow(offset: CGSize(width: 0, height: 4), blur: 10,
                    color: rgb(0x102139).withAlphaComponent(dark ? 0.24 : 0.13).cgColor)
        g.setFillColor(bg.cgColor)
        g.addPath(bubble)
        g.fillPath()
        g.restoreGState()
        g.setFillColor(bg.cgColor)
        g.move(to: CGPoint(x: 1, y: 24.5))
        g.addLine(to: CGPoint(x: -6.4, y: 31.8))
        g.addQuadCurve(to: CGPoint(x: -6.4, y: 34.2), control: CGPoint(x: -7.6, y: 33))
        g.addLine(to: CGPoint(x: 1, y: 41.5))
        g.fillPath()
        g.addPath(bubble)
        g.clip()
        drawHeader(g)
        if animation.level > 0.33 && dirtyRect.maxX > 96 * zoom { drawCalendar(g) }
    }

    private func drawHeader(_ g: CGContext) {
        let done = sample.usage.msLeft == 0
        if done {
            let blue = rgb(dark ? 0x65b5ff : 0x1674d9)
            label(g, String(usage.targetYear), 15, 24, 13, blue, weight: .semibold)
            NewYearShow.star(g, at: CGPoint(x: 57, y: 19.5), radius: 6, color: blue, pixel: false)
            label(g, chinese ? "新年快乐！" : NewYearShow.greeting, 15, 51, 18, ink, weight: .semibold)
        } else {
            label(g, (chinese ? "距离 " : "Until ") + String(usage.targetYear), 15, 24, 13, muted)
            label(g, sample.clock(chinese: chinese), 15, 51, 18, ink, weight: .medium)
        }
        let fraction = chinese ? "剩余 " + sample.percent : sample.percent + " left"
        let left = label(g, fraction, width - 14, 24, 13, ink, align: .right)
        let center = CGPoint(x: left - 13, y: 19.5)
        let hint = (dark ? NSColor.white : ink).withAlphaComponent(0.5)
        g.setStrokeColor(hint.cgColor)
        g.setLineWidth(1.1)
        g.strokeEllipse(in: CGRect(x: center.x - 5.8, y: center.y - 5.8, width: 11.6, height: 11.6))
        if sample.usage.annualLeft > 0 {
            g.setFillColor(ink.cgColor)
            g.move(to: center)
            g.addArc(center: center, radius: 4.2, startAngle: -.pi / 2,
                     endAngle: -.pi / 2 + CGFloat(sample.usage.annualLeft) * 2 * .pi, clockwise: false)
            g.fillPath()
        }
        g.saveGState()
        g.translateBy(x: width - 22, y: 46)
        g.rotate(by: animation.level * .pi / 2)
        g.setLineCap(.round)
        g.setLineJoin(.round)
        g.setStrokeColor((expanded ? ink : hint).cgColor)
        g.setLineWidth(1.3)
        g.move(to: CGPoint(x: -1.6, y: -3.6))
        g.addLine(to: CGPoint(x: 2, y: 0))
        g.addLine(to: CGPoint(x: -1.6, y: 3.6))
        g.strokePath()
        g.restoreGState()
    }

    private func caption() -> (String, String) {
        if var index = hover {
            let state = index < sample.elapsed ? 0 : index == sample.elapsed ? 1 : 2
            for month in 0..<12 {
                if index < sample.lengths[month] {
                    let name = chinese ? "\(month + 1)月\(index + 1)日" : "\(names[month]) \(index + 1)"
                    return (name, (chinese ? ["已过", "今天", "未来"] : ["Past", "Today", "Ahead"])[state])
                }
                index -= sample.lengths[month]
            }
        }
        let count = "\(sample.elapsed) / \(sample.days)"
        return (String(usage.year), chinese ? "已过 \(count) 天" : count + " days elapsed")
    }

    private func drawCalendar(_ g: CGContext) {
        g.setAlpha((animation.level - 0.33) / 0.67)
        g.translateBy(x: 0, y: -7 * (1 - animation.level))
        g.setFillColor((dark ? NSColor.white : ink).withAlphaComponent(0.08).cgColor)
        g.fill(CGRect(x: 15, y: 66, width: 266, height: 1))
        let info = caption()
        label(g, info.0, 16, 90, 12, ink, weight: .medium)
        label(g, info.1, 280, 90, 12, muted, align: .right)
        let past = rgb(dark ? 0x65b5ff : 0x339cff)
        let future = rgb(dark ? 0x494949 : 0xe3e7ec)
        let active = rgb(dark ? 0xacd9ff : 0x0285ff)
        func tile(_ index: Int) -> CGRect {
            let n = index + sample.firstDay
            return CGRect(x: sample.gridX + CGFloat(n / 7 * 5), y: CGFloat(103 + n % 7 * 5), width: 4, height: 4)
        }
        let pulse = motion && age >= 0 && age < 0.95 && sample.elapsed > 0
        for day in 0..<sample.days {
            let color = day < sample.elapsed ? past : day == sample.elapsed ? ink : future
            let fill = pulse && day == sample.elapsed - 1 ? active : color
            g.setFillColor(fill.cgColor)
            g.addPath(CGPath(roundedRect: tile(day), cornerWidth: 1.1, cornerHeight: 1.1, transform: nil))
            g.fillPath()
        }
        g.setLineWidth(1)
        for day in [sample.elapsed, hover ?? -1] where (0..<sample.days).contains(day) {
            g.setStrokeColor(bg.cgColor)
            g.stroke(tile(day).insetBy(dx: -0.5, dy: -0.5))
            g.setStrokeColor(ink.cgColor)
            let outline = tile(day).insetBy(dx: -1.5, dy: -1.5)
            g.addPath(CGPath(roundedRect: outline, cornerWidth: 2, cornerHeight: 2, transform: nil))
            g.strokePath()
        }
        if pulse {
            let t = CGFloat(age / 0.95)
            g.setStrokeColor(active.withAlphaComponent(1 - t).cgColor)
            let inset = -1 - t * 6
            g.strokeEllipse(in: tile(sample.elapsed - 1).insetBy(dx: inset, dy: inset))
        }
        for i in 0..<12 {
            let month = chinese ? "\(i + 1)月" : names[i]
            label(g, month, 24 + CGFloat(i) * 22.4, 153, 10, muted, align: .center)
        }
    }
}
