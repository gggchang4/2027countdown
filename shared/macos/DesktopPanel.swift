import AppKit

// Both editions stay non-activating, including when pinned above ordinary apps.
@MainActor
final class DesktopPanel: NSPanel {
    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }
    private var settings = UserDefaults.standard
    private(set) var locked = false
    private(set) var alwaysOnTop = false

    convenience init(size: NSSize, title: String, settings: UserDefaults = .standard) {
        self.init(contentRect: NSRect(origin: .zero, size: size),
                  styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        self.settings = settings
        self.title = title
        isReleasedWhenClosed = false
        isFloatingPanel = false
        hidesOnDeactivate = false
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        isExcludedFromWindowsMenu = true
        acceptsMouseMovedEvents = true
        // Locking prevents a drag only. Clicks, hover and context menus still work.
        ignoresMouseEvents = false
        locked = settings.bool(forKey: "locked")
        alwaysOnTop = settings.bool(forKey: "alwaysOnTop")
        applyLevel()
    }

    private func applyLevel() {
        level = alwaysOnTop ? .floating : NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.desktopIconWindow)) + 1)
        var behavior: NSWindow.CollectionBehavior = [.canJoinAllSpaces, .stationary, .ignoresCycle]
        if alwaysOnTop { behavior.insert(.fullScreenAuxiliary) }
        collectionBehavior = behavior
    }

    func toggleAlwaysOnTop() {
        alwaysOnTop.toggle()
        settings.set(alwaysOnTop, forKey: "alwaysOnTop")
        applyLevel()
        if isVisible { orderFrontRegardless() }
    }

    func updateYear(_ year: Int, item: NSStatusItem?, suffix: String = "") {
        let label = "\(year) Countdown" + suffix
        guard title != label else { return }
        title = label
        item?.button?.toolTip = label
        if item?.button?.image == nil { item?.button?.title = String(String(year).suffix(2)) }
    }

    func toggleLock() {
        locked.toggle()
        settings.set(locked, forKey: "locked")
        press = nil
        dragging = false
    }

    enum Release: Equatable { case click, moved, cancelled }
    private var press: (point: NSPoint, origin: NSPoint)?
    private(set) var dragging = false

    func beginPress(at point: NSPoint) {
        press = (point, frame.origin)
        dragging = false
    }

    private func pastThreshold(_ point: NSPoint, from start: NSPoint) -> Bool {
        abs(point.x - start.x) >= 4 || abs(point.y - start.y) >= 4
    }

    func drag(to point: NSPoint) {
        guard let start = press, dragging || pastThreshold(point, from: start.point) else { return }
        // Consume a real drag even if it ends back on the same click target.
        dragging = true
        guard !locked else { return }
        setFrameOrigin(NSPoint(x: start.origin.x + (point.x - start.point.x),
                               y: start.origin.y + (point.y - start.point.y)))
    }

    func endPress(at point: NSPoint) -> Release {
        guard let start = press else { return .cancelled }
        defer { press = nil; dragging = false }
        if dragging { return locked ? .cancelled : .moved }
        return pastThreshold(point, from: start.point) ? .cancelled : .click
    }
}

// Exercise the same panel as the live widget, without showing it or changing
// the user's saved position and options.
@MainActor
func checkDesktopPanel() {
    let suite = "Countdown2027.test." + UUID().uuidString
    let defaults = UserDefaults(suiteName: suite)!
    defer { defaults.removePersistentDomain(forName: suite) }
    let size = NSSize(width: 200, height: 100)
    defaults.set(true, forKey: "locked")
    let panel = DesktopPanel(size: size, title: "Test", settings: defaults)
    let desktop = NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.desktopIconWindow)) + 1)
    check(panel.locked && !panel.alwaysOnTop && panel.level == desktop, "Existing lock preference")
    let initial = panel.frame
    let point = NSPoint(x: 12, y: 22), far = NSPoint(x: 42, y: 40)
    for _ in 0..<2 {
        check(!panel.ignoresMouseEvents && panel.acceptsMouseMovedEvents, "Locked panel is interactive")
        panel.beginPress(at: point)
        panel.drag(to: NSPoint(x: 13, y: 24))
        check(panel.endPress(at: point) == .click, "Locked click")
        panel.beginPress(at: point)
        panel.drag(to: far)
        check(panel.endPress(at: point) == .cancelled && panel.frame == initial, "Locked drag")
        panel.toggleAlwaysOnTop()
        check(!panel.canBecomeKey && !panel.canBecomeMain && !panel.isVisible, "No activation")
        check(panel.locked && panel.level == (panel.alwaysOnTop ? .floating : desktop), "Independent stacking")
    }
    panel.toggleLock()
    panel.beginPress(at: point)
    panel.drag(to: far)
    check(panel.endPress(at: far) == .moved, "Unlocked drag")
    panel.toggleAlwaysOnTop()
    let restored = DesktopPanel(size: size, title: "Restored", settings: defaults)
    check(!restored.locked && restored.alwaysOnTop && restored.level == .floating, "Saved panel settings")
}
