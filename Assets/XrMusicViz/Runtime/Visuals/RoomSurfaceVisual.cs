using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Spectrum bars that stand on the room itself. Detected floors, tables and walls carry a row of
    /// bars along the longer side, growing out of the surface. Until a plane is found, a floor and two
    /// walls in front of the viewer stand in, so the scene still reads on a desktop or before the scan.
    /// The stage is ignored: the bars stay locked to the room.
    /// </summary>
    public sealed class RoomSurfaceVisual : VisualBase
    {
        const float RebuildMetres = 0.08f;

        readonly List<SurfaceShow> _shows = new List<SurfaceShow>();
        Material _material;
        bool _usingFallback;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.RoomSurfaces);

        public override VisualFraming Framing => new VisualFraming(3.2f, 0.4f, -8f, StagePlacement.Ground, 2.4f, 1.6f, 2.2f);

        protected override void OnBuild()
        {
            _material = BarsKit.Owned("XrMusicViz/Bars", Context.BarMaterial);
        }

        protected override void OnTeardown()
        {
            for (int i = 0; i < _shows.Count; i++) _shows[i].Release();
            _shows.Clear();
            if (_material != null)
            {
                CreatureDraw.DestroyOwned(_material);
                _material = null;
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (Root == null) return;
            Root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            ARPlaneManager manager = Object.FindFirstObjectByType<ARPlaneManager>();
            int live = 0;
            if (manager != null)
            {
                foreach (ARPlane plane in manager.trackables)
                {
                    if (plane == null || plane.trackingState == TrackingState.None) continue;
                    if (!RoomSurfaceLayout.Usable(plane.size.x, plane.size.y)) continue;
                    SurfaceShow show = Find(plane.trackableId);
                    if (show == null)
                    {
                        if (_shows.Count >= RoomSurfaceLayout.MaxPlanes) continue;
                        show = new SurfaceShow(plane.trackableId);
                        _shows.Add(show);
                    }

                    show.Follow(plane, Root, _material);
                    live++;
                    if (live >= RoomSurfaceLayout.MaxPlanes) break;
                }
            }

            if (live == 0) ShowFallback();
            else if (_usingFallback) ClearFallback();

            DropMissing(manager);
            Paint(features, palette);
        }

        void ShowFallback()
        {
            if (_usingFallback && _shows.Count == 3) return;
            ClearAll();
            _usingFallback = true;
            AddFallback(new Vector3(0f, 0f, 1.6f), Quaternion.identity, new Vector2(3.2f, 2.4f));
            AddFallback(new Vector3(0f, 1.2f, 3.1f), Quaternion.Euler(-90f, 0f, 0f), new Vector2(3.2f, 2.2f));
            AddFallback(new Vector3(-1.7f, 1.2f, 1.6f), Quaternion.Euler(-90f, 90f, 0f), new Vector2(2.4f, 2.2f));
        }

        void AddFallback(Vector3 position, Quaternion rotation, Vector2 size)
        {
            var show = new SurfaceShow(TrackableId.invalidId);
            show.Place(position, rotation, size, Root, _material);
            _shows.Add(show);
        }

        void ClearFallback()
        {
            for (int i = _shows.Count - 1; i >= 0; i--)
            {
                if (_shows[i].Fallback) 
                {
                    _shows[i].Release();
                    _shows.RemoveAt(i);
                }
            }

            _usingFallback = false;
        }

        void ClearAll()
        {
            for (int i = 0; i < _shows.Count; i++) _shows[i].Release();
            _shows.Clear();
            _usingFallback = false;
        }

        void DropMissing(ARPlaneManager manager)
        {
            if (_usingFallback) return;
            for (int i = _shows.Count - 1; i >= 0; i--)
            {
                if (_shows[i].Fallback) continue;
                if (manager != null && StillTracked(manager, _shows[i].Id)) continue;
                _shows[i].Release();
                _shows.RemoveAt(i);
            }
        }

        static bool StillTracked(ARPlaneManager manager, TrackableId id)
        {
            foreach (ARPlane plane in manager.trackables)
            {
                if (plane != null && plane.trackableId == id && plane.trackingState != TrackingState.None) return true;
            }

            return false;
        }

        SurfaceShow Find(TrackableId id)
        {
            for (int i = 0; i < _shows.Count; i++)
            {
                if (!_shows[i].Fallback && _shows[i].Id == id) return _shows[i];
            }

            return null;
        }

        void Paint(AudioFeatures features, Palette palette)
        {
            int bands = features.Bands.Length;
            for (int s = 0; s < _shows.Count; s++)
            {
                SurfaceShow show = _shows[s];
                if (show.Mesh == null) continue;
                for (int i = 0; i < show.Bars; i++)
                {
                    float t = show.Bars <= 1 ? 0f : i / (float)(show.Bars - 1);
                    int band = bands <= 1 ? 0 : Mathf.Clamp(Mathf.RoundToInt(t * (bands - 1)), 0, bands - 1);
                    float level = features.Bands[band];
                    float height = RoomSurfaceLayout.BarHeight(level, features.Bass, features.Beat);
                    show.Mesh.Set(i, height, 0f, 0.55f + level * 0.7f);
                    show.Mesh.Paint(i, BarsKit.Lit(palette, t));
                }

                show.Mesh.Upload();
                show.Mesh.UploadColors();
            }
        }

        sealed class SurfaceShow
        {
            public readonly TrackableId Id;
            public readonly bool Fallback;
            public BarsMesh Mesh;
            public int Bars;
            Transform _root;
            Vector2 _size;

            public SurfaceShow(TrackableId id)
            {
                Id = id;
                Fallback = id == TrackableId.invalidId;
            }

            public void Follow(ARPlane plane, Transform parent, Material material)
            {
                Quaternion rotation = plane.transform.rotation;
                Camera cam = Camera.main;
                Vector3 center = plane.transform.TransformPoint(plane.center);
                if (cam != null && Vector3.Dot(plane.transform.up, cam.transform.position - center) < 0f)
                {
                    rotation *= Quaternion.Euler(180f, 0f, 0f);
                }

                Place(center, rotation, plane.size, parent, material);
            }

            public void Place(Vector3 position, Quaternion rotation, Vector2 size, Transform parent, Material material)
            {
                if (_root == null)
                {
                    var go = new GameObject(Fallback ? "Room stand-in" : "Room surface");
                    _root = go.transform;
                    _root.SetParent(parent, false);
                }

                _root.SetPositionAndRotation(position, rotation);
                bool resize = Mesh == null || Mathf.Abs(size.x - _size.x) > RebuildMetres || Mathf.Abs(size.y - _size.y) > RebuildMetres;
                if (!resize) return;
                Rebuild(size, material);
            }

            void Rebuild(Vector2 size, Material material)
            {
                if (Mesh != null) Mesh.Release();
                if (_root != null)
                {
                    for (int i = _root.childCount - 1; i >= 0; i--) Object.Destroy(_root.GetChild(i).gameObject);
                }

                _size = size;
                bool alongX = size.x >= size.y;
                float width = alongX ? size.x : size.y;
                Bars = RoomSurfaceLayout.BarCount(width);
                Mesh = new BarsMesh();
                Vector3 side = alongX ? Vector3.right : Vector3.forward;
                for (int i = 0; i < Bars; i++)
                {
                    float along = RoomSurfaceLayout.BarCenter(i, Bars, width);
                    Vector3 root = side * along;
                    Mesh.Bar(root, Vector3.up, side, 0.035f, 0.018f, 0.45f, 0.4f);
                }

                Mesh.Commit("Room bars", _root, material, new Bounds(Vector3.up * 0.3f, new Vector3(width, 1.2f, width)));
            }

            public void Release()
            {
                if (Mesh != null) Mesh.Release();
                Mesh = null;
                if (_root != null) Object.Destroy(_root.gameObject);
                _root = null;
            }
        }
    }
}
