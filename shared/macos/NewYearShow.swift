import AppKit

// Both views sample the same local-midnight timeline, even across wake and late frames.
enum NewYearShow {
    static let duration: Int64 = 3_200
    static let landing: Int64 = 1_130
    static let greeting = "Happy New Year!"

    static func hopFrame(_ ms: Int64) -> Int? {
        guard ms >= 0, ms < landing else { return nil }
        // Hold the neutral frame through Clawd's anticipation. Both peak near 630 ms.
        return Int(max(0, ms - 330) / 50)
    }

    static func star(_ g: CGContext, at p: CGPoint, radius r: CGFloat, color: NSColor, pixel: Bool) {
        g.setFillColor(color.cgColor)
        if pixel {
            g.fill(CGRect(x: p.x - 1, y: p.y - r, width: 2, height: 2 * r))
            g.fill(CGRect(x: p.x - r, y: p.y - 1, width: 2 * r, height: 2))
        } else {
            g.move(to: CGPoint(x: p.x, y: p.y - r))
            let edges: [(CGFloat, CGFloat)] = [(1, 0), (0, 1), (-1, 0), (0, -1)]
            for (x, y) in edges {
                g.addQuadCurve(to: CGPoint(x: p.x + x * r, y: p.y + y * r), control: p)
            }
            g.fillPath()
        }
    }

    // Draw behind the mascot. Deterministic angles keep particles continuous on
    // every repaint, including a scale change or a click during the show.
    static func draw(_ g: CGContext, ms: Int64, dark: Bool, pixel: Bool, offset: CGFloat = 0) {
        guard ms >= 0, ms < duration else { return }
        let colors: [Int]
        if pixel {
            colors = dark ? [0xffa37d, 0xb1b9f9, 0xffd575] : [0xc9512a, 0x6355c7, 0xc17e16]
        } else {
            colors = dark ? [0x65b5ff, 0xffd575, 0xabcfff] : [0x278bff, 0xe6a72a, 0x68bbf9]
        }
        let palette = colors.map { value in
            NSColor(srgbRed: CGFloat(value >> 16) / 255, green: CGFloat((value >> 8) & 255) / 255,
                    blue: CGFloat(value & 255) / 255, alpha: 1)
        }
        let starts: [Int64] = [0, 530, 1_350, 1_850]
        g.saveGState()
        defer { g.restoreGState() }
        g.translateBy(x: 0, y: offset)
        g.setShouldAntialias(!pixel)
        g.clip(to: pixel ? CGRect(x: 18, y: 70, width: 130, height: 61)
                         : CGRect(x: 0, y: 0, width: 96, height: 96))
        for (i, start) in starts.enumerated() {
            let delta = ms - start
            guard delta >= 0, delta < 1_350 else { continue }
            let left = i.isMultiple(of: 2)
            let upper = i < 2
            let x: CGFloat = pixel ? (left ? 37 : 129) : (left ? 15 : 81)
            let y: CGFloat = pixel ? (upper ? 91 : 110) : (upper ? 19 : 75)
            let radius: CGFloat = pixel ? 17 : 13
            let t = CGFloat(delta) / 950
            if t < 1 {
                let travel = t * (2 - t)
                g.setAlpha(1 - t)
                star(g, at: CGPoint(x: x, y: y), radius: 2 + 4 * (1 - t),
                     color: palette[i % 3], pixel: pixel)
                for j in 0..<10 {
                    let angle = CGFloat(j) * .pi / 5 + CGFloat(i) * 0.4
                    let distance = radius * travel * (j.isMultiple(of: 2) ? 1 : 0.73)
                    let px = x + cos(angle) * distance
                    let py = y + sin(angle) * distance + 4 * t * t
                    g.setFillColor(palette[(i + j) % 3].cgColor)
                    if pixel {
                        g.fill(CGRect(x: px.rounded() - 1, y: py.rounded() - 1, width: 2, height: 2))
                    } else {
                        g.fillEllipse(in: CGRect(x: px - 1.2, y: py - 1.2, width: 2.4, height: 2.4))
                    }
                }
            }
            let p = CGFloat(delta) / 1_350
            g.setAlpha(min(1, min(p * 6, (1 - p) * 3)))
            for j in 0..<5 {
                let phase = CGFloat(j) * 2.4 + CGFloat(i)
                let side = CGFloat(j - 2) * radius * 0.38
                let px = x + side * min(1, p * 4) + sin(phase + p * 7) * 2
                let lift = sin(p * .pi) * (7 + cos(phase) * 5)
                let drop: CGFloat = upper ? 30 : 18
                let py = y - lift + p * p * drop
                g.setFillColor(palette[(j + i) % 3].cgColor)
                if pixel {
                    g.fill(CGRect(x: px.rounded(), y: py.rounded(), width: 2, height: 3))
                } else {
                    g.saveGState()
                    g.translateBy(x: px, y: py)
                    g.rotate(by: phase + p * 8)
                    g.fill(CGRect(x: -0.8, y: -1.6, width: 1.6, height: 3.2))
                    g.restoreGState()
                }
            }
        }
    }
}
