import Foundation

/// Calendar-based remaining time. Recompute from wall time after a sleep or time zone change.
struct YearUsage {
    let year: Int
    var targetYear: Int { year + 1 }
    let span: DateInterval
    let rollover: Date?
    let msLeft: Int64
    let msSinceTarget: Int64
    let annualLeft: Double
    let monthlyLeft: Double
    let dailyLeft: Double
    let zone: String
    let monthName: String
    let dayLabel: String
    let nextMonth: String
    let nextDay: String

    private static let months = ["January", "February", "March", "April", "May", "June",
                                 "July", "August", "September", "October", "November", "December"]

    init(now: Date, timeZone: TimeZone = .autoupdatingCurrent) {
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = timeZone
        // Keep the completed year on screen for the greeting, then count from
        // the real start of this year. No stored year or launch time is needed.
        let localYear = calendar.component(.year, from: now)
        let hold = Double(NewYearShow.duration) / 1_000
        if localYear < 2026 {
            let first = calendar.date(from: DateComponents(year: 2026, month: 1, day: 1))!
            span = calendar.dateInterval(of: .year, for: first)!
            rollover = nil
        } else {
            let current = calendar.dateInterval(of: .year, for: now)!
            let switchAt = current.start.addingTimeInterval(hold)
            if localYear > 2026 && now < switchAt {
                span = calendar.dateInterval(of: .year, for: current.start.addingTimeInterval(-1))!
                rollover = switchAt
            } else {
                span = current
                rollover = nil
            }
        }
        year = calendar.component(.year, from: span.start)
        let target = span.end
        let interval = Int64((target.timeIntervalSince(now) * 1000).rounded(.up))
        msLeft = max(0, interval)
        msSinceTarget = max(0, -interval)
        let offset = timeZone.secondsFromGMT(for: target) / 60
        zone = String(format: "UTC%@%02d:%02d", offset < 0 ? "-" : "+", abs(offset) / 60, abs(offset) % 60)
        let current = min(now, target.addingTimeInterval(-1))
        let month = calendar.dateInterval(of: .month, for: current)!
        let day = calendar.dateInterval(of: .day, for: current)!
        func fraction(_ span: DateInterval) -> Double {
            return max(0, min(1, span.end.timeIntervalSince(now) / span.duration))
        }
        annualLeft = fraction(span)
        monthlyLeft = fraction(month)
        dailyLeft = fraction(day)
        func monthString(_ date: Date) -> String {
            return Self.months[calendar.component(.month, from: date) - 1]
        }
        func label(_ date: Date) -> String {
            return String(monthString(date).prefix(3)) + " " + String(calendar.component(.day, from: date))
        }
        monthName = monthString(current)
        dayLabel = label(current)
        nextMonth = label(month.end)
        nextDay = label(day.end)
    }

    // A static widget still switches at 00:00:03.200. Reuse its one-second
    // timer and realign the following tick with the next wall-clock second.
    func nextTick(after now: Date) -> Date {
        let second = Date(timeIntervalSince1970: floor(now.timeIntervalSince1970) + 1.005)
        return min(second, rollover ?? .distantFuture)
    }

    var timeText: String {
        let seconds = (msLeft + 999) / 1000
        return String(format: "%02lldd %02lld:%02lld:%02lld", seconds / 86400, seconds / 3600 % 24,
                      seconds / 60 % 60, seconds % 60)
    }

    static func percent(_ fraction: Double) -> String {
        let text = String(format: "%.2f", locale: Locale(identifier: "en_US_POSIX"), fraction * 100)
        if fraction > 0 && text == "0.00" { return "<0.01%" }
        if fraction < 1 && text == "100.00" { return ">99.99%" }
        return text + "%"
    }
}
