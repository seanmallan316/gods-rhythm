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
        public float peakHeight = 9f;
        [Tooltip("Height of the beach above sea level before grass starts.")]
        public float beachHeight = 1.1f;
        [Tooltip("Number of terrace steps on the hill (0 = smooth).")]
        public int terraces = 2;
        [Range(16, 256)] public int resolution = 120;

        /// <summary>Half-size of the square mesh in island radii (the coast wobbles out to ~1.19 radii).</summary>
        private const float MeshHalfExtent = 1.5f;
        public Color sand = new Color(0.97f, 0.85f, 0.60f);
        public Color sandWet = new Color(0.78f, 0.66f, 0.47f);
        public Color grass = new Color(0.36f, 0.68f, 0.25f);
        public Color grassDark = new Color(0.19f, 0.48f, 0.24f);
        public Color grassSun = new Color(0.58f, 0.76f, 0.26f);
        public Color rock = new Color(0.60f, 0.54f, 0.50f);
        public Color rockDark = new Color(0.44f, 0.40f, 0.42f);
        public Color path = new Color(0.80f, 0.66f, 0.46f);
        [Tooltip("Dirt paths, as a polyline of local XZ points. Segments join consecutive points; NaN breaks the line.")]
        public Vector2[] pathPoints = new Vector2[0];
        public float pathWidth = 1.6f;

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
            // Past the shelf the seabed keeps falling, so the shallow-water colour fades out smoothly
            // instead of stopping in a hard square at the edge of the island mesh.
            if (rr >= 1.15f) return EdgeDrop(x, z, -5.1f - Mathf.Min((rr - 1.15f) * 90f, 30f));
            // Smooth dome that dips below the sea past the coast.
            float dome = Mathf.Clamp01(1f - rr * rr);
            dome = Mathf.Pow(dome, 0.9f);
            float n = Mathf.PerlinNoise(x * 0.035f + seed * 13.1f, z * 0.035f + seed * 7.7f) - 0.5f;
            float h = dome * peakHeight + n * 2.5f * dome;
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
            return EdgeDrop(x, z, h);
        }

        /// <summary>
        /// Near the square edge of the generated mesh the seabed always drops deep, so the mesh border
        /// never shows as a straight seam in the shallow-water colour where the coast bulges close to it.
        /// </summary>
        private float EdgeDrop(float x, float z, float h)
        {
            float half = radius * MeshHalfExtent;
            float e = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) / half;
            if (e <= 0.88f) return h; // the widest coast plus its shelf ends before this
            return Mathf.Min(h, Mathf.Lerp(h, -35f, Mathf.SmoothStep(0f, 1f, (e - 0.88f) / 0.12f)));
        }

        /// <summary>Ground colour at a surface point (also used to tint grass scattered on it).</summary>
        public Color ColourAt(Vector3 p, Vector3 normal)
        {
            float h = p.y;
            float slope = 1f - normal.y;
            // Two scales of meadow variation: broad sunny / shady fields, then finer patches.
            float broad = Mathf.PerlinNoise(p.x * 0.028f + seed * 3.1f, p.z * 0.028f - seed);
            float fine = Mathf.PerlinNoise(p.x * 0.16f + seed, p.z * 0.16f);
            Color meadow = Color.Lerp(grassDark, grass, Mathf.SmoothStep(0.2f, 0.75f, broad));
            meadow = Color.Lerp(meadow, grassSun, Mathf.SmoothStep(0.62f, 0.9f, broad * 0.7f + fine * 0.45f) * 0.8f);
            meadow *= 0.94f + fine * 0.12f;

            // Cliffs: layered strata, darker in the cracks between layers.
            float strata = Mathf.PerlinNoise(h * 0.9f + seed, (p.x + p.z) * 0.05f);
            Color cliff = Color.Lerp(rockDark, rock, Mathf.SmoothStep(0.25f, 0.7f, strata));
            cliff *= 0.92f + 0.16f * Mathf.Repeat(h * 1.3f, 1f) * 0.6f;

            Color c;
            float cliffT = Mathf.SmoothStep(0.24f, 0.36f, slope);
            if (h < beachHeight)
            {
                // Wet, darker sand at the waterline; dry pale sand higher up.
                float dry = Mathf.SmoothStep(-0.4f, beachHeight * 0.8f, h);
                c = Color.Lerp(sandWet, sand, dry) * (0.97f + fine * 0.06f);
                c = Color.Lerp(c, cliff, cliffT * 0.6f);
            }
            else
            {
                c = Color.Lerp(meadow, cliff, cliffT);
                // Sand blends into grass just above the beach (with a ragged edge).
                float edge = beachHeight + 0.35f + (fine - 0.5f) * 0.4f;
                if (h < edge) c = Color.Lerp(sand, c, Mathf.SmoothStep(beachHeight, edge, h));
            }

            // Dirt paths (worn into the grass, never on cliffs).
            float pd = PathDistance(new Vector2(p.x, p.z));
            if (pd < pathWidth * 1.6f && h >= beachHeight - 0.2f)
            {
                float ragged = pathWidth * (0.8f + 0.4f * Mathf.PerlinNoise(p.x * 0.4f, p.z * 0.4f));
                float tPath = 1f - Mathf.SmoothStep(ragged * 0.55f, ragged, pd);
                c = Color.Lerp(c, path * (0.95f + fine * 0.1f), tPath * (1f - cliffT));
            }
            c.a = 1f;
            return c;
        }

        /// <summary>Distance (local XZ) to the nearest path segment, or +inf.</summary>
        public float PathDistance(Vector2 q)
        {
            float best = float.PositiveInfinity;
            if (pathPoints == null) return best;
            for (int i = 0; i + 1 < pathPoints.Length; i++)
            {
                Vector2 a = pathPoints[i], b = pathPoints[i + 1];
                if (float.IsNaN(a.x) || float.IsNaN(b.x)) continue;
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
            }
            return best;
        }

        private Mesh Build()
        {
            int n = resolution;
            float size = radius * MeshHalfExtent * 2f;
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
                colors[k] = ColourAt(verts[k], normals[k]);
            mesh.colors = colors;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
