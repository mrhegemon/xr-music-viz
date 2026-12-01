using UnityEngine;
using UnityEngine.Rendering;

namespace XrMusicViz.Look
{
    /// <summary>
    /// Minimal VR room cue: a dark floor disc and faint horizon ring so overhead chandeliers read as
    /// hanging in a space. Hidden during passthrough / AR.
    /// </summary>
    public sealed class VrRoomCue
    {
        GameObject _root;
        Material _mat;
        bool _visible;

        public void Attach(Transform parent, Material barMaterial)
        {
            _root = new GameObject("VR Room Cue");
            _root.transform.SetParent(parent, false);

            Shader shader = Shader.Find("Unlit/Color");
            _mat = shader != null ? new Material(shader) { color = new Color(0.04f, 0.04f, 0.06f, 1f) } : barMaterial;

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(floor.GetComponent<Collider>());
            floor.name = "Floor Disc";
            floor.transform.SetParent(_root.transform, false);
            floor.transform.localPosition = new Vector3(0f, -1.55f, 0f);
            floor.transform.localScale = new Vector3(4.5f, 0.02f, 4.5f);
            Renderer fr = floor.GetComponent<Renderer>();
            fr.sharedMaterial = _mat;
            fr.shadowCastingMode = ShadowCastingMode.Off;
            fr.receiveShadows = false;

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(ring.GetComponent<Collider>());
            ring.name = "Horizon Ring";
            ring.transform.SetParent(_root.transform, false);
            ring.transform.localPosition = new Vector3(0f, -1.4f, 0f);
            ring.transform.localScale = new Vector3(4.8f, 0.01f, 4.8f);
            Renderer rr = ring.GetComponent<Renderer>();
            Material rim = new Material(_mat) { color = new Color(0.08f, 0.1f, 0.16f, 1f) };
            rr.sharedMaterial = rim;
            rr.shadowCastingMode = ShadowCastingMode.Off;
            rr.receiveShadows = false;

            // Thin pillars as cheap "space" markers at the corners of a room footprint.
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(pillar.GetComponent<Collider>());
                pillar.transform.SetParent(_root.transform, false);
                pillar.transform.localPosition = new Vector3(Mathf.Cos(a) * 2.1f, -0.4f, Mathf.Sin(a) * 2.1f);
                pillar.transform.localScale = new Vector3(0.08f, 2.2f, 0.08f);
                Renderer pr = pillar.GetComponent<Renderer>();
                pr.sharedMaterial = rim;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }

            SetVisible(false);
        }

        public void FollowHead(Transform head)
        {
            if (_root == null || head == null) return;
            Vector3 p = head.position;
            _root.transform.position = new Vector3(p.x, p.y, p.z);
            Vector3 flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (flat.sqrMagnitude > 1e-4f)
            {
                _root.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            }
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_root != null) _root.SetActive(visible);
        }

        public bool Visible => _visible;
    }
}
