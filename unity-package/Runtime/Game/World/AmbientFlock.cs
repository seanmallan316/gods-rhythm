using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Ambient wildlife: animates every child as one member of a flock (gulls wheeling over the
    /// coast, butterflies over the meadows). Each child needs "WingL" and "WingR" children, which
    /// flap around their local Z axis. Purely visual: no colliders, no gameplay.
    /// Gulls can also come down to perch on posts and roof ridges (<see cref="perches"/>): they glide in,
    /// fold their wings, look about, and take off again when Asa comes close or they grow restless.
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

        [Header("Perching (gulls)")]
        [Tooltip("Places gulls may land on: the top centre of each one's renderer bounds (posts, roofs, ridges).")]
        public Transform[] perches = new Transform[0];
        [Tooltip("Chance, each time a flying gull thinks about it, that it comes down to perch.")]
        [Range(0f, 1f)] public float perchChance = 0.35f;
        [Tooltip("Seconds between a flying gull's decisions (random in this range).")]
        public Vector2 perchDecision = new Vector2(8f, 22f);
        [Tooltip("Seconds a gull stays perched if nothing disturbs it.")]
        public Vector2 perchTime = new Vector2(14f, 40f);
        [Tooltip("Asa closer than this startles a perched gull into the air (more when running).")]
        public float scareRadius = 5.5f;
        [Tooltip("Height of the gull's feet above its origin (how far it sits up from the perch).")]
        public float footHeight = 0.1f;

        private enum GullState { Flying, Landing, Perched, TakingOff }

        private Transform[] _members;
        private Transform[] _wingL, _wingR;
        private float[] _phase, _radius, _height, _dir;

        // Perching state, per gull.
        private GullState[] _state;
        private float[] _stateT0, _stateDur, _nextDecision, _perchYaw, _nextLook;
        private int[] _perchOf;
        private Vector3[] _from, _ctrl;
        private Vector3[] _perchPoint;
        private int[] _perchUser;   // which gull sits on each perch (-1 = free)
        private float[] _perchFreeAt; // a startled perch stays empty for a while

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
            _state = new GullState[n];
            _stateT0 = new float[n]; _stateDur = new float[n]; _nextDecision = new float[n];
            _perchYaw = new float[n]; _nextLook = new float[n];
            _perchOf = new int[n];
            _from = new Vector3[n]; _ctrl = new Vector3[n];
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
                _perchOf[i] = -1;
                _nextDecision[i] = Time.time + Mathf.Lerp(2f, perchDecision.y, (float)rng.NextDouble());
            }

            int np = perches != null ? perches.Length : 0;
            _perchPoint = new Vector3[np];
            _perchUser = new int[np];
            _perchFreeAt = new float[np];
            for (int p = 0; p < np; p++)
            {
                _perchUser[p] = -1;
                _perchPoint[p] = PerchTop(perches[p]);
            }
        }

        /// <summary>The top centre of a perch: its renderer's bounds (or its position when it has none).</summary>
        private static Vector3 PerchTop(Transform t)
        {
            if (t == null) return Vector3.zero;
            var r = t.GetComponent<Renderer>();
            if (r == null) r = t.GetComponentInChildren<Renderer>();
            if (r == null) return t.position;
            var b = r.bounds;
            return new Vector3(b.center.x, b.max.y, b.center.z);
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
                    UpdateGull(i, m, t);
                    continue;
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
                SetFlap(i, beat * flapAngle);
            }
        }

        // ------------------------------------------------------------ gulls

        /// <summary>Where gull i would be on its wheeling circle at time t, and which way it faces.</summary>
        private void CirclePose(int i, float t, out Vector3 p, out Vector3 fwd)
        {
            float ph = _phase[i];
            // Wide wobbly circles with slow rises and dips.
            float a = _dir[i] * (t * speed / _radius[i]) + ph;
            float r = _radius[i] * (1f + 0.25f * Mathf.Sin(t * 0.13f + ph));
            p = center + new Vector3(Mathf.Cos(a) * r, _height[i] + 2.5f * Mathf.Sin(t * 0.31f + ph), Mathf.Sin(a) * r);
            fwd = new Vector3(-Mathf.Sin(a), 0.08f * Mathf.Cos(t * 0.31f + ph), Mathf.Cos(a)) * _dir[i];
        }

        private void UpdateGull(int i, Transform m, float t)
        {
            float ph = _phase[i];
            float dt = Time.deltaTime;
            switch (_state[i])
            {
                case GullState.Flying:
                {
                    CirclePose(i, t, out var p, out var fwd);
                    bool flapping = Mathf.Sin(t * 0.5f + ph) > 0.2f;
                    // Positive beat folds the wings down; gliding holds them slightly raised.
                    float beat = flapping ? Mathf.Sin(t * flapRate * Mathf.PI * 2f + ph) : -0.18f;
                    float bank = -_dir[i] * 22f;
                    m.SetPositionAndRotation(p, Quaternion.LookRotation(fwd.normalized) * Quaternion.Euler(0f, 0f, bank));
                    SetFlap(i, beat * flapAngle);
                    if (t >= _nextDecision[i])
                    {
                        _nextDecision[i] = t + Random.Range(perchDecision.x, perchDecision.y);
                        if (Random.value < perchChance) TryLand(i, m, t);
                    }
                    break;
                }
                case GullState.Landing:
                {
                    float u = Mathf.Clamp01((t - _stateT0[i]) / _stateDur[i]);
                    // Ease in: glide fast, then flare and slow over the perch.
                    float e = 1f - (1f - u) * (1f - u);
                    Vector3 end = _perchPoint[_perchOf[i]] + Vector3.up * footHeight;
                    Vector3 p = Bezier(_from[i], _ctrl[i], end, e);
                    Vector3 tan = BezierTangent(_from[i], _ctrl[i], end, e);
                    tan.y *= 0.4f;
                    if (tan.sqrMagnitude < 1e-5f) tan = m.forward;
                    float flare = Mathf.SmoothStep(0.7f, 1f, u);
                    var look = Quaternion.LookRotation(tan.normalized) * Quaternion.Euler(-30f * flare, 0f, 0f);
                    m.SetPositionAndRotation(p, Quaternion.Slerp(m.rotation, look, 1f - Mathf.Exp(-6f * dt)));
                    // Glide on stiff wings, then quick back-beats to brake.
                    float beat = u < 0.65f ? -0.15f + 0.05f * Mathf.Sin(t * 3f + ph) : Mathf.Sin(t * flapRate * 2.2f * Mathf.PI * 2f + ph);
                    SetFlap(i, beat * flapAngle * (u < 0.65f ? 1f : 1.4f));
                    if (u >= 1f)
                    {
                        _state[i] = GullState.Perched;
                        _stateT0[i] = t;
                        _stateDur[i] = Random.Range(perchTime.x, perchTime.y);
                        _perchYaw[i] = Random.value * 360f;
                        _nextLook[i] = t + Random.Range(1.5f, 4f);
                    }
                    break;
                }
                case GullState.Perched:
                {
                    Vector3 spot = _perchPoint[_perchOf[i]] + Vector3.up * footHeight;
                    // Turns to look about now and then, with a little bob.
                    if (t >= _nextLook[i])
                    {
                        _nextLook[i] = t + Random.Range(1.5f, 5f);
                        _perchYaw[i] += Random.Range(-80f, 80f);
                    }
                    float bob = Mathf.Max(0f, Mathf.Sin(t * 1.7f + ph)) * 0.012f;
                    var want = Quaternion.Euler(0f, _perchYaw[i], 0f);
                    m.SetPositionAndRotation(spot + Vector3.up * bob, Quaternion.Slerp(m.rotation, want, 1f - Mathf.Exp(-5f * dt)));
                    FoldWings(i);
                    if (t - _stateT0[i] > _stateDur[i] || Startled(spot)) TakeOff(i, m, t);
                    break;
                }
                case GullState.TakingOff:
                {
                    float u = Mathf.Clamp01((t - _stateT0[i]) / _stateDur[i]);
                    // Rejoin the wheeling flock where it will be when the climb ends.
                    CirclePose(i, _stateT0[i] + _stateDur[i], out var end, out var endFwd);
                    float e = u * u * (3f - 2f * u);
                    Vector3 p = Bezier(_from[i], _ctrl[i], end, e);
                    Vector3 tan = BezierTangent(_from[i], _ctrl[i], end, e);
                    if (tan.sqrMagnitude < 1e-5f) tan = endFwd;
                    m.SetPositionAndRotation(p, Quaternion.Slerp(m.rotation, Quaternion.LookRotation(tan.normalized), 1f - Mathf.Exp(-7f * dt)));
                    // Hard, fast beats to climb.
                    SetFlap(i, Mathf.Sin(t * flapRate * 1.8f * Mathf.PI * 2f + ph) * flapAngle * 1.35f);
                    if (u >= 1f)
                    {
                        _state[i] = GullState.Flying;
                        _nextDecision[i] = t + Random.Range(perchDecision.x, perchDecision.y);
                    }
                    break;
                }
            }
        }

        private void TryLand(int i, Transform m, float t)
        {
            if (_perchPoint == null || _perchPoint.Length == 0) return;
            var player = PlayerController.Instance;
            // Pick a free perch, preferring the nearer ones, away from Asa.
            int best = -1;
            float bestScore = float.MaxValue;
            for (int k = 0; k < 6; k++)
            {
                int p = Random.Range(0, _perchPoint.Length);
                if (perches[p] == null || _perchUser[p] >= 0 || t < _perchFreeAt[p]) continue;
                if (player != null && (player.transform.position - _perchPoint[p]).sqrMagnitude < (scareRadius * 2.2f) * (scareRadius * 2.2f)) continue;
                float d = (m.position - _perchPoint[p]).sqrMagnitude * Random.Range(0.6f, 1.4f);
                if (d < bestScore) { bestScore = d; best = p; }
            }
            if (best < 0) return;
            _perchUser[best] = i;
            _perchOf[i] = best;
            _state[i] = GullState.Landing;
            _stateT0[i] = t;
            _from[i] = m.position;
            Vector3 end = _perchPoint[best] + Vector3.up * footHeight;
            float dist = Vector3.Distance(_from[i], end);
            _stateDur[i] = Mathf.Clamp(dist / Mathf.Max(speed, 1f) * 1.3f, 2.5f, 9f);
            // Swoop: come in high and slightly from the side, dropping onto the perch.
            Vector3 mid = Vector3.Lerp(_from[i], end, 0.6f);
            _ctrl[i] = new Vector3(mid.x, Mathf.Max(_from[i].y, end.y) + 2f, mid.z);
        }

        private void TakeOff(int i, Transform m, float t)
        {
            int p = _perchOf[i];
            if (p >= 0 && p < _perchUser.Length)
            {
                _perchUser[p] = -1;
                _perchFreeAt[p] = t + Random.Range(6f, 15f);
            }
            _perchOf[i] = -1;
            _state[i] = GullState.TakingOff;
            _stateT0[i] = t;
            _stateDur[i] = Random.Range(2.8f, 4.2f);
            _from[i] = m.position;
            // Spring up and away from Asa (or out to sea), then curve back to the flock.
            Vector3 away = m.forward;
            var player = PlayerController.Instance;
            if (player != null)
            {
                away = m.position - player.transform.position;
                away.y = 0f;
            }
            if (away.sqrMagnitude < 1e-4f) away = m.position - center;
            away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
            _ctrl[i] = m.position + away * 5f + Vector3.up * 4f;
        }

        private bool Startled(Vector3 spot)
        {
            var player = PlayerController.Instance;
            if (player == null) return false;
            float r = scareRadius * (player.HorizontalSpeed > 5f ? 1.6f : 1f);
            Vector3 d = player.transform.position - spot;
            d.y *= 0.5f; // a gull on a roof ridge still minds you below it
            return d.sqrMagnitude < r * r;
        }

        private void SetFlap(int i, float ang)
        {
            if (_wingL[i] != null) _wingL[i].localRotation = Quaternion.Euler(0f, 0f, ang);
            if (_wingR[i] != null) _wingR[i].localRotation = Quaternion.Euler(0f, 0f, -ang);
        }

        /// <summary>Wings swept back along the body and drooped a little (a bird at rest).</summary>
        private void FoldWings(int i)
        {
            float k = 1f - Mathf.Exp(-8f * Time.deltaTime);
            if (_wingL[i] != null) _wingL[i].localRotation = Quaternion.Slerp(_wingL[i].localRotation, Quaternion.Euler(0f, -82f, 12f), k);
            if (_wingR[i] != null) _wingR[i].localRotation = Quaternion.Slerp(_wingR[i].localRotation, Quaternion.Euler(0f, 82f, -12f), k);
        }

        private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        private static Vector3 BezierTangent(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            return 2f * (1f - t) * (b - a) + 2f * t * (c - b);
        }
    }
}
