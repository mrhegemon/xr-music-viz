import AVFoundation

struct PhosphorAudioFrame {
    var scope = [Float](repeating: 0, count: 24)
    var bass: Float = 0
    var energy: Float = 0
    var sparkle: Float = 0
}

@MainActor
final class PhosphorAudio {
    private let player: AVAudioPlayer
    private let samples: [Float]
    private let sampleRate: Double
    private let frames: [PhosphorAudioFrame]
    private static let framesPerSecond = 60.0

    init() throws {
        guard let url = Bundle.main.url(forResource: "PhosphorDemo", withExtension: "m4a") else {
            throw CocoaError(.fileNoSuchFile)
        }
        let file = try AVAudioFile(forReading: url)
        let format = file.processingFormat
        guard let buffer = AVAudioPCMBuffer(pcmFormat: format, frameCapacity: AVAudioFrameCount(file.length)) else {
            throw CocoaError(.fileReadCorruptFile)
        }
        try file.read(into: buffer)
        guard let channels = buffer.floatChannelData, buffer.frameLength > 0 else {
            throw CocoaError(.fileReadCorruptFile)
        }
        let count = Int(buffer.frameLength)
        let stereo = format.channelCount > 1
        samples = (0..<count).map { index in
            stereo ? (channels[0][index] + channels[1][index]) * 0.5 : channels[0][index]
        }
        sampleRate = format.sampleRate
        frames = Self.analyze(samples, at: sampleRate)

        player = try AVAudioPlayer(contentsOf: url)
        player.numberOfLoops = -1
        player.volume = 0.55
        player.prepareToPlay()
        player.play()
    }

    func setAudible(_ enabled: Bool) { player.volume = enabled ? 0.55 : 0 }
    func stop() { player.stop() }

    func frame() -> PhosphorAudioFrame {
        let frame = Int(player.currentTime * Self.framesPerSecond) % frames.count
        var result = frames[frame]
        let now = Int(player.currentTime * sampleRate)
        for i in result.scope.indices {
            let start = now - (result.scope.count - i) * 8
            var sum: Float = 0
            for index in start..<(start + 8) {
                sum += samples[(index % samples.count + samples.count) % samples.count]
            }
            result.scope[i] = max(-1, min(1, sum * 0.32))
        }
        return result
    }

    private static func analyze(_ samples: [Float], at rate: Double) -> [PhosphorAudioFrame] {
        let window = max(1, Int(rate / framesPerSecond))
        let bassCoefficient = Float(1 - exp(-2 * .pi * 130 / rate))
        let midCoefficient = Float(1 - exp(-2 * .pi * 3100 / rate))
        var low: Float = 0
        var mid: Float = 0
        var frames: [PhosphorAudioFrame] = []
        for start in stride(from: 0, to: samples.count, by: window) {
            let end = min(samples.count, start + window)
            var power: Float = 0
            var bass: Float = 0
            var high: Float = 0
            for sample in samples[start..<end] {
                low += (sample - low) * bassCoefficient
                mid += (sample - mid) * midCoefficient
                power += sample * sample
                bass += low * low
                high += (sample - mid) * (sample - mid)
            }
            let n = Float(end - start)
            frames.append(PhosphorAudioFrame(
                bass: min(1, sqrt(bass / n) * 4.6),
                energy: min(1, sqrt(power / n) * 3.2),
                sparkle: min(1, sqrt(high / n) * 7.5)
            ))
        }
        return frames
    }
}
