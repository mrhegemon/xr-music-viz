using UnityEngine;
using UnityEngine.Rendering;

namespace XrMusicViz.Look
{
    /// <summary>
    /// A floor of faint rings under the viewer, so a virtual backdrop still has a ground to stand on.
    /// Hidden during passthrough / AR. It is anchored in the room and only moves again once the viewer has
    /// walked a few metres away; it never turns with the head.
    /// </summary>
    public sealed class VrRoomCue
    {
        const float FloorDrop = 1.55f;
        const float ReanchorDistance = 2.5f;

        GameObject _root;
        Material _material;
        bool _visible;
        bool _anchored;
        float _ripple = 10f;
        float _previousPulse;

        public void Attach(Transform parent)
        {
            _root = new GameObject("VR Room Cue");
            _root.transform.SetParent(parent, false);

            Shader shader = Shader.Find("XrMusicViz/Floor");
            _material = new Material(shader != null ? shader : Shader.Find("Unlit/Color")) { name = "Floor Rings" };

            var go = new GameObject("Floor Rings");
            go.transform.SetParent(_root.transform, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = Vector3.one * 11f;
            var mesh = new Mesh
            {
                name = "Floor Quad",
                vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            SetVisible(false);
        }

        public void SetTint(Color color)
        {
            if (_material == null) return;
            color.a = 0.7f;
            _material.SetColor("_Color", color);
        }

        /// <summary>Call each frame with the head; the floor stays put until the viewer walks away.</summary>
        public void FollowHead(Transform head)
        {
            if (_root == null || head == null) return;
            Vector3 p = head.position;
            // Until the headset reports a pose the camera sits at the origin; anchoring then would
            // leave the floor 1.55 m too low.
            if (p == Vector3.zero) return;
            if (_anchored)
            {
                Vector3 off = _root.transform.position - p;
                off.y = 0f;
                if (off.magnitude < ReanchorDistance) return;
            }

            float floor = p.y > 0.9f ? 0f : p.y - FloorDrop;
            _root.transform.position = new Vector3(p.x, floor, p.z);
            _anchored = true;
        }

        public void Recentre() => _anchored = false;

        /// <summary>Flat screens: puts the floor at a chosen spot instead of under a head.</summary>
        public void Place(Vector3 position)
        {
            if (_root == null) return;
            _root.transform.position = position;
            _anchored = true;
        }

        /// <summary>A ring runs outward on each strong bass hit.</summary>
        public void Tick(float bassHit, float dt)
        {
            if (!_visible || _material == null) return;
            if (bassHit > _previousPulse + 0.25f) _ripple = 0f;
            _previousPulse = bassHit;
            _ripple += dt * 4f;
            _material.SetFloat("_Ripple", _ripple);
            _material.SetFloat("_Pulse", Mathf.Clamp01(1f - _ripple / 5f) * 0.5f);
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_root != null) _root.SetActive(visible);
        }

        public bool Visible => _visible;
    }
}
