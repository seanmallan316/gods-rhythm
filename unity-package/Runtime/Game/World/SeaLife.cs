using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Life in the sea around Asa: small fish leaping in arcs (alongside the boat and in the shallows
    /// off the beach) and a pod of dolphins that now and then comes to ride beside the sailing boat,
    /// porpoising out of the water. Everything is pooled: the scene builder makes a few fish and
    /// dolphins as inactive children, and this script only moves them and switches them on and off.
    /// A fish or dolphin may have a child named "Tail" that it beats while swimming. Purely visual.
    /// </summary>
    public sealed class SeaLife : MonoBehaviour
    {
        public Transform[] fish = new Transform[0];
        public Transform[] dolphins = new Transform[0];

        [Header("Fish")]
        [Tooltip("Seconds between leaps (random in this range).")]
        public Vector2 fishInterval = new Vector2(1.6f, 4.5f);
        [Tooltip("How far from Asa fish leap in the shallows.")]
        public float shallowsRange = 20f;
        [Tooltip("Water depth (m) that counts as shallows.")]
        public Vector2 shallowsDepth = new Vector2(0.5f, 4.5f);

        [Header("Dolphins")]
        [Tooltip("Seconds between visits of the pod (random in this range).")]
        public Vector2 podCooldown = new Vector2(18f, 45f);
        [Tooltip("How long the pod rides with the boat.")]
        public Vector2 podDuration = new Vector2(22f, 40f);
        [Tooltip("The boat must sail at least this fast for the pod to come.")]
        public float podMinBoatSpeed = 5f;
        [Tooltip("Water depth (m) the pod needs under the boat.")]
        public float podMinDepth = 3.5f;

        public Color splashColor = new Color(0.32f, 0.42f, 0.48f);
        public LayerMask groundMask = ~0;

        // ---- fish state
        private Vector3[] _fStart, _fEnd;
        private float[] _fT0, _fDur, _fHeight;
        private bool[] _fBusy, _fShown;
        private Transform[] _fTail;
        private float _nextFish;

        // ---- dolphin state
        private enum Pod { Away, Riding, Leaving }
        private Pod _pod = Pod.Away;
        private float _podUntil, _nextPod, _slowTimer, _leaveT0;
        private Vector3[] _dPos;
        private float[] _dSide, _dLat, _dAlong, _dNextJump, _dJumpT0, _dJumpH, _dPhase;
        private bool[] _dJumping, _dInPod;
        private Transform[] _dTail;
        private BoatController _boat;

        private const float FishDepth = 0.3f;
        private const float DolphinSwimDepth = 0.55f;
        private const float DolphinJumpTime = 1.15f;

        private void Start()
        {
            int nf = fish != null ? fish.Length : 0;
            _fStart = new Vector3[nf]; _fEnd = new Vector3[nf];
            _fT0 = new float[nf]; _fDur = new float[nf]; _fHeight = new float[nf];
            _fBusy = new bool[nf]; _fShown = new bool[nf];
            _fTail = new Transform[nf];
            for (int i = 0; i < nf; i++)
            {
                if (fish[i] == null) continue;
                _fTail[i] = fish[i].Find("Tail");
                fish[i].gameObject.SetActive(false);
            }

            int nd = dolphins != null ? dolphins.Length : 0;
            _dPos = new Vector3[nd];
            _dSide = new float[nd]; _dLat = new float[nd]; _dAlong = new float[nd];
            _dNextJump = new float[nd]; _dJumpT0 = new float[nd]; _dJumpH = new float[nd]; _dPhase = new float[nd];
            _dJumping = new bool[nd]; _dInPod = new bool[nd];
            _dTail = new Transform[nd];
            for (int i = 0; i < nd; i++)
            {
                if (dolphins[i] == null) continue;
                _dTail[i] = dolphins[i].Find("Tail");
                dolphins[i].gameObject.SetActive(false);
            }

            _nextFish = Time.time + Random.Range(fishInterval.x, fishInterval.y);
            _nextPod = Time.time + Random.Range(8f, 20f);
        }

        private void Update()
        {
            var ocean = OceanSystem.Instance;
            if (ocean == null) return;
            if (_boat == null) _boat = FindFirstObjectByType<BoatController>();
            UpdateFish(ocean);
            UpdatePod(ocean);
        }

        // ================================================================ fish

        private void UpdateFish(OceanSystem ocean)
        {
            float now = Time.time;
            if (now >= _nextFish)
            {
                _nextFish = now + Random.Range(fishInterval.x, fishInterval.y);
                TryLaunchSchool(ocean);
            }

            for (int i = 0; i < _fBusy.Length; i++)
            {
                if (!_fBusy[i] || fish[i] == null) continue;
                float u = (now - _fT0[i]) / _fDur[i];
                if (u < 0f) continue; // waiting for its turn in the school
                var tr = fish[i];
                if (!_fShown[i])
                {
                    _fShown[i] = true;
                    tr.gameObject.SetActive(true);
                    Splash(ocean, _fStart[i], 5, 0.12f);
                }
                if (u >= 1f)
                {
                    Splash(ocean, _fEnd[i], 7, 0.16f);
                    tr.gameObject.SetActive(false);
                    _fBusy[i] = false;
                    continue;
                }
                Vector3 flat = Vector3.Lerp(_fStart[i], _fEnd[i], u);
                float water = ocean.HeightAt(flat);
                float arc = 4f * u * (1f - u) * (_fHeight[i] + FishDepth) - FishDepth;
                Vector3 pos = new Vector3(flat.x, water + arc, flat.z);
                Vector3 dir = _fEnd[i] - _fStart[i]; dir.y = 0f;
                float vy = 4f * (1f - 2f * u) * (_fHeight[i] + FishDepth) / _fDur[i];
                Vector3 vel = dir / _fDur[i] + Vector3.up * vy;
                tr.SetPositionAndRotation(pos, Quaternion.LookRotation(vel.sqrMagnitude > 1e-4f ? vel.normalized : Vector3.forward));
                if (_fTail[i] != null) _fTail[i].localRotation = Quaternion.Euler(0f, Mathf.Sin(now * 30f + i) * 28f, 0f);
            }
        }

        private void TryLaunchSchool(OceanSystem ocean)
        {
            var player = PlayerController.Instance;
            if (player == null || fish == null || fish.Length == 0) return;

            Vector3 spot, dir;
            bool sailing = player.IsOnBoat && _boat != null && _boat.Model != null && Mathf.Abs(_boat.Model.Speed) > 2f;
            if (sailing)
            {
                // Beside or ahead of the boat, leaping roughly the way it sails.
                Vector3 fwd = BoatForward();
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                float side = Random.value < 0.5f ? -1f : 1f;
                spot = _boat.transform.position + fwd * Random.Range(-2f, 14f) + right * side * Random.Range(3.5f, 11f);
                if (Depth(spot, ocean) < 0.8f) return;
                dir = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * fwd;
            }
            else
            {
                // In the shallows off whichever beach Asa is near (nothing if Asa is far inland).
                Vector3 p = player.transform.position;
                spot = Vector3.zero;
                bool found = false;
                for (int k = 0; k < 8 && !found; k++)
                {
                    float a = Random.value * Mathf.PI * 2f;
                    float r = Random.Range(5f, shallowsRange);
                    var s = p + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    float d = Depth(s, ocean);
                    if (d >= shallowsDepth.x && d <= shallowsDepth.y) { spot = s; found = true; }
                }
                if (!found) return;
                float ang = Random.value * 360f;
                dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
            }

            int school = Random.value < 0.35f ? Random.Range(2, 4) : 1;
            float now = Time.time;
            for (int n = 0; n < school; n++)
            {
                int i = FreeFish();
                if (i < 0) return;
                Vector3 start = spot + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f));
                start.y = 0f;
                float len = Random.Range(1.3f, 2.8f);
                _fStart[i] = start;
                _fEnd[i] = start + dir * len;
                _fHeight[i] = Random.Range(0.45f, 1.05f);
                _fDur[i] = Random.Range(0.6f, 0.9f);
                _fT0[i] = now + n * Random.Range(0.08f, 0.22f);
                _fBusy[i] = true;
                _fShown[i] = false;
            }
        }

        private int FreeFish()
        {
            for (int i = 0; i < _fBusy.Length; i++)
                if (!_fBusy[i] && fish[i] != null) return i;
            return -1;
        }

        // ================================================================ dolphins

        private void UpdatePod(OceanSystem ocean)
        {
            if (dolphins == null || dolphins.Length == 0 || _boat == null || _boat.Model == null) return;
            float now = Time.time, dt = Time.deltaTime;
            var player = PlayerController.Instance;
            float boatSpeed = Mathf.Abs(_boat.Model.Speed);
            bool sailing = player != null && player.IsOnBoat && _boat.Occupied && !_boat.Beached;

            switch (_pod)
            {
                case Pod.Away:
                    if (sailing && now >= _nextPod && boatSpeed > podMinBoatSpeed && Depth(_boat.transform.position, ocean) > podMinDepth)
                        StartPod();
                    break;
                case Pod.Riding:
                    _slowTimer = boatSpeed < 3f ? _slowTimer + dt : 0f;
                    if (!sailing || now > _podUntil || _slowTimer > 4f || Depth(_boat.transform.position, ocean) < podMinDepth * 0.6f)
                    {
                        _pod = Pod.Leaving;
                        _leaveT0 = now;
                    }
                    break;
                case Pod.Leaving:
                    if (now - _leaveT0 > 4.5f)
                    {
                        for (int i = 0; i < dolphins.Length; i++)
                        {
                            _dInPod[i] = false;
                            if (dolphins[i] != null) dolphins[i].gameObject.SetActive(false);
                        }
                        _pod = Pod.Away;
                        _nextPod = now + Random.Range(podCooldown.x, podCooldown.y);
                    }
                    break;
            }
            if (_pod == Pod.Away) return;

            Vector3 fwd = BoatForward();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 boatPos = _boat.transform.position;
            float leave = _pod == Pod.Leaving ? Mathf.Clamp01((now - _leaveT0) / 4.5f) : 0f;

            for (int i = 0; i < dolphins.Length; i++)
            {
                if (!_dInPod[i] || dolphins[i] == null) continue;
                var tr = dolphins[i];

                // Where this dolphin wants to be: its slot beside the bow wave, weaving a little.
                float lat = _dLat[i] + 1.2f * Mathf.Sin(now * 0.35f + _dPhase[i]) + leave * 14f;
                float along = _dAlong[i] + 1.5f * Mathf.Sin(now * 0.27f + _dPhase[i] * 1.7f);
                Vector3 target = boatPos + right * _dSide[i] * lat + fwd * along;
                target.y = 0f;
                Vector3 cur = _dPos[i];
                float chase = Mathf.Max(boatSpeed, 4f) + 3.5f;
                Vector3 next = Vector3.MoveTowards(new Vector3(cur.x, 0f, cur.z), target, chase * dt);
                Vector3 planar = (next - new Vector3(cur.x, 0f, cur.z));

                float water = ocean.HeightAt(next);
                float y;
                float vy;
                if (_dJumping[i])
                {
                    float u = (now - _dJumpT0[i]) / DolphinJumpTime;
                    if (u >= 1f)
                    {
                        _dJumping[i] = false;
                        _dNextJump[i] = now + Random.Range(2.2f, 6f);
                        Splash(ocean, next, 10, 0.25f, GameAudio.Sfx.DolphinSplash);
                        u = 1f;
                    }
                    float h = _dJumpH[i] + DolphinSwimDepth;
                    y = water - DolphinSwimDepth + 4f * u * (1f - u) * h;
                    vy = 4f * (1f - 2f * u) * h / DolphinJumpTime;
                }
                else
                {
                    // Cruising just under the surface with a slow rise and fall, deeper when leaving.
                    float bob = 0.18f * Mathf.Sin(now * 2.1f + _dPhase[i]);
                    y = water - DolphinSwimDepth + bob - leave * 3.5f;
                    vy = 0.18f * 2.1f * Mathf.Cos(now * 2.1f + _dPhase[i]) - leave * 1.5f;
                    if (_pod == Pod.Riding && now >= _dNextJump[i] && boatSpeed > 3f)
                    {
                        _dJumping[i] = true;
                        _dJumpT0[i] = now;
                        _dJumpH[i] = Random.Range(1.1f, 2.2f);
                        Splash(ocean, next, 8, 0.2f);
                    }
                }

                var pos = new Vector3(next.x, y, next.z);
                _dPos[i] = pos;
                Vector3 hv = dt > 0f ? planar / dt : Vector3.zero;
                if (hv.sqrMagnitude < 1f) hv = fwd * Mathf.Max(boatSpeed, 1f);
                Vector3 vel = hv + Vector3.up * vy;
                var look = Quaternion.LookRotation(vel.normalized);
                float roll = -_dSide[i] * 10f * Mathf.Sin(now * 0.9f + _dPhase[i]);
                tr.SetPositionAndRotation(pos, Quaternion.Slerp(tr.rotation, look * Quaternion.Euler(0f, 0f, roll), 1f - Mathf.Exp(-8f * dt)));
                if (_dTail[i] != null)
                    _dTail[i].localRotation = Quaternion.Euler(Mathf.Sin(now * (_dJumping[i] ? 3f : 7f) + _dPhase[i]) * 22f, 0f, 0f);
            }
        }

        private void StartPod()
        {
            _pod = Pod.Riding;
            float now = Time.time;
            _podUntil = now + Random.Range(podDuration.x, podDuration.y);
            _slowTimer = 0f;
            int count = Mathf.Clamp(Random.Range(2, 5), 1, dolphins.Length);
            Vector3 fwd = BoatForward();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 boatPos = _boat.transform.position;
            float firstSide = Random.value < 0.5f ? -1f : 1f;
            for (int i = 0; i < dolphins.Length; i++)
            {
                _dInPod[i] = i < count && dolphins[i] != null;
                if (!_dInPod[i]) continue;
                _dSide[i] = (i % 2 == 0) ? firstSide : -firstSide;
                if (count <= 2) _dSide[i] = firstSide;
                _dLat[i] = Random.Range(2.8f, 5.5f) + (i / 2) * 1.6f;
                _dAlong[i] = Random.Range(-1f, 4f) - (i / 2) * 2.2f;
                _dPhase[i] = Random.value * 10f;
                _dJumping[i] = false;
                _dNextJump[i] = now + Random.Range(2.5f, 5.5f) + i * 0.6f;
                // They arrive from behind and below, catching up with the boat.
                Vector3 start = boatPos - fwd * Random.Range(10f, 16f) + right * _dSide[i] * (_dLat[i] + 3f);
                start.y = -2.5f;
                _dPos[i] = start;
                dolphins[i].SetPositionAndRotation(start, Quaternion.LookRotation(fwd));
                dolphins[i].gameObject.SetActive(true);
            }
        }

        // ================================================================ helpers

        private Vector3 BoatForward()
        {
            if (_boat == null || _boat.Model == null) return Vector3.forward;
            return new Vector3(Mathf.Sin(_boat.Model.Heading), 0f, Mathf.Cos(_boat.Model.Heading));
        }

        /// <summary>Depth of water at a point (large if nothing solid is below).</summary>
        private float Depth(Vector3 p, OceanSystem ocean)
        {
            float sea = ocean.seaLevel;
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, sea + 40f, p.z), Vector3.down, _hits, 120f, groundMask, QueryTriggerInteraction.Ignore);
            float top = float.NegativeInfinity;
            var player = PlayerController.Instance;
            for (int i = 0; i < n; i++)
            {
                var t = _hits[i].transform;
                if (t == null) continue;
                // The boat and Asa are not the seabed.
                if (_boat != null && t.IsChildOf(_boat.transform)) continue;
                if (player != null && t.IsChildOf(player.transform)) continue;
                top = Mathf.Max(top, _hits[i].point.y);
            }
            return float.IsNegativeInfinity(top) ? 100f : sea - top;
        }

        private readonly RaycastHit[] _hits = new RaycastHit[12];

        private void Splash(OceanSystem ocean, Vector3 at, int count, float volume, GameAudio.Sfx sound = GameAudio.Sfx.FishSplash)
        {
            at.y = ocean.HeightAt(at) + 0.05f;
            Vector3 away = at + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f));
            GameFX.Sparks(at, away, splashColor, count, Random.Range(2f, 3.2f));
            var player = PlayerController.Instance;
            if (player != null && (player.transform.position - at).sqrMagnitude < 28f * 28f)
                GameAudio.Play(sound, at, Mathf.Clamp01(volume * 3f));
        }
    }
}
