import Foundation

/// Calendar-based remaining time. Recompute from wall time after a sleep or time zone change.
struct YearUsage {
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
        let target = calendar.date(from: DateComponents(year: 2027, month: 1, day: 1))!
        let start = calendar.date(from: DateComponents(year: 2026, month: 1, day: 1))!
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
        annualLeft = fraction(DateInterval(start: start, end: target))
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
