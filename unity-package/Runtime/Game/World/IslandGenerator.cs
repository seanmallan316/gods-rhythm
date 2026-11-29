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

        [Header("Wilderness dressing (extended land only; set by the scene builder before Generate)")]
        [Tooltip("Terrace strength far out in the wilderness: it blends from the near value (0.45) over 86-118 m from the core centre.")]
        [Range(0f, 1f)] public float wildTerraceFar = WildTerrace;
        [Tooltip("Woods: x, z (local), radius, density 0..1. Darker forest floor; WildForest() reports them.")]
        public Vector4[] wildWoods = new Vector4[0];
        [Tooltip("Painted ground: x, z, radius, kind (0 heather moor, 1 bare earth, 2 flowery meadow).")]
        public Vector4[] wildPaint = new Vector4[0];
        [Tooltip("Levelled ground: x, z, radius, height. Flat inside 55% of the radius, blending out to the edge.")]
        public Vector4[] wildLevels = new Vector4[0];
        [Tooltip("Dug ground (stream beds, pools): x, z, radius, depth. Overlapping digs don't add up.")]
        public Vector4[] wildDigs = new Vector4[0];
        [Tooltip("Worn earth tracks, a polyline of local XZ points (NaN breaks the line). Only painted beyond the core.")]
        public Vector2[] wildTracks = new Vector2[0];
        public float wildTrackWidth = 2f;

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
        // The terrace strength blends to wildTerraceFar between these distances (metres) from the core's centre. It starts
        // beyond the corners of the old island's ground-cover square (60.5 m * sqrt 2), so nothing scattered there moves.
        private const float TerraceFadeFrom = 86f, TerraceFadeTo = 118f;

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

            // Softened terrace steps, so even the highland has walkable shelves (fading further out, where the
            // rings would read as contour lines across the open slopes).
            if (terraces > 0 && h > beachHeight + 0.5f)
            {
                float step = (peakHeight + 2f) / (terraces + 1);
                float level = (h - beachHeight) / step;
                float fl = Mathf.Floor(level);
                float shaped = fl + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((level - fl - 0.5f) / 0.5f));
                float strength = Mathf.Lerp(WildTerrace, wildTerraceFar, Smooth01(TerraceFadeFrom, TerraceFadeTo, fromCore));
                h = Mathf.Lerp(h, beachHeight + shaped * step, strength);
            }

            // Levelled and dug places (the builder's plateaus, sunken floors, stream beds and pools).
            h = ApplyStamps(x, z, h);

            // Beach, then the shelf under the water.
            h -= Mathf.Clamp01((rr - 0.92f) / 0.23f) * (beachHeight + 4f);
            return h;
        }

        /// <summary>The wilderness's levelled places (blended in) and dug beds (the deepest dig wins, so overlaps don't add up).</summary>
        private float ApplyStamps(float x, float z, float h)
        {
            if (wildLevels != null)
                for (int i = 0; i < wildLevels.Length; i++)
                {
                    Vector4 s = wildLevels[i];
                    float dx = x - s.x, dz = z - s.y, r = s.z;
                    float d2 = dx * dx + dz * dz;
                    if (r <= 0f || d2 >= r * r) continue;
                    float w = 1f - Smooth01(r * 0.55f, r, Mathf.Sqrt(d2));
                    h = Mathf.Lerp(h, s.w, w);
                }
            if (wildDigs != null && wildDigs.Length > 0)
            {
                float dig = 0f;
                for (int i = 0; i < wildDigs.Length; i++)
                {
                    Vector4 s = wildDigs[i];
                    float dx = x - s.x, dz = z - s.y, r = s.z;
                    float d2 = dx * dx + dz * dz;
                    if (r <= 0f || d2 >= r * r) continue;
                    float w = 1f - Smooth01(r * 0.3f, r, Mathf.Sqrt(d2));
                    dig = Mathf.Max(dig, s.w * w);
                }
                h -= dig;
            }
            return h;
        }

        /// <summary>GLSL-style smoothstep: 0 below e0, 1 above e1, smooth between.</summary>
        private static float Smooth01(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / Mathf.Max(e1 - e0, 1e-5f));
            return t * t * (3f - 2f * t);
        }

        // ------------------------------------------------------------------ wilderness queries (extended land)

        /// <summary>0 on the old island (the core), rising to 1 a little beyond its coast: how much the wilderness palette applies.</summary>
        public float WildBlend(float x, float z)
        {
            if (coreRadius <= 0f) return 0f;
            return Smooth01(coreRadius, coreRadius * 1.35f, Mathf.Sqrt(x * x + z * z));
        }

        /// <summary>How wooded the ground is here (0 open, 1 deep forest): the builder's woods plus small noise groves, never on the core.</summary>
        public float WildForest(float x, float z)
        {
            float wb = WildBlend(x, z);
            return wb > 0f ? WildForestRaw(x, z) * wb : 0f;
        }

        private float WildForestRaw(float x, float z)
        {
            float f = 0f;
            float edge = (Mathf.PerlinNoise(x * 0.06f + 17.3f, z * 0.06f - 9.2f) - 0.5f) * 0.36f; // ragged wood edges
            if (wildWoods != null)
                for (int i = 0; i < wildWoods.Length; i++)
                {
                    Vector4 s = wildWoods[i];
                    float r = s.z * (1f + edge);
                    float dx = x - s.x, dz = z - s.y;
                    float d2 = dx * dx + dz * dz;
                    if (r <= 0f || d2 >= r * r) continue;
                    f = Mathf.Max(f, s.w * (1f - Smooth01(r * 0.55f, r, Mathf.Sqrt(d2))));
                }
            // Small groves where a slow noise is high, open meadows between.
            float grove = Mathf.PerlinNoise(x * 0.022f + 13.3f, z * 0.022f - 4.1f);
            f = Mathf.Max(f, Smooth01(0.6f, 0.78f, grove) * 0.6f);
            // Meadows, bare ground and (partly) heather moors stay open.
            f *= 1f - Mathf.Max(WildPaintWeight(x, z, 1), WildPaintWeight(x, z, 2));
            f *= 1f - 0.6f * WildPaintWeight(x, z, 0);
            return Mathf.Clamp01(f);
        }

        /// <summary>How strongly a painted ground kind (0 heather, 1 bare earth, 2 flowery meadow) covers this point (0..1).</summary>
        public float WildPaintWeight(float x, float z, int kind)
        {
            if (wildPaint == null || wildPaint.Length == 0) return 0f;
            float w = 0f;
            for (int i = 0; i < wildPaint.Length; i++)
            {
                Vector4 s = wildPaint[i];
                if (Mathf.RoundToInt(s.w) != kind) continue;
                float dx = x - s.x, dz = z - s.y, r = s.z;
                float d2 = dx * dx + dz * dz;
                if (r <= 0f || d2 >= r * r) continue;
                w = Mathf.Max(w, 1f - Smooth01(r * 0.5f, r, Mathf.Sqrt(d2)));
            }
            return w;
        }

        /// <summary>Distance (local XZ) to the nearest wilderness track, or +inf.</summary>
        public float TrackDistance(Vector2 q) => PolylineDistance(wildTracks, q);

        /// <summary>
        /// Distance from the land centre over the coast radius at that bearing: about 0.93 at the waterline of an extended
        /// land, 0.92-1.15 the beach and shelf. (A classic island: distance over the radius.)
        /// </summary>
        public float CoastFraction(float x, float z)
        {
            Vector2 c = LandCentreLocal;
            float dx = x - c.x, dz = z - c.y;
            float r = Mathf.Sqrt(dx * dx + dz * dz) / Mathf.Max(radius, 1e-3f);
            return coreRadius > 0f ? r / WildCoast(Mathf.Atan2(dz, dx)) : r;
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

            // The wilderness beyond the old island has its own palette (the core above stays exactly as it was).
            float wild = WildBlend(p.x, p.z);
            if (wild > 0f)
            {
                c = Color.Lerp(c, WildColour(p, slope, broad, fine), wild);
                c.a = 1f;
            }
            return c;
        }

        /// <summary>
        /// Wilderness ground: deep, varied meadow greens with wildflower patches, a dark forest floor under the woods,
        /// heather moors and bare earth where the builder painted them, mossy rock on the steep slopes, sand only in the
        /// beach band, and worn earth on the paths and tracks.
        /// </summary>
        private Color WildColour(Vector3 p, float slope, float broad, float fine)
        {
            float h = p.y;
            Color c = WildMeadow(p.x, p.z, broad, fine);

            // Rock: layered strata, mossy except on the steepest faces.
            float strata = Mathf.PerlinNoise(h * 0.9f + seed, (p.x + p.z) * 0.05f);
            Color stone = Color.Lerp(rockDark, rock, Smooth01(0.25f, 0.7f, strata));
            Color moss = Color.Lerp(new Color(0.20f, 0.34f, 0.14f), new Color(0.32f, 0.42f, 0.20f), fine);
            stone = Color.Lerp(stone, moss, 0.65f * (1f - Smooth01(0.30f, 0.55f, slope)));
            c = Color.Lerp(c, stone, Smooth01(0.17f, 0.40f, slope));

            // Sand only in the beach band: wet at the waterline, a ragged edge up into the grass.
            float edge = beachHeight + 0.45f + (fine - 0.5f) * 0.5f;
            if (h < edge)
            {
                float dry = Smooth01(-0.5f, beachHeight * 0.9f, h);
                Color sandC = Color.Lerp(sandWet, sand, dry) * (0.96f + fine * 0.06f);
                sandC = Color.Lerp(sandC, stone, Smooth01(0.2f, 0.4f, slope) * 0.6f);
                c = Color.Lerp(sandC, c, Smooth01(beachHeight - 0.15f, edge, h));
            }

            // Paths and tracks: worn earth.
            float worn = 0f;
            float pd = PathDistance(new Vector2(p.x, p.z));
            if (pd < pathWidth * 1.6f)
            {
                float ragged = pathWidth * (0.8f + 0.4f * Mathf.PerlinNoise(p.x * 0.4f, p.z * 0.4f));
                worn = 1f - Smooth01(ragged * 0.5f, ragged, pd);
            }
            if (wildTracks != null && wildTracks.Length > 1)
            {
                float td = TrackDistance(new Vector2(p.x, p.z));
                if (td < wildTrackWidth * 1.6f)
                {
                    float ragged = wildTrackWidth * (0.75f + 0.5f * Mathf.PerlinNoise(p.x * 0.35f + 7f, p.z * 0.35f - 3f));
                    worn = Mathf.Max(worn, 1f - Smooth01(ragged * 0.4f, ragged, td));
                }
            }
            if (worn > 0f && h >= beachHeight - 0.2f)
            {
                Color earth = Color.Lerp(new Color(0.40f, 0.30f, 0.19f), new Color(0.53f, 0.42f, 0.28f), fine);
                c = Color.Lerp(c, earth, worn * (1f - Smooth01(0.25f, 0.4f, slope)));
            }
            c.a = 1f;
            return c;
        }

        /// <summary>The wilderness's grassy ground colour (before rock, sand and paths).</summary>
        private Color WildMeadow(float x, float z, float broad, float fine)
        {
            Color deep = new Color(0.19f, 0.42f, 0.14f), lush = new Color(0.29f, 0.56f, 0.19f), sunny = new Color(0.45f, 0.65f, 0.22f);
            float mid = Mathf.PerlinNoise(x * 0.07f + 31f, z * 0.07f - 17f);
            Color c = Color.Lerp(deep, lush, Smooth01(0.2f, 0.65f, broad * 0.7f + mid * 0.3f));
            c = Color.Lerp(c, sunny, Smooth01(0.55f, 0.85f, broad * 0.55f + mid * 0.45f) * 0.75f);
            c *= 0.92f + 0.16f * fine;

            // Wildflower patches tint the meadow (the flowers themselves are scattered by the builder).
            float bloom = Mathf.PerlinNoise(x * 0.11f + 5f, z * 0.11f + 9f) + WildPaintWeight(x, z, 2) * 0.25f;
            if (bloom > 0.62f)
            {
                float pick = Mathf.PerlinNoise(x * 0.03f + 50f, z * 0.03f - 20f);
                Color tint = pick < 0.4f ? new Color(0.58f, 0.62f, 0.22f) : pick < 0.65f ? new Color(0.55f, 0.46f, 0.50f) : new Color(0.60f, 0.68f, 0.52f);
                c = Color.Lerp(c, tint, Smooth01(0.62f, 0.85f, bloom) * 0.3f);
            }

            // Forest floor under the woods: dark moss with patches of leaf litter.
            float forest = WildForestRaw(x, z);
            if (forest > 0f)
            {
                Color floor = Color.Lerp(new Color(0.12f, 0.25f, 0.09f), new Color(0.25f, 0.21f, 0.12f), Smooth01(0.55f, 0.85f, fine));
                c = Color.Lerp(c, floor, forest * 0.85f);
            }

            // Painted ground: heather moor, bare earth.
            float heath = WildPaintWeight(x, z, 0);
            if (heath > 0f)
            {
                float fleck = Mathf.PerlinNoise(x * 0.3f + 3f, z * 0.3f + 8f);
                Color moor = Color.Lerp(new Color(0.29f, 0.32f, 0.18f), new Color(0.42f, 0.27f, 0.40f), Smooth01(0.5f, 0.78f, fleck));
                c = Color.Lerp(c, moor, heath * 0.8f);
            }
            float earth = WildPaintWeight(x, z, 1);
            if (earth > 0f)
                c = Color.Lerp(c, Color.Lerp(new Color(0.36f, 0.30f, 0.20f), new Color(0.28f, 0.36f, 0.18f), fine), earth * 0.75f);
            c.a = 1f;
            return c;
        }

        /// <summary>Distance (local XZ) to the nearest path segment, or +inf.</summary>
        public float PathDistance(Vector2 q) => PolylineDistance(pathPoints, q);

        private static float PolylineDistance(Vector2[] pts, Vector2 q)
        {
            float best = float.PositiveInfinity;
            if (pts == null) return best;
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1];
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
