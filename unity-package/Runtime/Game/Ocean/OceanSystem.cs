using GodsRhythm.Core.Ocean;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Owns the wave model, feeds it to the ocean shader every frame, and builds a
    /// grid mesh that follows the camera. Boats and swimmers call <see cref="HeightAt"/>
    /// so they ride the same waves that are drawn.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class OceanSystem : MonoBehaviour
    {
        public static OceanSystem Instance { get; private set; }

        [Tooltip("Rest height of the sea surface in world units.")]
        public float seaLevel = 0f;
        [Tooltip("Size of the moving ocean grid in metres.")]
        public float gridSize = 1600f; // reaches the sea stacks on the horizon
        [Tooltip("Spacing of grid vertices in metres (smaller = smoother waves, more vertices).")]
        public float cellSize = 2f;
        [Tooltip("Overall wave height multiplier (1 = default sea).")]
        [Range(0f, 3f)] public float waveScale = 1f;
        [Tooltip("Waves calm down to this fraction within calmRadius of calm points (islands).")]
        [Range(0f, 1f)] public float calmFactor = 0.35f;
        public float calmRadius = 60f;
        public Transform[] calmPoints = new Transform[0];
        [Tooltip("Per-point calm radius (same order as calmPoints). Missing or 0 entries use calmRadius.")]
        public float[] calmRadii = new float[0];
        public Material oceanMaterial;

        public WaveParams[] waves = new WaveParams[GerstnerWaves.MaxWaves];

        private GerstnerWaves _model;
        private Mesh _mesh;
        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private float _localScale = 1f;

        private static readonly int WaveTimeId = Shader.PropertyToID("_GR_WaveTime");
        private static readonly int Wave0Id = Shader.PropertyToID("_GR_Wave0");
        private static readonly int Wave1Id = Shader.PropertyToID("_GR_Wave1");
        private static readonly int Wave2Id = Shader.PropertyToID("_GR_Wave2");
        private static readonly int Wave3Id = Shader.PropertyToID("_GR_Wave3");
        private static readonly int SteepId = Shader.PropertyToID("_GR_WaveSteepness");
        private static readonly int PhaseId = Shader.PropertyToID("_GR_WavePhase");

        public GerstnerWaves Model => _model ?? (_model = BuildModel());

        /// <summary>Time used for the waves (shared by CPU and GPU).</summary>
        public float WaveTime => Application.isPlaying ? Time.time : (float)(Time.realtimeSinceStartup % 10000.0);

        private void Reset()
        {
            var d = GerstnerWaves.CreateDefault();
            for (int i = 0; i < GerstnerWaves.MaxWaves; i++) waves[i] = d.Waves[i];
        }

        private void OnEnable()
        {
            Instance = this;
            if (waves == null || waves.Length != GerstnerWaves.MaxWaves || AllZero())
            {
                waves = new WaveParams[GerstnerWaves.MaxWaves];
                Reset();
            }
            _model = BuildModel();
            EnsureMesh();
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        private bool AllZero()
        {
            foreach (var w in waves) if (w.Amplitude > 0f) return false;
            return true;
        }

        private GerstnerWaves BuildModel()
        {
            var m = new GerstnerWaves();
            for (int i = 0; i < GerstnerWaves.MaxWaves && i < waves.Length; i++) m.Waves[i] = waves[i];
            return m;
        }

        private void OnValidate()
        {
            _model = BuildModel();
        }

        /// <summary>Water surface height at a world position.</summary>
        public float HeightAt(Vector3 worldPos)
        {
            var m = Model;
            m.AmplitudeScale = waveScale * _localScale;
            return m.HeightAt(worldPos.x, worldPos.z, WaveTime, seaLevel);
        }

        /// <summary>Calm radius of calm point i (its own entry in calmRadii, else calmRadius).</summary>
        public float CalmRadiusAt(int i)
        {
            if (calmRadii != null && i >= 0 && i < calmRadii.Length && calmRadii[i] > 0f) return calmRadii[i];
            return calmRadius;
        }

        public Vector3 NormalAt(Vector3 worldPos)
        {
            var m = Model;
            m.AmplitudeScale = waveScale * _localScale;
            m.NormalAt(worldPos.x, worldPos.z, WaveTime, out float nx, out float ny, out float nz);
            return new Vector3(nx, ny, nz);
        }

        private void Update()
        {
            // Calm the sea near islands (based on the main camera position).
            var cam = Camera.main;
            Vector3 focus = cam != null ? cam.transform.position : transform.position;
            float calm = 1f;
            if (calmPoints != null)
            {
                for (int i = 0; i < calmPoints.Length; i++)
                {
                    var p = calmPoints[i];
                    if (p == null) continue;
                    float cr = CalmRadiusAt(i);
                    float d = Vector3.Distance(new Vector3(focus.x, 0f, focus.z), new Vector3(p.position.x, 0f, p.position.z));
                    float k = Mathf.SmoothStep(calmFactor, 1f, Mathf.InverseLerp(cr * 0.5f, cr * 1.6f, d));
                    calm = Mathf.Min(calm, k);
                }
            }
            _localScale = Mathf.Lerp(_localScale, calm, 1f - Mathf.Exp(-Time.unscaledDeltaTime / 1.5f));
            if (!Application.isPlaying) _localScale = calm;

            PushShaderGlobals();
            FollowCamera(focus);
        }

        private void PushShaderGlobals()
        {
            float scale = waveScale * _localScale;
            Shader.SetGlobalFloat(WaveTimeId, WaveTime);
            Shader.SetGlobalVector(Wave0Id, Pack(0, scale));
            Shader.SetGlobalVector(Wave1Id, Pack(1, scale));
            Shader.SetGlobalVector(Wave2Id, Pack(2, scale));
            Shader.SetGlobalVector(Wave3Id, Pack(3, scale));
            Shader.SetGlobalVector(SteepId, new Vector4(waves[0].Steepness, waves[1].Steepness, waves[2].Steepness, waves[3].Steepness));
            Shader.SetGlobalVector(PhaseId, new Vector4(waves[0].Phase, waves[1].Phase, waves[2].Phase, waves[3].Phase));
        }

        private Vector4 Pack(int i, float scale)
        {
            var w = waves[i];
            return new Vector4(w.DirX, w.DirZ, Mathf.Max(0.01f, w.Wavelength), w.Amplitude * scale);
        }

        private void FollowCamera(Vector3 focus)
        {
            // Snap to whole cells so vertices don't swim as the grid moves.
            float snap = cellSize * 2f;
            float x = Mathf.Round(focus.x / snap) * snap;
            float z = Mathf.Round(focus.z / snap) * snap;
            transform.position = new Vector3(x, seaLevel, z);
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;
        }

        private void EnsureMesh()
        {
            _filter = GetComponent<MeshFilter>();
            if (_filter == null) _filter = gameObject.AddComponent<MeshFilter>();
            _renderer = GetComponent<MeshRenderer>();
            if (_renderer == null) _renderer = gameObject.AddComponent<MeshRenderer>();
            if (oceanMaterial != null) _renderer.sharedMaterial = oceanMaterial;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (_mesh == null)
            {
                _mesh = BuildGrid(gridSize, cellSize);
                _mesh.hideFlags = HideFlags.DontSave;
            }
            _filter.sharedMesh = _mesh;
        }

        /// <summary>Flat grid centred on the origin. Denser near the centre, coarser at the edges.</summary>
        public static Mesh BuildGrid(float size, float cell)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(size / cell), 8, 250);
            int verts = (n + 1) * (n + 1);
            var v = new Vector3[verts];
            var uv = new Vector2[verts];
            float half = size * 0.5f;
            for (int j = 0; j <= n; j++)
            {
                for (int i = 0; i <= n; i++)
                {
                    // Pull rows/columns toward the centre so detail is where the camera is.
                    float u = (i / (float)n) * 2f - 1f;
                    float w = (j / (float)n) * 2f - 1f;
                    float cu = Mathf.Sign(u) * Mathf.Pow(Mathf.Abs(u), 2.2f);
                    float cw = Mathf.Sign(w) * Mathf.Pow(Mathf.Abs(w), 2.2f);
                    int idx = j * (n + 1) + i;
                    v[idx] = new Vector3(cu * half, 0f, cw * half);
                    uv[idx] = new Vector2(i / (float)n, j / (float)n);
                }
            }
            var tris = new int[n * n * 6];
            int t = 0;
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    int a = j * (n + 1) + i;
                    int b = a + 1;
                    int c = a + (n + 1);
                    int d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            }
            var mesh = new Mesh { name = "OceanGrid" };
            if (verts > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            // Big bounds so displaced vertices are never culled.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(size, 40f, size));
            return mesh;
        }
    }
}
