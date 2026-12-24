import OSLog
import RealityKit
import SwiftUI

enum ChandelierEffect: String, CaseIterable {
    case phosphor = "Phosphor"
    case fractal = "Prism Fractal"
}

enum ChandelierSize: String, CaseIterable {
    case small = "Small"
    case medium = "Medium"
    case large = "Large"

    var meterScale: Float {
        switch self {
        case .small: 0.32
        case .medium: 0.50
        case .large: 0.68
        }
    }
}

@MainActor
@Observable
final class Placement {
    enum Space { case closed, opening, open }

    static let preview = SIMD3<Float>(0.68, 1.47, -1.83)
    static let surfaceDepth: Float = -1.83

    var space: Space = .closed
    var point: SIMD3<Float>?
    var audioEnabled = true
    var effect = ChandelierEffect.phosphor
    var size = ChandelierSize.medium

    func place(at location: SIMD3<Float>) {
        point = [location.x, location.y, Self.surfaceDepth]
        Logger(subsystem: "com.mrhegemon.xrmusicviz.vision-prototype", category: "Placement")
            .notice("Placed Phosphor Chandelier at x=\(location.x, privacy: .public) y=\(location.y, privacy: .public)")
    }
}

@main
struct VibeVisionApp: App {
    @State private var placement = Placement()
    @State private var style: ImmersionStyle = .mixed

    var body: some SwiftUI.Scene {
        WindowGroup {
            ControlPanel(placement: placement)
        }
        .defaultSize(width: 420, height: 280)
        .windowResizability(.contentSize)

        ImmersiveSpace(id: "phosphor-room") {
            PhosphorRoom(placement: placement)
        }
        .immersionStyle(selection: $style, in: .mixed)
    }
}

struct ControlPanel: View {
    @Bindable var placement: Placement
    private let log = Logger(subsystem: "com.mrhegemon.xrmusicviz.vision-prototype", category: "Room")
    @Environment(\.openImmersiveSpace) private var openSpace
    @Environment(\.dismissImmersiveSpace) private var dismissSpace

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Phosphor Chandelier")
                .font(.title2.weight(.semibold))
            Text(placement.space == .open
                 ? (placement.point == nil ? "Look near the guide and pinch to place." : "Chandelier placed.")
                 : "Set a music-reactive chandelier in your room.")
                .foregroundStyle(.secondary)
                .accessibilityIdentifier("placementStatus")
                .fixedSize(horizontal: false, vertical: true)

            Picker("Visual", selection: $placement.effect) {
                ForEach(ChandelierEffect.allCases, id: \.self) { effect in
                    Text(effect.rawValue).tag(effect)
                }
            }
            .pickerStyle(.segmented)

            if placement.space == .open {
                Picker("Scale", selection: $placement.size) {
                    ForEach(ChandelierSize.allCases, id: \.self) { size in
                        Text(size.rawValue).tag(size)
                    }
                }
                .pickerStyle(.segmented)
            }

            HStack {
                Button(placement.space == .open ? "Close room" : placement.space == .opening ? "Opening room…" : "Open room") {
                    Task { await toggleRoom() }
                }
                .buttonStyle(.borderedProminent)
                .disabled(placement.space == .opening)
                .accessibilityIdentifier("toggleRoom")

                if placement.space == .open {
                    Button("Move") { placement.point = nil }
                        .disabled(placement.point == nil)
                        .accessibilityIdentifier("moveChandelier")

                    Button {
                        placement.audioEnabled.toggle()
                    } label: {
                        Image(systemName: placement.audioEnabled ? "speaker.wave.2.fill" : "speaker.slash.fill")
                    }
                    .accessibilityLabel(placement.audioEnabled ? "Mute demo music" : "Unmute demo music")
                }
            }
        }
        .padding(24)
        .frame(width: 420, alignment: .leading)
        .frame(minHeight: 218, alignment: .leading)
        #if DEBUG && targetEnvironment(simulator)
        .task {
            if ProcessInfo.processInfo.arguments.contains("--open-room"), placement.space == .closed {
                if ProcessInfo.processInfo.arguments.contains("--fractal") { placement.effect = .fractal }
                await toggleRoom()
            }
        }
        #endif
    }

    private func toggleRoom() async {
        switch placement.space {
        case .closed:
            log.notice("Opening mixed immersive space")
            placement.space = .opening
            switch await openSpace(id: "phosphor-room") {
            case .opened:
                placement.space = .open
                log.notice("Mixed immersive space opened")
            case .userCancelled, .error:
                placement.space = .closed
                log.warning("Mixed immersive space did not open")
            @unknown default:
                placement.space = .closed
            }
        case .open:
            await dismissSpace()
            placement.space = .closed
        case .opening:
            break
        }
    }
}

struct PhosphorRoom: View {
    let placement: Placement
    @State private var stage: PhosphorStage?
    @State private var updates: EventSubscription?

    var body: some View {
        RealityView { content in
            do {
                let scene = try PhosphorStage()
                stage = scene
                content.add(scene.root)
                updates = content.subscribe(to: SceneEvents.Update.self) { event in
                    let delta = Float(event.deltaTime)
                    Task { @MainActor in scene.tick(delta) }
                }
                scene.setPlacement(placement.point)
                scene.setAudioEnabled(placement.audioEnabled)
                scene.setAppearance(effect: placement.effect, size: placement.size)
            } catch {
                Logger(subsystem: "com.mrhegemon.xrmusicviz.vision-prototype", category: "Rendering")
                    .error("Could not build Phosphor Chandelier: \(error.localizedDescription, privacy: .public)")
            }
        } update: { _ in
            stage?.setPlacement(placement.point)
            stage?.setAudioEnabled(placement.audioEnabled)
            stage?.setAppearance(effect: placement.effect, size: placement.size)
        }
        .gesture(SpatialTapGesture().targetedToAnyEntity().onEnded { value in
            guard value.entity.name == PhosphorStage.placementTarget, placement.point == nil else { return }
            placement.place(at: value.convert(value.location3D, from: .local, to: .scene))
        })
        .onDisappear {
            updates?.cancel()
            updates = nil
            stage?.stop()
            stage = nil
            placement.point = nil
            placement.space = .closed
        }
    }
}
