using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A villager: idles, ambles around its home spot, turns to look at Asa when she comes near,
    /// breathes and bobs, and talks when Asa presses Interact close by. What it says can change once
    /// a Singing Stone is restored and again once the Grey Warden is freed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Villager : MonoBehaviour
    {
        /// <summary>Every active villager (the context prompt and the talk check read this).</summary>
        public static readonly List<Villager> All = new List<Villager>();

        public string displayName = "Villager";
        public Color nameColor = new Color(1f, 0.78f, 0.42f);
        [Tooltip("What they say before anything has been restored.")]
        [TextArea(2, 4)] public string[] lines = new string[0];
        [Tooltip("Said instead once a Singing Stone has been restored (empty = keep the lines above).")]
        [TextArea(2, 4)] public string[] linesAfterStone = new string[0];
        [Tooltip("Said instead once the Grey Warden has been freed (empty = fall back to the stone lines).")]
        [TextArea(2, 4)] public string[] linesAfterWarden = new string[0];
        [Tooltip("Pitch of the little voice blips while the text types (lower = deeper voice).")]
        public float voicePitch = 1.8f;

        [Header("Behaviour")]
        public float talkRange = 2.2f;
        [Tooltip("Within this distance they stop wandering and turn to watch Asa.")]
        public float noticeRange = 5.5f;
        public float wanderRadius = 2.5f;
        public float walkSpeed = 0.9f;
        public Vector2 idleSeconds = new Vector2(2.5f, 6f);
        public float turnSpeed = 6f;
        public LayerMask groundMask = ~0;

        [Header("Look")]
        [Tooltip("Child that bobs, breathes and waddles (the whole model).")]
        public Transform body;
        [Tooltip("Eye parts that squash shut to blink.")]
        public Transform[] eyes = new Transform[0];
        [Tooltip("Optional prop that spins in the wind (a pinwheel), around its local Z.")]
        public Transform spinner;
        [Tooltip("Breaths per second and how much the chest swells.")]
        public float breathRate = 0.35f;
        public float breathAmount = 0.025f;
        [Tooltip("How high each step bounces.")]
        public float stepBounce = 0.05f;

        [Header("Face (optional)")]
        [Tooltip("Upper lids / lash lines that slide down over the eyes as they blink (same order as the eyes).")]
        public Transform[] lids = new Transform[0];
        [Tooltip("How far the lids drop and come forward when the eyes are shut.")]
        public float lidDrop = 0.02f;
        public float lidForward = 0.014f;
        [Tooltip("Mouth shown while quiet and between syllables.")]
        public GameObject mouthClosed;
        [Tooltip("Open mouth that flaps while their words type out.")]
        public GameObject mouthOpen;
        [Tooltip("Brows that bob up with the chatter.")]
        public Transform[] brows = new Transform[0];
        [Tooltip("Head that nods and tilts while they talk.")]
        public Transform head;

        /// <summary>True while the dialogue box is showing this villager's lines.</summary>
        public bool IsTalking => DialogueBox.IsOpen && ReferenceEquals(DialogueBox.Owner, this);

        private Vector3 _home;
        private Vector3 _target;
        private bool _walking;
        private float _idleUntil;
        private float _walkPhase, _walkBlend;
        private float _yaw, _wantYaw;
        private float _seed;
        private float _blinkAt, _blinkT = -1f;
        private Vector3 _bodyPos, _bodyScale = Vector3.one;
        private Quaternion _bodyRot = Quaternion.identity;
        private Vector3[] _eyeScale = new Vector3[0];
        private Vector3[] _lidPos = new Vector3[0], _lidScale = new Vector3[0], _browPos = new Vector3[0];
        private Quaternion[] _lidRot = new Quaternion[0];
        private Vector3 _mouthOpenScale = Vector3.one;
        private Quaternion _headRot = Quaternion.identity;
        private float _mouthAmount, _nextSyllable, _syllable, _talkBlend;
        private readonly RaycastHit[] _hits = new RaycastHit[12];

        private void Awake()
        {
            _home = transform.position;
            _yaw = _wantYaw = transform.eulerAngles.y;
            _seed = Random.value * 100f;
            _idleUntil = Time.time + Random.Range(0.5f, idleSeconds.y);
            _blinkAt = Time.time + Random.Range(1f, 4f);
            if (body != null)
            {
                _bodyPos = body.localPosition;
                _bodyScale = body.localScale;
                _bodyRot = body.localRotation;
            }
            _eyeScale = new Vector3[eyes.Length];
            for (int i = 0; i < eyes.Length; i++) if (eyes[i] != null) _eyeScale[i] = eyes[i].localScale;
            if (lids == null) lids = new Transform[0];
            if (brows == null) brows = new Transform[0];
            _lidPos = new Vector3[lids.Length];
            _lidScale = new Vector3[lids.Length];
            _lidRot = new Quaternion[lids.Length];
            for (int i = 0; i < lids.Length; i++)
                if (lids[i] != null) { _lidPos[i] = lids[i].localPosition; _lidScale[i] = lids[i].localScale; _lidRot[i] = lids[i].localRotation; }
            _browPos = new Vector3[brows.Length];
            for (int i = 0; i < brows.Length; i++) if (brows[i] != null) _browPos[i] = brows[i].localPosition;
            if (mouthOpen != null) { _mouthOpenScale = mouthOpen.transform.localScale; mouthOpen.SetActive(false); }
            if (mouthClosed != null) mouthClosed.SetActive(true);
            if (head != null) _headRot = head.localRotation;
        }

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        /// <summary>
        /// The villager Asa would talk to if she pressed Interact now, or null. A free boat in boarding
        /// range wins (the boat takes the same button), as does anything that locks her input.
        /// </summary>
        public static Villager FindTalkable(PlayerController player)
        {
            if (player == null || player.IsOnBoat || player.IsClimbing || player.InputLocked) return null;
            if (TitleScreen.Active || HUD.IsMenuOpen || DialogueBox.IsOpen) return null;
            if (HelixController.Instance != null && HelixController.Instance.IsOut) return null;
            Vector3 p = player.transform.position;
            if (WorldQuery.FreeBoatInReach(p) != null) return null;
            Villager best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < All.Count; i++)
            {
                var v = All[i];
                if (v == null || !v.isActiveAndEnabled) continue;
                Vector3 d = v.transform.position - p;
                if (Mathf.Abs(d.y) > 2f) continue;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist <= v.talkRange && dist < bestD) { best = v; bestD = dist; }
            }
            return best;
        }

        /// <summary>The lines for the current state of the island.</summary>
        public string[] CurrentLines()
        {
            if (WorldQuery.WardenFreed() && HasLines(linesAfterWarden)) return linesAfterWarden;
            if (WorldQuery.StoneRestored() && HasLines(linesAfterStone)) return linesAfterStone;
            return lines;
        }

        private static bool HasLines(string[] l)
        {
            if (l == null) return false;
            foreach (var s in l) if (!string.IsNullOrEmpty(s)) return true;
            return false;
        }

        public void Talk()
        {
            if (DialogueBox.Open(displayName, CurrentLines(), nameColor, this, voicePitch))
            {
                _walking = false;
                FaceTowards(PlayerController.Instance != null ? PlayerController.Instance.transform.position : transform.position + transform.forward);
            }
        }

        private void Update()
        {
            var player = PlayerController.Instance;
            float dt = Time.deltaTime;
            bool talking = IsTalking;

            // Talk on Interact (not on the frame a dialogue just closed, or the same press would reopen it).
            if (!talking && player != null && Time.frameCount != DialogueBox.LastClosedFrame &&
                GameInput.Current.InteractPressed && FindTalkable(player) == this)
            {
                Talk();
                talking = IsTalking;
            }

            bool noticed = false;
            if (player != null && !player.IsOnBoat)
            {
                Vector3 d = player.transform.position - transform.position;
                d.y = 0f;
                noticed = d.magnitude < noticeRange;
            }

            if (talking || noticed)
            {
                _walking = false;
                if (player != null) FaceTowards(player.transform.position);
                _idleUntil = Time.time + Random.Range(idleSeconds.x * 0.5f, idleSeconds.x);
            }
            else if (_walking)
            {
                Walk(dt);
            }
            else if (Time.time >= _idleUntil)
            {
                if (PickTarget()) _walking = true;
                else _idleUntil = Time.time + Random.Range(idleSeconds.x, idleSeconds.y);
            }

            _yaw = Mathf.LerpAngle(_yaw, _wantYaw, 1f - Mathf.Exp(-turnSpeed * dt));
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            Animate(dt, talking);
        }

        private void FaceTowards(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) _wantYaw = Quaternion.LookRotation(d).eulerAngles.y;
        }

        // ------------------------------------------------------------------ wandering

        private bool PickTarget()
        {
            if (wanderRadius <= 0.05f) return false;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector2 r = Random.insideUnitCircle * wanderRadius;
                Vector3 t = _home + new Vector3(r.x, 0f, r.y);
                Vector3 from = transform.position + Vector3.up * 0.5f;
                Vector3 to = t + Vector3.up * 0.5f;
                Vector3 dir = to - from;
                dir.y = 0f;
                float len = dir.magnitude;
                if (len < 0.6f) continue;
                // Something in the way (a barrel, a lamp post, a wall)?
                if (Blocked(from, dir / len, len + 0.35f)) continue;
                // Ground there, above the sea?
                if (!GroundAt(t, out float gy)) continue;
                if (Mathf.Abs(gy - transform.position.y) > 1.2f) continue;
                if (OceanSystem.Instance != null && OceanSystem.Instance.HeightAt(t) > gy - 0.15f) continue;
                _target = new Vector3(t.x, gy, t.z);
                return true;
            }
            return false;
        }

        private void Walk(float dt)
        {
            Vector3 to = _target - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.12f)
            {
                _walking = false;
                _idleUntil = Time.time + Random.Range(idleSeconds.x, idleSeconds.y);
                return;
            }
            Vector3 dir = to / dist;
            FaceTowards(transform.position + dir);
            // Ease in: don't start moving until mostly turned.
            float facing = Mathf.Clamp01(Vector3.Dot(transform.forward, dir));
            float step = Mathf.Min(dist, walkSpeed * facing * facing * dt);
            if (Blocked(transform.position + Vector3.up * 0.5f, dir, step + 0.45f))
            {
                _walking = false;
                _idleUntil = Time.time + Random.Range(idleSeconds.x, idleSeconds.y);
                return;
            }
            Vector3 p = transform.position + dir * step;
            if (GroundAt(p, out float gy)) p.y = Mathf.Lerp(transform.position.y, gy, 1f - Mathf.Exp(-15f * dt));
            transform.position = p;
            _walkPhase += step * 5.5f; // about one bounce every 0.57 m
        }

        private bool Blocked(Vector3 from, Vector3 dir, float dist)
        {
            int n = Physics.RaycastNonAlloc(from, dir, _hits, dist, groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if (c == null || c.transform.IsChildOf(transform)) continue;
                if (_hits[i].normal.y > 0.7f) continue; // walkable ground, not a wall
                return true;
            }
            return false;
        }

        private bool GroundAt(Vector3 p, out float y)
        {
            y = p.y;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 2f, Vector3.down, _hits, 5f, groundMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if (c == null || c.transform.IsChildOf(transform)) continue;
                if (c.GetComponentInParent<PlayerController>() != null || c.GetComponentInParent<Villager>() != null) continue;
                if (_hits[i].distance < best) { best = _hits[i].distance; y = _hits[i].point.y; found = true; }
            }
            return found;
        }

        // ------------------------------------------------------------------ animation

        private void Animate(float dt, bool talking)
        {
            float t = Time.time + _seed;
            _walkBlend = Mathf.MoveTowards(_walkBlend, _walking ? 1f : 0f, dt * 5f);

            if (body != null)
            {
                float breath = Mathf.Sin(t * breathRate * Mathf.PI * 2f) * breathAmount;
                float hop = Mathf.Abs(Mathf.Sin(_walkPhase)) * stepBounce * _walkBlend;
                float waddle = Mathf.Sin(_walkPhase) * 6f * _walkBlend;
                // While their words type out they bounce a little, as if chattering.
                float chatter = talking && DialogueBox.IsSpeaking ? Mathf.Abs(Mathf.Sin(Time.unscaledTime * 14f)) * 0.035f * (DialogueBox.IsVoiced ? 0.4f + 0.6f * DialogueBox.VoiceLevel : 1f) : 0f;
                float sway = Mathf.Sin(t * 0.6f) * 1.5f * (1f - _walkBlend);

                body.localPosition = _bodyPos + new Vector3(0f, hop + chatter, 0f);
                body.localScale = Vector3.Scale(_bodyScale, new Vector3(1f + breath * 0.5f, 1f + breath - chatter * 0.6f, 1f + breath * 0.5f));
                body.localRotation = _bodyRot * Quaternion.Euler(0f, 0f, waddle + sway);
            }

            // Blink every few seconds (now and then a double blink).
            if (_blinkT < 0f && Time.time >= _blinkAt) _blinkT = 0f;
            float open = 1f;
            if (_blinkT >= 0f)
            {
                _blinkT += dt;
                open = Mathf.Abs(_blinkT / 0.07f - 1f);
                if (_blinkT >= 0.14f)
                {
                    open = 1f;
                    _blinkT = -1f;
                    _blinkAt = Time.time + (Random.value < 0.2f ? 0.2f : Random.Range(2f, 5f));
                }
            }
            for (int i = 0; i < eyes.Length; i++)
            {
                if (eyes[i] == null) continue;
                var s = _eyeScale[i];
                eyes[i].localScale = new Vector3(s.x, s.y * Mathf.Max(open, 0.1f), s.z);
            }
            float shut = Mathf.Clamp01((1f - Mathf.Max(open, 0.1f)) / 0.9f);
            for (int i = 0; i < lids.Length; i++)
            {
                if (lids[i] == null) continue;
                lids[i].localPosition = _lidPos[i] + _lidRot[i] * new Vector3(0f, -shut * lidDrop, shut * lidForward);
                lids[i].localScale = new Vector3(_lidScale[i].x, _lidScale[i].y * (1f - 0.65f * shut), _lidScale[i].z);
            }

            AnimateTalk(dt, talking);

            if (spinner != null)
            {
                float wind = WindSystem.Instance != null ? WindSystem.Instance.strength : 0.6f;
                spinner.Rotate(0f, 0f, (220f + 380f * wind) * dt, Space.Self);
            }
        }

        /// <summary>Mouth flaps in syllables while the dialogue types this villager's words; the head nods
        /// and the brows bob along, then everything settles back when the text has finished.</summary>
        private void AnimateTalk(float dt, bool talking)
        {
            bool typing = talking && DialogueBox.IsSpeaking;
            float now = Time.unscaledTime;
            // A recorded voice drives the mouth by its loudness; otherwise syllables flap while the text types.
            if (typing && DialogueBox.IsVoiced) _syllable = DialogueBox.VoiceLevel;
            else if (typing && now >= _nextSyllable)
            {
                // A new syllable: mostly open, now and then a small one or a closed beat.
                float r = Random.value;
                _syllable = r < 0.18f ? 0f : r < 0.45f ? Random.Range(0.35f, 0.6f) : Random.Range(0.7f, 1f);
                _nextSyllable = now + Random.Range(0.07f, 0.15f);
            }
            float want = typing ? _syllable : 0f;
            _mouthAmount = Mathf.Lerp(_mouthAmount, want, 1f - Mathf.Exp(-30f * dt));
            _talkBlend = Mathf.MoveTowards(_talkBlend, talking ? 1f : 0f, dt * 3f);

            bool showOpen = mouthOpen != null && _mouthAmount > 0.2f;
            if (mouthOpen != null)
            {
                if (mouthOpen.activeSelf != showOpen) mouthOpen.SetActive(showOpen);
                if (showOpen) mouthOpen.transform.localScale = new Vector3(_mouthOpenScale.x * (0.85f + 0.15f * _mouthAmount), _mouthOpenScale.y * (0.35f + 0.65f * _mouthAmount), _mouthOpenScale.z);
            }
            if (mouthClosed != null && mouthClosed.activeSelf == showOpen) mouthClosed.SetActive(!showOpen);

            for (int i = 0; i < brows.Length; i++)
                if (brows[i] != null) brows[i].localPosition = _browPos[i] + new Vector3(0f, _mouthAmount * 0.008f + _talkBlend * 0.004f, 0f);

            if (head != null)
            {
                float t = now + _seed;
                float nod = (Mathf.Sin(t * 7.3f) * 3f * _mouthAmount) + _talkBlend * 2f;
                float tilt = Mathf.Sin(t * 1.1f) * 4f * _talkBlend;
                head.localRotation = _headRot * Quaternion.Euler(nod, 0f, tilt);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.6f);
            Vector3 home = Application.isPlaying ? _home : transform.position;
            Gizmos.DrawWireSphere(home, wanderRadius);
            Gizmos.color = new Color(0.4f, 1f, 0.6f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, talkRange);
        }
    }

    /// <summary>
    /// Cheap, cached questions about the world for prompts and NPCs: is a song stone restored, is the
    /// Warden freed, which boat is free / occupied. Re-scans the scene every couple of seconds.
    /// </summary>
    public static class WorldQuery
    {
        private static BoatController[] _boats;
        private static SongStone[] _stones;
        private static GreyWarden[] _wardens;
        private static float _nextScan = -1f;

        private static void Scan()
        {
            float now = Time.unscaledTime;
            // Rescan on a timer, and whenever the clock went backwards (a new play session).
            if (_boats != null && now < _nextScan && now > _nextScan - 3f) return;
            _nextScan = now + 2f;
            _boats = Object.FindObjectsByType<BoatController>(FindObjectsSortMode.None);
            _stones = Object.FindObjectsByType<SongStone>(FindObjectsSortMode.None);
            _wardens = Object.FindObjectsByType<GreyWarden>(FindObjectsSortMode.None);
        }

        /// <summary>True once any Singing Stone has been restored.</summary>
        public static bool StoneRestored()
        {
            Scan();
            foreach (var s in _stones) if (s != null && s.Restored) return true;
            return false;
        }

        /// <summary>True once any Grey Warden has been freed.</summary>
        public static bool WardenFreed()
        {
            Scan();
            foreach (var w in _wardens) if (w != null && w.Current == GreyWarden.State.Freed) return true;
            return false;
        }

        /// <summary>An unoccupied boat that pressing Interact at <paramref name="playerPos"/> would board (same test as BoatController).</summary>
        public static BoatController FreeBoatInReach(Vector3 playerPos)
        {
            Scan();
            foreach (var b in _boats)
                if (b != null && b.isActiveAndEnabled && !b.Occupied && Vector3.Distance(playerPos, b.transform.position) < b.boardRange)
                    return b;
            return null;
        }

        /// <summary>The boat Asa is sailing, or null.</summary>
        public static BoatController OccupiedBoat()
        {
            Scan();
            foreach (var b in _boats) if (b != null && b.Occupied) return b;
            return null;
        }
    }
}
