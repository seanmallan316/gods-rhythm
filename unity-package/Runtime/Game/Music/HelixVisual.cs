using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Procedural Helix: a twisted double strand of glowing beads joined by rungs.
    /// When drawn out it untwists and spreads into four coloured keys (A, T, C, G)
    /// floating in front of Asa. Built entirely in code; no model needed.
    /// </summary>
    public sealed class HelixVisual : MonoBehaviour
    {
        public Material glowMaterial;
        [Tooltip("Beads per strand.")]
        public int beads = 14;
        public float length = 1.1f;
        public float radius = 0.13f;

        private Transform[] _strandA, _strandB, _rungs;
        private Transform[] _keys = new Transform[4];
        private Renderer[] _keyRenderers = new Renderer[4];
        private MaterialPropertyBlock _mpb;
        private float _out;      // 0 = coiled (hidden), 1 = fully spread into keys
        private bool _wantOut;
        private readonly float[] _keyPulse = new float[4];
        private float _celebrate;

        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            Build();
            Apply(0f);
        }

        private void Build()
        {
            _strandA = new Transform[beads];
            _strandB = new Transform[beads];
            _rungs = new Transform[beads];
            for (int i = 0; i < beads; i++)
            {
                _strandA[i] = Bead("A" + i, 0.05f);
                _strandB[i] = Bead("B" + i, 0.05f);
                _rungs[i] = Bead("R" + i, 1f, PrimitiveType.Cube);
                // Colour each rung like a base pair.
                var pair = Bases.All[i % 4];
                SetColor(_rungs[i].GetComponent<Renderer>(), pair, 1.2f);
                SetColor(_strandA[i].GetComponent<Renderer>(), Base.T, 0.6f, white: true);
                SetColor(_strandB[i].GetComponent<Renderer>(), Base.T, 0.6f, white: true);
            }
            for (int k = 0; k < 4; k++)
            {
                _keys[k] = Bead("Key" + Bases.All[k], 1f, PrimitiveType.Cube);
                _keyRenderers[k] = _keys[k].GetComponent<Renderer>();
                SetColor(_keyRenderers[k], Bases.All[k], 1.6f);
            }
        }

        private Transform Bead(string name, float size, PrimitiveType type = PrimitiveType.Sphere)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>();
            if (glowMaterial != null) r.sharedMaterial = glowMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        private void SetColor(Renderer r, Base b, float intensity, bool white = false)
        {
            var (cr, cg, cb) = b.Color();
            var c = white ? new Color(1f, 0.97f, 0.9f) : new Color(cr, cg, cb);
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(ColorId, c * intensity);
            r.SetPropertyBlock(_mpb);
        }

        public void SetOut(bool on) => _wantOut = on;

        public void Pulse(Base b, BeatGrade grade)
        {
            int i = (int)b;
            _keyPulse[i] = grade == BeatGrade.Perfect ? 1.6f : grade == BeatGrade.Great ? 1.3f : 1f;
        }

        public void Celebrate() => _celebrate = 1f;

        private void Update()
        {
            float target = _wantOut ? 1f : 0f;
            _out = Mathf.MoveTowards(_out, target, Time.deltaTime * (_wantOut ? 3.5f : 5f));
            for (int k = 0; k < 4; k++) _keyPulse[k] = Mathf.MoveTowards(_keyPulse[k], 0f, Time.deltaTime * 4f);
            _celebrate = Mathf.MoveTowards(_celebrate, 0f, Time.deltaTime * 0.8f);
            Apply(_out);
        }

        private void Apply(float o)
        {
            bool visible = o > 0.001f;
            float t = Time.time;
            // Untwist: twist turns go from 2.5 to 0 as the Helix opens; strands spread apart.
            float twist = Mathf.Lerp(2.5f, 0f, Mathf.SmoothStep(0f, 1f, o));
            float spread = Mathf.Lerp(radius, radius * 2.2f, o);
            float spin = t * Mathf.Lerp(1.5f, 0.2f, o) + _celebrate * 6f;
            for (int i = 0; i < beads; i++)
            {
                float u = i / (float)(beads - 1);
                float ang = u * twist * Mathf.PI * 2f + spin;
                float y = (u - 0.5f) * length;
                // Lay the helix horizontally in front of the player when out.
                Vector3 axisPos = new Vector3(y, 0f, 0f);
                Vector3 offA = new Vector3(0f, Mathf.Cos(ang), Mathf.Sin(ang)) * spread;
                Vector3 a = axisPos + offA;
                Vector3 b = axisPos - offA;
                _strandA[i].localPosition = a;
                _strandB[i].localPosition = b;
                _rungs[i].localPosition = (a + b) * 0.5f;
                _rungs[i].localRotation = Quaternion.FromToRotation(Vector3.up, (a - b).normalized);
                _rungs[i].localScale = new Vector3(0.018f, (a - b).magnitude, 0.018f);
                bool show = visible && o < 0.98f;
                _strandA[i].gameObject.SetActive(show);
                _strandB[i].gameObject.SetActive(show);
                _rungs[i].gameObject.SetActive(show);
            }
            // Keys rise out of the opened strand.
            float keyO = Mathf.Clamp01((o - 0.5f) / 0.5f);
            for (int k = 0; k < 4; k++)
            {
                float x = (k - 1.5f) * 0.3f;
                float pulse = _keyPulse[k];
                _keys[k].localPosition = new Vector3(x, 0.12f * keyO + pulse * 0.05f, 0f);
                _keys[k].localScale = new Vector3(0.22f, 0.06f + pulse * 0.04f, 0.14f) * keyO;
                _keys[k].gameObject.SetActive(keyO > 0.01f);
                if (keyO > 0.01f)
                {
                    var (cr, cg, cb) = Bases.All[k].Color();
                    _keyRenderers[k].GetPropertyBlock(_mpb);
                    _mpb.SetColor(ColorId, new Color(cr, cg, cb) * (1.4f + pulse * 2.5f + _celebrate * 1.5f));
                    _keyRenderers[k].SetPropertyBlock(_mpb);
                }
            }
        }
    }
}
