using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Cheap distance culling for heavy detail: renderers far from the camera stop drawing (and stop casting
    /// shadows a little sooner). Each renderer gets a cull distance from its size, so a pebble vanishes at
    /// 60 m while a cliff stays to the horizon. One manager updates a slice of renderers per frame, so it
    /// costs almost nothing. The builder adds this to the systems object; it scans the scene on Start.
    /// </summary>
    public sealed class DistanceCull : MonoBehaviour
    {
        [Tooltip("Cull distance = clamp(size * this, minDistance, maxDistance) metres.")]
        public float distancePerMetre = 38f;
        public float minDistance = 55f;
        public float maxDistance = 900f;
        [Tooltip("Shadows stop casting at this fraction of the cull distance (shadow maps are expensive).")]
        [Range(0.1f, 1f)] public float shadowFraction = 0.35f;
        [Tooltip("Renderers updated per frame.")]
        public int perFrame = 400;

        private struct Item
        {
            public Renderer R;
            public Vector3 Centre;
            public float CullSq, ShadowSq;
            public UnityEngine.Rendering.ShadowCastingMode Shadow;
            public bool Moves;
        }

        private readonly List<Item> _items = new List<Item>();
        private int _cursor;

        private void Start()
        {
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r == null || !r.enabled) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                // The player, the ocean and the sky never cull.
                if (r.GetComponentInParent<PlayerController>() != null || r.GetComponentInParent<OceanSystem>() != null) continue;
                var b = r.bounds;
                float size = b.size.magnitude;
                float cull;
                // A CullOverride on the renderer (or, if it says so, on a parent) sets the distance outright.
                var ov = r.GetComponentInParent<CullOverride>();
                if (ov != null && (ov.transform == r.transform || ov.includeChildren))
                {
                    if (ov.distance <= 0f) continue; // never culled
                    cull = ov.distance;
                }
                else
                {
                    if (size > 120f) continue; // whole-island meshes, the sea: always visible
                    cull = Mathf.Clamp(size * distancePerMetre, minDistance, maxDistance);
                }
                _items.Add(new Item
                {
                    R = r,
                    Centre = b.center,
                    CullSq = cull * cull,
                    ShadowSq = cull * shadowFraction * cull * shadowFraction,
                    Shadow = r.shadowCastingMode,
                    Moves = !r.gameObject.isStatic,
                });
            }
        }

        private void Update()
        {
            var cam = Camera.main;
            if (cam == null || _items.Count == 0) return;
            Vector3 c = cam.transform.position;
            int n = Mathf.Min(perFrame, _items.Count);
            for (int k = 0; k < n; k++)
            {
                if (_cursor >= _items.Count) _cursor = 0;
                var it = _items[_cursor];
                if (it.R == null) { _items.RemoveAt(_cursor); continue; }
                Vector3 centre = it.Moves ? it.R.transform.position : it.Centre;
                float d = (centre - c).sqrMagnitude;
                bool show = d < it.CullSq;
                if (it.R.forceRenderingOff == show) it.R.forceRenderingOff = !show;
                if (it.Shadow != UnityEngine.Rendering.ShadowCastingMode.Off)
                {
                    var want = d < it.ShadowSq ? it.Shadow : UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (it.R.shadowCastingMode != want) it.R.shadowCastingMode = want;
                }
                _cursor++;
            }
        }
    }
}
