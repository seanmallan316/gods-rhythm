using System.Collections;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The Moralith: an ancient sea dragon, guardian of deep truths, who lives in a deep spot out at sea.
    ///
    /// It is one continuous serpent (a single skinned body on a long chain of bones, head to tail) that
    /// swims by follow-the-leader: the head steers, its path is recorded as a trail, and every bone sits on
    /// that trail at its own distance behind the head, so the body pours along the head's path. On top of the
    /// path a travelling wave runs from head to tail: lateral undulation in the water plane plus a vertical
    /// wave that lifts sections of the back into humps that arch out of the sea and roll back along the body.
    ///
    /// Idle, it circles slowly beneath the surface around its spot, a hump breaking the water now and then.
    /// When Asa's boat comes close it swims in a smooth arc to a point in front of the boat, then rears its
    /// front third up out of the sea in an S-curve (the rest still undulating in the water), its eyes flare,
    /// it looks down at the boat and speaks (a camera shot the first time). While it is up, Interact on the
    /// boat talks to it again; after a while it dives head-first and its body pours down after it. Foam, spray
    /// and ripple rings mark every place the body breaks the surface. Having met it is saved through
    /// <see cref="WorldFlags"/>.
    ///
    /// The rig is built by the scene builder. The component's own transform stays at the dragon's home spot
    /// (the map and the dive zone use it); the bones are posed in world space every frame. Nothing on it has a
    /// collider (the boat and map raycasts ignore it). Runs before the boat so the Interact press that opens a
    /// talk can't also try to go ashore.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class Moralith : MonoBehaviour, IWorldFlag
    {
        public static Moralith Instance { get; private set; }

        [Header("Rig (assigned by the builder)")]
        [Tooltip("Holds the bones and the skinned body.")]
        public Transform body;
        [Tooltip("The body bones, head (0) to tail. Rest pose: a straight line down the Body's local -z, each bone's +z towards the head.")]
        public Transform[] spine;
        [Tooltip("Metres between neighbouring bones.")]
        public float boneSpacing = 1.55f;
        [Tooltip("Body radius at each bone (for the waterline foam).")]
        public float[] boneRadius;
        [Tooltip("Head pivot (child of bone 0, at the back of the skull).")]
        public Transform head;
        [Tooltip("Lower jaw pivot (opens around its local X).")]
        public Transform jaw;
        [Tooltip("Head frills that flutter on pivots.")]
        public Transform[] fins;
        public Transform[] seaweed;
        public Renderer[] eyes;
        public Transform[] eyeHalos;
        public Light eyeLight;
        [Tooltip("Camera framing anchor at sea level (moved and turned to face the boat for each shot).")]
        public Transform cineAnchor;
        [Tooltip("Flat foam rings on the water (scaled and faded at runtime).")]
        public Transform[] ripples;
        [Tooltip("Small detail (barnacles, seaweed, teeth) switched off beyond lodDistance.")]
        public GameObject[] detail;

        [Header("Behaviour")]
        public float riseRadius = 90f;
        [Tooltip("How close the boat must be to the reared dragon to talk to it.")]
        public float talkRadius = 80f;
        [Tooltip("Asa has to sail this far away before it will rise again.")]
        public float rearmRadius = 150f;
        [Tooltip("Seconds the neck takes to rear up out of the sea.")]
        public float riseTime = 6.5f;
        [Tooltip("Seconds of the dive before it counts as submerged again.")]
        public float sinkTime = 9f;
        [Tooltip("Seconds it stays up after a talk before diving.")]
        public float lingerTime = 25f;
        public float lodDistance = 300f;
        public float jawRest = 16f;
        public float jawRoar = 38f;
        [Tooltip("Degrees the head may turn from the neck to look at the boat.")]
        public float maxHeadLook = 40f;
        public string flagId = "moralith:met";
        public Color nameColour = new Color(0.45f, 0.95f, 1f);
        public Color eyeColour = new Color(0.35f, 0.95f, 1f);

        [Header("Swimming")]
        [Tooltip("How deep the body swims while it circles its spot.")]
        public float idleDepth = 5f;
        public float orbitRadius = 20f;
        public float idleSpeed = 3.6f;
        public float approachSpeed = 10f;
        [Tooltip("Depth of the head while it swims to the boat.")]
        public float approachDepth = 2.4f;
        [Tooltip("How far from the boat it rears up.")]
        public float standoff = 30f;
        [Tooltip("Height of the humps that break the surface now and then while it circles.")]
        public float breachHump = 6.5f;

        public enum State { Submerged, Rising, Risen, Sinking }
        public State Current => _state;
        public bool Met { get; private set; }

        // IWorldFlag
        public string FlagId => flagId;
        public bool FlagSet => Met;
        public void RestoreFlag() { Met = true; }

        private enum Mode { Idle, Approach, Rear, Hold, Dive }

        private State _state = State.Submerged;
        private Mode _mode = Mode.Idle;
        private bool _busy, _armed = true, _lockedPlayer;
        private float _rise;               // 0 = swimming, 1 = reared up
        private float _lingerUntil;
        private float _look, _lookTarget;  // head tracking weight
        private float _eye, _eyeTarget = 0.15f;
        private float _roar, _roarTarget;
        private float _jaw;
        private float _sway, _swayTarget;  // neck and head sway while reared
        private int _talks;

        private Quaternion[] _finRest, _weedRest;
        private Material[] _eyeMats;
        private float _eyeBase = 3f;
        private Vector3[] _haloScale;

        // ---- Swimming: the head (leader) and its trail.
        private const int TrailCap = 420;
        private const float TrailStep = 0.4f;
        private const float HumpWave = 30f;  // m between humps
        private const float LatWave = 20f;   // m, lateral wave length
        private Vector3[] _trail;
        private int _trailHead = -1, _trailCount;
        private Vector3 _lead, _dir = Vector3.forward;
        private float _speed, _weave;
        private Vector3 _approachTarget, _diveTarget;
        private bool _approachFinal;
        private float _humpAmp, _latAmp = 1f, _humpPhase, _latPhase;
        private float _nextBreach, _breachUntil;

        // ---- Rearing: the S-curve the head climbs.
        private const int CurveSamples = 96;
        private readonly Vector3[] _curve = new Vector3[CurveSamples];
        private readonly float[] _curveLen = new float[CurveSamples];
        private float _curveTotal, _rearDist, _rearMask;
        private Vector3 _rearBase, _rearFwd = Vector3.forward, _rearSide = Vector3.right;

        // ---- Pose.
        private Vector3[] _q, _p, _prev, _fwd, _up;
        private float[] _water, _fxNext;
        private bool _posed;

        // ---- Ripples and spray.
        private Material[] _rippleMats;
        private float[] _rippleAge, _rippleLife, _rippleR0, _rippleR1, _rippleAlpha;
        private int _nextRipple;
        private float _nextRippleAny, _nextWake, _nextSplashSfx, _nextSpray, _fxBoost;
        private bool _headAbove;

        private float _nextLod;
        private bool _detailOn = true;

        private static readonly string[] FirstLines =
        {
            "Be still, small singer. Do not fear the deep. I am the Moralith, and I have kept these waters since the first tide learned its song.",
            "Beneath your boat the sea is never silent. Whales hum the low notes, the currents carry the high ones, and the coral keeps the time. These are the songs of the deep, and they remember everything.",
            "But the Maestro has hushed the world above. His silence spreads like ink in water, and even down here I feel the old harmonies thinning.",
            "So hear the oldest truth I guard: silence can cover a song, but it can never unmake one. Every heart holds a song. Even his.",
            "Carry the Helix and listen before you strike. Free what the silence has taken, one heart at a time.",
            "And when your courage runs low, sail out to the deep water and remember: the sea is still singing for you.",
        };

        private static readonly string[][] AgainLines =
        {
            new[]
            {
                "You return, little singer. The deep has been humming of you.",
                "Remember: every heart holds a song. The silence only teaches us to listen harder.",
            },
            new[]
            {
                "The Maestro conducts a silence, not a song. But no orchestra can play with every instrument shut away.",
                "Find the hearts he has hushed and give them back their voices. That is how the silence ends.",
            },
            new[]
            {
                "Listen... can you hear it under the waves? The songs of the deep are older than the Maestro, and they will outlast him.",
                "Go on, singer. The tide is with you.",
            },
        };

        // ------------------------------------------------------------ setup

        private void Awake()
        {
            Instance = this;
            int n = spine != null ? spine.Length : 0;
            _q = new Vector3[n]; _p = new Vector3[n]; _prev = new Vector3[n]; _fwd = new Vector3[n]; _up = new Vector3[n];
            _water = new float[n]; _fxNext = new float[n];
            if (boneRadius == null || boneRadius.Length != n)
            {
                boneRadius = new float[n];
                for (int i = 0; i < n; i++) boneRadius[i] = 2f;
            }
            if (boneSpacing < 0.1f) boneSpacing = 1.5f;

            _finRest = RestRotations(fins);
            _weedRest = RestRotations(seaweed);

            // Eye glow: one runtime copy shared by both eyes, so the flare can brighten it.
            if (eyes != null && eyes.Length > 0 && eyes[0] != null && eyes[0].sharedMaterial != null)
            {
                var src = eyes[0].sharedMaterial;
                if (src.HasProperty("_Intensity")) _eyeBase = src.GetFloat("_Intensity");
                var mat = new Material(src) { name = src.name + " (Moralith runtime)" };
                _eyeMats = new[] { mat };
                foreach (var r in eyes) if (r != null) r.sharedMaterial = mat;
            }
            _haloScale = new Vector3[eyeHalos != null ? eyeHalos.Length : 0];
            for (int i = 0; i < _haloScale.Length; i++) if (eyeHalos[i] != null) _haloScale[i] = eyeHalos[i].localScale;
            if (eyeLight != null) { eyeLight.intensity = 0f; eyeLight.enabled = false; }

            int rn = ripples != null ? ripples.Length : 0;
            _rippleMats = new Material[rn];
            _rippleAge = new float[rn]; _rippleLife = new float[rn]; _rippleR0 = new float[rn]; _rippleR1 = new float[rn]; _rippleAlpha = new float[rn];
            for (int i = 0; i < rn; i++)
            {
                _rippleAge[i] = -1f;
                if (ripples[i] == null) continue;
                var r = ripples[i].GetComponent<Renderer>();
                if (r != null && r.sharedMaterial != null)
                {
                    _rippleMats[i] = new Material(r.sharedMaterial) { name = "Moralith Ripple (runtime)" };
                    r.sharedMaterial = _rippleMats[i];
                }
                ripples[i].gameObject.SetActive(false);
            }

            _trail = new Vector3[TrailCap];
            ResetSwim(Random.Range(0f, Mathf.PI * 2f));
            _rise = 0f;
            _nextBreach = Time.time + Random.Range(6f, 12f);
        }

        private static Quaternion[] RestRotations(Transform[] ts)
        {
            var r = new Quaternion[ts != null ? ts.Length : 0];
            for (int i = 0; i < r.Length; i++) r[i] = ts[i] != null ? ts[i].localRotation : Quaternion.identity;
            return r;
        }

        /// <summary>Puts the head on its circle (CCW) with the body laid out behind it along the circle.</summary>
        private void ResetSwim(float angle)
        {
            Vector3 c = transform.position;
            float R = Mathf.Max(6f, orbitRadius);
            float y = c.y - idleDepth;
            _trailHead = -1;
            _trailCount = 0;
            for (int k = TrailCap - 1; k >= 0; k--)
            {
                float a = angle - k * TrailStep / R;
                TrailPush(new Vector3(c.x + Mathf.Cos(a) * R, y, c.z + Mathf.Sin(a) * R));
            }
            _lead = TrailGet(0);
            _dir = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            _speed = idleSpeed;
            _mode = Mode.Idle;
            _rearMask = 0f;
            _sway = _swayTarget = 0f;
            _posed = false;
        }

        private void OnEnable()
        {
            WorldFlags.Register(this);
            // A routine cut short by a disable can't resume: start over, circling below.
            if (_trail != null && (_state != State.Submerged || _mode != Mode.Idle))
            {
                _state = State.Submerged;
                _busy = false;
                _rise = 0f;
                _lookTarget = 0f;
                _eyeTarget = 0.15f;
                _roarTarget = 0f;
                if (_mode != Mode.Idle) { _mode = Mode.Idle; _rearMask = 0f; _swayTarget = 0f; }
            }
        }

        private void OnDisable()
        {
            WorldFlags.Unregister(this);
            if (_lockedPlayer && PlayerController.Instance != null) PlayerController.Instance.InputLocked = false;
            _lockedPlayer = false;
            _busy = false;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_eyeMats != null) foreach (var m in _eyeMats) if (m != null) Destroy(m);
            if (_rippleMats != null) foreach (var m in _rippleMats) if (m != null) Destroy(m);
        }

        // ------------------------------------------------------------ queries

        /// <summary>The Moralith if pressing Interact now would talk to it (Asa on the boat, close, it is up).</summary>
        public static Moralith FindTalkable(PlayerController player)
        {
            var m = Instance;
            return m != null && m.CanTalk(player) ? m : null;
        }

        public bool CanTalk(PlayerController pc)
        {
            if (pc == null || !pc.IsOnBoat || pc.InputLocked) return false;
            if (_state != State.Risen || _busy || !isActiveAndEnabled) return false;
            if (TitleScreen.Active || HUD.IsMenuOpen || DialogueBox.IsOpen || SunkenTreasure.HaulInProgress) return false;
            Vector3 d = pc.transform.position - _rearBase;
            d.y = 0f;
            return d.magnitude < talkRadius;
        }

        private float FlatDistance(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private Vector3 TargetPoint()
        {
            var boat = WorldQuery.OccupiedBoat();
            if (boat != null) return boat.transform.position + Vector3.up * 1.2f;
            var pc = PlayerController.Instance;
            return pc != null ? pc.transform.position + Vector3.up * 1f : transform.position + transform.forward * 40f;
        }

        // ------------------------------------------------------------ behaviour

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            var pc = PlayerController.Instance;
            float dist = pc != null ? FlatDistance(pc.transform.position) : float.MaxValue;

            if (!_armed && _state == State.Submerged && dist > rearmRadius) _armed = true;

            switch (_state)
            {
                case State.Submerged:
                    if (_armed && pc != null && pc.IsOnBoat && dist < riseRadius && !pc.InputLocked && !TitleScreen.Active &&
                        !HUD.IsMenuOpen && !DialogueBox.IsOpen && !SunkenTreasure.HaulInProgress &&
                        !(ThirdPersonCamera.Instance != null && ThirdPersonCamera.Instance.InCinematic))
                    {
                        StartCoroutine(RiseRoutine(!Met));
                        break;
                    }
                    if (Time.time >= _nextBreach && _mode == Mode.Idle)
                    {
                        _nextBreach = Time.time + Random.Range(12f, 20f);
                        if (NearCamera(450f)) _breachUntil = Time.time + Random.Range(6f, 9f);
                    }
                    break;

                case State.Risen:
                    if (!_busy)
                    {
                        if (CanTalk(pc) && Time.frameCount != DialogueBox.LastClosedFrame && GameInput.Current.InteractPressed)
                        {
                            StartCoroutine(TalkRoutine(false));
                            break;
                        }
                        if (dist > rearmRadius) _lingerUntil = Mathf.Min(_lingerUntil, Time.time + 2f);
                        if (Time.time >= _lingerUntil && !DialogueBox.IsOpen) StartCoroutine(SinkRoutine());
                    }
                    break;
            }

            UpdateWaves(dt);
            Swim(dt);
            UpdateRipples(Time.deltaTime);
            UpdateLod();
        }

        private bool NearCamera(float range)
        {
            var cam = Camera.main;
            return cam == null || (cam.transform.position - transform.position).sqrMagnitude < range * range;
        }

        private IEnumerator RiseRoutine(bool firstMeeting)
        {
            _busy = true;
            _armed = false;
            _state = State.Rising;
            var pc = PlayerController.Instance;
            var boat = WorldQuery.OccupiedBoat();

            if (firstMeeting && pc != null && !pc.InputLocked) { pc.InputLocked = true; _lockedPlayer = true; }
            if (firstMeeting && boat != null && boat.Model != null) boat.Model.LowerSail();

            // The sea trembles, and something huge turns towards the boat.
            if (firstMeeting) HUD.ShowMessage("The sea begins to tremble...", 2.2f);
            GameAudio.Play(GameAudio.Sfx.ThunderFar, Vector3.zero, 0.85f, 0.5f);
            Vector3 c = WaterAt(_lead);
            SpawnRipple(c, 3f, 26f, 3.2f, 0.7f);
            GameFX.Ring(c + Vector3.up * 0.3f, new Color(0.75f, 0.95f, 1f), 9f, 64, 1.1f);

            _mode = Mode.Approach;
            _approachFinal = false;
            UpdateApproachTarget();
            float lead = firstMeeting ? 1.8f : 1.0f;
            float nextRumble = 0f;
            for (float t = 0f; ; t += Time.deltaTime)
            {
                UpdateApproachTarget();
                float shake = t < lead ? 0.05f + 0.06f * t / lead : 0.06f;
                ThirdPersonCamera.Instance?.Shake(shake);
                if (t >= nextRumble) { nextRumble = t + 2.4f; GameAudio.Play(GameAudio.Sfx.ThunderFar, Vector3.zero, 0.35f, 0.42f); }
                Vector3 toB = _rearBase - _lead; toB.y = 0f;
                if (t > lead && ((_approachFinal && toB.magnitude < 5f) || t > lead + 16f)) break;
                yield return null;
            }

            // It rears up out of the sea in a great S, spray pouring off it.
            BuildRearCurve(TargetPoint());
            _mode = Mode.Rear;
            _rearDist = 0f;
            _swayTarget = 0f;
            float rt = firstMeeting ? riseTime : riseTime * 0.75f;
            if (firstMeeting) AimShot(_rearBase, new Vector3(-20f, 3.5f, 0.62f), new Vector3(15f, 2.5f, 0.5f), 14f, rt + 2.6f, 1);
            GameAudio.Play(GameAudio.Sfx.Splash, Vector3.zero, 1f, 0.45f);
            GameAudio.Play(GameAudio.Sfx.WardenRoar, Vector3.zero, 0.6f, 0.38f);
            Vector3 b = WaterAt(_rearBase);
            SpawnRipple(b, 4f, 30f, 3.5f, 0.8f);
            GameFX.Ring(b + Vector3.up * 0.4f, new Color(0.9f, 1f, 1f), 11f, 72, 1.3f);
            bool bigRing = false;
            float nextBoatSplash = 0f;
            for (float t = 0f; t < rt; t += Time.deltaTime)
            {
                float u = t / rt;
                float e = 1f - Mathf.Pow(1f - u, 2.2f); // fast out of the water, slowing as it towers up
                _rearDist = _curveTotal * e;
                _rearMask = _rearDist;
                _rise = e;
                _fxBoost = 0.5f * (1f - u);
                _lookTarget = u > 0.55f ? 1f : 0f;
                ThirdPersonCamera.Instance?.Shake(Mathf.Lerp(0.38f, 0.08f, u));
                if (Time.time >= _nextSpray && SurfSpray.Instance != null)
                {
                    _nextSpray = Time.time + Mathf.Lerp(0.08f, 0.3f, u);
                    SurfSpray.Instance.Burst(b + Random.insideUnitSphere * 2.5f, Random.onUnitSphere, Mathf.Lerp(9f, 5f, u), 1f - 0.5f * u);
                }
                if (!bigRing && u > 0.3f)
                {
                    bigRing = true;
                    SpawnRipple(b, 6f, 42f, 4f, 0.85f);
                    GameFX.Ring(b + Vector3.up * 0.4f, new Color(0.9f, 1f, 1f), 14f, 72, 1.4f);
                    GameAudio.Play(GameAudio.Sfx.DolphinSplash, Vector3.zero, 1f, 0.5f);
                }
                // The swell reaches the boat: spray over the bow and a jolt.
                if (boat != null && t >= nextBoatSplash && u > 0.25f && u < 0.85f)
                {
                    nextBoatSplash = t + 0.55f;
                    Vector3 bp = boat.transform.position;
                    Vector3 outward = bp - _rearBase; outward.y = 0f;
                    if (outward.sqrMagnitude < 0.01f) outward = Vector3.forward;
                    SurfSpray.Instance?.Burst(WaterAt(bp) - outward.normalized * 1.2f, -outward, 2.5f, 0.9f);
                    ThirdPersonCamera.Instance?.Shake(0.22f);
                }
                yield return null;
            }
            _rearDist = _curveTotal;
            _rearMask = _curveTotal;
            _mode = Mode.Hold;
            _rise = 1f;
            _fxBoost = 0f;
            _swayTarget = 1f;
            _state = State.Risen;
            _lookTarget = 1f;

            // Its eyes flare and it roars.
            _eyeTarget = 1f;
            _roarTarget = 1f;
            if (eyes != null)
                foreach (var eye in eyes)
                    if (eye != null) GameFX.Sparks(eye.transform.position, eye.transform.position - (head != null ? head.forward : Vector3.forward), eyeColour, 24, 5f);
            GameAudio.Play(GameAudio.Sfx.WardenRoar, Vector3.zero, 1f, 0.42f);
            GameAudio.Play(GameAudio.Sfx.Thunder, Vector3.zero, 0.35f, 0.45f);
            ThirdPersonCamera.Instance?.Shake(0.35f);
            for (float t = 0f; t < 1.7f; t += Time.deltaTime) yield return null;
            _roarTarget = 0f;
            _eyeTarget = 0.6f;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime) yield return null;

            if (firstMeeting)
            {
                yield return TalkBody(true);
                if (_lockedPlayer && pc != null && !DialogueBox.IsOpen) pc.InputLocked = false;
                _lockedPlayer = false;
                HUD.ShowMessage($"Press {GameInput.InteractKey} to speak with the Moralith again.", 3f);
            }
            else HUD.ShowMessage($"The Moralith rises from the deep. Press {GameInput.InteractKey} to speak with it.", 3f);

            _eyeTarget = 0.4f;
            _lingerUntil = Time.time + lingerTime;
            _busy = false;
        }

        /// <summary>Where to rear up: between the boat and the dragon's spot, standoff metres from the boat.</summary>
        private void UpdateApproachTarget()
        {
            Vector3 boatP = TargetPoint(); boatP.y = 0f;
            Vector3 away = transform.position - boatP; away.y = 0f;
            if (away.sqrMagnitude < 4f) { away = _lead - boatP; away.y = 0f; }
            if (away.sqrMagnitude < 1e-4f) away = Vector3.forward;
            away.Normalize();
            Vector3 B = boatP + away * standoff;
            B.y = WaterY(B) - approachDepth;
            _rearBase = B;
            // Come in from behind the spot so it arrives facing the boat.
            Vector3 W = B + away * 14f;
            W.y = B.y - 0.6f;
            Vector3 rel = _lead - B; rel.y = 0f;
            if (!_approachFinal && Vector3.Dot(rel, -away) < -6f) _approachFinal = true;
            _approachTarget = _approachFinal ? B : W;
        }

        private IEnumerator TalkRoutine(bool first)
        {
            _busy = true;
            yield return TalkBody(first);
            _lingerUntil = Time.time + lingerTime;
            _busy = false;
        }

        private IEnumerator TalkBody(bool first)
        {
            string[] lines = first ? FirstLines : AgainLines[_talks++ % AgainLines.Length];
            _eyeTarget = 0.85f;
            _lookTarget = 1f;
            // Placeholder voice: a deep, slowed rumble under the first words.
            GameAudio.Play(GameAudio.Sfx.WardenRoar, Vector3.zero, 0.5f, 0.5f);

            // Hold a shot from just behind and beside the boat, looking up at the reared dragon.
            Vector3 shot = new Vector3(-7f, 5f, 6f);
            AimShot(_rearBase + _rearFwd * 3f, shot, shot + new Vector3(1.5f, 0.6f, -2f), 17f, 60f, 2);

            bool done = false;
            if (DialogueBox.Open("The Moralith", lines, nameColour, this, 0.5f, () => done = true))
            {
                while (!done) yield return null;
            }
            else
            {
                HUD.ShowMessage(lines[0], 4f);
                VoiceLines.Speak("The Moralith", lines[0]);
                for (float t = 0f; t < 4f; t += Time.deltaTime) yield return null;
            }
            if (first) Met = true;
            ReleaseShot();
            _eyeTarget = 0.4f;
        }

        private IEnumerator SinkRoutine()
        {
            _busy = true;
            _state = State.Sinking;
            _eyeTarget = 0.15f;
            _lookTarget = 0.3f;
            _swayTarget = 0f;
            GameAudio.Play(GameAudio.Sfx.ThunderFar, Vector3.zero, 0.5f, 0.45f);
            SpawnRipple(WaterAt(_rearBase), 4f, 30f, 5f, 0.5f);

            // Dive head-first, curving away to one side of the boat, deep under.
            float sign = Random.value < 0.5f ? -1f : 1f;
            Vector3 dTarget = _rearBase + _rearFwd * 4f + _rearSide * (sign * 30f);
            dTarget.y = WaterY(dTarget) - idleDepth - 9f;
            _diveTarget = dTarget;
            int n = _curve.Length;
            Vector3 endT = _curve[n - 1] - _curve[n - 3];
            _dir = endT.sqrMagnitude > 1e-6f ? endT.normalized : _rearFwd;
            _speed = 3f;
            _mode = Mode.Dive;
            _headAbove = true;

            for (float t = 0f; t < sinkTime; t += Time.deltaTime)
            {
                float u = t / sinkTime;
                _rise = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.5f));
                if (u > 0.3f) _lookTarget = 0f;
                // Once well under, it heads home and the body keeps pouring down after it.
                if (_mode == Mode.Dive && t > 2.5f && _lead.y < WaterY(_lead) - idleDepth - 2f) _mode = Mode.Idle;
                yield return null;
            }
            if (_mode == Mode.Dive) _mode = Mode.Idle;
            _rise = 0f;
            _state = State.Submerged;
            _nextBreach = Time.time + Random.Range(10f, 16f);
            _busy = false;
        }

        // ------------------------------------------------------------ camera

        /// <summary>
        /// A camera shot from the boat's side of the dragon, anchored at sea level at <paramref name="at"/> and
        /// facing the boat. zMode: 0 = z offsets in metres, 1 = z is a fraction of the boat distance,
        /// 2 = z is metres past the boat.
        /// </summary>
        private void AimShot(Vector3 at, Vector3 start, Vector3 end, float lookHeight, float duration, int zMode)
        {
            var cam = ThirdPersonCamera.Instance;
            if (cam == null || cineAnchor == null) return;
            cineAnchor.position = new Vector3(at.x, WaterY(at), at.z);
            Vector3 to = TargetPoint() - cineAnchor.position;
            to.y = 0f;
            float d = Mathf.Max(20f, to.magnitude);
            cineAnchor.rotation = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to.normalized : _rearFwd);
            if (zMode == 1) { start.z *= d; end.z *= d; }
            else if (zMode == 2) { start.z += d; end.z += d; }
            cam.PlayCinematic(cineAnchor, start, end, lookHeight, duration);
        }

        /// <summary>Ends a held shot (a zero-length cinematic hands the camera straight back).</summary>
        private void ReleaseShot()
        {
            var cam = ThirdPersonCamera.Instance;
            if (cam == null || cineAnchor == null || !cam.InCinematic) return;
            Vector3 off = cineAnchor.InverseTransformPoint(cam.transform.position);
            cam.PlayCinematic(cineAnchor, off, off, 15f, 0.01f);
        }

        // ------------------------------------------------------------ water

        private static Vector3 WaterAt(Vector3 p)
        {
            return new Vector3(p.x, WaterY(p), p.z);
        }

        private static float WaterY(Vector3 p)
        {
            return OceanSystem.Instance != null ? OceanSystem.Instance.HeightAt(p) : 0f;
        }

        private void SpawnRipple(Vector3 at, float r0, float r1, float life, float alpha)
        {
            if (ripples == null || ripples.Length == 0) return;
            int i = _nextRipple;
            _nextRipple = (_nextRipple + 1) % ripples.Length;
            if (ripples[i] == null) return;
            ripples[i].position = WaterAt(at) + Vector3.up * 0.35f;
            ripples[i].rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            _rippleAge[i] = 0f;
            _rippleLife[i] = Mathf.Max(0.5f, life);
            _rippleR0[i] = r0;
            _rippleR1[i] = r1;
            _rippleAlpha[i] = alpha;
            ripples[i].localScale = new Vector3(r0, 1f, r0);
            ripples[i].gameObject.SetActive(true);
        }

        private void UpdateRipples(float dt)
        {
            if (ripples == null) return;
            for (int i = 0; i < ripples.Length; i++)
            {
                if (ripples[i] == null || _rippleAge[i] < 0f) continue;
                _rippleAge[i] += dt;
                float u = _rippleAge[i] / _rippleLife[i];
                if (u >= 1f) { _rippleAge[i] = -1f; ripples[i].gameObject.SetActive(false); continue; }
                float r = Mathf.Lerp(_rippleR0[i], _rippleR1[i], 1f - (1f - u) * (1f - u));
                ripples[i].localScale = new Vector3(r, 1f, r);
                Vector3 p = ripples[i].position;
                p.y = WaterY(p) + 0.35f;
                ripples[i].position = p;
                var m = _rippleMats[i];
                if (m != null)
                {
                    float a = _rippleAlpha[i] * Mathf.SmoothStep(0f, 1f, Mathf.Min(u / 0.12f, 1f)) * (1f - u);
                    var col = new Color(1f, 1f, 1f, a);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", col);
                }
            }
        }

        /// <summary>Spray, foam rings and splashes wherever the body breaks the surface.</summary>
        private void WaterFx(float dt)
        {
            int n = _p.Length;
            if (n < 2 || !NearCamera(420f)) return;
            float now = Time.time;
            bool prevAbove = false;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = _p[i];
                float w = WaterY(p);
                bool above = p.y > w;
                if (i == 0)
                {
                    // The head plunging in on the dive: a big splash.
                    if (_headAbove && !above && _state == State.Sinking)
                    {
                        Vector3 hc = new Vector3(p.x, w, p.z);
                        SurfSpray.Instance?.Burst(hc, -_fwd[0], 9f, 1f);
                        SpawnRipple(hc, 4f, 32f, 4.5f, 0.8f);
                        GameFX.Ring(hc + Vector3.up * 0.4f, new Color(0.9f, 1f, 1f), 12f, 64, 1.3f);
                        GameAudio.Play(GameAudio.Sfx.Splash, hc, 1f, 0.5f);
                        ThirdPersonCamera.Instance?.Shake(0.18f);
                    }
                    _headAbove = above;
                }
                else if (above != prevAbove && now >= _fxNext[i])
                {
                    // Where the body passes through the surface, between bone i-1 and i.
                    float a0 = _p[i - 1].y - _water[i - 1], a1 = p.y - w;
                    float den = a0 - a1;
                    float u = Mathf.Abs(den) > 1e-5f ? Mathf.Clamp01(a0 / den) : 0.5f;
                    Vector3 c = Vector3.Lerp(_p[i - 1], p, u);
                    c.y = Mathf.Lerp(_water[i - 1], w, u);
                    float r = Radius(i);
                    float spd = dt > 1e-4f ? (_p[i] - _prev[i]).magnitude / dt : 0f;
                    float power = Mathf.Clamp01(0.25f + spd / 10f + _fxBoost);
                    Vector3 side = Vector3.Cross(Vector3.up, _fwd[i]);
                    if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                    if (SurfSpray.Instance != null) SurfSpray.Instance.Burst(c, (i & 1) == 0 ? side : -side, r * 2.2f, power);
                    _fxNext[i] = now + Mathf.Lerp(0.75f, 0.16f, power);
                    if (now >= _nextRippleAny)
                    {
                        _nextRippleAny = now + 0.2f;
                        SpawnRipple(c, r * 1.1f, r * 3.5f + 5f, 3.2f, 0.15f + 0.5f * power);
                    }
                    if (power > 0.5f && now >= _nextSplashSfx && NearCamera(140f))
                    {
                        _nextSplashSfx = now + Random.Range(1.2f, 2.4f);
                        GameAudio.Play(GameAudio.Sfx.DolphinSplash, c, 0.7f * power, 0.55f);
                    }
                }
                _water[i] = w;
                prevAbove = above;
            }

            // A back skimming along just under the surface leaves a trail of foam rings.
            if (now >= _nextWake)
            {
                _nextWake = now + 0.3f;
                int i = Random.Range(1, n);
                float r = Radius(i);
                float depth = _water[i] - _p[i].y;
                float spd = dt > 1e-4f ? (_p[i] - _prev[i]).magnitude / dt : 0f;
                if (depth > -r * 0.5f && depth < r * 1.1f && spd > 1.2f)
                    SpawnRipple(new Vector3(_p[i].x, _water[i], _p[i].z), r * 0.9f, r * 2.6f + 3f, 2.8f, Mathf.Clamp01(0.12f + spd / 25f));
            }
        }

        private float Radius(int i) => boneRadius != null && i < boneRadius.Length ? boneRadius[i] : 2f;

        // ------------------------------------------------------------ swimming

        private void UpdateWaves(float dt)
        {
            float hT, lT, hs, ls;
            switch (_mode)
            {
                case Mode.Approach: hT = 5.5f; lT = 1.8f; hs = 5f; ls = 6f; break;
                case Mode.Rear: hT = 3.5f; lT = 1.2f; hs = 3f; ls = 3f; break;
                case Mode.Hold: hT = 3.2f; lT = 1f; hs = 2.2f; ls = 2.5f; break;
                case Mode.Dive: hT = 2.5f; lT = 1.4f; hs = 3f; ls = 4f; break;
                default: hT = Time.time < _breachUntil ? breachHump : 0f; lT = 1.2f; hs = 2.5f; ls = 3f; break;
            }
            _humpAmp = Mathf.MoveTowards(_humpAmp, hT, dt * 1.4f);
            _latAmp = Mathf.MoveTowards(_latAmp, lT, dt * 0.6f);
            const float TwoPi = Mathf.PI * 2f;
            _humpPhase = Mathf.Repeat(_humpPhase + dt * TwoPi * hs / HumpWave, TwoPi);
            _latPhase = Mathf.Repeat(_latPhase + dt * TwoPi * ls / LatWave, TwoPi);
            if (_mode == Mode.Dive || _mode == Mode.Idle) _rearMask = Mathf.MoveTowards(_rearMask, 0f, dt * 4f);
            _sway = Mathf.MoveTowards(_sway, _swayTarget, dt * 0.5f);
        }

        private void Swim(float dt)
        {
            if (_trail == null) return;
            float t = Time.time;
            Vector3 home = transform.position;
            switch (_mode)
            {
                case Mode.Idle:
                {
                    Vector3 rel = _lead - home; rel.y = 0f;
                    float ang = rel.sqrMagnitude > 0.01f ? Mathf.Atan2(rel.z, rel.x) : 0f;
                    float R = orbitRadius + 4f * Mathf.Sin(t * 0.047f);
                    float a2 = ang + 0.6f;
                    Vector3 tgt = home + new Vector3(Mathf.Cos(a2), 0f, Mathf.Sin(a2)) * R;
                    tgt.y = WaterY(tgt) - idleDepth + 1.2f * Mathf.Sin(t * 0.11f);
                    Steer(tgt, idleSpeed, 30f, 0.35f, dt, 16f);
                    break;
                }
                case Mode.Approach:
                    Steer(_approachTarget, approachSpeed, 55f, 0.3f, dt, 9f);
                    break;
                case Mode.Rear:
                    _lead = CurveAt(_rearDist);
                    break;
                case Mode.Hold:
                    break;
                case Mode.Dive:
                    // Pure follow-the-leader: the body pours over the arch and down the head's path.
                    Steer(_diveTarget, 8.5f, 50f, 0.95f, dt, 0f);
                    break;
            }
            TrailFollow();
        }

        private void Steer(Vector3 target, float speed, float turnDeg, float maxV, float dt, float weaveDeg)
        {
            Vector3 want = target - _lead;
            if (want.sqrMagnitude < 0.25f) want = _dir;
            want.Normalize();
            want.y = Mathf.Clamp(want.y, -maxV, maxV);
            if (want.sqrMagnitude < 1e-6f) want = _dir;
            want.Normalize();
            _dir = Vector3.RotateTowards(_dir, want, turnDeg * Mathf.Deg2Rad * dt, 0f);
            if (_dir.sqrMagnitude < 1e-6f) _dir = Vector3.forward;
            _dir.Normalize();
            _speed = Mathf.MoveTowards(_speed, speed, 3f * dt);
            _weave += dt * 0.6f * Mathf.Clamp(_speed / Mathf.Max(0.5f, idleSpeed), 0.6f, 2.2f);
            Vector3 move = Quaternion.AngleAxis(Mathf.Sin(_weave) * weaveDeg, Vector3.up) * _dir;
            _lead += move * (_speed * dt);
        }

        private void TrailPush(Vector3 p)
        {
            _trailHead = (_trailHead + 1) % TrailCap;
            _trail[_trailHead] = p;
            if (_trailCount < TrailCap) _trailCount++;
        }

        /// <summary>The k-th newest trail point (0 = newest).</summary>
        private Vector3 TrailGet(int k)
        {
            if (_trailCount == 0) return _lead;
            k = Mathf.Clamp(k, 0, _trailCount - 1);
            return _trail[((_trailHead - k) % TrailCap + TrailCap) % TrailCap];
        }

        /// <summary>Lays trail points every TrailStep metres along the way the head has come.</summary>
        private void TrailFollow()
        {
            Vector3 last = TrailGet(0);
            Vector3 d = _lead - last;
            float m = d.magnitude;
            int guard = 0;
            while (m >= TrailStep && guard++ < 256)
            {
                last += d * (TrailStep / m);
                TrailPush(last);
                d = _lead - last;
                m = d.magnitude;
            }
        }

        /// <summary>The point s metres back along the trail from the head.</summary>
        private Vector3 TrailAt(float s)
        {
            if (_trailCount == 0) return _lead;
            Vector3 n0 = TrailGet(0);
            float d0 = Vector3.Distance(_lead, n0);
            if (s <= d0) return d0 > 1e-5f ? Vector3.Lerp(_lead, n0, s / d0) : n0;
            float x = (s - d0) / TrailStep;
            int k = Mathf.FloorToInt(x);
            if (k >= _trailCount - 1)
            {
                Vector3 a = TrailGet(_trailCount - 1);
                Vector3 b = TrailGet(Mathf.Max(0, _trailCount - 2));
                Vector3 dir = a - b;
                if (dir.sqrMagnitude < 1e-8f) dir = -_dir;
                return a + dir.normalized * ((x - (_trailCount - 1)) * TrailStep);
            }
            return Vector3.Lerp(TrailGet(k), TrailGet(k + 1), x - k);
        }

        // ------------------------------------------------------------ rearing curve

        /// <summary>The S the neck climbs: up out of the sea, back a little, then over towards the boat.</summary>
        private void BuildRearCurve(Vector3 boatP)
        {
            Vector3 b0 = _lead;
            Vector3 h = _dir; h.y = 0f;
            Vector3 f = boatP - b0; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) f = h;
            if (f.sqrMagnitude < 1e-4f) f = transform.forward;
            f.Normalize();
            if (h.sqrMagnitude < 1e-4f) h = f;
            h.Normalize();
            float wl = WaterY(b0);
            Vector3 o = b0 + h * 2.2f;
            o.y = wl;
            Vector3 toBoat = boatP - o; toBoat.y = 0f;
            float k = Mathf.Clamp((toBoat.magnitude - 12f) / 18f, 0.4f, 1f);

            // (forward towards the boat, height above the sea)
            float[] kx = { 1.8f, 2.4f, 1.6f, 0.6f, 1.2f, 3.2f, 5.6f, 7.6f };
            float[] ky = { 3.4f, 7.5f, 11.5f, 15f, 18.2f, 20f, 20.3f, 19.2f };
            var ctrl = new Vector3[2 + kx.Length];
            ctrl[0] = b0;
            ctrl[1] = b0 + h * 2.2f + Vector3.up * 1.2f;
            for (int j = 0; j < kx.Length; j++) ctrl[2 + j] = o + f * (kx[j] * k) + Vector3.up * ky[j];

            _curveLen[0] = 0f;
            for (int i = 0; i < CurveSamples; i++)
            {
                _curve[i] = Spline(ctrl, i / (CurveSamples - 1f));
                if (i > 0) _curveLen[i] = _curveLen[i - 1] + Vector3.Distance(_curve[i], _curve[i - 1]);
            }
            _curveTotal = Mathf.Max(1f, _curveLen[CurveSamples - 1]);
            _rearBase = o;
            _rearFwd = f;
            _rearSide = Vector3.Cross(Vector3.up, f).normalized;
        }

        private Vector3 CurveAt(float d)
        {
            d = Mathf.Clamp(d, 0f, _curveTotal);
            int lo = 0, hi = CurveSamples - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (_curveLen[mid] < d) lo = mid; else hi = mid;
            }
            float seg = _curveLen[hi] - _curveLen[lo];
            float u = seg > 1e-6f ? Mathf.Clamp01((d - _curveLen[lo]) / seg) : 0f;
            return Vector3.Lerp(_curve[lo], _curve[hi], u);
        }

        /// <summary>Uniform Catmull-Rom through the points (clamped ends), t in 0..1.</summary>
        private static Vector3 Spline(Vector3[] p, float t)
        {
            int n = p.Length;
            if (n == 1) return p[0];
            int segs = n - 1;
            float f = Mathf.Clamp01(t) * segs;
            int i = Mathf.Min(Mathf.FloorToInt(f), segs - 1);
            float u = f - i;
            Vector3 p0 = p[Mathf.Max(i - 1, 0)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(i + 2, n - 1)];
            float u2 = u * u, u3 = u2 * u;
            return 0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (-p0 + 3f * p1 - 3f * p2 + p3) * u3);
        }

        // ------------------------------------------------------------ LOD

        private void UpdateLod()
        {
            if (Time.unscaledTime < _nextLod) return;
            _nextLod = Time.unscaledTime + 0.3f;
            var cam = Camera.main;
            bool on = cam == null || (cam.transform.position - transform.position).sqrMagnitude < lodDistance * lodDistance;
            if (on == _detailOn || detail == null) return;
            _detailOn = on;
            foreach (var g in detail) if (g != null) g.SetActive(on);
        }

        // ------------------------------------------------------------ animation

        private static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Height of the travelling humps at s metres behind the head.</summary>
        private float Hump(float s, float start, float length)
        {
            if (_humpAmp < 0.01f) return 0f;
            float env = Smooth(start, start + 9f, s) * (1f - 0.35f * Smooth(length - 12f, length, s));
            float v = 0.5f + 0.5f * Mathf.Sin(Mathf.PI * 2f * s / HumpWave - _humpPhase);
            return _humpAmp * env * v * v;
        }

        /// <summary>Sideways offset of the travelling lateral wave at s metres behind the head.</summary>
        private float Lateral(float s, float start, float length)
        {
            float env = Smooth(start - 4f, start + 10f, s) * (0.35f + 0.65f * Mathf.Clamp01(s / length));
            return _latAmp * env * Mathf.Sin(Mathf.PI * 2f * s / LatWave - _latPhase);
        }

        /// <summary>
        /// Lays the bones along the trail. Each segment takes the trail's direction there, tilted by the
        /// travelling waves, and keeps its length, so the body never stretches. Frames are carried from the
        /// tail to the head (no twist flips), leaning back upright wherever the body is not vertical.
        /// </summary>
        private void PoseBody(float t)
        {
            int n = spine != null ? spine.Length : 0;
            if (n < 2) return;
            float seg = boneSpacing;
            float length = seg * (n - 1);
            for (int i = 0; i < n; i++) _q[i] = TrailAt(i * seg);

            _p[0] = _q[0];
            Vector3 lastC = _dir;
            Vector3 prevSide = Vector3.Cross(Vector3.up, _dir);
            prevSide = prevSide.sqrMagnitude > 1e-4f ? prevSide.normalized : Vector3.right;
            float start = Mathf.Max(7f, _rearMask + 3f);
            float hPrev = Hump(0f, start, length), lPrev = Lateral(0f, start, length);
            for (int i = 1; i < n; i++)
            {
                Vector3 c = _q[i - 1] - _q[i];
                if (c.sqrMagnitude < 1e-8f) c = lastC;
                c.Normalize();
                lastC = c;
                Vector3 side = Vector3.Cross(Vector3.up, c);
                if (side.sqrMagnitude < 0.01f) side = prevSide; else side.Normalize();
                prevSide = side;
                float s = i * seg;
                float hh = Hump(s, start, length), ll = Lateral(s, start, length);
                float a = Mathf.Asin(Mathf.Clamp((hh - hPrev) / seg, -0.8f, 0.8f)) * Mathf.Rad2Deg;
                float b = Mathf.Asin(Mathf.Clamp((ll - lPrev) / seg, -0.6f, 0.6f)) * Mathf.Rad2Deg;
                hPrev = hh;
                lPrev = ll;
                Vector3 dir = Quaternion.AngleAxis(-b, Vector3.up) * (Quaternion.AngleAxis(a, side) * c);
                _p[i] = _p[i - 1] - dir * seg;
            }

            // The reared neck sways gently, most at the head.
            if (_sway > 0.001f && _rearMask > 1f)
                for (int i = 0; i < n; i++)
                {
                    float s = i * seg;
                    if (s >= _rearMask) break;
                    float w = 1f - s / _rearMask;
                    w = w * w * _sway;
                    Vector3 off = _rearSide * (Mathf.Sin(t * 0.55f - s * 0.08f) * 0.8f)
                                  + _rearFwd * (Mathf.Sin(t * 0.37f + 1.3f - s * 0.05f) * 0.5f)
                                  + Vector3.up * (Mathf.Sin(t * 0.71f + 0.4f) * 0.3f);
                    _p[i] += off * w;
                }

            for (int i = 0; i < n; i++)
            {
                Vector3 f = i == 0 ? _p[0] - _p[1] : i == n - 1 ? _p[n - 2] - _p[n - 1] : _p[i - 1] - _p[i + 1];
                if (f.sqrMagnitude < 1e-8f) f = i > 0 ? _fwd[i - 1] : _dir;
                _fwd[i] = f.normalized;
            }

            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, _fwd[n - 1]);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.ProjectOnPlane(Vector3.forward, _fwd[n - 1]);
            up.Normalize();
            _up[n - 1] = up;
            for (int i = n - 2; i >= 0; i--)
            {
                up = Quaternion.FromToRotation(_fwd[i + 1], _fwd[i]) * up;
                Vector3 upW = Vector3.ProjectOnPlane(Vector3.up, _fwd[i]);
                float m = upW.magnitude;
                if (m > 0.2f) up = Vector3.Slerp(up, upW / m, 0.12f * m);
                up = Vector3.ProjectOnPlane(up, _fwd[i]);
                if (up.sqrMagnitude < 1e-6f) up = m > 1e-3f ? upW : Vector3.Cross(_fwd[i], Vector3.right);
                if (up.sqrMagnitude < 1e-6f) up = Vector3.Cross(_fwd[i], Vector3.forward);
                up.Normalize();
                _up[i] = up;
            }

            for (int i = 0; i < n; i++)
                if (spine[i] != null) spine[i].SetPositionAndRotation(_p[i], Quaternion.LookRotation(_fwd[i], _up[i]));
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            float t = Time.time;
            int n = spine != null ? spine.Length : 0;
            if (n < 2) return;

            PoseBody(t);
            if (!_posed)
            {
                _posed = true;
                for (int i = 0; i < n; i++) _prev[i] = _p[i];
            }
            WaterFx(dt);
            for (int i = 0; i < n; i++) _prev[i] = _p[i];

            _look = Mathf.MoveTowards(_look, _lookTarget, dt * 0.6f);
            _roar = Mathf.MoveTowards(_roar, _roarTarget, dt * (_roarTarget > _roar ? 3f : 1.2f));
            _eye = Mathf.MoveTowards(_eye, _eyeTarget, dt * (_eyeTarget > _eye ? 2.5f : 0.8f));

            // The head follows the neck, turns to look down at Asa and sways while it speaks.
            if (head != null && spine[0] != null)
            {
                Quaternion baseRot = spine[0].rotation;
                Quaternion rot = baseRot;
                if (_look > 0.001f)
                {
                    Vector3 to = TargetPoint() - head.position;
                    if (to.sqrMagnitude > 1f)
                    {
                        Quaternion want = Quaternion.LookRotation(to.normalized, Vector3.up);
                        want = Quaternion.RotateTowards(baseRot, want, maxHeadLook);
                        rot = Quaternion.Slerp(baseRot, want, _look);
                    }
                }
                float sw = 0.25f + 0.75f * _sway;
                rot = Quaternion.AngleAxis(Mathf.Sin(t * 0.83f) * 4f * sw, Vector3.up) *
                      Quaternion.AngleAxis(Mathf.Sin(t * 0.61f + 0.7f) * 3f * sw, rot * Vector3.right) * rot;
                rot = Quaternion.AngleAxis(-18f * _roar, rot * Vector3.right) * rot;
                if (DialogueBox.IsOpen && ReferenceEquals(DialogueBox.Owner, this))
                    rot = Quaternion.AngleAxis(Mathf.Sin(t * 1.6f) * 2.5f, rot * Vector3.right) * rot;
                head.rotation = rot;
            }

            // Jaw: open in a resting snarl, wide for the roar, working while it speaks; closed while it swims.
            if (jaw != null)
            {
                float talk = 0f;
                if (DialogueBox.IsOpen && ReferenceEquals(DialogueBox.Owner, this))
                {
                    // The recorded voice works the jaw by its loudness; unvoiced lines chew along while typing.
                    if (DialogueBox.IsVoiced) talk = DialogueBox.VoiceLevel * 16f;
                    else if (DialogueBox.IsTyping) talk = (Mathf.Sin(t * 8.5f) * 0.5f + 0.5f) * 12f;
                }
                float want = Mathf.Lerp(jawRest, jawRoar, _roar) * Mathf.Lerp(0.25f, 1f, _rise) + talk;
                _jaw = Mathf.Lerp(_jaw, want, 1f - Mathf.Exp(-10f * dt));
                jaw.localRotation = Quaternion.Euler(_jaw, 0f, 0f);
            }

            // Head frills ripple; seaweed sways with the wind.
            float wind = WindSystem.Instance != null ? WindSystem.Instance.strength : 0.6f;
            if (fins != null)
                for (int i = 0; i < fins.Length; i++)
                    if (fins[i] != null)
                        fins[i].localRotation = _finRest[i] * Quaternion.Euler(Mathf.Sin(t * 1.6f + i * 0.9f) * 4f, 0f, Mathf.Sin(t * 1.2f + i * 0.7f) * 6f * (0.5f + wind));
            if (seaweed != null)
                for (int i = 0; i < seaweed.Length; i++)
                    if (seaweed[i] != null)
                        seaweed[i].localRotation = _weedRest[i] * Quaternion.Euler(Mathf.Sin(t * 1.4f + i * 1.3f) * (5f + 6f * wind), 0f, Mathf.Sin(t * 1.1f + i * 0.8f) * (6f + 8f * wind));

            // Eyes: a steady glow that flares when it rises and speaks.
            if (_eyeMats != null)
                foreach (var m in _eyeMats)
                    if (m != null && m.HasProperty("_Intensity")) m.SetFloat("_Intensity", _eyeBase * (0.6f + 2.4f * _eye));
            if (eyeHalos != null)
                for (int i = 0; i < eyeHalos.Length; i++)
                {
                    if (eyeHalos[i] == null) continue;
                    bool on = _eye > 0.05f;
                    if (eyeHalos[i].gameObject.activeSelf != on) eyeHalos[i].gameObject.SetActive(on);
                    eyeHalos[i].localScale = _haloScale[i] * (0.4f + 1.4f * _eye + Mathf.Sin(t * 3f) * 0.05f);
                }
            if (eyeLight != null)
            {
                eyeLight.intensity = 6f * _eye * _rise;
                bool on = eyeLight.intensity > 0.05f;
                if (eyeLight.enabled != on) eyeLight.enabled = on;
            }
        }
    }
}
