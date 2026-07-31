import AppKit
import AVFoundation
import ImageIO

private let frameSize = NSSize(width: 192, height: 208)
private let sheetColumns = 8
private let sheetRows = 11

private struct Lyric: Codable {
    let text: String
    let song: String
}

private final class SpriteAtlas {
    let frames: [NSImage]

    init?() {
        guard
            let url = Bundle.main.url(
                forResource: "pet-spritesheet",
                withExtension: "png"),
            let source = CGImageSourceCreateWithURL(url as CFURL, nil),
            let sheet = CGImageSourceCreateImageAtIndex(source, 0, nil)
        else {
            return nil
        }

        var images: [NSImage] = []
        for row in 0..<sheetRows {
            for column in 0..<sheetColumns {
                let crop = CGRect(
                    x: column * Int(frameSize.width),
                    y: sheet.height - ((row + 1) * Int(frameSize.height)),
                    width: Int(frameSize.width),
                    height: Int(frameSize.height))
                guard let frame = sheet.cropping(to: crop) else {
                    return nil
                }
                images.append(NSImage(cgImage: frame, size: frameSize))
            }
        }
        frames = images
    }
}

private final class MusicController {
    private(set) var tracks: [URL] = []
    private(set) var currentIndex: Int = -1
    private(set) var shuffle = false
    let player = AVPlayer()
    var onChange: (() -> Void)?
    private var endObserver: NSObjectProtocol?

    static let extensions = [
        "mp3", "flac", "wav", "m4a", "aac", "aiff", "caf"
    ]

    init() {
        endObserver = NotificationCenter.default.addObserver(
            forName: .AVPlayerItemDidPlayToEndTime,
            object: nil,
            queue: .main
        ) { [weak self] notification in
            guard
                let self,
                notification.object as? AVPlayerItem === self.player.currentItem
            else {
                return
            }
            self.next()
        }
        reload()
    }

    deinit {
        if let endObserver {
            NotificationCenter.default.removeObserver(endObserver)
        }
    }

    static var libraryURL: URL {
        let music = FileManager.default.urls(
            for: .musicDirectory,
            in: .userDomainMask).first!
        return music
            .appendingPathComponent("Stefanie", isDirectory: true)
            .appendingPathComponent("我的音乐", isDirectory: true)
    }

    func reload() {
        let manager = FileManager.default
        try? manager.createDirectory(
            at: Self.libraryURL,
            withIntermediateDirectories: true)

        let keys: [URLResourceKey] = [.isRegularFileKey]
        let enumerator = manager.enumerator(
            at: Self.libraryURL,
            includingPropertiesForKeys: keys,
            options: [.skipsHiddenFiles])
        var found: [URL] = []
        while let url = enumerator?.nextObject() as? URL {
            guard Self.extensions.contains(url.pathExtension.lowercased()) else {
                continue
            }
            if let values = try? url.resourceValues(forKeys: Set(keys)),
               values.isRegularFile == true {
                found.append(url)
            }
        }
        tracks = found.sorted {
            $0.lastPathComponent.localizedStandardCompare(
                $1.lastPathComponent) == .orderedAscending
        }

        if currentIndex >= tracks.count {
            currentIndex = -1
            player.replaceCurrentItem(with: nil)
        }
        onChange?()
    }

    func importFiles(owner: NSWindow?) {
        let panel = NSOpenPanel()
        panel.title = "添加音乐到 Stefanie"
        panel.prompt = "添加"
        panel.allowsMultipleSelection = true
        panel.canChooseDirectories = false
        panel.canChooseFiles = true
        panel.allowedFileTypes = Self.extensions

        let finish: (NSApplication.ModalResponse) -> Void = { [weak self] result in
            guard let self, result == .OK else { return }
            let manager = FileManager.default
            try? manager.createDirectory(
                at: Self.libraryURL,
                withIntermediateDirectories: true)
            var imported = 0
            for source in panel.urls {
                guard Self.extensions.contains(
                    source.pathExtension.lowercased()) else {
                    continue
                }
                let base = source.deletingPathExtension().lastPathComponent
                let ext = source.pathExtension
                var destination = Self.libraryURL
                    .appendingPathComponent(source.lastPathComponent)
                if source.standardizedFileURL == destination.standardizedFileURL {
                    continue
                }
                var suffix = 2
                while manager.fileExists(atPath: destination.path) {
                    destination = Self.libraryURL.appendingPathComponent(
                        "\(base) (\(suffix)).\(ext)")
                    suffix += 1
                }
                do {
                    try manager.copyItem(at: source, to: destination)
                    imported += 1
                } catch {
                    continue
                }
            }
            self.reload()
            let alert = NSAlert()
            alert.messageText = imported > 0
                ? "已添加 \(imported) 首歌曲"
                : "没有添加新的歌曲"
            alert.informativeText =
                "保存位置：\n\(Self.libraryURL.path)"
            alert.alertStyle = imported > 0 ? .informational : .warning
            alert.runModal()
        }

        if let owner {
            panel.beginSheetModal(for: owner, completionHandler: finish)
        } else {
            finish(panel.runModal())
        }
    }

    func play(index: Int) {
        guard tracks.indices.contains(index) else { return }
        currentIndex = index
        player.replaceCurrentItem(with: AVPlayerItem(url: tracks[index]))
        player.play()
        onChange?()
    }

    func play(url: URL) {
        if let index = tracks.firstIndex(of: url) {
            play(index: index)
        }
    }

    func play(songTitle: String) -> Bool {
        let target = normalize(songTitle)
        guard let index = tracks.firstIndex(where: {
            normalize($0.deletingPathExtension().lastPathComponent) == target
        }) else {
            return false
        }
        play(index: index)
        return true
    }

    func toggle() {
        if player.timeControlStatus == .playing {
            player.pause()
        } else if player.currentItem != nil {
            player.play()
        } else if !tracks.isEmpty {
            play(index: max(0, currentIndex))
        }
        onChange?()
    }

    func previous() {
        guard !tracks.isEmpty else { return }
        play(index: max(0, currentIndex - 1))
    }

    func next() {
        guard !tracks.isEmpty else { return }
        if shuffle && tracks.count > 1 {
            var nextIndex = currentIndex
            while nextIndex == currentIndex {
                nextIndex = Int.random(in: 0..<tracks.count)
            }
            play(index: nextIndex)
        } else {
            play(index: (max(0, currentIndex) + 1) % tracks.count)
        }
    }

    func stop() {
        player.pause()
        player.seek(to: .zero)
        onChange?()
    }

    func toggleShuffle() {
        shuffle.toggle()
        onChange?()
    }

    func toggleMute() {
        player.isMuted.toggle()
        onChange?()
    }

    func seek(fraction: Double) {
        guard
            let duration = player.currentItem?.duration,
            duration.isNumeric
        else {
            return
        }
        player.seek(to: CMTimeMultiplyByFloat64(
            duration,
            multiplier: max(0, min(1, fraction))))
    }

    var isPlaying: Bool {
        player.timeControlStatus == .playing
    }

    var title: String {
        guard tracks.indices.contains(currentIndex) else {
            return "尚未播放"
        }
        return tracks[currentIndex].deletingPathExtension().lastPathComponent
    }

    var progress: Double {
        guard
            let item = player.currentItem,
            item.duration.isNumeric
        else {
            return 0
        }
        let duration = CMTimeGetSeconds(item.duration)
        let current = CMTimeGetSeconds(player.currentTime())
        guard duration.isFinite, duration > 0, current.isFinite else {
            return 0
        }
        return max(0, min(1, current / duration))
    }

    private func normalize(_ value: String) -> String {
        var cleaned = value
            .replacingOccurrences(of: "《", with: "")
            .replacingOccurrences(of: "》", with: "")
            .replacingOccurrences(of: "孙燕姿", with: "")
            .lowercased()
        cleaned = cleaned.replacingOccurrences(
            of: #"^\s*\d+\s*[.\-_．]*\s*"#,
            with: "",
            options: .regularExpression)
        let scalars = cleaned.unicodeScalars.filter {
            CharacterSet.alphanumerics.contains($0)
        }
        return String(String.UnicodeScalarView(scalars))
    }
}

private final class PetView: NSView {
    private enum State {
        case neutral, blink, idle, click, drag
    }

    private let atlas: SpriteAtlas
    private let music: MusicController
    private var lyrics: [Lyric] = []
    private var state: State = .neutral
    private var currentFrame = 0
    private var sequence: [Int] = []
    private var sequenceIndex = 0
    private var idleSequenceIndex = 0
    private var nextBlink = Date()
    private var nextIdle = Date()
    private var clickEnds = Date.distantPast
    private var lyricEnds = Date.distantPast
    private var currentLyric: Lyric?
    private var timer: Timer?
    private var hoverTimer: Timer?
    private var panelVisible = false
    private var facingLeft = false
    private var pressedPanelControl = false
    private var mouseDownScreen = NSPoint.zero
    private var mouseDownOrigin = NSPoint.zero
    private var didDrag = false
    private(set) var petScale: CGFloat

    private let idleSequences: [[Int]] = [
        Array(0..<6),
        Array(8..<16),
        Array(16..<24),
        Array(24..<28),
        Array(32..<37),
        Array(40..<48),
        Array(48..<54),
        Array(56..<62),
        Array(64..<70),
        Array(72..<80),
        Array(80..<88)
    ]

    override var isFlipped: Bool { true }
    override var acceptsFirstResponder: Bool { true }

    init(frame: NSRect, atlas: SpriteAtlas, music: MusicController) {
        self.atlas = atlas
        self.music = music
        petScale = CGFloat(
            UserDefaults.standard.double(forKey: "petScale"))
        if petScale < 0.55 || petScale > 2.0 {
            petScale = 1.0
        }
        super.init(frame: frame)
        wantsLayer = true
        layer?.backgroundColor = NSColor.clear.cgColor
        loadLyrics()
        scheduleBlink()
        scheduleIdle()
        music.onChange = { [weak self] in
            self?.needsDisplay = true
        }
        timer = Timer.scheduledTimer(
            withTimeInterval: 0.11,
            repeats: true
        ) { [weak self] _ in
            self?.tick()
        }
        addTrackingArea(NSTrackingArea(
            rect: bounds,
            options: [
                .mouseEnteredAndExited,
                .mouseMoved,
                .activeAlways,
                .inVisibleRect
            ],
            owner: self))
    }

    required init?(coder: NSCoder) {
        fatalError("init(coder:) has not been implemented")
    }

    deinit {
        timer?.invalidate()
        hoverTimer?.invalidate()
    }

    private var petRect: NSRect {
        let size = NSSize(
            width: frameSize.width * petScale,
            height: frameSize.height * petScale)
        return NSRect(
            x: (bounds.width - size.width) / 2,
            y: 88 * petScale,
            width: size.width,
            height: size.height)
    }

    private var playerRect: NSRect {
        NSRect(
            x: 12 * petScale,
            y: petRect.maxY + 5 * petScale,
            width: bounds.width - 24 * petScale,
            height: 56 * petScale)
    }

    private var bubbleRect: NSRect {
        guard currentLyric != nil, Date() < lyricEnds else {
            return .zero
        }
        return NSRect(
            x: 10 * petScale,
            y: 5 * petScale,
            width: bounds.width - 20 * petScale,
            height: 74 * petScale)
    }

    override func draw(_ dirtyRect: NSRect) {
        super.draw(dirtyRect)
        drawBubble()
        drawPet()
        if panelVisible {
            drawPlayer()
        }
    }

    private func drawPet() {
        guard atlas.frames.indices.contains(currentFrame) else { return }
        let image = atlas.frames[currentFrame]
        guard let context = NSGraphicsContext.current?.cgContext else { return }
        context.saveGState()
        if facingLeft {
            context.translateBy(x: petRect.maxX, y: 0)
            context.scaleBy(x: -1, y: 1)
            image.draw(
                in: NSRect(
                    x: 0,
                    y: petRect.minY,
                    width: petRect.width,
                    height: petRect.height),
                from: .zero,
                operation: .sourceOver,
                fraction: 1,
                respectFlipped: true,
                hints: nil)
        } else {
            image.draw(
                in: petRect,
                from: .zero,
                operation: .sourceOver,
                fraction: 1,
                respectFlipped: true,
                hints: nil)
        }
        context.restoreGState()
    }

    private func drawBubble() {
        guard let lyric = currentLyric, !bubbleRect.isEmpty else { return }
        let path = NSBezierPath(
            roundedRect: bubbleRect,
            xRadius: 16 * petScale,
            yRadius: 16 * petScale)
        NSGraphicsContext.saveGraphicsState()
        path.addClip()
        NSGradient(
            starting: NSColor(
                calibratedRed: 1.0,
                green: 0.86,
                blue: 0.90,
                alpha: 1),
            ending: .white)?.draw(in: bubbleRect, angle: 90)
        NSGraphicsContext.restoreGraphicsState()
        NSColor(
            calibratedRed: 0.85,
            green: 0.55,
            blue: 0.62,
            alpha: 1).setStroke()
        path.lineWidth = max(1, petScale)
        path.stroke()

        let paragraph = NSMutableParagraphStyle()
        paragraph.alignment = .center
        paragraph.lineBreakMode = .byWordWrapping
        let lyricAttributes: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(
                ofSize: 13 * petScale,
                weight: .semibold),
            .foregroundColor: NSColor(
                calibratedWhite: 0.12,
                alpha: 1),
            .paragraphStyle: paragraph
        ]
        let sourceAttributes: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: 10 * petScale),
            .foregroundColor: NSColor(
                calibratedRed: 0.48,
                green: 0.27,
                blue: 0.32,
                alpha: 1),
            .paragraphStyle: paragraph
        ]
        (lyric.text as NSString).draw(
            in: bubbleRect.insetBy(
                dx: 12 * petScale,
                dy: 9 * petScale),
            withAttributes: lyricAttributes)
        ("—— 孙燕姿《\(lyric.song)》" as NSString).draw(
            in: NSRect(
                x: bubbleRect.minX + 8 * petScale,
                y: bubbleRect.maxY - 20 * petScale,
                width: bubbleRect.width - 16 * petScale,
                height: 16 * petScale),
            withAttributes: sourceAttributes)
    }

    private func drawPlayer() {
        let rect = playerRect
        let path = NSBezierPath(
            roundedRect: rect,
            xRadius: 18 * petScale,
            yRadius: 18 * petScale)
        NSGraphicsContext.saveGraphicsState()
        path.addClip()
        NSGradient(
            starting: NSColor(
                calibratedRed: 0.08,
                green: 0.08,
                blue: 0.18,
                alpha: 0.98),
            ending: NSColor(
                calibratedRed: 0.22,
                green: 0.12,
                blue: 0.16,
                alpha: 0.98))?.draw(in: rect, angle: 0)
        NSGraphicsContext.restoreGraphicsState()

        let paragraph = NSMutableParagraphStyle()
        paragraph.alignment = .center
        paragraph.lineBreakMode = .byTruncatingTail
        let titleAttributes: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(
                ofSize: 9.5 * petScale,
                weight: .medium),
            .foregroundColor: NSColor.white,
            .paragraphStyle: paragraph
        ]
        (music.title as NSString).draw(
            in: NSRect(
                x: rect.minX + 10 * petScale,
                y: rect.minY + 4 * petScale,
                width: rect.width - 20 * petScale,
                height: 14 * petScale),
            withAttributes: titleAttributes)

        let labels = [
            music.shuffle ? "⇄" : "↝",
            "◀︎",
            music.isPlaying ? "Ⅱ" : "▶︎",
            "▶︎",
            "■",
            music.player.isMuted ? "×" : "◖"
        ]
        for (index, label) in labels.enumerated() {
            let button = playerButtonRect(index)
            if index == 2 {
                NSColor(
                    calibratedRed: 0.39,
                    green: 0.43,
                    blue: 0.95,
                    alpha: 1).setFill()
                NSBezierPath(
                    roundedRect: button,
                    xRadius: button.height / 2,
                    yRadius: button.height / 2).fill()
            }
            let attributes: [NSAttributedString.Key: Any] = [
                .font: NSFont.systemFont(
                    ofSize: (index == 2 ? 13 : 12) * petScale,
                    weight: .semibold),
                .foregroundColor: NSColor.white,
                .paragraphStyle: paragraph
            ]
            (label as NSString).draw(
                in: button.offsetBy(dx: 0, dy: 4 * petScale),
                withAttributes: attributes)
        }

        let bar = progressRect
        NSColor(calibratedWhite: 0.48, alpha: 0.7).setFill()
        NSBezierPath(
            roundedRect: bar,
            xRadius: 2 * petScale,
            yRadius: 2 * petScale).fill()
        let played = NSRect(
            x: bar.minX,
            y: bar.minY,
            width: bar.width * music.progress,
            height: bar.height)
        NSColor.white.setFill()
        NSBezierPath(
            roundedRect: played,
            xRadius: 2 * petScale,
            yRadius: 2 * petScale).fill()
        let thumb = NSRect(
            x: bar.minX + bar.width * music.progress - 4 * petScale,
            y: bar.midY - 4 * petScale,
            width: 8 * petScale,
            height: 8 * petScale)
        NSBezierPath(ovalIn: thumb).fill()
    }

    private func playerButtonRect(_ index: Int) -> NSRect {
        let rect = playerRect
        let width = 34 * petScale
        let gap = 5 * petScale
        let total = width * 6 + gap * 5
        return NSRect(
            x: rect.midX - total / 2 + CGFloat(index) * (width + gap),
            y: rect.minY + 19 * petScale,
            width: width,
            height: 24 * petScale)
    }

    private var progressRect: NSRect {
        NSRect(
            x: playerRect.minX + 16 * petScale,
            y: playerRect.maxY - 9 * petScale,
            width: playerRect.width - 32 * petScale,
            height: 3 * petScale)
    }

    override func mouseDown(with event: NSEvent) {
        let point = convert(event.locationInWindow, from: nil)
        pressedPanelControl = false
        if panelVisible {
            for index in 0..<6 where playerButtonRect(index).contains(point) {
                pressedPanelControl = true
                handlePlayerButton(index)
                return
            }
            if progressRect.insetBy(dx: 0, dy: -8 * petScale).contains(point) {
                pressedPanelControl = true
                let fraction = (point.x - progressRect.minX) / progressRect.width
                music.seek(fraction: Double(fraction))
                needsDisplay = true
                return
            }
        }
        if !bubbleRect.isEmpty, bubbleRect.contains(point) {
            pressedPanelControl = true
            if let lyric = currentLyric, !music.play(songTitle: lyric.song) {
                showStatus("未在“我的音乐”中找到《\(lyric.song)》")
            }
            return
        }
        mouseDownScreen = NSEvent.mouseLocation
        mouseDownOrigin = window?.frame.origin ?? .zero
        didDrag = false
    }

    override func mouseDragged(with event: NSEvent) {
        guard !pressedPanelControl else { return }
        let now = NSEvent.mouseLocation
        let delta = NSPoint(
            x: now.x - mouseDownScreen.x,
            y: now.y - mouseDownScreen.y)
        if !didDrag, abs(delta.x) + abs(delta.y) > 4 {
            didDrag = true
            state = .drag
            sequenceIndex = 0
        }
        guard didDrag else { return }
        facingLeft = delta.x < 0
        window?.setFrameOrigin(NSPoint(
            x: mouseDownOrigin.x + delta.x,
            y: mouseDownOrigin.y + delta.y))
    }

    override func mouseUp(with event: NSEvent) {
        guard !pressedPanelControl else { return }
        if didDrag {
            state = .neutral
            currentFrame = 0
            saveWindowPosition()
        } else {
            showRandomLyric()
            state = .click
            currentFrame = 1
            clickEnds = Date().addingTimeInterval(3.6)
        }
        didDrag = false
        scheduleBlink()
        scheduleIdle()
        needsDisplay = true
    }

    override func rightMouseDown(with event: NSEvent) {
        let menu = buildContextMenu()
        NSMenu.popUpContextMenu(menu, with: event, for: self)
    }

    override func scrollWheel(with event: NSEvent) {
        let direction: CGFloat = event.scrollingDeltaY >= 0 ? 0.08 : -0.08
        setScale(petScale + direction)
    }

    override func mouseMoved(with event: NSEvent) {
        let point = convert(event.locationInWindow, from: nil)
        if petRect.contains(point) {
            if !panelVisible, hoverTimer == nil {
                hoverTimer = Timer.scheduledTimer(
                    withTimeInterval: 0.6,
                    repeats: false
                ) { [weak self] _ in
                    self?.panelVisible = true
                    self?.hoverTimer = nil
                    self?.needsDisplay = true
                }
            }
        } else {
            hoverTimer?.invalidate()
            hoverTimer = nil
            if panelVisible, !playerRect.contains(point) {
                panelVisible = false
                needsDisplay = true
            }
        }
    }

    override func mouseExited(with event: NSEvent) {
        hoverTimer?.invalidate()
        hoverTimer = nil
        panelVisible = false
        needsDisplay = true
    }

    private func handlePlayerButton(_ index: Int) {
        switch index {
        case 0: music.toggleShuffle()
        case 1: music.previous()
        case 2: music.toggle()
        case 3: music.next()
        case 4: music.stop()
        case 5: music.toggleMute()
        default: break
        }
        needsDisplay = true
    }

    private func tick() {
        if currentLyric != nil, Date() >= lyricEnds {
            currentLyric = nil
        }
        switch state {
        case .drag:
            currentFrame = 8 + (sequenceIndex % 8)
            sequenceIndex += 1
        case .click:
            currentFrame = 1
            if Date() >= clickEnds {
                state = .neutral
                currentFrame = 0
                scheduleBlink()
                scheduleIdle()
            }
        case .blink, .idle:
            if sequenceIndex < sequence.count {
                currentFrame = sequence[sequenceIndex]
                sequenceIndex += 1
            } else {
                let finishedState = state
                state = .neutral
                currentFrame = 0
                if finishedState == .blink {
                    scheduleBlink()
                } else {
                    scheduleIdle()
                }
            }
        case .neutral:
            currentFrame = 0
            if Date() >= nextIdle {
                state = .idle
                sequence = idleSequences[
                    idleSequenceIndex % idleSequences.count]
                idleSequenceIndex += 1
                sequenceIndex = 0
            } else if Date() >= nextBlink {
                state = .blink
                sequence = [1, 2, 1, 0]
                sequenceIndex = 0
            }
        }
        needsDisplay = true
    }

    private func scheduleBlink() {
        nextBlink = Date().addingTimeInterval(
            Double.random(in: 2.8...3.6))
    }

    private func scheduleIdle() {
        nextIdle = Date().addingTimeInterval(
            Double.random(in: 8...21))
    }

    private func loadLyrics() {
        guard
            let url = Bundle.main.url(
                forResource: "lyrics",
                withExtension: "json"),
            let data = try? Data(contentsOf: url),
            let decoded = try? JSONDecoder().decode([Lyric].self, from: data)
        else {
            return
        }
        lyrics = decoded
    }

    private func showRandomLyric() {
        guard !lyrics.isEmpty else { return }
        var next = lyrics.randomElement()!
        if lyrics.count > 1 {
            while next.text == currentLyric?.text {
                next = lyrics.randomElement()!
            }
        }
        currentLyric = next
        lyricEnds = Date().addingTimeInterval(8)
    }

    private func showStatus(_ text: String) {
        currentLyric = Lyric(text: text, song: "")
        lyricEnds = Date().addingTimeInterval(4)
        needsDisplay = true
    }

    private func setScale(_ value: CGFloat) {
        petScale = max(0.55, min(2.0, value))
        UserDefaults.standard.set(Double(petScale), forKey: "petScale")
        guard let window else { return }
        let topLeft = NSPoint(x: window.frame.minX, y: window.frame.maxY)
        window.setContentSize(Self.windowSize(scale: petScale))
        window.setFrameTopLeftPoint(topLeft)
        needsDisplay = true
    }

    static func windowSize(scale: CGFloat) -> NSSize {
        NSSize(width: 340 * scale, height: 360 * scale)
    }

    private func saveWindowPosition() {
        guard let window else { return }
        UserDefaults.standard.set(window.frame.origin.x, forKey: "windowX")
        UserDefaults.standard.set(window.frame.origin.y, forKey: "windowY")
    }

    private func buildContextMenu() -> NSMenu {
        let menu = NSMenu()
        let sizeMenu = NSMenu()
        for (title, scale) in [
            ("小", 0.75), ("中", 1.0), ("大", 1.35), ("超大", 1.7)
        ] {
            let item = NSMenuItem(
                title: title,
                action: #selector(changeSize(_:)),
                keyEquivalent: "")
            item.target = self
            item.representedObject = NSNumber(value: scale)
            sizeMenu.addItem(item)
        }
        let sizeRoot = NSMenuItem(
            title: "调整大小",
            action: nil,
            keyEquivalent: "")
        sizeRoot.submenu = sizeMenu
        menu.addItem(sizeRoot)

        let topmost = NSMenuItem(
            title: "始终置顶",
            action: #selector(toggleTopmost(_:)),
            keyEquivalent: "")
        topmost.target = self
        topmost.state = window?.level == .floating ? .on : .off
        menu.addItem(topmost)

        let autoStart = NSMenuItem(
            title: "开机自启动",
            action: #selector(toggleAutostart(_:)),
            keyEquivalent: "")
        autoStart.target = self
        autoStart.state = LaunchAgent.isEnabled ? .on : .off
        menu.addItem(autoStart)
        menu.addItem(.separator())

        let libraryMenu = NSMenu()
        let importItem = NSMenuItem(
            title: "添加本地音乐…",
            action: #selector(importMusic(_:)),
            keyEquivalent: "")
        importItem.target = self
        libraryMenu.addItem(importItem)
        libraryMenu.addItem(.separator())
        if music.tracks.isEmpty {
            let empty = NSMenuItem(
                title: "尚未添加歌曲",
                action: nil,
                keyEquivalent: "")
            empty.isEnabled = false
            libraryMenu.addItem(empty)
        } else {
            for url in music.tracks {
                let item = NSMenuItem(
                    title: url.deletingPathExtension().lastPathComponent,
                    action: #selector(playTrack(_:)),
                    keyEquivalent: "")
                item.target = self
                item.representedObject = url
                libraryMenu.addItem(item)
            }
        }
        let libraryRoot = NSMenuItem(
            title: "我的音乐",
            action: nil,
            keyEquivalent: "")
        libraryRoot.submenu = libraryMenu
        menu.addItem(libraryRoot)

        let playbackMenu = NSMenu()
        let current = NSMenuItem(
            title: music.title,
            action: nil,
            keyEquivalent: "")
        current.isEnabled = false
        playbackMenu.addItem(current)
        playbackMenu.addItem(.separator())
        for (title, action) in [
            ("上一首", #selector(previousTrack(_:))),
            (music.isPlaying ? "暂停" : "播放", #selector(togglePlayback(_:))),
            ("下一首", #selector(nextTrack(_:))),
            ("停止", #selector(stopPlayback(_:)))
        ] {
            let item = NSMenuItem(
                title: title,
                action: action,
                keyEquivalent: "")
            item.target = self
            playbackMenu.addItem(item)
        }
        let playbackRoot = NSMenuItem(
            title: "播放控制",
            action: nil,
            keyEquivalent: "")
        playbackRoot.submenu = playbackMenu
        menu.addItem(playbackRoot)
        menu.addItem(.separator())

        let exit = NSMenuItem(
            title: "退出程序",
            action: #selector(quit(_:)),
            keyEquivalent: "")
        exit.target = self
        menu.addItem(exit)
        return menu
    }

    @objc private func changeSize(_ sender: NSMenuItem) {
        guard let value = sender.representedObject as? NSNumber else { return }
        setScale(CGFloat(value.doubleValue))
    }

    @objc private func toggleTopmost(_ sender: NSMenuItem) {
        guard let window else { return }
        let enabled = window.level != .floating
        window.level = enabled ? .floating : .normal
        UserDefaults.standard.set(enabled, forKey: "topmost")
    }

    @objc private func toggleAutostart(_ sender: NSMenuItem) {
        LaunchAgent.setEnabled(!LaunchAgent.isEnabled)
    }

    @objc private func importMusic(_ sender: NSMenuItem) {
        music.importFiles(owner: window)
    }

    @objc private func playTrack(_ sender: NSMenuItem) {
        guard let url = sender.representedObject as? URL else { return }
        music.play(url: url)
    }

    @objc private func previousTrack(_ sender: NSMenuItem) {
        music.previous()
    }

    @objc private func togglePlayback(_ sender: NSMenuItem) {
        music.toggle()
    }

    @objc private func nextTrack(_ sender: NSMenuItem) {
        music.next()
    }

    @objc private func stopPlayback(_ sender: NSMenuItem) {
        music.stop()
    }

    @objc private func quit(_ sender: NSMenuItem) {
        NSApp.terminate(nil)
    }
}

private enum LaunchAgent {
    private static let identifier = "com.lemmoaeen.stefanie"

    private static var fileURL: URL {
        FileManager.default.homeDirectoryForCurrentUser
            .appendingPathComponent("Library/LaunchAgents", isDirectory: true)
            .appendingPathComponent("\(identifier).plist")
    }

    static var isEnabled: Bool {
        FileManager.default.fileExists(atPath: fileURL.path)
    }

    static func setEnabled(_ enabled: Bool) {
        let manager = FileManager.default
        if !enabled {
            try? manager.removeItem(at: fileURL)
            return
        }
        let executable = Bundle.main.executablePath ?? ""
        let escaped = executable
            .replacingOccurrences(of: "&", with: "&amp;")
            .replacingOccurrences(of: "<", with: "&lt;")
            .replacingOccurrences(of: ">", with: "&gt;")
        let plist = """
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" \
        "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0">
        <dict>
          <key>Label</key><string>\(identifier)</string>
          <key>ProgramArguments</key>
          <array><string>\(escaped)</string></array>
          <key>RunAtLoad</key><true/>
        </dict>
        </plist>
        """
        do {
            try manager.createDirectory(
                at: fileURL.deletingLastPathComponent(),
                withIntermediateDirectories: true)
            try plist.write(
                to: fileURL,
                atomically: true,
                encoding: .utf8)
        } catch {
            NSSound.beep()
        }
    }
}

@main
private final class AppDelegate: NSObject, NSApplicationDelegate {
    private var panel: NSPanel?
    private var view: PetView?

    func applicationDidFinishLaunching(_ notification: Notification) {
        let bundleIdentifier = Bundle.main.bundleIdentifier ?? ""
        if let existing = NSRunningApplication
            .runningApplications(withBundleIdentifier: bundleIdentifier)
            .first(where: {
                $0.processIdentifier != ProcessInfo.processInfo.processIdentifier
            }) {
            existing.activate(options: [.activateIgnoringOtherApps])
            NSApp.terminate(nil)
            return
        }

        guard let atlas = SpriteAtlas() else {
            let alert = NSAlert()
            alert.messageText = "无法加载角色精灵图"
            alert.runModal()
            NSApp.terminate(nil)
            return
        }

        NSApp.setActivationPolicy(.accessory)
        let music = MusicController()
        let scale = CGFloat(
            max(0.55, min(
                2.0,
                UserDefaults.standard.double(forKey: "petScale") == 0
                    ? 1.0
                    : UserDefaults.standard.double(forKey: "petScale"))))
        let size = PetView.windowSize(scale: scale)
        let panel = NSPanel(
            contentRect: NSRect(origin: .zero, size: size),
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false)
        panel.isOpaque = false
        panel.backgroundColor = .clear
        panel.hasShadow = false
        panel.hidesOnDeactivate = false
        panel.isFloatingPanel = true
        panel.becomesKeyOnlyIfNeeded = true
        panel.level = UserDefaults.standard.object(
            forKey: "topmost") == nil ||
            UserDefaults.standard.bool(forKey: "topmost")
            ? .floating
            : .normal
        panel.collectionBehavior = [
            .canJoinAllSpaces,
            .fullScreenAuxiliary
        ]

        let view = PetView(
            frame: NSRect(origin: .zero, size: size),
            atlas: atlas,
            music: music)
        panel.contentView = view
        panel.acceptsMouseMovedEvents = true

        let defaults = UserDefaults.standard
        if defaults.object(forKey: "windowX") != nil,
           defaults.object(forKey: "windowY") != nil {
            panel.setFrameOrigin(NSPoint(
                x: defaults.double(forKey: "windowX"),
                y: defaults.double(forKey: "windowY")))
        } else if let screen = NSScreen.main {
            panel.setFrameOrigin(NSPoint(
                x: screen.visibleFrame.maxX - size.width - 30,
                y: screen.visibleFrame.minY + 30))
        }
        panel.orderFrontRegardless()
        self.panel = panel
        self.view = view
    }

    func applicationWillTerminate(_ notification: Notification) {
        guard let panel else { return }
        UserDefaults.standard.set(panel.frame.origin.x, forKey: "windowX")
        UserDefaults.standard.set(panel.frame.origin.y, forKey: "windowY")
    }
}
