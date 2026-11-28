using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Game-feel effects from a few pooled particle systems: dust puffs, impact sparks, shockwave rings,
    /// rising song notes and colour bursts. Each system is emitted into by hand (EmitParams), so one
    /// system serves every position, colour and size and nothing is allocated during play.
    /// The scene builder assigns the materials and meshes; everything else is configured here.
    /// </summary>
    public sealed class GameFX : MonoBehaviour
    {
        public static GameFX Instance { get; private set; }

        [Tooltip("Additive glow material (HelixGlow). A soft dot texture is generated for it at runtime.")]
        public Material glowMaterial;
        [Tooltip("Toon material that takes its colour from the particle colour (vertex colour on).")]
        public Material puffMaterial;
        public Mesh puffMesh;
        public Mesh petalMesh;

        private ParticleSystem _sparks, _motes, _puffs;
        private Material _glowDot;
        // Colour bursts: one petal system per colour, each with its own tinted material. (Taking the colour
        // from the particle through vertex colour rendered black on mesh particles; a material colour works.)
        private readonly System.Collections.Generic.Dictionary<Color32, ParticleSystem> _petals = new System.Collections.Generic.Dictionary<Color32, ParticleSystem>();

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            if (glowMaterial != null)
            {
                _glowDot = new Material(glowMaterial) { name = "FX Glow Dot" };
                var dot = SoftDot(64);
                if (_glowDot.HasProperty("_BaseMap")) _glowDot.SetTexture("_BaseMap", dot);
                _glowDot.mainTexture = dot;
            }
            _sparks = MakeSystem("FX Sparks", _glowDot, null, gravity: 1.4f, drag: 0.6f, maxParticles: 600);
            _motes = MakeSystem("FX Motes", _glowDot, null, gravity: -0.04f, drag: 2.2f, maxParticles: 800);
            _puffs = MakeSystem("FX Puffs", Tinted(new Color(0.88f, 0.82f, 0.70f)), puffMesh, gravity: -0.06f, drag: 3f, maxParticles: 300, grow: true);
        }

        private Material Tinted(Color c)
        {
            if (puffMaterial == null) return null;
            var m = new Material(puffMaterial) { name = "FX Tint " + ColorUtility.ToHtmlStringRGB(c) };
            if (m.HasProperty("_UseVertexColor")) m.SetFloat("_UseVertexColor", 0f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_ShadeColor")) m.SetColor("_ShadeColor", Color.Lerp(c * 0.72f, new Color(0.45f, 0.45f, 0.65f), 0.25f));
            return m;
        }

        private ParticleSystem PetalsFor(Color c)
        {
            Color32 key = c;
            if (_petals.TryGetValue(key, out var ps)) return ps;
            ps = MakeSystem("FX Petals " + ColorUtility.ToHtmlStringRGB(c), Tinted(c), petalMesh != null ? petalMesh : puffMesh,
                gravity: 0.35f, drag: 1.4f, maxParticles: 160, spin: true);
            _petals[key] = ps;
            return ps;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------ effects

        /// <summary>Soft dust puffs kicked up at the feet (jump, land, roll, sprint).</summary>
        public static void Dust(Vector3 at, int count, float size = 0.35f, float spread = 1.2f)
        {
            var fx = Instance;
            if (fx == null || fx._puffs == null) return;
            var col = Color.white; // tint comes from the puff material
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                // Puffs are opaque toon blobs (mesh radius 1), so they stay small and fly apart into a ring:
                // packed together they merge into one lump.
                var p = new ParticleSystem.EmitParams
                {
                    position = at + dir * Random.Range(0.2f, 0.4f) + Vector3.up * 0.06f,
                    velocity = dir * Random.Range(1.4f, 2.4f) * spread + Vector3.up * Random.Range(0.3f, 0.8f),
                    startSize = size * 0.42f * Random.Range(0.7f, 1.2f),
                    startLifetime = Random.Range(0.45f, 0.8f),
                    startColor = col * Random.Range(0.92f, 1.05f),
                    rotation3D = new Vector3(Random.value * 360f, Random.value * 360f, Random.value * 360f),
                };
                fx._puffs.Emit(p, 1);
            }
        }

        /// <summary>A burst of hot sparks at an impact, flung away from the attacker.</summary>
        public static void Sparks(Vector3 at, Vector3 awayFrom, Color color, int count = 16, float speed = 6f)
        {
            var fx = Instance;
            if (fx == null || fx._sparks == null) return;
            Vector3 away = at - awayFrom; away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
            for (int i = 0; i < count; i++)
            {
                var dir = (away + Random.insideUnitSphere * 0.9f + Vector3.up * 0.4f).normalized;
                var p = new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = dir * speed * Random.Range(0.4f, 1.1f),
                    startSize = Random.Range(0.06f, 0.16f),
                    startLifetime = Random.Range(0.2f, 0.45f),
                    startColor = color * Random.Range(1.2f, 2.2f),
                };
                fx._sparks.Emit(p, 1);
            }
            // A bright core flash.
            fx._sparks.Emit(new ParticleSystem.EmitParams { position = at, velocity = Vector3.zero, startSize = 0.9f, startLifetime = 0.09f, startColor = color * 2.5f }, 1);
        }

        /// <summary>A ring of light rolling outwards over the ground (restore, song learned, parry).</summary>
        public static void Ring(Vector3 at, Color color, float speed = 6f, int count = 56, float size = 0.42f)
        {
            var fx = Instance;
            if (fx == null || fx._motes == null) return;
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var p = new ParticleSystem.EmitParams
                {
                    position = at + dir * 0.3f + Vector3.up * 0.25f,
                    velocity = dir * speed * Random.Range(0.92f, 1.08f) + Vector3.up * Random.Range(0.1f, 0.5f),
                    startSize = Mathf.Max(size, 0.42f) * Random.Range(0.8f, 1.3f),
                    startLifetime = Random.Range(1.3f, 1.9f),
                    startColor = color * 1.4f,
                };
                fx._motes.Emit(p, 1);
            }
        }

        /// <summary>Glowing motes rising from a played note, in the note's colour.</summary>
        public static void Notes(Vector3 at, Color color, int count = 8)
        {
            var fx = Instance;
            if (fx == null || fx._motes == null) return;
            for (int i = 0; i < count; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.15f,
                    velocity = new Vector3(Random.Range(-0.9f, 0.9f), Random.Range(1.4f, 2.8f), Random.Range(-0.9f, 0.9f)),
                    startSize = Random.Range(0.16f, 0.32f),
                    startLifetime = Random.Range(1.0f, 1.8f),
                    startColor = color * 1.45f, // brighter clips to white and loses the note's colour
                };
                fx._motes.Emit(p, 1);
            }
        }

        /// <summary>A joyful burst of colour (a husk freed): petals in the Helix colours plus rising light.</summary>
        public static void ColourBurst(Vector3 at, Color[] palette, int count = 40)
        {
            var fx = Instance;
            if (fx == null || fx.puffMaterial == null || palette == null || palette.Length == 0) return;
            for (int i = 0; i < count; i++)
            {
                var dir = (Random.onUnitSphere + Vector3.up * 1.2f).normalized;
                var c = palette[i % palette.Length];
                var p = new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.3f,
                    velocity = dir * Random.Range(2.5f, 5.5f),
                    startSize3D = new Vector3(Random.Range(0.08f, 0.14f), 0.015f, Random.Range(0.06f, 0.1f)),
                    startLifetime = Random.Range(1.4f, 2.4f),
                    startColor = Color.white,
                    rotation3D = new Vector3(Random.value * 360f, Random.value * 360f, Random.value * 360f),
                };
                fx.PetalsFor(c).Emit(p, 1);
            }
            for (int i = 0; i < palette.Length; i++) Notes(at + Vector3.up * 0.4f, palette[i], 6);
        }

        // ------------------------------------------------------------ setup

        private ParticleSystem MakeSystem(string name, Material mat, Mesh mesh, float gravity, float drag, int maxParticles, bool grow = false, bool spin = false)
        {
            if (mat == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = maxParticles;
            // Per-axis sizes only for the flat petals; with it on, a uniform EmitParams.startSize scales
            // just one axis and puffs came out a metre wide.
            main.startSize3D = spin;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.drag = drag; limit.multiplyDragByParticleSize = false;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, grow
                ? new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f))
                : new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 0.8f), new Keyframe(1f, 0f)));
            if (spin)
            {
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
                rot.x = new ParticleSystem.MinMaxCurve(-6f, 6f); rot.y = new ParticleSystem.MinMaxCurve(-4f, 4f); rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
                var noise = ps.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.8f;
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (mesh != null)
            {
                r.renderMode = ParticleSystemRenderMode.Mesh;
                r.mesh = mesh;
                r.alignment = ParticleSystemRenderSpace.World;
                // GPU-instanced mesh particles never hand the particle colour to the Toon shader's vertex colour
                // (the puffs drew black); the CPU path writes it into the COLOR stream.
                r.enableGPUInstancing = false;
            }
            else r.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();
            return ps;
        }

        /// <summary>A round, soft-edged dot (additive billboards would otherwise be hard squares).</summary>
        private static Texture2D SoftDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "FX Soft Dot", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    float core = Mathf.Clamp01(1f - d * 2.2f);
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a * 0.85f + core));
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>The four Helix base colours (for colour bursts).</summary>
        public static Color[] HelixPalette()
        {
            var bases = GodsRhythm.Core.Music.Bases.All;
            var cols = new Color[bases.Length];
            for (int i = 0; i < bases.Length; i++)
            {
                var (r, g, b) = GodsRhythm.Core.Music.Bases.Color(bases[i]);
                cols[i] = new Color(r, g, b);
            }
            return cols;
        }
    }
}
