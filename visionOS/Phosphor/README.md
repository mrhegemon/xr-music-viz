# Phosphor Chandelier on visionOS

This prototype brings the Vibe Vision Phosphor Chandelier to a mixed immersive space with SwiftUI and RealityKit. It uses the Unity scene’s three-tier crystal fixture and fading oscilloscope trails. The demo music plays on loop, and the same audio drives the chandelier’s motion and trails.

The simulator supplies its synthetic room as passthrough. A pinch places the chandelier on a virtual plane at viewing distance. The chandelier stays at that point as you move. Use **Move** to place it again and **Scale** to fit the fixture to the room. **Prism Fractal** replaces the scope trails with three self-similar tetrahedral frames. Bass expands the frames and treble accents the smaller branches. The speaker control mutes the demo while the visuals continue to react.

## Run

Install Xcode with a visionOS simulator and XcodeGen. From the repository root, generate the project and open it in Xcode.

```sh
xcodegen generate --spec visionOS/Phosphor/project.yml
open visionOS/Phosphor/VibeVision.xcodeproj
```

Select an Apple Vision Pro simulator and run **VibeVision**. Choose **Open room**, select the pointer interaction mode in Device Hub, then click an open spot near the guide to simulate a gaze-and-pinch. [Apple’s simulator controls](https://developer.apple.com/documentation/xcode/interacting-with-your-visionos-app-in-device-hub)

The audio file is an excerpt from the original score made for the Vibe Vision Quest promo. The prototype uses a separate bundle identifier for simulator testing.

See the [main Vibe Vision README](../../README.md), [VR instruments &amp; Arcane Synth design](../../docs/VR-INSTRUMENTS.md), and [visual direction and shared sessions plan](../../docs/visual-direction.md).
