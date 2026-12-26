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
        /// Choreographed dynamic simulator promo reel (-promoReel &lt;dir&gt; [-promoQuit]):
        /// Smooth natural human-like camera motion across 6 signature scenes (including Pulsr-inspired
        /// scenes), live World UI button pokes with golden Dr. Strange Eldritch hand mandalas and
        /// curved casting rays, two-hand energy scaling tether, and live hits on the floating 8-pad
        /// Arcane Sound Pad deck + Beat Generator. Exports 30 fps 1280x720 PNGs plus frame-accurate
        /// synchronized stereo WAV audio from <see cref="ArcaneSynthInput"/>.
        /// </summary>
        IEnumerator CaptureDynamicPromoReel(string outputDir)
        {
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
    }
}
