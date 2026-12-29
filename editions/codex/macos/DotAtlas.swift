import AppKit
import ImageIO

enum DotClip: String, CaseIterable {
    case intro = "Intro", idle = "Idle", watching = "Watching"
    case open = "Open", close = "Close", hop = "Hop"

    var frames: Int {
        switch self {
        case .intro: return 95
        case .idle, .watching: return 185
        case .open: return 10
        case .close: return 8
        case .hop: return 16
        }
    }
}

// Read one sheet at a time. Decoding once when a clip changes avoids reloading
// the whole PNG when Core Graphics draws a 192px cell from the same sheet.
final class DotAtlas {
    private var loaded: DotClip?
    private var sheet: CGImage?
    private var lastIndex = -1
    private var lastFrame: CGImage?

    func cell(_ clip: DotClip, frame: Int) -> CGImage? {
        guard (0..<clip.frames).contains(frame) else { return nil }
        if loaded != clip {
            lastFrame = nil
            lastIndex = -1
            loaded = nil
            sheet = nil
            let options = [kCGImageSourceShouldCacheImmediately: true] as CFDictionary
            guard let url = Bundle.main.url(forResource: clip.rawValue, withExtension: "png"),
                  let source = CGImageSourceCreateWithURL(url as CFURL, nil),
                  let image = CGImageSourceCreateImageAtIndex(source, 0, options),
                  image.width == 1920, image.height == (clip.frames + 9) / 10 * 192 else { return nil }
            sheet = image
            loaded = clip
        }
        if frame != lastIndex {
            let rect = CGRect(x: CGFloat(frame % 10 * 192), y: CGFloat(frame / 10 * 192),
                              width: 192, height: 192)
            lastFrame = sheet?.cropping(to: rect)
            lastIndex = frame
        }
        return lastFrame
    }
}

// Motion uses uptime. The clock, calendar and New Year's trigger use local
// wall time, independent of the number of frames presented.
struct DotMotion {
    private(set) var expanded = false
    private(set) var level: CGFloat = 0
    private var from: CGFloat = 0
    private var transition: TimeInterval?
    private var action: DotClip? = .intro
    private var start: TimeInterval = ProcessInfo.processInfo.systemUptime

    mutating func play(_ clip: DotClip?, at time: TimeInterval) {
        action = clip
        start = time
    }

    mutating func toggle(at time: TimeInterval, animated: Bool) {
        expanded.toggle()
        from = level
        transition = animated ? time : nil
        if !animated { level = expanded ? 1 : 0 }
        play(expanded ? .open : .close, at: time)
    }

    mutating func update(at time: TimeInterval, animated: Bool) {
        guard let began = transition else { return }
        let duration: TimeInterval = expanded ? 0.355 : 0.26
        let t = animated ? CGFloat(min(1, max(0, (time - began) / duration))) : 1
        let ease: CGFloat = expanded ? 1 - pow(1 - t, 4) : t * t * (3 - 2 * t)
        level = from + ((expanded ? 1 : 0) - from) * ease
        if t >= 1 { transition = nil; level = expanded ? 1 : 0 }
    }

    func pose(at time: TimeInterval, animated: Bool) -> (DotClip, Int) {
        let loop: DotClip = expanded ? .watching : .idle
        if !animated { return (loop, 0) }
        var index = Int(max(0, time - start) * 25)
        if let clip = action {
            if index < clip.frames { return (clip, index) }
            index -= clip.frames
        }
        return (loop, index % loop.frames)
    }
}
