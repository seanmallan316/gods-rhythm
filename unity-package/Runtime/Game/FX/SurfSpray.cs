using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Shared, pooled surf spray: bursts of white droplets and soft billowing mist where waves crash on
    /// rocks. Two world-space particle systems (one for droplets, one for mist) that only ever Emit, so the
    /// particles are pooled by the systems themselves. Both drift with the wind. A soft, quiet crash
    /// (the existing splash sound) is played for bursts near the camera, throttled so the shared sound
    /// pool isn't flooded.
    /// Materials: a transparent, vertex-coloured URP Particles/Unlit material; textures are made at runtime.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SurfSpray : MonoBehaviour
    {
        public static SurfSpray Instance { get; private set; }

        [Tooltip("Transparent material that multiplies by vertex colour (URP Particles/Unlit, alpha blended).")]
        public Material fxMaterial;

        [Header("Limits")]
        public int maxDroplets = 700;
        public int maxMist = 180;
        [Tooltip("Bursts further than this from the camera (scaled by burst size) are skipped.")]
        public float maxDistance = 220f;

        [Header("Look")]
        public Color sprayColor = new Color(1f, 1f, 1f, 0.9f);
        public Color mistColor = new Color(0.96f, 0.98f, 1f, 0.38f);
        [Tooltip("How strongly the wind carries the spray (m/s^2 at full wind).")]
        public float windPush = 2.6f;

        [Header("Sound")]
        [Range(0f, 1f)] public float crashVolume = 0.22f;
        [Tooltip("Crashes are inaudible beyond this distance (volume falls off linearly).")]
        public float audibleDistance = 45f;
        [Tooltip("At most one crash sound this often (seconds).")]
        public float minSoundInterval = 0.45f;

        private ParticleSystem _drops, _mist;
        private Material _dropMat, _mistMat;
        private float _nextSound;
        private Vector3 _lastWind = new Vector3(999f, 0f, 0f);

        private void Awake()
        {
            Instance = this;
            if (fxMaterial == null) return;
            _dropMat = new Material(fxMaterial) { name = "Surf Droplets" };
            SetTex(_dropMat, DropTexture(32));
            _mistMat = new Material(fxMaterial) { name = "Surf Mist" };
            SetTex(_mistMat, MistTexture(64));
            _drops = MakeSystem("Surf Droplets", _dropMat, maxDroplets, 1.15f, 0.9f, false);
            _mist = MakeSystem("Surf Mist", _mistMat, maxMist, -0.02f, 0.2f, true);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_dropMat != null) Destroy(_dropMat);
            if (_mistMat != null) Destroy(_mistMat);
        }

        private static void SetTex(Material m, Texture2D t)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            m.mainTexture = t;
        }

        private void Update()
        {
            // Wind-blown: a world-space force that follows the wind.
            Vector3 wind = Vector3.zero;
            var ws = WindSystem.Instance;
            if (ws != null) wind = ws.Direction * ws.strength;
            if ((wind - _lastWind).sqrMagnitude < 1e-4f) return;
            _lastWind = wind;
            ApplyWind(_drops, wind * windPush * 0.6f);
            ApplyWind(_mist, wind * windPush);
        }

        private static void ApplyWind(ParticleSystem ps, Vector3 f)
        {
            if (ps == null) return;
            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = new ParticleSystem.MinMaxCurve(f.x);
            force.y = new ParticleSystem.MinMaxCurve(0f);
            force.z = new ParticleSystem.MinMaxCurve(f.z);
        }

        /// <summary>
        /// A wave crashing at <paramref name="pos"/> (on the water surface at the rock face).
        /// <paramref name="outward"/> points from the rock out to sea (the way the wave came from);
        /// the spray is thrown up the rock face and back out over the water.
        /// </summary>
        /// <param name="size">Rough size of the rock face in metres (1 = a boulder, 8+ = a sea stack).</param>
        /// <param name="power">0..1 strength of this wave.</param>
        public void Burst(Vector3 pos, Vector3 outward, float size, float power)
        {
            if (_drops == null) return;
            size = Mathf.Max(0.3f, size);
            power = Mathf.Clamp01(power);
            var cam = Camera.main;
            float dist = cam != null ? Vector3.Distance(cam.transform.position, pos) : 0f;
            float reach = maxDistance * Mathf.Lerp(1f, 2.2f, Mathf.InverseLerp(1f, 10f, size));
            if (dist > reach) return;
            // Far bursts get fewer, bigger particles (the eye can't count them anyway).
            float lod = Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(40f, reach, dist));

            outward.y = 0f;
            if (outward.sqrMagnitude < 1e-4f) outward = Vector3.forward;
            outward.Normalize();
            Vector3 side = new Vector3(outward.z, 0f, -outward.x);
            float sizeK = Mathf.Sqrt(size);
            Color tint = LightTint();

            // Droplets: a fan thrown up the rock face, falling back out over the water.
            int drops = Mathf.RoundToInt(Mathf.Lerp(10f, 34f, power) * Mathf.Lerp(1f, 1.8f, Mathf.InverseLerp(1f, 10f, size)) * lod);
            float spreadW = Mathf.Clamp(size * 0.6f, 0.4f, 8f);
            var dc = new Color(sprayColor.r * tint.r, sprayColor.g * tint.g, sprayColor.b * tint.b, sprayColor.a);
            for (int i = 0; i < drops; i++)
            {
                float up = Random.Range(2.5f, 6.5f) * (0.55f + power * 0.7f) * Mathf.Lerp(1f, 1.9f, Mathf.InverseLerp(1f, 10f, size));
                Vector3 vel = Vector3.up * up
                              + outward * Random.Range(0.4f, 2.4f) * (0.6f + power)
                              + side * Random.Range(-1.6f, 1.6f);
                var p = new ParticleSystem.EmitParams
                {
                    position = pos + side * Random.Range(-spreadW, spreadW) + outward * Random.Range(0f, 0.4f) + Vector3.up * Random.Range(0f, 0.3f),
                    velocity = vel,
                    startSize = Random.Range(0.12f, 0.32f) * Mathf.Lerp(1f, 2.4f, Mathf.InverseLerp(1f, 10f, size)) / Mathf.Max(lod, 0.5f),
                    startLifetime = Random.Range(0.7f, 1.4f) * Mathf.Lerp(1f, 1.5f, Mathf.InverseLerp(1f, 10f, size)),
                    rotation = Random.Range(0f, 360f),
                    startColor = dc,
                };
                _drops.Emit(p, 1);
            }

            // Mist: a few soft puffs that billow up the rock and drift downwind.
            if (_mist != null)
            {
                int puffs = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(2f, 6f, power) * Mathf.Lerp(1f, 1.6f, Mathf.InverseLerp(1f, 10f, size)) * lod));
                var mc = new Color(mistColor.r * tint.r, mistColor.g * tint.g, mistColor.b * tint.b, mistColor.a * Mathf.Lerp(0.6f, 1f, power));
                for (int i = 0; i < puffs; i++)
                {
                    var p = new ParticleSystem.EmitParams
                    {
                        position = pos + side * Random.Range(-spreadW, spreadW) * 0.8f + outward * Random.Range(0.2f, 0.9f) + Vector3.up * Random.Range(0.3f, 1.2f) * sizeK,
                        velocity = Vector3.up * Random.Range(0.6f, 1.8f) * (0.6f + power) + outward * Random.Range(0.2f, 0.9f),
                        startSize = Random.Range(1.4f, 2.8f) * sizeK,
                        startLifetime = Random.Range(1.8f, 3.2f),
                        rotation = Random.Range(0f, 360f),
                        startColor = mc,
                    };
                    _mist.Emit(p, 1);
                }
            }

            // A soft crash, close by only.
            if (cam != null && dist < audibleDistance && Time.time >= _nextSound)
            {
                float vol = crashVolume * (1f - dist / audibleDistance) * Mathf.Lerp(0.6f, 1f, power) * Mathf.Lerp(1f, 1.5f, Mathf.InverseLerp(1f, 10f, size));
                if (vol > 0.015f)
                {
                    GameAudio.Play(GameAudio.Sfx.Splash, pos, vol, Random.Range(0.62f, 0.82f) / Mathf.Lerp(1f, 1.25f, Mathf.InverseLerp(1f, 10f, size)));
                    _nextSound = Time.time + minSoundInterval * Random.Range(0.8f, 1.4f);
                }
            }
        }

        /// <summary>Dims the unlit spray / foam with the sun (so it doesn't glow white at night).</summary>
        public static Color LightTint()
        {
            var sun = RenderSettings.sun;
            Color amb = RenderSettings.ambientSkyColor;
            float ambLum = Mathf.Clamp01(amb.r * 0.3f + amb.g * 0.55f + amb.b * 0.15f);
            if (sun == null || !sun.isActiveAndEnabled) return Color.Lerp(new Color(0.6f, 0.65f, 0.75f), Color.white, ambLum);
            float elev = Mathf.Clamp01(-sun.transform.forward.y * 3f);
            float k = Mathf.Clamp01(sun.intensity * elev);
            Color lit = new Color(Mathf.Min(1f, sun.color.r * 0.35f + 0.7f), Mathf.Min(1f, sun.color.g * 0.35f + 0.68f), Mathf.Min(1f, sun.color.b * 0.35f + 0.66f));
            Color dark = new Color(0.28f, 0.33f, 0.45f) * Mathf.Lerp(0.8f, 1.6f, ambLum);
            var c = Color.Lerp(dark, lit, k);
            c.a = 1f;
            return c;
        }

        // ------------------------------------------------------------ systems

        private ParticleSystem MakeSystem(string name, Material mat, int max, float gravity, float drag, bool mist)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = Mathf.Max(16, max);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = !mist;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            if (mist)
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.5f, 0.55f), new GradientAlphaKey(0f, 1f) });
            else
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = mist
                ? new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(1f, 1.6f)))
                : new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.55f)));
            if (mist)
            {
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                var noise = ps.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 0.35f; noise.quality = ParticleSystemNoiseQuality.Low;
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = mist ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Stretch;
            if (!mist)
            {
                r.velocityScale = 0.06f;
                r.lengthScale = 1.2f;
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = mist ? 2f : 0f; // mist sorts behind the droplets
            ps.Play();
            return ps;
        }

        // ------------------------------------------------------------ textures

        /// <summary>A bright droplet cluster: a dense core with a few satellite specks.</summary>
        private static Texture2D DropTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "FX Surf Drop", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            var rng = new System.Random(19);
            var specks = new Vector3[6];
            for (int i = 0; i < specks.Length; i++)
                specks[i] = new Vector3((float)rng.NextDouble() * 1.2f - 0.6f, (float)rng.NextDouble() * 1.2f - 0.6f, 0.12f + (float)rng.NextDouble() * 0.12f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r / 0.55f);
                    a = a * a * (3f - 2f * a);
                    foreach (var s in specks)
                    {
                        float d = Mathf.Sqrt((dx - s.x) * (dx - s.x) + (dy - s.y) * (dy - s.y));
                        float sp = Mathf.Clamp01(1f - d / s.z);
                        a = Mathf.Max(a, sp * sp * 0.9f);
                    }
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>A soft, lumpy cloud puff.</summary>
        private static Texture2D MistTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "FX Surf Mist", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float dx = u * 2f - 1f, dy = v * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float n = Mathf.PerlinNoise(u * 4f + 31.7f, v * 4f + 12.3f) * 0.6f + Mathf.PerlinNoise(u * 9f + 3.1f, v * 9f + 57.2f) * 0.4f;
                    float a = Mathf.Clamp01(1f - r) * Mathf.Lerp(0.55f, 1.15f, n);
                    a = Mathf.Clamp01(a);
                    px[y * size + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
                }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }
    }
}
