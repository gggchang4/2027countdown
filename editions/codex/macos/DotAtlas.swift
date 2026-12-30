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

// Decode the next long loop while the short turn or opening clip plays.
// Only one reader can run at a time. No library of decoded loops is retained.
final class DotAtlas {
    private var loaded: DotClip?
    private var sheet: CGImage?
    private var lastIndex = -1
    private var lastFrame: CGImage?
    private let reader = DispatchQueue(label: "Countdown2027Codex.frames", qos: .userInitiated)
    private var loading: DispatchWorkItem?
    private var wanted: DotClip?
    private var prepared: CGImage?

    private static func decode(_ clip: DotClip) -> CGImage? {
        let options = [kCGImageSourceShouldCacheImmediately: true] as CFDictionary
        guard let url = Bundle.main.url(forResource: clip.rawValue, withExtension: "png"),
              let source = CGImageSourceCreateWithURL(url as CFURL, nil),
              let image = CGImageSourceCreateImageAtIndex(source, 0, options),
              image.width == 1920, image.height == (clip.frames + 9) / 10 * 192 else { return nil }
        return image
    }

    func prepare(_ clip: DotClip) {
        guard wanted != clip else { return }
        wanted = clip
        prepared = nil
        loading?.cancel()
        let job = DispatchWorkItem { [weak self] in
            let image = DotAtlas.decode(clip)
            DispatchQueue.main.async { [weak self] in
                guard let self = self, self.wanted == clip else { return }
                self.prepared = image
                if image == nil { self.wanted = nil }
            }
        }
        loading = job
        reader.async(execute: job)
    }

    func cell(_ clip: DotClip, frame: Int) -> CGImage? {
        guard (0..<clip.frames).contains(frame) else { return nil }
        if loaded != clip {
            // Hold the last pose on a slow decode rather than clear the character.
            if wanted == clip && prepared == nil && lastFrame != nil { return lastFrame }
            guard let image = (wanted == clip ? prepared : nil) ?? Self.decode(clip) else { return lastFrame }
            if clip == wanted { wanted = nil; prepared = nil }
            sheet = image
            loaded = clip
            lastIndex = -1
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
    var moving: Bool { transition != nil }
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
        // The two turn sheets have different easing curves. On a reversal,
        // start at the closest matching gaze instead of snapping to frame 0.
        let clip: DotClip = expanded ? .open : .close
        var first = 0
        var distance: CGFloat = 2
        for frame in 0..<clip.frames {
            let t = CGFloat(frame) / CGFloat(clip.frames - 1)
            let angle: CGFloat = expanded ? 1 - pow(1 - t, 4) : 1 - t * t * (3 - 2 * t)
            if abs(angle - from) < distance {
                distance = abs(angle - from)
                first = frame
            }
        }
        play(clip, at: time - Double(first) / 25)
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
        var index = Int(max(0, time - start) * 25 + 0.000001)
        if let clip = action {
            if index < clip.frames { return (clip, index) }
            index -= clip.frames
        }
        return (loop, index % loop.frames)
    }
}
