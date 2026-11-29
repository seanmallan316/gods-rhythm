using GodsRhythm.Core.Music;
using UnityEngine;
using UnityEngine.Rendering;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The Helix, Asa's relic instrument, from the concept art (docs/concept-art/props/helix_*).
    ///
    /// Relic form: two strands of glossy glowing beads (gold and blue) twisted into a double helix between
    /// bronze end caps engraved with music notes, each holding a core crystal; crystal rungs with bronze
    /// collars join the strands, four colours per turn (A T C G).
    ///
    /// Keyboard form: while the Helix is out it unfolds. The caps swing out to either side, the strands uncoil
    /// into two looping bead ribbons strung between them, and the rungs fly out and lay down into four big
    /// glowing crystal keys (bronze bases, an engraved note on each) floating in front of Asa. A played note
    /// presses its key down and flares it. Folding back reverses it all.
    ///
    /// Everything is generated in code (<see cref="HelixMesh"/>). Glow parts use the additive HelixGlow
    /// material tinted per renderer through a property block, with the note colours from
    /// <see cref="GameSettings.HelixColor"/> (so the colour-blind palette applies). Bronze parts use
    /// <see cref="bronzeMaterial"/>, or a Toon bronze made at runtime if none is assigned.
    /// </summary>
    public sealed class HelixVisual : MonoBehaviour
    {
        public Material glowMaterial;
        [Tooltip("Bronze for the caps, rung collars and key bases (a GodsRhythm/Toon material). Made at runtime if empty.")]
        public Material bronzeMaterial;
        [Tooltip("Beads per strand.")]
        [Range(8, 64)] public int beadCount = 40;
        [Tooltip("Height of the relic between its caps (m).")]
        public float relicHeight = 0.62f;
        [Tooltip("Radius of the double helix (m).")]
        public float relicRadius = 0.075f;
        [Tooltip("Full twists of the strands.")]
        public float turns = 2f;
        [Tooltip("Rungs along the relic (four colours per turn).")]
        [Range(4, 16)] public int rungCount = 8;

        // Keyboard layout (local space: +X right, +Y up, +Z away from Asa).
        private const float KeyW = 0.21f, KeyH = 0.05f, KeyD = 0.3f, KeySpacing = 0.27f, KeyTilt = -14f;
        private const float CapX = 0.68f, RibbonX = 0.62f;

        private Transform _parts;
        private Mesh _strandMeshA, _strandMeshB, _capMesh, _rungMesh, _keyMesh;
        private Renderer _strandRA, _strandRB;
        private Vector3[] _beadV, _bufA, _bufB;
        private Transform _capTop, _capBot;
        private Renderer _capTopR, _capBotR;
        private Transform[] _rungs;
        private Renderer[] _rungR;
        private readonly Transform[] _keys = new Transform[4];
        private readonly Renderer[] _keyR = new Renderer[4];
        private Material _ownedBronze, _ownedGlow;

        private MaterialPropertyBlock _mpb;
        private float _out;      // 0 = put away (hidden), 1 = fully unfolded into the keyboard
        private bool _wantOut;
        private readonly float[] _keyPulse = new float[4];
        private float _celebrate;
        private float _spinDeg, _wave;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly Bounds StrandBounds = new Bounds(Vector3.zero, Vector3.one * 3f);

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            beadCount = Mathf.Clamp(beadCount, 8, 64);
            rungCount = Mathf.Clamp(rungCount, 4, 16);
            Build();
            Apply(0f);
        }

        private void OnDestroy()
        {
            DestroySafe(_strandMeshA); DestroySafe(_strandMeshB);
            DestroySafe(_capMesh); DestroySafe(_rungMesh); DestroySafe(_keyMesh);
            DestroySafe(_ownedBronze); DestroySafe(_ownedGlow);
        }

        private static void DestroySafe(Object o) { if (o != null) Destroy(o); }

        // ------------------------------------------------------------ building

        private void Build()
        {
            if (glowMaterial == null)
            {
                var sh = Shader.Find("GodsRhythm/HelixGlow");
                if (sh != null) glowMaterial = _ownedGlow = new Material(sh) { name = "HelixGlow (runtime)" };
            }
            if (bronzeMaterial == null) bronzeMaterial = _ownedBronze = MakeBronze();

            _parts = new GameObject("Helix Parts").transform;
            _parts.SetParent(transform, false);

            // Strands: one dynamic mesh each, re-stamped from a bead template every visible frame.
            var bead = HelixMesh.Bead();
            _beadV = bead.vertices;
            Vector3[] beadN = bead.normals;
            int[] beadT = bead.triangles;
            Destroy(bead);
            _strandMeshA = MakeStrandMesh("HelixStrandGold", beadN, beadT);
            _strandMeshB = MakeStrandMesh("HelixStrandBlue", beadN, beadT);
            _bufA = new Vector3[_beadV.Length * beadCount];
            _bufB = new Vector3[_beadV.Length * beadCount];
            _strandRA = Part("Strand Gold", _strandMeshA, glowMaterial).GetComponent<Renderer>();
            _strandRB = Part("Strand Blue", _strandMeshB, glowMaterial).GetComponent<Renderer>();

            _capMesh = HelixMesh.Cap(0.085f, 0.075f);
            _capTop = Part("Cap Top", _capMesh, bronzeMaterial, glowMaterial, glowMaterial);
            _capBot = Part("Cap Bottom", _capMesh, bronzeMaterial, glowMaterial, glowMaterial);
            _capTopR = _capTop.GetComponent<Renderer>();
            _capBotR = _capBot.GetComponent<Renderer>();

            _rungMesh = HelixMesh.Rung(Mathf.Max(0.04f, relicRadius * 2f - 0.014f), 0.0105f);
            _rungs = new Transform[rungCount];
            _rungR = new Renderer[rungCount];
            for (int j = 0; j < rungCount; j++)
            {
                _rungs[j] = Part("Rung " + Bases.All[j % 4], _rungMesh, glowMaterial, bronzeMaterial);
                _rungR[j] = _rungs[j].GetComponent<Renderer>();
            }

            _keyMesh = HelixMesh.Key(KeyW, KeyH, KeyD);
            for (int k = 0; k < 4; k++)
            {
                _keys[k] = Part("Key " + Bases.All[k], _keyMesh, glowMaterial, bronzeMaterial, glowMaterial);
                _keyR[k] = _keys[k].GetComponent<Renderer>();
            }
        }

        private Mesh MakeStrandMesh(string name, Vector3[] beadN, int[] beadT)
        {
            int nv = _beadV.Length, nt = beadT.Length;
            var verts = new Vector3[nv * beadCount];
            var norms = new Vector3[nv * beadCount];
            var cols = new Color[nv * beadCount];
            var tris = new int[nt * beadCount];
            for (int i = 0; i < beadCount; i++)
            {
                for (int v = 0; v < nv; v++)
                {
                    norms[i * nv + v] = beadN[v];
                    cols[i * nv + v] = Color.white; // alpha 1 (HelixGlow multiplies by vertex alpha)
                }
                for (int t = 0; t < nt; t++) tris[i * nt + t] = beadT[t] + i * nv;
            }
            var m = new Mesh { name = name };
            if (verts.Length > 65000) m.indexFormat = IndexFormat.UInt32;
            m.MarkDynamic();
            m.vertices = verts;
            m.normals = norms;
            m.colors = cols;
            m.triangles = tris;
            m.bounds = StrandBounds;
            return m;
        }

        private Transform Part(string name, Mesh mesh, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_parts, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go.transform;
        }

        private static Material MakeBronze()
        {
            var sh = Shader.Find("GodsRhythm/Toon");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) return null;
            var m = new Material(sh) { name = "HelixBronze (runtime)" };
            Set(m, "_BaseColor", new Color(0.80f, 0.55f, 0.26f));
            Set(m, "_ShadeColor", new Color(0.42f, 0.25f, 0.13f));
            Set(m, "_SpecColor", new Color(1f, 0.88f, 0.6f));
            SetF(m, "_SpecSize", 0.07f);
            SetF(m, "_RimStrength", 0.45f);
            Set(m, "_RimColor", new Color(1f, 0.85f, 0.55f));
            SetF(m, "_OutlineEnabled", 0f);
            SetF(m, "_ShadingStyle", 0.6f);
            SetF(m, "_Smoothness", 0.65f);
            SetF(m, "_Metallic", 0.8f);
            return m;
        }

        private static void Set(Material m, string p, Color c) { if (m.HasProperty(p)) m.SetColor(p, c); }
        private static void SetF(Material m, string p, float v) { if (m.HasProperty(p)) m.SetFloat(p, v); }

        // ------------------------------------------------------------ API (HelixController)

        public void SetOut(bool on) => _wantOut = on;

        public void Pulse(Base b, BeatGrade grade)
        {
            int i = (int)b;
            if (i < 0 || i > 3) return;
            _keyPulse[i] = grade == BeatGrade.Perfect ? 1.6f : grade == BeatGrade.Great ? 1.3f : 1f;
        }

        public void Celebrate() => _celebrate = 1f;

        // ------------------------------------------------------------ animation

        private void Update()
        {
            float dt = Time.deltaTime;
            float target = _wantOut ? 1f : 0f;
            _out = Mathf.MoveTowards(_out, target, dt * (_wantOut ? 3.5f : 5f));
            for (int k = 0; k < 4; k++) _keyPulse[k] = Mathf.MoveTowards(_keyPulse[k], 0f, dt * 4f);
            _celebrate = Mathf.MoveTowards(_celebrate, 0f, dt * 0.8f);
            float unfold = Mathf.Clamp01((_out - 0.3f) / 0.7f);
            _spinDeg = Mathf.Repeat(_spinDeg + dt * (Mathf.Lerp(95f, 0f, unfold) + _celebrate * 540f), 360f);
            _wave += dt * (1.6f + _celebrate * 6f);
            if (_wave > 1000f) _wave -= 1000f;
            Apply(_out);
        }

        private static float Smooth(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));

        private static float EaseOutBack(float x)
        {
            x = Mathf.Clamp01(x);
            const float c1 = 1.5f, c3 = c1 + 1f;
            float k = x - 1f;
            return Mathf.Max(0f, 1f + c3 * k * k * k + c1 * k * k);
        }

        private void Apply(float o)
        {
            bool visible = o > 0.001f;
            if (_parts == null) return;
            if (_parts.gameObject.activeSelf != visible) _parts.gameObject.SetActive(visible);
            if (!visible) return;

            float t = Time.time;
            float appear = Smooth(o / 0.3f);
            float u = Mathf.Clamp01((o - 0.3f) / 0.7f); // 0 = relic, 1 = keyboard
            _parts.localScale = Vector3.one * Mathf.Lerp(0.15f, 1f, appear);

            float spinRad = _spinDeg * Mathf.Deg2Rad;
            Quaternion spinQ = Quaternion.Euler(0f, _spinDeg, 0f);
            Vector3 bob = Vector3.up * (Mathf.Sin(t * 2.1f) * 0.012f * (1f - u));
            float H = relicHeight, r = relicRadius;
            float maxPulse = Mathf.Max(Mathf.Max(_keyPulse[0], _keyPulse[1]), Mathf.Max(_keyPulse[2], _keyPulse[3]));

            // ---- Strands
            int nv = _beadV.Length;
            for (int i = 0; i < beadCount; i++)
            {
                float s = i / (float)(beadCount - 1);
                float ang = s * turns * Mathf.PI * 2f + spinRad;
                float y = (s - 0.5f) * H;
                var off = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                Vector3 relicA = new Vector3(0f, y, 0f) + off + bob;
                Vector3 relicB = new Vector3(0f, y, 0f) - off + bob;

                // Ribbons strung from the left cap to the right one: gold loops round the front weaving
                // over the keys, blue round the back weaving under them.
                float x = Mathf.Lerp(-RibbonX, RibbonX, s);
                float arc = Mathf.Sin(s * Mathf.PI);
                Vector3 ribA = new Vector3(x, 0.055f * arc + 0.045f * Mathf.Sin(s * Mathf.PI * 4f - _wave * 1.3f) * arc,
                                           -0.24f * arc + 0.03f * Mathf.Sin(s * Mathf.PI * 6f + _wave) * arc);
                Vector3 ribB = new Vector3(x, -0.06f * arc + 0.035f * Mathf.Sin(s * Mathf.PI * 4f + _wave * 1.1f + Mathf.PI) * arc,
                                           0.24f * arc + 0.03f * Mathf.Sin(s * Mathf.PI * 6f - _wave) * arc);

                // The ends uncoil first.
                float delay = 0.35f * (1f - Mathf.Abs(2f * s - 1f));
                float w = Smooth((u - delay) / 0.65f);
                float lift = Mathf.Sin(w * Mathf.PI) * 0.07f;
                Vector3 pa = Vector3.Lerp(relicA, ribA, w) + Vector3.up * lift;
                Vector3 pb = Vector3.Lerp(relicB, ribB, w) - Vector3.up * lift * 0.6f;
                float twinkle = 1f + 0.08f * Mathf.Sin(t * 6f + i * 1.7f);
                float rad = Mathf.Lerp(0.0165f, 0.021f, w) * twinkle;
                int baseV = i * nv;
                for (int v = 0; v < nv; v++)
                {
                    Vector3 bv = _beadV[v] * rad;
                    _bufA[baseV + v] = pa + bv;
                    _bufB[baseV + v] = pb + bv;
                }
            }
            _strandMeshA.vertices = _bufA;
            _strandMeshA.bounds = StrandBounds;
            _strandMeshB.vertices = _bufB;
            _strandMeshB.bounds = StrandBounds;
            float strandGlow = 1.05f + _celebrate * 1.6f + maxPulse * 0.35f;
            Tint(_strandRA, 0, GameSettings.HelixColor(Base.T) * strandGlow);
            Tint(_strandRB, 0, GameSettings.HelixColor(Base.C) * (strandGlow + 0.15f));

            // ---- Caps: from the ends of the relic out to either side of the keyboard.
            float wc = Smooth(u / 0.6f);
            float capSpin = t * 40f;
            Vector3 topRelic = spinQ * new Vector3(0f, H * 0.5f + 0.012f, 0f) + bob;
            Vector3 botRelic = spinQ * new Vector3(0f, -H * 0.5f - 0.012f, 0f) + bob;
            float capLift = Mathf.Sin(wc * Mathf.PI) * 0.08f;
            _capTop.localPosition = Vector3.Lerp(topRelic, new Vector3(CapX, 0f, 0f), wc) + Vector3.up * capLift;
            _capBot.localPosition = Vector3.Lerp(botRelic, new Vector3(-CapX, 0f, 0f), wc) + Vector3.up * capLift;
            _capTop.localRotation = Quaternion.Slerp(spinQ, Quaternion.Euler(0f, 0f, -90f) * Quaternion.Euler(0f, capSpin, 0f), wc);
            _capBot.localRotation = Quaternion.Slerp(spinQ * Quaternion.Euler(180f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f) * Quaternion.Euler(0f, -capSpin, 0f), wc);
            Color inlay = new Color(1f, 0.78f, 0.42f) * (0.75f + _celebrate * 1.2f);
            Color core = GameSettings.HelixColor(Base.A) * (1.8f + 0.3f * Mathf.Sin(t * 3f) + _celebrate * 2f + maxPulse * 0.6f);
            Tint(_capTopR, 1, inlay); Tint(_capTopR, 2, core);
            Tint(_capBotR, 1, inlay); Tint(_capBotR, 2, core);

            // ---- Rungs: fly out and lay down into the keys.
            for (int j = 0; j < rungCount; j++)
            {
                int k = j % 4;
                float s = (j + 0.5f) / rungCount;
                float ang = s * turns * Mathf.PI * 2f + spinRad;
                Vector3 relicPos = new Vector3(0f, (s - 0.5f) * H, 0f) + bob;
                Quaternion relicRot = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f); // local X spans the strands
                Vector3 keyPos = KeyRest(k) + new Vector3(0f, 0.01f, j < 4 ? -0.06f : 0.06f);
                Quaternion keyRot = Quaternion.Euler(KeyTilt, 0f, 0f) * Quaternion.Euler(0f, 90f, 0f);
                float p = Smooth((u - 0.035f * j) / 0.55f);
                float scale = 1f - Smooth((p - 0.6f) / 0.4f);
                var rt = _rungs[j];
                bool show = scale > 0.01f;
                if (rt.gameObject.activeSelf != show) rt.gameObject.SetActive(show);
                if (!show) continue;
                rt.localPosition = Vector3.Lerp(relicPos, keyPos, p) + Vector3.up * (Mathf.Sin(p * Mathf.PI) * 0.15f);
                rt.localRotation = Quaternion.Slerp(relicRot, keyRot, p);
                rt.localScale = Vector3.one * (scale * Mathf.Lerp(1f, 1.8f, p));
                Color c = GameSettings.HelixColor(Bases.All[k]);
                Tint(_rungR[j], 0, c * (1.3f + Mathf.Sin(p * Mathf.PI) * 1.6f + _celebrate * 1.5f + _keyPulse[k] * 1.5f));
            }

            // ---- Keys: grow where the rungs land, press and flare when played.
            float kp = Mathf.Clamp01((u - 0.45f) / 0.55f);
            float ks = EaseOutBack(kp);
            for (int k = 0; k < 4; k++)
            {
                var kt = _keys[k];
                bool show = ks > 0.01f;
                if (kt.gameObject.activeSelf != show) kt.gameObject.SetActive(show);
                if (!show) continue;
                float pulse = _keyPulse[k];
                float press = Mathf.Clamp01(pulse);
                float bounce = Mathf.Sin(Mathf.Clamp01(_celebrate) * Mathf.PI * 6f - k * 0.8f) * 0.025f * _celebrate;
                float hover = Mathf.Sin(t * 2.2f + k * 0.9f) * 0.006f;
                kt.localPosition = KeyRest(k) + Vector3.up * (-press * 0.032f + bounce + hover);
                kt.localRotation = Quaternion.Euler(KeyTilt + press * 4f, 0f, 0f);
                float flare = press * 0.07f;
                kt.localScale = new Vector3(ks * (1f + flare), ks * (1f - press * 0.2f), ks * (1f + flare));
                Color c = GameSettings.HelixColor(Bases.All[k]);
                Tint(_keyR[k], 0, c * (1.3f + pulse * 2.6f + _celebrate * 1.5f));
                Tint(_keyR[k], 2, Color.Lerp(c, Color.white, 0.55f) * (1.6f + pulse * 3.5f + _celebrate * 2f));
            }
        }

        private static Vector3 KeyRest(int k) => new Vector3((k - 1.5f) * KeySpacing, 0f, 0f);

        private void Tint(Renderer r, int index, Color c)
        {
            if (r == null) return;
            _mpb.Clear();
            _mpb.SetColor(ColorId, c);
            r.SetPropertyBlock(_mpb, index);
        }
    }
}
