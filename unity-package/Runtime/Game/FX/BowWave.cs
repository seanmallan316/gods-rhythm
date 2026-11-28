using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The boat's bow wave and waterline foam.
    /// Two curling white sheets peel off the shoulders of the bow: each is a ribbon that starts at the stem,
    /// runs aft along the hull's waterline and rises out from the hull, curls over at the lip and falls back,
    /// sized by speed, wobbling and streaming aft, with droplets flicking off the lip. A soft strip of foam
    /// also hugs the whole hull at the waterline (a faint ring at rest, a white collar under way).
    /// One dynamic world-space mesh rebuilt each frame on the ocean surface, plus a small droplet system.
    /// Purely visual: it never touches the sailing model.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BowWave : MonoBehaviour
    {
        [Tooltip("Transparent material that multiplies by vertex colour (URP Particles/Unlit, alpha blended, cull off). A foam texture is generated for it at runtime.")]
        public Material foamMaterial;
        [Tooltip("Toon spray material (vertex colour off) for the droplets off the lip.")]
        public Material sprayMaterial;
        public Mesh dropMesh;

        [Header("Hull plan (boat local space; matches the lofted hull)")]
        public float hullLength = 3.3f;
        public float hullBeam = 1.55f;
        [Tooltip("Local Z of the stem at the waterline.")]
        public float stemZ = 1.95f;
        [Tooltip("Local Z of the transom.")]
        public float sternZ = -1.62f;

        [Header("Bow wave")]
        [Tooltip("Length of each sheet along the hull at top speed (metres).")]
        public float sheetLength = 1.7f;
        [Tooltip("Height of the sheet's crest at top speed (metres).")]
        public float sheetHeight = 0.5f;
        [Tooltip("How far the sheet throws out from the hull at its aft end (metres).")]
        public float sheetReach = 0.85f;
        [Tooltip("Speed (m/s) at which the bow wave starts to form.")]
        public float minSpeed = 1.2f;
        [Tooltip("Speed (m/s) at which the bow wave reaches full size.")]
        public float fullSpeed = 13f;
        public Color foamColor = new Color(1f, 1f, 1f, 0.92f);
        [Tooltip("Height above the wave surface (keeps the foam out of the water).")]
        public float surfaceLift = 0.05f;

        [Header("Waterline foam")]
        public float lineWidth = 0.2f;
        public float lineWidthAtSpeed = 0.5f;
        [Tooltip("Foam strip opacity at rest and at full speed.")]
        public float restAlpha = 0.35f;
        public float speedAlpha = 0.85f;

        [Header("Droplets off the lip")]
        public float dropletsPerSecond = 45f;

        private const int N = 12;   // stations along each sheet
        private const int K = 7;    // rows across a sheet (water to lip)
        private const int M = 16;   // waterline stations per side
        private const int SheetVerts = (N + 1) * (K + 1);
        private const int Ring = 2 * M;

        private BoatController _boat;
        private GameObject _meshGo;
        private Mesh _mesh;
        private Material _foamInstance;
        private Vector3[] _v;
        private Color[] _c;
        private Vector2[] _uv;
        private readonly Vector3[] _lip = new Vector3[2 * (N + 1)];
        private readonly Vector3[] _lipVel = new Vector3[2 * (N + 1)];
        private ParticleSystem _drops;
        private float _speed;
        private float _presence;
        private float _slap;
        private float _dropAccum;
        private float _flow;

        // ------------------------------------------------------------ lifecycle

        private void Awake()
        {
            _boat = GetComponent<BoatController>();

            _meshGo = new GameObject("Bow Wave (FX)");
            var mf = _meshGo.AddComponent<MeshFilter>();
            var mr = _meshGo.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (foamMaterial != null)
            {
                _foamInstance = new Material(foamMaterial) { name = "Bow Wave Foam" };
                var tex = BoatWake.FoamTexture(64);
                if (_foamInstance.HasProperty("_BaseMap")) _foamInstance.SetTexture("_BaseMap", tex);
                _foamInstance.mainTexture = tex;
                mr.sharedMaterial = _foamInstance;
            }
            else mr.enabled = false;

            int count = 2 * SheetVerts + Ring * 2;
            _v = new Vector3[count];
            _c = new Color[count];
            _uv = new Vector2[count];
            var normals = new Vector3[count];
            for (int i = 0; i < count; i++) normals[i] = Vector3.up;

            var tris = new System.Collections.Generic.List<int>(2 * N * K * 6 + Ring * 6);
            for (int s = 0; s < 2; s++)
            {
                int b = s * SheetVerts;
                for (int i = 0; i < N; i++)
                    for (int k = 0; k < K; k++)
                    {
                        int a = b + i * (K + 1) + k, bb = a + 1, c = a + (K + 1), d = c + 1;
                        tris.Add(a); tris.Add(c); tris.Add(bb);
                        tris.Add(bb); tris.Add(c); tris.Add(d);
                    }
            }
            int r0 = 2 * SheetVerts;
            for (int i = 0; i < Ring; i++)
            {
                int j = (i + 1) % Ring;
                int a = r0 + i * 2, bb = a + 1, c = r0 + j * 2, d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(bb);
                tris.Add(bb); tris.Add(c); tris.Add(d);
            }

            _mesh = new Mesh { name = "Bow Wave" };
            _mesh.MarkDynamic();
            _mesh.vertices = _v;
            _mesh.normals = normals;
            _mesh.colors = _c;
            _mesh.uv = _uv;
            _mesh.SetTriangles(tris, 0);
            mf.sharedMesh = _mesh;

            _drops = MakeDropSystem();
        }

        private void OnDestroy()
        {
            if (_meshGo != null) Destroy(_meshGo);
            if (_mesh != null) Destroy(_mesh);
            if (_foamInstance != null) Destroy(_foamInstance);
        }

        /// <summary>The bow slapped down after a crest: the sheets surge and throw a burst of droplets.</summary>
        public void Slap(float power)
        {
            _slap = Mathf.Max(_slap, Mathf.Clamp01(power));
            EmitDroplets(Mathf.RoundToInt(10f + 24f * power), 1.4f);
        }

        // ------------------------------------------------------------ hull plan

        /// <summary>Half-width of the hull at the waterline at local Z (the plan of ProceduralMeshes.Hull).</summary>
        private float HalfWidth(float z)
        {
            float half = hullLength * 0.5f;
            float t = Mathf.Clamp01((z + half) / (hullLength + 0.35f)); // 0 = stern, 1 = bow tip
            float w = hullBeam * 0.5f * (t < 0.55f ? Mathf.Lerp(0.8f, 1f, Mathf.SmoothStep(0f, 1f, t / 0.55f))
                                                   : Mathf.Pow(Mathf.Max(0f, Mathf.Cos((t - 0.55f) / 0.45f * Mathf.PI * 0.5f)), 0.8f));
            return Mathf.Max(w, 0.01f);
        }

        private float HalfWidthSlope(float z) => (HalfWidth(z + 0.03f) - HalfWidth(z - 0.03f)) / 0.06f;

        // ------------------------------------------------------------ per frame

        private void LateUpdate()
        {
            if (_boat == null || _boat.Model == null || _mesh == null) return;
            float dt = Time.deltaTime;
            float now = Time.time;
            var model = _boat.Model;
            var ocean = OceanSystem.Instance;

            float speed = Mathf.Abs(model.Speed);
            _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-4f * dt));
            _slap = Mathf.MoveTowards(_slap, 0f, dt * 1.8f);
            bool onWater = !model.Airborne && !_boat.Beached;
            _presence = Mathf.MoveTowards(_presence, onWater ? 1f : 0f, dt * (onWater ? 2f : 6f));
            _flow += dt * (0.25f + _speed * 0.35f);

            float size = Mathf.Clamp01((_speed - minSpeed) / Mathf.Max(0.1f, fullSpeed - minSpeed));
            size = Mathf.Clamp01(Mathf.Sqrt(size) + _slap * 0.45f);
            float sheetAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(size * 5f)) * _presence;

            // Yaw-only frame for directions (the sheets stay upright while the hull pitches and rolls).
            Vector3 fwd = new Vector3(Mathf.Sin(model.Heading), 0f, Mathf.Cos(model.Heading));
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            float waterY = _boat.draft;

            BuildSheets(ocean, fwd, right, waterY, size, sheetAlpha, now);
            BuildWaterline(ocean, waterY, now);

            _mesh.vertices = _v;
            _mesh.colors = _c;
            _mesh.uv = _uv;
            _mesh.RecalculateBounds();

            // Droplets peel off the lip under way.
            if (_drops != null && sheetAlpha > 0.2f && _speed > minSpeed + 2f)
            {
                _dropAccum += dropletsPerSecond * size * dt;
                int n = Mathf.FloorToInt(_dropAccum);
                if (n > 0) { _dropAccum -= n; EmitDroplets(n, 1f); }
            }
            else _dropAccum = 0f;
        }

        private float WaterAt(OceanSystem ocean, Vector3 p) => ocean != null ? ocean.HeightAt(p) : 0f;

        private void BuildSheets(OceanSystem ocean, Vector3 fwd, Vector3 right, float waterY, float size, float alpha, float now)
        {
            float len = sheetLength * Mathf.Lerp(0.45f, 1f, size);
            float speedK = Mathf.Clamp01(_speed / Mathf.Max(1f, fullSpeed));
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                int b = s * SheetVerts;
                for (int i = 0; i <= N; i++)
                {
                    float v = i / (float)N;
                    float z = stemZ - 0.06f - v * len;
                    // Base: on the water against the hull side.
                    Vector3 local = new Vector3(side * (HalfWidth(z) + 0.02f), waterY, z);
                    Vector3 basePos = transform.TransformPoint(local);
                    basePos.y = WaterAt(ocean, basePos) + surfaceLift;

                    // Sheet shape at this station: rises fast from the stem, peaks a third of the way aft, dies away.
                    float prof = Mathf.Sin(Mathf.PI * Mathf.Pow(v, 0.6f));
                    float height = sheetHeight * size * prof * (1f + 0.08f * Mathf.Sin(now * 9f + v * 7f + side));
                    float reach = sheetReach * size * (0.15f + 0.85f * v);
                    float arc = height * 1.5f + reach * 0.6f + 0.02f;
                    float seg = arc / K;
                    Vector3 outward = (right * side + fwd * 0.3f * (1f - v)).normalized;
                    // The curl: starts steep up and out of the water, rolls over at the lip.
                    float wob = Mathf.Sin(now * 7f + v * 6f + side * 1.3f) * 12f + Mathf.Sin(now * 13f + v * 11f) * 5f;
                    float th0 = 68f, th1 = -48f + wob - 20f * _slap;
                    float fade = Mathf.SmoothStep(0f, 1f, v / 0.1f) * (1f - Mathf.SmoothStep(0.6f, 1f, v));

                    Vector3 p = basePos;
                    for (int k = 0; k <= K; k++)
                    {
                        float u = k / (float)K;
                        if (k > 0)
                        {
                            float th = Mathf.Lerp(th0, th1, Mathf.Pow((k - 0.5f) / K, 1.3f)) * Mathf.Deg2Rad;
                            Vector3 dir = outward * Mathf.Cos(th) + Vector3.up * Mathf.Sin(th) - fwd * (0.35f * speedK);
                            p += dir * seg;
                        }
                        // Never let the falling lip sink under the sea.
                        float floorY = WaterAt(ocean, p) + surfaceLift * 0.5f;
                        if (p.y < floorY) p.y = floorY;

                        int idx = b + i * (K + 1) + k;
                        _v[idx] = p;
                        float across = Mathf.Lerp(0.45f, 1f, Mathf.SmoothStep(0f, 1f, u / 0.6f)) * (k == K ? 0.8f : 1f);
                        _c[idx] = new Color(foamColor.r, foamColor.g, foamColor.b, Mathf.Clamp01(foamColor.a * alpha * fade * across));
                        _uv[idx] = new Vector2(u * 0.9f + side * 0.21f, (v * len - _flow) * 0.65f);
                    }

                    int li = s * (N + 1) + i;
                    _lip[li] = p;
                    _lipVel[li] = outward * (0.8f + 1.8f * size) + Vector3.up * (0.6f + 1.6f * size * prof);
                }
            }
        }

        private void BuildWaterline(OceanSystem ocean, float waterY, float now)
        {
            float speedK = Mathf.Clamp01((_speed - 0.3f) / Mathf.Max(1f, fullSpeed * 0.6f));
            float alpha = Mathf.Lerp(restAlpha, speedAlpha, speedK) * Mathf.Lerp(0.15f, 1f, _presence);
            float baseW = Mathf.Lerp(lineWidth, lineWidthAtSpeed, speedK);
            int r0 = 2 * SheetVerts;
            float dist = 0f;
            Vector3 prev = Vector3.zero;
            for (int i = 0; i < Ring; i++)
            {
                // Port side runs stern -> stem, starboard side stem -> stern (a closed loop round the hull).
                bool port = i < M;
                int j = port ? i : (Ring - 1 - i);
                float t = j / (float)(M - 1);
                float z = Mathf.Lerp(sternZ, stemZ, t);
                float side = port ? -1f : 1f;
                float w = HalfWidth(z);
                // Outward normal of the plan curve x = side * w(z): (side, -w').
                Vector3 n = new Vector3(side, 0f, -HalfWidthSlope(z));
                if (j == 0) n = new Vector3(side * 0.6f, 0f, -1f); // round the transom corners
                n = transform.TransformDirection(n.normalized);
                n.y = 0f;
                n = n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.forward;

                Vector3 hullPt = transform.TransformPoint(new Vector3(side * w, waterY, z));
                // Wider at the bow (pushed water) and stern (the churn), with a lazy wobble.
                float bowK = Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.4f);
                float sternK = 1f - Mathf.SmoothStep(0f, 1f, t / 0.2f);
                float width = baseW * (1f + bowK * 0.9f * speedK + sternK * 0.4f * speedK) * (1f + 0.25f * Mathf.Sin(now * 2.7f + i * 1.9f));

                Vector3 inner = hullPt + n * 0.02f;
                Vector3 outer = hullPt + n * (0.02f + width);
                inner.y = WaterAt(ocean, inner) + surfaceLift;
                outer.y = WaterAt(ocean, outer) + surfaceLift;

                if (i > 0) dist += Vector3.Distance(prev, inner);
                prev = inner;

                int a = r0 + i * 2;
                _v[a] = inner;
                _v[a + 1] = outer;
                float flick = 0.85f + 0.15f * Mathf.Sin(now * 5.3f + i * 2.3f);
                _c[a] = new Color(foamColor.r, foamColor.g, foamColor.b, Mathf.Clamp01(foamColor.a * alpha * flick));
                _c[a + 1] = new Color(foamColor.r, foamColor.g, foamColor.b, 0f);
                float vv = dist * 0.7f + _flow * 0.3f;
                _uv[a] = new Vector2(0.1f, vv);
                _uv[a + 1] = new Vector2(0.1f + width * 1.5f, vv);
            }
        }

        // ------------------------------------------------------------ droplets

        private void EmitDroplets(int count, float power)
        {
            if (_drops == null || _boat == null || _boat.Model == null || _presence < 0.1f) return;
            Vector3 fwd = new Vector3(Mathf.Sin(_boat.Model.Heading), 0f, Mathf.Cos(_boat.Model.Heading));
            Vector3 carry = fwd * (Mathf.Abs(_boat.Model.Speed) * 0.75f);
            for (int n = 0; n < count; n++)
            {
                int s = Random.value < 0.5f ? 0 : 1;
                int i = Random.Range(2, N * 2 / 3);
                int li = s * (N + 1) + i;
                var p = new ParticleSystem.EmitParams
                {
                    position = _lip[li] + Random.insideUnitSphere * 0.06f,
                    velocity = _lipVel[li] * Random.Range(0.6f, 1.2f) * power + carry + Random.insideUnitSphere * 0.4f,
                    startSize = Random.Range(0.045f, 0.11f) * Mathf.Lerp(1f, 1.4f, power - 1f),
                    startLifetime = Random.Range(0.3f, 0.65f),
                    rotation3D = new Vector3(Random.value * 360f, Random.value * 360f, Random.value * 360f),
                    startColor = Color.white,
                };
                _drops.Emit(p, 1);
            }
        }

        private ParticleSystem MakeDropSystem()
        {
            if (sprayMaterial == null || dropMesh == null) return null;
            var go = new GameObject("Bow Wave Droplets");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1.3f;
            main.maxParticles = 260;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.drag = 0.6f; limit.multiplyDragByParticleSize = false;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = sprayMaterial;
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = dropMesh;
            r.alignment = ParticleSystemRenderSpace.World;
            r.enableGPUInstancing = false;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }
    }
}
