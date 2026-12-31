import AppKit

func check(_ ok: @autoclosure () -> Bool, _ message: String) {
    if !ok() {
        FileHandle.standardError.write(Data(("FAILED: " + message + "\n").utf8))
        exit(1)
    }
}

func calendarChecks() {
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
    let rollover = Double(NewYearShow.duration) / 1_000
    check(at(rollover - 0.001).targetYear == 2027 && at(rollover - 0.001).msLeft == 0, "Hold the last greeting frame")
    check(at(3).nextTick(after: zero.addingTimeInterval(3)) == zero.addingTimeInterval(rollover), "Static rollover tick")
    let resumed = at(rollover)
    check(resumed.year == 2027 && resumed.targetYear == 2028 && resumed.msLeft == 31_536_000_000 - NewYearShow.duration,
          "Next countdown uses the original January 1 boundary")
    check(resumed.annualLeft < 1 && resumed.annualLeft > 0.9999 && resumed.monthName == "January" &&
          resumed.dayLabel == "Jan 1" && resumed.nextMonth == "Feb 1" && resumed.nextDay == "Jan 2",
          "New year, month and day reset together")
    check(at(31_536_001).targetYear == 2028 && at(31_536_001).msSinceTarget == 1_000, "Greeting repeats annually")
    check(at(31_536_004).targetYear == 2029 && at(31_536_004).msLeft == 366 * 86_400_000 - 4_000, "Leap year")
    check(YearUsage.percent(0.006438) == "0.64%" && YearUsage.percent(0.000001) == "<0.01%", "Percent label")
    let india = YearUsage(now: zero.addingTimeInterval(-19800), timeZone: TimeZone(identifier: "Asia/Kolkata")!)
    check(india.msLeft == 0 && india.zone == "UTC+05:30", "Local rollover")
    let after = YearUsage(now: zero.addingTimeInterval(-19_796), timeZone: TimeZone(identifier: "Asia/Kolkata")!)
    check(after.targetYear == 2028 && after.msLeft == 31_535_996_000, "Local rollover before UTC midnight")
    let ny = TimeZone(identifier: "America/New_York")!
    let summer = YearUsage(now: zero.addingTimeInterval(-15768000), timeZone: ny)
    check(summer.zone == "UTC-05:00" && summer.msLeft == 15786000000, "Target time zone offset")
    let spring = ISO8601DateFormatter().date(from: "2026-03-08T16:00:00Z")!
    check(abs(YearUsage(now: spring, timeZone: ny).dailyLeft - 12.0 / 23) < 1e-9, "Daylight saving time")
}

@MainActor
func previewChecks(_ output: URL) throws {
    try FileManager.default.createDirectory(at: output, withIntermediateDirectories: true)
    let window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 512, height: 210),
                          styleMask: .borderless, backing: .buffered, defer: false)
    window.isOpaque = false
    window.backgroundColor = .clear
    let view = WidgetView(frame: NSRect(x: 0, y: 0, width: 512, height: 210))
    window.contentView = view
    check(view.assetsLoaded, "Embedded animation atlas")
    check(view.hit(NSPoint(x: 295, y: 65)) == .status, "Status tab")
    check(view.hit(NSPoint(x: 250, y: 117)) == .details, "Usage bar")
    let sample = ISO8601DateFormatter().date(from: "2026-10-12T15:34:16Z")!
    view.now = sample
    func snapshot(_ name: String? = nil) throws -> Data {
        let size = NSSize(width: 512, height: view.logicalHeight)
        window.setContentSize(size)
        view.setFrameSize(size)
        view.needsDisplay = true
        let bitmap = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: Int(size.width * 2),
            pixelsHigh: Int(size.height * 2), bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true,
            isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
        bitmap.size = size
        view.cacheDisplay(in: view.bounds, to: bitmap)
        let data = bitmap.representation(using: .png, properties: [:])!
        check(data.count > 6000, "Empty render " + (name ?? "self-test"))
        if let name = name { try data.write(to: output.appendingPathComponent(name + ".png")) }
        return data
    }
    let first = try snapshot("macos")
    view.select(.details, at: 0)
    check(view.logicalHeight == 354 && view.drawnHeight == 210, "Expansion starts without stretching")
    view.advance(at: 0.13)
    let midway = view.drawnHeight
    check(midway > 210 && midway < 354, "Partial reveal")
    view.select(.details, at: 0.13)
    check(view.logicalHeight == 354 && view.drawnHeight == midway, "Reverse without jumping")
    view.advance(at: 0.5)
    check(!view.transitioning && view.logicalHeight == 210, "Release expanded backing after collapse")
    view.select(.details, at: 1)
    view.advance(at: 1.3)
    check(view.logicalHeight == 354, "Expanded layout")
    _ = try snapshot("macos-expanded")
    view.select(.status, at: 2)
    view.advance(at: 2.3)
    check(view.logicalHeight == 210, "Status layout")
    let status = try snapshot("macos-status")
    check(first != status, "Switching tabs")
    view.showStatus = false
    view.expanded = false
    view.dark = false
    _ = try snapshot("macos-light")
    view.dark = true
    let midnight = Date(timeIntervalSince1970: 1798761600)
    view.now = midnight.addingTimeInterval(0.680)
    let peak = try snapshot("macos-midnight")
    view.now = midnight.addingTimeInterval(2.1)
    let sparks = try snapshot()
    view.now = midnight.addingTimeInterval(Double(NewYearShow.duration) / 1_000)
    let end = try snapshot("macos-rollover")
    check(peak != end && sparks != end, "Fireworks continue after the jump and settle")
    check(view.usage.targetYear == 2028 && (view.mascotTime + 10_000) % 26_000 == 0, "Centered walk resumes")
    view.now = midnight.addingTimeInterval(31_536_000 - 10)
    check(view.mascotTime == -10_000, "Walk reaches the next inspection pose")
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
                check(app.windows.contains { $0.isVisible && $0.frame.width >= 400 && $0.frame.height >= 160 },
                      "Desktop widget did not appear")
                print("Desktop panel opened.")
                exit(0)
            }
        }
        withExtendedLifetime(host) { app.run() }
    }
}
