import AppKit

func check(_ ok: @autoclosure () -> Bool, _ message: String) {
    if !ok() {
        FileHandle.standardError.write(Data(("FAILED: " + message + "\n").utf8))
        exit(1)
    }
}

func calendarChecks() {
    var turn = DotMotion()
    turn.toggle(at: 1, animated: true)
    turn.update(at: 1.05, animated: true)
    let midway = turn.level
    check(turn.moving && midway > 0 && midway < 1, "Open in progress")
    turn.toggle(at: 1.05, animated: true)
    let reversed = turn.pose(at: 1.05, animated: true)
    check(reversed.0 == .close && reversed.1 > 0 && turn.level == midway, "Reverse without jumping")
    turn.update(at: 1.35, animated: true)
    check(!turn.moving && turn.level == 0, "Collapse complete")
    let utc = TimeZone(secondsFromGMT: 0)!
    let zero = Date(timeIntervalSince1970: 1798761600)
    func at(_ seconds: TimeInterval) -> YearUsage {
        return YearUsage(now: zero.addingTimeInterval(seconds), timeZone: utc)
    }
    check(at(-31536000).annualLeft == 1, "Year start")
    check(at(-15768000).annualLeft == 0.5, "Year midpoint")
    check(at(-0.5).timeText == "00d 00:00:01", "Last second")
    check(at(0).timeText == "00d 00:00:00", "Midnight")
    check(at(1).msSinceTarget == 1000 && at(1).annualLeft == 0 && at(1).dailyLeft == 0, "Year complete")
    check(YearUsage.percent(0.006438) == "0.64%" && YearUsage.percent(0.000001) == "<0.01%", "Percent label")
    let india = YearUsage(now: zero.addingTimeInterval(-19800), timeZone: TimeZone(identifier: "Asia/Kolkata")!)
    check(india.msLeft == 0 && india.zone == "UTC+05:30", "Local rollover")
    let ny = TimeZone(identifier: "America/New_York")!
    let summer = YearUsage(now: zero.addingTimeInterval(-15768000), timeZone: ny)
    check(summer.zone == "UTC-05:00" && summer.msLeft == 15786000000, "Target time zone offset")
    let spring = ISO8601DateFormatter().date(from: "2026-03-08T16:00:00Z")!
    check(abs(YearUsage(now: spring, timeZone: ny).dailyLeft - 12.0 / 23) < 1e-9, "Daylight saving time")
    check(Readout(spring, zone: ny).elapsed == 66, "Short day count")
    let fall = ISO8601DateFormatter().date(from: "2026-11-02T04:50:00Z")!
    check(Readout(fall, zone: ny).elapsed == 304, "Long day count")
    check(Readout(zero, zone: utc).elapsed == 365, "All days lit")
    let next = Readout(zero.addingTimeInterval(3.2), zone: utc)
    check(next.usage.targetYear == 2028 && next.days == 365 && next.elapsed == 0 && next.firstDay == 4,
          "The new calendar starts on Friday")
    let leapDay = ISO8601DateFormatter().date(from: "2028-02-29T12:00:00Z")!
    let leap = Readout(leapDay, zone: utc)
    check(leap.elapsed == 59 && leap.days == 366 && leap.lengths[1] == 29 && leap.firstDay == 5,
          "February 29 belongs to the leap year grid")
    let following = ISO8601DateFormatter().date(from: "2029-01-01T00:00:00Z")!
    check(Readout(following, zone: utc).elapsed == 366 &&
          Readout(following.addingTimeInterval(4), zone: utc).usage.targetYear == 2030,
          "All leap year cells light up before the next countdown")
    let last = Readout(zero.addingTimeInterval(-0.5), zone: utc)
    check(last.clock(chinese: false) == "00:00:01" && last.percent == "<0.01%", "Last moment")
    check(last.elapsed == 364, "One cell remains")
    check(Readout(zero.addingTimeInterval(-31536000), zone: utc).elapsed == 0, "Empty grid")
}

@MainActor
func previewChecks(_ output: URL) throws {
    try FileManager.default.createDirectory(at: output, withIntermediateDirectories: true)
    let atlas = DotAtlas()
    for clip in DotClip.allCases {
        check(atlas.cell(clip, frame: 0)?.width == 192, clip.rawValue + " first frame")
        check(atlas.cell(clip, frame: clip.frames - 1)?.height == 192, clip.rawValue + " last frame")
    }
    let rect = NSRect(origin: .zero, size: WidgetView.small)
    let window = NSWindow(contentRect: rect, styleMask: .borderless, backing: .buffered, defer: false)
    window.isOpaque = false
    window.backgroundColor = .clear
    let view = WidgetView(frame: rect)
    window.contentView = view
    check(view.hitsBubble(NSPoint(x: 192, y: 45)), "Bubble target")
    check(!view.hitsBubble(NSPoint(x: 45, y: 45)), "Drag area")
    let sample = ISO8601DateFormatter().date(from: "2026-10-12T15:34:16Z")!
    let time = ProcessInfo.processInfo.systemUptime + 4.25
    view.update(now: sample, time: time)
    func snapshot(_ name: String) throws -> Data {
        let size = view.logicalSize
        window.setContentSize(size)
        view.setFrameSize(size)
        view.needsDisplay = true
        let bitmap = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: Int(size.width * 2),
            pixelsHigh: Int(size.height * 2), bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true,
            isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
        bitmap.size = size
        view.cacheDisplay(in: view.bounds, to: bitmap)
        let data = bitmap.representation(using: .png, properties: [:])!
        check(data.count > 6000, "Empty render " + name)
        try data.write(to: output.appendingPathComponent(name + ".png"))
        return data
    }
    let first = try snapshot("macos")
    view.toggle()
    view.update(now: sample, time: time + 0.1)
    check(view.expanded && view.logicalSize == WidgetView.large, "Expanded layout")
    view.update(now: sample, time: time + 0.76)
    check(view.day(at: NSPoint(x: 114, y: 135)) == 0, "First tile")
    check(view.day(at: NSPoint(x: 374, y: 135)) == 364, "Last tile")
    check(view.day(at: NSPoint(x: 114, y: 120)) == nil, "Blank before January 1")
    let expanded = try snapshot("macos-expanded")
    check(first != expanded, "Expansion")
    view.dark = false
    view.chinese = true
    let light = try snapshot("macos-light")
    check(light != expanded, "Language and light mode")
    let midnight = Date(timeIntervalSince1970: 1798761600)
    func advance(_ seconds: TimeInterval) {
        view.update(now: midnight.addingTimeInterval(seconds), time: time + 5 + seconds)
    }
    check(NewYearShow.hopFrame(-1) == nil && NewYearShow.hopFrame(1_130) == nil &&
          NewYearShow.hopFrame(1_129) == 15, "Hop interval")
    advance(-0.001)
    check(view.pose.0 != .hop, "No early celebration")
    advance(0.22)
    check(view.pose.0 == .hop && view.pose.1 == 0, "Neutral anticipation")
    advance(0.680)
    check(view.pose.0 == .hop && view.pose.1 == 7, "Jump at the shared peak")
    _ = try snapshot("macos-midnight")
    advance(1.12)
    check(view.pose.0 == .hop && view.pose.1 == 15, "Hop crosses the second clock tick")
    advance(1.14)
    check(view.pose.0 == .watching, "Return to the calendar after the hop")
    let justOpened = WidgetView(frame: rect)
    let start = ProcessInfo.processInfo.systemUptime
    justOpened.update(now: midnight.addingTimeInterval(0.84), time: start)
    check(justOpened.pose.0 == .hop && justOpened.pose.1 == 10, "Join the celebration in progress")
    justOpened.update(now: midnight.addingTimeInterval(1.34), time: start + 0.5)
    check(justOpened.pose.0 == .idle, "Do not resume an interrupted intro")
    view.motion = false
    advance(0.680)
    check(view.pose.0 == .watching, "Reduced motion skips the hop")
    advance(3.199)
    view.hover = 364
    check(view.usage.targetYear == 2027 && view.usage.msLeft == 0, "Hold the final greeting frame")
    advance(3.2)
    check(view.usage.targetYear == 2028 && view.hover == nil && view.usage.msLeft > 0, "Refresh within the same second")
    check(view.day(at: NSPoint(x: 114, y: 140)) == 0 && view.day(at: NSPoint(x: 114, y: 135)) == nil,
          "Hit test the new year's first tile")
    _ = try snapshot("macos-rollover")
    let sunday = ISO8601DateFormatter().date(from: "2040-01-02T00:00:00Z")!
    view.update(now: sunday, time: time + 10)
    check(view.day(at: NSPoint(x: 112, y: 150)) == 0 && view.day(at: NSPoint(x: 377, y: 120)) == 365,
          "Leap years starting on Sunday use 54 columns")
    view.toggle()
    check(view.logicalSize == WidgetView.small, "Instant collapse")
}

@main
struct CountdownApp {
    @MainActor
    static func main() throws {
        let app = NSApplication.shared
        app.setActivationPolicy(.accessory)
        let args = CommandLine.arguments
        if args.count > 1 && args[1] == "--self-test" {
            calendarChecks()
            checkDesktopPanel()
            let path = args.count > 2 ? args[2] : NSTemporaryDirectory()
            try previewChecks(URL(fileURLWithPath: path, isDirectory: true))
            print("Calendar, animation assets, controls and offscreen rendering passed.")
            exit(0)
        }
        let host = WidgetHost()
        app.delegate = host
        if args.contains("--smoke-test") {
            DispatchQueue.main.asyncAfter(deadline: .now() + 2) {
                check(app.windows.contains { $0.isVisible && $0.frame.width >= 250 && $0.frame.height >= 75 },
                      "Desktop widget did not appear")
                print("Desktop panel opened.")
                exit(0)
            }
        }
        withExtendedLifetime(host) { app.run() }
    }
}
