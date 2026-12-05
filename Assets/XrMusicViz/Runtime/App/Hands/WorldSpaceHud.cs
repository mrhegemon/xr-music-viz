using System;
using UnityEngine;
using XrMusicViz.Core;

namespace XrMusicViz.App.Hands
{
    /// <summary>
    /// World-space status + poke buttons readable in AR/VR. Does not rely on OnGUI.
    /// Button meshes are children of unscaled anchors so TextMesh labels stay legible.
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
            public string Id;
            public Transform Root;
            public TextMesh Label;
            public Renderer Face;
            public float Radius;
            public Action Action;
            public float CoolDown;
            public bool Hovered;
        }

        Transform _root;
        TextMesh _statusMesh;
        TextMesh _hintMesh;
        Material _panelMat;
        Material _buttonMat;
        Material _buttonHoverMat;
        Button[] _buttons = Array.Empty<Button>();
        Font _font;
        float _followBlend = 8f;
        bool _visible = true;

        public Transform Root => _root;
        public bool Visible => _visible;

        public void Attach(Transform parent, Material barMaterial)
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            Shader shader = barMaterial != null ? barMaterial.shader : Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            _panelMat = new Material(shader) { color = new Color(0.04f, 0.06f, 0.1f, 0.88f) };
            _buttonMat = new Material(shader) { color = new Color(0.12f, 0.48f, 0.68f, 0.95f) };
            _buttonHoverMat = new Material(shader) { color = new Color(0.95f, 0.7f, 0.18f, 0.98f) };

            _root = new GameObject("WorldSpaceHud").transform;
            _root.SetParent(parent, false);

            Transform panel = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            panel.name = "HudPanel";
            panel.SetParent(_root, false);
            panel.localPosition = new Vector3(0f, 0.02f, 0.01f);
            panel.localScale = new Vector3(0.98f, 0.64f, 0.015f);
            UnityEngine.Object.Destroy(panel.GetComponent<Collider>());
            panel.GetComponent<MeshRenderer>().sharedMaterial = _panelMat;

            _statusMesh = CreateText("Status", _root, new Vector3(0f, 0.2f, -0.02f), 0.016f, TextAnchor.MiddleCenter);
            _hintMesh = CreateText("Hint", _root, new Vector3(0f, 0.06f, -0.02f), 0.012f, TextAnchor.MiddleCenter);
            _hintMesh.text = "Poke a button  ·  Pinch the chandelier to move  ·  Two hands to scale";
            _hintMesh.color = new Color(0.85f, 0.9f, 1f, 0.95f);

            _buttons = new[]
            {
                MakeButton("Source", "Source", Action.CycleSource, new Vector3(-0.33f, -0.02f, -0.025f)),
                MakeButton("Visual", "Visual", Action.CycleVisual, new Vector3(-0.11f, -0.02f, -0.025f)),
                MakeButton("Palette", "Palette", Action.CyclePalette, new Vector3(0.11f, -0.02f, -0.025f)),
                MakeButton("Background", "Background", Action.CycleBackground, new Vector3(0.33f, -0.02f, -0.025f)),
                MakeButton("Feel", "Feel", Action.CycleFeel, new Vector3(-0.33f, -0.16f, -0.025f)),
                MakeButton("Recenter", "Recenter", Action.Recenter, new Vector3(0f, -0.16f, -0.025f)),
                MakeButton("Pin", "Pin", Action.TogglePin, new Vector3(0.33f, -0.16f, -0.025f))
            };
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_root != null) _root.gameObject.SetActive(visible);
        }

        public void SetStatus(string mode, string source, string visual, string palette, string background, bool pinned, bool handsActive, string music, string feel)
        {
            if (_statusMesh == null) return;
            string hands = handsActive ? "Hands" : "Controllers";
            _statusMesh.text = HudCopy.WorldBlock(mode, hands, source, visual, palette, background, pinned, music);
            if (_hintMesh != null && !string.IsNullOrEmpty(music))
            {
                _hintMesh.text = music;
            }

            for (int i = 0; i < _buttons.Length; i++)
            {
                if (_buttons[i].Label == null) continue;
                if (_buttons[i].Action == Action.TogglePin)
                {
                    _buttons[i].Label.text = pinned ? "Unpin" : "Pin";
                }
                else if (_buttons[i].Action == Action.CycleFeel)
                {
                    _buttons[i].Label.text = string.IsNullOrEmpty(feel) ? "Feel" : feel;
                }
            }
        }

        public void FollowHead(Camera head, Transform stage, float dt)
        {
            if (_root == null || head == null || !_visible) return;

            Vector3 forward = Vector3.ProjectOnPlane(head.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = head.transform.forward;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

            Vector3 targetPos = head.transform.position
                + forward * 1.05f
                + Vector3.up * (-0.22f)
                + right * -0.42f;

            if (stage != null)
            {
                targetPos = Vector3.Lerp(targetPos, stage.position + Vector3.down * 0.62f + right * -0.2f, 0.25f);
            }

            Vector3 toHead = head.transform.position - targetPos;
            Quaternion targetRot = toHead.sqrMagnitude > 1e-4f
                ? Quaternion.LookRotation(-toHead.normalized, Vector3.up)
                : Quaternion.LookRotation(forward, Vector3.up);

            float t = 1f - Mathf.Exp(-_followBlend * Mathf.Max(dt, 1e-4f));
            _root.position = Vector3.Lerp(_root.position, targetPos, t);
            _root.rotation = Quaternion.Slerp(_root.rotation, targetRot, t);
        }

        public Action TickPoke(in HandsPointer.TipState left, in HandsPointer.TipState right, float dt)
        {
            Action fired = Action.None;
            for (int i = 0; i < _buttons.Length; i++)
            {
                Button b = _buttons[i];
                if (b.Root == null) continue;
                if (b.CoolDown > 0f) b.CoolDown -= dt;

                bool hover = IsHovering(b, left) || IsHovering(b, right);
                bool poke = IsPoking(b, left) || IsPoking(b, right);
                b.Hovered = hover;
                if (b.Face != null)
                {
                    b.Face.sharedMaterial = hover ? _buttonHoverMat : _buttonMat;
                }

                if (poke && b.CoolDown <= 0f)
                {
                    b.CoolDown = 0.45f;
                    fired = b.Action;
                }

                _buttons[i] = b;
                if (fired != Action.None) break;
            }

            return fired;
        }

        static bool IsHovering(in Button b, in HandsPointer.TipState tip)
        {
            if (!tip.Tracked) return false;
            return Vector3.Distance(tip.Position, b.Root.position) <= b.Radius * 1.35f;
        }

        static bool IsPoking(in Button b, in HandsPointer.TipState tip)
        {
            if (!tip.Tracked) return false;
            float d = Vector3.Distance(tip.Position, b.Root.position);
            if (d <= b.Radius) return true;
            return tip.Pinching && d <= b.Radius * 1.5f;
        }

        Button MakeButton(string name, string label, Action action, Vector3 localPos)
        {
            // Unscaled anchor keeps TextMesh aspect ratio correct.
            var anchor = new GameObject("Btn_" + name).transform;
            anchor.SetParent(_root, false);
            anchor.localPosition = localPos;
            anchor.localRotation = Quaternion.identity;
            anchor.localScale = Vector3.one;

            var faceGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            faceGo.name = "Face";
            Transform faceT = faceGo.transform;
            faceT.SetParent(anchor, false);
            faceT.localPosition = Vector3.zero;
            faceT.localScale = new Vector3(0.18f, 0.07f, 0.02f);
            UnityEngine.Object.Destroy(faceGo.GetComponent<Collider>());
            var face = faceGo.GetComponent<MeshRenderer>();
            face.sharedMaterial = _buttonMat;

            TextMesh text = CreateText(name + "Label", anchor, new Vector3(0f, 0f, -0.018f), 0.01f, TextAnchor.MiddleCenter);
            text.text = label;
            text.color = Color.white;

            return new Button
            {
                Id = name,
                Root = anchor,
                Label = text,
                Face = face,
                Radius = 0.09f,
                Action = action,
                CoolDown = 0f,
                Hovered = false
            };
        }

        TextMesh CreateText(string name, Transform parent, Vector3 localPos, float charSize, TextAnchor anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            var mesh = go.AddComponent<TextMesh>();
            mesh.font = _font;
            mesh.anchor = anchor;
            mesh.alignment = TextAlignment.Center;
            mesh.characterSize = charSize;
            mesh.fontSize = 64;
            mesh.color = Color.white;
            mesh.text = name;
            if (_font != null)
            {
                var renderer = go.GetComponent<MeshRenderer>();
                if (renderer != null && _font.material != null)
                {
                    renderer.sharedMaterial = _font.material;
                }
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

            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;
            bool any = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                Bounds bounds = renderers[i].bounds;
                Vector3 center = bounds.center;
                Vector3 extents = bounds.extents;
                for (int xi = -1; xi <= 1; xi += 2)
                {
                    for (int yi = -1; yi <= 1; yi += 2)
                    {
                        for (int zi = -1; zi <= 1; zi += 2)
                        {
                            Vector3 world = center + Vector3.Scale(extents, new Vector3(xi, yi, zi));
                            Vector3 screen = cam.WorldToScreenPoint(world);
                            if (screen.z <= 0.01f) continue;
                            any = true;
                            if (screen.x < minX) minX = screen.x;
                            if (screen.y < minY) minY = screen.y;
                            if (screen.x > maxX) maxX = screen.x;
                            if (screen.y > maxY) maxY = screen.y;
                        }
                    }
                }
            }

            if (!any || maxX - minX < 8f || maxY - minY < 8f) return false;
            minX -= padding;
            minY -= padding;
            maxX += padding;
            maxY += padding;
            guiRect = new Rect(minX, Screen.height - maxY, maxX - minX, maxY - minY);
            return true;
        }

    }
}
