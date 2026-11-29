using System;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Surf along one island's coast (or a group of rocks out at sea):
    /// - spray emitters at rocks and exposed points on the waterline, each firing a burst of white spray
    ///   and mist (through <see cref="SurfSpray"/>) when a wave crest arrives, i.e. when the sea surface
    ///   there (<see cref="OceanSystem.HeightAt"/>) rises through a fraction of its recent swell;
    /// - a soft white foam ring on the water around the island's waterline that rides the waves: it
    ///   follows the wet line up the beach as the water rises, brightens on the surge and spreads out
    ///   thin as the water draws back.
    /// The coastline and emitters are sampled at build time (<see cref="SampleCoast"/>); everything only
    /// updates while the camera is within range. Purely visual.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShoreSurf : MonoBehaviour
    {
        [Serializable]
        public struct Emitter
        {
            [Tooltip("World position on the waterline at the rock face.")]
            public Vector3 position;
            [Tooltip("Horizontal direction from the rock out to sea.")]
            public Vector3 outward;
            [Tooltip("Rough size of the rock face (m): 1 = a boulder, 8+ = a sea stack.")]
            public float size;
        }

        [Tooltip("The island whose coast gets the foam ring (empty for rocks out at sea).")]
        public IslandGenerator island;
        public Emitter[] emitters = new Emitter[0];
        [Tooltip("Nothing updates while the camera is further than this from the coast (plus its radius).")]
        public float activeRange = 180f;

        [Header("Spray")]
        [Tooltip("Fraction of the recent swell the water must rise through to throw spray.")]
        [Range(0.1f, 0.95f)] public float crestThreshold = 0.55f;
        [Tooltip("Shortest time between two bursts at one rock (s).")]
        public float minInterval = 1.4f;
        [Tooltip("Chance that a crest throws spray (variety).")]
        [Range(0f, 1f)] public float burstChance = 0.85f;

        [Header("Foam ring")]
        public bool foamRing = true;
        [Tooltip("Transparent material that multiplies by vertex colour (URP Particles/Unlit, alpha blended). A foam texture is generated at runtime.")]
        public Material ringMaterial;
        [Range(24, 400)] public int ringSegments = 160;
        [Tooltip("Width of the foam band (m).")]
        public float ringWidth = 2.6f;
        public Color ringColor = new Color(1f, 1f, 1f, 0.8f);
        [Tooltip("Height above the wave surface (keeps the foam out of the water).")]
        public float ringLift = 0.07f;
        [Tooltip("How far the wet line may climb the beach / draw back (m).")]
        public float maxRunUp = 3.5f;

        // Coast samples (world XZ at rest sea level), filled by SampleCoast at build time.
        [SerializeField, HideInInspector] private Vector2[] coast = new Vector2[0];
        [SerializeField, HideInInspector] private Vector2[] coastOut = new Vector2[0];
        [SerializeField, HideInInspector] private float[] coastSlope = new float[0];
        [SerializeField, HideInInspector] private Vector3 boundsCentre;
        [SerializeField, HideInInspector] private float boundsRadius;

        private float[] _prevH, _env, _cool;
        private float[] _ringPrev;
        private float _ringEnv = 0.2f;
        private Mesh _ringMesh;
        private GameObject _ringGo;
        private Material _ringMat;
        private Vector3[] _rv;
        private Color[] _rc;
        private Vector2[] _ruv;
        private float[] _ringU;
        private int _frame;

        private const int RingRows = 4;

        // ------------------------------------------------------------ build time

        /// <summary>
        /// Samples the island's waterline (rest sea level 0) all the way round: position, outward
        /// direction and beach slope per segment; and refreshes the update bounds. Call after the island
        /// and the emitters are set (the builder does).
        /// </summary>
        public void SampleCoast()
        {
            if (island == null)
            {
                coast = new Vector2[0];
                coastOut = new Vector2[0];
                coastSlope = new float[0];
                RecomputeBounds();
                return;
            }
            int n = Mathf.Clamp(ringSegments, 24, 400);
            coast = new Vector2[n];
            coastOut = new Vector2[n];
            coastSlope = new float[n];
            var tr = island.transform;
            float R = island.LandRadius;
            Vector2 lc = island.LandCentreLocal; // rays go out from the land's centre (the origin on a classic island)
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                // Walk in from the open sea to the first ground above the water (so small dips inland
                // never count as the coast), then refine.
                float r = R * 1.6f;
                float step = 0.5f;
                while (r > 0.5f && island.HeightAt(lc.x + cx * r, lc.y + cz * r) < 0f) r -= step;
                float lo = r, hi = r + step; // lo above water, hi below
                for (int k = 0; k < 10; k++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (island.HeightAt(lc.x + cx * mid, lc.y + cz * mid) >= 0f) lo = mid; else hi = mid;
                }
                float rc = (lo + hi) * 0.5f;
                Vector3 w = tr.TransformPoint(new Vector3(lc.x + cx * rc, 0f, lc.y + cz * rc));
                coast[i] = new Vector2(w.x, w.z);
                // Beach slope across the waterline (m of rise per m inland).
                float rise = island.HeightAt(lc.x + cx * (rc - 1.5f), lc.y + cz * (rc - 1.5f)) - island.HeightAt(lc.x + cx * (rc + 1.5f), lc.y + cz * (rc + 1.5f));
                coastSlope[i] = Mathf.Clamp(rise / 3f, 0.05f, 3f);
            }
            // Outward = perpendicular to the coast tangent (handles the wobbly coastline), facing out.
            Vector3 centre = island.LandCentreWorld;
            for (int i = 0; i < n; i++)
            {
                Vector2 t = coast[(i + 1) % n] - coast[(i - 1 + n) % n];
                Vector2 o = new Vector2(t.y, -t.x);
                Vector2 radial = coast[i] - new Vector2(centre.x, centre.z);
                if (Vector2.Dot(o, radial) < 0f) o = -o;
                coastOut[i] = o.sqrMagnitude > 1e-6f ? o.normalized : radial.normalized;
            }
            RecomputeBounds();
        }

        /// <summary>Centre and radius covering the coast samples and the emitters.</summary>
        public void RecomputeBounds()
        {
            var b = new Bounds();
            bool any = false;
            void Add(Vector3 p) { if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); }
            if (coast != null) foreach (var c in coast) Add(new Vector3(c.x, 0f, c.y));
            if (emitters != null) foreach (var e in emitters) Add(e.position);
            if (!any) b = new Bounds(transform.position, Vector3.zero);
            boundsCentre = b.center;
            boundsRadius = Mathf.Max(b.extents.x, b.extents.z) * 1.05f + 2f;
        }

        // ------------------------------------------------------------ runtime

        private void Awake()
        {
            if (island != null && (coast == null || coast.Length < 3)) SampleCoast();
            int ne = emitters != null ? emitters.Length : 0;
            _prevH = new float[ne];
            _env = new float[ne];
            _cool = new float[ne];
            for (int i = 0; i < ne; i++) { _env[i] = 0.15f; _cool[i] = UnityEngine.Random.Range(0f, minInterval); }
            if (foamRing && ringMaterial != null && coast != null && coast.Length >= 3) BuildRing();
        }

        private void OnDestroy()
        {
            if (_ringGo != null) Destroy(_ringGo);
            if (_ringMesh != null) Destroy(_ringMesh);
            if (_ringMat != null) Destroy(_ringMat);
        }

        private void Update()
        {
            var ocean = OceanSystem.Instance;
            var cam = Camera.main;
            if (ocean == null || cam == null) return;
            Vector3 cp = cam.transform.position;
            float dxz = new Vector2(cp.x - boundsCentre.x, cp.z - boundsCentre.z).magnitude - boundsRadius;
            bool inRange = dxz < activeRange;
            if (_ringGo != null && _ringGo.activeSelf != inRange) _ringGo.SetActive(inRange);
            if (!inRange) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _frame++;
            UpdateEmitters(ocean, cp, dt);
            // The ring is cheap, but far away nobody sees it move every frame.
            if (_ringMesh != null && (dxz < 60f || (_frame & 1) == 0)) UpdateRing(ocean, dxz < 60f ? dt : dt * 2f);
        }

        private void UpdateEmitters(OceanSystem ocean, Vector3 cam, float dt)
        {
            if (emitters == null || _prevH == null || _prevH.Length != emitters.Length) return;
            var spray = SurfSpray.Instance;
            float decay = Mathf.Exp(-dt / 7f);
            float sea = ocean.seaLevel;
            float reachBase = spray != null ? spray.maxDistance : 200f;
            for (int i = 0; i < emitters.Length; i++)
            {
                var e = emitters[i];
                float reach = reachBase * Mathf.Lerp(1f, 2.2f, Mathf.InverseLerp(1f, 10f, e.size));
                Vector3 d = e.position - cam;
                if (d.x * d.x + d.z * d.z > reach * reach) { _prevH[i] = 0f; continue; }

                float h = ocean.HeightAt(e.position) - sea;
                _env[i] = Mathf.Max(_env[i] * decay, Mathf.Abs(h), 0.04f);
                _cool[i] -= dt;
                float thr = _env[i] * crestThreshold;
                if (_prevH[i] < thr && h >= thr && _cool[i] <= 0f)
                {
                    _cool[i] = minInterval * UnityEngine.Random.Range(0.85f, 1.5f);
                    if (spray != null && UnityEngine.Random.value <= burstChance)
                    {
                        float riseRate = (h - _prevH[i]) / dt;
                        float power = Mathf.Clamp01(0.3f + _env[i] * 0.8f + riseRate * 0.25f) * UnityEngine.Random.Range(0.75f, 1.1f);
                        var p = new Vector3(e.position.x, sea + h, e.position.z);
                        spray.Burst(p, e.outward, e.size, power);
                    }
                }
                _prevH[i] = h;
            }
        }

        // ------------------------------------------------------------ foam ring

        private void BuildRing()
        {
            int n = coast.Length;
            int cols = n + 1; // the seam column is duplicated so the texture wraps cleanly
            int vc = cols * RingRows;
            _rv = new Vector3[vc];
            _rc = new Color[vc];
            _ruv = new Vector2[vc];
            _ringU = new float[cols];
            _ringPrev = new float[n];
            var normals = new Vector3[vc];
            for (int i = 0; i < vc; i++) normals[i] = Vector3.up;

            float u = 0f;
            for (int c = 0; c < cols; c++)
            {
                if (c > 0) u += Vector2.Distance(coast[(c - 1) % n], coast[c % n]) / 5f;
                _ringU[c] = u;
            }
            // Round the wrap to whole texture tiles so the seam matches.
            float total = Mathf.Max(1f, Mathf.Round(u));
            for (int c = 0; c < cols; c++) _ringU[c] *= total / Mathf.Max(u, 1e-3f);

            var tris = new int[n * (RingRows - 1) * 6];
            int t = 0;
            for (int c = 0; c < n; c++)
                for (int r = 0; r < RingRows - 1; r++)
                {
                    int a = c * RingRows + r, b = a + 1, d = a + RingRows, e = d + 1;
                    // Both windings are fine (the material is double sided), keep them consistent anyway.
                    tris[t++] = a; tris[t++] = d; tris[t++] = b;
                    tris[t++] = b; tris[t++] = d; tris[t++] = e;
                }

            _ringMesh = new Mesh { name = "Shore Foam Ring" };
            _ringMesh.MarkDynamic();
            _ringMesh.vertices = _rv;
            _ringMesh.normals = normals;
            _ringMesh.colors = _rc;
            _ringMesh.uv = _ruv;
            _ringMesh.triangles = tris;

            _ringMat = new Material(ringMaterial) { name = "Shore Foam Ring" };
            var tex = BoatWake.FoamTexture(64);
            if (_ringMat.HasProperty("_BaseMap")) _ringMat.SetTexture("_BaseMap", tex);
            _ringMat.mainTexture = tex;

            _ringGo = new GameObject("Shore Foam Ring (FX)");
            _ringGo.transform.SetParent(transform, false);
            _ringGo.transform.position = Vector3.zero;
            _ringGo.transform.rotation = Quaternion.identity;
            _ringGo.transform.localScale = Vector3.one;
            _ringGo.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
            var mr = _ringGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _ringMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void UpdateRing(OceanSystem ocean, float dt)
        {
            int n = coast.Length;
            float now = Time.time;
            float sea = ocean.seaLevel;
            Color tint = SurfSpray.LightTint();
            Color baseCol = new Color(ringColor.r * tint.r, ringColor.g * tint.g, ringColor.b * tint.b, 0f);
            float frameMax = 0.04f;
            float scroll = now * 0.03f;

            for (int c = 0; c < n; c++)
            {
                int i = c;
                Vector2 p2 = coast[i];
                Vector2 o2 = coastOut[i];
                Vector3 p = new Vector3(p2.x, sea, p2.y);
                float h = ocean.HeightAt(p) - sea;
                frameMax = Mathf.Max(frameMax, Mathf.Abs(h));
                float rate = (h - _ringPrev[i]) / Mathf.Max(dt, 1e-4f);
                _ringPrev[i] = h;

                float hn = Mathf.Clamp(h / Mathf.Max(_ringEnv, 0.05f), -1f, 1f);
                float surge = 0.5f + 0.5f * hn;                 // 1 at the top of the swell
                float rising = Mathf.Clamp01(0.5f + rate * 1.5f); // 1 while the water climbs the beach

                // The wet line moves up the beach as the water rises (h / slope), down as it falls.
                float shift = Mathf.Clamp(h / Mathf.Max(coastSlope[i], 0.05f), -maxRunUp * 0.6f, maxRunUp);
                Vector2 cl = p2 - o2 * shift;
                // Foam bunches up into a bright band on the surge and spreads out thin as it draws back.
                float along = Mathf.PerlinNoise(i * 0.21f + 3.7f, now * 0.25f);
                float core = ringColor.a * Mathf.Lerp(0.35f, 1f, surge * 0.6f + rising * 0.4f) * Mathf.Lerp(0.6f, 1.1f, along);
                float spread = ringWidth * Mathf.Lerp(1.7f, 1f, surge) * Mathf.Lerp(0.85f, 1.15f, along);

                float y = sea + h + ringLift;
                float coreA = Mathf.Clamp01(core);
                float laceA = Mathf.Clamp01(core * Mathf.Lerp(0.6f, 0.35f, surge));
                float vOff = -shift * 0.15f;
                int vi = c * RingRows;
                SetRingVert(vi, cl + o2 * (-ringWidth * 0.3f), y, baseCol, 0f, _ringU[c] + scroll, vOff);
                SetRingVert(vi + 1, cl + o2 * (ringWidth * 0.08f), y, baseCol, coreA, _ringU[c] + scroll, 0.18f + vOff);
                SetRingVert(vi + 2, cl + o2 * (spread * 0.55f), y, baseCol, laceA, _ringU[c] + scroll, 0.39f + vOff);
                SetRingVert(vi + 3, cl + o2 * spread, y, baseCol, 0f, _ringU[c] + scroll, 0.6f + vOff);
            }
            // The seam column repeats the first one (with the wrapped texture coordinate).
            for (int r = 0; r < RingRows; r++)
            {
                int src = r, dst = n * RingRows + r;
                _rv[dst] = _rv[src];
                _rc[dst] = _rc[src];
                _ruv[dst] = new Vector2(_ringU[n] + scroll, _ruv[src].y);
            }
            _ringEnv = Mathf.Max(_ringEnv * Mathf.Exp(-dt / 8f), frameMax);

            _ringMesh.vertices = _rv;
            _ringMesh.colors = _rc;
            _ringMesh.uv = _ruv;
            _ringMesh.RecalculateBounds();
        }

        private void SetRingVert(int vi, Vector2 q, float y, Color baseCol, float a, float u, float v)
        {
            _rv[vi] = new Vector3(q.x, y, q.y);
            baseCol.a = a;
            _rc[vi] = baseCol;
            _ruv[vi] = new Vector2(u, v);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 1f, 1f, 0.8f);
            if (emitters != null)
                foreach (var e in emitters)
                {
                    Gizmos.DrawWireSphere(e.position, Mathf.Clamp(e.size * 0.3f, 0.3f, 3f));
                    Gizmos.DrawLine(e.position, e.position + e.outward.normalized * Mathf.Max(1.5f, e.size * 0.5f));
                }
            Gizmos.color = new Color(0.6f, 0.95f, 1f, 0.6f);
            if (coast != null)
                for (int i = 0; i < coast.Length; i++)
                {
                    var a = coast[i]; var b = coast[(i + 1) % coast.Length];
                    Gizmos.DrawLine(new Vector3(a.x, 0.1f, a.y), new Vector3(b.x, 0.1f, b.y));
                }
        }
    }
}
