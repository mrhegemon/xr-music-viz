# Vibe Vision review and delivery plan

Baseline [7884f84](https://github.com/mrhegemon/VibeViz/tree/7884f84). The app has two different entry points. The Unity project has 80 scenes. The browser has 12 interpretations, a working synth and a separate WebXR particle view. The first visit should make it easy to see something interesting, play it with sound and return to the same scene.

## What the review found

| Priority | Evidence in the baseline | Response |
| --- | --- | --- |
| High | The browser microphone passed through an analyzer connected to the output. Playing or pausing the beat could leave the UI out of sync. | Fixed the signal path and playback status. Test that a paused microphone track stops and that a late permission grant is discarded. |
| High | The homepage combined 80 native visuals, 12 browser scenes and immersive VR. The WebXR renderer actually draws its own particle view. | Separate the collections and the [platform guide](compare.html). Keep the simulator label next to each set of native films. |
| High | [StoreIdentifiers.cs](../Assets/XrMusicViz/Core/StoreIdentifiers.cs) and the listing guides linked to a previous repository. The privacy page omitted web radio and Android imports. | Corrected the links and documented local storage, radio connections and file caching. |
| Medium | Tab intercepted focus traversal. [The renderer](web/scenes.js) read CSS variables once per projected point. The gallery had no route into a chosen scene. | Restore standard focus navigation, read layout once per frame and launch by scene ID and palette. |
| Before distribution | The native source still includes seven third-party recordings and one of 80 captured thumbnails. Store initialization, capture timing and device capabilities need a hardware pass. | See milestones 2 and 3. |

## 1. Rebuilt website and browser player

- Show moving artwork from the visual engine immediately. Let people stop it. Start sound only on a deliberate action. Keep a still for reduced motion and for browsers without the required graphics features.
- Give all 12 web scenes a preview and a direct link to the corresponding instrument. Make the 80 native names searchable by group. Explain which features work in each runtime, and label simulator footage.
- Cut a landscape trailer and a vertical short from the existing captures using the synth soundtrack. Keep the original clips available. Keep development recordings outside the site.
- Test the path from gallery to performance with keyboard, touch-sized layouts, fresh preferences, stored preferences, denied permissions and a local file. Check all public links and media from a project subdirectory. Keep GitHub Pages serving docs/ without a build.

**Verification.** [Web test and capture instructions](../tools/web/README.md) include the launch, audio routing and keyboard tests. The native engine-free checks passed using a temporary .NET 10 target. Run again with the pinned .NET 8 SDK before release. Chromium layout checks do not replace the physical tests below.

## 2. Make a release reproducible

- **Audio and store builds.** The first-run fallback in `Runtime/App/MusicVizApp.cs` is silent without clips. The saved-source path in `MusicVizApp.Controls.cs` drops the synth. Offer explicit synth and silent starts and restore a deliberate choice. Inspect every release artifact for the seven excluded development recordings. Resolve the existing repository's recording rights with the owner before wider distribution. See [the track inventory](LICENSING.md).
- **Capture.** `MusicVizApp.PromoReel.cs` starts recording before the 12-frame warmup. `Runtime/Audio/ArcaneSynthInput.cs` has more than one path for advancing audio. Run offline capture on one clock after warmup. Require two renders to have matching PCM and exactly 1,600 stereo sample frames per picture at 48 kHz and 30 fps.
- **Device behavior.** `Editor/AndroidXrBuild.cs` shares the phone ID for Play bundles. `MusicVizApp.cs` checks the standalone XR ID before requesting hands. Select features by runtime profile, then test both APK and AAB. Verify the file picker on each platform before exposing it. Restrict capture switches and pose logging to development builds.
- **Quality gate.** Run engine-free checks, EditMode, PlayMode and the UI self-test on the pinned Unity editor. Recapture the full thumbnail set using GalleryCapture. Currently only Phosphor Chandelier has a native thumbnail. Require all 80 renders and no missing registrations.

## 3. Prove the hardware experience

Start with one current Quest build and one phone. Record device, OS, commit, frame-time percentiles, worn comfort, hand reach, controller fallback, microphone permission denial and recovery, interruption/resume, and a full scene tour. Check Calm during scene transitions and bright passages. Only promote device claims backed by that matrix. Hold store submission until the [release checklist](store/release.md) and signing checks pass.

## 4. Give people a reason to return

Pilot saved sets of scene, palette, intensity and groove locally. Let users copy a link that reproduces a set without sharing audio or file paths. Measure success in a moderated test where a new listener starts a scene, switches audio and reopens a saved set without instructions. Expand WebXR beyond its single view only after profiling on a worn headset. Defer shared rooms until one device can replay the same set reliably.
