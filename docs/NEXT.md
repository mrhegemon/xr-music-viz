# Vibe Vision review and delivery plan

Baseline [7884f84](https://github.com/mrhegemon/VibeViz/tree/7884f84). The app has two different entry points. The Unity project has 80 scenes. The browser has 12 interpretations, a working synth and a separate WebXR particle view. The first visit should make it easy to see something interesting, play it with sound and return to the same scene.

## What the review found

| Priority | Evidence in the baseline | Response |
| --- | --- | --- |
| High | The browser microphone passed through an analyzer connected to the output. Playing or pausing the beat could leave the UI out of sync. | Fixed the signal path and playback status. Test that a paused microphone track stops and that a late permission grant is discarded. |
| High | The homepage combined 80 native visuals, 12 browser scenes and immersive VR. The WebXR renderer actually draws its own particle view. | Separate the collections and the [platform guide](compare.html). Keep the simulator label next to each set of native films. |
| High | [StoreIdentifiers.cs](../Assets/XrMusicViz/Core/StoreIdentifiers.cs) and the listing guides linked to a previous repository. The privacy page omitted web radio and Android imports. | Corrected the links and documented local storage, radio connections and file caching. |
| Medium | Tab intercepted focus traversal. [The renderer](web/scenes.js) read CSS variables once per projected point. The gallery had no route into a chosen scene. | Restore standard focus navigation, read layout once per frame and launch by scene ID and palette. |
| Before distribution | The original Unity project included seven third-party recordings, one captured thumbnail and a promo recording clock that ran during warm-up. | See milestones 2 and 3. |

## 1. Rebuilt website and browser player

- Show moving artwork from the visual engine immediately. Let people stop it. Start sound only on a deliberate action. Keep a still for reduced motion and for browsers without the required graphics features.
- Give all 12 web scenes a preview and a direct link to the corresponding instrument. Make the 80 native names searchable by group. Explain which features work in each runtime, and label simulator footage.
- Cut a landscape trailer and a vertical short from the existing captures using the synth soundtrack. Keep the original clips available. Keep development recordings outside the site.
- Test the path from gallery to performance with keyboard, touch-sized layouts, fresh preferences, stored preferences, denied permissions and a local file. Check all public links and media from a project subdirectory. Keep GitHub Pages serving docs/ without a build.

**Verification.** [Web test and capture instructions](../tools/web/README.md) include the launch, audio routing and keyboard tests. The native checks now run on .NET 8. Chromium layout checks do not replace the physical tests below.

## 2. Reproducible native builds and audio

The [native checks](../README.md#tests) use Unity **6000.3.14f1** and .NET **8**. Re-run them on the exact source and packages intended for distribution.

| Area | Change | Evidence from the Linux verification run |
| --- | --- | --- |
| Startup | Arcane Synth is the default. Silent drives visuals without playback. Both choices persist across temporary inputs. A file, microphone or system input needs a new selection. | PlayMode covers both built-ins, legacy silent settings and unavailable tracks. Three separate desktop launches started with Arcane Synth, Silent and Arcane Synth in sequence. |
| Recording rights | Removed the seven third-party samples, scene bindings and automatic imports. Gallery capture uses a generated signal. See the [recording inventory](LICENSING.md) for historical versions. | Source, packed asset and output scans run on release builds. A test file with a WAV extension in a nested StreamingAssets folder stopped a real Android XR build. |
| Promo sync | The first 12 updates warm up an isolated synth and analyzer. The renderer then advances 1,600 stereo sample frames per 30 fps image at 48 kHz. | Two full VR synth renders had 420 images and 672,000 identical stereo frames apiece. The .NET check also matched two 22-second takes with extra callbacks and reads. Existing website footage predates this change. |
| Player behavior | Both Android XR formats carry a profile-specific build flag. The phone and Android XR Play bundles can share an application ID. The picker requires a supported backend. Capture switches and pose logging are limited to development and editor runs. | The APK and AAB were built locally with a debug signing certificate. Inspect the final merged manifest, permissions and certificate before submission. |
| Gallery | Repaired the eight wire visuals and four fractals. Added a blank-image check during capture. Fixed the inherited cubemap setting and imported 80 thumbnails as 2D textures. | All 80 scene names and resource keys were checked. Unity loaded each 320 × 200 texture. Missing or duplicate entries block a scripted release. |
| Tests | Run the three .NET checks, EditMode, PlayMode and both UI layouts. | 48 EditMode and 6 PlayMode tests passed. Both desktop and handheld layouts passed 20 input checks in a desktop player. |

**Outstanding before release.** The Linux editor used flat rendering and simulated inputs. It logged missing native OpenXR support and an editor search-index exception during capture. Confirm tracking, camera, permission prompts, file selection and audio latency on hardware. Check signing, Apple exports and the merged Android permissions, including any added by XR packages. The owner still needs to review copies of the retired recordings in repository history.

## Controls and gesture update

The [interaction guide](ui/current.md) covers the redesigned player, headset panel and gesture tests. The desktop build now excludes headset startup settings that caused Unity serialization errors on Linux. The updated tests passed 72 EditMode cases, 6 PlayMode cases, 27 desktop input checks and 25 portrait input checks in the Linux player. The browser tests cover WebXR input lifecycles with simulated events. Headset comfort, aiming and timing still need the hardware pass below.

## 3. Prove the hardware experience

Start with one current Quest build and one phone. Record device, OS, commit, frame-time percentiles, worn comfort, hand reach, controller fallback, microphone permission denial and recovery, interruption/resume, and a full scene tour. Check Calm during scene transitions and bright passages. Only promote device claims backed by that matrix. Hold store submission until the [release checklist](store/release.md) and signing checks pass.

## 4. Give people a reason to return

Pilot saved sets of scene, palette, intensity and groove locally. Let users copy a link that reproduces a set without sharing audio or file paths. Measure success in a moderated test where a new listener starts a scene, switches audio and reopens a saved set without instructions. Expand WebXR beyond its single view only after profiling on a worn headset. Defer shared rooms until one device can replay the same set reliably.
