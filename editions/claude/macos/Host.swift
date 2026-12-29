import AppKit

// Keep the widget above desktop icons and below ordinary application windows.
private final class DesktopPanel: NSPanel {
    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }
}

@MainActor
final class WidgetHost: NSObject, NSApplicationDelegate, NSMenuDelegate {
    private let widget = WidgetView(frame: NSRect(x: 0, y: 0, width: 512, height: 210))
    private let panel = DesktopPanel(contentRect: NSRect(x: 0, y: 0, width: 512, height: 210),
                                     styleMask: [.borderless, .nonactivatingPanel],
                                     backing: .buffered, defer: false)
    private let settings = UserDefaults.standard
    private var statusItem: NSStatusItem?
    private var timer: Timer?
    private var fastRefresh = false
    private var anchor: NSPoint?
    private var locked = false
    private var scale = 100

    func applicationDidFinishLaunching(_ notification: Notification) {
        NSApp.setActivationPolicy(.accessory)
        settings.register(defaults: ["dark": true, "motion": true, "scale": 100])
        widget.dark = settings.bool(forKey: "dark")
        widget.transparent = settings.bool(forKey: "transparent")
        widget.motion = settings.bool(forKey: "motion")
        widget.clockState = "System time"
        locked = settings.bool(forKey: "locked")
        let savedScale = settings.integer(forKey: "scale")
        if [80, 100, 125].contains(savedScale) { scale = savedScale }
        if settings.object(forKey: "topX") != nil, settings.object(forKey: "topY") != nil {
            anchor = NSPoint(x: settings.double(forKey: "topX"), y: settings.double(forKey: "topY"))
        }

        panel.title = "2027 Countdown"
        panel.isReleasedWhenClosed = false
        panel.isFloatingPanel = false
        panel.hidesOnDeactivate = false
        panel.isOpaque = false
        panel.backgroundColor = .clear
        panel.hasShadow = false
        panel.isExcludedFromWindowsMenu = true
        panel.acceptsMouseMovedEvents = true
        panel.level = NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.desktopIconWindow)) + 1)
        panel.collectionBehavior = [.canJoinAllSpaces, .stationary, .ignoresCycle]
        panel.contentView = widget
        let input = InputView(frame: widget.bounds)
        input.host = self
        input.autoresizingMask = [.width, .height]
        widget.addSubview(input)

        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        if let image = NSImage(systemSymbolName: "clock", accessibilityDescription: panel.title) {
            image.isTemplate = true
            item.button?.image = image
        } else {
            item.button?.title = "27"
        }
        item.button?.toolTip = panel.title
        let menu = NSMenu()
        menu.delegate = self
        item.menu = menu
        statusItem = item

        NSWorkspace.shared.notificationCenter.addObserver(self, selector: #selector(woke(_:)),
            name: NSWorkspace.didWakeNotification, object: nil)
        layout()
        panel.orderFrontRegardless()
        refresh()
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { false }

    func applicationWillTerminate(_ notification: Notification) {
        timer?.invalidate()
        NSWorkspace.shared.notificationCenter.removeObserver(self)
        if let item = statusItem { NSStatusBar.system.removeStatusItem(item) }
    }

    func applicationDidChangeScreenParameters(_ notification: Notification) {
        layout()
    }

    @objc private func woke(_ notification: Notification) {
        layout()
        refresh()
    }

    // The timer only requests repaints. Reading Date on each tick avoids drift
    // across sleep, time-zone changes and pauses while a menu is open.
    @objc private func timerFired(_ source: Timer) { refresh() }

    private func refresh() {
        let now = Date()
        widget.now = now
        widget.needsDisplay = true
        let animate = widget.motion && YearUsage(now: now).msSinceTarget < 1750
        if timer != nil && fastRefresh == animate { return }
        timer?.invalidate()
        fastRefresh = animate
        let interval: TimeInterval = animate ? 1.0 / 25 : 1
        let first = animate ? now.addingTimeInterval(interval) :
            Date(timeIntervalSince1970: floor(now.timeIntervalSince1970) + 1.005)
        let next = Timer(timeInterval: interval, target: self, selector: #selector(timerFired(_:)),
                         userInfo: nil, repeats: true)
        next.fireDate = first
        timer = next
        RunLoop.main.add(next, forMode: .common)
    }

    // Preserve the user's top-centre anchor across zoom changes and expansion.
    // If the chosen screen disappears, temporarily use the primary display.
    private func layout() {
        guard let primary = NSScreen.screens.first else { return }
        let screen = anchor.flatMap { point in NSScreen.screens.first { $0.frame.contains(point) } }
        let area = (screen ?? primary).visibleFrame
        widget.zoom = CGFloat(scale) / 100
        let width = 512 * widget.zoom
        let height = widget.logicalHeight * widget.zoom
        let fallback = NSPoint(x: area.maxX - width / 2 - 48, y: area.maxY - 48)
        let top = screen == nil ? fallback : (anchor ?? fallback)
        let x = max(area.minX, min(top.x - width / 2, area.maxX - width))
        let y = max(area.minY, min(top.y - height, area.maxY - height))
        widget.hover = .none
        panel.ignoresMouseEvents = locked
        panel.setFrame(NSRect(x: x.rounded(), y: y.rounded(), width: width, height: height),
                       display: true)
        widget.needsDisplay = true
    }

    private func finishMove() {
        let frame = panel.frame
        anchor = NSPoint(x: frame.midX, y: frame.maxY)
        layout()
        // Save only a position the user can still reach.
        let top = NSPoint(x: panel.frame.midX, y: panel.frame.maxY)
        anchor = top
        settings.set(Double(top.x), forKey: "topX")
        settings.set(Double(top.y), forKey: "topY")
    }

    private func select(_ action: WidgetView.Hit) {
        switch action {
        case .none: return
        case .config:
            showMenu()
            return
        case .usage: widget.showStatus = false
        case .status: widget.showStatus = true
        case .details:
            widget.expanded = widget.showStatus || !widget.expanded
            widget.showStatus = false
        }
        layout()
    }

    private func showMenu() {
        widget.hover = .none
        widget.needsDisplay = true
        let menu = NSMenu()
        menuNeedsUpdate(menu)
        menu.popUp(positioning: nil, at: NSEvent.mouseLocation, in: nil)
    }

    private enum Command: Int {
        case details, appearance, transparent, motion, lock, reset, quit
    }

    func menuNeedsUpdate(_ menu: NSMenu) {
        menu.removeAllItems()
        func add(_ title: String, _ command: Command, checked: Bool = false) {
            let item = menu.addItem(withTitle: title, action: #selector(performCommand(_:)), keyEquivalent: "")
            item.target = self
            item.tag = command.rawValue
            item.state = checked ? .on : .off
        }
        add(widget.expanded && !widget.showStatus ? "Hide details" : "Show details", .details)
        let submenu = NSMenu(title: "Scale")
        for value in [80, 100, 125] {
            let item = submenu.addItem(withTitle: "\(value)%", action: #selector(rescale(_:)), keyEquivalent: "")
            item.target = self
            item.tag = value
            item.state = scale == value ? .on : .off
        }
        menu.addItem(withTitle: "Scale", action: nil, keyEquivalent: "").submenu = submenu
        add("Dark mode", .appearance, checked: widget.dark)
        add("Transparent background", .transparent, checked: widget.transparent)
        add("Animations", .motion, checked: widget.motion)
        add("Lock position and click through", .lock, checked: locked)
        add("Reset position", .reset)
        menu.addItem(.separator())
        add("Quit", .quit)
    }

    @objc private func rescale(_ sender: NSMenuItem) {
        scale = sender.tag
        settings.set(scale, forKey: "scale")
        layout()
    }

    @objc private func performCommand(_ sender: NSMenuItem) {
        guard let command = Command(rawValue: sender.tag) else { return }
        switch command {
        case .details: select(.details); return
        case .appearance:
            widget.dark.toggle()
            settings.set(widget.dark, forKey: "dark")
        case .transparent:
            widget.transparent.toggle()
            settings.set(widget.transparent, forKey: "transparent")
        case .motion:
            widget.motion.toggle()
            settings.set(widget.motion, forKey: "motion")
        case .lock:
            locked.toggle()
            settings.set(locked, forKey: "locked")
        case .reset:
            anchor = nil
            settings.removeObject(forKey: "topX")
            settings.removeObject(forKey: "topY")
        case .quit: NSApp.terminate(nil); return
        }
        layout()
        refresh()
    }

    // Keep event handling separate from the renderer, including when capturing
    // previews. No global mouse monitors or accessibility permissions are needed.
    private final class InputView: NSView {
        weak var host: WidgetHost?
        private var tracking: NSTrackingArea?
        private var press: (point: NSPoint, origin: NSPoint, hit: WidgetView.Hit)?
        private var dragging = false
        override var isFlipped: Bool { true }
        override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

        override func updateTrackingAreas() {
            super.updateTrackingAreas()
            if let current = tracking { removeTrackingArea(current) }
            let area = NSTrackingArea(rect: .zero,
                options: [.mouseMoved, .mouseEnteredAndExited, .activeAlways, .inVisibleRect],
                owner: self, userInfo: nil)
            addTrackingArea(area)
            tracking = area
        }

        private func hover(_ hit: WidgetView.Hit) {
            guard let view = host?.widget, view.hover != hit else { return }
            view.hover = hit
            view.needsDisplay = true
        }

        override func mouseEntered(with event: NSEvent) { mouseMoved(with: event) }
        override func mouseMoved(with event: NSEvent) {
            guard let view = host?.widget, !dragging else { return }
            let point = convert(event.locationInWindow, from: nil)
            let hit = view.hit(point)
            hover(hit)
            if hit != .none { NSCursor.pointingHand.set() }
            else if point.y < 27 * view.zoom { NSCursor.openHand.set() }
            else { NSCursor.arrow.set() }
        }

        override func mouseExited(with event: NSEvent) {
            hover(.none)
            if !dragging { NSCursor.arrow.set() }
        }

        override func rightMouseDown(with event: NSEvent) { host?.showMenu() }

        override func mouseDown(with event: NSEvent) {
            guard let host = host else { return }
            if event.modifierFlags.contains(.control) { host.showMenu(); return }
            let point = convert(event.locationInWindow, from: nil)
            press = (NSEvent.mouseLocation, host.panel.frame.origin, host.widget.hit(point))
            dragging = false
        }

        override func mouseDragged(with event: NSEvent) {
            guard let start = press else { return }
            let point = NSEvent.mouseLocation
            let dx = point.x - start.point.x, dy = point.y - start.point.y
            if !dragging && abs(dx) < 4 && abs(dy) < 4 { return }
            dragging = true
            hover(.none)
            NSCursor.closedHand.set()
            host?.panel.setFrameOrigin(NSPoint(x: start.origin.x + dx, y: start.origin.y + dy))
        }

        override func mouseUp(with event: NSEvent) {
            guard let start = press, let host = host else { return }
            press = nil
            if dragging {
                dragging = false
                host.finishMove()
                NSCursor.arrow.set()
            } else if start.hit == host.widget.hit(convert(event.locationInWindow, from: nil)) {
                host.select(start.hit)
            }
        }
    }
}
