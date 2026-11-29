using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The Rimewing: an ancient snow-leopard griffin who keeps the Frostcrown peak and the frozen shrine
    /// (docs/concept-art/characters/rimewing_snow_leopard_griffin.png). A big cat's body (cream fur, black
    /// rosettes, a thick ruff), an eagle's hooked beak and huge slate-blue wings.
    ///
    /// Behaviour (all animated procedurally from the bones, no clips):
    ///  - Grounded at its perch on the peak: sits like a sentinel, breathes, sways its tail, looks about,
    ///    now and then stretches its wings or yawns. Every minute or two it takes off to soar.
    ///  - Soaring: wide circles on thermals round the peak and over the island, long glides broken by a few
    ///    slow, heavy wing beats, banking into its turns with the tail as a rudder.
    ///  - When Asa comes within ~25 m of a landing spot (flat rocks found by raycasting the snow at runtime,
    ///    near the shrine and the village, or the perch itself), it flies over, flares and lands facing him,
    ///    walks a few steps closer with a diagonal-pair gait (paws planted by raycast foot IK) and sits.
    ///  - Talk (Interact close by): faces Asa, wings folded, sitting like a big cat. Three conversations that
    ///    progress (saved through <see cref="WorldFlags"/>), then short repeat lines.
    ///  - Takes off again (crouch, leap, a powerful downstroke and a burst of snow) when Asa leaves.
    /// Everything stops when Asa is more than <see cref="activeRadius"/> metres away (it waits at its perch).
    ///
    /// The rig is built by the scene builder (PrototypeSceneBuilder.Rimewing.cs): every bone has an identity
    /// rest rotation (axes as the root: +z forward, +y up, +x right), so poses are plain local rotations.
    /// The root transform is the ground point under the body (on the ground) and the body is hung from a
    /// centre point <see cref="centreHeight"/> above it in flight. Nothing on it has a collider.
    /// </summary>
    public sealed class Rimewing : MonoBehaviour, IWorldFlag
    {
        public static Rimewing Instance { get; private set; }

        [Header("Rig (assigned by the builder)")]
        public Transform hips;
        public Transform spine1, spine2, chest, neck1, neck2, head, jaw;
        [Tooltip("Legs in the order front-left, front-right, hind-left, hind-right.")]
        public Transform[] legUpper = new Transform[0];
        public Transform[] legLower = new Transform[0];
        public Transform[] legPaw = new Transform[0];
        [Tooltip("Each paw's ground contact point, in that paw bone's local space.")]
        public Vector3[] padOffset = new Vector3[0];
        [Tooltip("Each paw's ground contact point in the root's local space, standing at rest.")]
        public Vector3[] padRest = new Vector3[0];
        [Tooltip("Tail bones, base to tip.")]
        public Transform[] tail = new Transform[0];
        [Tooltip("Wing bones, left (0) and right (1).")]
        public Transform[] wingShoulder = new Transform[0];
        public Transform[] wingElbow = new Transform[0];
        public Transform[] wingWrist = new Transform[0];
        [Tooltip("Primary feather fans (children of the wrists).")]
        public Transform[] wingPrimaries = new Transform[0];
        [Tooltip("Secondary feather fans (children of the elbows).")]
        public Transform[] wingSecondaries = new Transform[0];
        [Tooltip("Height of the body centre above the root when standing (the flight pivot).")]
        public float centreHeight = 1.66f;

        [Header("Places (world, set by the builder)")]
        public Vector3 perchPoint;
        [Tooltip("Facing (degrees) while it sits on the perch.")]
        public float perchYaw = 180f;
        [Tooltip("Rough places to land near Asa; refined by raycasts at runtime (flat, clear snow or rock).")]
        public Vector3[] landingHints = new Vector3[0];
        [Tooltip("Centres it soars around (the peak, the lake, the shrine, the village...).")]
        public Vector3[] soarCentres = new Vector3[0];

        [Header("Behaviour")]
        public float landTriggerRadius = 25f;
        public float attendRadius = 32f;
        public float leaveRadius = 50f;
        public float talkRadius = 9f;
        [Tooltip("Stops all work when Asa is further than this from the Rimewing and its perch.")]
        public float activeRadius = 600f;
        public float cruiseSpeed = 13f;
        public string flagId = "rimewing:met";
        public Color nameColour = new Color(0.72f, 0.88f, 1f);

        public enum State { Grounded, TakeOff, Flying, Landing, Talking }
        private enum Goal { Soar, ToPerch, ToSpot }

        public State Current => _state;
        /// <summary>True once Asa has spoken with it (saved).</summary>
        public bool Met => _talks > 0;
        /// <summary>How many of the story conversations Asa has had (0..3, saved).</summary>
        public int Conversations => _talks;
        public Vector3 PerchPosition => _perch;

        // IWorldFlag: the first conversation. The later ones are saved by small StageFlag helpers.
        public string FlagId => flagId;
        public bool FlagSet => _talks >= 1;
        public void RestoreFlag() { _talks = Mathf.Max(_talks, 1); }

        private sealed class StageFlag : IWorldFlag
        {
            private readonly Rimewing _owner;
            private readonly int _stage;
            private readonly string _id;
            public StageFlag(Rimewing owner, int stage, string id) { _owner = owner; _stage = stage; _id = id; }
            public string FlagId => _id;
            public bool FlagSet => _owner != null && _owner._talks >= _stage;
            public void RestoreFlag() { if (_owner != null) _owner._talks = Mathf.Max(_owner._talks, _stage); }
        }

        // ------------------------------------------------------------ dialogue (short: it will be voiced)

        private static readonly string[][] StoryLines =
        {
            new[]
            {
                "Hold, little singer. You stand on the Rimewing's snow.",
                "I have kept this peak since the ice was young.",
                "Your song reached me on the wind. Small... but warm.",
                "Tread softly near the frozen shrine. I guard what sleeps there.",
            },
            new[]
            {
                "You came back. Most who see my wings do not.",
                "The silence crept even here. The wind forgot its song.",
                "But when you play, the snow remembers.",
                "Wake the shrine's ice with your music. I will watch.",
            },
            new[]
            {
                "Listen. The peak hums again, low and deep.",
                "That is your doing, singer. I do not forget a gift.",
                "When the world grows quiet, look to the sky. I will be there.",
            },
        };

        private static readonly string[][] AgainLines =
        {
            new[] { "The wind is kind today, singer.", "Go on. I will keep the peak." },
            new[] { "Your song still warms the snow." },
            new[] { "Sing as you climb. The mountain likes it." },
        };

        // ------------------------------------------------------------ state

        private struct Bone
        {
            public Transform T;
            public Vector3 P;
            public Quaternion R;
        }

        private struct Spot
        {
            public Vector3 P;
            public bool Perch;
        }

        private State _state = State.Grounded;
        private Goal _goal = Goal.Soar;
        private int _talks, _againIdx;
        private StageFlag _flag2, _flag3;
        private bool _dormant, _ready;
        private float _nextDormancyCheck;

        // Places
        private Vector3 _perch;
        private readonly List<Spot> _spots = new List<Spot>();
        private bool _atPerch = true;
        private float _spotCooldownUntil;

        // Ground motion
        private Vector3 _groundPos;
        private float _yaw, _yawRate, _speed, _walkBudget, _gPitch;
        private float _lastAsaNear = -100f, _nextSoar, _nextIdleEvent, _idleEventUntil;
        private int _idleEvent; // 0 none, 1 stretch, 2 yawn
        private float _sitHold;
        private bool _firstLandMessage;

        // Flight
        private Vector3 _centre;
        private float _vy, _pitch, _bank, _boostUntil, _soarUntil, _nextRecentre, _boutUntil, _approachStart;
        private bool _bout;
        private Vector3 _soarC;
        private float _soarR = 70f, _soarAlt = 100f, _soarDir = 1f;
        private float _groundBelow = -1000f, _nextProbe;
        private Vector3 _land, _landFwd = Vector3.forward, _approachA;
        private bool _landAtPerch;
        private float _stateT, _landDur, _leapT = 10f;
        private Vector3 _b0, _b1, _b2, _b3;

        // Pose weights (smoothed)
        private float _wSit = 1f, _wSitT = 1f;
        private float _wFly, _wFlyT;
        private float _wFlare, _wFlareT;
        private float _wStretch, _wStretchT;
        private float _flapAmp, _flapAmpT, _flapPhase, _flapFreq = 0.85f, _flapStroke = 38f;
        private float _wAir, _wAirT;
        private float _wReach, _wReachT;
        private float _wLeap, _wLeapT;
        private float _crouch, _crouchT;
        private float _absorb;
        private float _yawn, _yawnT;
        private float _jaw;
        private float _wIK = 1f;
        private float _look, _lookT;
        private Vector3 _lookPoint;
        private float _idleLookYaw, _idleLookPitch, _nextIdleLook;

        // Gait
        private float _gaitPhase;
        private readonly float[] _prevLegP = new float[4];
        private readonly Vector3[] _plant = new Vector3[4];
        private readonly Vector3[] _plantN = { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        private float _rootY;
        private bool _rootYInit;

        // Rig cache
        private Bone _bHips, _bSp1, _bSp2, _bChest, _bN1, _bN2, _bHead, _bJaw;
        private Bone[] _bU, _bL, _bP, _bTail, _bWS, _bWE, _bWW, _bWP, _bWSec;
        private float[] _len1, _len2;
        private Quaternion[] _frameInvU, _frameInvL;
        private bool _legsOk, _wingsOk;

        // Wing poses: per bone (shoulder, elbow, wrist, primaries, secondaries) x = twist (leading edge
        // down), y = sweep (back), z = roll (up), in degrees, mirrored for the left wing.
        private static readonly Vector3[] WingFold =
            { new Vector3(0f, 80f, 112f), new Vector3(0f, -45f, 0f), new Vector3(0f, 75f, 0f), new Vector3(0f, 12f, 0f), Vector3.zero };
        private static readonly Vector3[] WingGlide =
            { new Vector3(-4f, 4f, 7f), new Vector3(0f, -4f, -3f), new Vector3(0f, 6f, 2f), new Vector3(0f, -6f, 0f), Vector3.zero };
        private static readonly Vector3[] WingFlare =
            { new Vector3(-28f, -18f, 24f), new Vector3(0f, -8f, 0f), new Vector3(0f, 12f, 0f), new Vector3(0f, -10f, 0f), new Vector3(0f, -4f, 0f) };
        private static readonly Vector3[] WingStretch =
            { new Vector3(-10f, 10f, 74f), new Vector3(0f, -6f, 6f), new Vector3(0f, 8f, 4f), new Vector3(0f, -8f, 0f), Vector3.zero };
        private readonly Vector3[] _wing = new Vector3[5];

        // Tail poses (pitch up +, yaw), base to tip.
        private static readonly float[] TailStand = { -26f, 6f, 9f, 12f, 14f, 14f };
        private static readonly float[] TailSit = { -46f, 2f, 3f, 4f, 6f, 8f };
        private static readonly float[] TailSitCurl = { 10f, 16f, 18f, 18f, 16f, 12f };
        private static readonly float[] TailFly = { 16f, 2f, 1f, 0f, -1f, -2f };

        // Leg poses (x rotations of upper, lower, paw; + swings back), front then hind.
        private static readonly Vector3 LegTuckF = new Vector3(55f, -100f, 40f), LegTuckH = new Vector3(45f, 25f, 50f);
        private static readonly Vector3 LegReachF = new Vector3(-30f, 10f, -10f), LegReachH = new Vector3(-15f, 10f, -5f);
        private static readonly Vector3 LegLeapF = new Vector3(-45f, -10f, 0f), LegLeapH = new Vector3(35f, 15f, 30f);
        private static readonly Vector3 LegSitH = new Vector3(-40f, 145f, -115f);
        // Gait phase per leg (FL, FR, HL, HR): diagonal pairs FL+HR and FR+HL, a touch apart.
        private static readonly float[] GaitOffsets = { 0f, 0.5f, 0.55f, 0.05f };

        // ------------------------------------------------------------ setup

        private void Awake()
        {
            Instance = this;
            _flag2 = new StageFlag(this, 2, "rimewing:talk-2");
            _flag3 = new StageFlag(this, 3, "rimewing:talk-3");
            CacheRig();
            _perch = perchPoint;
            _groundPos = transform.position;
            _yaw = perchYaw;
            _nextSoar = Time.time + Random.Range(25f, 50f);
            _nextIdleEvent = Time.time + Random.Range(8f, 16f);
            _soarC = _perch;
        }

        private void OnEnable()
        {
            if (Instance == null) Instance = this;
            WorldFlags.Register(this);
            WorldFlags.Register(_flag2);
            WorldFlags.Register(_flag3);
        }

        private void OnDisable()
        {
            WorldFlags.Unregister(this);
            WorldFlags.Unregister(_flag2);
            WorldFlags.Unregister(_flag3);
            if (_state == State.Talking) _state = State.Grounded;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            ResolveSpots();
            SnapToPerch();
            _ready = true;
        }

        private static Bone MakeBone(Transform t)
        {
            return t != null ? new Bone { T = t, P = t.localPosition, R = t.localRotation } : new Bone { T = null, P = Vector3.zero, R = Quaternion.identity };
        }

        private static Bone[] MakeBones(Transform[] ts)
        {
            var b = new Bone[ts != null ? ts.Length : 0];
            for (int i = 0; i < b.Length; i++) b[i] = MakeBone(ts[i]);
            return b;
        }

        private void CacheRig()
        {
            _bHips = MakeBone(hips); _bSp1 = MakeBone(spine1); _bSp2 = MakeBone(spine2); _bChest = MakeBone(chest);
            _bN1 = MakeBone(neck1); _bN2 = MakeBone(neck2); _bHead = MakeBone(head); _bJaw = MakeBone(jaw);
            _bU = MakeBones(legUpper); _bL = MakeBones(legLower); _bP = MakeBones(legPaw);
            _bTail = MakeBones(tail);
            _bWS = MakeBones(wingShoulder); _bWE = MakeBones(wingElbow); _bWW = MakeBones(wingWrist);
            _bWP = MakeBones(wingPrimaries); _bWSec = MakeBones(wingSecondaries);

            _legsOk = _bU.Length == 4 && _bL.Length == 4 && _bP.Length == 4 && padOffset != null && padOffset.Length == 4 &&
                      padRest != null && padRest.Length == 4;
            if (_legsOk)
                for (int i = 0; i < 4; i++)
                    if (_bU[i].T == null || _bL[i].T == null || _bP[i].T == null) _legsOk = false;
            _len1 = new float[4]; _len2 = new float[4];
            _frameInvU = new Quaternion[4]; _frameInvL = new Quaternion[4];
            if (_legsOk)
                for (int i = 0; i < 4; i++)
                {
                    Vector3 aU = _bL[i].P, aL = _bP[i].P; // the child's rest offset in each bone's own space
                    _len1[i] = Mathf.Max(0.05f, aU.magnitude);
                    _len2[i] = Mathf.Max(0.05f, aL.magnitude);
                    _frameInvU[i] = Quaternion.Inverse(Frame(aU.normalized, Vector3.right));
                    _frameInvL[i] = Quaternion.Inverse(Frame(aL.normalized, Vector3.right));
                }
            _wingsOk = _bWS.Length == 2 && _bWE.Length == 2 && _bWW.Length == 2;
        }

        /// <summary>A rotation whose +z is <paramref name="aim"/> and whose +x is <paramref name="side"/> (made perpendicular).</summary>
        private static Quaternion Frame(Vector3 aim, Vector3 side)
        {
            if (aim.sqrMagnitude < 1e-8f) aim = Vector3.forward;
            aim.Normalize();
            Vector3 s = side - aim * Vector3.Dot(side, aim);
            if (s.sqrMagnitude < 1e-6f) s = Vector3.Cross(aim, Vector3.forward);
            if (s.sqrMagnitude < 1e-6f) s = Vector3.Cross(aim, Vector3.up);
            s.Normalize();
            return Quaternion.LookRotation(aim, Vector3.Cross(aim, s));
        }

        // ------------------------------------------------------------ places

        private static float SeaLevel => OceanSystem.Instance != null ? OceanSystem.Instance.seaLevel : 0f;

        private static bool GroundHit(Vector3 at, float up, float down, out RaycastHit hit)
        {
            return Physics.Raycast(at + Vector3.up * up, Vector3.down, out hit, up + down, ~0, QueryTriggerInteraction.Ignore);
        }

        private static bool Clear(Vector3 p) => !Physics.CheckSphere(p + Vector3.up * 2.7f, 2.0f, ~0, QueryTriggerInteraction.Ignore);

        private void ResolveSpots()
        {
            _spots.Clear();
            if (GroundHit(perchPoint, 25f, 60f, out RaycastHit ph) && ph.point.y > SeaLevel + 1f) _perch = ph.point;
            else _perch = perchPoint;
            _spots.Add(new Spot { P = _perch, Perch = true });

            if (landingHints == null) return;
            foreach (var h in landingHints)
            {
                bool found = false;
                Vector3 best = h;
                float bestScore = float.MinValue;
                for (int k = 0; k < 13; k++)
                {
                    Vector3 off = Vector3.zero;
                    if (k > 0)
                    {
                        float r = k <= 6 ? 3.5f : 7f;
                        float a = (k % 6) * Mathf.PI / 3f + (k > 6 ? 0.5f : 0f);
                        off = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    }
                    if (!GroundHit(h + off, 90f, 140f, out RaycastHit hit)) continue;
                    if (hit.normal.y < 0.9f || hit.point.y < SeaLevel + 1f) continue;
                    if (!Clear(hit.point)) continue;
                    float score = hit.normal.y * 4f - off.magnitude * 0.05f;
                    if (score > bestScore) { bestScore = score; best = hit.point; found = true; }
                }
                if (found) _spots.Add(new Spot { P = best, Perch = false });
            }
        }

        private void SnapToPerch()
        {
            _state = State.Grounded;
            _atPerch = true;
            _groundPos = _perch;
            _yaw = perchYaw;
            _speed = 0f; _yawRate = 0f; _vy = 0f; _pitch = 0f; _bank = 0f;
            _wSit = _wSitT = 1f;
            _wFly = _wFlyT = 0f; _wFlare = _wFlareT = 0f; _wStretch = _wStretchT = 0f;
            _flapAmp = _flapAmpT = 0f;
            _wAir = _wAirT = 0f; _wReach = _wReachT = 0f; _wLeap = _wLeapT = 0f;
            _crouch = _crouchT = 0f; _absorb = 0f; _wIK = 1f;
            _rootYInit = false;
            _gPitch = 0f;
            for (int i = 0; i < 4; i++) _plant[i] = _perch;
            transform.SetPositionAndRotation(_perch, Quaternion.Euler(0f, _yaw, 0f));
        }

        // ------------------------------------------------------------ queries

        /// <summary>The Rimewing if pressing Interact now would talk to it, or null.</summary>
        public static Rimewing FindTalkable(PlayerController player)
        {
            var r = Instance;
            return r != null && r.CanTalk(player) ? r : null;
        }

        public bool CanTalk(PlayerController pc)
        {
            if (pc == null || pc.IsOnBoat || pc.IsClimbing || pc.InputLocked) return false;
            if (!_ready || _dormant || !isActiveAndEnabled || _state != State.Grounded) return false;
            if (TitleScreen.Active || HUD.IsMenuOpen || DialogueBox.IsOpen) return false;
            if (HelixController.Instance != null && HelixController.Instance.IsOut) return false;
            Vector3 p = pc.transform.position;
            Vector3 d = p - transform.position;
            if (Mathf.Abs(d.y) > 4f) return false;
            d.y = 0f;
            if (d.magnitude > talkRadius) return false;
            // Boarding, villagers, the cast and chests win the button (the order the prompt shows them in).
            if (WorldQuery.FreeBoatInReach(p) != null || Villager.FindTalkable(pc) != null ||
                CastPresence.FindTalkable(pc) != null || TreasureChest.FindOpenable(pc) != null) return false;
            return true;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        private static Vector3 YawDir(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        private static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / Mathf.Max(1e-5f, b - a));
            return t * t * (3f - 2f * t);
        }

        private static float Damp(float v, float target, float k, float dt) => Mathf.Lerp(v, target, 1f - Mathf.Exp(-k * dt));

        private float CamDistance(Vector3 p)
        {
            var cam = Camera.main;
            return cam != null ? Vector3.Distance(cam.transform.position, p) : 0f;
        }

        private void Sfx(GameAudio.Sfx s, Vector3 at, float volume, float pitch, float range)
        {
            float d = CamDistance(at);
            if (d > range) return;
            float k = 1f - Mathf.Clamp01(d / range);
            GameAudio.Play(s, at, volume * (0.25f + 0.75f * k * k), pitch);
        }

        // ------------------------------------------------------------ behaviour

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            var pc = PlayerController.Instance;
            UpdateDormancy(pc);
            if (_dormant || !_ready || dt <= 0f) return;

            switch (_state)
            {
                case State.Grounded: UpdateGrounded(pc, dt); break;
                case State.TakeOff: UpdateTakeOff(dt); break;
                case State.Flying: UpdateFlying(pc, dt); break;
                case State.Landing: UpdateLanding(pc, dt); break;
                case State.Talking: UpdateTalking(pc, dt); break;
            }
            SmoothWeights(dt);
        }

        private void UpdateDormancy(PlayerController pc)
        {
            if (Time.unscaledTime < _nextDormancyCheck) return;
            _nextDormancyCheck = Time.unscaledTime + 0.5f;
            Vector3 focus;
            if (pc != null) focus = pc.transform.position;
            else if (Camera.main != null) focus = Camera.main.transform.position;
            else return;
            float d = Mathf.Min(Flat(focus, transform.position), Flat(focus, _perch));
            bool dormant = d > activeRadius;
            if (dormant == _dormant) return;
            _dormant = dormant;
            // Asa sailed away: it goes home and waits there.
            if (dormant && _ready && !(_state == State.Grounded && _atPerch)) SnapToPerch();
        }

        private void UpdateGrounded(PlayerController pc, float dt)
        {
            Vector3 me = transform.position;
            bool asaOnLand = pc != null && !pc.IsOnBoat;
            float asaDist = pc != null ? Flat(pc.transform.position, me) : float.MaxValue;
            bool attend = asaOnLand && asaDist < attendRadius && Mathf.Abs(pc.transform.position.y - me.y) < 12f;

            if (attend && CanTalk(pc) && Time.frameCount != DialogueBox.LastClosedFrame && GameInput.Current.InteractPressed)
            {
                StartTalk(pc);
                return;
            }

            float wantSpeed = 0f;
            float wantYaw = _yaw;
            _lookT = 0f;
            if (attend)
            {
                _lastAsaNear = Time.time;
                Vector3 to = pc.transform.position - me; to.y = 0f;
                if (to.sqrMagnitude > 0.01f) wantYaw = YawOf(to);
                float facing = Mathf.Abs(Mathf.DeltaAngle(_yaw, wantYaw));
                // A few steps closer, then sit and watch him.
                if (asaDist > 10f && _walkBudget > 0f && facing < 50f) wantSpeed = asaDist > 14f ? 1.5f : 1.0f;
                _lookPoint = pc.transform.position + Vector3.up * 1.2f;
                _lookT = 1f;
                if (wantSpeed > 0.1f || asaDist > 18f || facing > 35f) { _sitHold = 0f; _wSitT = 0f; }
                else
                {
                    _sitHold += dt;
                    if (_sitHold > 2.2f) _wSitT = 1f;
                }
                _idleEvent = 0;
                _wStretchT = 0f;
                _yawnT = 0f;
                if (!_firstLandMessage && !Met && asaDist < 24f)
                {
                    _firstLandMessage = true;
                    HUD.ShowMessage($"The Rimewing watches you. Press {GameInput.InteractKey} to speak with it.", 4f);
                }
            }
            else
            {
                wantYaw = _atPerch ? perchYaw : _yaw;
                _sitHold = 0f;
                // Asa in view but not close: watch him.
                if (pc != null && asaDist < 70f && Mathf.Abs(pc.transform.position.y - me.y) < 40f)
                {
                    _lookPoint = pc.transform.position + Vector3.up * 1.2f;
                    _lookT = 0.8f;
                }
                IdleEvents();
                _wSitT = _idleEvent == 1 ? 0f : 1f; // it stands up for a wing stretch
                if (!_atPerch)
                {
                    if (Time.time - _lastAsaNear > 6f && asaDist > leaveRadius) { _spotCooldownUntil = Time.time + 20f; BeginTakeOff(Goal.Soar); return; }
                }
                else if (Time.time > _nextSoar && _idleEvent == 0) { BeginTakeOff(Goal.Soar); return; }
            }

            // Asa near a different landing place: fly over to him.
            if (!attend && TryPickSpot(pc, out Spot s, out Vector3 land))
            {
                BeginTakeOff(Goal.ToSpot);
                SetupApproach(land, pc.transform.position - land, s.Perch);
                return;
            }

            GroundMove(wantSpeed, wantYaw, dt);
        }

        private void IdleEvents()
        {
            if (_idleEvent != 0)
            {
                if (Time.time >= _idleEventUntil)
                {
                    _idleEvent = 0;
                    _wStretchT = 0f;
                    _yawnT = 0f;
                    _nextIdleEvent = Time.time + Random.Range(14f, 30f);
                }
                return;
            }
            if (Time.time < _nextIdleEvent) return;
            if (Random.value < 0.5f)
            {
                // A long, slow wing stretch: rise, wings up and out, a lazy shake, fold.
                _idleEvent = 1;
                _idleEventUntil = Time.time + 4.2f;
                _wStretchT = 1f;
                _wSitT = 0f;
                Sfx(GameAudio.Sfx.Swing, transform.position + Vector3.up * 2f, 0.35f, 0.42f, 90f);
            }
            else
            {
                // A cat-like yawn.
                _idleEvent = 2;
                _idleEventUntil = Time.time + 3.0f;
                _yawnT = 1f;
                Sfx(GameAudio.Sfx.WardenRoar, transform.position + Vector3.up * 2.4f, 0.12f, 1.6f, 60f);
            }
        }

        private void GroundMove(float wantSpeed, float wantYaw, float dt)
        {
            float prevYaw = _yaw;
            float turn = wantSpeed > 0.2f ? 70f : 55f;
            _yaw = Mathf.MoveTowardsAngle(_yaw, wantYaw, turn * dt);
            float rate = Mathf.DeltaAngle(prevYaw, _yaw) / dt;
            _yawRate = Damp(_yawRate, rate, 8f, dt);
            _speed = Mathf.MoveTowards(_speed, wantSpeed, 1.6f * dt);
            if (_speed > 0.01f)
            {
                Vector3 next = _groundPos + YawDir(_yaw) * (_speed * dt);
                if (GroundHit(next, 2.5f, 5f, out RaycastHit hit) && hit.normal.y > 0.6f && hit.point.y > SeaLevel + 0.5f)
                {
                    next.y = hit.point.y;
                    _walkBudget -= Flat(next, _groundPos);
                    _groundPos = next;
                }
                else _speed = 0f;
            }
            _groundPos.y = Mathf.Lerp(_groundPos.y, ProbeY(_groundPos), 1f - Mathf.Exp(-10f * dt));
        }

        private float ProbeY(Vector3 p)
        {
            return GroundHit(p, 2.5f, 5f, out RaycastHit hit) ? hit.point.y : p.y;
        }

        private bool TryPickSpot(PlayerController pc, out Spot spot, out Vector3 land)
        {
            spot = default;
            land = Vector3.zero;
            if (pc == null || pc.IsOnBoat || pc.InputLocked || Time.time < _spotCooldownUntil) return false;
            if (DialogueBox.IsOpen || TitleScreen.Active || HUD.IsMenuOpen) return false;
            Vector3 a = pc.transform.position;
            float best = landTriggerRadius;
            int bi = -1;
            for (int i = 0; i < _spots.Count; i++)
            {
                Vector3 p = _spots[i].P;
                if (Mathf.Abs(a.y - p.y) > 15f) continue;
                float d = Flat(a, p);
                if (d >= best) continue;
                if (_state == State.Grounded && Flat(p, transform.position) < 14f) continue; // already here
                best = d;
                bi = i;
            }
            if (bi < 0) return false;
            spot = _spots[bi];
            land = spot.P;
            // Never on top of him: if he stands on the spot, land beside him.
            if (Flat(a, land) < 7.5f)
            {
                Vector3 away = land - a; away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = transform.position - a;
                away.y = 0f;
                away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                bool ok = false;
                for (int k = 0; k < 6 && !ok; k++)
                {
                    Vector3 dir = Quaternion.Euler(0f, k * 60f, 0f) * away;
                    if (!GroundHit(a + dir * 9f, 20f, 40f, out RaycastHit hit)) continue;
                    if (hit.normal.y < 0.82f || hit.point.y < SeaLevel + 1f || !Clear(hit.point)) continue;
                    land = hit.point;
                    ok = true;
                }
                if (!ok) return false;
            }
            return true;
        }

        // ------------------------------------------------------------ talking

        private void StartTalk(PlayerController pc)
        {
            string[] lines;
            int next = _talks;
            if (_talks < StoryLines.Length) { lines = StoryLines[_talks]; next = _talks + 1; }
            else lines = AgainLines[_againIdx++ % AgainLines.Length];

            _state = State.Talking;
            _speed = 0f;
            _wSitT = 1f;
            _sitHold = 3f;
            _idleEvent = 0;
            _wStretchT = 0f;
            _yawnT = 0f;
            Sfx(GameAudio.Sfx.WardenRoar, transform.position + Vector3.up * 2.4f, 0.2f, 1.35f, 40f);
            int stage = next;
            if (!DialogueBox.Open("The Rimewing", lines, nameColour, this, 0.6f, () => OnTalkClosed(stage)))
            {
                HUD.ShowMessage(lines[0], 4f);
                OnTalkClosed(stage);
            }
        }

        private void OnTalkClosed(int stage)
        {
            if (stage > _talks) _talks = stage;
            if (_state == State.Talking) _state = State.Grounded;
            _walkBudget = Mathf.Max(_walkBudget, 2f);
            _lastAsaNear = Time.time;
        }

        private void UpdateTalking(PlayerController pc, float dt)
        {
            // Faces him and sits like a big cat, wings folded, while they talk.
            float wantYaw = _yaw;
            if (pc != null)
            {
                Vector3 to = pc.transform.position - transform.position; to.y = 0f;
                if (to.sqrMagnitude > 0.01f) wantYaw = YawOf(to);
                _lookPoint = pc.transform.position + Vector3.up * 1.2f;
            }
            _lookT = 1f;
            _wSitT = Mathf.Abs(Mathf.DeltaAngle(_yaw, wantYaw)) < 25f ? 1f : 0f;
            if (!DialogueBox.IsOpen || !ReferenceEquals(DialogueBox.Owner, this)) _state = State.Grounded;
            GroundMove(0f, wantYaw, dt);
        }

        // ------------------------------------------------------------ take off

        private void BeginTakeOff(Goal goal)
        {
            _state = State.TakeOff;
            _goal = goal;
            _stateT = 0f;
            _wSitT = 0f;
            _idleEvent = 0;
            _wStretchT = 0.25f;
            _yawnT = 0f;
            _wFlyT = 0f;
            _crouchT = 1f;
            _speed = 0f;
            if (goal == Goal.Soar) PickSoar(true);
        }

        private void UpdateTakeOff(float dt)
        {
            _stateT += dt;
            // A quick crouch (it has to stand from a sit first), then the leap.
            float crouchAt = _wSit > 0.3f ? 1.0f : 0.6f;
            if (_stateT < crouchAt) { GroundMove(0f, _yaw, dt); return; }

            Vector3 at = _groundPos;
            Vector3 fwd = YawDir(_yaw);
            _crouchT = 0f;
            _crouch = Mathf.Min(_crouch, 0.6f);
            _wStretchT = 0f;
            _wFlyT = 1f;
            _wFly = Mathf.Max(_wFly, 0.55f);
            _flapAmpT = 1f;
            _flapAmp = 1f;
            _flapPhase = 0f;
            _flapFreq = 1.05f;
            _flapStroke = 52f;
            _wAirT = 1f;
            _wLeap = _wLeapT = 1f;
            _leapT = 0f;
            _centre = transform.position + transform.rotation * (Vector3.up * centreHeight);
            _speed = 6.5f;
            _vy = 6.5f;
            _pitch = -12f;
            _bank = 0f;
            _boostUntil = Time.time + 3.6f;
            _bout = true;
            _boutUntil = Time.time + 3.6f;
            _approachStart = Time.time;
            _state = State.Flying;
            SnowBurst(at, 1.1f);
            Sfx(GameAudio.Sfx.Swing, at + Vector3.up * 2f, 1f, 0.42f, 140f);
            if (Random.value < 0.35f) Sfx(GameAudio.Sfx.WardenRoar, at + Vector3.up * 2.4f, 0.3f, 1.35f, 120f);
            if (CamDistance(at) < 40f) ThirdPersonCamera.Instance?.Shake(0.12f);
        }

        private void SnowBurst(Vector3 at, float power)
        {
            if (CamDistance(at) > 220f) return;
            GameFX.Dust(at + Vector3.up * 0.1f, Mathf.RoundToInt(14 * power), 0.75f, 2.4f * power);
            GameFX.Dust(at + Vector3.up * 0.3f, Mathf.RoundToInt(8 * power), 0.5f, 1.4f * power);
            GameFX.Ring(at + Vector3.up * 0.15f, new Color(0.85f, 0.93f, 1f), 5.5f * power, 40, 0.42f);
        }

        // ------------------------------------------------------------ flight

        private void PickSoar(bool fresh)
        {
            Vector3 c = _perch;
            if (soarCentres != null && soarCentres.Length > 0 && (!fresh || Random.value < 0.5f))
                c = soarCentres[Random.Range(0, soarCentres.Length)];
            _soarC = c;
            _soarR = Random.Range(48f, 88f);
            _soarAlt = Mathf.Max(c.y + Random.Range(40f, 55f), _perch.y + 18f);
            _soarDir = Random.value < 0.5f ? -1f : 1f;
            _nextRecentre = Time.time + Random.Range(35f, 60f);
            if (fresh) _soarUntil = Time.time + Random.Range(55f, 110f);
        }

        private void SetupApproach(Vector3 land, Vector3 face, bool perch)
        {
            _land = land;
            face.y = 0f;
            _landFwd = face.sqrMagnitude > 0.01f ? face.normalized : YawDir(perchYaw);
            _landAtPerch = perch;
            _approachA = land - _landFwd * 32f + Vector3.up * 16f;
            _approachStart = Time.time;
        }

        private void UpdateFlying(PlayerController pc, float dt)
        {
            _leapT += dt;

            // Goals: soar, go home, or come down by Asa.
            if (_goal != Goal.ToSpot && TryPickSpot(pc, out Spot s, out Vector3 land))
            {
                _goal = Goal.ToSpot;
                SetupApproach(land, pc.transform.position - land, s.Perch);
            }
            else if (_goal == Goal.ToSpot && (pc == null || pc.IsOnBoat || Flat(pc.transform.position, _land) > leaveRadius))
            {
                _goal = Goal.Soar;
                PickSoar(true);
                _soarUntil = Time.time + Random.Range(20f, 40f);
            }
            if (_goal == Goal.Soar && Time.time > _soarUntil)
            {
                _goal = Goal.ToPerch;
                SetupApproach(_perch, YawDir(perchYaw), true);
            }
            if (_goal == Goal.Soar && Time.time > _nextRecentre) PickSoar(false);

            Vector3 target;
            float wantSpeed = cruiseSpeed;
            if (_goal == Goal.Soar)
            {
                Vector3 rel = _centre - _soarC; rel.y = 0f;
                float ang = rel.sqrMagnitude > 1f ? Mathf.Atan2(rel.z, rel.x) : 0f;
                float a2 = ang + _soarDir * 0.45f;
                target = _soarC + new Vector3(Mathf.Cos(a2), 0f, Mathf.Sin(a2)) * _soarR;
                target.y = _soarAlt + 7f * Mathf.Sin(Time.time * 0.07f);
            }
            else
            {
                target = _approachA;
                wantSpeed = 11f;
                Vector3 toLand = _land - _centre; toLand.y = 0f;
                float dA = Vector3.Distance(_centre, _approachA);
                float dL = toLand.magnitude;
                bool lined = dL > 1f && Vector3.Angle(YawDir(_yaw), toLand) < 50f && Vector3.Angle(toLand, _landFwd) < 70f;
                if (dA < 16f || (dL < 40f && lined) || Time.time - _approachStart > 45f)
                {
                    BeginLanding();
                    return;
                }
            }
            Steer(target, wantSpeed, dt);
        }

        private void Steer(Vector3 target, float wantSpeed, float dt)
        {
            Vector3 to = target - _centre;
            float wantYaw = to.x * to.x + to.z * to.z > 0.01f ? YawOf(to) : _yaw;
            float dYaw = Mathf.DeltaAngle(_yaw, wantYaw);
            float wantRate = Mathf.Clamp(dYaw * 0.6f, -28f, 28f);
            _yawRate = Mathf.MoveTowards(_yawRate, wantRate, 30f * dt);
            _yaw += _yawRate * dt;

            float wantVy = Mathf.Clamp((target.y - _centre.y) * 0.35f, -5f, 5f);

            // Keep clear of the mountain: look down and ahead a few times a second.
            if (Time.time >= _nextProbe)
            {
                _nextProbe = Time.time + 0.25f;
                _groundBelow = GroundHit(_centre, 0f, 400f, out RaycastHit hit) ? hit.point.y : SeaLevel;
                Vector3 fwd3 = YawDir(_yaw);
                if (Physics.Raycast(_centre, (fwd3 + Vector3.down * 0.25f).normalized, out RaycastHit ahead, 45f, ~0, QueryTriggerInteraction.Ignore))
                    _groundBelow = Mathf.Max(_groundBelow, ahead.point.y);
            }
            float clear = _centre.y - _groundBelow;
            if (clear < 14f) wantVy = Mathf.Max(wantVy, Mathf.Lerp(5f, 1.5f, clear / 14f));

            _vy = Mathf.MoveTowards(_vy, wantVy, 3f * dt);
            _speed = Mathf.MoveTowards(_speed, wantSpeed, 2f * dt);
            Vector3 fwd = YawDir(_yaw);
            _centre += (fwd * _speed + Vector3.up * _vy) * dt;

            float wantPitch = -Mathf.Atan2(_vy, Mathf.Max(4f, _speed)) * Mathf.Rad2Deg * 0.7f;
            _pitch = Damp(_pitch, wantPitch, 2.5f, dt);
            _bank = Damp(_bank, Mathf.Clamp(-_yawRate * 1.3f, -38f, 38f), 2f, dt);

            // Wing beats: slow, heavy bouts when it needs height or speed, then long glides.
            float need = Mathf.Clamp01(_vy / 3.5f + (wantSpeed - _speed) / 3f);
            bool boost = Time.time < _boostUntil;
            if (Time.time >= _boutUntil)
            {
                _bout = !_bout;
                _boutUntil = Time.time + (_bout ? Random.Range(2.4f, 4.6f) : Random.Range(5f, 11f));
            }
            bool flap = boost || need > 0.4f || _bout;
            _flapAmpT = flap ? (boost ? 1f : Mathf.Lerp(0.75f, 1f, need)) : 0f;
            _flapFreq = Damp(_flapFreq, boost ? 1.0f : 0.82f, 1f, dt);
            _flapStroke = Damp(_flapStroke, boost ? 50f : 38f, 1f, dt);
            _wFlyT = 1f;
            _wFlareT = 0f;
            _wAirT = 1f;
            _wReachT = 0f;
            _wLeapT = _leapT < 0.5f ? 1f : 0f;
            _wSitT = 0f;
            _lookT = 0f;
        }

        // ------------------------------------------------------------ landing

        private void BeginLanding()
        {
            _state = State.Landing;
            _stateT = 0f;
            Vector3 p3 = _land + Vector3.up * centreHeight;
            float dist = Vector3.Distance(_centre, p3);
            _landDur = Mathf.Clamp(dist / 6.5f, 2.8f, 6.5f);
            Vector3 vel = YawDir(_yaw) * _speed + Vector3.up * _vy;
            _b0 = _centre;
            // u = 1 - (1 - t)^2 starts at twice the parameter speed: this keeps the current velocity.
            _b1 = _centre + vel * (_landDur / 6f);
            _b2 = p3 - _landFwd * 4.5f + Vector3.up * 2.6f;
            _b3 = p3;
        }

        private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u)
        {
            float v = 1f - u;
            return v * v * v * a + 3f * v * v * u * b + 3f * v * u * u * c + u * u * u * d;
        }

        private void UpdateLanding(PlayerController pc, float dt)
        {
            _stateT += dt;
            float t = Mathf.Clamp01(_stateT / _landDur);
            float u = 1f - (1f - t) * (1f - t);
            Vector3 p = Bezier(_b0, _b1, _b2, _b3, u);
            Vector3 vel = (p - _centre) / dt;
            _centre = p;
            _speed = new Vector2(vel.x, vel.z).magnitude;
            _vy = vel.y;

            float velYaw = _speed > 0.3f ? YawOf(vel) : _yaw;
            float want = Mathf.LerpAngle(velYaw, YawOf(_landFwd), Smooth(0.5f, 0.92f, t));
            float prev = _yaw;
            _yaw = Mathf.MoveTowardsAngle(_yaw, want, 120f * dt);
            _yawRate = Damp(_yawRate, Mathf.DeltaAngle(prev, _yaw) / dt, 6f, dt);
            _bank = Damp(_bank, Mathf.Clamp(-_yawRate * 0.8f, -25f, 25f) * (1f - t), 3f, dt);
            // Flare: the body tips back, wings cup forward and beat hard, legs reach for the snow.
            float flare = Smooth(0.45f, 0.8f, t);
            float wantPitch = -Mathf.Atan2(_vy, Mathf.Max(4f, _speed)) * Mathf.Rad2Deg * 0.6f * (1f - flare) - 24f * flare * (1f - Smooth(0.9f, 1f, t));
            _pitch = Damp(_pitch, wantPitch, 5f, dt);
            _wFlyT = 1f;
            _wFlareT = flare * (1f - Smooth(0.94f, 1f, t));
            _flapAmpT = t > 0.55f ? 1f : (t < 0.2f ? 0.4f : 0f);
            _flapFreq = Damp(_flapFreq, t > 0.55f ? 1.25f : 0.85f, 3f, dt);
            _flapStroke = Damp(_flapStroke, t > 0.55f ? 46f : 34f, 3f, dt);
            _wAirT = 1f - Smooth(0.85f, 1f, t);
            _wReachT = Smooth(0.45f, 0.8f, t);
            _wLeapT = 0f;
            _wSitT = 0f;
            if (pc != null && !_landAtPerch) { _lookPoint = pc.transform.position + Vector3.up * 1.2f; _lookT = Smooth(0.5f, 0.9f, t); }

            if (t >= 1f) Touchdown();
        }

        private void Touchdown()
        {
            _state = State.Grounded;
            _atPerch = _landAtPerch;
            _groundPos = _land;
            _yaw = YawOf(_landFwd);
            _speed = 0f;
            _yawRate = 0f;
            _vy = 0f;
            _pitch = 0f;
            _bank = 0f;
            _absorb = 1f;
            _wFlyT = 0f;
            _wFlareT = 0f;
            _flapAmpT = 0f;
            _wAirT = 0f;
            _wAir = Mathf.Min(_wAir, 0.3f);
            _wReachT = 0f;
            _wSitT = 0f;
            _sitHold = 0f;
            _walkBudget = 6f;
            _lastAsaNear = Time.time;
            _rootYInit = false;
            for (int i = 0; i < 4; i++) _plant[i] = _land;
            _nextSoar = Time.time + Random.Range(60f, 110f);
            _nextIdleEvent = Time.time + Random.Range(6f, 14f);
            SnowBurst(_land, 1f);
            Sfx(GameAudio.Sfx.Land, _land, 1f, 0.55f, 120f);
            Sfx(GameAudio.Sfx.Swing, _land + Vector3.up * 2f, 0.7f, 0.4f, 120f);
            if (CamDistance(_land) < 35f) ThirdPersonCamera.Instance?.Shake(0.1f);
        }

        // ------------------------------------------------------------ weights

        private void SmoothWeights(float dt)
        {
            _wSit = Mathf.MoveTowards(_wSit, _wSitT, dt * (_wSitT > _wSit ? 0.9f : 1.6f));
            _wFly = Mathf.MoveTowards(_wFly, _wFlyT, dt * 1.1f);
            _wFlare = Mathf.MoveTowards(_wFlare, _wFlareT, dt * 2.2f);
            _wStretch = Mathf.MoveTowards(_wStretch, _wStretchT, dt * (_wStretchT > _wStretch ? 0.9f : 0.7f));
            _flapAmp = Mathf.MoveTowards(_flapAmp, _flapAmpT, dt * (_flapAmpT > _flapAmp ? 1.5f : 0.6f));
            _wAir = Mathf.MoveTowards(_wAir, _wAirT, dt * 2.5f);
            _wReach = Mathf.MoveTowards(_wReach, _wReachT, dt * 2f);
            _wLeap = Mathf.MoveTowards(_wLeap, _wLeapT, dt * 2.2f);
            _crouch = Mathf.MoveTowards(_crouch, _crouchT, dt * 2.2f);
            _absorb = Mathf.MoveTowards(_absorb, 0f, dt * 1.8f);
            _yawn = Mathf.MoveTowards(_yawn, _yawnT, dt * (_yawnT > _yawn ? 1.4f : 1.1f));
            _look = Mathf.MoveTowards(_look, _lookT, dt * 1.2f);
            float ik = _state == State.Flying ? 0f : _state == State.Landing ? 1f - _wAir : 1f;
            _wIK = Mathf.MoveTowards(_wIK, ik, dt * (ik > _wIK ? 3f : 5f));
        }

        // ------------------------------------------------------------ pose

        private void LateUpdate()
        {
            if (_dormant || !_ready) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            float t = Time.time;
            bool airborne = _state == State.Flying || _state == State.Landing;

            // ---- Root
            if (airborne)
            {
                Quaternion rot = Quaternion.Euler(_pitch, _yaw, _bank);
                float bob = -Mathf.Cos(_flapPhase) * 0.12f * _flapAmp * _wFly;
                transform.SetPositionAndRotation(_centre - rot * (Vector3.up * centreHeight) + Vector3.up * bob, rot);
            }
            else
            {
                if (!_rootYInit) { _rootY = _groundPos.y; _rootYInit = true; }
                transform.SetPositionAndRotation(new Vector3(_groundPos.x, _rootY, _groundPos.z), Quaternion.Euler(_gPitch, _yaw, 0f));
            }

            // ---- Flap phase (a whoosh at the top of every downstroke)
            if (_flapAmp > 0.02f || _wStretch > 0.5f)
            {
                float before = _flapPhase;
                float freq = _wStretch > 0.5f && !airborne ? 0.45f : _flapFreq;
                _flapPhase += Mathf.PI * 2f * freq * dt;
                if (_flapPhase >= Mathf.PI * 2f)
                {
                    _flapPhase -= Mathf.PI * 2f;
                    if (_flapAmp > 0.35f && airborne) Sfx(GameAudio.Sfx.Swing, transform.position + Vector3.up * centreHeight, 0.55f * _flapAmp, 0.45f, 160f);
                }
                if (before < Mathf.PI && _flapPhase >= Mathf.PI && _state == State.Landing && _wFlare > 0.5f)
                    SnowBurst(_land, 0.35f);
            }

            // ---- Gait (diagonal pairs) from the ground speed and turning
            bool ground = !airborne;
            float gaitW = ground ? Mathf.Clamp01(_speed / 0.25f + Mathf.Abs(_yawRate) / 25f) : 0f;
            float freqG = Mathf.Lerp(0.55f, 1.1f, Mathf.Clamp01(_speed / 1.8f));
            if (ground) _gaitPhase = Mathf.Repeat(_gaitPhase + freqG * dt * Mathf.Max(gaitW, 0.0001f), 1f);
            float gaitBob = -Mathf.Abs(Mathf.Cos(_gaitPhase * Mathf.PI * 2f)) * 0.035f * gaitW;
            float gaitRoll = Mathf.Sin(_gaitPhase * Mathf.PI * 2f) * 3f * gaitW;

            // ---- Body
            float breath = Mathf.Sin(t * 1.25f);
            float sit = _wSit * (1f - _wAir);
            float crouch = _crouch * (1f - _wAir);
            Vector3 hipOff = new Vector3(0f, -0.82f * sit - 0.34f * crouch - 0.2f * _absorb + gaitBob + Mathf.Sin(t * 1.25f) * 0.006f, 0f);
            Quaternion hipRot = Quaternion.Euler(-30f * sit + 5f * crouch + 4f * _absorb, 0f, gaitRoll);
            Set(_bHips, hipRot, hipOff);
            Set(_bSp1, Quaternion.Euler(-4f * sit + breath * 0.8f, 0f, -gaitRoll * 0.4f), Vector3.zero);
            Set(_bSp2, Quaternion.Euler(-4f * sit + breath * 1.0f, 0f, -gaitRoll * 0.4f), Vector3.zero);
            Set(_bChest, Quaternion.Euler(-4f * sit - breath * 0.6f + 3f * crouch, 0f, -gaitRoll * 1.2f), new Vector3(0f, breath * 0.008f, 0f));

            // ---- Neck and head (base pose per state, then a look and the idle sway)
            float air = _wAir;
            float n1 = Mathf.Lerp(Mathf.Lerp(8f, 14f, sit), 16f, air) + 6f * crouch;
            float n2 = Mathf.Lerp(Mathf.Lerp(-4f, 10f, sit), 8f, air);
            float hd = Mathf.Lerp(Mathf.Lerp(-4f, 10f, sit), -20f, air);
            hd -= 22f * _yawn;
            n2 -= 6f * _yawn;
            float lookYaw = 0f, lookPitch = 0f;
            UpdateIdleLook(t, air);
            if (_bChest.T != null && _bHead.T != null)
            {
                Vector3 target = _look > 0.01f ? _lookPoint : _bHead.T.position + transform.rotation * Quaternion.Euler(_idleLookPitch, _idleLookYaw, 0f) * (Vector3.forward * 10f);
                Vector3 dirL = Quaternion.Inverse(_bChest.T.rotation) * (target - _bHead.T.position);
                if (dirL.sqrMagnitude > 0.01f)
                {
                    float wantYaw = Mathf.Clamp(Mathf.Atan2(dirL.x, dirL.z) * Mathf.Rad2Deg, -75f, 75f);
                    float flat = new Vector2(dirL.x, dirL.z).magnitude;
                    float wantPitch = Mathf.Clamp(-Mathf.Atan2(dirL.y, Mathf.Max(0.01f, flat)) * Mathf.Rad2Deg, -35f, 35f);
                    float w = Mathf.Max(_look, 0.6f) * (1f - 0.7f * air);
                    lookYaw = wantYaw * w;
                    lookPitch = Mathf.Clamp(wantPitch - (n1 + n2 + hd), -40f, 40f) * w;
                }
            }
            float sway = (1f - air) * (1f - _yawn);
            float sY = Mathf.Sin(t * 0.43f) * 3f * sway, sP = Mathf.Sin(t * 0.61f + 1.1f) * 2f * sway;
            Set(_bN1, Quaternion.Euler(n1 + lookPitch * 0.25f, lookYaw * 0.3f, 0f), Vector3.zero);
            Set(_bN2, Quaternion.Euler(n2 + lookPitch * 0.35f, lookYaw * 0.3f, 0f), Vector3.zero);
            float talkNod = 0f;
            bool talking = DialogueBox.IsOpen && ReferenceEquals(DialogueBox.Owner, this);
            if (talking) talkNod = Mathf.Sin(t * 1.7f) * 2f;
            Set(_bHead, Quaternion.Euler(hd + lookPitch * 0.4f + sP + talkNod, lookYaw * 0.4f + sY, -_bank * 0.3f), Vector3.zero);

            // ---- Jaw: yawns wide, works while it speaks.
            float jawWant = 1.5f + 30f * _yawn;
            if (talking)
            {
                if (DialogueBox.IsVoiced) jawWant += DialogueBox.VoiceLevel * 14f;
                else if (DialogueBox.IsTyping) jawWant += (Mathf.Sin(t * 9f) * 0.5f + 0.5f) * 9f;
            }
            if (_state == State.TakeOff) jawWant += 6f;
            _jaw = Damp(_jaw, jawWant, 10f, dt);
            Set(_bJaw, Quaternion.Euler(_jaw, 0f, 0f), Vector3.zero);

            // ---- Tail
            PoseTail(t, sit, air);

            // ---- Wings
            if (_wingsOk) PoseWings(t, airborne);

            // ---- Legs
            if (_legsOk) PoseLegs(dt, ground, gaitW, freqG, sit);
        }

        private static void Set(Bone b, Quaternion q, Vector3 offset)
        {
            if (b.T == null) return;
            b.T.localRotation = b.R * q;
            b.T.localPosition = b.P + offset;
        }

        private void UpdateIdleLook(float t, float air)
        {
            if (t < _nextIdleLook) return;
            _nextIdleLook = t + Random.Range(2.5f, 6f);
            if (air > 0.5f)
            {
                // In flight it looks into the turn.
                _idleLookYaw = Mathf.Clamp(_yawRate * 1.2f, -30f, 30f);
                _idleLookPitch = 8f;
                _nextIdleLook = t + 0.3f;
                return;
            }
            _idleLookYaw = Random.Range(-55f, 55f);
            _idleLookPitch = Random.Range(-12f, 14f);
        }

        private void PoseTail(float t, float sit, float air)
        {
            int n = _bTail.Length;
            for (int i = 0; i < n; i++)
            {
                int k = Mathf.Min(i, TailStand.Length - 1);
                float pitch = Mathf.Lerp(Mathf.Lerp(TailStand[k], TailSit[k], sit), TailFly[k], air);
                float yaw = TailSitCurl[k] * sit * (1f - air);
                float amp = Mathf.Lerp(Mathf.Lerp(7f, 3f, sit), 2f, air) * (0.4f + 0.14f * i);
                yaw += amp * Mathf.Sin(t * Mathf.Lerp(0.9f, 0.6f, sit) - i * 0.55f);
                pitch += 2f * Mathf.Sin(t * 0.7f - i * 0.4f) * (1f - air);
                // In flight the tail is the rudder (and lifts a little on every downstroke).
                yaw -= _yawRate * 0.12f * air;
                pitch += Mathf.Sin(_flapPhase - i * 0.5f) * 3f * _flapAmp * air;
                // (+x tips a bone's +z down, so it lifts a tail that points back along -z.)
                Set(_bTail[i], Quaternion.Euler(pitch, yaw, 0f), Vector3.zero);
            }
        }

        private void PoseWings(float t, bool airborne)
        {
            float c = Mathf.Cos(_flapPhase), s = Mathf.Sin(_flapPhase);
            float fold = Mathf.Max(0f, -s);
            float amp = _flapAmp * _wFly * _flapStroke;
            float stretchBeat = !airborne ? _wStretch * Mathf.Sin(t * 2.8f) * 10f : 0f;
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                for (int b = 0; b < 5; b++) _wing[b] = Vector3.Lerp(WingFold[b], WingGlide[b], _wFly);
                if (amp > 0.01f)
                {
                    float k = amp / 38f;
                    _wing[0] += new Vector3(7f * s * k, -8f * s * k, amp * c);
                    _wing[1] += new Vector3(0f, -26f * fold * k, -8f * fold * k);
                    _wing[2] += new Vector3(0f, 40f * fold * k, -14f * fold * k);
                    _wing[3] += new Vector3(0f, 10f * fold * k, 0f);
                }
                // A little life in the glide.
                float glide = _wFly * (1f - _flapAmp);
                _wing[0].z += Mathf.Sin(t * 1.7f + side) * 1.2f * glide;
                _wing[2].z += Mathf.Sin(t * 2.3f + side * 2f) * 1.5f * glide;
                for (int b = 0; b < 5; b++) _wing[b] = Vector3.Lerp(_wing[b], WingFlare[b], _wFlare);
                for (int b = 0; b < 5; b++) _wing[b] = Vector3.Lerp(_wing[b], WingStretch[b], _wStretch);
                _wing[0].z += stretchBeat;
                // Folded wings breathe with the body.
                _wing[0].z += Mathf.Sin(t * 1.25f) * 0.8f * (1f - _wFly);

                SetWing(_bWS[side], _wing[0], sx);
                SetWing(_bWE[side], _wing[1], sx);
                SetWing(_bWW[side], _wing[2], sx);
                if (side < _bWP.Length) SetWing(_bWP[side], _wing[3], sx);
                if (side < _bWSec.Length) SetWing(_bWSec[side], _wing[4], sx);
            }
        }

        private static void SetWing(Bone b, Vector3 p, float sx)
        {
            if (b.T == null) return;
            Quaternion q = Quaternion.AngleAxis(sx * p.z, Vector3.forward) * Quaternion.AngleAxis(sx * p.y, Vector3.up) * Quaternion.AngleAxis(p.x, Vector3.right);
            b.T.localRotation = b.R * q;
            b.T.localPosition = b.P;
        }

        private void PoseLegs(float dt, bool ground, float gaitW, float freqG, float sit)
        {
            // FK pose first (tucked in flight, reaching to land, the leap, the hind legs folded in a sit).
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                Vector3 fk = Vector3.zero;
                fk = Vector3.Lerp(fk, front ? LegTuckF : LegTuckH, _wAir * (1f - _wReach));
                fk = Vector3.Lerp(fk, front ? LegReachF : LegReachH, _wReach);
                fk = Vector3.Lerp(fk, front ? LegLeapF : LegLeapH, _wLeap);
                if (!front) fk = Vector3.Lerp(fk, LegSitH, sit);
                Set(_bU[i], Quaternion.Euler(fk.x, 0f, 0f), Vector3.zero);
                Set(_bL[i], Quaternion.Euler(fk.y, 0f, 0f), Vector3.zero);
                Set(_bP[i], Quaternion.Euler(fk.z, 0f, 0f), Vector3.zero);
            }
            if (_wIK < 0.01f) return;
            bool near = CamDistance(transform.position) < 140f;

            Vector3 right = transform.right;
            Vector3 fwdFlat = YawDir(_yaw);
            float duty = 0.62f;
            float[] offs = GaitOffsets;
            float frontY = 0f, hindY = 0f;
            float yawRad = _yawRate * Mathf.Deg2Rad;
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                float w = _wIK * (front ? 1f : 1f - sit);
                Vector3 home = padRest[i];
                // Foot velocity relative to the body (walking plus turning in place).
                Vector3 vLocal = new Vector3(yawRad * home.z, 0f, _speed - yawRad * home.x);
                float p = Mathf.Repeat(_gaitPhase + offs[i], 1f);
                float lift = 0f, curl = 0f;
                Vector3 off;
                float span = duty / Mathf.Max(0.3f, freqG);
                if (p < duty)
                {
                    off = vLocal * (span * (0.5f - p / duty));
                    if (_prevLegP[i] > p + 0.5f && gaitW > 0.3f && ground && near)
                    {
                        // A paw comes down: a soft thump and a puff of snow.
                        Vector3 at = _plant[i];
                        Sfx(GameAudio.Sfx.Footstep, at, 0.5f, 0.55f, 45f);
                        GameFX.Dust(at, 2, 0.32f, 0.35f);
                    }
                }
                else
                {
                    float q = (p - duty) / (1f - duty);
                    float sq = q * q * (3f - 2f * q);
                    off = vLocal * (span * (-0.5f + sq));
                    lift = Mathf.Sin(q * Mathf.PI) * 0.22f * gaitW;
                    curl = Mathf.Sin(q * Mathf.PI) * 35f * gaitW;
                }
                _prevLegP[i] = p;
                off *= gaitW;

                Vector3 world = transform.TransformPoint(home + off);
                Vector3 n = Vector3.up;
                if (near || !_rootYInit)
                {
                    if (GroundHit(world, 1.4f, 2.2f, out RaycastHit hit)) { world.y = hit.point.y; n = Vector3.Slerp(Vector3.up, hit.normal, 0.7f); }
                    else world.y = transform.position.y;
                }
                else world.y = transform.position.y;
                _plantN[i] = Vector3.Slerp(_plantN[i], n, 1f - Mathf.Exp(-12f * dt));
                _plant[i] = world;
                if (front) frontY += world.y * 0.5f; else hindY += world.y * 0.5f;
                world += Vector3.up * lift;
                if (w > 0.01f) SolveLeg(i, world, _plantN[i], curl, fwdFlat, right, w);
            }

            // The body follows the ground: height from the paws, pitch from front versus hind.
            if (ground)
            {
                float want = Mathf.Clamp(Mathf.Atan2(hindY - frontY, 1.85f) * Mathf.Rad2Deg, -18f, 18f);
                _gPitch = Damp(_gPitch, want * 0.8f, 6f, dt);
                float avg = (frontY + hindY) * 0.5f;
                float target = Mathf.Lerp(_groundPos.y, Mathf.Min(avg, _groundPos.y + 0.3f), 0.5f);
                _rootY = _rootYInit ? Damp(_rootY, target, 8f, dt) : target;
                _rootYInit = true;
            }
        }

        /// <summary>Two-bone IK for the upper and lower leg, the paw laid flat on the ground.</summary>
        private void SolveLeg(int i, Vector3 plant, Vector3 groundN, float curl, Vector3 fwdFlat, Vector3 right, float weight)
        {
            Transform U = _bU[i].T, L = _bL[i].T, P = _bP[i].T;
            Vector3 f = Vector3.ProjectOnPlane(fwdFlat, groundN);
            if (f.sqrMagnitude < 1e-4f) f = fwdFlat;
            Quaternion pawRot = Quaternion.LookRotation(f.normalized, groundN) * Quaternion.Euler(curl, 0f, 0f);
            Vector3 T = plant - pawRot * padOffset[i];
            Vector3 A = U.position;
            float l1 = _len1[i], l2 = _len2[i];
            Vector3 at = T - A;
            float d = at.magnitude;
            Vector3 dir = d > 1e-4f ? at / d : Vector3.down;
            d = Mathf.Clamp(d, (l1 + l2) * 0.3f, (l1 + l2) * 0.999f);
            Vector3 side = right - dir * Vector3.Dot(right, dir);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(dir, fwdFlat);
            side.Normalize();
            Vector3 bend = Vector3.Cross(dir, side).normalized; // forward when the leg hangs straight down
            float kneeSign = i < 2 ? -1f : 1f;                  // elbows point back, knees forward
            float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
            Vector3 K = A + dir * (cosA * l1) + bend * (kneeSign * sinA * l1);
            Vector3 E = A + dir * d;

            Quaternion upperW = Frame(K - A, side) * _frameInvU[i];
            U.rotation = Quaternion.Slerp(U.rotation, upperW, weight);
            Quaternion lowerW = Frame(E - K, side) * _frameInvL[i];
            L.rotation = Quaternion.Slerp(L.rotation, lowerW, weight);
            P.rotation = Quaternion.Slerp(P.rotation, pawRot, weight);
        }
    }
}
