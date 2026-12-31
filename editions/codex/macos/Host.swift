import AppKit

@MainActor
final class WidgetHost: NSObject, NSApplicationDelegate, NSMenuDelegate {
    private let widget = WidgetView(frame: NSRect(origin: .zero, size: WidgetView.small))
    private let panel = DesktopPanel(size: WidgetView.small, title: "New Year Countdown Codex")
    private let settings = UserDefaults.standard
    private var statusItem: NSStatusItem?
    private var timer: Timer?
    private var anchor: NSPoint?
    private var scale = 100
    private var lastSize = NSSize.zero

    func applicationDidFinishLaunching(_ notification: Notification) {
        NSApp.setActivationPolicy(.accessory)
        settings.register(defaults: ["dark": true, "motion": !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion])
        widget.dark = settings.bool(forKey: "dark")
        widget.chinese = settings.bool(forKey: "chinese")
        widget.motion = settings.bool(forKey: "motion")
        let savedScale = settings.integer(forKey: "scale")
        if [80, 100, 125].contains(savedScale) { scale = savedScale }
        if settings.object(forKey: "topX") != nil, settings.object(forKey: "topY") != nil {
            anchor = NSPoint(x: settings.double(forKey: "topX"), y: settings.double(forKey: "topY"))
        }

        panel.contentView = widget
        let input = InputView(frame: widget.bounds)
        input.host = self
        input.autoresizingMask = [.width, .height]
        widget.addSubview(input)

        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        if let image = NSImage(systemSymbolName: "calendar", accessibilityDescription: panel.title) {
            image.isTemplate = true
            item.button?.image = image
        }
        let menu = NSMenu()
        menu.delegate = self
        item.menu = menu
        statusItem = item

        NSWorkspace.shared.notificationCenter.addObserver(self, selector: #selector(woke(_:)),
            name: NSWorkspace.didWakeNotification, object: nil)
        if widget.motion { widget.replay() }
        layout()
        panel.orderFrontRegardless()
        refresh(force: true)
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
        refresh(force: true)
    }

    @objc private func timerFired(_ source: Timer) { refresh() }

    private func refresh(force: Bool = false) {
        let now = Date()
        widget.update(now: now, time: ProcessInfo.processInfo.systemUptime, force: force)
        panel.updateYear(widget.usage.targetYear, item: statusItem, suffix: " Codex")
        if widget.motion { widget.prepareNextLoop() }
        if lastSize != widget.logicalSize { layout() }
        let interval: TimeInterval = widget.transitioning ? 1.0 / 60 : widget.motion ? 1.0 / 25 : 1
        if !force && timer?.timeInterval == interval {
            if !widget.motion { timer?.fireDate = widget.usage.nextTick(after: now) }
            return
        }
        timer?.invalidate()
        let next = Timer(timeInterval: interval, target: self, selector: #selector(timerFired(_:)),
                         userInfo: nil, repeats: true)
        next.fireDate = widget.motion ? now.addingTimeInterval(interval) : widget.usage.nextTick(after: now)
        timer = next
        RunLoop.main.add(next, forMode: .common)
    }

    // Anchor the top left and use the available screen space while expanding.
    // Only resize the native panel at the start and end of transitions.
    private func layout() {
        guard let primary = NSScreen.screens.first else { return }
        let screen = anchor.flatMap { point in NSScreen.screens.first { $0.frame.contains(point) } }
        let area = (screen ?? primary).visibleFrame
        widget.zoom = CGFloat(scale) / 100
        lastSize = widget.logicalSize
        let width = lastSize.width * widget.zoom
        let height = lastSize.height * widget.zoom
        let fallback = NSPoint(x: area.maxX - WidgetView.large.width * widget.zoom - 32, y: area.maxY - 32)
        let top = screen == nil ? fallback : (anchor ?? fallback)
        let x = max(area.minX, min(top.x, area.maxX - width))
        let y = max(area.minY, min(top.y - height, area.maxY - height))
        widget.hover = nil
        panel.setFrame(NSRect(x: x.rounded(), y: y.rounded(), width: width, height: height), display: false)
        widget.needsDisplay = true
    }

    private func finishMove() {
        let frame = panel.frame
        anchor = NSPoint(x: frame.minX, y: frame.maxY - 1)
        layout()
        let top = NSPoint(x: panel.frame.minX, y: panel.frame.maxY)
        anchor = top
        settings.set(Double(top.x), forKey: "topX")
        settings.set(Double(top.y), forKey: "topY")
    }

    private func toggle() {
        widget.toggle(at: ProcessInfo.processInfo.systemUptime)
        refresh(force: true)
    }

    private func showMenu() {
        widget.hover = nil
        widget.needsDisplay = true
        let menu = NSMenu()
        menuNeedsUpdate(menu)
        menu.popUp(positioning: nil, at: NSEvent.mouseLocation, in: nil)
    }

    private enum Command: Int {
        case details, appearance, language, replay, motion, lock, alwaysOnTop, reset, quit
    }

    func menuNeedsUpdate(_ menu: NSMenu) {
        menu.removeAllItems()
        func add(_ title: String, _ command: Command, checked: Bool = false) {
            let item = menu.addItem(withTitle: title, action: #selector(performCommand(_:)), keyEquivalent: "")
            item.target = self
            item.tag = command.rawValue
            item.state = checked ? .on : .off
        }
        let zh = widget.chinese
        add(zh ? (widget.expanded ? "收起年历" : "展开年历") :
                (widget.expanded ? "Hide calendar" : "Show calendar"), .details)
        let submenu = NSMenu(title: zh ? "缩放" : "Scale")
        for value in [80, 100, 125] {
            let item = submenu.addItem(withTitle: "\(value)%", action: #selector(rescale(_:)), keyEquivalent: "")
            item.target = self
            item.tag = value
            item.state = scale == value ? .on : .off
        }
        menu.addItem(withTitle: zh ? "缩放" : "Scale", action: nil, keyEquivalent: "").submenu = submenu
        add(zh ? "深色模式" : "Dark mode", .appearance, checked: widget.dark)
        add(zh ? "English" : "中文", .language)
        add(zh ? "重播片头" : "Replay intro", .replay)
        add(zh ? "动画" : "Animations", .motion, checked: widget.motion)
        add(zh ? "锁定位置" : "Lock position", .lock, checked: panel.locked)
        add(zh ? "始终置顶" : "Always on top", .alwaysOnTop, checked: panel.alwaysOnTop)
        add(zh ? "重置位置" : "Reset position", .reset)
        menu.addItem(.separator())
        add(zh ? "退出" : "Quit", .quit)
    }

    @objc private func rescale(_ sender: NSMenuItem) {
        scale = sender.tag
        settings.set(scale, forKey: "scale")
        layout()
    }

    @objc private func performCommand(_ sender: NSMenuItem) {
        guard let command = Command(rawValue: sender.tag) else { return }
        switch command {
        case .details: toggle(); return
        case .appearance:
            widget.dark.toggle()
            settings.set(widget.dark, forKey: "dark")
        case .language:
            widget.chinese.toggle()
            settings.set(widget.chinese, forKey: "chinese")
        case .replay:
            widget.replay()
            settings.set(true, forKey: "motion")
        case .motion:
            widget.motion.toggle()
            settings.set(widget.motion, forKey: "motion")
        case .lock:
            panel.toggleLock()
            return
        case .alwaysOnTop:
            panel.toggleAlwaysOnTop()
            return
        case .reset:
            anchor = nil
            settings.removeObject(forKey: "topX")
            settings.removeObject(forKey: "topY")
        case .quit: NSApp.terminate(nil); return
        }
        layout()
        refresh(force: true)
    }

    // Keep event handling separate from the renderer, including when capturing
    // previews. No global mouse monitors or accessibility permissions are needed.
    private final class InputView: NSView {
        weak var host: WidgetHost?
        private var tracking: NSTrackingArea?
        private var pressedBubble = false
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

        private func hover(_ hit: Int?) {
            guard let view = host?.widget, view.hover != hit else { return }
            view.hover = hit
            view.needsDisplay = true
        }

        override func mouseEntered(with event: NSEvent) { mouseMoved(with: event) }
        override func mouseMoved(with event: NSEvent) {
            guard let host = host, !host.panel.dragging else { return }
            let view = host.widget
            let point = convert(event.locationInWindow, from: nil)
            hover(view.day(at: point))
            if view.hitsBubble(point) { NSCursor.pointingHand.set() }
            else if host.panel.locked { NSCursor.arrow.set() }
            else { NSCursor.openHand.set() }
        }

        override func mouseExited(with event: NSEvent) {
            hover(nil)
            if host?.panel.dragging != true { NSCursor.arrow.set() }
        }

        override func rightMouseDown(with event: NSEvent) { host?.showMenu() }

        override func mouseDown(with event: NSEvent) {
            guard let host = host else { return }
            if event.modifierFlags.contains(.control) { host.showMenu(); return }
            let point = convert(event.locationInWindow, from: nil)
            pressedBubble = host.widget.hitsBubble(point)
            host.panel.beginPress(at: NSEvent.mouseLocation)
        }

        override func mouseDragged(with event: NSEvent) {
            guard let panel = host?.panel else { return }
            panel.drag(to: NSEvent.mouseLocation)
            guard panel.dragging else { return }
            hover(nil)
            if panel.locked { NSCursor.arrow.set() } else { NSCursor.closedHand.set() }
        }

        override func mouseUp(with event: NSEvent) {
            guard let host = host else { return }
            switch host.panel.endPress(at: NSEvent.mouseLocation) {
            case .moved:
                host.finishMove()
                NSCursor.arrow.set()
            case .cancelled:
                mouseMoved(with: event)
            case .click:
                if pressedBubble && host.widget.hitsBubble(convert(event.locationInWindow, from: nil)) {
                    host.toggle()
                }
            }
        }
    }
}
