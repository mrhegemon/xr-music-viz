using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;

namespace XrMusicViz.Look
{
    /// <summary>
    /// Background looks. Solid clears to the palette; Gradient adds a sky dome; Synthwave adds a striped
    /// sun and a floor grid; Stars adds a slow star field; Passthrough clears to transparent so the room
    /// shows through. The scenery follows the camera's position but never its rotation, so it behaves like
    /// distant scenery instead of turning with the head.
    /// </summary>
    public sealed class BackgroundController
    {
        public enum BackgroundMode { Solid, Gradient, Synthwave, Passthrough, Stars }

        const float FloorDrop = 1.55f;
        const int StarCount = 700;

        Camera _camera;
        Transform _sky;        // follows the camera
        Transform _ground;     // follows the camera across the floor only
        GameObject _dome;
        GameObject _synthwave;
        GameObject _stars;
        Material _skyMaterial;
        Material _sunMaterial;
        Material _gridMaterial;
        Material _starMaterial;
        Mesh _quad;
        Mesh _starMesh;
        Color _opaqueBackground = new Color(0.02f, 0.02f, 0.04f, 1f);
        Palette _palette;
        float _yaw;
        float _floorY;
        bool _floorKnown;
        float _spin;
        float _ripple = 10f;
        float _previousPulse;

        public BackgroundMode Mode { get; private set; } = BackgroundMode.Solid;

        /// <param name="targetCamera">The camera whose clear colour and surroundings this controls.</param>
        public void Attach(Camera targetCamera)
        {
            _camera = targetCamera;
        }

        public void SetPalette(Palette palette)
        {
            if (palette == null) return;
            _palette = palette;
            _opaqueBackground = palette.Background;
            _opaqueBackground.a = 1f;
            ApplyCameraClear();
            PaintMaterials();
        }

        public void SetMode(BackgroundMode mode)
        {
            if (_camera == null && mode != BackgroundMode.Passthrough) mode = BackgroundMode.Solid;
            Mode = mode;
            bool dome = mode == BackgroundMode.Gradient || mode == BackgroundMode.Synthwave || mode == BackgroundMode.Stars;
            if (dome) EnsureDome();
            if (mode == BackgroundMode.Synthwave) EnsureSynthwave();
            if (mode == BackgroundMode.Stars) EnsureStars();
            if (_dome != null) _dome.SetActive(dome);
            if (_synthwave != null) _synthwave.SetActive(mode == BackgroundMode.Synthwave);
            if (_stars != null) _stars.SetActive(mode == BackgroundMode.Stars);
            PaintMaterials();
            ApplyCameraClear();
            FollowCamera();
        }

        /// <summary>Turns the scenery to face the given direction (used on start and recentre).</summary>
        public void Face(Vector3 forward)
        {
            Vector3 flat = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) return;
            _yaw = Quaternion.LookRotation(flat.normalized, Vector3.up).eulerAngles.y;
            _floorKnown = false;
            FollowCamera();
        }

        /// <summary>Overrides the guessed floor height (flat screens, where the camera moves freely).</summary>
        public void SetFloor(float y)
        {
            _floorY = y;
            _floorKnown = true;
        }

        /// <summary>Call each frame: keeps the scenery around the viewer and lets it breathe with the music.</summary>
        public void Tick(float loudness, float pulse, float dt)
        {
            FollowCamera();
            if (Mode == BackgroundMode.Synthwave && _gridMaterial != null)
            {
                if (pulse > _previousPulse + 0.25f) _ripple = 0f;
                _previousPulse = pulse;
                _ripple += dt * 9f;
                _gridMaterial.SetFloat("_Ripple", _ripple);
                _gridMaterial.SetFloat("_Pulse", Mathf.Clamp01(1f - _ripple / 14f));
                _sunMaterial.SetFloat("_Glow", 0.45f + 0.8f * loudness);
            }

            if (Mode == BackgroundMode.Stars && _stars != null)
            {
                // Slow enough not to read as motion of the room.
                _spin += dt * (0.2f + 0.35f * loudness);
                _stars.transform.localRotation = Quaternion.Euler(0f, _spin, 0f);
                Color tint = Color.Lerp(Color.white, _palette != null ? _palette.Sample(0.6f) : Color.white, 0.35f);
                tint.a = 0.55f + 0.45f * loudness;
                _starMaterial.color = tint;
            }
        }

        void FollowCamera()
        {
            if (_camera == null) return;
            Vector3 eye = _camera.transform.position;
            Quaternion facing = Quaternion.Euler(0f, _yaw, 0f);
            if (_sky != null) _sky.SetPositionAndRotation(eye, facing);
            if (_ground != null)
            {
                if (!_floorKnown)
                {
                    // A floor-origin headset reports eye height above 1 m; otherwise guess a standing eye.
                    _floorY = eye.y > 0.9f ? 0f : eye.y - FloorDrop;
                    _floorKnown = true;
                }

                _ground.SetPositionAndRotation(new Vector3(eye.x, _floorY, eye.z), facing);
            }
        }

        void ApplyCameraClear()
        {
            if (_camera == null) return;
            if (Mode == BackgroundMode.Passthrough
                && _camera.GetComponent<ARCameraBackground>() != null)
            {
                _camera.allowMSAA = false;
                _camera.allowHDR = false;
                _camera.clearFlags = CameraClearFlags.Depth;
                return;
            }

            _camera.clearFlags = CameraClearFlags.SolidColor;
            Color clear = _opaqueBackground;
            if (Mode == BackgroundMode.Passthrough) clear.a = 0f;
            _camera.backgroundColor = clear;
        }

        void PaintMaterials()
        {
            if (_palette == null) return;
            Color back = _palette.Background;
            if (_skyMaterial != null)
            {
                bool synth = Mode == BackgroundMode.Synthwave;
                bool stars = Mode == BackgroundMode.Stars;
                Color horizon = Color.Lerp(back, _palette.Sample(synth ? 0.1f : 0.45f), synth ? 0.55f : stars ? 0.12f : 0.3f);
                Color top = Color.Lerp(back, _palette.Sample(0.4f), synth ? 0.12f : stars ? 0.05f : 0.1f);
                _skyMaterial.SetColor("_Bottom", back);
                _skyMaterial.SetColor("_Horizon", Opaque(horizon));
                _skyMaterial.SetColor("_Top", Opaque(top));
            }

            if (_sunMaterial != null)
            {
                // The brighter of the two warm-end colours goes on top, whatever the palette order.
                Color a = Opaque(_palette.Sample(0f));
                Color b = Opaque(_palette.Sample(0.35f));
                bool aBrighter = a.grayscale >= b.grayscale;
                _sunMaterial.SetColor("_Low", aBrighter ? b : a);
                _sunMaterial.SetColor("_High", aBrighter ? a : b);
            }

            if (_gridMaterial != null) _gridMaterial.SetColor("_Color", Opaque(_palette.Sample(0.25f)));
        }

        static Color Opaque(Color c)
        {
            c.a = 1f;
            return c;
        }

        void EnsureDome()
        {
            if (_dome != null) return;
            _skyMaterial = NewMaterial("XrMusicViz/Sky", "Sky");
            _sky = new GameObject("Sky Anchor").transform;

            _dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _dome.name = "Background Dome";
            Object.Destroy(_dome.GetComponent<Collider>());
            _dome.transform.SetParent(_sky, false);
            _dome.transform.localScale = Vector3.one * 160f;
            Quiet(_dome.GetComponent<Renderer>(), _skyMaterial);
        }

        void EnsureSynthwave()
        {
            if (_synthwave != null) return;
            _sunMaterial = NewMaterial("XrMusicViz/Sun", "Sun");
            _gridMaterial = NewMaterial("XrMusicViz/Floor", "Grid");
            _gridMaterial.SetFloat("_Grid", 1f);
            _gridMaterial.SetFloat("_Spacing", 1.6f);
            _gridMaterial.SetFloat("_Radius", 34f);
            _ground = _ground != null ? _ground : new GameObject("Ground Anchor").transform;

            _synthwave = new GameObject("Synthwave Backdrop");
            _synthwave.transform.SetParent(_ground, false);
            Quad("Synthwave Sun", _synthwave.transform, _sunMaterial, new Vector3(0f, 6.5f, 52f), Quaternion.identity, 24f);
            Quad("Synthwave Floor", _synthwave.transform, _gridMaterial, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), 70f);
            _floorKnown = false;
        }

        void EnsureStars()
        {
            if (_stars != null) return;
            _starMaterial = NewMaterial("XrMusicViz/GlowParticle", "Stars");
            // The farthest thing in the room: after the sky, before the sun and every scene.
            _starMaterial.renderQueue = (int)RenderQueue.Background + 5;
            _stars = new GameObject("Star Field");
            if (_sky == null) _sky = new GameObject("Sky Anchor").transform;
            _stars.transform.SetParent(_sky, false);
            _starMesh = BuildStars();
            _stars.AddComponent<MeshFilter>().sharedMesh = _starMesh;
            Quiet(_stars.AddComponent<MeshRenderer>(), _starMaterial);
        }

        static Mesh BuildStars()
        {
            var vertices = new Vector3[StarCount * 4];
            var uvs = new Vector2[StarCount * 4];
            var colors = new Color[StarCount * 4];
            var triangles = new int[StarCount * 6];
            var random = new System.Random(7);
            for (int i = 0; i < StarCount; i++)
            {
                // Even over the sphere, a little denser above the horizon.
                float y = Mathf.Lerp(-0.35f, 1f, (float)random.NextDouble());
                float a = (float)random.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                var dir = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                if (right.sqrMagnitude < 0.5f) right = Vector3.right;
                Vector3 up = Vector3.Cross(dir, right);
                float bright = Mathf.Pow((float)random.NextDouble(), 3f);
                float size = 0.12f + 0.45f * bright;
                var color = new Color(1f, 1f, 1f, 0.25f + 0.75f * bright);
                int v = i * 4;
                Vector3 centre = dir * 55f;
                vertices[v] = centre + (-right - up) * size;
                vertices[v + 1] = centre + (-right + up) * size;
                vertices[v + 2] = centre + (right + up) * size;
                vertices[v + 3] = centre + (right - up) * size;
                uvs[v] = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(0f, 1f);
                uvs[v + 2] = new Vector2(1f, 1f);
                uvs[v + 3] = new Vector2(1f, 0f);
                for (int k = 0; k < 4; k++) colors[v + k] = color;
                int t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }

            var mesh = new Mesh { name = "Stars", vertices = vertices, uv = uvs, colors = colors, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        void Quad(string name, Transform parent, Material material, Vector3 position, Quaternion rotation, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = UnitQuad();
            Quiet(go.AddComponent<MeshRenderer>(), material);
        }

        Mesh UnitQuad()
        {
            if (_quad != null) return _quad;
            _quad = new Mesh
            {
                name = "Unit Quad",
                vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            _quad.RecalculateBounds();
            return _quad;
        }

        static Material NewMaterial(string shaderName, string name)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) shader = Shader.Find("Unlit/Color");
            return new Material(shader) { name = name };
        }

        static void Quiet(Renderer r, Material material)
        {
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
