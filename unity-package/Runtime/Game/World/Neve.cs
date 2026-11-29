using System.Collections;
using GodsRhythm.Core.Music;
using UnityEngine;
using UnityEngine.Rendering;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Neve, the Arctic Axolotl, "the Ghost of the Frozen Deeps" (docs/concept-art/characters/neve_arctic_axolotl.jpg):
    /// a big, gentle, shy lake spirit of frosted ice who lives under the frozen lake of the Frostcrown Isles.
    ///
    /// Behaviour (all procedural, from the bones):
    ///  - Under the ice: she glides slowly beneath the translucent ice (a soft cyan-veined shape seen through it),
    ///    lazy and sinuous (a travelling wave down the spine and tail, legs tucked, gills fluttering). When Asa walks
    ///    on the lake she follows under him, circling slowly when he stands still.
    ///  - The ice-fishing hole: when Asa stands by it she swims under it and surfaces, head and front paws out on the
    ///    rim (paws placed by two-bone IK), gills flaring, a gentle smile, water drips and little ice crystals.
    ///  - Talk (Interact by the hole): two short conversations, saved through <see cref="WorldFlags"/>
    ///    ("neve:talk-1", "neve:talk-2"), then short repeat lines.
    ///  - Song gift: after the first talk, any Helix song played by the hole sends her diving to the bottom of the
    ///    lake; she comes back with a Piece of Heart (an <see cref="InteriorLoot"/> of kind HeartPiece that the builder
    ///    hides deep under the lake, so it counts with the house pieces and saves itself as "houseloot:neve-gift").
    ///  - Now and then, when Asa is nearby, she pops up to blow a ring of frost bubbles; if Starlight Purr comes to
    ///    the hole she splashes her playfully.
    ///  - Asa stepping into the open water (the ice collider stays solid there) is pushed gently back out with a splash.
    /// Everything stops when Asa is more than <see cref="activeRadius"/> metres from the hole.
    ///
    /// The rig is built by the scene builder (PrototypeSceneBuilder.Neve.cs): every bone has an identity rest rotation
    /// (axes as the model root: +z forward, +y up, +x right), so poses are plain local rotations. This component sits on
    /// a static root at the hole; only <see cref="model"/> moves. Nothing on her has a collider.
    /// </summary>
    public sealed class Neve : MonoBehaviour, IWorldFlag
    {
        public static Neve Instance { get; private set; }

        [Header("Rig (assigned by the builder)")]
        [Tooltip("The moving body root: the point under her body at rest (+z forward, +y up).")]
        public Transform model;
        [Tooltip("Spine bones, hips (the rig root) to chest: 4.")]
        public Transform[] spine = new Transform[0];
        public Transform head, jaw;
        [Tooltip("Gill stalks: left top, middle, low, then right top, middle, low.")]
        public Transform[] gills = new Transform[0];
        [Tooltip("Legs in the order front-left, front-right, hind-left, hind-right.")]
        public Transform[] legUpper = new Transform[0];
        public Transform[] legLower = new Transform[0];
        public Transform[] legFoot = new Transform[0];
        [Tooltip("Tail bones, base to tip: 6.")]
        public Transform[] tail = new Transform[0];
        [Tooltip("Body centre in the model's local space (the swimming pivot).")]
        public Vector3 centreLocal = new Vector3(0f, 0.62f, -0.1f);

        [Header("Home (world, set by the builder)")]
        [Tooltip("Centre of the ice-fishing hole, on the ice surface (its y is the ice height).")]
        public Vector3 holeCentre;
        public float holeRadius = 1.1f;
        [Tooltip("Centre of the frozen lake, on the ice.")]
        public Vector3 lakeCentre;
        public float lakeRadius = 24f;
        [Tooltip("She stays within this distance of the lake centre (deep enough water).")]
        public float swimRadius = 17f;
        [Tooltip("Body centre below the ice while she swims.")]
        public float swimDepth = 0.8f;
        [Tooltip("Height of the ice rim her paws rest on, above the ice.")]
        public float rimHeight = 0.06f;

        [Header("Gift (a Piece of Heart; the loot saves itself)")]
        public InteriorLoot gift;

        [Header("FX")]
        [Tooltip("Alpha-blended particle material (drips, frost bubbles, ice crystals); a soft dot texture is made at runtime.")]
        public Material fxMaterial;

        [Header("Behaviour")]
        public float surfaceRadius = 4.5f;
        public float leaveRadius = 9f;
        public float talkRadius = 3.8f;
        public float songRadius = 9f;
        [Tooltip("Stops all work when Asa is further than this from the hole.")]
        public float activeRadius = 400f;
        public string flagId = "neve:talk-1";
        public Color nameColour = new Color(0.62f, 0.92f, 1f);

        private const float VoicePitch = 1.25f;

        // ------------------------------------------------------------ dialogue (short: it will be voiced)

        private static readonly string[][] StoryLines =
        {
            new[]
            {
                "Oh! You found my little window in the ice.",
                "I am Neve. I have dreamed beneath this lake for a thousand winters.",
                "Your footsteps were warm. I followed them.",
                "Would you sing for me, here by the water?",
            },
            new[]
            {
                "You came back! The ice feels lighter today.",
                "The silence froze my songs. Yours are melting them.",
                "Visit when you like. I will always swim up to say hello.",
            },
        };

        private static readonly string[][] AgainLines =
        {
            new[] { "Hello again, little singer." },
            new[] { "Shh... the fish are dreaming." },
            new[] { "The water is cold, but my heart is not." },
        };

        private static readonly string[] GiftLines =
        {
            "For you. It was sleeping at the bottom of the lake.",
            "Keep it warm.",
        };

        // ------------------------------------------------------------ save

        public string FlagId => flagId;
        public bool FlagSet => _talks >= 1;
        public void RestoreFlag() { _talks = Mathf.Max(_talks, 1); }

        private sealed class StageFlag : IWorldFlag
        {
            private readonly Neve _owner;
            private readonly int _stage;
            private readonly string _id;
            public StageFlag(Neve owner, int stage, string id) { _owner = owner; _stage = stage; _id = id; }
            public string FlagId => _id;
            public bool FlagSet => _owner != null && _owner._talks >= _stage;
            public void RestoreFlag() { if (_owner != null) _owner._talks = Mathf.Max(_owner._talks, _stage); }
        }

        /// <summary>True once Asa has spoken with her (saved).</summary>
        public bool Met => _talks > 0;
        /// <summary>How many of the story conversations Asa has had (0..2, saved).</summary>
        public int Conversations => _talks;
        /// <summary>The ice-fishing hole (world, on the ice).</summary>
        public Vector3 HolePosition => holeCentre;
        /// <summary>True once her Piece of Heart has been given (saved by the loot).</summary>
        public bool GiftGiven => gift != null && gift.Taken;
        /// <summary>True while she rests on the rim of the hole.</summary>
        public bool IsSurfaced => _state == State.Hole && _mode == HoleMode.Surface && _r > 0.9f;

        // ------------------------------------------------------------ state

        private enum State { Swim, ToHole, Hole }
        private enum HoleMode { Surface, Peek, Sink }

        private static readonly float[] SpineAmp = { 2f, 3f, 4f, 5f };          // wave yaw (deg), chest first
        private static readonly float[] TailAmp = { 7f, 9f, 11f, 13f, 15f, 17f }; // tail base to tip

        private State _state = State.Swim;
        private HoleMode _mode = HoleMode.Surface;
        private int _talks, _againIdx;
        private StageFlag _flag2;
        private bool _dormant, _ready, _rigOk;
        private float _nextDormancyCheck;

        // Swimming
        private Vector3 _pos;
        private float _yaw, _yawRate, _speed, _pitch, _bank, _phase, _orbit;
        private Vector3 _wander;
        private float _nextWander, _toHoleT;
        private Vector3 _asaPrev, _asaVel;
        private bool _asaPrevOk;

        // The hole
        private float _holeYaw, _r, _rT, _peekUntil, _enter = 1f;
        private Vector3 _enterPos;
        private Quaternion _enterRot = Quaternion.identity;
        private bool _blown, _peekForKitten, _inWater, _kittenHinted;
        private float _nextPeek, _nextKittenPlay, _nextSplashMsg, _nextDrip, _nextCrystal, _lookKittenUntil;

        // Pose weights
        private float _dip, _dipT, _happy, _happyUntil, _look, _talkMouth;
        private Vector3 _lookPoint;

        // Gift: 0 none, 1 diving for it, 2 away at the bottom, 3 coming back, 4 giving, 5 given
        private int _giftStage;
        private float _giftTimer;
        private Vector3 _giftAway;

        // Rig cache
        private Quaternion[] _restSpine, _restTail, _restGill, _restU, _restL, _restF;
        private Quaternion _restHead = Quaternion.identity, _restJaw = Quaternion.identity;

        // FX
        private ParticleSystem _drops, _frost;
        private Material _fxMat;
        private Texture2D _dotTex;

        private float IceY => holeCentre.y;

        // ------------------------------------------------------------ setup

        private void Awake()
        {
            Instance = this;
            _flag2 = new StageFlag(this, 2, "neve:talk-2");
            CacheRig();
            MakeFx();
            _yaw = Random.Range(0f, 360f);
            _pos = lakeCentre + Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward * (swimRadius * 0.5f);
            _pos.y = IceY - swimDepth;
            _wander = _pos;
            _nextPeek = Time.time + Random.Range(20f, 40f);
            _nextKittenPlay = Time.time + 8f;
        }

        private void OnEnable()
        {
            if (Instance == null) Instance = this;
            WorldFlags.Register(this);
            WorldFlags.Register(_flag2);
            GameSession.SongPlayed += OnSongPlayed;
        }

        private void OnDisable()
        {
            WorldFlags.Unregister(this);
            WorldFlags.Unregister(_flag2);
            GameSession.SongPlayed -= OnSongPlayed;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_fxMat != null) Destroy(_fxMat);
            if (_dotTex != null) Destroy(_dotTex);
        }

        private void Start()
        {
            _ready = true;
        }

        private static Quaternion[] Rest(Transform[] ts)
        {
            var q = new Quaternion[ts != null ? ts.Length : 0];
            for (int i = 0; i < q.Length; i++) q[i] = ts[i] != null ? ts[i].localRotation : Quaternion.identity;
            return q;
        }

        private static bool AllSet(Transform[] ts, int n)
        {
            if (ts == null || ts.Length != n) return false;
            for (int i = 0; i < n; i++) if (ts[i] == null) return false;
            return true;
        }

        private void CacheRig()
        {
            _rigOk = model != null && head != null && jaw != null && AllSet(spine, 4) && AllSet(tail, 6) && AllSet(gills, 6) &&
                     AllSet(legUpper, 4) && AllSet(legLower, 4) && AllSet(legFoot, 4);
            if (!_rigOk)
            {
                Debug.LogWarning("[God's Rhythm] Neve: rig incomplete, she stays still.");
                return;
            }
            _restSpine = Rest(spine);
            _restTail = Rest(tail);
            _restGill = Rest(gills);
            _restU = Rest(legUpper);
            _restL = Rest(legLower);
            _restF = Rest(legFoot);
            _restHead = head.localRotation;
            _restJaw = jaw.localRotation;
        }

        // ------------------------------------------------------------ queries

        /// <summary>Neve if pressing Interact now would talk to her, or null.</summary>
        public static Neve FindTalkable(PlayerController player)
        {
            var n = Instance;
            return n != null && n.CanTalk(player) ? n : null;
        }

        public bool CanTalk(PlayerController pc)
        {
            if (pc == null || pc.IsOnBoat || pc.IsClimbing || pc.InputLocked) return false;
            if (!_ready || _dormant || !isActiveAndEnabled || !_rigOk) return false;
            if (_state != State.Hole || _mode != HoleMode.Surface || _r < 0.9f) return false;
            if (_giftStage >= 1 && _giftStage <= 4) return false;
            if (TitleScreen.Active || HUD.IsMenuOpen || DialogueBox.IsOpen) return false;
            if (HelixController.Instance != null && HelixController.Instance.IsOut) return false;
            Vector3 p = pc.transform.position;
            if (Mathf.Abs(p.y - IceY) > 2.5f || Flat(p, holeCentre) > talkRadius) return false;
            // Boarding, villagers, the cast, chests and the Rimewing win the button (the order the prompt shows them in).
            if (WorldQuery.FreeBoatInReach(p) != null || Villager.FindTalkable(pc) != null || CastPresence.FindTalkable(pc) != null ||
                TreasureChest.FindOpenable(pc) != null || Rimewing.FindTalkable(pc) != null) return false;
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
            GameAudio.Play(s, at, volume * (0.3f + 0.7f * k * k), pitch);
        }

        private bool AsaNearHole(PlayerController pc)
        {
            if (pc == null || pc.IsOnBoat) return false;
            Vector3 p = pc.transform.position;
            return Flat(p, holeCentre) < surfaceRadius && Mathf.Abs(p.y - IceY) < 2.5f;
        }

        private bool KittenNearHole(out Vector3 at)
        {
            at = Vector3.zero;
            var cat = StarlightPurr.Instance;
            if (!StarlightPurr.IsAdopted || cat == null || !cat.isActiveAndEnabled) return false;
            at = cat.transform.position;
            return Flat(at, holeCentre) < holeRadius + 1.8f && Mathf.Abs(at.y - IceY) < 1.2f;
        }

        // ------------------------------------------------------------ behaviour

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            var pc = PlayerController.Instance;
            UpdateDormancy(pc);
            if (_dormant || !_ready || !_rigOk || dt <= 0f) return;

            TrackAsa(pc, dt);
            KeepAsaOutOfTheWater(pc, dt);
            switch (_state)
            {
                case State.Swim: UpdateSwim(pc, dt); break;
                case State.ToHole: UpdateToHole(pc, dt); break;
                case State.Hole: UpdateHole(pc, dt); break;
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
            bool dormant = Flat(focus, holeCentre) > activeRadius;
            if (dormant == _dormant) return;
            _dormant = dormant;
            if (!dormant) return;
            // Asa sailed away: she drifts back into the deep and waits there.
            if (_giftStage >= 1 && _giftStage <= 3) _giftStage = 0;
            if (_giftStage != 4)
            {
                if (_state == State.Hole) ExitHole();
                _state = State.Swim;
            }
        }

        private void TrackAsa(PlayerController pc, float dt)
        {
            if (pc == null) { _asaPrevOk = false; return; }
            Vector3 p = pc.transform.position;
            if (_asaPrevOk) _asaVel = Vector3.Lerp(_asaVel, (p - _asaPrev) / dt, 1f - Mathf.Exp(-6f * dt));
            _asaPrev = p;
            _asaPrevOk = true;
            _lookPoint = Time.time < _lookKittenUntil && KittenNearHole(out Vector3 k) ? k + Vector3.up * 0.2f : p + Vector3.up * 1.1f;
        }

        /// <summary>The ice collider stays solid over the hole: if Asa steps onto the water he is nudged back out.</summary>
        private void KeepAsaOutOfTheWater(PlayerController pc, float dt)
        {
            if (pc == null || pc.IsOnBoat || pc.Controller == null || !pc.Controller.enabled) { _inWater = false; return; }
            Vector3 p = pc.transform.position;
            Vector3 d = p - holeCentre;
            d.y = 0f;
            float r = d.magnitude;
            float inner = holeRadius - 0.15f;
            if (r >= inner || Mathf.Abs(p.y - IceY) > 0.8f) { _inWater = false; return; }
            Vector3 dir = r > 0.05f ? d / r : -YawDir(_holeYaw);
            if (!_inWater)
            {
                _inWater = true;
                Splash(new Vector3(p.x, IceY - 0.05f, p.z), 1f);
                Sfx(GameAudio.Sfx.Splash, p, 0.8f, 1.05f, 50f);
                if (Time.time >= _nextSplashMsg)
                {
                    _nextSplashMsg = Time.time + 8f;
                    HUD.ShowMessage("Brr! Far too cold for a swim.", 2.2f);
                }
            }
            float step = Mathf.Min(inner + 0.3f - r, 4.5f * dt);
            if (step > 0f) pc.Controller.Move(dir * step);
        }

        private void UpdateSwim(PlayerController pc, float dt)
        {
            bool asaOn = pc != null && !pc.IsOnBoat;
            Vector3 p = asaOn ? pc.transform.position : _pos;
            float asaHole = asaOn ? Flat(p, holeCentre) : float.MaxValue;

            // The gift: down to the deep middle of the lake, then back up with it.
            if (_giftStage == 2)
            {
                _giftTimer -= dt;
                SwimTowards(_giftAway, 1.5f, dt);
                if (_giftTimer <= 0f) _giftStage = 3;
                return;
            }
            if (_giftStage == 3)
            {
                if (asaOn && asaHole < leaveRadius) { BeginToHole(HoleMode.Surface); return; }
                if (Time.time >= _nextWander || Flat(_pos, _wander) < 1.5f) PickWander();
                SwimTowards(_wander, 0.65f, dt);
                return;
            }

            if (AsaNearHole(pc) && !DialogueBox.IsOpen) { BeginToHole(HoleMode.Surface); return; }
            if (asaOn && Time.time >= _nextKittenPlay && asaHole < 30f && KittenNearHole(out _))
            {
                _peekForKitten = true;
                BeginToHole(HoleMode.Peek);
                return;
            }
            if (Time.time >= _nextPeek)
            {
                if (asaOn && asaHole < 16f && !DialogueBox.IsOpen)
                {
                    _peekForKitten = false;
                    BeginToHole(HoleMode.Peek);
                    return;
                }
                _nextPeek = Time.time + Random.Range(8f, 14f);
            }

            bool onIce = asaOn && Flat(p, lakeCentre) < lakeRadius + 0.5f && p.y > IceY - 1f && p.y < IceY + 2.5f;
            if (onIce)
            {
                // Under Asa: just ahead of him while he walks, a slow circle round him when he stops.
                Vector3 v = _asaVel;
                v.y = 0f;
                Vector3 target;
                if (v.magnitude > 0.6f) target = p + v * 0.7f;
                else
                {
                    _orbit += dt * 0.35f;
                    target = p + new Vector3(Mathf.Cos(_orbit), 0f, Mathf.Sin(_orbit)) * 1.8f;
                }
                SwimTowards(target, 1.6f, dt);
            }
            else
            {
                if (Time.time >= _nextWander || Flat(_pos, _wander) < 1.5f) PickWander();
                SwimTowards(_wander, 0.65f, dt);
            }
        }

        private Vector3 ClampToLake(Vector3 p)
        {
            Vector3 d = p - lakeCentre;
            d.y = 0f;
            if (d.magnitude > swimRadius) d = d.normalized * swimRadius;
            return new Vector3(lakeCentre.x + d.x, p.y, lakeCentre.z + d.z);
        }

        private void SwimTowards(Vector3 target, float maxSpeed, float dt)
        {
            target = ClampToLake(target);
            Vector3 to = target - _pos;
            to.y = 0f;
            float dist = to.magnitude;
            float wantYaw = dist > 0.05f ? YawOf(to) : _yaw;
            float dYaw = Mathf.DeltaAngle(_yaw, wantYaw);
            float wantRate = Mathf.Clamp(dYaw * 1.2f, -45f, 45f);
            _yawRate = Mathf.MoveTowards(_yawRate, wantRate, 70f * dt);
            _yaw += _yawRate * dt;
            float facing = Mathf.Abs(dYaw);
            float wantSpeed = Mathf.Min(maxSpeed, dist * 0.6f) * Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(facing / 120f));
            _speed = Mathf.MoveTowards(_speed, wantSpeed, 0.8f * dt);
            _pos += YawDir(_yaw) * (_speed * dt);
            _pos = ClampToLake(_pos);
            _pos.y = Damp(_pos.y, IceY - swimDepth, 1.5f, dt);
            _bank = Damp(_bank, Mathf.Clamp(-_yawRate * 0.3f, -12f, 12f), 3f, dt);
            _pitch = Damp(_pitch, 0f, 2f, dt);
        }

        private void PickWander()
        {
            _nextWander = Time.time + Random.Range(9f, 16f);
            if (Random.value < 0.3f)
            {
                Vector2 o = Random.insideUnitCircle * 4f;
                _wander = holeCentre + new Vector3(o.x, 0f, o.y);
            }
            else
            {
                Vector2 o = Random.insideUnitCircle * (swimRadius * 0.85f);
                _wander = lakeCentre + new Vector3(o.x, 0f, o.y);
            }
        }

        private Vector3 PickDeepPoint()
        {
            Vector2 o = Random.insideUnitCircle * 4f;
            return lakeCentre + new Vector3(o.x, 0f, o.y);
        }

        private float HoleFacing(PlayerController pc)
        {
            Vector3 to;
            if (_peekForKitten && KittenNearHole(out Vector3 k)) to = k - holeCentre;
            else if (pc != null) to = pc.transform.position - holeCentre;
            else return _state == State.Hole ? _holeYaw : _yaw;
            to.y = 0f;
            return to.sqrMagnitude > 0.04f ? YawOf(to) : (_state == State.Hole ? _holeYaw : _yaw);
        }

        private void BeginToHole(HoleMode mode)
        {
            _state = State.ToHole;
            _mode = mode;
            _toHoleT = 0f;
        }

        private void UpdateToHole(PlayerController pc, float dt)
        {
            _toHoleT += dt;
            float want = HoleFacing(pc);
            Vector3 u = holeCentre - YawDir(want) * 0.5f;
            SwimTowards(u, 1.7f, dt);
            Vector3 d = u - _pos;
            d.y = 0f;
            if (d.magnitude < 0.7f || _toHoleT > 25f) { EnterHole(want); return; }
            // Asa wandered off before she got there.
            if (_mode == HoleMode.Surface && _toHoleT > 1f && _giftStage != 3 &&
                (pc == null || pc.IsOnBoat || Flat(pc.transform.position, holeCentre) > leaveRadius))
                _state = State.Swim;
        }

        private void EnterHole(float yaw)
        {
            _state = State.Hole;
            _holeYaw = yaw;
            _enterPos = model.position;
            _enterRot = model.rotation;
            _enter = 0f;
            _r = 0f;
            _rT = 0f;
            _blown = false;
            _speed = 0f;
            _yawRate = 0f;
            _peekUntil = Time.time + 6f;
        }

        private void ExitHole()
        {
            _state = State.Swim;
            Vector3 fwd = YawDir(_holeYaw);
            _pos = holeCentre - fwd * 0.5f;
            _pos.y = IceY - 1.0f;
            _yaw = _holeYaw;
            _pitch = -12f;
            _bank = 0f;
            _speed = 0.3f;
            _yawRate = 0f;
            _r = 0f;
            _dip = _dipT = 0f;
            _nextPeek = Time.time + Random.Range(25f, 50f);
            if (_peekForKitten) _nextKittenPlay = Time.time + Random.Range(15f, 25f);
            _peekForKitten = false;
            _nextWander = 0f;
            if (_giftStage == 1)
            {
                _giftStage = 2;
                _giftTimer = 4.5f;
                _giftAway = PickDeepPoint();
            }
        }

        private void UpdateHole(PlayerController pc, float dt)
        {
            _enter = Mathf.MoveTowards(_enter, 1f, dt / 0.9f);
            bool talking = DialogueBox.IsOpen && ReferenceEquals(DialogueBox.Owner, this);
            Vector3 p = pc != null ? pc.transform.position : holeCentre;
            bool asaNear = AsaNearHole(pc);
            float asaFlat = pc != null ? Flat(p, holeCentre) : float.MaxValue;

            // She turns round the hole to face Asa (or the kitten she is playing with).
            if (_r > 0.3f && _giftStage != 4) _holeYaw = Mathf.MoveTowardsAngle(_holeYaw, HoleFacing(pc), 40f * dt);

            switch (_mode)
            {
                case HoleMode.Surface:
                    _rT = 1f;
                    if (_giftStage == 1)
                    {
                        if (Time.time > _happyUntil) _mode = HoleMode.Sink; // off to fetch it
                    }
                    else if (!talking && _giftStage != 4)
                    {
                        bool gone = pc == null || pc.IsOnBoat || asaFlat > leaveRadius || Mathf.Abs(p.y - IceY) > 4f;
                        if (gone) _mode = HoleMode.Sink;
                    }
                    break;
                case HoleMode.Peek:
                    _rT = 0.56f;
                    if (asaNear && _giftStage == 0 && !_peekForKitten) { _mode = HoleMode.Surface; break; }
                    if (!_blown && _r > 0.5f)
                    {
                        _blown = true;
                        _peekUntil = Time.time + 2.4f;
                        if (_peekForKitten && KittenNearHole(out Vector3 k)) PlaySplash(k);
                        else BlowFrostRing();
                    }
                    if ((_blown && Time.time > _peekUntil) || (!_blown && Time.time > _peekUntil)) _mode = HoleMode.Sink;
                    break;
                case HoleMode.Sink:
                    _rT = 0f;
                    if (asaNear && _giftStage == 0 && !talking && _r > 0.15f) _mode = HoleMode.Surface; // he came back
                    break;
            }

            float before = _r;
            _r = Mathf.MoveTowards(_r, _rT, (_rT > _r ? 0.42f : 0.55f) * dt);
            if (before < 0.42f && _r >= 0.42f) BreakSurface(true);
            if (before > 0.38f && _r <= 0.38f) BreakSurface(false);
            if (_mode == HoleMode.Sink && _r <= 0.001f) { ExitHole(); return; }

            if (_mode == HoleMode.Surface && _r >= 0.98f)
            {
                if (_giftStage == 3 && !talking)
                {
                    _giftStage = 4;
                    StartCoroutine(PresentGift());
                }
                else if (!talking && CanTalk(pc) && Time.frameCount != DialogueBox.LastClosedFrame && GameInput.Current.InteractPressed)
                {
                    StartTalk();
                }
            }

            // Starlight Purr at the edge: a playful splash.
            if (_r >= 0.5f && _mode != HoleMode.Sink && Time.time >= _nextKittenPlay && KittenNearHole(out Vector3 kp)) PlaySplash(kp);

            // Drips from her chin and gills, and a few ice crystals in the cold air.
            if (_r > 0.45f)
            {
                if (Time.time >= _nextDrip)
                {
                    _nextDrip = Time.time + Random.Range(0.12f, 0.45f);
                    Transform src = Random.value < 0.4f ? jaw : gills[Random.Range(0, gills.Length)];
                    if (src != null) EmitDrop(src.position + Random.insideUnitSphere * 0.08f, Vector3.down * 0.2f, Random.Range(0.025f, 0.045f), 0.7f);
                }
                if (Time.time >= _nextCrystal)
                {
                    _nextCrystal = Time.time + Random.Range(0.7f, 1.5f);
                    EmitCrystals(head.position + Vector3.up * 0.35f, 2, 0.5f);
                }
            }
        }

        // ------------------------------------------------------------ talking and the gift

        private void StartTalk()
        {
            string[] lines;
            int next = _talks;
            if (_talks < StoryLines.Length) { lines = StoryLines[_talks]; next = _talks + 1; }
            else lines = AgainLines[_againIdx++ % AgainLines.Length];
            _happyUntil = Time.time + 1.2f;
            Sfx(GameAudio.Sfx.Splash, holeCentre, 0.25f, 1.7f, 30f);
            int stage = next;
            if (!DialogueBox.Open("Neve", lines, nameColour, this, VoicePitch, () => OnTalkClosed(stage)))
            {
                HUD.ShowMessage(lines[0], 4f);
                OnTalkClosed(stage);
            }
        }

        private void OnTalkClosed(int stage)
        {
            if (stage > _talks) _talks = stage;
            if (stage == 1 && gift != null && !gift.Taken)
                HUD.ShowMessage("Neve would love to hear a Helix song, here by the ice hole.", 4f);
        }

        private void OnSongPlayed(Song song, Vector3 where, Vector3 facing)
        {
            if (!_ready || _dormant || !_rigOk || !isActiveAndEnabled) return;
            if (Flat(where, holeCentre) > songRadius || Mathf.Abs(where.y - IceY) > 4f) return;
            _happyUntil = Time.time + 2f;
            if (_talks >= 1 && gift != null && !gift.Taken && _giftStage == 0)
            {
                if (_state == State.Hole)
                {
                    _giftStage = 1; // a happy wiggle, then she dives
                    _mode = HoleMode.Surface;
                    _happyUntil = Time.time + 1.4f;
                }
                else
                {
                    _giftStage = 2;
                    _giftTimer = 4.5f;
                    _giftAway = PickDeepPoint();
                    _state = State.Swim;
                }
                return;
            }
            // Otherwise she just comes up to listen.
            if (_state == State.Swim && _giftStage == 0)
            {
                _peekForKitten = false;
                BeginToHole(AsaNearHole(PlayerController.Instance) ? HoleMode.Surface : HoleMode.Peek);
            }
        }

        private IEnumerator PresentGift()
        {
            _happyUntil = Time.time + 3f;
            yield return new WaitForSeconds(0.6f);
            var pc = PlayerController.Instance;
            if (gift != null && !gift.Taken && !gift.Busy)
            {
                Vector3 at = holeCentre + YawDir(_holeYaw) * 0.2f;
                at.y = IceY - 0.25f;
                gift.transform.position = at;
                Sfx(GameAudio.Sfx.Splash, at, 0.5f, 1.4f, 40f);
                Splash(new Vector3(at.x, IceY - 0.05f, at.z), 0.6f);
                gift.Use(pc);
                float wait = 0f;
                while (gift != null && (gift.Busy || !gift.Taken) && wait < 8f)
                {
                    wait += Time.deltaTime;
                    yield return null;
                }
            }
            yield return new WaitForSeconds(0.3f);
            if (!DialogueBox.Open("Neve", GiftLines, nameColour, this, VoicePitch, OnGiftLinesClosed))
            {
                HUD.ShowMessage(GiftLines[0], 4f);
                OnGiftLinesClosed();
            }
        }

        private void OnGiftLinesClosed()
        {
            _giftStage = 5;
        }

        // ------------------------------------------------------------ little moments

        private Vector3 WaterAt(Vector3 p) => new Vector3(p.x, IceY - 0.08f, p.z);

        private void BreakSurface(bool rising)
        {
            Vector3 at = WaterAt(holeCentre + YawDir(_holeYaw) * 0.45f);
            Splash(at, rising ? 1f : 0.7f);
            Sfx(GameAudio.Sfx.Splash, at, rising ? 0.6f : 0.45f, rising ? 1.15f : 1.3f, 60f);
            EmitCrystals(at + Vector3.up * 0.4f, rising ? 6 : 3, 0.7f);
        }

        private void Splash(Vector3 at, float power)
        {
            if (CamDistance(at) > 90f) return;
            GameFX.Dust(at, Mathf.RoundToInt(8 * power), 0.28f, 0.9f * power);
            GameFX.Ring(at - Vector3.up * 0.2f, new Color(0.7f, 0.92f, 1f), 1.6f, 24, 0.3f);
            int n = Mathf.RoundToInt(16 * power);
            for (int i = 0; i < n; i++)
            {
                Vector2 o = Random.insideUnitCircle;
                Vector3 v = new Vector3(o.x * 1.3f, Random.Range(1.6f, 3.2f) * power, o.y * 1.3f);
                EmitDrop(at + new Vector3(o.x, 0f, o.y) * 0.3f, v, Random.Range(0.03f, 0.06f), Random.Range(0.6f, 1.0f));
            }
        }

        private void BlowFrostRing()
        {
            Vector3 fwd = YawDir(_holeYaw);
            Vector3 at = WaterAt(holeCentre + fwd * 0.55f);
            _happyUntil = Time.time + 1.5f;
            Sfx(GameAudio.Sfx.Splash, at, 0.3f, 1.9f, 45f);
            if (CamDistance(at) > 90f) return;
            GameFX.Ring(at - Vector3.up * 0.15f, new Color(0.75f, 0.95f, 1f), 2.4f, 30, 0.3f);
            if (_frost == null) return;
            // A ring of frosty bubbles that rises and widens, glinting as it goes.
            for (int i = 0; i < 20; i++)
            {
                float a = i / 20f * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var ep = new ParticleSystem.EmitParams
                {
                    position = at + Vector3.up * 0.3f + d * 0.25f,
                    velocity = d * 0.55f + Vector3.up * Random.Range(0.45f, 0.7f),
                    startSize = Random.Range(0.07f, 0.12f),
                    startLifetime = Random.Range(1.6f, 2.2f),
                    startColor = new Color(0.86f, 0.97f, 1f, 0.75f),
                };
                _frost.Emit(ep, 1);
            }
            EmitCrystals(at + Vector3.up * 0.6f, 8, 0.6f);
        }

        private void PlaySplash(Vector3 kitten)
        {
            _nextKittenPlay = Time.time + Random.Range(9f, 16f);
            _dipT = 1f;
            _happyUntil = Time.time + 1.6f;
            _lookKittenUntil = Time.time + 3f;
            Vector3 to = kitten - holeCentre;
            to.y = 0f;
            Vector3 dir = to.sqrMagnitude > 0.01f ? to.normalized : YawDir(_holeYaw);
            Vector3 at = WaterAt(holeCentre + dir * (holeRadius * 0.75f));
            Sfx(GameAudio.Sfx.DolphinSplash, at, 0.55f, 1.35f, 50f);
            if (CamDistance(at) > 90f) return;
            GameFX.Dust(at, 8, 0.26f, 1.1f);
            for (int i = 0; i < 22; i++)
            {
                Vector3 v = dir * Random.Range(1.4f, 2.6f) + Vector3.up * Random.Range(1.8f, 3.2f) + Random.insideUnitSphere * 0.6f;
                EmitDrop(at, v, Random.Range(0.03f, 0.055f), Random.Range(0.6f, 0.9f));
            }
            var pc = PlayerController.Instance;
            if (!_kittenHinted && pc != null && Flat(pc.transform.position, holeCentre) < 15f)
            {
                _kittenHinted = true;
                HUD.ShowMessage("Neve splashes Starlight Purr! They seem to be friends.", 3f);
            }
        }

        private void SmoothWeights(float dt)
        {
            _happy = Mathf.MoveTowards(_happy, Time.time < _happyUntil ? 1f : 0f, dt * 2f);
            _look = Mathf.MoveTowards(_look, _state == State.Hole && _r > 0.4f ? 1f : 0f, dt * 1.5f);
            _dip = Mathf.MoveTowards(_dip, _dipT, dt * 3.5f);
            if (_dip >= 0.99f) _dipT = 0f;
        }

        // ------------------------------------------------------------ pose

        private void LateUpdate()
        {
            if (_dormant || !_ready || !_rigOk) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            float t = Time.time;

            // ---- Root
            float surf = 0f; // 0 swimming .. 1 resting on the rim
            if (_state == State.Hole)
            {
                float rr = Smooth(0f, 1f, _r);
                Vector3 fwd = YawDir(_holeYaw);
                // Under the hole (head just below the ice) ...
                Quaternion rotU = Quaternion.Euler(-12f, _holeYaw, 0f);
                Vector3 cU = holeCentre - fwd * 0.5f;
                cU.y = IceY - 1.0f;
                Vector3 posU = cU - rotU * centreLocal;
                // ... to resting on the rim: body tipped up, front paws on the ice, the rest of her in the water.
                Quaternion rotS = Quaternion.Euler(-38f, _holeYaw, 0f);
                Vector3 e = holeCentre + fwd * (holeRadius + 0.02f);
                Vector3 posS = e - rotS * new Vector3(0f, 0f, 0.42f);
                Vector3 pos = Vector3.Lerp(posU, posS, rr);
                Quaternion rot = Quaternion.Slerp(rotU, rotS, rr);
                pos.y += Mathf.Sin(t * 1.3f) * 0.015f * rr - _dip * 0.22f;
                if (_enter < 1f)
                {
                    float k = Smooth(0f, 1f, _enter);
                    pos = Vector3.Lerp(_enterPos, pos, k);
                    rot = Quaternion.Slerp(_enterRot, rot, k);
                }
                model.SetPositionAndRotation(pos, rot);
                surf = rr;
            }
            else
            {
                Quaternion rot = Quaternion.Euler(_pitch, _yaw, _bank);
                Vector3 c = _pos + Vector3.up * (Mathf.Sin(t * 0.9f) * 0.04f);
                model.SetPositionAndRotation(c - rot * centreLocal, rot);
            }

            float swim = 1f - Smooth(0.05f, 0.6f, surf);
            float up = Smooth(0.35f, 1f, surf);
            float speedK = _state == State.Hole ? 0f : Mathf.Clamp01(_speed / 1.4f);
            float freq = Mathf.Lerp(0.3f, 0.75f, speedK) * swim + 0.2f * (1f - swim);
            _phase = Mathf.Repeat(_phase + dt * freq * Mathf.PI * 2f, Mathf.PI * 200f);
            float amp = Mathf.Lerp(0.55f, 1f, speedK);

            // ---- Spine: a lazy travelling wave from the chest back (spine[0] is the hips, spine[3] the chest).
            float bodyYaw = 0f;
            for (int i = 0; i < 4; i++)
            {
                int w = 3 - i;
                float yaw = SpineAmp[w] * amp * Mathf.Sin(_phase - w * 0.55f) * swim + Mathf.Sin(t * 0.7f - w * 0.4f) * 1.2f * (1f - swim);
                float pitch = (i == 3 ? 6f : i == 2 ? 4f : 0f) * up + Mathf.Sin(t * 1.1f) * 0.6f; // a breath
                spine[i].localRotation = _restSpine[i] * Quaternion.Euler(pitch, yaw, 0f);
                bodyYaw += yaw;
            }

            // ---- Tail: the wave grows to the tip; resting, it curls down into the water and sways.
            for (int i = 0; i < 6; i++)
            {
                int w = 4 + i;
                float yaw = TailAmp[i] * amp * Mathf.Sin(_phase - w * 0.55f) * swim + Mathf.Sin(t * 0.8f - i * 0.5f) * (3f + i) * (1f - swim);
                float pitch = -9f * up;
                tail[i].localRotation = _restTail[i] * Quaternion.Euler(pitch, yaw, 0f);
            }

            // ---- Legs: tucked back along the body while she swims; resting, the hind legs dangle and paddle.
            for (int leg = 0; leg < 4; leg++)
            {
                bool front = leg < 2;
                float pad = Mathf.Sin(t * 1.6f + leg * 1.7f) * 4f;
                Vector3 tuckU = front ? new Vector3(72f + pad, 0f, 0f) : new Vector3(78f + pad, 0f, 0f);
                Vector3 tuckL = front ? new Vector3(14f, 0f, 0f) : new Vector3(-8f, 0f, 0f);
                Vector3 tuckF = front ? new Vector3(30f, 0f, 0f) : new Vector3(45f, 0f, 0f);
                Vector3 restU = front ? new Vector3(-20f, 0f, 0f) : new Vector3(28f + pad * 2f, 0f, 0f);
                Vector3 restL = front ? Vector3.zero : new Vector3(25f + pad, 0f, 0f);
                Vector3 restF = front ? Vector3.zero : new Vector3(35f, 0f, 0f);
                legUpper[leg].localRotation = _restU[leg] * Quaternion.Euler(Vector3.Lerp(restU, tuckU, swim));
                legLower[leg].localRotation = _restL[leg] * Quaternion.Euler(Vector3.Lerp(restL, tuckL, swim));
                legFoot[leg].localRotation = _restF[leg] * Quaternion.Euler(Vector3.Lerp(restF, tuckF, swim));
            }
            if (up > 0.01f && _state == State.Hole)
            {
                Vector3 fwd = YawDir(_holeYaw);
                Vector3 side = Vector3.Cross(Vector3.up, fwd);
                for (int leg = 0; leg < 2; leg++)
                {
                    float sx = leg == 0 ? -1f : 1f;
                    Vector3 rim = holeCentre + fwd * (holeRadius + 0.02f) + side * (sx * 0.34f);
                    rim.y = IceY + rimHeight + 0.05f - _dip * 0.1f; // the wrist sits just above the paw pad
                    Vector3 target = Vector3.Lerp(legFoot[leg].position, rim, up);
                    Vector3 pole = -fwd + side * (sx * 0.7f) + Vector3.up * 0.2f;
                    SolveLeg(leg, target, pole);
                    Quaternion flat = Quaternion.Euler(0f, _holeYaw + sx * 12f, 0f);
                    legFoot[leg].rotation = Quaternion.Slerp(legFoot[leg].rotation, flat, up);
                }
            }

            // ---- Head: held steady against the swimming wave; resting, it looks at Asa with a little tilt.
            float baseYaw = -bodyYaw * 0.7f * swim;
            float basePitch = 24f * up;
            float lookYaw = baseYaw, lookPitch = basePitch;
            if (_look > 0.01f && head.parent != null)
            {
                Vector3 d = head.parent.InverseTransformDirection(_lookPoint - head.position);
                float h = Mathf.Sqrt(d.x * d.x + d.z * d.z);
                if (h > 0.05f)
                {
                    lookYaw = Mathf.Lerp(baseYaw, Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -40f, 40f), _look);
                    lookPitch = Mathf.Lerp(basePitch, Mathf.Clamp(-Mathf.Atan2(d.y, h) * Mathf.Rad2Deg, -35f, 45f), _look);
                }
            }
            _headYaw = Damp(_headYaw, lookYaw, 5f, dt);
            _headPitch = Damp(_headPitch, lookPitch, 5f, dt);
            float tilt = Mathf.Sin(t * 0.5f) * 4f * up + _happy * Mathf.Sin(t * 6f) * 5f;
            head.localRotation = _restHead * Quaternion.Euler(_headPitch, _headYaw, tilt);

            // ---- Jaw: a soft, closed smile; it moves while she talks and opens a little when she is happy.
            bool talking = DialogueBox.IsOpen && ReferenceEquals(DialogueBox.Owner, this);
            float mouth = talking ? 4f + 5f * Mathf.Abs(Mathf.Sin(t * 8.5f)) : 0f;
            _talkMouth = Damp(_talkMouth, mouth, 14f, dt);
            jaw.localRotation = _restJaw * Quaternion.Euler(2f * up + _talkMouth + _happy * 5f, 0f, 0f);

            // ---- Gills: folded back and fluttering while she swims, flared out when she surfaces or is happy.
            float flare = Mathf.Max(up * 0.7f, _happy);
            float omega = 2.5f + 3f * speedK * swim + 4f * _happy;
            for (int g = 0; g < 6; g++)
            {
                float sx = g < 3 ? -1f : 1f;
                float flutter = Mathf.Sin(t * omega + g * 1.1f) * (3f + 3f * _happy);
                float yaw = sx * 16f * swim - sx * 14f * flare + flutter * sx;
                float lift = sx * (8f * flare + flutter * 0.6f);
                float pitch = Mathf.Sin(t * omega * 0.7f + g) * 2.5f;
                gills[g].localRotation = _restGill[g] * Quaternion.Euler(pitch, yaw, lift);
            }
        }

        private float _headYaw, _headPitch;

        /// <summary>Two-bone IK: puts the leg's foot bone at target, the elbow bending towards pole.</summary>
        private void SolveLeg(int i, Vector3 target, Vector3 pole)
        {
            Transform a = legUpper[i], b = legLower[i], c = legFoot[i];
            Vector3 s = a.position;
            float l1 = Vector3.Distance(b.position, s), l2 = Vector3.Distance(c.position, b.position);
            if (l1 < 1e-3f || l2 < 1e-3f) return;
            Vector3 toT = target - s;
            float dist = toT.magnitude;
            if (dist < 1e-4f) return;
            Vector3 dir = toT / dist;
            float d = Mathf.Clamp(dist, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-3f);
            float x = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
            Vector3 bend = pole - dir * Vector3.Dot(pole, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.Cross(dir, Vector3.right);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.Cross(dir, Vector3.forward);
            bend.Normalize();
            Vector3 elbow = s + dir * x + bend * h;
            a.rotation = Quaternion.FromToRotation(b.position - s, elbow - s) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, s + dir * d - b.position) * b.rotation;
        }

        // ------------------------------------------------------------ particles

        private void MakeFx()
        {
            if (fxMaterial == null) return;
            _dotTex = DotTexture(16);
            _fxMat = new Material(fxMaterial) { name = "Neve Water and Frost (runtime)" };
            if (_fxMat.HasProperty("_BaseMap")) _fxMat.SetTexture("_BaseMap", _dotTex);
            else if (_fxMat.HasProperty("_MainTex")) _fxMat.SetTexture("_MainTex", _dotTex);
            _drops = NewSystem("Neve Drips", 140, 1f);
            _frost = NewSystem("Neve Frost", 160, 0f);
        }

        private ParticleSystem NewSystem(string n, int max, float gravity)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startLifetime = 1f;
            main.startSpeed = 0f;
            main.startSize = 0.05f;
            main.gravityModifier = gravity;
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _fxMat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.None;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.minParticleSize = 0f;
            r.maxParticleSize = 0.3f;
            ps.Play();
            return ps;
        }

        private void EmitDrop(Vector3 at, Vector3 velocity, float size, float life)
        {
            if (_drops == null || CamDistance(at) > 70f) return;
            var ep = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize = size,
                startLifetime = life,
                startColor = new Color(0.78f, 0.93f, 1f, 0.9f),
            };
            _drops.Emit(ep, 1);
        }

        private void EmitCrystals(Vector3 at, int count, float spread)
        {
            if (_frost == null || CamDistance(at) > 70f) return;
            for (int i = 0; i < count; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * spread,
                    velocity = new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.05f, 0.3f), Random.Range(-0.15f, 0.15f)),
                    startSize = Random.Range(0.025f, 0.05f),
                    startLifetime = Random.Range(1.2f, 2.0f),
                    startColor = new Color(0.9f, 0.98f, 1f, 1f),
                };
                _frost.Emit(ep, 1);
            }
        }

        private static Texture2D DotTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Neve Dot", wrapMode = TextureWrapMode.Clamp };
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            return tex;
        }

        // ------------------------------------------------------------ debug

        [ContextMenu("Debug: surface now")]
        public void DebugSurface()
        {
            if (!_ready || !_rigOk) return;
            _dormant = false;
            _peekForKitten = false;
            if (_state == State.Hole) _mode = HoleMode.Surface;
            else BeginToHole(HoleMode.Surface);
        }

        [ContextMenu("Debug: put Asa by the ice hole")]
        public void DebugAsaToHole()
        {
            var pc = PlayerController.Instance;
            if (pc == null || pc.IsOnBoat) return;
            Vector3 away = holeCentre - lakeCentre;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.back;
            Vector3 at = holeCentre - away * 2.8f;
            if (pc.Controller != null) pc.Controller.enabled = false;
            pc.ExitBoat(at + Vector3.up * 0.05f, YawOf(holeCentre - at));
        }

        [ContextMenu("Debug: forget the talks")]
        public void DebugForgetTalks()
        {
            _talks = 0;
            _againIdx = 0;
            if (_giftStage == 5) _giftStage = 0;
        }
    }
}
