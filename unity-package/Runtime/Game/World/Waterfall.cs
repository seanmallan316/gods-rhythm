using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A small cartoon waterfall. The GameObject sits on the lip the water pours over, facing (+Z) the way
    /// the water falls. At runtime it builds:
    /// - a curved ribbon of water (toon, vertex coloured) whose colours stream downwards, so the sheet
    ///   reads as flowing even with an opaque material;
    /// - a thinner sheet of white streaks (transparent) just in front of it, its UVs scrolling fast;
    /// - a disc of churned foam at the bottom riding the waves;
    /// - mist billowing up and droplets bouncing out;
    /// - a looping 3D water sound (an existing ambience clip, or generated rushing noise if none).
    /// No custom shader: the body uses the Toon material and the streaks / foam / mist a stock URP
    /// transparent particle material that multiplies by vertex colour.
    /// </summary>
    public sealed class Waterfall : MonoBehaviour
    {
        [Header("Shape (local: +Z out over the lip, -Y down)")]
        public float height = 5f;
        public float width = 1.6f;
        [Tooltip("How far out from the lip the water lands.")]
        public float throwDistance = 1.3f;
        [Tooltip("Extra length below the bottom so wave troughs never show a gap.")]
        public float underwater = 0.4f;

        [Header("Materials")]
        [Tooltip("Toon material with vertex colour on (the water sheet).")]
        public Material bodyMaterial;
        [Tooltip("Transparent, vertex-coloured material (URP Particles/Unlit) for streaks, foam and mist. Textures are generated at runtime.")]
        public Material fxMaterial;

        [Header("Look")]
        public Color topColor = new Color(0.42f, 0.78f, 0.95f);
        public Color midColor = new Color(0.62f, 0.88f, 1f);
        public Color foamColor = new Color(0.96f, 0.99f, 1f);
        [Tooltip("Metres per second the streaks run down.")]
        public float flowSpeed = 3.2f;

        [Header("Sound")]
        [Tooltip("Optional loop; if empty, GRAudio/amb_boat (rushing water) or amb_ocean is used, else a generated rush.")]
        public AudioClip loopClip;
        [Range(0f, 1f)] public float volume = 0.65f;

        private const int Rows = 26, Cols = 9;

        private Mesh _body, _streaks, _foam;
        private Vector3[] _bodyV, _streakV, _foamV;
        private Vector3[] _bodyN;
        private Color[] _bodyC, _streakC, _foamC;
        private Vector2[] _streakUV, _foamUV;
        private Material _streakMat, _foamMat, _mistMat;
        private Transform _foamTr;
        private AudioSource _audio;
        private Vector3 _bottomLocal;
        private float _flow;

        // ------------------------------------------------------------ setup

        private void Awake()
        {
            _bottomLocal = Curve(1f);

            if (fxMaterial != null)
            {
                _streakMat = new Material(fxMaterial) { name = "Waterfall Streaks" };
                SetTex(_streakMat, StreakTexture(64, 64));
                _foamMat = new Material(fxMaterial) { name = "Waterfall Foam" };
                SetTex(_foamMat, BoatWake.FoamTexture(64));
                _mistMat = new Material(fxMaterial) { name = "Waterfall Mist" };
                SetTex(_mistMat, SoftDot(64));
            }

            _body = BuildSheet("Waterfall Body", 0f, true, out _bodyV, out _bodyC, out _);
            _bodyN = _body.normals;
            Child("Water Sheet", _body, bodyMaterial, Vector3.zero);
            _streaks = BuildSheet("Waterfall Streaks", 0.06f, false, out _streakV, out _streakC, out _streakUV);
            Child("Water Streaks", _streaks, _streakMat, Vector3.zero);

            _foam = BuildFoamDisc(out _foamV, out _foamC, out _foamUV);
            _foamTr = Child("Plunge Foam", _foam, _foamMat, _bottomLocal);

            if (_mistMat != null)
            {
                Mist();
                Droplets();
            }
            SetupAudio();
        }

        private void OnDestroy()
        {
            if (_body != null) Destroy(_body);
            if (_streaks != null) Destroy(_streaks);
            if (_foam != null) Destroy(_foam);
            if (_streakMat != null) Destroy(_streakMat);
            if (_foamMat != null) Destroy(_foamMat);
            if (_mistMat != null) Destroy(_mistMat);
        }

        private static void SetTex(Material m, Texture2D t)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            m.mainTexture = t;
        }

        private Transform Child(string name, Mesh mesh, Material mat, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (mat == null) r.enabled = false;
            return go.transform;
        }

        /// <summary>Centre line of the falling water at u (0 lip .. 1 bottom), local space.</summary>
        private Vector3 Curve(float u)
        {
            // Water leaves the lip level and falls ballistically: out ~ sqrt(drop).
            float y = -height * u;
            float z = throwDistance * Mathf.Sqrt(u);
            return new Vector3(0f, y, z);
        }

        private Vector3 Tangent(float u)
        {
            float a = Mathf.Max(u, 0.02f);
            Vector3 t = new Vector3(0f, -height, throwDistance * 0.5f / Mathf.Sqrt(a));
            return t.normalized;
        }

        private Mesh BuildSheet(string name, float offset, bool doubleSided, out Vector3[] verts, out Color[] cols, out Vector2[] uvs)
        {
            int n = Rows * Cols;
            verts = new Vector3[n];
            cols = new Color[n];
            uvs = new Vector2[n];
            var normals = new Vector3[n];
            FillSheet(verts, normals, offset, 0f);
            var tris = new System.Collections.Generic.List<int>((Rows - 1) * (Cols - 1) * 12);
            for (int r = 0; r < Rows - 1; r++)
                for (int c = 0; c < Cols - 1; c++)
                {
                    int a = r * Cols + c, b = a + 1, d = a + Cols, e = d + 1;
                    // Front faces look out along +Z (towards whoever stands in front of the fall).
                    tris.Add(a); tris.Add(d); tris.Add(b);
                    tris.Add(b); tris.Add(d); tris.Add(e);
                    if (doubleSided)
                    {
                        tris.Add(a); tris.Add(b); tris.Add(d);
                        tris.Add(b); tris.Add(e); tris.Add(d);
                    }
                }
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.colors = cols;
            mesh.uv = uvs;
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(new Vector3(0f, -height * 0.5f, throwDistance * 0.5f), new Vector3(width * 2f + 2f, height + underwater * 2f + 2f, throwDistance * 2f + 2f));
            return mesh;
        }

        /// <summary>Lays the sheet along the curve; wobble animates gentle ripples across it.</summary>
        private void FillSheet(Vector3[] verts, Vector3[] normals, float offset, float time)
        {
            float extra = underwater / Mathf.Max(height, 0.1f);
            for (int r = 0; r < Rows; r++)
            {
                float u = r / (float)(Rows - 1) * (1f + extra);
                Vector3 c = Curve(Mathf.Min(u, 1f));
                if (u > 1f) c += Vector3.down * (u - 1f) * height;
                Vector3 tan = Tangent(Mathf.Min(u, 1f));
                Vector3 nrm = Vector3.Cross(tan, Vector3.right).normalized; // points out (+Z-ish)
                if (nrm.z < 0f) nrm = -nrm;
                float w = width * (1f + 0.3f * u) * 0.5f;
                for (int k = 0; k < Cols; k++)
                {
                    float s = k / (float)(Cols - 1) * 2f - 1f;
                    // Thicker in the middle, so the sheet bulges like a falling rope of water.
                    float bulge = (1f - s * s) * 0.12f;
                    float ripple = 0.035f * Mathf.Sin(u * 14f - time * 9f + s * 2.1f) + 0.025f * Mathf.Sin(s * 5f + time * 3.3f);
                    float sway = 0.04f * Mathf.Sin(time * 1.7f + u * 3f) * u;
                    var p = c + Vector3.right * (s * w + sway) + nrm * (offset + bulge + ripple);
                    int i = r * Cols + k;
                    verts[i] = p;
                    if (normals != null) normals[i] = (nrm + Vector3.right * s * 0.6f).normalized;
                }
            }
        }

        private Mesh BuildFoamDisc(out Vector3[] verts, out Color[] cols, out Vector2[] uvs)
        {
            const int rim = 18;
            verts = new Vector3[rim * 2 + 1];
            cols = new Color[verts.Length];
            uvs = new Vector2[verts.Length];
            var normals = new Vector3[verts.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            var tris = new System.Collections.Generic.List<int>();
            // Centre, an inner ring (solid foam) and an outer ring (fades to clear water).
            for (int i = 0; i < rim; i++)
            {
                int a0 = 1 + i, a1 = 1 + (i + 1) % rim;
                int b0 = 1 + rim + i, b1 = 1 + rim + (i + 1) % rim;
                // Rings run clockwise seen from above (angle measured from +Z towards +X).
                tris.Add(0); tris.Add(a0); tris.Add(a1);
                tris.Add(a0); tris.Add(b0); tris.Add(b1);
                tris.Add(a0); tris.Add(b1); tris.Add(a1);
            }
            var mesh = new Mesh { name = "Waterfall Foam" };
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.colors = cols;
            mesh.uv = uvs;
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(8f, 3f, 8f));
            return mesh;
        }

        // ------------------------------------------------------------ per frame

        private void Update()
        {
            float t = Time.time;
            float dt = Time.deltaTime;
            _flow += dt * flowSpeed / Mathf.Max(height, 0.5f);

            // Body: ripple the sheet and stream bands of lighter water down it.
            FillSheet(_bodyV, _bodyN, 0f, t);
            for (int r = 0; r < Rows; r++)
            {
                float u = r / (float)(Rows - 1);
                Color baseCol = u < 0.5f ? Color.Lerp(topColor, midColor, u * 2f) : Color.Lerp(midColor, foamColor, (u - 0.5f) * 2f * (u - 0.5f) * 2f);
                for (int k = 0; k < Cols; k++)
                {
                    float s = k / (float)(Cols - 1);
                    float streak = Mathf.PerlinNoise(s * 3.3f + 7.1f, u * 2.2f - _flow * 2.2f);
                    float band = Mathf.SmoothStep(0.55f, 0.75f, streak);
                    float edge = Mathf.Abs(s * 2f - 1f);
                    var c = Color.Lerp(baseCol, foamColor, band * 0.75f + edge * edge * 0.35f);
                    c.a = 1f;
                    _bodyC[r * Cols + k] = c;
                }
            }
            _body.vertices = _bodyV;
            _body.colors = _bodyC;
            _body.normals = _bodyN;

            // Streaks: white, transparent, scrolling fast; fading in at the lip and thickening at the bottom.
            FillSheet(_streakV, null, 0.06f, t);
            for (int r = 0; r < Rows; r++)
            {
                float u = r / (float)(Rows - 1);
                float a = Mathf.SmoothStep(0f, 0.15f, u) * Mathf.Lerp(0.55f, 0.95f, u);
                for (int k = 0; k < Cols; k++)
                {
                    float s = k / (float)(Cols - 1);
                    float edge = 1f - Mathf.Pow(Mathf.Abs(s * 2f - 1f), 4f);
                    int i = r * Cols + k;
                    _streakC[i] = new Color(1f, 1f, 1f, a * edge);
                    _streakUV[i] = new Vector2(s * 1.3f, u * 2.5f * height / 4f - _flow * 2.5f);
                }
            }
            _streaks.vertices = _streakV;
            _streaks.colors = _streakC;
            _streaks.uv = _streakUV;

            UpdateFoam(t);
            UpdateAudio();
        }

        private void UpdateFoam(float t)
        {
            if (_foamTr == null) return;
            const int rim = 18;
            var ocean = OceanSystem.Instance;
            Vector3 world = transform.TransformPoint(_bottomLocal);
            float water = ocean != null ? ocean.HeightAt(world) : world.y;
            // Keep the foam disc on the water (or on the bottom of the fall if that is higher, e.g. a pool).
            float y = Mathf.Max(water, world.y) + 0.06f;
            _foamTr.position = new Vector3(world.x, y, world.z);
            _foamTr.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            float rIn = width * 0.9f, rOut = width * 1.9f;
            float spin = t * 0.25f;
            _foamV[0] = Vector3.zero;
            _foamC[0] = new Color(foamColor.r, foamColor.g, foamColor.b, 0.95f);
            _foamUV[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < rim; i++)
            {
                float a = i / (float)rim * Mathf.PI * 2f;
                float pulse = 1f + 0.12f * Mathf.Sin(t * 4f + a * 3f) + 0.08f * Mathf.Sin(t * 2.3f - a * 5f);
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                _foamV[1 + i] = dir * rIn * pulse;
                _foamV[1 + rim + i] = dir * rOut * pulse;
                _foamC[1 + i] = new Color(foamColor.r, foamColor.g, foamColor.b, 0.85f);
                _foamC[1 + rim + i] = new Color(foamColor.r, foamColor.g, foamColor.b, 0f);
                _foamUV[1 + i] = new Vector2(0.5f + Mathf.Sin(a + spin) * 0.3f, 0.5f + Mathf.Cos(a + spin) * 0.3f);
                _foamUV[1 + rim + i] = new Vector2(0.5f + Mathf.Sin(a - spin * 0.5f) * 0.65f, 0.5f + Mathf.Cos(a - spin * 0.5f) * 0.65f);
            }
            _foam.vertices = _foamV;
            _foam.colors = _foamC;
            _foam.uv = _foamUV;
        }

        // ------------------------------------------------------------ particles

        private void Mist()
        {
            var ps = NewSystem("Mist", 120);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2.4f);
            main.startColor = new Color(1f, 1f, 1f, 0.32f);
            main.gravityModifier = -0.03f;
            var em = ps.emission; em.enabled = true; em.rateOverTime = 16f;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Hemisphere; shape.radius = width * 0.7f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.4f)));
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.4f;
            ps.Play();
        }

        private void Droplets()
        {
            var ps = NewSystem("Droplets", 160);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.startColor = new Color(1f, 1f, 1f, 0.9f);
            main.gravityModifier = 1.1f;
            var em = ps.emission; em.enabled = true; em.rateOverTime = 34f;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 38f; shape.radius = width * 0.45f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));
            ps.Play();
        }

        private ParticleSystem NewSystem(string name, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = _bottomLocal + Vector3.up * 0.1f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _mistMat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        // ------------------------------------------------------------ sound

        private void SetupAudio()
        {
            var clip = loopClip;
            if (clip == null) clip = GameAudio.GetClip("amb_waterfall");
            if (clip == null) clip = Resources.Load<AudioClip>("GRAudio/amb_waterfall_1");
            if (clip == null) clip = Resources.Load<AudioClip>("GRAudio/amb_boat");
            if (clip == null) clip = Resources.Load<AudioClip>("GRAudio/amb_ocean");
            if (clip == null) clip = RushClip(4f);
            var go = new GameObject("Waterfall Sound");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.Lerp(Vector3.zero, _bottomLocal, 0.7f);
            _audio = go.AddComponent<AudioSource>();
            _audio.clip = clip;
            _audio.loop = true;
            _audio.playOnAwake = false;
            _audio.spatialBlend = 1f;
            _audio.rolloffMode = AudioRolloffMode.Linear;
            _audio.minDistance = 3f;
            _audio.maxDistance = 38f;
            _audio.dopplerLevel = 0f;
            _audio.pitch = 1.12f;
            _audio.volume = 0f;
            if (clip.length > 0.1f) _audio.time = Random.Range(0f, clip.length * 0.9f);
            _audio.Play();
        }

        private void UpdateAudio()
        {
            if (_audio == null) return;
            var ga = GameAudio.Instance;
            float mix = ga != null ? ga.masterVolume * ga.ambientVolume : 0.5f;
            _audio.volume = Mathf.Lerp(_audio.volume, volume * mix, 1f - Mathf.Exp(-2f * Time.deltaTime));
        }

        /// <summary>A soft, looping rush of filtered noise (used only if no ambience clip exists).</summary>
        private static AudioClip RushClip(float seconds)
        {
            const int rate = 22050;
            int n = Mathf.RoundToInt(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(77);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp += (white - lp) * 0.18f;
                lp2 += (lp - lp2) * 0.35f;
                data[i] = lp2 * 0.9f;
            }
            // Crossfade the end into the start so it loops without a click.
            int fade = rate / 4;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                data[i] = data[i] * k + data[n - fade + i] * (1f - k);
            }
            System.Array.Resize(ref data, n - fade);
            var clip = AudioClip.Create("Waterfall Rush", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ------------------------------------------------------------ textures

        /// <summary>Long vertical white streaks with ragged gaps (tiles in both directions).</summary>
        private static Texture2D StreakTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "FX Water Streaks", wrapMode = TextureWrapMode.Repeat };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w, v = y / (float)h;
                    float lane = BoatWake.TileNoise(u, 0f, 9f, 3.3f);
                    float along = BoatWake.TileNoise(u, v, 4f, 8.1f);
                    float a = Mathf.SmoothStep(0.48f, 0.62f, lane * 0.7f + along * 0.45f);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        private static Texture2D SoftDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "FX Mist Dot", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * size + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
