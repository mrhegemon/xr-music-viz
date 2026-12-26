using System;
using UnityEngine;
using XrMusicViz.Audio;
using XrMusicViz.Core;
using XrMusicViz.Look;
using XrMusicViz.Visuals;

namespace XrMusicViz.App.Hands
{
    /// <summary>
    /// Ergonomic curved 3D VR musical instrument & sound-pad deck anchored gently below the World HUD.
    /// Houses 8 velocity-sensitive hexagonal arcane sigil pads (4 drums on the left, 4 harmonic scale
    /// chord pads on the right), a center Beat Generator groove chip, a 16-step live sequencer LED bar,
    /// and expanding golden shockwave rings on every strike.
    /// </summary>
    public sealed class ArcanePadRig
    {
        public const int PadCount = 8;

        static readonly string[] PadLabels = { "KICK", "SNARE", "HAT", "CLAP", "ROOT", "3RD", "5TH", "OCT" };
        static readonly string[] Hints =
        {
            "Tap or pinch for kick drum", "Tap or pinch for snare", "Tap or pinch for hi-hat", "Tap or pinch for clap",
            "Play the root chord", "Play the third", "Play the fifth", "Play one octave up", "Tap or pinch to change the beat pattern"
        };
        static readonly Color DrumBase  = new Color(0.24f, 0.09f, 0.05f, 0.92f);
        static readonly Color DrumGlow  = new Color(1.0f, 0.54f, 0.16f, 1f);
        static readonly Color ChordBase = new Color(0.06f, 0.18f, 0.22f, 0.92f);
        static readonly Color ChordGlow = new Color(0.32f, 0.96f, 0.88f, 1f);

        struct Pad
        {
            public Transform Anchor;
            public Transform Cap;
            public Renderer Face;
            public TextMesh Label;
            public float Radius;
            public float Glow;
            public float Ripple;
            public float Cooldown;
            public bool IsDrum;
        }

        const int RingSteps = 18; // crisp hexagonal/octagonal glowing rune rim
        const float PadRadius = 0.036f;
        const float ArcRadius = 0.44f;

        readonly Pad[] _pads = new Pad[PadCount];
        Transform _root;
        Transform _grooveChip;
        Renderer _grooveFace;
        TextMesh _grooveLabel;
        float _grooveCooldown;
        float _grooveGlow;
        int _shownGroove = -2;

        Material _padMat;
        Material _neonMat;
        Mesh _hexMesh, _chipMesh;
        WaveNeonMesh _neon;
        Font _font;
        bool _visible;
        PadPress _leftPress;
        PadPress _rightPress;

        public Transform Root => _root;
        public bool Visible => _visible;
        public string Hint { get; private set; }
        public bool LeftOverPads { get; private set; }
        public bool RightOverPads { get; private set; }
        public bool LeftRayOnPads { get; private set; }
        public Vector3 LeftRayTarget { get; private set; }
        public Vector3 LeftRayNormal { get; private set; }
        public bool RightRayOnPads { get; private set; }
        public Vector3 RightRayTarget { get; private set; }
        public Vector3 RightRayNormal { get; private set; }

        public void Attach(Transform parent, Material barMaterial)
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = barMaterial != null ? barMaterial.shader : Shader.Find("Unlit/Color");
            _padMat = new Material(shader) { name = "ArcanePadMat" };
            _neonMat = WaveNeonMesh.CreateMaterial(1.25f, 0.8f, 0.34f);

            _root = new GameObject("ArcanePadRig").transform;
            _root.SetParent(parent, false);

            _hexMesh = BuildHexMesh(PadRadius, Color.white);
            _chipMesh = BuildHexMesh(0.032f, Color.white);

            // Curved ergonomic arc: 4 drum pads on the left (-36°..-10°), 4 synth chord pads on the right (+10°..+36°).
            float[] anglesDeg = { -35f, -26.5f, -18f, -9.5f, 9.5f, 18f, 26.5f, 35f };
            for (int i = 0; i < PadCount; i++)
            {
                bool isDrum = i < 4;
                float rad = anglesDeg[i] * Mathf.Deg2Rad;
                Vector3 localPos = new Vector3(
                    Mathf.Sin(rad) * ArcRadius,
                    (i % 2 == 0 ? 0.012f : -0.012f),
                    (Mathf.Cos(rad) - 1f) * ArcRadius * 0.65f);
                Quaternion localRot = Quaternion.Euler(0f, anglesDeg[i] * 0.55f, 0f);

                var anchor = new GameObject("Pad_" + PadLabels[i]).transform;
                anchor.SetParent(_root, false);
                anchor.localPosition = localPos;
                anchor.localRotation = localRot;

                var cap = new GameObject("Cap").transform;
                cap.SetParent(anchor, false);
                cap.gameObject.AddComponent<MeshFilter>().sharedMesh = _hexMesh;
                var mr = cap.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _padMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.sortingOrder = 22;
                SetColor(mr, isDrum ? DrumBase : ChordBase);

                TextMesh lbl = CreateText(PadLabels[i], cap, new Vector3(0f, 0f, -0.002f), 0.0085f);
                lbl.text = PadLabels[i];
                lbl.color = isDrum ? new Color(1f, 0.85f, 0.62f, 1f) : new Color(0.76f, 0.98f, 0.95f, 1f);

                _pads[i] = new Pad
                {
                    Anchor = anchor,
                    Cap = cap,
                    Face = mr,
                    Label = lbl,
                    Radius = PadRadius,
                    IsDrum = isDrum
                };
            }

            // Center Beat Generator groove chip.
            _grooveChip = new GameObject("BeatGrooveChip").transform;
            _grooveChip.SetParent(_root, false);
            _grooveChip.localPosition = new Vector3(0f, 0.006f, 0.01f);
            _grooveChip.gameObject.AddComponent<MeshFilter>().sharedMesh = _chipMesh;
            _grooveFace = _grooveChip.gameObject.AddComponent<MeshRenderer>();
            _grooveFace.sharedMaterial = _padMat;
            _grooveFace.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _grooveFace.sortingOrder = 22;
            SetColor(_grooveFace, new Color(0.16f, 0.12f, 0.05f, 0.94f));
            _grooveLabel = CreateText("Groove", _grooveChip, new Vector3(0f, 0f, -0.002f), 0.0072f);
            _grooveLabel.text = "BEAT";
            _grooveLabel.color = new Color(1f, 0.88f, 0.55f, 1f);

            // WaveNeonMesh: 8 pad outline rims + 8 strike shockwave rings + 1 groove rim = 17 strands, plus 16 step-sequencer LED sprites.
            var strandCounts = new int[PadCount * 2 + 1];
            for (int i = 0; i < strandCounts.Length; i++) strandCounts[i] = RingSteps + 1;
            _neon = new WaveNeonMesh("ArcanePadRunes", _root, _neonMat,
                new Bounds(Vector3.zero, new Vector3(1.2f, 0.6f, 0.8f)),
                strandCounts, Array.Empty<int>(), 16);

            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_root != null) _root.gameObject.SetActive(_visible);
            if (!_visible)
            {
                LeftOverPads = LeftRayOnPads = false;
                RightOverPads = RightRayOnPads = false;
                _leftPress = _rightPress = default;
                Hint = string.Empty;
            }
        }

        public void ToggleVisible() => SetVisible(!_visible);

        /// <summary>Anchors the curved pad deck ergonomically right beneath the World HUD (like a floating handpan/MPC).</summary>
        public void FollowHud(Transform hudRoot)
        {
            if (_root == null || hudRoot == null) return;
            // Keep even the top row of lights clear of the controls during the panel's scale animation.
            _root.position = hudRoot.position + hudRoot.rotation * new Vector3(0f, -WorldSpaceHud.PanelH * 0.5f - 0.075f, -0.024f);
            _root.rotation = hudRoot.rotation * Quaternion.Euler(14f, 0f, 0f);
        }

        /// <summary>World position of pad <paramref name="index"/> (0..7), useful for scripted simulator demos.</summary>
        public Vector3 GetPadWorldPosition(int index)
        {
            if (index < 0 || index >= PadCount || _pads[index].Anchor == null) return _root != null ? _root.position : Vector3.zero;
            return _pads[index].Anchor.position;
        }

        /// <summary>Programmatically triggers a pad (keyboard 1-8 or demo choreography) with full visual shockwave.</summary>
        public void TriggerPadVisual(int index, ArcaneSynthInput synth, ArcaneHandsVisual magic, float velocity = 0.95f)
        {
            if (index < 0 || index >= PadCount) return;
            synth?.TriggerPad(index, velocity);
            _pads[index].Glow = 1f;
            _pads[index].Ripple = 1f;
            if (_visible && _pads[index].Anchor != null)
            {
                magic?.EmitBurst(_pads[index].Anchor.position, 10, 0.55f);
            }
        }

        public void Tick(
            in HandsPointer.TipState left,
            in HandsPointer.TipState right,
            ArcaneSynthInput synth,
            ArcaneHandsVisual magic,
            Palette palette,
            float dt,
            bool allowInput = true,
            bool blockLeft = false,
            bool blockRight = false)
        {
            if (!_visible || _root == null) return;
            float stepDt = Mathf.Clamp(dt, 0f, 0.1f);

            Contact l = Sample(left, ref _leftPress, blockLeft);
            Contact r = Sample(right, ref _rightPress, blockRight);
            LeftOverPads = l.Hover >= 0;
            RightOverPads = r.Hover >= 0;
            int focus = RightOverPads ? r.Hover : l.Hover;
            Hint = focus < 0 ? string.Empty : Hints[focus];
            LeftRayOnPads = l.Ray; LeftRayTarget = l.Position; LeftRayNormal = l.Normal;
            RightRayOnPads = r.Ray; RightRayTarget = r.Position; RightRayNormal = r.Normal;

            for (int i = 0; i < PadCount; i++)
            {
                Pad p = _pads[i];
                if (p.Cooldown > 0f) p.Cooldown -= stepDt;

                bool hover = l.Hover == i || r.Hover == i;
                bool touching = l.Touch == i || r.Touch == i;
                bool hit = l.Strike == i || r.Strike == i;

                if (allowInput && hit && p.Cooldown <= 0f)
                {
                    float speed = (l.Strike == i ? left : right).Velocity.magnitude;
                    float vel = Mathf.Clamp(0.65f + speed * 0.45f, 0.65f, 1.1f);
                    synth?.TriggerPad(i, vel);
                    p.Cooldown = 0.14f;
                    p.Glow = 1f;
                    p.Ripple = 1f;
                    magic?.EmitBurst(p.Anchor.position, 10, 0.45f + speed * 0.25f);
                }

                p.Glow = Mathf.Max(0f, p.Glow - stepDt * 3.2f);
                p.Ripple = Mathf.Max(0f, p.Ripple - stepDt * 2.2f);

                Color baseCol = p.IsDrum ? DrumBase : ChordBase;
                Color glowCol = p.IsDrum ? DrumGlow : ChordGlow;
                Color faceCol = Color.Lerp(baseCol, glowCol, (hover ? 0.28f : 0f) + p.Glow * 0.72f);
                SetColor(p.Face, faceCol);
                p.Cap.localPosition = new Vector3(0f, 0f, touching || p.Glow > 0.55f ? 0.005f : hover ? -0.001f : -0.003f);
                _pads[i] = p;

                // Glowing hex rune outline + expanding strike shockwave ring in WaveNeonMesh (local to _root).
                DrawPadRing(i, p.Anchor, p.Radius * 1.06f, glowCol * (0.65f + p.Glow * 1.1f), hover ? 0.0032f : 0.0021f);
                if (p.Ripple > 0.02f)
                {
                    float expand = p.Radius * (1.1f + (1f - p.Ripple) * 1.9f);
                    Color rc = glowCol * (1.35f * p.Ripple);
                    rc.a = p.Ripple * 0.9f;
                    DrawPadRing(PadCount + i, p.Anchor, expand, rc, 0.0028f * p.Ripple);
                }
                else
                {
                    _neon.HideStrand(PadCount + i);
                }
            }

            // The centre pad starts the next groove, even if the beat is currently off.
            if (_grooveCooldown > 0f) _grooveCooldown -= stepDt;
            bool gClick = l.Strike == PadCount || r.Strike == PadCount;
            if (allowInput && gClick && _grooveCooldown <= 0f && synth != null)
            {
                synth.CycleGroove();
                _grooveCooldown = 0.35f;
                _grooveGlow = 1f;
                magic?.EmitBurst(_grooveChip.position, 12, 0.55f);
            }
            _grooveGlow = Mathf.Max(0f, _grooveGlow - stepDt * 3f);
            int groove = synth != null && synth.BeatEnabled ? synth.GrooveIndex : -1;
            if (_shownGroove != groove)
            {
                _shownGroove = groove;
                _grooveLabel.text = groove < 0 ? "BEAT OFF" : synth.GrooveName.ToUpperInvariant();
            }
            Color chipGold = new Color(1.35f, 0.85f, 0.25f, 0.95f);
            bool chipHover = l.Hover == PadCount || r.Hover == PadCount;
            SetColor(_grooveFace, Color.Lerp(new Color(0.16f, 0.12f, 0.05f, 0.94f), chipGold,
                (chipHover ? 0.22f : 0f) + _grooveGlow * 0.7f));
            DrawPadRing(PadCount * 2, _grooveChip, 0.035f, chipGold * (0.75f + _grooveGlow), 0.0024f);

            // 16-step live Beat Generator LED strip arcing along the top edge of the pad deck.
            int activeStep = synth != null && synth.BeatEnabled ? synth.CurrentStep : -1;
            for (int s = 0; s < 16; s++)
            {
                float deg = Mathf.Lerp(-32f, 32f, s / 15f);
                float rad = deg * Mathf.Deg2Rad;
                Vector3 lp = new Vector3(Mathf.Sin(rad) * ArcRadius, 0.064f, (Mathf.Cos(rad) - 1f) * ArcRadius * 0.65f);
                bool current = s == activeStep;
                bool downbeat = (s & 3) == 0;
                Color c = current
                    ? new Color(1.9f, 1.35f, 0.55f, 1f)
                    : downbeat
                        ? new Color(0.95f, 0.6f, 0.2f, 0.65f)
                        : new Color(0.35f, 0.75f, 0.72f, 0.38f);
                _neon.Sprite(s, lp, current ? 0.011f : downbeat ? 0.0065f : 0.0048f, c);
            }

            _neon.Upload();
        }

        void DrawPadRing(int strandIndex, Transform anchor, float radius, Color color, float halfWidth)
        {
            for (int k = 0; k <= RingSteps; k++)
            {
                float a = (k / (float)RingSteps) * Mathf.PI * 2f + Mathf.PI / 6f;
                Vector3 pLocal = anchor.localPosition + anchor.localRotation * new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, -0.003f);
                _neon.Point(strandIndex, k, pLocal, color, halfWidth);
            }
        }

        struct Contact
        {
            public int Hover, Touch, Strike;
            public bool Ray;
            public Vector3 Position, Normal;
        }

        // Direct touch takes priority over an aim ray. Pick the closest centre in overlapping
        // hit areas, so one finger can never play two neighbours or also switch the groove.
        Contact Sample(in HandsPointer.TipState tip, ref PadPress press, bool blocked)
        {
            var contact = new Contact { Hover = -1, Touch = -1, Strike = -1 };
            if (blocked || !tip.Tracked)
            {
                press = default;
                return contact;
            }

            float best = float.PositiveInfinity;
            float depth = float.NegativeInfinity;
            for (int i = 0; i <= PadCount; i++)
            {
                Transform t = i < PadCount ? _pads[i].Anchor : _grooveChip;
                Vector3 local = t.InverseTransformPoint(tip.Position);
                float radius = (i < PadCount ? _pads[i].Radius : 0.032f) + 0.008f;
                float radial = local.x * local.x + local.y * local.y;
                if (local.z < -0.06f || local.z >= 0.045f || radial > radius * radius || radial >= best) continue;
                best = radial;
                depth = local.z;
                contact.Hover = i;
            }

            if (depth >= -0.008f) contact.Touch = contact.Hover;
            if (contact.Hover < 0 && tip.AimValid)
            {
                contact.Hover = RayHitPad(tip, out contact.Position, out contact.Normal);
                contact.Ray = contact.Hover >= 0;
            }

            if (press.Tick(tip, depth)) contact.Strike = contact.Hover;
            return contact;
        }

        int RayHitPad(in HandsPointer.TipState tip, out Vector3 worldHit, out Vector3 worldNormal)
        {
            worldHit = Vector3.zero;
            worldNormal = Vector3.up;

            int best = -1;
            float bestDist = 2.6f;

            for (int i = 0; i <= PadCount; i++)
            {
                Transform t = i < PadCount ? _pads[i].Anchor : _grooveChip;
                float rad = i < PadCount ? _pads[i].Radius + 0.008f : 0.036f;
                if (t == null) continue;
                Vector3 o = t.InverseTransformPoint(tip.AimOrigin);
                Vector3 d = t.InverseTransformDirection(tip.AimDirection);
                if (d.z > 0.08f && o.z < -0.03f)
                {
                    float dist = -o.z / d.z;
                    if (dist > 0f && dist < bestDist)
                    {
                        Vector3 hit = o + d * dist;
                        if (hit.x * hit.x + hit.y * hit.y <= rad * rad)
                        {
                            bestDist = dist;
                            best = i;
                            worldHit = t.TransformPoint(new Vector3(hit.x, hit.y, -0.003f));
                            worldNormal = -t.forward;
                        }
                    }
                }
            }

            return best;
        }

        TextMesh CreateText(string name, Transform parent, Vector3 localPos, float height)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = _font;
            tm.fontSize = 48;
            tm.characterSize = height / 4.2f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (_font != null) mr.sharedMaterial = _font.material;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.sortingOrder = 24;
            }

            return tm;
        }

        static MaterialPropertyBlock _colors;

        static void SetColor(Renderer r, Color c)
        {
            if (r == null) return;
            _colors ??= new MaterialPropertyBlock();
            _colors.SetColor("_Color", c);
            r.SetPropertyBlock(_colors);
        }

        static Mesh BuildHexMesh(float radius, Color color)
        {
            const int sides = 6;
            var verts = new Vector3[sides + 1];
            var colors = new Color[sides + 1];
            var tris = new int[sides * 3];
            verts[0] = Vector3.zero;
            colors[0] = color;
            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f + Mathf.PI / 6f;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
                colors[i + 1] = color;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = (i + 1) % sides + 1;
            }

            var mesh = new Mesh { name = "HexPad" };
            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        public void Release()
        {
            CreatureDraw.DestroyOwned(_hexMesh);
            CreatureDraw.DestroyOwned(_chipMesh);
            _hexMesh = _chipMesh = null;
            _neon?.Release();
            _neon = null;
            if (_neonMat != null) CreatureDraw.DestroyOwned(_neonMat);
            _neonMat = null;
            if (_padMat != null) CreatureDraw.DestroyOwned(_padMat);
            _padMat = null;
        }
    }
}
