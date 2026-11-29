using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Procedural stylised island: a rounded hill with beaches, gentle terraces and
    /// cliffs, coloured by vertex colours (sand / grass / rock) for the Toon shader.
    /// Used for the prototype until hand-made islands exist.
    ///
    /// Two shapes:
    /// - Classic (<see cref="coreRadius"/> = 0): one wobbly dome of <see cref="radius"/> round the transform.
    /// - Extended (<see cref="coreRadius"/> &gt; 0): the classic island of radius coreRadius survives exactly in
    ///   its interior (so everything built on it stays put), and blends outward into a much bigger wilderness
    ///   of rolling hills and a highland, centred on <see cref="landCentre"/> with radius <see cref="radius"/>.
    ///   The render mesh can be split into chunks (children under <see cref="ChunkRootName"/>) so the camera
    ///   culls what it can't see; the collider stays one mesh on this object.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class IslandGenerator : MonoBehaviour
    {
        public int seed = 7;
        [Tooltip("Island radius. With a core, the radius of the whole extended land round landCentre.")]
        public float radius = 55f;
        public float peakHeight = 9f;
        [Tooltip("Height of the beach above sea level before grass starts.")]
        public float beachHeight = 1.1f;
        [Tooltip("Number of terrace steps on the hill (0 = smooth).")]
        public int terraces = 2;
        [Range(16, 512)] public int resolution = 120;

        [Header("Extended land (core radius 0 = classic single-hill island)")]
        [Tooltip("Radius of the classic island kept at the heart of the land (local origin). 0 = off.")]
        public float coreRadius = 0f;
        [Tooltip("Local XZ centre of the extended land (only used with a core).")]
        public Vector2 landCentre = Vector2.zero;
        [Tooltip("Render chunks per side (1 = one mesh). The collider is always the single full mesh.")]
        [Range(1, 16)] public int chunks = 1;
        [Tooltip("Height of the wilderness lowlands.")]
        public float wildBase = 3.5f;
        [Tooltip("Local XZ of the highland lobe's summit.")]
        public Vector2 highlandCentre = new Vector2(-50f, 100f);
        public float highlandHeight = 20f;
        public float highlandRadius = 48f;
        [Tooltip("Bearing (degrees, from +x towards +z, seen from landCentre) of the deepest bay in the coast.")]
        public float bayBearing = -68f;

        /// <summary>Name of the child holding the render chunks.</summary>
        public const string ChunkRootName = "Terrain Chunks";

        /// <summary>Half-size of the square mesh in island radii (the coast wobbles out to ~1.19 radii).</summary>
        private const float MeshHalfExtent = 1.5f;
        // Inside this fraction of the (old, wobbly) core radius the classic island is returned unchanged;
        // between it and CoreBlendEnd it blends into the wilderness.
        private const float CoreKeep = 0.72f, CoreBlendEnd = 1f;
        // How strongly the terrace steps shape the wilderness (1 = like the classic hill, 0 = smooth).
        private const float WildTerrace = 0.45f;
        // Rolling hills fade in this far (metres) from the core's centre.
        private const float HillsFrom = 70f, HillsFade = 45f;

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

        // ------------------------------------------------------------------ land shape queries

        /// <summary>Local XZ centre of the land (the origin for a classic island).</summary>
        public Vector2 LandCentreLocal => coreRadius > 0f ? landCentre : Vector2.zero;

        /// <summary>Radius of the land round <see cref="LandCentreLocal"/> (the coast wobbles out to ~1.2 of it).</summary>
        public float LandRadius => radius;

        /// <summary>World position of the land centre, at the transform's height.</summary>
        public Vector3 LandCentreWorld
        {
            get
            {
                Vector2 c = LandCentreLocal;
                return transform.TransformPoint(new Vector3(c.x, 0f, c.y));
            }
        }

        /// <summary>The child holding the render chunks, if the mesh is chunked.</summary>
        public Transform ChunkRoot => transform.Find(ChunkRootName);

        /// <summary>True for this island's own ground: the root object or one of its terrain chunks.</summary>
        public bool IsTerrainPart(Transform t)
        {
            if (t == null) return false;
            if (t == transform) return true;
            var p = t.parent;
            return p != null && p.parent == transform && p.name == ChunkRootName;
        }

        /// <summary>True if the collider belongs to this island's ground (not to something standing on it).</summary>
        public bool IsIslandCollider(Collider c) => c != null && IsTerrainPart(c.transform);

        // ------------------------------------------------------------------ generation

        [ContextMenu("Generate")]
        public void Generate()
        {
            var mesh = Build(out Mesh[] chunkMeshes);
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var col = GetComponent<MeshCollider>();
            if (col == null) col = gameObject.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;

            var mr = GetComponent<MeshRenderer>();
            var old = ChunkRoot;
            if (old != null)
            {
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }
            if (chunkMeshes == null)
            {
                mr.enabled = true;
                return;
            }

            // Chunked: the children draw, the root only collides.
            mr.enabled = false;
            var root = new GameObject(ChunkRootName).transform;
            root.SetParent(transform, false);
            root.gameObject.layer = gameObject.layer;
            for (int i = 0; i < chunkMeshes.Length; i++)
            {
                if (chunkMeshes[i] == null) continue;
                var go = new GameObject("Island Chunk " + i);
                go.layer = gameObject.layer;
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = chunkMeshes[i];
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mr.sharedMaterials;
                r.shadowCastingMode = mr.shadowCastingMode;
                r.receiveShadows = mr.receiveShadows;
            }
        }

        private void Awake()
        {
            var mf = GetComponent<MeshFilter>();
            if (mf.sharedMesh == null) Generate();
        }

        /// <summary>Island height (local) at a local XZ position.</summary>
        public float HeightAt(float x, float z)
        {
            if (coreRadius <= 0f) return LegacyHeight(x, z, radius);
            float core = CoreProfile(x, z, coreRadius, out float rrCore);
            if (rrCore < CoreKeep) return core; // the classic island, untouched
            float wild = WildHeight(x, z);
            float t = Mathf.SmoothStep(0f, 1f, (rrCore - CoreKeep) / (CoreBlendEnd - CoreKeep));
            return EdgeDrop(x, z, Mathf.Lerp(core, wild, t), LandCentreLocal, radius * MeshHalfExtent);
        }

        /// <summary>
        /// Height the classic island (radius = coreRadius, or radius without a core) would have here, sea and
        /// shelf included. Lets builders keep decisions they made on the old island.
        /// </summary>
        public float CoreHeightAt(float x, float z) => LegacyHeight(x, z, coreRadius > 0f ? coreRadius : radius);

        /// <summary>The classic island of radius R round the local origin (sea, shelf and mesh-edge drop included).</summary>
        private float LegacyHeight(float x, float z, float R)
        {
            float h = CoreProfile(x, z, R, out float rr);
            // Past the shelf the seabed keeps falling, so the shallow-water colour fades out smoothly
            // instead of stopping in a hard square at the edge of the island mesh.
            if (rr >= 1.15f) return EdgeDrop(x, z, -5.1f - Mathf.Min((rr - 1.15f) * 90f, 30f), Vector2.zero, R * MeshHalfExtent);
            // Below the coast: shelve down under the water.
            h -= Mathf.Clamp01((rr - 0.92f) / 0.23f) * (beachHeight + 4f);
            return EdgeDrop(x, z, h, Vector2.zero, R * MeshHalfExtent);
        }

        /// <summary>The classic hill (dome, noise, terraces) of radius R, before the coastal shelve.</summary>
        private float CoreProfile(float x, float z, float R, out float rr)
        {
            float r = Mathf.Sqrt(x * x + z * z) / R;
            float ang = Mathf.Atan2(z, x);
            // Wobbly coastline.
            float coast = 1f + 0.12f * Mathf.Sin(ang * 3f + seed) + 0.07f * Mathf.Sin(ang * 7f + seed * 1.7f);
            rr = r / coast;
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
            return h;
        }

        /// <summary>Coast radius factor of the extended land at a bearing (radians) from its centre.</summary>
        private float WildCoast(float ang)
        {
            // The two big wobbles both dip at the bay bearing; two small ones break up the outline.
            float d = ang - bayBearing * Mathf.Deg2Rad;
            return 1f - 0.12f * Mathf.Cos(3f * d) - 0.07f * Mathf.Cos(7f * d)
                      + 0.035f * Mathf.Sin(11f * ang + 1.3f) + 0.02f * Mathf.Sin(17f * ang + 4.1f);
        }

        /// <summary>The wilderness: low rolling ground, ridged hills away from the core, a highland lobe, beaches and a shelf.</summary>
        private float WildHeight(float x, float z)
        {
            float dx = x - landCentre.x, dz = z - landCentre.y;
            float r = Mathf.Sqrt(dx * dx + dz * dz) / radius;
            float rr = r / WildCoast(Mathf.Atan2(dz, dx));
            // Same seabed slope per metre as the classic island (90 per radius of 55 m).
            if (rr >= 1.15f) return -5.1f - Mathf.Min((rr - 1.15f) * radius * (90f / 55f), 30f);

            float inland = Mathf.SmoothStep(0f, 1f, (1f - rr) / 0.22f); // 0 at the coast, 1 a little inland
            float deep = Mathf.SmoothStep(0f, 1f, (1f - rr) / 0.4f);    // hills stay off the beaches
            float n = Mathf.PerlinNoise(x * 0.035f + seed * 13.1f, z * 0.035f + seed * 7.7f) - 0.5f;
            float h = (wildBase + n * 2.5f) * inland;

            float fromCore = Mathf.Sqrt(x * x + z * z);
            float fade = Mathf.SmoothStep(0f, 1f, (fromCore - HillsFrom) / HillsFade) * deep;
            if (fade > 0f)
            {
                // Rounded ridges (a smoothstep on ridged noise), taller in some regions than others.
                float p = Mathf.PerlinNoise(x * 0.012f + seed * 5.3f + 100f, z * 0.012f - seed * 2.9f + 100f);
                float ridge = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(2f * p - 1f));
                float amp = Mathf.Lerp(6f, 14f, Mathf.PerlinNoise(x * 0.004f + 31.7f, z * 0.004f + 57.3f));
                float hx = x - highlandCentre.x, hz = z - highlandCentre.y;
                float lobe = Mathf.Exp(-(hx * hx + hz * hz) / (2f * highlandRadius * highlandRadius));
                h += fade * (ridge * amp * (1f - 0.4f * lobe) + lobe * highlandHeight);
            }

            // Softened terrace steps, so even the highland has walkable shelves.
            if (terraces > 0 && h > beachHeight + 0.5f)
            {
                float step = (peakHeight + 2f) / (terraces + 1);
                float level = (h - beachHeight) / step;
                float fl = Mathf.Floor(level);
                float shaped = fl + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((level - fl - 0.5f) / 0.5f));
                h = Mathf.Lerp(h, beachHeight + shaped * step, WildTerrace);
            }

            // Beach, then the shelf under the water.
            h -= Mathf.Clamp01((rr - 0.92f) / 0.23f) * (beachHeight + 4f);
            return h;
        }

        /// <summary>
        /// Near the square edge of the generated mesh the seabed always drops deep, so the mesh border
        /// never shows as a straight seam in the shallow-water colour where the coast bulges close to it.
        /// </summary>
        private static float EdgeDrop(float x, float z, float h, Vector2 centre, float half)
        {
            float e = Mathf.Max(Mathf.Abs(x - centre.x), Mathf.Abs(z - centre.y)) / half;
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

        /// <summary>
        /// Builds the full mesh (centred on the land centre) and, when chunked, one mesh per chunk with the same
        /// vertices, normals and colours (so the seams match). Chunks lying wholly deeper than 20 m are skipped.
        /// </summary>
        private Mesh Build(out Mesh[] chunkMeshes)
        {
            int n = resolution;
            float size = radius * MeshHalfExtent * 2f;
            float half = size * 0.5f;
            Vector2 centre = LandCentreLocal;
            var verts = new Vector3[(n + 1) * (n + 1)];
            var colors = new Color[verts.Length];
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    float x = centre.x - half + size * i / n;
                    float z = centre.y - half + size * j / n;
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

            chunkMeshes = null;
            int cs = Mathf.Clamp(chunks, 1, 16);
            if (cs <= 1) return mesh;

            chunkMeshes = new Mesh[cs * cs];
            for (int cj = 0; cj < cs; cj++)
                for (int ci = 0; ci < cs; ci++)
                {
                    int i0 = n * ci / cs, i1 = n * (ci + 1) / cs;
                    int j0 = n * cj / cs, j1 = n * (cj + 1) / cs;
                    if (i1 <= i0 || j1 <= j0) continue;
                    bool any = false;
                    for (int j = j0; j <= j1 && !any; j++)
                        for (int i = i0; i <= i1; i++)
                            if (verts[j * (n + 1) + i].y > -20f) { any = true; break; }
                    if (!any) continue; // deep sea floor only: nothing to see

                    int w = i1 - i0 + 1, hgt = j1 - j0 + 1;
                    var cv = new Vector3[w * hgt];
                    var cn = new Vector3[cv.Length];
                    var cc = new Color[cv.Length];
                    for (int j = 0; j < hgt; j++)
                        for (int i = 0; i < w; i++)
                        {
                            int src = (j0 + j) * (n + 1) + (i0 + i);
                            cv[j * w + i] = verts[src];
                            cn[j * w + i] = normals[src];
                            cc[j * w + i] = colors[src];
                        }
                    var ct = new int[(w - 1) * (hgt - 1) * 6];
                    int q = 0;
                    for (int j = 0; j < hgt - 1; j++)
                        for (int i = 0; i < w - 1; i++)
                        {
                            int a = j * w + i, b = a + 1, c = a + w, d = c + 1;
                            ct[q++] = a; ct[q++] = c; ct[q++] = b;
                            ct[q++] = b; ct[q++] = c; ct[q++] = d;
                        }
                    var cm = new Mesh { name = "Island_" + seed + "_Chunk_" + ci + "_" + cj };
                    if (cv.Length > 65000) cm.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    cm.vertices = cv;
                    cm.normals = cn;
                    cm.colors = cc;
                    cm.triangles = ct;
                    cm.RecalculateBounds();
                    chunkMeshes[cj * cs + ci] = cm;
                }
            return mesh;
        }
    }
}
