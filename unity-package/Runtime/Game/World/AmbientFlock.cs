using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Ambient wildlife: animates every child as one member of a flock (gulls wheeling over the
    /// coast, butterflies over the meadows). Each child needs "WingL" and "WingR" children, which
    /// flap around their local Z axis. Purely visual: no colliders, no gameplay.
    /// </summary>
    public sealed class AmbientFlock : MonoBehaviour
    {
        public enum Kind { Gull, Butterfly }

        public Kind kind = Kind.Gull;
        [Tooltip("Flock members circle this point (world space).")]
        public Vector3 center;
        public float radius = 30f;
        public float height = 14f;
        [Tooltip("Metres per second along the path.")]
        public float speed = 7f;
        [Tooltip("Wing beats per second.")]
        public float flapRate = 3f;
        [Tooltip("Wing flap half-angle in degrees.")]
        public float flapAngle = 35f;

        private Transform[] _members;
        private Transform[] _wingL, _wingR;
        private float[] _phase, _radius, _height, _dir;

        private void Start()
        {
            int n = transform.childCount;
            _members = new Transform[n];
            _wingL = new Transform[n];
            _wingR = new Transform[n];
            _phase = new float[n];
            _radius = new float[n];
            _height = new float[n];
            _dir = new float[n];
            var rng = new System.Random(GetInstanceID());
            for (int i = 0; i < n; i++)
            {
                _members[i] = transform.GetChild(i);
                _wingL[i] = _members[i].Find("WingL");
                _wingR[i] = _members[i].Find("WingR");
                _phase[i] = (float)rng.NextDouble() * 100f;
                _radius[i] = radius * (0.6f + (float)rng.NextDouble() * 0.6f);
                _height[i] = height * (0.8f + (float)rng.NextDouble() * 0.4f);
                _dir[i] = rng.NextDouble() < 0.25 ? -1f : 1f; // a few circle the other way
            }
        }

        private void Update()
        {
            if (_members == null) return;
            float t = Time.time;
            for (int i = 0; i < _members.Length; i++)
            {
                var m = _members[i];
                if (m == null) continue;
                float ph = _phase[i];
                Vector3 p, fwd;
                float beat;
                if (kind == Kind.Gull)
                {
                    // Wide wobbly circles with slow rises and dips; flap in bursts, then glide.
                    float a = _dir[i] * (t * speed / _radius[i]) + ph;
                    float r = _radius[i] * (1f + 0.25f * Mathf.Sin(t * 0.13f + ph));
                    p = center + new Vector3(Mathf.Cos(a) * r, _height[i] + 2.5f * Mathf.Sin(t * 0.31f + ph), Mathf.Sin(a) * r);
                    fwd = new Vector3(-Mathf.Sin(a), 0.08f * Mathf.Cos(t * 0.31f + ph), Mathf.Cos(a)) * _dir[i];
                    bool flapping = Mathf.Sin(t * 0.5f + ph) > 0.2f;
                    // Positive beat folds the wings down; gliding holds them slightly raised.
                    beat = flapping ? Mathf.Sin(t * flapRate * Mathf.PI * 2f + ph) : -0.18f;
                    float bank = -_dir[i] * 22f;
                    m.SetPositionAndRotation(p, Quaternion.LookRotation(fwd.normalized) * Quaternion.Euler(0f, 0f, bank));
                }
                else
                {
                    // Butterflies: erratic little loops near the ground, wings beating fast.
                    float a = t * speed / _radius[i] * _dir[i] + ph;
                    float jx = Mathf.PerlinNoise(t * 0.7f, ph) - 0.5f, jz = Mathf.PerlinNoise(ph, t * 0.7f) - 0.5f;
                    p = center + new Vector3(Mathf.Cos(a) * _radius[i] + jx * 3f,
                                             _height[i] + 0.4f * Mathf.Sin(t * 2.3f + ph) + Mathf.PerlinNoise(t, ph * 3f) * 0.6f,
                                             Mathf.Sin(a * 1.3f) * _radius[i] + jz * 3f);
                    fwd = p - m.position;
                    if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
                    beat = Mathf.Sin(t * flapRate * Mathf.PI * 2f + ph);
                    m.SetPositionAndRotation(p, Quaternion.Slerp(m.rotation, Quaternion.LookRotation(fwd.normalized), 1f - Mathf.Exp(-6f * Time.deltaTime)));
                }
                float ang = beat * flapAngle;
                if (_wingL[i] != null) _wingL[i].localRotation = Quaternion.Euler(0f, 0f, ang);
                if (_wingR[i] != null) _wingR[i].localRotation = Quaternion.Euler(0f, 0f, -ang);
            }
        }
    }
}
