using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A dense, living meadow of individual grass blades drawn on the GPU (shader GodsRhythm/Grass).
    ///
    /// The scene builder bakes a sparse grid of ground cells (0.5 m) for an island: height, slope, ground
    /// colour and a 0..1 grass density that is already zero on paths, sand, cliffs, places and under
    /// buildings. On enable this component scatters blades over those cells (deterministic, so the same
    /// meadow every run), groups them in square chunks, shuffles each chunk so any prefix of it is an even
    /// random thinning, and uploads everything once into a GraphicsBuffer.
    ///
    /// Each frame, per camera: chunks outside the frustum or past <see cref="fadeEndDistance"/> are skipped,
    /// and each visible chunk draws only the first N blades its nearest point needs (density falls off with
    /// distance), with one Graphics.RenderMeshPrimitives call. The shader shrinks blades smoothly around the
    /// same density curve, so nothing pops. Near chunks use a 3-segment blade, far ones a single triangle.
    /// A global cap (<see cref="maxVisibleBlades"/>) thins everything evenly if a view would draw more.
    ///
    /// Why RenderMeshPrimitives rather than RenderMeshInstanced: the blade data stays on the GPU (no
    /// 64-byte matrix per blade uploaded every frame, no 511/1023-instance batch splits), and per-blade
    /// colour, rank and lean come with it. Draws are issued from RenderPipelineManager.beginCameraRendering,
    /// so the grass shows in the Scene view too and each camera gets its own culling and LOD.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class GrassField : MonoBehaviour
    {
        [Tooltip("Material using GodsRhythm/Grass. A runtime copy is made per field (it carries this field's blade buffer).")]
        public Material material;

        [Header("Baked ground cells (written by the scene builder)")]
        [Tooltip("World XZ of the corner of cell (0, 0).")]
        public Vector2 gridOrigin;
        public float cellSize = 0.5f;
        public int gridWidth = 1;
        [HideInInspector] public int[] cellIndex = new int[0];      // ix + iz * gridWidth
        [HideInInspector] public float[] cellHeight = new float[0]; // world Y of the ground at the cell centre
        [HideInInspector] public int[] cellColour = new int[0];     // RGB ground colour + density in the top byte
        [HideInInspector] public int[] cellSlope = new int[0];      // dY/dX, dY/dZ as two signed 16-bit fixed-point values

        [Header("Blades")]
        [Range(4f, 120f)] public float bladesPerSquareMetre = 56f;
        [Tooltip("Typical blade height (m) before meadow / per-blade variation.")]
        public float bladeHeight = 0.42f;
        [Range(4f, 32f)] public float chunkSize = 8f;
        public int seed = 1;

        [Header("Distance and budget")]
        public float fullDensityDistance = 12f;
        [Tooltip("Blades are gone by this distance (the baked ground-cover tufts carry on beyond it).")]
        public float fadeEndDistance = 55f;
        [Range(0f, 1f)] public float farDensity = 0.1f;
        [Tooltip("Chunks nearer than this use the smooth 3-segment blade; further ones a single triangle.")]
        public float detailedBladeDistance = 18f;
        public int maxVisibleBlades = 150000;
        [Tooltip("Blades casting sun shadows is costly (every cascade redraws them). Receiving shadows is always on.")]
        public bool castShadows = false;

        [Header("Interaction")]
        [Tooltip("Blades within this radius of Asa bend away from her.")]
        public float playerPushRadius = 1.15f;

        /// <summary>Settings-driven thinning for every field (1 = as authored; the Effects setting lowers it on weaker GPUs).
        /// Applied through the same density scale as the budget cap, so the meadow thins evenly with no popping.</summary>
        public static float QualityDensity = 1f;
        /// <summary>Scales <see cref="detailedBladeDistance"/> (fewer 3-segment blades when lowered).</summary>
        public static float QualityDetail = 1f;

        /// <summary>Blades generated (after the last rebuild).</summary>
        public int BladeCount { get; private set; }
        /// <summary>Blades drawn for the last camera rendered.</summary>
        public int LastDrawnBlades { get; private set; }

        // Must match GRBlade in GodsRhythmGrass.shader (32 bytes).
        [StructLayout(LayoutKind.Sequential)]
        private struct Blade
        {
            public Vector3 position;
            public float height;
            public float facing;
            public float rank;
            public uint color;
            public float lean;
        }

        private sealed class Chunk
        {
            public int offset, count;
            public Bounds bounds;
            public MaterialPropertyBlock props;
            public float distance;
            public int draw;
        }

        private static readonly int BladesId = Shader.PropertyToID("_GR_Blades");
        private static readonly int OffsetId = Shader.PropertyToID("_GR_BladeOffset");
        private static readonly int DensityScaleId = Shader.PropertyToID("_GR_DensityScale");
        private static readonly int PlayerPosId = Shader.PropertyToID("_GR_PlayerPos");
        private static int _playerFrame = -1;

        private readonly List<Chunk> _chunks = new List<Chunk>();
        private readonly Plane[] _planes = new Plane[6];
        private GraphicsBuffer _buffer;
        private Material _runtimeMat;
        private Mesh _bladeNear, _bladeFar;
        private bool _ready;

        private void OnEnable()
        {
            Rebuild();
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            Release();
            Shader.SetGlobalVector(PlayerPosId, Vector4.zero);
        }

        private void OnValidate()
        {
            fadeEndDistance = Mathf.Max(fadeEndDistance, fullDensityDistance + 1f);
            maxVisibleBlades = Mathf.Max(1000, maxVisibleBlades);
            if (_ready) PushMaterialSettings();
        }

        /// <summary>Builder API: replaces the baked cells.</summary>
        public void SetCells(Vector2 origin, float size, int width, int[] index, float[] height, int[] colour, int[] slope)
        {
            gridOrigin = origin;
            cellSize = size;
            gridWidth = Mathf.Max(1, width);
            cellIndex = index ?? new int[0];
            cellHeight = height ?? new float[0];
            cellColour = colour ?? new int[0];
            cellSlope = slope ?? new int[0];
            if (isActiveAndEnabled) Rebuild();
        }

        /// <summary>Packs a ground colour and a 0..1 density for <see cref="cellColour"/>.</summary>
        public static int PackColour(Color c, float density)
        {
            uint r = (uint)Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255);
            uint g = (uint)Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255);
            uint b = (uint)Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255);
            uint a = (uint)Mathf.Clamp(Mathf.RoundToInt(density * 255f), 0, 255);
            return unchecked((int)(r | (g << 8) | (b << 16) | (a << 24)));
        }

        /// <summary>Packs the ground gradient (dY/dX, dY/dZ) for <see cref="cellSlope"/>.</summary>
        public static int PackSlope(float dx, float dz)
        {
            int x = Mathf.Clamp(Mathf.RoundToInt(dx * 8000f), -32767, 32767);
            int z = Mathf.Clamp(Mathf.RoundToInt(dz * 8000f), -32767, 32767);
            return (x & 0xFFFF) | (z << 16);
        }

        /// <summary>Fraction of blades kept at a distance; same curve as GR_GrassDensityAt in the shader.</summary>
        public float DensityAt(float dist)
        {
            float x = Mathf.Clamp01((dist - fullDensityDistance) / Mathf.Max(fadeEndDistance - fullDensityDistance, 0.01f));
            float e = 1f - (1f - x) * (1f - x);
            return Mathf.Lerp(1f, farDensity, e);
        }

        // ------------------------------------------------------------------ build

        [ContextMenu("Rebuild Blades")]
        public void Rebuild()
        {
            Release();
            if (material == null || material.shader == null || material.shader.name != "GodsRhythm/Grass")
            {
                if (material != null && Application.isPlaying)
                    Debug.LogWarning("[God's Rhythm] GrassField '" + name + "': the material doesn't use GodsRhythm/Grass (shader error?). Grass is off.");
                return;
            }
            if (SystemInfo.maxComputeBufferInputsVertex <= 0)
            {
                if (Application.isPlaying) Debug.LogWarning("[God's Rhythm] GrassField: this GPU can't read buffers in vertex shaders. Grass is off.");
                return;
            }
            int cells = cellIndex != null ? cellIndex.Length : 0;
            if (cells == 0 || cellHeight == null || cellHeight.Length < cells || cellColour == null || cellColour.Length < cells
                || cellSlope == null || cellSlope.Length < cells) return;

            var byChunk = new Dictionary<int, List<Blade>>();
            float cs = Mathf.Max(0.05f, cellSize);
            float area = cs * cs;
            float chunk = Mathf.Max(1f, chunkSize);
            int chunksWide = Mathf.CeilToInt(gridWidth * cs / chunk) + 1;
            int total = 0;

            for (int i = 0; i < cells; i++)
            {
                uint packed = unchecked((uint)cellColour[i]);
                float density = (packed >> 24) / 255f;
                if (density <= 0.001f) continue;
                uint rgb = packed & 0x00FFFFFFu;
                int idx = cellIndex[i];
                int ix = idx % gridWidth, iz = idx / gridWidth;
                float x0 = gridOrigin.x + ix * cs, z0 = gridOrigin.y + iz * cs;
                float cx = x0 + cs * 0.5f, cz = z0 + cs * 0.5f;
                float y0 = cellHeight[i];
                int sp = cellSlope[i];
                float gx = (short)(sp & 0xFFFF) / 8000f;
                float gz = (short)((sp >> 16) & 0xFFFF) / 8000f;

                uint rng = Hash((uint)idx * 2654435761u ^ (uint)(seed * 974711 + 1));
                float expected = density * bladesPerSquareMetre * area;
                int n = (int)expected;
                if (Next(ref rng) < expected - n) n++;
                if (n <= 0) continue;

                // Tall meadows and short lawns (slow noise), thinner patches a little shorter too.
                float tall = Mathf.PerlinNoise(cx * 0.045f + 5.1f + seed, cz * 0.045f + 1.7f);
                float s01 = Mathf.Clamp01((tall - 0.2f) / 0.6f);
                s01 = s01 * s01 * (3f - 2f * s01);
                float heightScale = Mathf.Lerp(0.6f, 1.45f, s01) * Mathf.Lerp(0.7f, 1f, density);

                for (int k = 0; k < n; k++)
                {
                    float px = x0 + Next(ref rng) * cs;
                    float pz = z0 + Next(ref rng) * cs;
                    var b = new Blade
                    {
                        position = new Vector3(px, y0 + gx * (px - cx) + gz * (pz - cz) - 0.03f, pz),
                        height = bladeHeight * heightScale * (0.65f + 0.7f * Next(ref rng)),
                        facing = Next(ref rng) * Mathf.PI * 2f,
                        color = rgb,
                        lean = 0.06f + 0.3f * Next(ref rng),
                    };
                    int kx = Mathf.FloorToInt((px - gridOrigin.x) / chunk);
                    int kz = Mathf.FloorToInt((pz - gridOrigin.y) / chunk);
                    int key = kx + kz * chunksWide;
                    if (!byChunk.TryGetValue(key, out var list)) { list = new List<Blade>(256); byChunk[key] = list; }
                    list.Add(b);
                    total++;
                }
            }
            if (total == 0) return;

            var all = new Blade[total];
            int offset = 0;
            foreach (var kv in byChunk)
            {
                var list = kv.Value;
                int count = list.Count;
                // Shuffle, then rank in order: drawing the first N of a chunk is an even random thinning.
                uint rng = Hash((uint)kv.Key * 747796405u + (uint)seed);
                for (int i = count - 1; i > 0; i--)
                {
                    int j = (int)(Next(ref rng) * (i + 1));
                    if (j > i) j = i;
                    var tmp = list[i]; list[i] = list[j]; list[j] = tmp;
                }
                Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                float tallest = 0f;
                for (int i = 0; i < count; i++)
                {
                    var b = list[i];
                    b.rank = (i + 0.5f) / count;
                    all[offset + i] = b;
                    min = Vector3.Min(min, b.position);
                    max = Vector3.Max(max, b.position);
                    tallest = Mathf.Max(tallest, b.height);
                }
                // Room for the blades and their bending (wind, lean and Asa can push a tip ~1.4 heights sideways).
                float pad = tallest * 1.5f + 0.2f;
                var bounds = new Bounds();
                bounds.SetMinMax(min - new Vector3(pad, 0.1f, pad), max + new Vector3(pad, tallest + 0.2f, pad));
                _chunks.Add(new Chunk { offset = offset, count = count, bounds = bounds, props = new MaterialPropertyBlock() });
                offset += count;
            }

            _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, total, Marshal.SizeOf(typeof(Blade)));
            _buffer.SetData(all);
            BladeCount = total;

            _runtimeMat = new Material(material) { name = material.name + " (" + name + ")", hideFlags = HideFlags.DontSave };
            _runtimeMat.SetBuffer(BladesId, _buffer);
            PushMaterialSettings();

            _bladeNear = MakeBladeMesh(3);
            _bladeFar = MakeBladeMesh(1);
            _ready = true;
        }

        private void PushMaterialSettings()
        {
            if (_runtimeMat == null) return;
            _runtimeMat.SetFloat("_FullDensityDistance", fullDensityDistance);
            _runtimeMat.SetFloat("_FadeEndDistance", fadeEndDistance);
            _runtimeMat.SetFloat("_FarDensity", farDensity);
        }

        private void Release()
        {
            _ready = false;
            _chunks.Clear();
            if (_buffer != null) { _buffer.Release(); _buffer = null; }
            DestroySafe(_runtimeMat); _runtimeMat = null;
            DestroySafe(_bladeNear); _bladeNear = null;
            DestroySafe(_bladeFar); _bladeFar = null;
            BladeCount = 0;
        }

        private static void DestroySafe(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        /// <summary>One blade: a strip across x = -0.5..0.5, up y = 0..1, narrowing to a point.</summary>
        private static Mesh MakeBladeMesh(int segments)
        {
            var v = new List<Vector3>();
            var tris = new List<int>();
            for (int s = 0; s < segments; s++)
            {
                float y = s / (float)segments;
                v.Add(new Vector3(-0.5f, y, 0f));
                v.Add(new Vector3(0.5f, y, 0f));
            }
            v.Add(new Vector3(0f, 1f, 0f));
            for (int s = 0; s < segments - 1; s++)
            {
                int a = s * 2, b = a + 1, c = a + 2, d = a + 3;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
            int last = (segments - 1) * 2;
            tris.Add(last); tris.Add(v.Count - 1); tris.Add(last + 1);
            var mesh = new Mesh { name = "GrassBlade" + segments, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(v);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), Vector3.one);
            return mesh;
        }

        // Small, fast deterministic random numbers (PCG-style hash).
        private static uint Hash(uint x)
        {
            x ^= x >> 16; x *= 0x7feb352du;
            x ^= x >> 15; x *= 0x846ca68bu;
            x ^= x >> 16;
            return x;
        }

        private static float Next(ref uint state)
        {
            state = state * 747796405u + 2891336453u;
            uint w = Hash(state);
            return (w >> 8) * (1f / 16777216f);
        }

        // ------------------------------------------------------------------ per frame

        private void LateUpdate()
        {
            // Asa's position for the bending (once per frame, whichever field gets here first).
            if (!Application.isPlaying || _playerFrame == Time.frameCount) return;
            _playerFrame = Time.frameCount;
            var p = PlayerController.Instance;
            if (p != null && !p.IsOnBoat && p.gameObject.activeInHierarchy)
            {
                Vector3 pos = p.transform.position;
                Shader.SetGlobalVector(PlayerPosId, new Vector4(pos.x, pos.y, pos.z, playerPushRadius));
            }
            else Shader.SetGlobalVector(PlayerPosId, Vector4.zero);
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (!_ready || cam == null || _runtimeMat == null || _buffer == null) return;
            if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;
            if ((cam.cullingMask & (1 << gameObject.layer)) == 0) return;

            GeometryUtility.CalculateFrustumPlanes(cam, _planes);
            Vector3 cp = cam.transform.position;
            float fadeEnd = fadeEndDistance;
            long wanted = 0;
            for (int i = 0; i < _chunks.Count; i++)
            {
                var c = _chunks[i];
                c.draw = 0;
                float d = Mathf.Sqrt(c.bounds.SqrDistance(cp));
                c.distance = d;
                if (d > fadeEnd || !GeometryUtility.TestPlanesAABB(_planes, c.bounds)) continue;
                c.draw = Mathf.Min(c.count, Mathf.CeilToInt(c.count * DensityAt(d)) + 2);
                wanted += c.draw;
            }

            // Over budget: thin every chunk by the same factor (the shader applies it to its shrink threshold).
            float scale = wanted > maxVisibleBlades ? maxVisibleBlades / (float)wanted : 1f;
            scale *= Mathf.Clamp(QualityDensity, 0.1f, 1f);
            float detailed = detailedBladeDistance * Mathf.Clamp(QualityDetail, 0.1f, 1f);
            var rp = new RenderParams(_runtimeMat)
            {
                layer = gameObject.layer,
                camera = cam,
                shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                receiveShadows = true,
            };
            int drawn = 0;
            for (int i = 0; i < _chunks.Count; i++)
            {
                var c = _chunks[i];
                if (c.draw <= 0) continue;
                int n = scale < 1f ? Mathf.Min(c.count, Mathf.CeilToInt(c.count * DensityAt(c.distance) * scale) + 2) : c.draw;
                if (n <= 0) continue;
                c.props.SetFloat(OffsetId, c.offset);
                c.props.SetFloat(DensityScaleId, scale);
                rp.matProps = c.props;
                rp.worldBounds = c.bounds;
                Graphics.RenderMeshPrimitives(rp, c.distance < detailed ? _bladeNear : _bladeFar, 0, n);
                drawn += n;
            }
            LastDrawnBlades = drawn;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 0.9f, 0.3f, 0.35f);
            foreach (var c in _chunks) Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
        }
    }
}
