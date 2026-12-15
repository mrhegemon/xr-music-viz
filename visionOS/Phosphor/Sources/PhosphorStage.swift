import RealityKit
import simd
import UIKit

@MainActor
final class PhosphorStage {
    static let placementTarget = "chandelier-placement-surface"
    let root = Entity()

    private let chandelier = Entity()
    private let fixture = Entity()
    private let guide = Entity()
    private let target = Entity()
    private let ribbons: PhosphorRibbons
    private let fractal: PrismFractal
    private let audio: PhosphorAudio

    private var crystals: [(entity: Entity, rest: SIMD3<Float>, tier: Int, phase: Float)] = []
    private var age: Float = 0
    private var yaw: Float = 0
    private var bass: Float = 0
    private var shimmer: Float = 0
    private var lastPlacement: SIMD3<Float>?
    private var effect = ChandelierEffect.phosphor

    init() throws {
        ribbons = try PhosphorRibbons()
        fractal = try PrismFractal()
        audio = try PhosphorAudio()
        root.addChild(chandelier)
        root.addChild(target)
        root.addChild(guide)
        chandelier.addChild(fixture)
        chandelier.addChild(ribbons.entity)
        chandelier.addChild(fractal.entity)
        fractal.entity.isEnabled = false
        chandelier.scale = SIMD3(repeating: ChandelierSize.medium.meterScale)
        chandelier.position = Placement.preview

        target.name = Self.placementTarget
        target.position = [0.10, 1.53, Placement.surfaceDepth - 0.05]
        target.components.set(InputTargetComponent())
        target.components.set(CollisionComponent(shapes: [.generateBox(size: [2.28, 1.35, 0.02])]))

        try buildFixture()
        try buildGuide()
        ribbons.refresh(delta: 0, frame: audio.frame(), bass: 0, shimmer: 0)
    }

    func setPlacement(_ point: SIMD3<Float>?) {
        guard lastPlacement != point else { return }
        lastPlacement = point
        if let point {
            chandelier.position = point
        } else {
            chandelier.position = Placement.preview
        }
        guide.isEnabled = point == nil
        target.isEnabled = point == nil
    }

    func setAudioEnabled(_ enabled: Bool) { audio.setAudible(enabled) }
    func stop() { audio.stop() }

    func setAppearance(effect: ChandelierEffect, size: ChandelierSize) {
        self.effect = effect
        chandelier.scale = SIMD3(repeating: size.meterScale)
        ribbons.entity.isEnabled = effect == .phosphor
        fractal.entity.isEnabled = effect == .fractal
    }

    func tick(_ delta: Float) {
        let dt = min(max(delta, 0), 0.06)
        age += dt
        let frame = audio.frame()
        bass += (frame.bass - bass) * min(1, dt * 15)
        shimmer += (frame.sparkle - shimmer) * min(1, dt * 23)
        yaw += dt * (0.07 + 0.14 * frame.energy)
        fixture.orientation = simd_quatf(angle: yaw, axis: [0, 1, 0])
        for drop in crystals {
            let push = bass * (1 - 0.14 * Float(drop.tier))
            let sway = sin(age * (1.65 + 0.35 * Float(drop.tier)) + drop.phase)
            var location = drop.rest
            location.y -= push * 0.065 + sway * 0.016
            location.x += sway * (0.025 + push * 0.02)
            drop.entity.position = location
            drop.entity.orientation = simd_quatf(angle: 0.16 * sway, axis: [0, 0, 1])
            drop.entity.scale = SIMD3(repeating: 1 + 0.07 * shimmer)
        }
        switch effect {
        case .phosphor:
            ribbons.refresh(delta: dt, frame: frame, bass: bass, shimmer: shimmer)
        case .fractal:
            fractal.tick(age: age, bass: bass, shimmer: shimmer)
        }
    }

    private func buildFixture() throws {
        // Match the three tier profiles and pendant in the Unity chandelier.
        let tiers = [
            Tier(count: 8, radius: 0.30, top: 0.58, cord: 0.74, width: 0.088, height: 0.23),
            Tier(count: 12, radius: 0.57, top: 0.43, cord: 0.50, width: 0.080, height: 0.21),
            Tier(count: 16, radius: 0.86, top: 0.25, cord: 0.27, width: 0.072, height: 0.185),
        ]
        let brass = glow(rgb(0.92, 0.66, 0.34), opacity: 0.9)
        let cordMaterial = glow(rgb(0.72, 0.62, 0.79), opacity: 0.68)
        let candleMaterial = glow(rgb(1.0, 0.88, 0.64))
        let cordMesh = MeshResource.generateCylinder(height: 1, radius: 0.0026)
        let candleMesh = MeshResource.generateSphere(radius: 0.017)

        for (index, tier) in tiers.enumerated() {
            let ring = (0...96).map { i in
                radial(angle: Float(i) / 96 * 2 * .pi, radius: tier.radius, height: tier.top)
            }
            fixture.addChild(ModelEntity(mesh: try tube(ring, radius: 0.010), materials: [brass]))
            for i in 0..<tier.count {
                let angle = Float(i) / Float(tier.count) * 2 * .pi
                let phase = Float(i) * 2.39996 + Float(index)
                let anchor = radial(angle: angle, radius: tier.radius, height: tier.top)
                let bottom = anchor - [0, tier.cord + 0.045 * sin(phase), 0]
                let cord = ModelEntity(mesh: cordMesh, materials: [cordMaterial])
                cord.position = (anchor + bottom) * 0.5
                cord.scale.y = anchor.y - bottom.y
                fixture.addChild(cord)

                let crystal = try makeCrystal(width: tier.width, height: tier.height, hue: 0.64 + 0.08 * Float(index) + 0.045 * sin(phase))
                crystal.position = bottom - [0, tier.height * 0.42, 0]
                fixture.addChild(crystal)
                crystals.append((crystal, crystal.position, index, phase))

                let candle = ModelEntity(mesh: candleMesh, materials: [candleMaterial])
                candle.position = anchor + [0, 0.040, 0]
                candle.scale.y = 1.65
                fixture.addChild(candle)

                let garland = (0...8).map { step in
                    let t = Float(step) / 8
                    let next = angle + t * 2 * .pi / Float(tier.count)
                    return radial(angle: next, radius: tier.radius, height: tier.top - 0.08 * sin(.pi * t) - 0.027)
                }
                fixture.addChild(ModelEntity(mesh: try tube(garland, radius: 0.0035), materials: [cordMaterial]))
            }
        }

        for arm in 0..<8 {
            let angle = Float(arm) / 8 * 2 * .pi
            let points = (0...22).map { index in
                let t = Float(index) / 22
                let height = 0.75 - 0.50 * t + 0.14 * sin(.pi * t)
                return radial(angle: angle, radius: t * 0.86, height: height)
            }
            fixture.addChild(ModelEntity(mesh: try tube(points, radius: 0.006), materials: [brass]))
        }

        let spine = ModelEntity(mesh: cordMesh, materials: [brass])
        spine.position.y = 0.24
        spine.scale = [1.8, 1.25, 1.8]
        fixture.addChild(spine)
        let pendant = try makeCrystal(width: 0.13, height: 0.37, hue: 0.74)
        pendant.position.y = -0.48
        fixture.addChild(pendant)
        crystals.append((pendant, pendant.position, 0, 0))
    }

    private func buildGuide() throws {
        guide.position = target.position + [0, -0.34, 0.025]
        let white = glow(rgb(0.72, 0.94, 1), opacity: 0.83)
        for start in [Float(0), .pi / 2, .pi, .pi * 1.5] {
            let points = (0...12).map { index -> SIMD3<Float> in
                let angle = start + Float(index) / 12 * 0.94
                return [cos(angle) * 0.053, sin(angle) * 0.053, 0]
            }
            guide.addChild(ModelEntity(mesh: try tube(points, radius: 0.0025), materials: [white]))
        }
    }
}

@MainActor
private final class PrismFractal {
    let entity = Entity()
    private var layers: [ModelEntity] = []

    init() throws {
        entity.name = "Prism Fractal"
        let corners: [SIMD3<Float>] = [[0, 0.82, 0], [0.97, -0.34, 0],
                                      [-0.485, -0.34, 0.84], [-0.485, -0.34, -0.84]]
        let palette = [rgb(0.51, 0.27, 0.96), rgb(0.07, 0.68, 0.89), rgb(0.97, 0.32, 0.63)]
        var copies: [[SIMD3<Float>]] = [corners]
        for depth in palette.indices {
            let edges = copies.flatMap { tetrahedron in
                tetrahedron.indices.flatMap { start in
                    ((start + 1)..<tetrahedron.count).map { end in [tetrahedron[start], tetrahedron[end]] }
                }
            }
            let mesh = try tubes(edges, radius: 0.013 * pow(0.70, Float(depth)))
            let layer = ModelEntity(mesh: mesh,
                                    materials: [glow(palette[depth], opacity: 0.80, depthWrite: false)])
            layers.append(layer)
            entity.addChild(layer)
            copies = copies.flatMap { tetrahedron in
                tetrahedron.map { point in tetrahedron.map { (point + $0) * 0.5 } }
            }
        }
    }

    func tick(age: Float, bass: Float, shimmer: Float) {
        for (depth, layer) in layers.enumerated() {
            let level = Float(depth)
            let turn = age * (0.14 + level * 0.022)
            let swell = 1 + 0.14 * bass + 0.035 * level * shimmer
            layer.orientation = simd_quatf(angle: turn, axis: [0, 1, 0])
            layer.scale = SIMD3(repeating: swell)
        }
    }
}

private struct Tier {
    let count: Int
    let radius, top, cord, width, height: Float
}

@MainActor
private final class PhosphorRibbons {
    private struct Echo {
        var frame = PhosphorAudioFrame()
        var phase: Float = 0
        var bass: Float = 0
        var shimmer: Float = 0
    }

    private static let segments = 96
    private static let echoes = 6
    private static let rings = 3
    private static let sides = 4

    let entity: ModelEntity
    private let mesh: LowLevelMesh
    private var history = [Echo](repeating: Echo(), count: echoes)
    private var lastSample: Float = 0
    private var latest: Float = 0
    private var phase: Float = 0
    private var started = false

    init() throws {
        let strips = Self.echoes * Self.rings * 2
        let vertices = (Self.segments + 1) * Self.sides
        let indices = Self.segments * Self.sides * 6
        let description = LowLevelMesh.Descriptor(
            vertexCapacity: strips * vertices,
            vertexAttributes: [.init(semantic: .position, format: .float3, offset: 0)],
            vertexLayouts: [.init(bufferIndex: 0, bufferStride: MemoryLayout<SIMD3<Float>>.stride)],
            indexCapacity: strips * indices,
            indexType: .uint32
        )
        mesh = try LowLevelMesh(descriptor: description)
        mesh.withUnsafeMutableIndices { buffer in
            let data = buffer.bindMemory(to: UInt32.self)
            var cursor = 0
            for strip in 0..<strips {
                for segment in 0..<Self.segments {
                    for side in 0..<Self.sides {
                        let start = UInt32(strip * vertices + segment * Self.sides)
                        let a = start + UInt32(side)
                        let b = start + UInt32((side + 1) % Self.sides)
                        let c = start + UInt32(Self.sides + side)
                        let d = start + UInt32(Self.sides + (side + 1) % Self.sides)
                        data[cursor] = a
                        data[cursor + 1] = c
                        data[cursor + 2] = b
                        data[cursor + 3] = b
                        data[cursor + 4] = c
                        data[cursor + 5] = d
                        cursor += 6
                    }
                }
            }
        }
        let bounds = BoundingBox(min: [-1.7, -0.7, -1.7], max: [1.7, 1, 1.7])
        mesh.parts.replaceAll((0..<strips).map {
            .init(indexOffset: $0 * indices * MemoryLayout<UInt32>.stride, indexCount: indices,
                  materialIndex: $0, bounds: bounds)
        })
        let palette = [rgb(0.69, 0.48, 1), rgb(0.34, 0.91, 1), rgb(1, 0.48, 0.80)]
        var materials: [UnlitMaterial] = []
        for age in (0..<Self.echoes).reversed() {
            let fade = exp(-0.52 * Float(age))
            for tint in palette {
                materials.append(glow(tint, opacity: fade * 0.22, depthWrite: false))
                materials.append(glow(tint, opacity: fade * 0.94, depthWrite: false))
            }
        }
        entity = ModelEntity(mesh: try MeshResource(from: mesh), materials: materials)
        entity.name = "Phosphor trails"
    }

    func refresh(delta: Float, frame: PhosphorAudioFrame, bass: Float, shimmer: Float) {
        phase += delta * (0.54 + 0.95 * frame.energy)
        latest += delta
        lastSample += delta
        let present = Echo(frame: frame, phase: phase, bass: bass, shimmer: shimmer)
        if !started {
            history = Array(repeating: present, count: Self.echoes)
            started = true
        }
        // At simulator and headset rates, keep updates independent of RealityKit's event cadence.
        guard delta == 0 || latest >= 1 / 45 else { return }
        latest = 0
        if lastSample >= 0.058 {
            history.insert(present, at: 0)
            history.removeLast()
            lastSample.formTruncatingRemainder(dividingBy: 0.058)
        }

        mesh.replaceUnsafeMutableBytes(bufferIndex: 0) { buffer in
            let vertices = buffer.bindMemory(to: SIMD3<Float>.self)
            var cursor = 0
            for age in (0..<Self.echoes).reversed() {
                let state = age == 0 ? present : history[age - 1]
                for ring in 0..<Self.rings {
                    for glowWidth: Float in [0.019, 0.006] {
                        for step in 0...Self.segments {
                            let u = Float(step) / Float(Self.segments)
                            let sides = Self.crossSection(u: u, ring: Float(ring), age: Float(age),
                                                          state: state, width: glowWidth)
                            vertices[cursor] = sides.0
                            vertices[cursor + 1] = sides.1
                            vertices[cursor + 2] = sides.2
                            vertices[cursor + 3] = sides.3
                            cursor += Self.sides
                        }
                    }
                }
            }
        }
    }

    private static func crossSection(u: Float, ring: Float, age: Float, state: Echo, width: Float)
        -> (SIMD3<Float>, SIMD3<Float>, SIMD3<Float>, SIMD3<Float>) {
        // The radius and height follow the three ellipses in XrPhosphorChandelier.shader.
        let angle = u * 2 * .pi + state.phase * 0.31 + ring * 2.0944
        let sweep = u * 6 * .pi - state.phase * 1.7 + ring * 2.0944
        let wrapped = u + ring / 3
        let folded = (1 - abs((wrapped - floor(wrapped)) * 2 - 1)) * 23
        let index = Int(folded)
        let wave = state.frame.scope[index] +
            (state.frame.scope[min(index + 1, 23)] - state.frame.scope[index]) * (folded - Float(index))
        let radius = 0.82 + 0.105 * ring + 0.17 * state.bass
            + (0.11 + 0.10 * state.bass) * sin(sweep) + 0.105 * wave + 0.016 * age
        let height = 0.43 - ring * 0.19 + 0.20 * cos(2 * angle + ring)
            + (0.060 + 0.075 * state.frame.energy) * cos(sweep)
            + 0.095 * wave - 0.023 * age
        let centre = radial(angle: angle, radius: radius, height: height)
        let thickness = width * (1 + 0.7 * state.bass + 0.22 * state.shimmer)
        let outward = radial(angle: angle, radius: thickness, height: 0)
        let up = SIMD3<Float>(0, thickness, 0)
        return (centre + outward, centre + up, centre - outward, centre - up)
    }
}

private func radial(angle: Float, radius: Float, height: Float) -> SIMD3<Float> {
    [sin(angle) * radius, height, cos(angle) * radius]
}

@MainActor
private func rgb(_ red: Float, _ green: Float, _ blue: Float) -> UIColor {
    UIColor(red: CGFloat(red), green: CGFloat(green), blue: CGFloat(blue), alpha: 1)
}

@MainActor
private func glow(_ color: UIColor, opacity: Float = 1, depthWrite: Bool = true) -> UnlitMaterial {
    var material = UnlitMaterial()
    material.color = .init(tint: color)
    if opacity < 1 {
        material.blending = .transparent(opacity: .init(floatLiteral: opacity))
    }
    material.writesDepth = depthWrite
    return material
}

@MainActor
private func tube(_ points: [SIMD3<Float>], radius: Float) throws -> MeshResource {
    try tubes([points], radius: radius)
}

@MainActor
private func tubes(_ paths: [[SIMD3<Float>]], radius: Float) throws -> MeshResource {
    let sides = 6
    var vertices: [SIMD3<Float>] = []
    var indices: [UInt32] = []
    for points in paths {
        for i in points.indices {
            let tangent = simd_normalize(points[min(i + 1, points.count - 1)] - points[max(i - 1, 0)])
            let reference: SIMD3<Float> = abs(tangent.y) > 0.9 ? [1, 0, 0] : [0, 1, 0]
            let normal = simd_normalize(simd_cross(reference, tangent))
            let binormal = simd_cross(tangent, normal)
            let start = UInt32(vertices.count)
            for side in 0..<sides {
                let angle = Float(side) / Float(sides) * 2 * .pi
                vertices.append(points[i] + (cos(angle) * normal + sin(angle) * binormal) * radius)
                if i == points.count - 1 { continue }
                let a = start + UInt32(side)
                let b = start + UInt32((side + 1) % sides)
                indices += [a, b, a + UInt32(sides), b, b + UInt32(sides), a + UInt32(sides)]
            }
        }
    }
    var descriptor = MeshDescriptor()
    descriptor.positions = .init(vertices)
    descriptor.primitives = .triangles(indices)
    return try MeshResource.generate(from: [descriptor])
}

@MainActor
private func makeCrystal(width: Float, height: Float, hue: Float) throws -> ModelEntity {
    var positions: [SIMD3<Float>] = []
    var normals: [SIMD3<Float>] = []
    var faces: [UInt32] = []
    func face(_ a: SIMD3<Float>, _ b: SIMD3<Float>, _ c: SIMD3<Float>, tint: Int) {
        positions += [a, b, c]
        let normal = simd_normalize(simd_cross(b - a, c - a))
        normals += [normal, normal, normal]
        faces.append(UInt32(tint))
    }

    for sector in 0..<6 {
        let angle = Float(sector) * .pi / 3
        let next = Float(sector + 1) * .pi / 3
        let a = radial(angle: angle, radius: width * 0.42, height: height * 0.31)
        let b = radial(angle: next, radius: width * 0.42, height: height * 0.31)
        let c = radial(angle: angle, radius: width * 0.58, height: 0)
        let d = radial(angle: next, radius: width * 0.58, height: 0)
        face([0, height * 0.49, 0], b, a, tint: sector % 3)
        face(a, b, c, tint: (sector + 1) % 3)
        face(b, d, c, tint: (sector + 2) % 3)
        face(c, d, [0, -height * 0.52, 0], tint: sector % 3)
    }
    var descriptor = MeshDescriptor()
    descriptor.positions = .init(positions)
    descriptor.normals = .init(normals)
    descriptor.primitives = .triangles(positions.indices.map(UInt32.init))
    descriptor.materials = .perFace(faces)
    let mesh = try MeshResource.generate(from: [descriptor])
    let materials = [0.86, 0.95, 1].enumerated().map { index, light in
        glow(UIColor(hue: CGFloat(hue), saturation: [0.38, 0.21, 0.11][index],
                     brightness: light, alpha: 1), opacity: 0.82 + 0.06 * Float(index))
    }
    return ModelEntity(mesh: mesh, materials: materials)
}
