using System;
using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Visuals;

namespace XrMusicViz.App.Hands
{
    /// <summary>
    /// World-anchored control panel for headsets. It is placed once in front of the user,
    /// a little below eye line and tilted back like a lectern, and stays put in the room;
    /// Recenter brings it back. Buttons are flat rounded plates that light on approach and
    /// press in when a fingertip crosses the surface. Fingertip dots show hand tracking.
    /// Built from generated meshes only: no primitives, so no colliders and no physics module.
    /// </summary>
    public sealed class WorldSpaceHud
    {
        public enum Action
        {
            None,
            CycleSource,
            CycleVisual,
            CyclePalette,
            CycleBackground,
            Recenter,
            TogglePin,
            CycleFeel
        }

        struct Button
        {
            public Transform Root;
            public Transform Plate;
            public TextMesh Label;
            public Renderer Face;
            public Vector2 Half;
            public Action Action;
            public float CoolDown;
            public float Glow;
            public bool Armed;
        }

        // Panel geometry in metres, panel-local: +x right, +y up, -z toward the user.
        const float PanelW = 0.34f;
        const float PanelH = 0.215f;
        const float BtnW = 0.074f;
        const float BtnH = 0.032f;
        const float HoverDepth = 0.07f;   // fingertip this close in front of a plate lights it
        const float PressDepth = 0.004f;  // crossing to this depth behind the surface presses it
        const float Distance = 0.48f;
        const float Drop = 0.26f;
        const float Tilt = 22f;

        static readonly Color PanelColor = new Color(0.035f, 0.05f, 0.06f, 0.82f);
        static readonly Color RimColor = new Color(0.55f, 0.85f, 0.82f, 0.35f);
        static readonly Color BtnColor = new Color(0.12f, 0.2f, 0.22f, 0.95f);
        static readonly Color BtnHover = new Color(0.25f, 0.5f, 0.5f, 1f);
        static readonly Color BtnPress = new Color(0.6f, 0.95f, 0.88f, 1f);
        static readonly Color LabelDim = new Color(0.55f, 0.66f, 0.68f, 1f);
        static readonly Color ValueText = new Color(0.92f, 0.97f, 0.96f, 1f);

        Transform _root;
        TextMesh[] _values = Array.Empty<TextMesh>();
        TextMesh _music;
        TextMesh _handsLine;
        Material _panelMat;
        Material _rimMat;
        Material _tipMat;
        Button[] _buttons = Array.Empty<Button>();
        Transform _leftTip;
        Transform _rightTip;
        Font _font;
        Mesh _btnMesh;
        Mesh _tipMesh;
        bool _visible = true;
        bool _placed;

        public Transform Root => _root;
        public bool Visible => _visible;

        public void Attach(Transform parent, Material barMaterial)
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = barMaterial != null ? barMaterial.shader : Shader.Find("Unlit/Color");
            _panelMat = new Material(shader) { name = "Hud Panel" };
            _rimMat = new Material(shader) { name = "Hud Rim" };
            _tipMat = GlowHalos.SoftMaterial(barMaterial);

            _root = new GameObject("WorldSpaceHud").transform;
            _root.SetParent(parent, false);

            MakePlate("Panel", _root, PanelW + 0.004f, PanelH + 0.004f, 0.018f, RimColor, 0.0006f, _rimMat);
            MakePlate("Panel Fill", _root, PanelW, PanelH, 0.016f, PanelColor, 0f, _panelMat);

            float top = PanelH * 0.5f;
            float left = -PanelW * 0.5f + 0.018f;
            TextMesh title = CreateText("Title", _root, new Vector3(left, top - 0.016f, -0.002f), 0.011f, TextAnchor.MiddleLeft);
            title.text = "XR MUSIC VIZ";
            title.color = new Color(0.6f, 0.9f, 0.86f, 1f);
            _handsLine = CreateText("Hands", _root, new Vector3(PanelW * 0.5f - 0.018f, top - 0.016f, -0.002f), 0.009f, TextAnchor.MiddleRight);
            _handsLine.color = LabelDim;

            string[] labels = { "Source", "Visual", "Palette", "Backdrop" };
            _values = new TextMesh[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                float y = top - 0.04f - i * 0.016f;
                TextMesh l = CreateText(labels[i] + " Label", _root, new Vector3(left, y, -0.002f), 0.011f, TextAnchor.MiddleLeft);
                l.text = labels[i];
                l.color = LabelDim;
                _values[i] = CreateText(labels[i] + " Value", _root, new Vector3(left + 0.062f, y, -0.002f), 0.011f, TextAnchor.MiddleLeft);
                _values[i].color = ValueText;
            }

            _music = CreateText("Music", _root, new Vector3(left, top - 0.108f, -0.002f), 0.009f, TextAnchor.MiddleLeft);
            _music.color = LabelDim;

            _btnMesh = RoundedRect(BtnW, BtnH, 0.008f, Color.white);
            float rowA = -PanelH * 0.5f + 0.062f;
            float rowB = -PanelH * 0.5f + 0.022f;
            float step = BtnW + 0.006f;
            _buttons = new[]
            {
                MakeButton("Source", Action.CycleSource, new Vector3(-1.5f * step, rowA, 0f)),
                MakeButton("Visual", Action.CycleVisual, new Vector3(-0.5f * step, rowA, 0f)),
                MakeButton("Palette", Action.CyclePalette, new Vector3(0.5f * step, rowA, 0f)),
                MakeButton("Backdrop", Action.CycleBackground, new Vector3(1.5f * step, rowA, 0f)),
                MakeButton("Feel", Action.CycleFeel, new Vector3(-1f * step, rowB, 0f)),
                MakeButton("Recenter", Action.Recenter, new Vector3(0f, rowB, 0f)),
                MakeButton("Pin", Action.TogglePin, new Vector3(1f * step, rowB, 0f))
            };

            _tipMesh = RoundedRect(1f, 1f, 0.5f, Color.white);
            _leftTip = MakeTip("Left Tip", parent);
            _rightTip = MakeTip("Right Tip", parent);
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_root != null) _root.gameObject.SetActive(visible);
            if (!visible)
            {
                if (_leftTip != null) _leftTip.gameObject.SetActive(false);
                if (_rightTip != null) _rightTip.gameObject.SetActive(false);
            }
        }

        /// <summary>Bring the panel back in front of the user on the next head update.</summary>
        public void RequestPlace() => _placed = false;

        public void SetStatus(string mode, string source, string visual, string palette, string background, bool pinned, bool handsActive, string music, string feel)
        {
            if (_values.Length < 4) return;
            _values[0].text = HudCopy.Fit(source, 30);
            _values[1].text = HudCopy.Fit(visual, 30);
            _values[2].text = HudCopy.Fit(palette, 30);
            _values[3].text = HudCopy.Fit(background, 18) + (pinned ? "  ·  pinned" : "");
            _music.text = HudCopy.Fit(music, 46);
            _handsLine.text = handsActive ? "hands" : "controllers";

            for (int i = 0; i < _buttons.Length; i++)
            {
                if (_buttons[i].Label == null) continue;
                if (_buttons[i].Action == Action.TogglePin) _buttons[i].Label.text = pinned ? "Unpin" : "Pin";
                else if (_buttons[i].Action == Action.CycleFeel) _buttons[i].Label.text = string.IsNullOrEmpty(feel) ? "Feel" : HudCopy.Fit(feel, 9);
            }
        }

        /// <summary>
        /// Places the panel once in front of the head (and again after RequestPlace).
        /// It does not follow: it stays anchored in the room. Name kept for callers.
        /// </summary>
        public void FollowHead(Camera head, Transform stage, float dt)
        {
            if (_root == null || head == null || !_visible || _placed) return;
            Vector3 eye = head.transform.position;
            if (eye.sqrMagnitude < 1e-6f && head.transform.rotation == Quaternion.identity) return; // no pose yet

            Vector3 forward = Vector3.ProjectOnPlane(head.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();
            _root.position = eye + forward * Distance + Vector3.down * Drop;
            _root.rotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(Tilt, 0f, 0f);
            _placed = true;
        }

        public Action TickPoke(in HandsPointer.TipState left, in HandsPointer.TipState right, float dt)
        {
            ShowTip(_leftTip, left);
            ShowTip(_rightTip, right);

            Action fired = Action.None;
            for (int i = 0; i < _buttons.Length; i++)
            {
                Button b = _buttons[i];
                if (b.Root == null) continue;
                if (b.CoolDown > 0f) b.CoolDown -= dt;

                float depth = Mathf.Min(Depth(b, left), Depth(b, right)); // <0 in front, >0 pushed in
                bool hover = depth > -HoverDepth && depth < 0.03f;
                bool pressed = depth >= PressDepth && depth < 0.03f;

                if (pressed && b.Armed && b.CoolDown <= 0f && fired == Action.None)
                {
                    fired = b.Action;
                    b.CoolDown = 0.4f;
                    b.Glow = 1f;
                }

                // Re-arm only after the fingertip backs out, so one push is one click.
                if (!pressed) b.Armed = true;
                else b.Armed = false;

                b.Glow = Mathf.Max(0f, b.Glow - dt * 3f);
                Color c = hover ? BtnHover : BtnColor;
                if (pressed) c = Color.Lerp(BtnHover, BtnPress, 0.6f);
                c = Color.Lerp(c, BtnPress, b.Glow);
                SetMeshColor(b.Face, c);
                float push = pressed ? 0.003f : hover ? 0f : -0.002f;
                b.Plate.localPosition = new Vector3(0f, 0f, push);
                _buttons[i] = b;
            }

            return fired;
        }

        /// <summary>Signed depth of a fingertip relative to a plate, or -inf when off the plate.</summary>
        float Depth(in Button b, in HandsPointer.TipState tip)
        {
            if (!tip.Tracked) return float.NegativeInfinity;
            Vector3 p = b.Root.InverseTransformPoint(tip.Position);
            const float slack = 0.006f;
            if (Mathf.Abs(p.x) > b.Half.x + slack || Mathf.Abs(p.y) > b.Half.y + slack) return float.NegativeInfinity;
            return p.z;
        }

        void ShowTip(Transform t, in HandsPointer.TipState tip)
        {
            if (t == null) return;
            bool on = _visible && tip.Tracked;
            if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
            if (!on) return;
            t.position = tip.Position;
            Camera cam = Camera.main;
            if (cam != null) t.rotation = Quaternion.LookRotation(t.position - cam.transform.position, Vector3.up);
            float s = tip.Pinching ? 0.018f : 0.012f;
            t.localScale = new Vector3(s, s, s);
        }

        Transform MakeTip(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = _tipMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _tipMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SetMeshColor(r, new Color(0.7f, 1f, 0.95f, 0.9f));
            go.SetActive(false);
            return go.transform;
        }

        Button MakeButton(string label, Action action, Vector3 localPos)
        {
            var anchor = new GameObject("Btn_" + label).transform;
            anchor.SetParent(_root, false);
            anchor.localPosition = localPos;

            var plate = new GameObject("Plate").transform;
            plate.SetParent(anchor, false);
            plate.gameObject.AddComponent<MeshFilter>().sharedMesh = _btnMesh;
            var face = plate.gameObject.AddComponent<MeshRenderer>();
            face.sharedMaterial = _panelMat;
            face.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SetMeshColor(face, BtnColor);

            TextMesh text = CreateText(label + " Label", plate, new Vector3(0f, 0f, -0.002f), 0.011f, TextAnchor.MiddleCenter);
            text.text = label;
            text.color = ValueText;

            return new Button
            {
                Root = anchor,
                Plate = plate,
                Label = text,
                Face = face,
                Half = new Vector2(BtnW * 0.5f, BtnH * 0.5f),
                Action = action,
                Armed = true
            };
        }

        void MakePlate(string name, Transform parent, float w, float h, float r, Color color, float z, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.006f + z);
            go.AddComponent<MeshFilter>().sharedMesh = RoundedRect(w, h, r, color);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static MaterialPropertyBlock _block; // lazy: Unity forbids creating it during MonoBehaviour construction

        static void SetMeshColor(Renderer r, Color c)
        {
            if (r == null) return;
            _block ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(_block);
            _block.SetColor("_Color", c);
            r.SetPropertyBlock(_block);
        }

        /// <summary>Rounded rectangle in the XY plane facing -Z, with UVs for the soft-dot shader.</summary>
        static Mesh RoundedRect(float w, float h, float radius, Color color)
        {
            const int seg = 6;
            radius = Mathf.Min(radius, Mathf.Min(w, h) * 0.5f);
            var verts = new System.Collections.Generic.List<Vector3> { Vector3.zero };
            Vector2[] centers =
            {
                new Vector2(w * 0.5f - radius, h * 0.5f - radius),
                new Vector2(-w * 0.5f + radius, h * 0.5f - radius),
                new Vector2(-w * 0.5f + radius, -h * 0.5f + radius),
                new Vector2(w * 0.5f - radius, -h * 0.5f + radius)
            };
            for (int c = 0; c < 4; c++)
            {
                for (int s = 0; s <= seg; s++)
                {
                    float a = (c * 90f + s * 90f / seg) * Mathf.Deg2Rad;
                    verts.Add(new Vector3(centers[c].x + Mathf.Cos(a) * radius, centers[c].y + Mathf.Sin(a) * radius, 0f));
                }
            }

            int n = verts.Count - 1;
            var tris = new int[n * 3];
            for (int i = 0; i < n; i++)
            {
                tris[i * 3] = 0;
                tris[i * 3 + 1] = 1 + (i + 1) % n;
                tris[i * 3 + 2] = 1 + i;
            }

            var uvs = new Vector2[verts.Count];
            var cols = new Color[verts.Count];
            for (int i = 0; i < verts.Count; i++)
            {
                uvs[i] = new Vector2(verts[i].x / w + 0.5f, verts[i].y / h + 0.5f);
                cols[i] = color;
            }

            var mesh = new Mesh { name = "Rounded Rect" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.colors = cols;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        TextMesh CreateText(string name, Transform parent, Vector3 localPos, float height, TextAnchor anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var mesh = go.AddComponent<TextMesh>();
            mesh.font = _font;
            mesh.anchor = anchor;
            mesh.alignment = anchor == TextAnchor.MiddleRight ? TextAlignment.Right : anchor == TextAnchor.MiddleCenter ? TextAlignment.Center : TextAlignment.Left;
            // High font size, tiny character size: crisp glyphs at arm's length. height is line height in metres.
            mesh.fontSize = 96;
            mesh.characterSize = height / 11.5f;
            mesh.color = Color.white;
            mesh.text = name;
            if (_font != null && _font.material != null)
            {
                go.GetComponent<MeshRenderer>().sharedMaterial = _font.material;
            }

            return mesh;
        }

        /// <summary>Screen rect of the world HUD in top-left GUI space, for screenshot crops.</summary>
        public bool TryScreenRect(Camera cam, float padding, out Rect guiRect)
        {
            guiRect = default;
            if (cam == null || _root == null || !_visible) return false;

            Renderer[] renderers = _root.GetComponentsInChildren<Renderer>();
            if (renderers == null || renderers.Length == 0) return false;

            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            bool any = false;
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                Bounds bounds = r.bounds;
                for (int xi = -1; xi <= 1; xi += 2)
                for (int yi = -1; yi <= 1; yi += 2)
                for (int zi = -1; zi <= 1; zi += 2)
                {
                    Vector3 world = bounds.center + Vector3.Scale(bounds.extents, new Vector3(xi, yi, zi));
                    Vector3 screen = cam.WorldToScreenPoint(world);
                    if (screen.z <= 0.01f) continue;
                    any = true;
                    minX = Mathf.Min(minX, screen.x);
                    minY = Mathf.Min(minY, screen.y);
                    maxX = Mathf.Max(maxX, screen.x);
                    maxY = Mathf.Max(maxY, screen.y);
                }
            }

            if (!any || maxX - minX < 8f || maxY - minY < 8f) return false;
            guiRect = new Rect(minX - padding, Screen.height - maxY - padding, maxX - minX + 2f * padding, maxY - minY + 2f * padding);
            return true;
        }
    }
}
