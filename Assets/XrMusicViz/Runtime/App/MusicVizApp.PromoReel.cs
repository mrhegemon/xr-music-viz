using System;
using System.Collections;
using System.IO;
using UnityEngine;
using XrMusicViz.App.Hands;
using XrMusicViz.Audio;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.App
{
    public sealed partial class MusicVizApp
    {
        /// <summary>
        /// Choreographed dynamic simulator promo capture (-promoReel &lt;dir&gt; [-promoClip &lt;mode&gt;] [-promoQuit]):
        /// Supports multiple focused feature reels:
        /// - "reel" (default): 22s 1280x720 full overview (6 scenes, World UI, Eldritch hands, Sound Pads, Tether, Air Harp)
        /// - "arcane-hands": 12s 1280x720 Doctor Strange hand mandalas, palm-up HUD summon, curved casting rays, pinch-flick &amp; two-hand tether
        /// - "vr-synth": 14s 1280x720 3D 8-pad Sound Deck, 16-step Beat Generator groove switching (Synthwave/House/Breakbeat) &amp; mid-air Arcane Harp
        /// - "pulsr-scenes": 15s 1280x720 clean full-bleed beauty orbit of all 6 Pulsr-inspired 3D scenes (Pulsar Ridge, Mobius Ridge, Vinyl Grooves, Radar Sweep, Spectral Totem, Wave Ducks)
        /// - "portrait-store": 12s 720x1280 9:16 vertical App Store / Google Play preview reel
        /// Exports 30 fps PNGs plus frame-accurate synchronized stereo WAV audio from <see cref="ArcaneSynthInput"/>.
        /// </summary>
        IEnumerator CaptureDynamicPromoReel(string outputDir)
        {
            string clip = (GetArg("-promoClip") ?? "reel").Trim().ToLowerInvariant();
            if (clip == "arcane-hands")
            {
                yield return CaptureArcaneHandsClip(outputDir);
                yield break;
            }
            if (clip == "vr-synth")
            {
                yield return CaptureVrSynthClip(outputDir);
                yield break;
            }
            if (clip == "pulsr-scenes")
            {
                yield return CapturePulsrScenesClip(outputDir);
                yield break;
            }
            if (clip == "portrait-store")
            {
                yield return CapturePortraitStoreClip(outputDir);
                yield break;
            }

            _promoReelActive = true;
            Directory.CreateDirectory(outputDir);

            const float fps = 30f;
            const float dt = 1f / fps;
            const float totalDuration = 22.0f;
            int totalFrames = Mathf.RoundToInt(totalDuration * fps);

            Camera cam = Camera.main;
            if (cam == null)
            {
                Debug.LogError("XR Music Viz: no Camera.main for promo reel.");
                yield break;
            }

            DisableHeadTracking(cam);
            _uiCaptureHideScreen = true;
            if (_ui != null) _ui.Active = false;

            // Use Stars / Gradient deep dark backdrop so Eldritch gold & neon visuals pop cleanly.
            _background.SetMode(BackgroundController.BackgroundMode.Stars);
            _passthrough?.SetPassthroughEnabled(false);

            // Switch live audio source to Arcane Synth with Synthwave Beat Generator running & recording to WAV.
            EnsureArcaneSynthSource();
            _arcaneSynth.SetGroove(ArcaneSynthInput.GroovePreset.Synthwave);
            _arcaneSynth.SetBeatEnabled(true);
            _arcaneSynth.BeginRecording(totalDuration + 1.5f);

            // Place the stage cleanly in world space at (0, 1.85, 0) so we can orbit naturally around it.
            Vector3 stageCenter = new Vector3(0f, 1.85f, 0f);
            _stage.SetPositionAndRotation(stageCenter, Quaternion.identity);
            _stage.localScale = Vector3.one;

            // Start on Phosphor Chandelier (Synthwave palette) with World HUD & Arcane Pads visible!
            _paletteIndex = 0;
            ApplyLook();
            ActivateVisual(VisualCatalogContract.PhosphorChandelier);
            ApplyFraming();
            _worldHud.SetUserHidden(false);
            _worldHud.SetVisible(true);
            _worldHud.TriggerSummonBloom();
            _padRig.SetVisible(true);
            RefreshWorldHudStatus();

            // Dedicated mono render camera (works cleanly even when OpenXR mirror is black on macOS).
            var camGo = new GameObject("PromoReelCamera");
            Camera promo = camGo.AddComponent<Camera>();
            promo.CopyFrom(cam);
            promo.stereoTargetEye = StereoTargetEyeMask.None;
            promo.fieldOfView = 58f;
            promo.enabled = false;
            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            promo.targetTexture = target;

            // Track choreography cues fired once per timestamp.
            bool switchedPulsar = false;
            bool switchedDucks = false;
            bool switchedMobius = false;
            bool switchedLaser = false;
            bool switchedMandel = false;
            bool pokedPalette = false;
            bool grooveChanged = false;
            int lastPadCue = -1;

            // Scheduled musical pad hits (time, padIndex) matching the visuals & hand choreography.
            (float time, int pad)[] padCues =
            {
                (5.20f, 0), // Kick
                (5.75f, 1), // Snare
                (6.30f, 4), // Root chord
                (6.95f, 6), // 5th shimmer
                (7.45f, 2), // Hat
                (15.60f, 4), // Root chord in Laser Hall
                (16.25f, 5), // 3rd chord
                (16.90f, 6), // 5th shimmer
                (17.55f, 7), // Octave bell
                (18.10f, 1), // Snare accent
            };

            // Warm up 12 frames of audio so spectrum analyzer has lively bars from frame 0.
            for (int w = 0; w < 12; w++)
            {
                _arcaneSynth.StepDeterministic(dt);
                _arcaneSynth.ReadLatest(_window);
                _analyzer.Process(_window, dt);
            }

            for (int f = 0; f < totalFrames; f++)
            {
                float t = f * dt;

                // 1. Natural human-like camera movement: smooth continuous orbit + organic breathing sway +
                //    gentle head glances between the overhead 3D scene and the floating HUD / Sound Pads!
                float orbitAz = Mathf.Lerp(-0.42f, 1.35f, Smooth01(t / totalDuration))
                              + 0.14f * Mathf.Sin(t * 0.52f);
                float radius = 2.55f + 0.35f * Mathf.Sin(t * 0.41f + 0.5f);
                if (t > 8.0f && t < 11.5f) radius = Mathf.Lerp(radius, 2.25f, SmoothBand(t, 8.0f, 11.5f)); // closer on Wave Ducks
                if (t > 18.2f) radius = Mathf.Lerp(radius, 2.15f, Smooth01((t - 18.2f) / 3.8f));             // dramatic approach on Mandelbulb

                float camY = 1.48f + 0.16f * Mathf.Sin(t * 0.63f) + 0.04f * Mathf.Cos(t * 1.45f);
                if (t > 8.0f && t < 11.5f) camY += 0.24f * SmoothBand(t, 8.0f, 11.5f); // slightly higher looking down on Wave Ducks

                Vector3 camPos = new Vector3(
                    Mathf.Sin(orbitAz) * radius,
                    camY,
                    -Mathf.Cos(orbitAz) * radius);

                // Subtle glance down during UI pokes & Sound Pad jam so HUD + ALL 8 curved Sound Pads + 3D Scene frame together!
                float glanceDown = 0.08f;
                if ((t > 3.2f && t < 8.1f) || (t > 14.8f && t < 18.6f))
                    glanceDown += 0.26f * Mathf.Max(SmoothBand(t, 3.2f, 8.1f), SmoothBand(t, 14.8f, 18.6f));

                Vector3 lookTarget = stageCenter + new Vector3(
                    0.08f * Mathf.Sin(t * 0.77f),
                    -0.16f - glanceDown + 0.05f * Mathf.Cos(t * 0.91f),
                    0f);

                Quaternion camRot = Quaternion.LookRotation((lookTarget - camPos).normalized, Vector3.up)
                                  * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.48f) * 1.4f); // subtle natural head roll

                cam.transform.SetPositionAndRotation(camPos, camRot);
                _background.Face(cam.transform.forward);

                // Keep World HUD & curved 8-pad Arcane Sound Pad deck cleanly framed in the lower foreground!
                Vector3 flatFwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                Vector3 flatRight = Vector3.Cross(Vector3.up, flatFwd).normalized;
                bool showcasePads = (t > 4.2f && t < 8.1f) || (t > 15.0f && t < 18.5f);
                float hudDist = showcasePads ? 0.68f : 0.72f;
                float hudDrop = showcasePads ? 0.10f : 0.14f;
                Vector3 hudAnchorPos = camPos + flatFwd * hudDist + Vector3.down * hudDrop;
                Quaternion hudAnchorRot = Quaternion.LookRotation(flatFwd, Vector3.up) * Quaternion.Euler(14f, 0f, 0f);
                if (_worldHud.Root != null)
                {
                    _worldHud.Root.SetPositionAndRotation(hudAnchorPos, hudAnchorRot);
                }
                _padRig.FollowHud(_worldHud.Root);

                // 2. Scene & palette choreography (timed with visible virtual-hand UI pokes & casts!)
                // Right before the virtual hand clicks Next at t~3.9s, keep visual on PulsarRidge as soon as click fires!
                if (!switchedPulsar && (t >= 4.02f || _visualIndex == VisualCatalogContract.RoomSurfaces))
                {
                    switchedPulsar = true;
                    ActivateVisual(VisualCatalogContract.PulsarRidge);
                    ApplyFraming();
                    _arcaneMagic.EmitBurst(_worldHud.GetButtonWorldPosition(WorldSpaceHud.Action.CycleVisual), 14, 0.65f);
                }
                if (!switchedDucks && t >= 8.20f)
                {
                    switchedDucks = true;
                    _paletteIndex = 1; // Ocean
                    ApplyLook();
                    ActivateVisual(VisualCatalogContract.WaveDucks);
                    ApplyFraming();
                }
                if (!switchedMobius && t >= 11.60f)
                {
                    switchedMobius = true;
                    _paletteIndex = 3; // Aurora
                    ApplyLook();
                    ActivateVisual(VisualCatalogContract.MobiusRidge);
                    ApplyFraming();
                    _arcaneMagic.EmitBurst(camPos + flatFwd * 0.45f, 16, 0.72f);
                }
                if (!grooveChanged && t >= 11.8f)
                {
                    grooveChanged = true;
                    _arcaneSynth.SetGroove(ArcaneSynthInput.GroovePreset.House);
                }
                if (!switchedLaser && t >= 15.05f)
                {
                    switchedLaser = true;
                    _paletteIndex = 0; // Synthwave
                    ApplyLook();
                    ActivateVisual(VisualCatalogContract.LaserHall);
                    ApplyFraming();
                }
                if (!pokedPalette && t >= 16.5f)
                {
                    pokedPalette = true;
                    _paletteIndex = 2; // Ember
                    ApplyLook();
                    _arcaneMagic.EmitBurst(_worldHud.GetButtonWorldPosition(WorldSpaceHud.Action.CyclePalette), 12, 0.6f);
                }
                if (!switchedMandel && t >= 18.60f)
                {
                    switchedMandel = true;
                    _paletteIndex = 3; // Aurora
                    ApplyLook();
                    ActivateVisual(VisualCatalogContract.Mandelbulb);
                    ApplyFraming();
                }

                // 3. Choreograph virtual Doctor Strange hands (resting mandalas -> UI pokes -> Pad strikes ->
                //    Two-hand scaling energy tether -> Air Harp finale!).
                BuildPromoHands(t, camPos, flatFwd, flatRight, out HandsPointer.TipState vLeft, out HandsPointer.TipState vRight,
                    out bool forceTether, out bool harpOn, out float harpPitch, out float harpFilter);
                _promoForceTether = forceTether;
                _handsPointer.SetVirtualOverride(true, vLeft, vRight);

                // Gently scale the Mobius sculpture during the two-hand tether segment!
                float targetScale = forceTether ? 1f + 0.18f * Mathf.Sin((t - 12.2f) * 2.4f) : 1f;
                _stage.localScale = Vector3.Lerp(_stage.localScale, Vector3.one * targetScale, dt * 6f);

                // Trigger scheduled Sound Pad strikes with shockwaves & ember bursts!
                for (int c = lastPadCue + 1; c < padCues.Length; c++)
                {
                    if (t >= padCues[c].time)
                    {
                        lastPadCue = c;
                        _padRig.TriggerPadVisual(padCues[c].pad, _arcaneSynth, _arcaneMagic, 0.96f);
                    }
                }

                // 4. Deterministic DSP + Analyzer + Visual + Hands UX step
                _arcaneSynth.SetAirHarp(harpOn, harpPitch, harpFilter);
                _arcaneSynth.StepDeterministic(dt);
                bool ready = _arcaneSynth.ReadLatest(_window);
                if (!ready) Array.Clear(_window, 0, _window.Length);

                _analyzer.Process(_window, dt);
                _tempo.Tick(_analyzer.Features.Beat, dt);
                MusicReadout.Apply(_analyzer.Features, MusicReadout.FeelGain[MusicReadout.WrapFeel(_feelIndex)]);
                _background.Tick(_analyzer.Features.Loudness, _analyzer.Features.Pulse, dt);
                _vrRoom.Tick(_analyzer.Features.BassHit, dt);

                TickHandsUx(cam, dt);
                PushCreatureHands();
                if (_visual != null) _visual.Tick(_analyzer.Features, _palettes[_paletteIndex], dt);
                if (_analyzer.Features.Beat) PulseBeat(_analyzer.Features.BeatStrength);
                RefreshWorldHudStatus();

                // 5. Render crisp 1280x720 frame to PNG (no WaitForEndOfFrame so batchmode & XR Simulator both fly!)
                yield return null;
                promo.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
                promo.backgroundColor = cam.backgroundColor;
                promo.clearFlags = cam.clearFlags;
                promo.cullingMask = cam.cullingMask;
                promo.Render();

                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = target;
                var tex = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;

                File.WriteAllBytes(Path.Combine(outputDir, $"frame_{f:D4}.png"), tex.EncodeToPNG());
                Destroy(tex);
            }

            // Export synchronized stereo WAV soundtrack right next to the PNG frames!
            string wavPath = Path.Combine(outputDir, "soundtrack.wav");
            _arcaneSynth.EndRecordingToWav(wavPath);

            _handsPointer.ClearVirtualOverride();
            _promoForceTether = false;
            _promoReelActive = false;

            Destroy(camGo);
            target.Release();
            Destroy(target);

            Debug.Log($"XR Music Viz: dynamic promo reel complete ({totalFrames} frames + soundtrack.wav) → {outputDir}");
            if (HasArg("-promoQuit"))
            {
                Application.Quit();
            }
        }

        void BuildPromoHands(
            float t, Vector3 camPos, Vector3 fwd, Vector3 right,
            out HandsPointer.TipState left, out HandsPointer.TipState rHand,
            out bool forceTether, out bool harpOn, out float harpPitch, out float harpFilter)
        {
            forceTether = false;
            harpOn = false;
            harpPitch = 0.5f;
            harpFilter = 0.5f;

            // Default ergonomic floating hand rest poses in lower peripheral view.
            Vector3 lRest = camPos + fwd * 0.42f - right * 0.22f + Vector3.down * 0.16f
                          + new Vector3(0f, 0.02f * Mathf.Sin(t * 2.1f), 0f);
            Vector3 rRest = camPos + fwd * 0.42f + right * 0.22f + Vector3.down * 0.16f
                          + new Vector3(0f, 0.02f * Mathf.Cos(t * 1.9f), 0f);

            Vector3 lPos = lRest;
            Vector3 rPos = rRest;
            Vector3 lNormal = (-fwd + Vector3.up * 0.4f).normalized;
            Vector3 rNormal = (-fwd + Vector3.up * 0.4f).normalized;
            bool lPinch = false;
            bool rPinch = false;
            Vector3 rAimDir = fwd;

            if (t < 3.0f)
            {
                // Act 1: Left palm raises facing viewer (Dr. Strange summon pose) while right casts an Eldritch aura!
                float raise = SmoothBand(t, 0.4f, 2.8f);
                lPos = Vector3.Lerp(lRest, camPos + fwd * 0.36f - right * 0.18f + Vector3.down * 0.08f, raise);
                lNormal = (camPos - lPos).normalized;
                rPos = Vector3.Lerp(rRest, camPos + fwd * 0.44f + right * 0.20f + Vector3.down * 0.09f, raise);
                rAimDir = (_worldHud.GetButtonWorldPosition(WorldSpaceHud.Action.CycleVisual) - rPos).normalized;
            }
            else if (t < 4.5f)
            {
                // Act 2: Right hand casts curved golden ray & reaches onto the "Next" button on the World UI!
                Vector3 nextBtn = _worldHud.GetButtonWorldPosition(WorldSpaceHud.Action.CycleVisual);
                float approach = SmoothBand(t, 3.1f, 4.4f);
                rPos = Vector3.Lerp(rRest, nextBtn - fwd * 0.015f, approach);
                rAimDir = (nextBtn - (rPos - fwd * 0.08f)).normalized;
                rPinch = t > 3.85f && t < 4.18f;
            }
            else if (t < 8.0f)
            {
                // Act 3: Both hands strike the curved 3D Arcane Sound Pads (Kick, Snare, Root, 5th, Hat)!
                float beatWave = Mathf.Sin((t - 4.5f) * 5.2f);
                Vector3 drumTarget = _padRig.GetPadWorldPosition(beatWave >= 0f ? 0 : 1);
                Vector3 chordTarget = _padRig.GetPadWorldPosition(beatWave >= 0f ? 4 : 6);
                lPos = drumTarget + Vector3.up * (0.045f + 0.045f * Mathf.Abs(beatWave)) - fwd * 0.02f;
                rPos = chordTarget + Vector3.up * (0.045f + 0.045f * Mathf.Abs(Mathf.Cos((t - 4.5f) * 5.2f))) - fwd * 0.02f;
                lNormal = Vector3.down;
                rNormal = Vector3.down;
                lPinch = Mathf.Abs(beatWave) < 0.22f;
                rPinch = Mathf.Abs(Mathf.Cos((t - 4.5f) * 5.2f)) < 0.22f;
                rAimDir = (chordTarget - rPos).normalized;
            }
            else if (t < 11.5f)
            {
                // Act 4 (Wave Ducks): Right hand glides gracefully above the water creating interactive creature ripples!
                float sweep = Mathf.Sin((t - 8.0f) * 2.2f);
                rPos = camPos + fwd * 0.48f + right * (sweep * 0.22f) + Vector3.down * 0.10f;
                rPinch = true;
                rAimDir = (Vector3.down * 0.35f + fwd).normalized;
            }
            else if (t < 15.0f)
            {
                // Act 5 (Mobius Ridge): Dramatic Dr. Strange two-hand arcane scaling energy tether!
                float expand = 0.20f + 0.11f * Mathf.Sin((t - 11.5f) * 2.4f);
                lPos = camPos + fwd * 0.46f - right * expand + Vector3.down * 0.04f;
                rPos = camPos + fwd * 0.46f + right * expand + Vector3.down * 0.04f;
                lNormal = right;
                rNormal = -right;
                lPinch = true;
                rPinch = true;
                forceTether = true;
            }
            else if (t < 18.5f)
            {
                // Act 6 (Laser Hall): Cast golden beam at Palette button, then strike glowing harmonic chord pads!
                if (t < 16.7f)
                {
                    Vector3 palBtn = _worldHud.GetButtonWorldPosition(WorldSpaceHud.Action.CyclePalette);
                    rPos = Vector3.Lerp(rRest, palBtn - fwd * 0.14f, SmoothBand(t, 15.1f, 16.6f));
                    rAimDir = (palBtn - rPos).normalized;
                    rPinch = t > 16.35f && t < 16.58f;
                }
                else
                {
                    int padIdx = Mathf.Clamp(4 + Mathf.FloorToInt((t - 16.7f) * 2.1f) % 4, 4, 7);
                    Vector3 padPos = _padRig.GetPadWorldPosition(padIdx);
                    rPos = padPos + Vector3.up * 0.04f - fwd * 0.02f;
                    rPinch = true;
                    rAimDir = (padPos - rPos).normalized;
                }
            }
            else
            {
                // Act 7 (Mandelbulb finale): Dr. Strange Air Harp weaving shimmering scale-quantized golden notes!
                float p = 0.5f + 0.42f * Mathf.Sin((t - 18.5f) * 2.1f);
                float flt = 0.5f + 0.42f * Mathf.Cos((t - 18.5f) * 1.6f);
                lPos = camPos + fwd * 0.44f - right * 0.24f + Vector3.up * (-0.06f + 0.08f * flt);
                rPos = camPos + fwd * 0.46f + right * (0.12f + (flt - 0.5f) * 0.22f) + Vector3.up * (-0.12f + p * 0.24f);
                rPinch = true;
                lPinch = false;
                harpOn = true;
                harpPitch = p;
                harpFilter = flt;
            }

            left = new HandsPointer.TipState
            {
                Tracked = true,
                IsHand = true,
                Position = lPos,
                PalmPosition = lPos - fwd * 0.045f,
                PalmNormal = lNormal,
                Pinching = lPinch,
                PinchStrength = lPinch ? 1f : 0.2f,
                AimValid = true,
                AimOrigin = lPos - fwd * 0.04f,
                AimDirection = fwd
            };

            rHand = new HandsPointer.TipState
            {
                Tracked = true,
                IsHand = true,
                Position = rPos,
                PalmPosition = rPos - fwd * 0.045f,
                PalmNormal = rNormal,
                Pinching = rPinch,
                PinchStrength = rPinch ? 1f : 0.25f,
                AimValid = true,
                AimOrigin = rPos - fwd * 0.04f,
                AimDirection = rAimDir.sqrMagnitude > 1e-4f ? rAimDir.normalized : fwd
            };
        }

        static float Smooth01(float x)
        {
            float t = Mathf.Clamp01(x);
            return t * t * (3f - 2f * t);
        }

        static float SmoothBand(float x, float a, float b)
        {
            float mid = (a + b) * 0.5f;
            float half = Mathf.Max(0.01f, (b - a) * 0.5f);
            float d = Mathf.Clamp01(1f - Mathf.Abs(x - mid) / half);
            return d * d * (3f - 2f * d);
        }

        void RenderAndSavePromoFrame(Camera cam, Camera promo, RenderTexture target, string outputDir, int frameIndex)
        {
            promo.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
            promo.backgroundColor = cam.backgroundColor;
            promo.clearFlags = cam.clearFlags;
            promo.cullingMask = cam.cullingMask;
            promo.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = target;
            var tex = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            File.WriteAllBytes(Path.Combine(outputDir, $"frame_{frameIndex:D4}.png"), tex.EncodeToPNG());
            Destroy(tex);
        }

        void StepPromoAudioAndVisuals(Camera cam, float dt)
        {
            _arcaneSynth.StepDeterministic(dt);
            bool ready = _arcaneSynth.ReadLatest(_window);
            if (!ready) Array.Clear(_window, 0, _window.Length);

            _analyzer.Process(_window, dt);
            _tempo.Tick(_analyzer.Features.Beat, dt);
            MusicReadout.Apply(_analyzer.Features, MusicReadout.FeelGain[MusicReadout.WrapFeel(_feelIndex)]);
            _background.Tick(_analyzer.Features.Loudness, _analyzer.Features.Pulse, dt);
            _vrRoom.Tick(_analyzer.Features.BassHit, dt);

            TickHandsUx(cam, dt);
            PushCreatureHands();
            if (_visual != null) _visual.Tick(_analyzer.Features, _palettes[_paletteIndex], dt);
            if (_analyzer.Features.Beat) PulseBeat(_analyzer.Features.BeatStrength);
            RefreshWorldHudStatus();
        }

        void SetupPromoSession(
            string outputDir, int width, int height, float fov, float totalDuration,
            ArcaneSynthInput.GroovePreset groove, bool showHud, bool showPads,
            out Camera cam, out GameObject camGo, out Camera promo, out RenderTexture target, out Vector3 stageCenter)
        {
            _promoReelActive = true;
            Directory.CreateDirectory(outputDir);

            cam = Camera.main;
            DisableHeadTracking(cam);
            _uiCaptureHideScreen = true;
            if (_ui != null) _ui.Active = false;

            _background.SetMode(BackgroundController.BackgroundMode.Stars);
            _passthrough?.SetPassthroughEnabled(false);

            EnsureArcaneSynthSource();
            _arcaneSynth.SetGroove(groove);
            _arcaneSynth.SetBeatEnabled(true);
            _arcaneSynth.SetAirHarp(false, 0.5f, 0.5f);
            _arcaneSynth.BeginRecording(totalDuration + 1.5f);

            stageCenter = new Vector3(0f, 1.85f, 0f);
            _stage.SetPositionAndRotation(stageCenter, Quaternion.identity);
            _stage.localScale = Vector3.one;

            _worldHud.SetUserHidden(!showHud);
            _worldHud.SetVisible(showHud);
            if (showHud) _worldHud.TriggerSummonBloom();
            _padRig.SetVisible(showPads);

            camGo = new GameObject("PromoFeatureCamera");
            promo = camGo.AddComponent<Camera>();
            promo.CopyFrom(cam);
            promo.stereoTargetEye = StereoTargetEyeMask.None;
            promo.fieldOfView = fov;
            promo.enabled = false;
            target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            promo.targetTexture = target;

            for (int w = 0; w < 12; w++)
            {
                _arcaneSynth.StepDeterministic(1f / 30f);
                _arcaneSynth.ReadLatest(_window);
                _analyzer.Process(_window, 1f / 30f);
            }
        }

        void FinishPromoSession(string outputDir, string label, int totalFrames, GameObject camGo, RenderTexture target)
        {
            string wavPath = Path.Combine(outputDir, "soundtrack.wav");
            _arcaneSynth.EndRecordingToWav(wavPath);
            _arcaneSynth.SetAirHarp(false, 0.5f, 0.5f);
            _handsPointer.ClearVirtualOverride();
            _promoForceTether = false;
            _promoReelActive = false;

            Destroy(camGo);
            target.Release();
            Destroy(target);

            Debug.Log($"XR Music Viz: promo clip '{label}' complete ({totalFrames} frames + soundtrack.wav) → {outputDir}");
            if (HasArg("-promoQuit"))
            {
                Application.Quit();
            }
        }

        /// <summary>
        /// Feature video 1: Doctor Strange Eldritch hand mandalas, left palm-up World HUD summon bloom,
        /// curved golden casting rays poking UI buttons, right pinch-flick scene cast, and braided two-hand tether.
        /// </summary>
        IEnumerator CaptureArcaneHandsClip(string outputDir)
        {
            const float fps = 30f;
            const float dt = 1f / fps;
            const float duration = 12.0f;
            int totalFrames = Mathf.RoundToInt(duration * fps);

            SetupPromoSession(outputDir, 1280, 720, 58f, duration,
                ArcaneSynthInput.GroovePreset.Synthwave, showHud: false, showPads: false,
                out Camera cam, out GameObject camGo, out Camera promo, out RenderTexture target, out Vector3 stageCenter);

            _paletteIndex = 0;
            ApplyLook();
            ActivateVisual(VisualCatalogContract.PhosphorChandelier);
            ApplyFraming();

            bool hudSummoned = false;
            bool castPulsar = false;
            bool pokedPalette = false;
            bool castMobius = false;

            for (int f = 0; f < totalFrames; f++)
            {
                float t = f * dt;
                float az = Mathf.Lerp(-0.32f, 0.62f, Smooth01(t / duration)) + 0.08f * Mathf.Sin(t * 0.7f);
                float rad = 2.48f + 0.22f * Mathf.Sin(t * 0.55f);
                float camY = 1.50f + 0.10f * Mathf.Sin(t * 0.8f);
                Vector3 camPos = new Vector3(Mathf.Sin(az) * rad, camY, -Mathf.Cos(az) * rad);
                Vector3 lookTarget = stageCenter + new Vector3(0.05f * Mathf.Sin(t), -0.18f, 0f);
                Quaternion camRot = Quaternion.LookRotation((lookTarget - camPos).normalized, Vector3.up)
                                  * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.6f) * 1.1f);
                cam.transform.SetPositionAndRotation(camPos, camRot);
                _background.Face(cam.transform.forward);

                Vector3 flatFwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                Vector3 flatRight = Vector3.Cross(Vector3.up, flatFwd).normalized;
                float hudLower = t >= 8.2f ? Mathf.Lerp(0.11f, 0.22f, Smooth01((t - 8.2f) / 0.6f)) : 0.11f;
                Vector3 hudPos = camPos + flatFwd * 0.70f + Vector3.down * hudLower;
                Quaternion hudRot = Quaternion.LookRotation(flatFwd, Vector3.up) * Quaternion.Euler(14f, 0f, 0f);
                if (_worldHud.Root != null) _worldHud.Root.SetPositionAndRotation(hudPos, hudRot);

                if (!hudSummoned && t >= 1.35f)
                {
                    hudSummoned = true;
                    _worldHud.SetUserHidden(false);
                    _worldHud.SetVisible(true);
                    _worldHud.TriggerSummonBloom();
                    _arcaneMagic.EmitBurst(hudPos, 18, 0.82f);
                    _arcaneSynth.TriggerPad(7, 0.85f);
                }
                if (!castPulsar && (t >= 4.25f || (hudSummoned && _visualIndex != VisualCatalogContract.PhosphorChandelier)))
                {
                    castPulsar = true;
                    ActivateVisual(VisualCatalogContract.PulsarRidge);
                    ApplyFraming();
                    _arcaneMagic.EmitBurst(_worldHud.GetButtonWorldPosition(WorldSpaceHud.Action.CycleVisual), 14, 0.72f);
                    _arcaneSynth.TriggerPad(4, 0.88f);
                }
                if (!pokedPalette && t >= 6.45f)
                {
                    pokedPalette = true;
                    _paletteIndex = 2; // Ember
                    ApplyLook();
                    _arcaneMagic.EmitBurst(_worldHud.GetButtonWorldPosition(WorldSpaceHud.Action.CyclePalette), 14, 0.70f);
                    _arcaneSynth.TriggerPad(6, 0.85f);
                }
                if (!castMobius && t >= 8.20f)
                {
                    castMobius = true;
                    _paletteIndex = 3; // Aurora
                    ApplyLook();
                    ActivateVisual(VisualCatalogContract.MobiusRidge);
                    ApplyFraming();
                    _arcaneMagic.EmitBurst(camPos + flatFwd * 0.45f, 18, 0.85f);
                    _arcaneSynth.TriggerPad(5, 0.92f);
                }

                Vector3 lRest = camPos + flatFwd * 0.40f - flatRight * 0.21f + Vector3.down * 0.14f;
                Vector3 rRest = camPos + flatFwd * 0.40f + flatRight * 0.21f + Vector3.down * 0.14f;
                Vector3 lPos = lRest;
                Vector3 rPos = rRest;
                Vector3 lNorm = (-flatFwd + Vector3.up * 0.35f).normalized;
                Vector3 rNorm = (-flatFwd + Vector3.up * 0.35f).normalized;
                Vector3 rAim = flatFwd;
                bool lPinch = false;
                bool rPinch = false;
                bool forceTether = false;
                bool rightAimValid = false;

                if (t < 2.6f)
                {
                    // Left palm-up summon ritual facing viewer!
                    float lift = SmoothBand(t, 0.25f, 2.5f);
                    lPos = Vector3.Lerp(lRest, camPos + flatFwd * 0.36f - flatRight * 0.14f + Vector3.down * 0.05f, lift);
                    lNorm = (camPos - lPos).normalized;
                    lPinch = t > 1.2f && t < 1.6f;
                }
                else if (t < 5.0f)
                {
                    // Curved golden casting ray aiming & clicking Next button!
                    Vector3 btn = _worldHud.GetButtonWorldPosition(WorldSpaceHud.Action.CycleVisual);
                    float a = SmoothBand(t, 2.7f, 4.9f);
                    rPos = Vector3.Lerp(rRest, btn - flatFwd * 0.16f + flatRight * 0.08f, a);
                    rAim = (btn - rPos).normalized;
                    rPinch = t > 4.10f && t < 4.45f;
                    rightAimValid = true;
                }
                else if (t < 7.2f)
                {
                    // Aim & click Palette button!
                    Vector3 btn = _worldHud.GetButtonWorldPosition(WorldSpaceHud.Action.CyclePalette);
                    float a = SmoothBand(t, 5.1f, 7.1f);
                    rPos = Vector3.Lerp(rRest, btn - flatFwd * 0.14f + flatRight * 0.06f, a);
                    rAim = (btn - rPos).normalized;
                    rPinch = t > 6.32f && t < 6.62f;
                    rightAimValid = true;
                }
                else if (t < 8.4f)
                {
                    // Quick horizontal right pinch-flick scene cast!
                    float flick = Smooth01((t - 7.3f) / 0.95f);
                    rPos = camPos + flatFwd * 0.42f + flatRight * Mathf.Lerp(-0.08f, 0.34f, flick) + Vector3.down * 0.04f;
                    rPinch = t > 7.45f && t < 8.15f;
                }
                else
                {
                    // Dramatic two-hand Doctor Strange braided scaling energy tether framed cleanly ABOVE the HUD!
                    float span = 0.21f + 0.12f * Mathf.Sin((t - 8.4f) * 2.5f);
                    lPos = camPos + flatFwd * 0.44f - flatRight * span + Vector3.up * 0.03f;
                    rPos = camPos + flatFwd * 0.44f + flatRight * span + Vector3.up * 0.03f;
                    lNorm = flatRight;
                    rNorm = -flatRight;
                    lPinch = true;
                    rPinch = true;
                    forceTether = true;
                }

                float targetScale = forceTether ? 1f + 0.22f * Mathf.Sin((t - 8.4f) * 2.5f) : 1f;
                _stage.localScale = Vector3.Lerp(_stage.localScale, Vector3.one * targetScale, dt * 6f);
                _promoForceTether = forceTether;

                var vLeft = new HandsPointer.TipState { Tracked = true, IsHand = true, Position = lPos, PalmPosition = lPos - flatFwd * 0.04f, PalmNormal = lNorm, Pinching = lPinch, PinchStrength = lPinch ? 1f : 0.2f, AimValid = false, AimOrigin = lPos - flatFwd * 0.04f, AimDirection = flatFwd };
                var vRight = new HandsPointer.TipState { Tracked = true, IsHand = true, Position = rPos, PalmPosition = rPos - flatFwd * 0.04f, PalmNormal = rNorm, Pinching = rPinch, PinchStrength = rPinch ? 1f : 0.25f, AimValid = rightAimValid, AimOrigin = rPos - flatFwd * 0.04f, AimDirection = rAim.sqrMagnitude > 1e-4f ? rAim.normalized : flatFwd };
                _handsPointer.SetVirtualOverride(true, vLeft, vRight);

                StepPromoAudioAndVisuals(cam, dt);
                yield return null;
                RenderAndSavePromoFrame(cam, promo, target, outputDir, f);
            }

            FinishPromoSession(outputDir, "arcane-hands", totalFrames, camGo, target);
        }

        /// <summary>
        /// Feature video 2: VR Musical Instruments — 8-pad curved hexagonal 3D Sound Pad deck,
        /// 16-step Beat Generator cycling Synthwave -> House -> Breakbeat, and Mid-Air Arcane Harp.
        /// </summary>
        IEnumerator CaptureVrSynthClip(string outputDir)
        {
            const float fps = 30f;
            const float dt = 1f / fps;
            const float duration = 14.0f;
            int totalFrames = Mathf.RoundToInt(duration * fps);

            SetupPromoSession(outputDir, 1280, 720, 58f, duration,
                ArcaneSynthInput.GroovePreset.Synthwave, showHud: true, showPads: true,
                out Camera cam, out GameObject camGo, out Camera promo, out RenderTexture target, out Vector3 stageCenter);

            _paletteIndex = 0; // Synthwave
            ApplyLook();
            ActivateVisual(VisualCatalogContract.LaserHall);
            ApplyFraming();

            (float time, int pad)[] padCues =
            {
                (0.75f, 0), (1.30f, 4), (1.85f, 1), (2.40f, 5),
                (2.95f, 2), (3.45f, 6), (4.00f, 3), (4.55f, 7),
                (5.40f, 0), (5.85f, 4), (6.30f, 1), (6.75f, 6),
                (7.25f, 2), (7.70f, 5), (8.15f, 3), (8.65f, 7),
                (9.20f, 0), (9.65f, 4), (10.10f, 6)
            };
            int lastCue = -1;
            bool switchedHouse = false;
            bool switchedBreakbeat = false;
            bool switchedMandel = false;

            for (int f = 0; f < totalFrames; f++)
            {
                float t = f * dt;
                float az = Mathf.Lerp(-0.28f, 0.72f, Smooth01(t / duration)) + 0.08f * Mathf.Sin(t * 0.65f);
                float rad = 2.45f + 0.20f * Mathf.Cos(t * 0.5f);
                float camY = 1.48f + 0.08f * Mathf.Sin(t * 0.75f);
                Vector3 camPos = new Vector3(Mathf.Sin(az) * rad, camY, -Mathf.Cos(az) * rad);

                // Frame both the 8 hexagonal pads in the lower half AND the reactive 3D scene above!
                float glanceDown = t < 10.6f ? 0.34f : Mathf.Lerp(0.34f, 0.10f, Smooth01((t - 10.6f) / 1.5f));
                Vector3 lookTarget = stageCenter + new Vector3(0.05f * Mathf.Sin(t * 0.9f), -0.16f - glanceDown, 0f);
                Quaternion camRot = Quaternion.LookRotation((lookTarget - camPos).normalized, Vector3.up)
                                  * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.55f) * 1.0f);
                cam.transform.SetPositionAndRotation(camPos, camRot);
                _background.Face(cam.transform.forward);

                Vector3 flatFwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                Vector3 flatRight = Vector3.Cross(Vector3.up, flatFwd).normalized;
                Vector3 hudPos = camPos + flatFwd * 0.68f + Vector3.down * 0.095f;
                Quaternion hudRot = Quaternion.LookRotation(flatFwd, Vector3.up) * Quaternion.Euler(14f, 0f, 0f);
                if (_worldHud.Root != null) _worldHud.Root.SetPositionAndRotation(hudPos, hudRot);
                _padRig.FollowHud(_worldHud.Root);

                if (!switchedHouse && t >= 4.90f)
                {
                    switchedHouse = true;
                    _arcaneSynth.SetGroove(ArcaneSynthInput.GroovePreset.House);
                    _paletteIndex = 2; // Ember
                    ApplyLook();
                    _arcaneMagic.EmitBurst(_worldHud.GetButtonWorldPosition(WorldSpaceHud.Action.ToggleBeat), 16, 0.75f);
                }
                if (!switchedBreakbeat && t >= 8.95f)
                {
                    switchedBreakbeat = true;
                    _arcaneSynth.SetGroove(ArcaneSynthInput.GroovePreset.Breakbeat);
                    _paletteIndex = 3; // Aurora
                    ApplyLook();
                    _arcaneMagic.EmitBurst(_worldHud.GetButtonWorldPosition(WorldSpaceHud.Action.ToggleBeat), 16, 0.75f);
                }
                if (!switchedMandel && t >= 10.60f)
                {
                    switchedMandel = true;
                    ActivateVisual(VisualCatalogContract.Mandelbulb);
                    ApplyFraming();
                }

                for (int c = lastCue + 1; c < padCues.Length; c++)
                {
                    if (t >= padCues[c].time)
                    {
                        lastCue = c;
                        _padRig.TriggerPadVisual(padCues[c].pad, _arcaneSynth, _arcaneMagic, 0.96f);
                    }
                }

                Vector3 lPos, rPos, lNorm, rNorm;
                bool lPinch, rPinch;
                bool harpOn = false;
                float harpPitch = 0.5f, harpFilter = 0.5f;

                if (t < 10.5f)
                {
                    int leftPad = Mathf.Clamp(Mathf.FloorToInt(t * 1.4f) % 4, 0, 3);
                    int rightPad = Mathf.Clamp(4 + (Mathf.FloorToInt(t * 1.6f) % 4), 4, 7);
                    float lBounce = Mathf.Abs(Mathf.Sin(t * 5.6f));
                    float rBounce = Mathf.Abs(Mathf.Cos(t * 5.6f));
                    lPos = _padRig.GetPadWorldPosition(leftPad) + Vector3.up * (0.032f + 0.055f * lBounce) - flatFwd * 0.015f;
                    rPos = _padRig.GetPadWorldPosition(rightPad) + Vector3.up * (0.032f + 0.055f * rBounce) - flatFwd * 0.015f;
                    lNorm = Vector3.down;
                    rNorm = Vector3.down;
                    lPinch = lBounce < 0.25f;
                    rPinch = rBounce < 0.25f;
                }
                else
                {
                    // Mid-air Arcane Harp finale!
                    harpOn = true;
                    harpPitch = 0.5f + 0.44f * Mathf.Sin((t - 10.5f) * 2.5f);
                    harpFilter = 0.5f + 0.42f * Mathf.Cos((t - 10.5f) * 1.8f);
                    lPos = camPos + flatFwd * 0.42f - flatRight * 0.23f + Vector3.up * (-0.06f + 0.08f * harpFilter);
                    rPos = camPos + flatFwd * 0.45f + flatRight * (0.10f + (harpFilter - 0.5f) * 0.26f) + Vector3.up * (-0.10f + harpPitch * 0.24f);
                    lNorm = (-flatFwd + Vector3.up * 0.4f).normalized;
                    rNorm = (-flatFwd + Vector3.up * 0.4f).normalized;
                    lPinch = false;
                    rPinch = true;
                }

                _worldHud.SetUserHidden(false);
                _worldHud.SetVisible(true);
                _padRig.SetVisible(true);
                _arcaneSynth.SetAirHarp(harpOn, harpPitch, harpFilter);
                var vLeft = new HandsPointer.TipState { Tracked = true, IsHand = true, Position = lPos, PalmPosition = lPos - flatFwd * 0.04f, PalmNormal = lNorm, Pinching = lPinch, PinchStrength = lPinch ? 1f : 0.2f, AimValid = false, AimOrigin = lPos - flatFwd * 0.04f, AimDirection = flatFwd };
                var vRight = new HandsPointer.TipState { Tracked = true, IsHand = true, Position = rPos, PalmPosition = rPos - flatFwd * 0.04f, PalmNormal = rNorm, Pinching = rPinch, PinchStrength = rPinch ? 1f : 0.25f, AimValid = false, AimOrigin = rPos - flatFwd * 0.04f, AimDirection = flatFwd };
                _handsPointer.SetVirtualOverride(true, vLeft, vRight);

                StepPromoAudioAndVisuals(cam, dt);
                yield return null;
                RenderAndSavePromoFrame(cam, promo, target, outputDir, f);
            }

            FinishPromoSession(outputDir, "vr-synth", totalFrames, camGo, target);
        }

        /// <summary>
        /// Feature video 3: Unobstructed full-bleed beauty showcase of all 6 Pulsr-inspired 3D scenes:
        /// Pulsar Ridge, Mobius Ridge, Vinyl Grooves, Radar Sweep, Spectral Totem, and Wave Ducks.
        /// </summary>
        IEnumerator CapturePulsrScenesClip(string outputDir)
        {
            const float fps = 30f;
            const float dt = 1f / fps;
            const float duration = 15.0f;
            int totalFrames = Mathf.RoundToInt(duration * fps);

            SetupPromoSession(outputDir, 1280, 720, 56f, duration,
                ArcaneSynthInput.GroovePreset.House, showHud: false, showPads: false,
                out Camera cam, out GameObject camGo, out Camera promo, out RenderTexture target, out Vector3 stageCenter);

            (int visual, int palette, ArcaneSynthInput.GroovePreset groove, float radius, float height)[] acts =
            {
                (VisualCatalogContract.PulsarRidge,   0, ArcaneSynthInput.GroovePreset.Synthwave, 2.35f, 1.85f),
                (VisualCatalogContract.MobiusRidge,   3, ArcaneSynthInput.GroovePreset.House,     2.30f, 1.80f),
                (VisualCatalogContract.VinylGrooves,  2, ArcaneSynthInput.GroovePreset.House,     2.35f, 2.15f),
                (VisualCatalogContract.RadarSweep,    1, ArcaneSynthInput.GroovePreset.Breakbeat, 2.40f, 2.05f),
                (VisualCatalogContract.SpectralTotem, 0, ArcaneSynthInput.GroovePreset.Breakbeat, 2.45f, 1.85f),
                (VisualCatalogContract.WaveDucks,     1, ArcaneSynthInput.GroovePreset.AmbientPulse, 2.15f, 2.00f),
            };
            int activeAct = -1;

            for (int f = 0; f < totalFrames; f++)
            {
                float t = f * dt;
                int actIdx = Mathf.Clamp(Mathf.FloorToInt(t / 2.5f), 0, acts.Length - 1);
                float localT = t - actIdx * 2.5f;

                if (actIdx != activeAct)
                {
                    activeAct = actIdx;
                    _paletteIndex = acts[actIdx].palette;
                    ApplyLook();
                    _arcaneSynth.SetGroove(acts[actIdx].groove);
                    ActivateVisual(acts[actIdx].visual);
                    ApplyFraming();
                    _arcaneSynth.TriggerPad(4 + (actIdx % 4), 0.85f);
                }

                float az = -0.35f + actIdx * 0.42f + Smooth01(localT / 2.5f) * 0.48f;
                float rad = acts[actIdx].radius + 0.14f * Mathf.Sin(t * 0.8f);
                float camY = acts[actIdx].height + 0.12f * Mathf.Sin(t * 0.9f);
                Vector3 camPos = new Vector3(Mathf.Sin(az) * rad, camY, -Mathf.Cos(az) * rad);
                Vector3 lookTarget = stageCenter + new Vector3(0f, -0.05f, 0f);
                Quaternion camRot = Quaternion.LookRotation((lookTarget - camPos).normalized, Vector3.up)
                                  * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.5f) * 1.1f);
                cam.transform.SetPositionAndRotation(camPos, camRot);
                _background.Face(cam.transform.forward);

                // Show gentle interactive hand ripple only during Wave Ducks finale; keep first 5 scenes 100% pure beauty!
                if (actIdx == 5)
                {
                    Vector3 flatFwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                    Vector3 flatRight = Vector3.Cross(Vector3.up, flatFwd).normalized;
                    Vector3 rPos = camPos + flatFwd * 0.48f + flatRight * (0.18f * Mathf.Sin(localT * 2.6f)) + Vector3.down * 0.12f;
                    var empty = default(HandsPointer.TipState);
                    var vRight = new HandsPointer.TipState { Tracked = true, IsHand = true, Position = rPos, PalmPosition = rPos - flatFwd * 0.04f, PalmNormal = Vector3.down, Pinching = true, PinchStrength = 1f, AimValid = true, AimOrigin = rPos, AimDirection = flatFwd };
                    _handsPointer.SetVirtualOverride(true, empty, vRight);
                }
                else
                {
                    _handsPointer.SetVirtualOverride(true, default, default);
                }

                StepPromoAudioAndVisuals(cam, dt);
                yield return null;
                RenderAndSavePromoFrame(cam, promo, target, outputDir, f);
            }

            FinishPromoSession(outputDir, "pulsr-scenes", totalFrames, camGo, target);
        }

        /// <summary>
        /// Feature video 4: 9:16 vertical (720x1280) store preview for Apple App Store &amp; Google Play
        /// across Phosphor Chandelier, Pulsar Ridge, Laser Hall, and Mandelbulb.
        /// </summary>
        IEnumerator CapturePortraitStoreClip(string outputDir)
        {
            const float fps = 30f;
            const float dt = 1f / fps;
            const float duration = 12.0f;
            int totalFrames = Mathf.RoundToInt(duration * fps);

            SetupPromoSession(outputDir, 720, 1280, 68f, duration,
                ArcaneSynthInput.GroovePreset.Synthwave, showHud: true, showPads: true,
                out Camera cam, out GameObject camGo, out Camera promo, out RenderTexture target, out Vector3 stageCenter);

            (int visual, int palette)[] acts =
            {
                (VisualCatalogContract.PhosphorChandelier, 0),
                (VisualCatalogContract.PulsarRidge,        1),
                (VisualCatalogContract.LaserHall,          2),
                (VisualCatalogContract.Mandelbulb,         3),
            };
            int activeAct = -1;

            for (int f = 0; f < totalFrames; f++)
            {
                float t = f * dt;
                int actIdx = Mathf.Clamp(Mathf.FloorToInt(t / 3.0f), 0, acts.Length - 1);
                if (actIdx != activeAct)
                {
                    activeAct = actIdx;
                    _paletteIndex = acts[actIdx].palette;
                    ApplyLook();
                    ActivateVisual(acts[actIdx].visual);
                    ApplyFraming();
                    _padRig.TriggerPadVisual(4 + (actIdx % 4), _arcaneSynth, _arcaneMagic, 0.94f);
                }

                float az = Mathf.Lerp(-0.35f, 0.85f, Smooth01(t / duration));
                float rad = 2.65f + 0.25f * Mathf.Sin(t * 0.7f);
                float camY = 1.48f + 0.14f * Mathf.Sin(t * 0.6f);
                Vector3 camPos = new Vector3(Mathf.Sin(az) * rad, camY, -Mathf.Cos(az) * rad);
                Vector3 lookTarget = stageCenter + new Vector3(0f, -0.22f, 0f);
                Quaternion camRot = Quaternion.LookRotation((lookTarget - camPos).normalized, Vector3.up);
                cam.transform.SetPositionAndRotation(camPos, camRot);
                _background.Face(cam.transform.forward);

                Vector3 flatFwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                Vector3 flatRight = Vector3.Cross(Vector3.up, flatFwd).normalized;
                Vector3 hudPos = camPos + flatFwd * 0.84f + Vector3.down * 0.22f;
                Quaternion hudRot = Quaternion.LookRotation(flatFwd, Vector3.up) * Quaternion.Euler(14f, 0f, 0f);
                if (_worldHud.Root != null) _worldHud.Root.SetPositionAndRotation(hudPos, hudRot);
                _padRig.FollowHud(_worldHud.Root);

                // Expressive hand mandalas framing the bottom of the vertical composition (AimValid=false so rays don't misfire HUD buttons)
                _worldHud.SetUserHidden(false);
                _worldHud.SetVisible(true);
                _padRig.SetVisible(true);
                Vector3 lPos = camPos + flatFwd * 0.56f - flatRight * 0.15f + Vector3.down * 0.28f + Vector3.up * (0.04f * Mathf.Sin(t * 2.5f));
                Vector3 rPos = camPos + flatFwd * 0.56f + flatRight * 0.15f + Vector3.down * 0.28f + Vector3.up * (0.04f * Mathf.Cos(t * 2.5f));
                var vLeft = new HandsPointer.TipState { Tracked = true, IsHand = true, Position = lPos, PalmPosition = lPos - flatFwd * 0.04f, PalmNormal = (-flatFwd + Vector3.up * 0.35f).normalized, Pinching = actIdx == 1, PinchStrength = 0.6f, AimValid = false, AimOrigin = lPos, AimDirection = flatFwd };
                var vRight = new HandsPointer.TipState { Tracked = true, IsHand = true, Position = rPos, PalmPosition = rPos - flatFwd * 0.04f, PalmNormal = (-flatFwd + Vector3.up * 0.35f).normalized, Pinching = actIdx >= 2, PinchStrength = 0.8f, AimValid = false, AimOrigin = rPos, AimDirection = flatFwd };
                _handsPointer.SetVirtualOverride(true, vLeft, vRight);

                StepPromoAudioAndVisuals(cam, dt);
                yield return null;
                RenderAndSavePromoFrame(cam, promo, target, outputDir, f);
            }

            FinishPromoSession(outputDir, "portrait-store", totalFrames, camGo, target);
        }
    }
}
