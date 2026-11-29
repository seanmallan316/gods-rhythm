using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The boat's wake: a foamy V of two arms that spread outwards and fade behind the stern, a churned
    /// band of white water down the middle, a foam patch boiling at the stern, and bursts of bow spray
    /// when the bow slams into a wave face at speed (or the boat lands from a hop).
    /// Everything is one dynamic world-space mesh rebuilt each frame from a short ring buffer of trail
    /// points that ride the ocean surface. Purely visual: it never touches the sailing model.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BoatWake : MonoBehaviour
    {
        [Tooltip("Transparent material that multiplies by vertex colour (URP Particles/Unlit, alpha blended). A foam texture is generated for it at runtime.")]
        public Material foamMaterial;
        [Tooltip("Toon spray material (vertex colour off) for the bow-spray droplets.")]
        public Material sprayMaterial;
        public Mesh dropMesh;

        [Header("Hull (local Z)")]
        public float sternOffset = -1.6f;
        public float bowOffset = 1.85f;
        public float halfBeam = 0.7f;

        [Header("Trail")]
        [Tooltip("Metres between trail points.")]
        public float spacing = 0.75f;
        [Tooltip("Seconds a trail point lives.")]
        public float life = 4.5f;
        [Tooltip("Sideways spread of the V arms, in m/s per m/s of boat speed (about tan 19.5 degrees, the Kelvin angle).")]
        public float kelvinSpread = 0.36f;
        [Tooltip("Height above the wave surface (keeps the foam out of the water).")]
        public float surfaceLift = 0.1f;
        public Color foamColor = new Color(1f, 1f, 1f, 0.85f);

        [Header("Bow spray")]
        public float sprayMinSpeed = 5.5f;
        [Tooltip("How fast (m/s) the water must rise at the bow to throw spray.")]
        public float sprayRiseThreshold = 0.9f;

        [Header("Open-sea foam")]
        [Tooltip("Livens the ocean's whitecaps and crest foam out at sea and calms them near islands (the ocean's calm points), " +
                 "through a property block on the ocean renderer. The material's own values are used when this is off.")]
        public bool liveSeaFoam = true;
        [Tooltip("Ocean foam near islands: whitecap amount, whitecap threshold, crest foam coverage, wind streaks.")]
        public Vector4 nearShoreFoam = new Vector4(0.28f, 0.77f, 0.3f, 0.2f);
        [Tooltip("Ocean foam on the open sea: whitecap amount, whitecap threshold, crest foam coverage, wind streaks.")]
        public Vector4 openSeaFoam = new Vector4(0.72f, 0.62f, 0.6f, 0.55f);

        private const int MaxPoints = 40;
        private const int Samples = MaxPoints + 1;      // the live stern point plus the trail
        private const int StripVerts = Samples * 3;     // three verts across each strip (soft edges)
        private const int ChurnRim = 14;

        private struct TrailPoint
        {
            public Vector3 Pos;
            public Vector3 Right;
            public float Born;
            public float Speed;
            public float Dist;
        }

        private readonly TrailPoint[] _pts = new TrailPoint[MaxPoints];
        private int _head, _count;
        private float _travelled;

        private BoatController _boat;
        private Mesh _mesh;
        private GameObject _meshGo;
        private Material _foamInstance;
        private Vector3[] _v;
        private Color[] _c;
        private Vector2[] _uv;
        private ParticleSystem _spray;
        private float _prevBowWater;
        private bool _hasPrevBow;
        private float _sprayCooldown;
        private float _churnBoost;
        private float _speedSmoothed;
        private float _churnSpin;

        // ------------------------------------------------------------ lifecycle

        private void Awake()
        {
            _boat = GetComponent<BoatController>();

            _meshGo = new GameObject("Boat Wake (FX)");
            _meshGo.transform.position = Vector3.zero;
            _meshGo.transform.rotation = Quaternion.identity;
            var mf = _meshGo.AddComponent<MeshFilter>();
            var mr = _meshGo.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (foamMaterial != null)
            {
                _foamInstance = new Material(foamMaterial) { name = "Boat Wake Foam" };
                var tex = FoamTexture(64);
                if (_foamInstance.HasProperty("_BaseMap")) _foamInstance.SetTexture("_BaseMap", tex);
                _foamInstance.mainTexture = tex;
                mr.sharedMaterial = _foamInstance;
            }
            else mr.enabled = false;

            int vertCount = StripVerts * 3 + 1 + ChurnRim;
            _v = new Vector3[vertCount];
            _c = new Color[vertCount];
            _uv = new Vector2[vertCount];
            var normals = new Vector3[vertCount];
            for (int i = 0; i < vertCount; i++) normals[i] = Vector3.up;

            // Triangles: three strips of Samples x 3 verts (2 quads across per segment), then the churn fan.
            var tris = new System.Collections.Generic.List<int>(3 * MaxPoints * 12 + ChurnRim * 3);
            for (int s = 0; s < 3; s++)
            {
                int b = s * StripVerts;
                for (int j = 0; j < Samples - 1; j++)
                {
                    int r0 = b + j * 3, r1 = r0 + 3;
                    for (int k = 0; k < 2; k++)
                    {
                        int a = r0 + k, bb = r0 + k + 1, c = r1 + k, d = r1 + k + 1;
                        // Clockwise seen from above (rows run aft, columns run to starboard).
                        tris.Add(a); tris.Add(bb); tris.Add(c);
                        tris.Add(bb); tris.Add(d); tris.Add(c);
                    }
                }
            }
            int centre = StripVerts * 3;
            for (int i = 0; i < ChurnRim; i++)
            {
                int a = centre + 1 + i, bb = centre + 1 + (i + 1) % ChurnRim;
                tris.Add(centre); tris.Add(a); tris.Add(bb);
            }

            _mesh = new Mesh { name = "Boat Wake" };
            _mesh.MarkDynamic();
            _mesh.vertices = _v;
            _mesh.normals = normals;
            _mesh.colors = _c;
            _mesh.uv = _uv;
            _mesh.SetTriangles(tris, 0);
            mf.sharedMesh = _mesh;

            _spray = MakeSpraySystem();
        }

        private void Start()
        {
            // The sailing model is created in BoatController.Awake; landings from a hop throw a big splash.
            if (_boat != null && _boat.Model != null) _boat.Model.Splashed += LandingSplash;
        }

        private void OnDestroy()
        {
            if (_boat != null && _boat.Model != null) _boat.Model.Splashed -= LandingSplash;
            if (_meshGo != null) Destroy(_meshGo);
            if (_mesh != null) Destroy(_mesh);
            if (_foamInstance != null) Destroy(_foamInstance);
            if (_oceanRenderer != null) _oceanRenderer.SetPropertyBlock(null);
        }

        // ------------------------------------------------------------ per frame

        private void LateUpdate()
        {
            if (_boat == null || _boat.Model == null || _mesh == null) return;
            float dt = Time.deltaTime;
            float now = Time.time;
            var model = _boat.Model;
            var ocean = OceanSystem.Instance;

            float speed = Mathf.Abs(model.Speed);
            _speedSmoothed = Mathf.Lerp(_speedSmoothed, speed, 1f - Mathf.Exp(-3f * dt));
            Vector3 fwd = new Vector3(Mathf.Sin(model.Heading), 0f, Mathf.Cos(model.Heading));
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 stern = transform.position + fwd * sternOffset;
            stern.y = 0f;

            // Lay a new trail point every few tens of centimetres while the boat moves on the water.
            if (!model.Airborne && !_boat.Beached && speed > 0.8f)
            {
                if (_count == 0) AddPoint(stern, right, now, speed);
                else
                {
                    var last = _pts[(_head - 1 + MaxPoints) % MaxPoints];
                    float d = Vector2.Distance(new Vector2(last.Pos.x, last.Pos.z), new Vector2(stern.x, stern.z));
                    if (d > 12f) { _count = 0; AddPoint(stern, right, now, speed); }   // teleported
                    else if (d >= spacing) { _travelled += d; AddPoint(stern, right, now, speed); }
                }
            }
            // Drop points that have fully faded.
            while (_count > 0)
            {
                int oldest = (_head - _count + MaxPoints) % MaxPoints;
                if (now - _pts[oldest].Born <= life) break;
                _count--;
            }

            float speedFade = Mathf.Clamp01((speed - 0.8f) / 6f);
            bool stopped = model.Airborne || _boat.Beached;
            float liveAlpha = stopped ? 0f : speedFade;
            float liveDist = _travelled;
            if (_count > 0)
            {
                var newest = _pts[(_head - 1 + MaxPoints) % MaxPoints];
                liveDist += Vector2.Distance(new Vector2(newest.Pos.x, newest.Pos.z), new Vector2(stern.x, stern.z));
            }

            // Build the three strips (left arm, right arm, churned centre).
            Vector3 lastL = stern, lastR = stern, lastC = stern;
            for (int j = 0; j < Samples; j++)
            {
                Vector3 pos, r;
                float age, sp, dist, alphaScale;
                bool valid;
                if (j == 0)
                {
                    pos = stern; r = right; age = 0f; sp = speed; dist = liveDist; alphaScale = liveAlpha; valid = true;
                }
                else if (j - 1 < _count)
                {
                    var p = _pts[(_head - j + MaxPoints) % MaxPoints];
                    pos = p.Pos; r = p.Right; age = now - p.Born; sp = p.Speed; dist = p.Dist;
                    alphaScale = Mathf.Clamp01((sp - 0.8f) / 6f); valid = true;
                }
                else
                {
                    pos = default; r = right; age = life; sp = 0f; dist = 0f; alphaScale = 0f; valid = false;
                }

                float t = Mathf.Clamp01(age / life);
                float armFade = (1f - t) * (1f - t) * Mathf.Clamp01(age / 0.25f + 0.35f);
                float centreFade = Mathf.Clamp01(1f - age / (life * 0.55f));
                centreFade *= centreFade;

                float spread = halfBeam * 0.85f + age * sp * kelvinSpread;
                float armW = 0.35f + age * 0.55f + sp * 0.03f;
                float centreW = halfBeam * 1.15f + age * 0.45f;

                if (valid)
                {
                    lastL = pos - r * spread;
                    lastR = pos + r * spread;
                    lastC = pos;
                }
                WriteCross(0 * StripVerts + j * 3, lastL, r, armW, foamColor.a * armFade * alphaScale * (valid ? 1f : 0f), dist * 0.22f, ocean);
                WriteCross(1 * StripVerts + j * 3, lastR, r, armW, foamColor.a * armFade * alphaScale * (valid ? 1f : 0f), dist * 0.22f + 0.37f, ocean);
                WriteCross(2 * StripVerts + j * 3, lastC, r, centreW, foamColor.a * 0.9f * centreFade * alphaScale * (valid ? 1f : 0f), dist * 0.3f + 0.61f, ocean);
            }

            // Churned foam boiling at the stern: a soft disc that grows with speed and slowly turns.
            _churnBoost = Mathf.MoveTowards(_churnBoost, 0f, dt * 0.8f);
            _churnSpin += dt * (0.4f + speed * 0.05f);
            float churnA = Mathf.Clamp01(speedFade * 0.85f + _churnBoost) * (stopped ? 0f : 1f);
            float churnR = halfBeam * (1.1f + 0.6f * Mathf.Clamp01(speed / 12f) + _churnBoost * 1.5f);
            Vector3 churnC = transform.position + fwd * (sternOffset - 0.35f);
            float churnY = (ocean != null ? ocean.HeightAt(churnC) : 0f) + surfaceLift + 0.01f;
            int ci = StripVerts * 3;
            _v[ci] = new Vector3(churnC.x, churnY, churnC.z);
            _c[ci] = new Color(foamColor.r, foamColor.g, foamColor.b, foamColor.a * churnA);
            _uv[ci] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < ChurnRim; i++)
            {
                float a = i / (float)ChurnRim * Mathf.PI * 2f;
                float wobble = 1f + 0.18f * Mathf.Sin(a * 3f + now * 2.3f) + 0.1f * Mathf.Sin(a * 5f - now * 3.1f);
                Vector3 off = (fwd * Mathf.Cos(a) * 1.3f + right * Mathf.Sin(a)) * churnR * wobble;
                _v[ci + 1 + i] = new Vector3(churnC.x + off.x, churnY, churnC.z + off.z);
                _c[ci + 1 + i] = new Color(foamColor.r, foamColor.g, foamColor.b, 0f);
                _uv[ci + 1 + i] = new Vector2(0.5f + Mathf.Cos(a + _churnSpin) * 0.5f, 0.5f + Mathf.Sin(a + _churnSpin) * 0.5f);
            }

            _mesh.vertices = _v;
            _mesh.colors = _c;
            _mesh.uv = _uv;
            _mesh.RecalculateBounds();

            UpdateBowSpray(model, fwd, right, speed, dt, ocean);
            UpdateSeaFoam(ocean);
        }

        // ------------------------------------------------------------ open-sea foam

        private static readonly int WhitecapsId = Shader.PropertyToID("_Whitecaps");
        private static readonly int WhitecapThresholdId = Shader.PropertyToID("_WhitecapThreshold");
        private static readonly int CrestCoverageId = Shader.PropertyToID("_CrestFoamCoverage");
        private static readonly int FoamStreaksId = Shader.PropertyToID("_FoamStreaks");
        private MeshRenderer _oceanRenderer;
        private MaterialPropertyBlock _seaBlock;
        private float _openSea = -1f;

        /// <summary>
        /// 0 near an island (inside half the ocean's calm radius of a calm point), 1 out on the open sea
        /// (beyond 1.6 calm radii): the same ramp the ocean uses to calm its waves.
        /// </summary>
        public static float OpenSeaAt(Vector3 pos, OceanSystem ocean)
        {
            if (ocean == null || ocean.calmPoints == null) return 1f;
            float open = 1f;
            for (int i = 0; i < ocean.calmPoints.Length; i++)
            {
                var p = ocean.calmPoints[i];
                if (p == null) continue;
                float cr = ocean.CalmRadiusAt(i);
                float d = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(p.position.x, p.position.z));
                open = Mathf.Min(open, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cr * 0.5f, cr * 1.6f, d)));
            }
            return open;
        }

        private void UpdateSeaFoam(OceanSystem ocean)
        {
            if (!liveSeaFoam || ocean == null) return;
            if (_oceanRenderer == null)
            {
                _oceanRenderer = ocean.GetComponent<MeshRenderer>();
                if (_oceanRenderer == null) return;
                _seaBlock = new MaterialPropertyBlock();
            }
            var mat = _oceanRenderer.sharedMaterial;
            if (mat == null || !mat.HasProperty(WhitecapsId)) return;
            var cam = Camera.main;
            Vector3 focus = cam != null ? cam.transform.position : transform.position;
            float target = OpenSeaAt(focus, ocean);
            // Ease like the ocean's own calm (about 1.5 s), so foam and wave height change together.
            _openSea = _openSea < 0f ? target : Mathf.Lerp(_openSea, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime / 1.5f));
            Vector4 v = Vector4.Lerp(nearShoreFoam, openSeaFoam, _openSea);
            _oceanRenderer.GetPropertyBlock(_seaBlock);
            _seaBlock.SetFloat(WhitecapsId, v.x);
            _seaBlock.SetFloat(WhitecapThresholdId, v.y);
            _seaBlock.SetFloat(CrestCoverageId, v.z);
            _seaBlock.SetFloat(FoamStreaksId, v.w);
            _oceanRenderer.SetPropertyBlock(_seaBlock);
        }

        private void AddPoint(Vector3 pos, Vector3 right, float now, float speed)
        {
            _pts[_head] = new TrailPoint { Pos = pos, Right = right, Born = now, Speed = speed, Dist = _travelled };
            _head = (_head + 1) % MaxPoints;
            _count = Mathf.Min(_count + 1, MaxPoints);
        }

        /// <summary>One cross-section: transparent edge, foam centre, transparent edge, riding the waves.</summary>
        private void WriteCross(int i, Vector3 centre, Vector3 right, float width, float alpha, float v, OceanSystem ocean)
        {
            float y = (ocean != null ? ocean.HeightAt(centre) : 0f) + surfaceLift;
            Vector3 half = right * (width * 0.5f);
            _v[i] = new Vector3(centre.x - half.x, y, centre.z - half.z);
            _v[i + 1] = new Vector3(centre.x, y, centre.z);
            _v[i + 2] = new Vector3(centre.x + half.x, y, centre.z + half.z);
            var edge = new Color(foamColor.r, foamColor.g, foamColor.b, 0f);
            _c[i] = edge;
            _c[i + 1] = new Color(foamColor.r, foamColor.g, foamColor.b, Mathf.Clamp01(alpha));
            _c[i + 2] = edge;
            _uv[i] = new Vector2(0f, v);
            _uv[i + 1] = new Vector2(0.5f, v);
            _uv[i + 2] = new Vector2(1f, v);
        }

        // ------------------------------------------------------------ bow spray

        private void UpdateBowSpray(GodsRhythm.Core.Sailing.SailModel model, Vector3 fwd, Vector3 right, float speed, float dt, OceanSystem ocean)
        {
            if (_sprayCooldown > 0f) _sprayCooldown -= dt;
            if (ocean == null || dt <= 0f) { _hasPrevBow = false; return; }
            Vector3 bow = transform.position + fwd * bowOffset;
            float h = ocean.HeightAt(bow);
            if (_hasPrevBow && !model.Airborne && speed > sprayMinSpeed && _sprayCooldown <= 0f)
            {
                // The water climbing up the bow (the boat driving into a wave face) throws spray.
                float rise = (h - _prevBowWater) / dt;
                if (rise > sprayRiseThreshold)
                {
                    float power = Mathf.Clamp01((rise - sprayRiseThreshold) / 2f) * 0.6f + Mathf.Clamp01((speed - sprayMinSpeed) / 10f) * 0.6f;
                    BowBurst(bow, fwd, right, speed, Mathf.Clamp(power, 0.25f, 1f));
                    _sprayCooldown = Mathf.Lerp(0.6f, 0.3f, power);
                }
            }
            _prevBowWater = h;
            _hasPrevBow = true;
        }

        /// <summary>
        /// The bow slapping down after a crest (called by <see cref="BoatController"/>): a wide sheet of
        /// spray off both shoulders of the bow. The controller plays the sound.
        /// </summary>
        public void BowSlap(float power)
        {
            if (_boat == null || _boat.Model == null) return;
            var model = _boat.Model;
            Vector3 fwd = new Vector3(Mathf.Sin(model.Heading), 0f, Mathf.Cos(model.Heading));
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 bow = transform.position + fwd * bowOffset;
            if (OceanSystem.Instance != null) bow.y = OceanSystem.Instance.HeightAt(bow);
            float p = Mathf.Clamp(power * 1.15f, 0.4f, 1f);
            BowBurst(bow, fwd, right, Mathf.Abs(model.Speed), p, false);
            if (power > 0.5f) BowBurst(bow - fwd * 0.45f, fwd, right, Mathf.Abs(model.Speed) * 0.8f, p * 0.8f, false);
            _sprayCooldown = Mathf.Max(_sprayCooldown, 0.25f);
        }

        private void BowBurst(Vector3 bow, Vector3 fwd, Vector3 right, float speed, float power, bool sound = true)
        {
            if (_spray == null) return;
            int perSide = Mathf.RoundToInt(Mathf.Lerp(6f, 16f, power));
            Vector3 carry = fwd * speed * 0.55f;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < perSide; i++)
                {
                    Vector3 vel = right * side * Random.Range(1.6f, 3.8f) * (0.7f + power)
                                  + Vector3.up * Random.Range(1.8f, 4.2f) * (0.6f + power)
                                  + fwd * Random.Range(-0.5f, 1.2f) + carry;
                    var p = new ParticleSystem.EmitParams
                    {
                        position = bow + right * side * Random.Range(0.15f, 0.45f) + Vector3.up * 0.15f,
                        velocity = vel,
                        startSize = Random.Range(0.07f, 0.17f) * (0.8f + power * 0.5f),
                        startLifetime = Random.Range(0.45f, 0.9f),
                        rotation3D = new Vector3(Random.value * 360f, Random.value * 360f, Random.value * 360f),
                        startColor = Color.white,
                    };
                    _spray.Emit(p, 1);
                }
            }
            if (sound && power > 0.55f) GameAudio.Play(GameAudio.Sfx.Splash, bow, 0.18f + power * 0.2f, Random.Range(1.15f, 1.4f));
        }

        /// <summary>A big splash both sides and a burst of churned foam (the boat landing after a hop).</summary>
        public void LandingSplash()
        {
            if (_boat == null || _boat.Model == null) return;
            var model = _boat.Model;
            Vector3 fwd = new Vector3(Mathf.Sin(model.Heading), 0f, Mathf.Cos(model.Heading));
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 mid = transform.position;
            if (OceanSystem.Instance != null) mid.y = OceanSystem.Instance.HeightAt(mid);
            BowBurst(mid + fwd * bowOffset * 0.6f, fwd, right, Mathf.Abs(model.Speed), 1f);
            BowBurst(mid - fwd * 0.5f, fwd, right, Mathf.Abs(model.Speed) * 0.5f, 0.8f);
            _churnBoost = 1f;
        }

        private ParticleSystem MakeSpraySystem()
        {
            if (sprayMaterial == null || dropMesh == null) return null;
            var go = new GameObject("Bow Spray Bursts");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1.4f;
            main.maxParticles = 300;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.drag = 0.8f; limit.multiplyDragByParticleSize = false;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));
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

        // ------------------------------------------------------------ textures

        /// <summary>Tileable foam: a pale base broken by brighter clumps and a few holes.</summary>
        internal static Texture2D FoamTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "FX Foam", wrapMode = TextureWrapMode.Repeat };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float n = TileNoise(u, v, 5f, 1.7f) * 0.65f + TileNoise(u, v, 11f, 9.3f) * 0.35f;
                    float clump = Mathf.SmoothStep(0.42f, 0.62f, n);
                    float hole = Mathf.SmoothStep(0.36f, 0.28f, n);
                    float a = Mathf.Clamp01(0.45f + clump * 0.55f - hole * 0.4f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>Perlin noise that wraps seamlessly over the unit square.</summary>
        internal static float TileNoise(float u, float v, float freq, float seed)
        {
            seed += 50f; // keep Mathf.PerlinNoise away from negative inputs
            float x = u * freq, y = v * freq;
            float a = Mathf.PerlinNoise(x + seed, y + seed);
            float b = Mathf.PerlinNoise(x - freq + seed, y + seed);
            float c = Mathf.PerlinNoise(x + seed, y - freq + seed);
            float d = Mathf.PerlinNoise(x - freq + seed, y - freq + seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }
    }
}
