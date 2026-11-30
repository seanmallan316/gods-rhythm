using System.Collections;
using GodsRhythm.Core.Locomotion;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Darach, "the Oakheart": a forest-spirit Clydesdale of living wood who lives in a hidden glade in the north
    /// woods of the home island. Asa earns his trust in three saved steps (world flags):
    ///   1. "darach:approached": come near quietly (crouch or walk). Running, rolling or jumping within ~12 m spooks
    ///      him: he snorts, stamps and trots off to another spot in the glade.
    ///   2. "darach:calmed": play any learned Helix song near him; he lowers his head.
    ///   3. "darach:trusted": give him a sweetroot (Interact). He kneels, a Celtic saddle blanket appears, and from
    ///      then on Interact beside him mounts.
    /// Riding: the stick steers (camera relative, heavy turning and momentum), walk / trot by tilt, the roll / hop
    /// button spurs him into a gallop, Jump leaps, Interact dismounts (Asa slides off to the side). He follows the
    /// ground, won't climb cliffs or go into deep water (he stops at the shore and rears), and collides with walls.
    /// Once trusted, hold the Helix and play T T T to call him: he gallops over from anywhere on the home island.
    /// Everything is procedural: PrototypeSceneBuilder.Darach.cs builds the skinned model and rig; this script poses
    /// it every frame (a quadruped gait with 4-beat walk, diagonal trot and 3-beat gallop with suspension, head bob,
    /// mane, tail and fetlock feathers on springs). Debug: <see cref="DebugTrust"/>.
    /// </summary>
    [DefaultExecutionOrder(-20)] // moves before the player and poses before the camera (Asa rides on the seat bone)
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public sealed class DarachHorse : MonoBehaviour
    {
        public const string FlagApproached = "darach:approached";
        public const string FlagCalmed = "darach:calmed";
        public const string FlagTrusted = "darach:trusted";

        public static DarachHorse Instance { get; private set; }

        [Header("Rig (assigned by the builder)")]
        public Transform model;
        public Transform body;
        public Transform pelvis, chest, neck1, neck2, head, forelock, mane1, mane2;
        [Tooltip("FL, FR, HL, HR")] public Transform[] legUpper = new Transform[4];
        public Transform[] legLower = new Transform[4];
        public Transform[] legCannon = new Transform[4];
        public Transform[] legHoof = new Transform[4];
        public Transform[] legFeather = new Transform[4];
        public Transform[] tail = new Transform[0];
        public Transform tailTip;
        [Tooltip("Asa's seat (his feet pivot sits here; a child of the body bone).")]
        public Transform seat;
        [Tooltip("Where Starlight Purr sits while Asa rides.")]
        public Transform purrSeat;
        [Tooltip("The Celtic saddle blanket, shown once Darach trusts Asa.")]
        public GameObject saddle;
        public Mesh leafParticleMesh;
        public Material leafParticleMaterial;

        [Header("Places")]
        [Tooltip("Spots in the glade (world). [0] is home.")]
        public Vector3[] gladeSpots = new Vector3[0];
        public Vector3 islandCentre = Vector3.zero;
        [Tooltip("Calling works while Asa is this close to the island centre.")]
        public float islandRadius = 70f;

        [Header("Feel")]
        public float walkSpeed = 1.8f;
        public float trotSpeed = 4.6f;
        public float gallopSpeed = 9.5f;
        public float gravity = 20f;
        [Tooltip("Upward speed of a leap (about 1.25 m high).")]
        public float leapSpeed = 7f;
        public float spookRadius = 12f;
        public float approachRadius = 4f;
        public float interactReach = 3.4f;
        public float songRadius = 14f;

        public bool Approached => _approached;
        public bool Calmed => _calmed;
        public bool Trusted => _trusted;
        /// <summary>Asa is on (or getting on / off) Darach.</summary>
        public bool Ridden => _ride != Ride.None;
        public float Speed => _speed;
        /// <summary>The Interact prompt for <see cref="FindInteractable"/>.</summary>
        public string InteractLabel => _trusted ? "Ride" : "Give Sweetroot";

        // ------------------------------------------------------------ state
        private enum Mode { Graze, Wander, Spook, Flee, Calm, Eat, Kneel, Called, Wait, Home, Ridden }
        private enum Ride { None, Mounting, Riding, Dismounting }

        private Mode _mode = Mode.Graze;
        private float _modeT;
        private Ride _ride = Ride.None;
        private bool _approached, _calmed, _trusted;

        private CharacterController _cc;
        private float _yaw, _yawVel, _wantYaw;
        private float _speed, _targetSpeed, _vy, _airT;
        private bool _grounded = true;
        private bool _spur;
        private float _spurIdle;
        private Vector3 _target;
        private float _nextWander = 6f;
        private Vector3 _lastSafe;
        private float _safeT, _stuckT, _progressDist, _awayT;
        private float _lastCallNote = -1f, _lastCallTime = -10f;
        private bool _lookAtAsa;
        private Vector3 _lookPoint;
        private bool _toldSpook, _toldListen, _toldRoots, _toldWater, _toldRide;
        private Coroutine _routine;

        // ------------------------------------------------------------ animation
        private static readonly float[] WalkOff = { 0.25f, 0.75f, 0f, 0.5f };   // lateral 4-beat: HL, FL, HR, FR
        private static readonly float[] TrotOff = { 0f, 0.5f, 0.5f, 0f };       // diagonal pairs: FL+HR, FR+HL
        private static readonly float[] GallopOff = { 0.32f, 0.6f, 0f, 0.3f };  // 3-beat: HL, then HR+FL, then FR; suspension
        private const float WalkDuty = 0.62f, TrotDuty = 0.42f, GallopDuty = 0.3f;
        private const float WalkAmp = 24f, TrotAmp = 25f, GallopAmp = 28f;
        private const float WalkStride = 1.7f, TrotStride = 2.6f, GallopStride = 4.0f;

        private float _phase, _wW = 1f, _wT, _wG, _legMove;
        private readonly float[] _prevP = new float[4];
        private readonly float[] _legLift = new float[4];
        private float _graze, _grazeT, _calm, _calmT, _eat, _eatT, _kneel, _kneelT, _air, _rearT, _stampT = -1f, _tossT = -1f;
        private float _lookYaw, _slope, _roll;
        private Vector3 _bodyRest, _hindPivot, _prevBodyPos;
        private float _bodyUpVel, _bodyUpAcc;
        private float _swishT = 3f, _swishSide = 1f, _swishAge = 9f;
        private float _moteT, _leafT;

        private struct DSpring
        {
            public float X, V;
            public void Step(float target, float k, float c, float dt)
            {
                V += (k * (target - X) - c * V) * dt;
                X += V * dt;
            }
        }
        private readonly DSpring[] _maneX = new DSpring[3], _maneZ = new DSpring[3];
        private DSpring[] _tailX = new DSpring[0], _tailZ = new DSpring[0];
        private readonly DSpring[] _feather = new DSpring[4];

        private ParticleSystem _leafPs;
        private static readonly Color Sap = new Color(0.45f, 1f, 0.38f);
        private static readonly Color[] LeafColours =
        {
            new Color(0.34f, 0.52f, 0.2f), new Color(0.46f, 0.6f, 0.24f), new Color(0.62f, 0.36f, 0.16f), new Color(0.48f, 0.32f, 0.18f),
        };

        // rider
        private PlayerVisual _riderVis;
        private Transform _riderBody;
        private Transform[] _riderLimbs;
        private int[] _riderGroup;
        private readonly Quaternion[] _limbTargets = new Quaternion[4];
        private float _riderDip, _riderDipVel;

        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        // ------------------------------------------------------------ save flags
        private sealed class Flag : IWorldFlag
        {
            private readonly string _id;
            private readonly System.Func<bool> _get;
            private readonly System.Action _set;
            public Flag(string id, System.Func<bool> get, System.Action set) { _id = id; _get = get; _set = set; }
            public string FlagId => _id;
            public bool FlagSet => _get();
            public void RestoreFlag() => _set();
        }
        private Flag[] _flags;

        // =================================================================== lifecycle

        private void Awake()
        {
            Instance = this;
            _cc = GetComponent<CharacterController>();
            _yaw = _wantYaw = transform.eulerAngles.y;
            _lastSafe = transform.position;
            Sweetroot.Spent = 0;
            _flags = new[]
            {
                new Flag(FlagApproached, () => _approached, () => _approached = true),
                new Flag(FlagCalmed, () => _calmed, () => { _approached = true; _calmed = true; }),
                new Flag(FlagTrusted, () => _trusted, RestoreTrusted),
            };
            if (body != null) { _bodyRest = body.localPosition; _prevBodyPos = body.position; }
            // The hind hips (rearing pivot), in the model's space.
            _hindPivot = _bodyRest + (pelvis != null ? pelvis.localPosition : new Vector3(0f, 0f, -0.45f)) + new Vector3(0f, -0.1f, -0.37f);
            int n = tail != null ? tail.Length : 0;
            _tailX = new DSpring[n];
            _tailZ = new DSpring[n];
            if (saddle != null) saddle.SetActive(false);
            _nextWander = Random.Range(5f, 10f);
            MakeLeafParticles();
            if (_pendingDebugTrust) { _pendingDebugTrust = false; RestoreTrusted(); }
        }

        private void OnEnable()
        {
            if (_flags != null) foreach (var f in _flags) WorldFlags.Register(f);
            GameSession.SongPlayed += OnSong;
        }

        private void OnDisable()
        {
            if (_flags != null) foreach (var f in _flags) WorldFlags.Unregister(f);
            GameSession.SongPlayed -= OnSong;
            if (StarlightPurr.RideAnchor == purrSeat) StarlightPurr.RideAnchor = null;
            var cam = ThirdPersonCamera.Instance;
            if (cam != null && _ride != Ride.None) cam.Riding = false;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void RestoreTrusted()
        {
            _approached = _calmed = _trusted = true;
            Sweetroot.Spent = Mathf.Max(Sweetroot.Spent, 1);
            if (saddle != null) saddle.SetActive(true);
        }

        /// <summary>Dev/testing: Darach trusts Asa right away (all three steps, saddle on).</summary>
        public static void DebugTrust()
        {
            var d = Instance != null ? Instance : Object.FindFirstObjectByType<DarachHorse>();
            if (d == null)
            {
                // Called before the scene woke up: apply it as soon as Darach exists.
                _pendingDebugTrust = true;
                Debug.LogWarning("[God's Rhythm] DebugTrust: Darach isn't awake yet; he will trust Asa when he is.");
                return;
            }
            d.RestoreTrusted();
            if (d._mode != Mode.Ridden) d.SetMode(Mode.Wait);
            Debug.Log("[God's Rhythm] DebugTrust: Darach trusts Asa (approached, calmed, trusted).");
            HUD.ShowMessage("(Debug) Darach trusts you.", 2f);
        }
        private static bool _pendingDebugTrust;

        /// <summary>Dev/testing: mount Darach now if Asa is within 12 m (skips the reach check). True if it started.</summary>
        public static bool DebugMount()
        {
            var d = Instance != null ? Instance : Object.FindFirstObjectByType<DarachHorse>();
            var pc = PlayerController.Instance;
            if (d == null || pc == null) return false;
            if (!d._trusted) d.RestoreTrusted();
            string why = d.BlockReason(pc, false);
            if (why != null) { Debug.LogWarning("[God's Rhythm] DebugMount: can't mount: " + why); return false; }
            if (Flat(pc.transform.position - d.transform.position).magnitude > 12f) { Debug.LogWarning("[God's Rhythm] DebugMount: Asa is too far away."); return false; }
            d.StartMount(pc);
            return true;
        }

        [ContextMenu("Debug: Trust Asa")]
        private void DebugTrustMenu() => DebugTrust();

        [ContextMenu("Debug: Mount")]
        private void DebugMountMenu() => DebugMount();

        /// <summary>Darach, if Asa can press Interact on him right now (to ride, or to give a sweetroot).</summary>
        public static DarachHorse FindInteractable(PlayerController pc)
        {
            var d = Instance;
            if (d == null || pc == null || !d.isActiveAndEnabled) return null;
            return d.BlockReason(pc, true) == null ? d : null;
        }

        /// <summary>Why Asa can't press Interact on Darach right now (null = he can).</summary>
        private string BlockReason(PlayerController pc, bool checkReach)
        {
            if (pc == null) return "no player";
            if (_ride != Ride.None) return "already riding";
            string why = InteractBlock(pc);
            if (why != null) return why;
            if (_mode == Mode.Kneel || _mode == Mode.Eat || _mode == Mode.Spook || _mode == Mode.Flee) return "busy (" + _mode + ")";
            if (checkReach)
            {
                // Measured to the nearest point of his body (he is 2.5 m long), not to his middle.
                Vector3 local = transform.InverseTransformPoint(pc.transform.position);
                local.y = 0f;
                local.z = Mathf.Sign(local.z) * Mathf.Max(0f, Mathf.Abs(local.z) - 0.9f);
                if (local.magnitude > interactReach) return "too far (" + local.magnitude.ToString("0.0") + " m from his side)";
            }
            if (_trusted || (_calmed && Sweetroot.Held > 0)) return null;
            return _calmed ? "no sweetroot to give" : "not trusted yet";
        }

        private string InteractBlock(PlayerController pc)
        {
            if (pc.IsOnBoat) return "on the boat";
            if (pc.IsClimbing) return "climbing";
            if (pc.InputLocked) return "input locked";
            var st = pc.Motor != null ? pc.Motor.State : MoveState.Grounded;
            if (st == MoveState.Air || st == MoveState.Swimming || st == MoveState.Climbing || st == MoveState.Backflip || st == MoveState.SideHop) return "not on his feet (" + st + ")";
            if (pc.Health == null || pc.Health.IsDead) return "dead";
            if (HUD.IsMenuOpen) return "menu open";
            if (DialogueBox.IsOpen) return "dialogue open";
            if (TitleScreen.Active) return "title screen";
            var hx = HelixController.Instance;
            if (hx != null && hx.IsOut) return "Helix out";
            return null;
        }

        // =================================================================== update

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var pc = PlayerController.Instance;
            // Lost the rider some other way (respawn, death, a scripted teleport): tidy up.
            if (_ride != Ride.None && (pc == null || !pc.IsRiding)) EndRideState();

            if (_ride == Ride.Riding) UpdateRidden(pc, dt);
            else if (_ride == Ride.None) UpdateWild(pc, dt);
            else _targetSpeed = 0f; // getting on / off: stand still (a dismount waits for him to stop)

            if (_rearT > 0f) { _rearT -= dt; _targetSpeed = 0f; _speed = Mathf.MoveTowards(_speed, 0f, 12f * dt); }
            if (_stampT >= 0f) { _stampT += dt; if (_stampT > 0.55f) _stampT = -1f; }
            if (_tossT >= 0f) { _tossT += dt; if (_tossT > 0.9f) _tossT = -1f; }
            Locomote(dt, _ride != Ride.None);
        }

        private void SetMode(Mode m)
        {
            _mode = m;
            _modeT = 0f;
        }


        private static bool Noisy(PlayerController pc)
        {
            var st = pc.Motor.State;
            if (st == MoveState.Roll || st == MoveState.SideHop || st == MoveState.Backflip) return true;
            if (st == MoveState.Air && pc.Velocity.y > 0.5f) return true; // jumping about
            if (pc.IsCrouching) return false;
            return pc.HorizontalSpeed > 2.9f;
        }

        // ------------------------------------------------------------ wild / trusted (not ridden)

        private void UpdateWild(PlayerController pc, float dt)
        {
            _modeT += dt;
            bool asaOk = pc != null && pc.isActiveAndEnabled && !pc.IsRiding && pc.Health != null && !pc.Health.IsDead;
            Vector3 asaPos = asaOk ? pc.transform.position : transform.position + Vector3.forward * 1000f;
            float dAsa = Flat(asaPos - transform.position).magnitude;
            var input = (!asaOk || pc.InputLocked || HUD.IsMenuOpen) ? default : GameInput.Current;
            _lookAtAsa = asaOk && dAsa < 11f && _mode != Mode.Flee;
            _lookPoint = asaPos + Vector3.up * 1f;

            // Trust, step 1: come close quietly.
            if (asaOk && !_trusted && !_approached && _mode != Mode.Spook && _mode != Mode.Flee)
            {
                if (dAsa < spookRadius && Noisy(pc)) Spook(asaPos);
                else if (dAsa < approachRadius && !pc.IsOnBoat)
                {
                    _approached = true;
                    _tossT = 0f;
                    HUD.ShowMessage($"Darach lets you come near. He watches you with calm green eyes.\nPerhaps a song would soothe him (hold {GameInput.HelixKey}).", 4.5f);
                }
            }

            // Steps 2-3 hint: calmed, but nothing to give him yet.
            if (asaOk && _calmed && !_trusted && !_toldRoots && dAsa < interactReach && Sweetroot.Held == 0)
            {
                _toldRoots = true;
                HUD.ShowMessage("Darach sniffs at your empty hands.\nGlowing sweetroots grow somewhere in these woods...", 4f);
            }

            // Interact: ride, or give a sweetroot. (GameInput is a per-frame snapshot, so nothing else can
            // "consume" the press; if it doesn't work, the log says why.)
            if (asaOk && input.InteractPressed && (_trusted || _calmed))
            {
                string why = BlockReason(pc, true);
                if (why == null)
                {
                    if (_trusted) { StartMount(pc); return; }
                    if (_calmed && Sweetroot.Held > 0) { StartGift(pc); return; }
                }
                else if (dAsa < 8f) Debug.Log("[God's Rhythm] Darach: Interact ignored: " + why);
            }

            // Trusted (or calmed) and Asa close: stand and wait for him, facing him.
            bool waitForAsa = asaOk && (_trusted || _calmed) && dAsa < 10f;
            if (waitForAsa && (_mode == Mode.Wander || _mode == Mode.Home)) SetMode(_trusted ? Mode.Wait : Mode.Graze);

            if (_trusted && asaOk) CheckCall(pc, dAsa);

            _grazeT = 0f;
            _calmT = 0f;
            switch (_mode)
            {
                case Mode.Graze:
                    _targetSpeed = 0f;
                    _grazeT = (_lookAtAsa && dAsa < 8f) ? 0f : 1f;
                    if (_approached && !_trusted && dAsa < 8f) _calmT = _calmed ? 1f : 0.4f;
                    if (waitForAsa) { _modeT = 0f; if (dAsa < 8f && dAsa > 3f) FaceToward(asaPos); }
                    else if (_modeT > _nextWander) StartWander();
                    break;
                case Mode.Wander:
                    if (SteerTo(_target, walkSpeed, 1.2f)) { SetMode(Mode.Graze); _nextWander = Random.Range(9f, 18f); }
                    if (_modeT > 25f) SetMode(Mode.Graze);
                    break;
                case Mode.Spook:
                    _targetSpeed = 0f;
                    FaceToward(asaPos);
                    if (_modeT > 0.95f) { _target = FarthestSpot(asaPos); SetMode(Mode.Flee); }
                    break;
                case Mode.Flee:
                    if (SteerTo(_target, trotSpeed, 1.6f) || _modeT > 14f) { SetMode(Mode.Graze); _nextWander = Random.Range(8f, 14f); }
                    break;
                case Mode.Calm:
                    _targetSpeed = 0f;
                    _calmT = 1f;
                    if (asaOk) FaceToward(asaPos);
                    if (_modeT > 4.5f) SetMode(Mode.Graze);
                    break;
                case Mode.Eat:
                case Mode.Kneel:
                    _targetSpeed = 0f;
                    if (asaOk) FaceToward(asaPos);
                    break;
                case Mode.Called:
                {
                    float sp = dAsa > 16f ? gallopSpeed : dAsa > 7f ? trotSpeed : walkSpeed;
                    if (!asaOk || SteerTo(asaPos, sp, 3.8f)) { SetMode(Mode.Wait); _tossT = 0f; Snort(0.4f); break; }
                    _stuckT += dt;
                    if (_stuckT > 2.5f)
                    {
                        _stuckT = 0f;
                        if (dAsa > _progressDist - 1.5f) TeleportNear(pc);
                        _progressDist = dAsa;
                    }
                    break;
                }
                case Mode.Wait:
                    _targetSpeed = 0f;
                    _grazeT = (_lookAtAsa && dAsa < 9f) ? 0.15f : 1f;
                    if (asaOk && dAsa < 8f && dAsa > 3f) FaceToward(asaPos);
                    if (dAsa > 45f) _awayT += dt; else _awayT = 0f;
                    if (_awayT > 75f && gladeSpots.Length > 0) { _awayT = 0f; SetMode(Mode.Home); }
                    break;
                case Mode.Home:
                    if (gladeSpots.Length == 0 || SteerTo(gladeSpots[0], Flat(gladeSpots[0] - transform.position).magnitude > 25f ? trotSpeed : walkSpeed, 1.5f))
                        SetMode(Mode.Graze);
                    if (_modeT > 120f && gladeSpots.Length > 0) { Warp(gladeSpots[0]); SetMode(Mode.Graze); }
                    break;
                default:
                    SetMode(Mode.Graze);
                    break;
            }
        }

        private void StartWander()
        {
            _nextWander = Random.Range(9f, 18f);
            // Trusted and away from home: stay put (he waits where Asa left him).
            if (gladeSpots.Length < 2 || (_trusted && Flat(gladeSpots[0] - transform.position).magnitude > 15f)) { _modeT = 0f; return; }
            Vector3 pick = gladeSpots[Random.Range(0, gladeSpots.Length)];
            if (Flat(pick - transform.position).magnitude < 2f) { _modeT = 0f; return; }
            _target = pick;
            SetMode(Mode.Wander);
        }

        private void Spook(Vector3 asaPos)
        {
            SetMode(Mode.Spook);
            _stampT = 0f;
            Snort(0.8f);
            if (!_toldSpook)
            {
                _toldSpook = true;
                HUD.ShowMessage("Darach startles and trots away!\nCrouch or walk softly to get close.", 4f);
            }
        }

        private Vector3 FarthestSpot(Vector3 from)
        {
            Vector3 best = transform.position + Flat(transform.position - from).normalized * 10f;
            float bd = -1f;
            foreach (var s in gladeSpots)
            {
                if (Flat(s - transform.position).magnitude < 2.5f) continue;
                float d = Flat(s - from).magnitude;
                if (d > bd) { bd = d; best = s; }
            }
            return best;
        }

        private void OnSong(Song song, Vector3 where, Vector3 facing)
        {
            if (_ride != Ride.None || Flat(where - transform.position).magnitude > songRadius) return;
            if (_trusted) { _tossT = 0f; return; } // a happy toss of the head
            if (!_approached)
            {
                if (!_toldListen)
                {
                    _toldListen = true;
                    HUD.ShowMessage("Darach's ears turn to your song... but he keeps his distance.\nCome closer, quietly.", 3.5f);
                }
                return;
            }
            if (_calmed) return;
            // Trust, step 2: the song calms him.
            _calmed = true;
            SetMode(Mode.Calm);
            GameFX.Ring(transform.position, Sap, 5f, 48, 0.28f);
            if (head != null) GameFX.Notes(head.position, Sap, 10);
            HUD.ShowMessage(Sweetroot.Held > 0
                ? $"Darach lowers his great head, calm at last.\nOffer him a sweetroot ({GameInput.InteractKey})."
                : "Darach lowers his great head, calm at last.\nHe sniffs at your hands... glowing sweetroots grow in these woods.", 4.5f);
            if (Sweetroot.Held == 0) _toldRoots = true;
        }

        private void StartGift(PlayerController pc)
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(GiftRoutine(pc));
        }

        private IEnumerator GiftRoutine(PlayerController pc)
        {
            // Trust, step 3: a sweetroot.
            SetMode(Mode.Eat);
            Sweetroot.Spent++;
            _eatT = 1f;
            GameAudio.Play(GameAudio.Sfx.PickupHeart, transform.position, 0.6f, 0.75f);
            yield return new WaitForSeconds(0.5f);
            if (head != null) GameFX.Notes(head.position, new Color(1f, 0.86f, 0.45f), 8);
            for (int i = 0; i < 3; i++)
            {
                GameAudio.Play(GameAudio.Sfx.BushRustle, head != null ? head.position : transform.position, 0.35f, 0.7f);
                yield return new WaitForSeconds(0.35f);
            }
            _eatT = 0f;
            _approached = _calmed = _trusted = true;
            SetMode(Mode.Kneel);
            _kneelT = 1f;
            GameAudio.Play(GameAudio.Sfx.Restore, transform.position, 0.9f, 0.8f);
            GameFX.Ring(transform.position, Sap, 7f, 64, 0.3f);
            if (saddle != null)
            {
                saddle.SetActive(true);
                GameFX.Notes(saddle.transform.position + Vector3.up * 0.3f, new Color(1f, 0.85f, 0.5f), 14);
            }
            HUD.ShowMessage("Darach trusts you!", 3f);
            yield return new WaitForSeconds(2.6f);
            _kneelT = 0f;
            yield return new WaitForSeconds(0.6f);
            HUD.ShowMessage($"Press {GameInput.InteractKey} beside Darach to ride.\nTo call him, hold {GameInput.HelixKey} and play T T T.", 6f);
            SetMode(Mode.Wait);
            _routine = null;
        }

        private void CheckCall(PlayerController pc, float dAsa)
        {
            var hx = HelixController.Instance;
            if (hx == null || !hx.IsOut) return;
            var notes = hx.RecentNotes;
            int n = notes.Count;
            if (n < 3) return;
            var c = notes[n - 1];
            if (c.time <= _lastCallNote) return;
            var a = notes[n - 3];
            var b = notes[n - 2];
            if (a.note != Base.T || b.note != Base.T || c.note != Base.T || c.time - a.time > 1.8f) return;
            _lastCallNote = c.time;
            if (Time.time - _lastCallTime < 1.5f) return;
            _lastCallTime = Time.time;
            if (Flat(pc.transform.position - islandCentre).magnitude > islandRadius)
            {
                HUD.ShowMessage("Your whistle fades over the water... Darach can't hear you out here.", 3f);
                return;
            }
            if (_mode == Mode.Eat || _mode == Mode.Kneel) return;
            GameFX.Notes(pc.transform.position + Vector3.up * 1.4f, Sap, 6);
            if (dAsa < 6f) { _tossT = 0f; Snort(0.35f); return; }
            HUD.ShowMessage("You whistle for Darach...", 2f);
            SetMode(Mode.Called);
            _stuckT = 0f;
            _progressDist = dAsa;
        }

        /// <summary>Stuck on the way (or very far): appear out of sight near Asa, then gallop in.</summary>
        private void TeleportNear(PlayerController pc)
        {
            var cam = ThirdPersonCamera.Instance;
            Vector3 back = cam != null ? -Flat(cam.transform.forward).normalized : -Flat(pc.transform.forward).normalized;
            if (back.sqrMagnitude < 0.01f) back = Vector3.back;
            Vector3 asa = pc.transform.position;
            for (int i = 0; i < 12; i++)
            {
                float ang = (i % 2 == 0 ? 1f : -1f) * (i / 2) * 30f;
                Vector3 dir = Quaternion.Euler(0f, ang, 0f) * back;
                for (float r = 18f; r >= 10f; r -= 4f)
                {
                    Vector3 p = asa + dir * r;
                    if (!GroundAt(p, asa.y + 12f, 30f, out RaycastHit hit)) continue;
                    if (hit.normal.y < 0.8f || WaterDepth(hit.point) > 0.3f) continue;
                    Vector3 at = hit.point + Vector3.up * 0.05f;
                    if (Physics.CheckCapsule(at + Vector3.up * 0.9f, at + Vector3.up * 1.4f, 0.7f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    Warp(at);
                    _yaw = _wantYaw = Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg;
                    return;
                }
            }
        }

        private void Warp(Vector3 p)
        {
            _cc.enabled = false;
            transform.position = p;
            _cc.enabled = true;
            _speed = _vy = 0f;
            _lastSafe = p;
        }

        // ------------------------------------------------------------ ridden

        private void UpdateRidden(PlayerController pc, float dt)
        {
            if (pc.Health != null && pc.Health.IsDead) { pc.ExitRide(transform.position - transform.right * 1.6f, _yaw); EndRideState(); return; }
            var input = (pc.InputLocked || HUD.IsMenuOpen || DialogueBox.IsOpen) ? default : GameInput.Current;
            var cam = ThirdPersonCamera.Instance;
            Vector3 m = cam != null ? cam.CameraRelative(input.Move) : new Vector3(input.Move.x, 0f, input.Move.y);
            m.y = 0f;
            float tilt = Mathf.Clamp01(m.magnitude);
            if (input.RollPressed && tilt > 0.2f && !_spur && _grounded)
            {
                _spur = true;
                Snort(0.45f);
            }
            if (tilt < 0.25f) { _spurIdle += dt; if (_spurIdle > 0.35f) _spur = false; }
            else _spurIdle = 0f;

            _wantYaw = tilt > 0.15f ? Mathf.Atan2(m.x, m.z) * Mathf.Rad2Deg : _yaw;
            float off = Mathf.Abs(Mathf.DeltaAngle(_yaw, _wantYaw));
            float gait = tilt < 0.15f ? 0f
                       : _spur ? gallopSpeed
                       : tilt < 0.6f ? walkSpeed * Mathf.Lerp(0.6f, 1f, tilt / 0.6f)
                       : trotSpeed;
            // Stick pulled round behind him: slow and wheel round, like a big horse does.
            gait *= Mathf.Lerp(1f, 0.25f, Mathf.InverseLerp(60f, 150f, off));
            _targetSpeed = gait;

            if (input.JumpPressed && _grounded && _airT <= 0f && _kneel < 0.1f && _rearT <= 0f) Leap();
            if (input.InteractPressed && _grounded) StartDismount(pc);
        }

        private void Leap()
        {
            _vy = leapSpeed;
            _grounded = false;
            _airT = 0.001f;
            _speed = Mathf.Max(_speed, _speed > 0.6f ? 5f : 2.2f);
            GameAudio.Play(GameAudio.Sfx.Jump, transform.position, 1f, 0.55f);
            GameAudio.Play(GameAudio.Sfx.Footstep, transform.position, 0.9f, 0.5f);
            GameFX.Dust(transform.position, 8, 0.5f, 1f);
            ShedLeaves(4);
        }

        private void Landed()
        {
            GameAudio.Play(GameAudio.Sfx.Land, transform.position, 1f, 0.5f);
            GameAudio.Play(GameAudio.Sfx.FootstepWood, transform.position, 0.8f, 0.5f);
            GameFX.Dust(transform.position, 10, 0.55f, 1.3f);
            ShedLeaves(3);
            if (_ride != Ride.None && _airT > 0.45f) ThirdPersonCamera.Instance?.Shake(0.1f);
            _riderDipVel -= 0.9f;
        }

        private void StartMount(PlayerController pc)
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(MountRoutine(pc));
        }

        private IEnumerator MountRoutine(PlayerController pc)
        {
            _ride = Ride.Mounting;
            SetMode(Mode.Ridden);
            _targetSpeed = _speed = 0f;
            _kneelT = 1f;
            _spur = false;
            GameAudio.Play(GameAudio.Sfx.Jump, pc.transform.position, 0.8f, 1f);
            pc.EnterRide(seat != null ? seat : transform);
            var cam = ThirdPersonCamera.Instance;
            if (cam != null) cam.Riding = true;
            Vector3 from = pc.transform.localPosition;
            const float dur = 0.8f;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                if (pc == null || !pc.IsRiding) { _routine = null; yield break; }
                float u = Mathf.SmoothStep(0f, 1f, t / dur);
                pc.transform.localPosition = Vector3.Lerp(from, Vector3.zero, u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.6f);
                pc.transform.localRotation = Quaternion.identity;
                if (t > dur * 0.6f) _kneelT = 0f;
                yield return null;
            }
            _kneelT = 0f;
            _routine = null;
            if (pc == null || !pc.IsRiding) yield break;
            pc.transform.localPosition = Vector3.zero;
            _ride = Ride.Riding;
            _wantYaw = _yaw;
            if (!_toldRide)
            {
                _toldRide = true;
                HUD.ShowMessage($"Steer with the stick. {GameInput.HopKey}: gallop   {GameInput.JumpKey}: leap   {GameInput.InteractKey}: get down", 5f);
            }
        }

        private void StartDismount(PlayerController pc)
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(DismountRoutine(pc));
        }

        private IEnumerator DismountRoutine(PlayerController pc)
        {
            _ride = Ride.Dismounting;
            _spur = false;
            // Big horses stop first.
            for (float w = 0f; w < 3f && _speed > 1.2f; w += Time.deltaTime) yield return null;
            if (pc == null || !pc.IsRiding) { _routine = null; yield break; }
            Vector3 land = FindLanding();
            Vector3 from = pc.transform.position;
            const float dur = 0.45f;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                if (pc == null || !pc.IsRiding) { _routine = null; yield break; }
                float u = Mathf.SmoothStep(0f, 1f, t / dur);
                pc.transform.position = Vector3.Lerp(from, land, u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.25f);
                yield return null;
            }
            _routine = null;
            if (pc == null || !pc.IsRiding) yield break;
            pc.ExitRide(land, _yaw);
            EndRideState();
            SetMode(Mode.Wait);
            GameAudio.Play(GameAudio.Sfx.Land, land, 0.6f, 1.1f);
            GameFX.Dust(land, 4, 0.3f);
        }

        private Vector3 FindLanding()
        {
            Vector3 p = transform.position;
            Vector3 right = transform.right, fwd = transform.forward;
            Vector3[] tries = { p - right * 1.6f, p + right * 1.6f, p - fwd * 2.3f, p + fwd * 2.3f };
            foreach (var c in tries)
            {
                if (!GroundAt(c, p.y + 3f, 7f, out RaycastHit hit)) continue;
                if (WaterDepth(hit.point) > 0.5f) continue;
                Vector3 at = hit.point + Vector3.up * 0.05f;
                if (Physics.CheckCapsule(at + Vector3.up * 0.5f, at + Vector3.up * 1.0f, 0.28f, ~0, QueryTriggerInteraction.Ignore)) continue;
                return at;
            }
            return p - right * 1.6f + Vector3.up * 0.2f;
        }

        private void EndRideState()
        {
            _ride = Ride.None;
            _spur = false;
            _kneelT = 0f;
            if (_mode == Mode.Ridden) SetMode(Mode.Wait);
            var cam = ThirdPersonCamera.Instance;
            if (cam != null) cam.Riding = false;
            if (StarlightPurr.RideAnchor == purrSeat) StarlightPurr.RideAnchor = null;
            if (_riderBody != null) { _riderBody.localPosition = Vector3.zero; _riderBody.localRotation = Quaternion.identity; }
        }

        // ------------------------------------------------------------ steering and movement

        private void FaceToward(Vector3 p)
        {
            Vector3 d = Flat(p - transform.position);
            if (d.sqrMagnitude > 0.25f) _wantYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        /// <summary>Walks / trots / gallops toward a point (around obstacles). True on arrival.</summary>
        private bool SteerTo(Vector3 to, float speed, float arrive)
        {
            Vector3 d = Flat(to - transform.position);
            float dist = d.magnitude;
            if (dist < arrive) { _targetSpeed = 0f; return true; }
            float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            _wantYaw = Avoid(want);
            float off = Mathf.Abs(Mathf.DeltaAngle(_yaw, _wantYaw));
            float ease = Mathf.Clamp01(dist / (speed * 0.9f + 1f));
            _targetSpeed = speed * Mathf.Lerp(1f, 0.25f, Mathf.InverseLerp(40f, 120f, off)) * Mathf.Max(0.4f, ease);
            return false;
        }

        private static readonly float[] AvoidOffsets = { 0f, 30f, -30f, 60f, -60f, 95f, -95f };

        private float Avoid(float want)
        {
            foreach (float o in AvoidOffsets)
            {
                Vector3 dir = Quaternion.Euler(0f, want + o, 0f) * Vector3.forward;
                if (!WallAhead(dir, 3.2f) && !ProbeBlocked(transform.position + dir * 2.2f, out _)) return want + o;
            }
            return want;
        }

        private void Locomote(float dt, bool ridden)
        {
            // Heavy turning: the turn rate itself eases in, and he turns slower the faster he goes.
            float maxRate = _speed < 0.4f ? 85f : Mathf.Lerp(115f, 58f, Mathf.InverseLerp(walkSpeed, gallopSpeed, _speed));
            float err = Mathf.DeltaAngle(_yaw, _wantYaw);
            float wantRate = Mathf.Clamp(err * 2.4f, -maxRate, maxRate);
            if (_kneel > 0.2f || _rearT > 0f) wantRate = 0f;
            _yawVel = Mathf.MoveTowards(_yawVel, wantRate, (_grounded ? 280f : 60f) * dt);
            _yaw += _yawVel * dt;

            float accel = _targetSpeed > _speed ? (_speed > trotSpeed ? 3.2f : 2.6f) : 5.5f;
            if (!_grounded) accel = 0.4f;
            _speed = Mathf.MoveTowards(_speed, _targetSpeed, accel * dt);

            Vector3 fwd = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
            if (_grounded && _speed > 0.05f && ProbeBlocked(transform.position + fwd * (1.5f + _speed * 0.2f), out bool water))
            {
                if (water && ridden)
                {
                    if (_speed > 2.5f && _rearT <= 0f) Rear();
                    if (!_toldWater) { _toldWater = true; HUD.ShowMessage("Darach won't go into deep water.", 2.5f); }
                }
                _speed = Mathf.MoveTowards(_speed, 0f, 16f * dt);
            }
            if (_speed > 0.05f && WallAhead(fwd, 0.55f + _speed * 0.22f))
            {
                if (ridden && _speed > 6f) { ThirdPersonCamera.Instance?.Shake(0.12f); GameAudio.Play(GameAudio.Sfx.Bonk, transform.position, 0.8f, 0.6f); _speed = 1f; }
                _speed = Mathf.MoveTowards(_speed, 0f, 22f * dt);
            }

            if (_grounded && _vy <= 0f) _vy = -(2f + _speed * 0.4f);
            else _vy -= gravity * dt;
            if (!_cc.enabled) return;
            var flags = _cc.Move((fwd * _speed + Vector3.up * _vy) * dt);
            bool was = _grounded;
            _grounded = (flags & CollisionFlags.Below) != 0;
            if (_grounded)
            {
                if (!was && _airT > 0.3f) Landed();
                _airT = 0f;
            }
            else _airT += dt;
            if ((flags & CollisionFlags.Above) != 0 && _vy > 0f) _vy = 0f;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            // Never stranded in the sea or out of the world.
            _safeT -= dt;
            if (_grounded && _safeT <= 0f)
            {
                _safeT = 0.5f;
                float depth = WaterDepth(transform.position);
                if (depth < 0.4f) _lastSafe = transform.position;
                else if (depth > 1.2f) Warp(_lastSafe);
            }
            if (transform.position.y < -30f) Warp(gladeSpots.Length > 0 ? gladeSpots[0] : _lastSafe);
        }

        private void Rear()
        {
            _rearT = 1.1f;
            Snort(0.9f);
            GameAudio.Play(GameAudio.Sfx.Footstep, transform.position, 1f, 0.45f);
        }

        private void Snort(float volume)
        {
            Vector3 nose = head != null ? head.TransformPoint(new Vector3(0f, -0.4f, 0.6f)) : transform.position + Vector3.up * 1.8f;
            GameAudio.Play(GameAudio.Sfx.Roll, nose, volume, 0.42f);
            GameFX.Dust(nose, 2, 0.18f, 0.35f);
        }

        // ------------------------------------------------------------ world probes

        private bool IsSelfOrRider(Collider c)
        {
            if (c == null || c == _cc || c.transform.IsChildOf(transform)) return true;
            var pc = PlayerController.Instance;
            return pc != null && (c == pc.Controller || c.transform.IsChildOf(pc.transform));
        }

        private bool GroundAt(Vector3 p, float fromY, float dist, out RaycastHit best)
        {
            best = default;
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, fromY, p.z), Vector3.down, Hits, dist, ~0, QueryTriggerInteraction.Ignore);
            float bd = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var h = Hits[i];
                if (IsSelfOrRider(h.collider)) continue;
                if (h.collider.attachedRigidbody != null && !h.collider.attachedRigidbody.isKinematic) continue;
                if (h.distance < bd) { bd = h.distance; best = h; found = true; }
            }
            return found;
        }

        private static float WaterDepth(Vector3 p)
        {
            var ocean = OceanSystem.Instance;
            return ocean != null ? ocean.HeightAt(p) - p.y : -10f;
        }

        /// <summary>Is the ground at p no good to walk onto: a drop, a cliff face, or deep water?</summary>
        private bool ProbeBlocked(Vector3 p, out bool water)
        {
            water = false;
            float y = transform.position.y;
            if (!GroundAt(p, y + 3f, 6f, out RaycastHit hit)) return true; // nothing there: a long drop
            float dy = hit.point.y - y;
            if (dy < -2.4f) return true;                                     // a cliff edge
            if (dy > 0.35f && hit.normal.y < 0.72f) return true;             // too steep to climb (~44 degrees)
            if (WaterDepth(hit.point) > 0.8f) { water = true; return true; }
            return false;
        }

        private bool WallAhead(Vector3 dir, float dist)
        {
            Vector3 from = transform.position + Vector3.up * 1.15f + dir * 0.35f;
            int n = Physics.SphereCastNonAlloc(from, 0.42f, dir, Hits, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = Hits[i];
                if (IsSelfOrRider(h.collider) || h.distance <= 0f) continue;
                if (h.normal.y > 0.55f) continue; // ground, not a wall
                return true;
            }
            return false;
        }

        // =================================================================== animation

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f || body == null) return;
            var pc = PlayerController.Instance;
            Animate(dt);
            PoseRider(pc, dt);
            UpdateFx(dt);
            var cam = ThirdPersonCamera.Instance;
            if (cam != null && _ride != Ride.None) cam.RideSpeed = _speed;
            Transform anchor = _ride == Ride.Riding && purrSeat != null ? purrSeat : null;
            if (anchor != null) StarlightPurr.RideAnchor = anchor;
            else if (StarlightPurr.RideAnchor == purrSeat) StarlightPurr.RideAnchor = null;
        }

        /// <summary>Leg angles (upper, lower, cannon, hoof; degrees about X, + = back) for one gait at this phase.</summary>
        private Vector4 LegPose(int leg, float off, float duty, float amp, float liftScale, out float lift)
        {
            float p = Mathf.Repeat(_phase - off, 1f);
            float swing;
            lift = 0f;
            if (p < duty) swing = Mathf.Lerp(-1f, 1f, p / duty);
            else
            {
                float s = (p - duty) / (1f - duty);
                swing = Mathf.Lerp(1f, -1f, s * s * (3f - 2f * s));
                lift = Mathf.Sin(s * Mathf.PI) * liftScale;
            }
            float push = p < duty ? Mathf.Clamp01((p / duty - 0.7f) / 0.3f) : 0f; // heel lifts at the end of the stance
            float up = swing * amp;
            // Clydesdales lift their knees high: the forearm comes forward, the cannon folds right back.
            return leg < 2
                ? new Vector4(up, -lift * 22f, lift * 78f, lift * 32f + push * 18f)
                : new Vector4(up, lift * 28f, -lift * 50f, lift * 36f + push * 20f);
        }

        private void Animate(float dt)
        {
            float s = _speed;
            // Gait weights (walk -> trot -> gallop), eased.
            float tw = Mathf.Clamp01((s - 2.3f) / 1.0f);
            float gw = Mathf.Clamp01((s - 6.0f) / 1.4f);
            float k = dt * 3f;
            _wW = Mathf.MoveTowards(_wW, 1f - tw, k);
            _wT = Mathf.MoveTowards(_wT, tw * (1f - gw), k);
            _wG = Mathf.MoveTowards(_wG, gw, k);
            float sum = Mathf.Max(1e-4f, _wW + _wT + _wG);
            float wW = _wW / sum, wT = _wT / sum, wG = _wG / sum;
            float stride = wW * WalkStride + wT * TrotStride + wG * GallopStride;
            _phase = Mathf.Repeat(_phase + dt * s / stride, 1f);
            _legMove = Mathf.MoveTowards(_legMove, s > 0.12f ? 1f : 0f, dt * 2.5f);

            _graze = Mathf.MoveTowards(_graze, s > 0.5f ? 0f : _grazeT, dt * 0.7f);
            _calm = Mathf.MoveTowards(_calm, _calmT, dt * 0.9f);
            _eat = Mathf.MoveTowards(_eat, _eatT, dt * 1.6f);
            _kneel = Mathf.MoveTowards(_kneel, _kneelT, dt * 1.7f);
            float kneelS = Mathf.SmoothStep(0f, 1f, _kneel);
            _air = Mathf.MoveTowards(_air, _grounded ? 0f : 1f, dt * (_grounded ? 7f : 4f));
            float rear = _rearT > 0f ? Mathf.Sin(Mathf.Clamp01(1f - _rearT / 1.1f) * Mathf.PI) : 0f;

            // ---- legs
            int dom = (wG > wT && wG > wW) ? 2 : (wT > wW ? 1 : 0);
            for (int leg = 0; leg < 4; leg++)
            {
                if (legUpper[leg] == null) continue;
                Vector4 a = LegPose(leg, WalkOff[leg], WalkDuty, WalkAmp, 0.85f, out float l0) * wW
                          + LegPose(leg, TrotOff[leg], TrotDuty, TrotAmp, 1f, out float l1) * wT
                          + LegPose(leg, GallopOff[leg], GallopDuty, GallopAmp, 1.1f, out float l2) * wG;
                a *= _legMove;
                _legLift[leg] = (l0 * wW + l1 * wT + l2 * wG) * _legMove;
                if (leg == 0 && _stampT >= 0f)
                {
                    float lift = Mathf.Sin(Mathf.Clamp01(_stampT / 0.45f) * Mathf.PI);
                    a = new Vector4(-14f * lift, -32f * lift, 85f * lift, 30f * lift);
                    if (_stampT < 0.45f && _stampT + dt >= 0.45f) Footfall(0, 1.3f);
                }
                Vector4 tuck = leg < 2 ? new Vector4(-32f, -35f, 100f, 35f) : new Vector4(30f, 30f, -42f, 30f);
                a = Vector4.Lerp(a, tuck, _air * 0.85f);
                Vector4 kneelPose = leg < 2 ? new Vector4(4f, -8f, 95f, 55f) : new Vector4(-28f, 45f, -22f, 12f);
                a = Vector4.Lerp(a, kneelPose, kneelS);
                Vector4 rearPose = leg < 2 ? new Vector4(-45f, -40f, 100f, 40f) : new Vector4(28f, 8f, -6f, 6f);
                a = Vector4.Lerp(a, rearPose, rear);
                legUpper[leg].localRotation = Quaternion.Euler(a.x, 0f, 0f);
                if (legLower[leg] != null) legLower[leg].localRotation = Quaternion.Euler(a.y, 0f, 0f);
                if (legCannon[leg] != null) legCannon[leg].localRotation = Quaternion.Euler(a.z, 0f, 0f);
                if (legHoof[leg] != null) legHoof[leg].localRotation = Quaternion.Euler(a.w, 0f, 0f);

                // Footfalls: when the leg's phase (in the leading gait) wraps round, its hoof lands.
                float off = dom == 0 ? WalkOff[leg] : dom == 1 ? TrotOff[leg] : GallopOff[leg];
                float p = Mathf.Repeat(_phase - off, 1f);
                if (p < _prevP[leg] - 0.5f && _legMove > 0.6f && _grounded && s > 0.3f) Footfall(leg, 1f);
                _prevP[leg] = p;
            }

            // ---- body: bob, pitch and roll per gait, lean into turns, kneel, rear
            float tau = Mathf.PI * 2f;
            float ph = _phase * tau;
            float bob = (wW * 0.018f * Mathf.Cos(ph * 2f) + wT * 0.04f * Mathf.Cos(ph * 2f) + wG * 0.075f * Mathf.Sin(ph)) * _legMove;
            float pitch = (wW * 1.2f * Mathf.Sin(ph * 2f) + wT * 0.8f * Mathf.Sin(ph * 2f) + wG * 4.5f * Mathf.Sin(ph + 1f)) * _legMove;
            float roll = (wW * 1.8f * Mathf.Sin(ph) + wT * 0.8f * Mathf.Sin(ph)) * _legMove;
            float nod = (wW * 5f * Mathf.Sin(ph * 2f + 0.6f) + wT * 2.5f * Mathf.Sin(ph * 2f) + wG * 9f * Mathf.Sin(ph + 2.2f)) * _legMove;
            _roll = Mathf.Lerp(_roll, Mathf.Clamp(-_yawVel * 0.035f, -6f, 6f) * Mathf.Clamp01(s / 4f), 1f - Mathf.Exp(-4f * dt));
            roll += _roll;
            pitch += kneelS * 8f - rear * 32f + Mathf.Clamp(-_vy * 1.4f, -10f, 10f) * _air;
            float lower = -kneelS * 0.42f;
            Vector3 pivot = Vector3.Lerp(_bodyRest, _hindPivot, rear);
            Quaternion R = Quaternion.Euler(pitch, 0f, roll);
            body.localRotation = R;
            body.localPosition = pivot + R * (_bodyRest - pivot) + Vector3.up * (bob + lower);
            // A little spine flex in the gallop.
            float flex = wG * 2f * Mathf.Sin(ph + 0.4f) * _legMove;
            if (chest != null) chest.localRotation = Quaternion.Euler(flex, 0f, 0f);
            if (pelvis != null) pelvis.localRotation = Quaternion.Euler(-flex, 0f, 0f);

            // ---- the whole model follows the slope under him
            if (model != null)
            {
                float want = 0f;
                if (_grounded)
                {
                    Vector3 f = transform.forward;
                    float y = transform.position.y;
                    if (GroundAt(transform.position + f * 1f, y + 2f, 4f, out RaycastHit hf) && GroundAt(transform.position - f * 1f, y + 2f, 4f, out RaycastHit hb))
                        want = Mathf.Clamp(Mathf.Atan2(hb.point.y - hf.point.y, 2f) * Mathf.Rad2Deg, -22f, 22f);
                }
                _slope = Mathf.Lerp(_slope, want, 1f - Mathf.Exp(-6f * dt));
                model.localRotation = Quaternion.Euler(_slope, 0f, 0f);
            }

            // ---- neck and head: graze, calm, eat, look at Asa, gallop stretch, toss
            float look = 0f;
            if (_lookAtAsa && _ride == Ride.None)
            {
                Vector3 to = transform.InverseTransformPoint(_lookPoint);
                look = Mathf.Clamp(Mathf.Atan2(to.x, Mathf.Max(0.1f, to.z + 1.5f)) * Mathf.Rad2Deg, -40f, 40f);
            }
            _lookYaw = Mathf.Lerp(_lookYaw, look, 1f - Mathf.Exp(-3f * dt));
            float toss = _tossT >= 0f ? Mathf.Sin(Mathf.Clamp01(_tossT / 0.9f) * Mathf.PI * 2f) * 14f : 0f;
            float chew = _eat > 0.5f ? Mathf.Sin(Time.time * 9f) * 3f : 0f;
            float n1 = _graze * 62f + _calm * 22f + _eat * 40f + wG * 10f * _legMove - rear * 25f - kneelS * 6f + nod * 0.4f;
            float n2 = _graze * 28f + _calm * 10f + _eat * 18f + wG * 4f * _legMove + nod * 0.3f;
            float hd = _graze * -36f + _calm * 8f + _eat * -10f + nod * 0.5f - toss + chew;
            if (neck1 != null) neck1.localRotation = Quaternion.Euler(n1, _lookYaw * 0.35f, 0f);
            if (neck2 != null) neck2.localRotation = Quaternion.Euler(n2, _lookYaw * 0.35f, 0f);
            if (head != null) head.localRotation = Quaternion.Euler(hd, _lookYaw * 0.3f, -_lookYaw * 0.08f);

            // ---- secondary motion: mane, tail, fetlock feathers
            Vector3 bp = body.position;
            float upVel = (bp.y - _prevBodyPos.y) / dt;
            _prevBodyPos = bp;
            _bodyUpAcc = (upVel - _bodyUpVel) / dt;
            _bodyUpVel = upVel;
            float speed01 = Mathf.Clamp01(s / gallopSpeed);
            float t = Time.time;
            float mx = speed01 * 22f + Mathf.Clamp(upVel * 12f, -15f, 15f);
            float mz = Mathf.Clamp(-_yawVel * 0.06f, -18f, 18f);
            for (int i = 0; i < 3; i++)
            {
                float flutter = Mathf.Sin(t * (6.5f + i * 1.3f) + i) * (1.5f + 5f * speed01);
                _maneX[i].Step(mx * (i == 2 ? 0.6f : 1f), 70f, 8f, dt);
                _maneZ[i].Step(mz + flutter, 60f, 7f, dt);
            }
            if (mane1 != null) mane1.localRotation = Quaternion.Euler(_maneX[0].X, 0f, _maneZ[0].X);
            if (mane2 != null) mane2.localRotation = Quaternion.Euler(_maneX[1].X, 0f, _maneZ[1].X);
            if (forelock != null) forelock.localRotation = Quaternion.Euler(_maneX[2].X, 0f, _maneZ[2].X * 0.5f);

            // Tail: raised at speed, streams back, swings out of turns, and swishes now and then.
            _swishT -= dt;
            if (_swishT <= 0f) { _swishT = Random.Range(3f, 8f); _swishAge = 0f; _swishSide = Random.value < 0.5f ? -1f : 1f; }
            _swishAge += dt;
            for (int i = 0; i < _tailX.Length; i++)
            {
                if (tail[i] == null) continue;
                float swish = _swishAge < 1.4f ? Mathf.Sin(Mathf.Clamp01(_swishAge / 1.4f - i * 0.05f) * Mathf.PI) * _swishSide * (8f + i * 4f) : 0f;
                float tx = (i == 0 ? speed01 * 34f + _air * 18f : speed01 * 9f) + Mathf.Clamp(upVel * 6f, -8f, 8f);
                float tz = Mathf.Clamp(_yawVel * 0.08f, -25f, 25f) * (i == 0 ? 0.6f : 0.25f) + swish + Mathf.Sin(t * 2.1f - i * 0.7f) * 1.5f;
                _tailX[i].Step(tx, 50f - i * 5f, 7f, dt);
                _tailZ[i].Step(tz, 45f - i * 4f, 6f, dt);
                tail[i].localRotation = Quaternion.Euler(_tailX[i].X, 0f, _tailZ[i].X);
            }

            for (int leg = 0; leg < 4; leg++)
            {
                if (legFeather[leg] == null) continue;
                _feather[leg].Step(_legLift[leg] * 30f + speed01 * 10f + Mathf.Clamp(upVel * 8f, -10f, 10f), 80f, 9f, dt);
                legFeather[leg].localRotation = Quaternion.Euler(_feather[leg].X, 0f, 0f);
            }
        }

        private void Footfall(int leg, float loud)
        {
            Transform h = legHoof[leg];
            Vector3 p = h != null ? h.position : transform.position;
            p.y -= 0.05f;
            float vol = (0.35f + 0.3f * _wT + 0.5f * _wG) * loud;
            GameAudio.Play(leg % 2 == 0 ? GameAudio.Sfx.Footstep : GameAudio.Sfx.FootstepWood, p, Mathf.Min(1f, vol), Random.Range(0.5f, 0.6f));
            if (_wT + _wG > 0.4f || loud > 1f) GameFX.Dust(p, _wG > 0.5f ? 3 : 2, 0.5f, 0.8f);
        }

        // ------------------------------------------------------------ rider pose

        /// <summary>Asa sits astride: legs over the barrel, hands forward at the mane, leaning into the gallop and
        /// soaking up the bounce (PlayerVisual is idle while he rides, as on the boat).</summary>
        private void PoseRider(PlayerController pc, float dt)
        {
            if (_ride == Ride.None || pc == null || !pc.IsRiding) return;
            if (pc.visual != null) { pc.visual.localRotation = Quaternion.identity; pc.visual.localPosition = Vector3.zero; }
            if (_riderVis == null)
            {
                _riderVis = pc.GetComponentInChildren<PlayerVisual>();
                if (_riderVis == null) return;
                _riderBody = _riderVis.transform.Find("Body");
                if (_riderBody == null) return;
                var names = new[] { "Sleeve", "Arm", "Hand", "Leg", "Boot" };
                var list = new System.Collections.Generic.List<Transform>();
                var groups = new System.Collections.Generic.List<int>();
                for (int sd = 0; sd < 2; sd++)
                {
                    string side = sd == 0 ? "L" : "R";
                    for (int n = 0; n < names.Length; n++)
                    {
                        var tr = _riderBody.Find(names[n] + side);
                        if (tr == null) continue;
                        list.Add(tr);
                        groups.Add(n < 3 ? sd : 2 + sd); // 0 left arm, 1 right arm, 2 left leg, 3 right leg
                    }
                }
                _riderLimbs = list.ToArray();
                _riderGroup = groups.ToArray();
            }
            if (_riderBody == null) return;

            // Bounce: the horse's vertical kicks push a soft spring in the hips.
            _riderDipVel += (-_riderDip * 120f - _riderDipVel * 11f - Mathf.Clamp(_bodyUpAcc, -40f, 40f) * 0.03f) * dt;
            _riderDip = Mathf.Clamp(_riderDip + _riderDipVel * dt, -0.08f, 0.06f);
            float s01 = Mathf.Clamp01(_speed / gallopSpeed);
            float lean = 5f + 6f * _wT + 13f * _wG - _slope * 0.5f + Mathf.Clamp(_vy * -1.2f, -8f, 8f) * _air;
            var want = Quaternion.Euler(lean, 0f, -_roll * 0.6f);
            _riderBody.localRotation = Quaternion.Slerp(_riderBody.localRotation, want, 1f - Mathf.Exp(-12f * dt));
            // The seat is where the short-legged cartoon Asa's feet go (his hips ride 0.34 m above it, legs splayed).
            // A longer-legged body is lowered so its hips sit on the saddle instead of standing on it, and its legs
            // hang down the flanks, thighs forward. tall = 0 for the cartoon rig (unchanged), 1 for hips at 0.55 m.
            float hipY = _riderVis.hipPivotL.y;
            float tall = Mathf.Clamp01(Mathf.InverseLerp(0.34f, 0.547f, hipY));
            float sitDrop = Mathf.Max(0f, hipY - 0.34f) + 0.2f * tall;
            _riderBody.localPosition = new Vector3(0f, _riderDip - sitDrop, 0f);

            if (!_riderVis.sculpted || _riderLimbs == null) return;
            float t = Time.time;
            float reach = -55f - 10f * s01 + Mathf.Sin(t * 1.3f) * 2f;
            float legFwd = Mathf.Lerp(-24f, -34f, tall), legSplay = Mathf.Lerp(60f, 40f, tall);
            _limbTargets[0] = Quaternion.Euler(reach, 0f, -10f);
            _limbTargets[1] = Quaternion.Euler(reach + 3f, 0f, 10f);
            _limbTargets[2] = Quaternion.Euler(legFwd, 0f, -legSplay);
            _limbTargets[3] = Quaternion.Euler(legFwd, 0f, legSplay);
            float k = 1f - Mathf.Exp(-12f * dt);
            for (int i = 0; i < _riderLimbs.Length; i++)
            {
                var limb = _riderLimbs[i];
                if (limb == null) continue;
                limb.localRotation = Quaternion.Slerp(limb.localRotation, _limbTargets[_riderGroup[i]], k);
            }
        }

        // ------------------------------------------------------------ effects

        private void MakeLeafParticles()
        {
            if (leafParticleMesh == null || leafParticleMaterial == null) return;
            var go = new GameObject("Darach Shed Leaves");
            go.transform.SetParent(transform, false);
            _leafPs = go.AddComponent<ParticleSystem>();
            _leafPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _leafPs.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 2.5f;
            main.startSpeed = 0f;
            main.startSize = 1f;
            main.gravityModifier = 0.12f;
            main.maxParticles = 120;
            main.startRotation3D = true;
            var em = _leafPs.emission;
            em.enabled = false;
            var shape = _leafPs.shape;
            shape.enabled = false;
            var rot = _leafPs.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-3f, 3f);
            rot.y = new ParticleSystem.MinMaxCurve(-2f, 2f);
            rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
            var vel = _leafPs.limitVelocityOverLifetime;
            vel.enabled = true;
            vel.limit = 1.6f;
            vel.dampen = 0.08f;
            var sol = _leafPs.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = leafParticleMesh;
            r.sharedMaterial = leafParticleMaterial;
            r.alignment = ParticleSystemRenderSpace.World;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _leafPs.Play();
        }

        private void ShedLeaves(int count)
        {
            if (_leafPs == null || neck1 == null || head == null) return;
            Vector3 back = -transform.forward;
            for (int i = 0; i < count; i++)
            {
                Vector3 at = Vector3.Lerp(neck1.position, neck2 != null ? neck2.position : head.position, Random.value) + Vector3.up * 0.25f + Random.insideUnitSphere * 0.2f;
                var p = new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = back * Random.Range(0.4f, 1.4f) + Vector3.up * Random.Range(0.2f, 0.9f) + Random.insideUnitSphere * 0.4f,
                    startSize = Random.Range(0.8f, 1.25f),
                    startLifetime = Random.Range(1.8f, 3f),
                    startColor = LeafColours[Random.Range(0, LeafColours.Length)],
                    rotation3D = new Vector3(Random.value * 360f, Random.value * 360f, Random.value * 360f),
                };
                _leafPs.Emit(p, 1);
            }
        }

        private void UpdateFx(float dt)
        {
            // Green motes drift from the fern tail (more at the gallop); leaves blow off the mane at full tilt.
            _moteT -= dt;
            if (_moteT <= 0f && tailTip != null)
            {
                _moteT = _wG > 0.5f ? Random.Range(0.15f, 0.3f) : Random.Range(0.7f, 1.4f);
                Vector3 at = Vector3.Lerp(tail.Length > 0 && tail[0] != null ? tail[0].position : tailTip.position, tailTip.position, Random.value);
                GameFX.Notes(at + Random.insideUnitSphere * 0.15f, Sap * 0.8f, 1);
            }
            if (_wG > 0.5f && _speed > 6f)
            {
                _leafT -= dt;
                if (_leafT <= 0f) { _leafT = Random.Range(0.12f, 0.32f); ShedLeaves(Random.Range(1, 3)); }
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
