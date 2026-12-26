using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;
using XrMusicViz.Visuals;

namespace XrMusicViz.App.Hands
{
    /// <summary>
    /// Doctor Strange–inspired Eldritch Magic visuals for tracked hands and controllers, rendered in
    /// one stereo-safe draw call via <see cref="WaveNeonMesh"/>:
    /// - Counter-rotating concentric sacred-geometry rune mandalas (outer ring, inner ring, double-square
    ///   octagram star) orbiting each palm/controller and blooming smoothly when pinching, aiming, or summoning.
    /// - Curved golden-spark Bezier casting rays with a spinning mini-mandala reticle on UI/pad targets.
    /// - Two-hand arcane energy tether with a central spinning sigil during two-hand stage scaling.
    /// - Pooled rising ember sparks trailing behind fast hand motion, pad hits, and pinch-flick casts.
    /// </summary>
    public sealed class ArcaneHandsVisual
    {
        const int RingSteps = 32;
        const int SquareSteps = 5;
        const int RaySteps = 16;
        const int TetherSteps = 20;
        const int ReticleSteps = 16;
        const int MaxSparks = 36;
        const int MandalaOrbs = 12; // 6 orbiting rune sparks per hand

        // Strand indices:
        // Per hand (2 hands × 4 strands = 8): OuterRing, InnerRing, SquareA, SquareB
        // Casting rays (2): LeftRay, RightRay
        // Reticles (2): LeftReticle, RightReticle
        // Two-hand tether (3): TetherArcA, TetherArcB, TetherCenterRing
        const int StrandsPerHand = 4;
        const int LeftHandBase = 0;
        const int RightHandBase = 4;
        const int LeftRayStrand = 8;
        const int RightRayStrand = 9;
        const int LeftReticleStrand = 10;
        const int RightReticleStrand = 11;
        const int TetherArcA = 12;
        const int TetherArcB = 13;
        const int TetherRing = 14;
        const int TotalStrands = 15;

        struct Spark
        {
            public Vector3 Pos;
            public Vector3 Vel;
            public float Life;
            public float Size;
            public float HueShift;
        }

        readonly Spark[] _sparks = new Spark[MaxSparks];
        int _nextSpark;
        float _clock;
        float _leftBloom;
        float _rightBloom;
        float _sparkCooldown;

        Transform _root;
        WaveNeonMesh _mesh;
        Material _material;

        // Fiery Doctor Strange Eldritch amber-gold (deep saturated orange-gold so core stays rich gold, not white).
        static readonly Color EldritchGold = new Color(1.65f, 0.56f, 0.04f, 1f);
        static readonly Color EldritchHot  = new Color(1.95f, 0.96f, 0.14f, 1f);
        static readonly Color EldritchEmber = new Color(1.55f, 0.26f, 0.02f, 1f);

        public void Attach(Transform parent)
        {
            _root = new GameObject("ArcaneHandsMagic").transform;
            _root.SetParent(parent, false);

            _material = WaveNeonMesh.CreateMaterial(0.85f, 0.95f, 0.28f);
            var strandCounts = new int[TotalStrands];
            for (int h = 0; h < 2; h++)
            {
                int b = h * StrandsPerHand;
                strandCounts[b + 0] = RingSteps + 1;
                strandCounts[b + 1] = RingSteps + 1;
                strandCounts[b + 2] = SquareSteps;
                strandCounts[b + 3] = SquareSteps;
            }

            strandCounts[LeftRayStrand] = RaySteps;
            strandCounts[RightRayStrand] = RaySteps;
            strandCounts[LeftReticleStrand] = ReticleSteps + 1;
            strandCounts[RightReticleStrand] = ReticleSteps + 1;
            strandCounts[TetherArcA] = TetherSteps;
            strandCounts[TetherArcB] = TetherSteps;
            strandCounts[TetherRing] = ReticleSteps + 1;

            // Large bounds in world space because hands follow the user freely around the room.
            _mesh = new WaveNeonMesh("EldritchMandalaMesh", _root, _material,
                new Bounds(Vector3.zero, Vector3.one * 24f),
                strandCounts, System.Array.Empty<int>(), MaxSparks + MandalaOrbs);
        }

        public void Release()
        {
            _mesh?.Release();
            _mesh = null;
            if (_material != null) CreatureDraw.DestroyOwned(_material);
            _material = null;
        }

        /// <summary>Spawns a burst of golden arcane embers (on pad hit, button press, or scene cast).</summary>
        public void EmitBurst(Vector3 worldPos, int count = 8, float speed = 0.55f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + _clock * 3.1f;
                float elev = Mathf.Sin(i * 2.17f + _clock) * 0.55f;
                Vector3 dir = new Vector3(Mathf.Cos(a), elev + 0.35f, Mathf.Sin(a)).normalized;
                SpawnSpark(worldPos, dir * (speed * (0.55f + 0.45f * BarsKit.Hash(i, _nextSpark))), 0.016f, (i & 1) * 0.4f);
            }
        }

        public void Tick(
            in HandsPointer.TipState left,
            in HandsPointer.TipState right,
            bool leftRayHit, Vector3 leftRayTarget, Vector3 leftRayNormal,
            bool rightRayHit, Vector3 rightRayTarget, Vector3 rightRayNormal,
            bool twoHandScaling,
            bool airHarpActive,
            AudioFeatures features,
            Palette palette,
            float dt)
        {
            if (_mesh == null) return;
            float stepDt = Mathf.Clamp(dt, 0f, 0.1f);
            _clock += stepDt;

            Color accent = palette != null ? WaveNeonTint.Lift(palette.Sample(0.75f)) : EldritchGold;
            Color primaryGold = Color.Lerp(EldritchGold, accent * 1.2f, 0.10f);
            Color hotGold = Color.Lerp(EldritchHot, EldritchGold * 1.35f, 0.20f);
            float pulse = features != null ? features.Pulse : 0f;
            float bass = features != null ? features.Bass : 0f;

            // Smooth bloom intensity per hand: gentle aura at rest, full Eldritch shield when pinching/summoning/aiming.
            float leftTarget = left.Tracked
                ? (left.Pinching || left.PalmUpToHead || leftRayHit || twoHandScaling ? 1f : 0.36f + left.PinchStrength * 0.5f)
                : 0f;
            float rightTarget = right.Tracked
                ? (right.Pinching || right.PalmUpToHead || rightRayHit || twoHandScaling || airHarpActive ? 1f : 0.36f + right.PinchStrength * 0.5f)
                : 0f;

            _leftBloom = Mathf.Lerp(_leftBloom, leftTarget, 1f - Mathf.Exp(-stepDt * 12f));
            _rightBloom = Mathf.Lerp(_rightBloom, rightTarget, 1f - Mathf.Exp(-stepDt * 12f));

            DrawHandMandala(LeftHandBase, 0, left, _leftBloom, 1f, primaryGold, hotGold, pulse, bass);
            DrawHandMandala(RightHandBase, 6, right, _rightBloom, -1f, airHarpActive ? Color.Lerp(primaryGold, accent * 1.6f, 0.55f) : primaryGold, hotGold, pulse, bass);

            DrawCastRay(LeftRayStrand, LeftReticleStrand, left, leftRayHit, leftRayTarget, leftRayNormal, primaryGold, hotGold, pulse);
            DrawCastRay(RightRayStrand, RightReticleStrand, right, rightRayHit, rightRayTarget, rightRayNormal, primaryGold, hotGold, pulse);

            DrawTwoHandTether(left, right, twoHandScaling, primaryGold, hotGold, pulse);

            // Emit subtle ember trails when moving hands briskly or weaving the Air Harp.
            _sparkCooldown -= stepDt;
            if (_sparkCooldown <= 0f)
            {
                if (left.Tracked && (left.Velocity.magnitude > 0.38f || left.Pinching))
                {
                    SpawnSpark(left.Position, -left.Velocity * 0.15f + Vector3.up * 0.18f, 0.011f, 0.1f);
                    _sparkCooldown = 0.035f;
                }
                if (right.Tracked && (right.Velocity.magnitude > 0.38f || right.Pinching || airHarpActive))
                {
                    SpawnSpark(right.Position, -right.Velocity * 0.15f + Vector3.up * 0.22f, airHarpActive ? 0.015f : 0.011f, airHarpActive ? 0.7f : 0.2f);
                    _sparkCooldown = 0.032f;
                }
            }

            TickSparks(stepDt, primaryGold, accent);
            _mesh.Upload();
        }

        void DrawHandMandala(int strandBase, int orbOffset, in HandsPointer.TipState tip, float bloom, float spinDir,
            Color gold, Color hot, float pulse, float bass)
        {
            if (!tip.Tracked || bloom < 0.04f)
            {
                for (int i = 0; i < StrandsPerHand; i++) _mesh.HideStrand(strandBase + i);
                for (int k = 0; k < 6; k++) _mesh.HideSprite(MaxSparks + orbOffset + k);
                return;
            }

            // Build orthonormal mandala plane perpendicular to the palm normal (facing user/target).
            Vector3 normal = tip.PalmNormal.sqrMagnitude > 0.01f ? tip.PalmNormal.normalized : Vector3.up;
            Vector3 refAxis = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Cross(refAxis, normal).normalized;
            Vector3 up = Vector3.Cross(normal, right).normalized;

            Vector3 center = Vector3.Lerp(tip.PalmPosition, tip.Position, 0.35f) + normal * 0.018f;
            float outerR = Mathf.Lerp(0.030f, 0.084f, bloom) * (1f + bass * 0.12f + pulse * 0.1f);
            float innerR = outerR * 0.68f;
            float lineW = Mathf.Lerp(0.0018f, 0.0034f, bloom) * (1f + pulse * 0.25f);
            float spinSpeed = (0.75f + bloom * 1.4f + bass * 0.6f) * spinDir;
            float spinA = _clock * spinSpeed;
            float spinB = -_clock * spinSpeed * 1.35f;

            Color outerCol = gold * (0.65f + bloom * 0.75f + pulse * 0.35f);
            outerCol.a = Mathf.Clamp01(0.35f + bloom * 0.65f);
            Color innerCol = hot * (0.55f + bloom * 0.85f);
            innerCol.a = outerCol.a;

            // 1. Outer rune circle with subtle audio-reactive harmonic scallops.
            for (int i = 0; i <= RingSteps; i++)
            {
                float a = (i / (float)RingSteps) * Mathf.PI * 2f + spinA;
                float scallop = 1f + 0.045f * Mathf.Sin(a * 8f - _clock * 4f) * (0.3f + pulse);
                Vector3 p = center + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * (outerR * scallop);
                _mesh.Point(strandBase + 0, i, p, outerCol, lineW);
            }

            // 2. Counter-rotating inner sacred circle.
            for (int i = 0; i <= RingSteps; i++)
            {
                float a = (i / (float)RingSteps) * Mathf.PI * 2f + spinB;
                Vector3 p = center + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * innerR;
                _mesh.Point(strandBase + 1, i, p, innerCol, lineW * 0.8f);
            }

            // 3 & 4. Inscribed double-square octagram (classic Eldritch 8-pointed star sigil).
            float sqR = outerR * 0.96f;
            for (int sq = 0; sq < 2; sq++)
            {
                float offset = (sq == 0 ? spinA : spinA + Mathf.PI * 0.25f);
                Color sc = Color.Lerp(outerCol, hot, 0.35f + sq * 0.25f);
                sc.a = outerCol.a * 0.92f;
                for (int c = 0; c < SquareSteps; c++)
                {
                    float a = offset + (c % 4) * (Mathf.PI * 0.5f);
                    Vector3 p = center + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * sqR;
                    _mesh.Point(strandBase + 2 + sq, c, p, sc, lineW * 0.78f);
                }
            }

            // 6 orbiting golden rune sparks around the mandala perimeter.
            for (int k = 0; k < 6; k++)
            {
                float a = spinB * 1.15f + (k / 6f) * Mathf.PI * 2f;
                float r = (k & 1) == 0 ? outerR * 1.06f : innerR;
                Vector3 op = center + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * r;
                Color oc = (k & 1) == 0 ? hot : EldritchEmber * 1.3f;
                oc.a = outerCol.a;
                _mesh.Sprite(MaxSparks + orbOffset + k, op, Mathf.Lerp(0.004f, 0.011f, bloom) * (1f + pulse * 0.3f), oc);
            }
        }

        void DrawCastRay(int rayStrand, int reticleStrand, in HandsPointer.TipState tip, bool hit, Vector3 target, Vector3 hitNormal,
            Color gold, Color hot, float pulse)
        {
            if (!tip.Tracked || !hit)
            {
                _mesh.HideStrand(rayStrand);
                _mesh.HideStrand(reticleStrand);
                return;
            }

            Vector3 start = tip.AimOrigin;
            float dist = Vector3.Distance(start, target);
            Vector3 mid = Vector3.Lerp(start, target, 0.45f) + tip.AimDirection * (dist * 0.14f);
            float baseW = tip.Pinching ? 0.0042f : 0.0024f;

            for (int i = 0; i < RaySteps; i++)
            {
                float u = i / (float)(RaySteps - 1);
                float inv = 1f - u;
                Vector3 p = inv * inv * start + 2f * inv * u * mid + u * u * target;
                // Subtle shimmering energy wave along the casting beam.
                float wave = Mathf.Sin(u * 14f - _clock * 16f) * 0.003f * Mathf.Sin(u * Mathf.PI);
                p += Vector3.up * wave;
                Color rc = Color.Lerp(gold, hot, u * 0.8f + (tip.Pinching ? 0.25f : 0f));
                rc.a = Mathf.Sin(u * Mathf.PI * 0.85f + 0.15f) * (tip.Pinching ? 0.98f : 0.72f);
                _mesh.Point(rayStrand, i, p, rc, baseW * Mathf.Lerp(0.6f, 1.15f, u));
            }

            // Spinning mini-mandala reticle on the surface where the beam lands.
            Vector3 n = hitNormal.sqrMagnitude > 0.01f ? hitNormal.normalized : -tip.AimDirection;
            Vector3 rAxis = Mathf.Abs(Vector3.Dot(n, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
            Vector3 tx = Vector3.Cross(rAxis, n).normalized;
            Vector3 ty = Vector3.Cross(n, tx).normalized;
            float retR = tip.Pinching ? 0.014f : 0.019f * (1f + pulse * 0.15f);
            for (int i = 0; i <= ReticleSteps; i++)
            {
                float a = (i / (float)ReticleSteps) * Mathf.PI * 2f + _clock * 3.8f;
                float star = (i & 1) == 0 ? 1.18f : 0.82f;
                Vector3 rp = target + n * 0.003f + (tx * Mathf.Cos(a) + ty * Mathf.Sin(a)) * (retR * star);
                _mesh.Point(reticleStrand, i, rp, hot, 0.0022f);
            }
        }

        void DrawTwoHandTether(in HandsPointer.TipState left, in HandsPointer.TipState right, bool active,
            Color gold, Color hot, float pulse)
        {
            if (!active || !left.Tracked || !right.Tracked)
            {
                _mesh.HideStrand(TetherArcA);
                _mesh.HideStrand(TetherArcB);
                _mesh.HideStrand(TetherRing);
                return;
            }

            Vector3 a = left.Position;
            Vector3 b = right.Position;
            Vector3 span = b - a;
            float len = span.magnitude;
            if (len < 0.02f) return;
            Vector3 dir = span / len;
            Vector3 perpA = Vector3.Cross(dir, Vector3.up);
            if (perpA.sqrMagnitude < 0.01f) perpA = Vector3.Cross(dir, Vector3.forward);
            perpA.Normalize();
            Vector3 perpB = Vector3.Cross(dir, perpA).normalized;

            for (int i = 0; i < TetherSteps; i++)
            {
                float u = i / (float)(TetherSteps - 1);
                float env = Mathf.Sin(u * Mathf.PI);
                float phase = u * 10f - _clock * 11f;
                float amp = (0.032f + pulse * 0.022f) * env;
                Vector3 baseP = Vector3.Lerp(a, b, u);
                Vector3 p1 = baseP + (perpA * Mathf.Cos(phase) + perpB * Mathf.Sin(phase)) * amp;
                Vector3 p2 = baseP - (perpA * Mathf.Cos(phase) + perpB * Mathf.Sin(phase)) * amp;
                Color c1 = Color.Lerp(gold, hot, env);
                c1.a = 0.92f;
                _mesh.Point(TetherArcA, i, p1, c1, 0.0042f);
                _mesh.Point(TetherArcB, i, p2, EldritchEmber * 1.4f, 0.0032f);
            }

            // Central spinning rune ring around the midpoint of the two-hand tether.
            Vector3 mid = (a + b) * 0.5f;
            float ringR = 0.055f + pulse * 0.025f;
            for (int i = 0; i <= ReticleSteps; i++)
            {
                float ang = (i / (float)ReticleSteps) * Mathf.PI * 2f + _clock * 4.2f;
                Vector3 rp = mid + (perpA * Mathf.Cos(ang) + perpB * Mathf.Sin(ang)) * ringR;
                _mesh.Point(TetherRing, i, rp, hot, 0.0035f);
            }
        }

        void SpawnSpark(Vector3 pos, Vector3 vel, float size, float hueShift)
        {
            ref Spark s = ref _sparks[_nextSpark];
            _nextSpark = (_nextSpark + 1) % MaxSparks;
            s.Pos = pos;
            s.Vel = vel;
            s.Life = 1f;
            s.Size = size;
            s.HueShift = hueShift;
        }

        void TickSparks(float dt, Color gold, Color accent)
        {
            for (int i = 0; i < MaxSparks; i++)
            {
                ref Spark s = ref _sparks[i];
                if (s.Life <= 0.01f)
                {
                    _mesh.HideSprite(i);
                    continue;
                }

                s.Life = Mathf.Max(0f, s.Life - dt * 1.85f);
                s.Vel *= Mathf.Exp(-dt * 2.4f);
                s.Vel.y += dt * 0.18f; // gentle mystical ember float
                s.Pos += s.Vel * dt;

                Color c = Color.Lerp(EldritchEmber, Color.Lerp(gold, accent * 1.5f, s.HueShift), s.Life);
                c *= 0.8f + s.Life * 0.9f;
                c.a = s.Life * 0.95f;
                _mesh.Sprite(i, s.Pos, s.Size * (0.4f + 0.85f * s.Life), c);
            }
        }
    }
}
