using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Procedural stylised island: a rounded hill with beaches, gentle terraces and
    /// cliffs, coloured by vertex colours (sand / grass / rock) for the Toon shader.
    /// Used for the prototype until hand-made islands exist.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class IslandGenerator : MonoBehaviour
    {
        public int seed = 7;
        public float radius = 55f;
        public float peakHeight = 14f;
        [Tooltip("Height of the beach above sea level before grass starts.")]
        public float beachHeight = 1.1f;
        [Tooltip("Number of terrace steps on the hill (0 = smooth).")]
        public int terraces = 4;
        [Range(16, 200)] public int resolution = 120;
        public Color sand = new Color(0.96f, 0.86f, 0.62f);
        public Color grass = new Color(0.45f, 0.78f, 0.36f);
        public Color grassDark = new Color(0.30f, 0.62f, 0.30f);
        public Color rock = new Color(0.62f, 0.58f, 0.55f);

        [ContextMenu("Generate")]
        public void Generate()
        {
            var mesh = Build();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var col = GetComponent<MeshCollider>();
            if (col == null) col = gameObject.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
        }

        private void Awake()
        {
            var mf = GetComponent<MeshFilter>();
            if (mf.sharedMesh == null) Generate();
        }

        /// <summary>Island height (local) at a local XZ position.</summary>
        public float HeightAt(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z) / radius;
            float ang = Mathf.Atan2(z, x);
            // Wobbly coastline.
            float coast = 1f + 0.12f * Mathf.Sin(ang * 3f + seed) + 0.07f * Mathf.Sin(ang * 7f + seed * 1.7f);
            float rr = r / coast;
            if (rr >= 1.15f) return -4f;
            // Smooth dome that dips below the sea past the coast.
            float dome = Mathf.Clamp01(1f - rr * rr);
            dome = Mathf.Pow(dome, 0.9f);
            float n = Mathf.PerlinNoise(x * 0.035f + seed * 13.1f, z * 0.035f + seed * 7.7f) - 0.5f;
            float h = dome * peakHeight + n * 3.5f * dome;
            // Terraces give natural ledges to climb.
            if (terraces > 0 && h > beachHeight + 0.5f)
            {
                float step = (peakHeight + 2f) / (terraces + 1);
                float level = (h - beachHeight) / step;
                float fl = Mathf.Floor(level);
                float frac = level - fl;
                // Flat steps joined by walkable slopes (~30 deg); the ledge course has the climbable walls.
                float shaped = fl + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((frac - 0.5f) / 0.5f));
                h = beachHeight + shaped * step;
            }
            // Below the coast: shelve down under the water.
            h -= Mathf.Clamp01((rr - 0.92f) / 0.23f) * (beachHeight + 4f);
            return h;
        }

        private Mesh Build()
        {
            int n = resolution;
            float size = radius * 2.4f;
            float half = size * 0.5f;
            var verts = new Vector3[(n + 1) * (n + 1)];
            var colors = new Color[verts.Length];
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    float x = -half + size * i / n;
                    float z = -half + size * j / n;
                    verts[j * (n + 1) + i] = new Vector3(x, HeightAt(x, z), z);
                }

            var tris = new int[n * n * 6];
            int t = 0;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }

            var mesh = new Mesh { name = "Island_" + seed };
            if (verts.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            var normals = mesh.normals;
            for (int k = 0; k < verts.Length; k++)
            {
                float h = verts[k].y;
                float slope = 1f - normals[k].y;
                float noise = Mathf.PerlinNoise(verts[k].x * 0.15f + seed, verts[k].z * 0.15f);
                Color c;
                if (h < beachHeight) c = sand;
                else if (slope > 0.32f) c = rock;
                else c = Color.Lerp(grass, grassDark, noise * 0.8f);
                // Blend sand into grass just above the beach.
                if (h >= beachHeight && h < beachHeight + 0.4f && slope <= 0.32f) c = Color.Lerp(sand, c, (h - beachHeight) / 0.4f);
                colors[k] = c;
            }
            mesh.colors = colors;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
