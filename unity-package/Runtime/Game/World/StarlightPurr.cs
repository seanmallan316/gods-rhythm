using System.Collections;
using System.Collections.Generic;
using GodsRhythm.Core.Locomotion;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Starlight Purr ("Purr"), Asa's cosmic kitten. She is born from a fallen star in the north woods
    /// (<see cref="PurrStarfall"/>) and follows Asa from then on. Saved as the world flag "pet:purr-adopted".
    ///
    /// Everything is procedural: the builder (PrototypeSceneBuilder.Pet.cs) makes her parts and this script poses
    /// them every frame. Legs use two-bone IK onto a gait (a trot that blends into a bounding run, with leaps when
    /// she is far behind); sit, lie / curl, crouch, play-bow, groom and the in-air pose are blended on top; the head
    /// looks at Asa or at whatever caught her eye; ears turn and twitch; the tail is held up with a curl when she
    /// walks, streams back when she runs, wraps round her when she sits or sleeps.
    ///
    /// Behaviour: follows at a natural distance, sits and purrs when Asa stands still, grooms, curls up asleep
    /// after a long idle, pounces on butterflies (fireflies at night), trots off now and then to point out hidden
    /// treasure within ~12 m with a meow and a trail of gold sparkles, hides behind Asa when enemies are engaged,
    /// waits at the foot of ladders and trees, rides on his shoulders while he swims or dives and in the bow while
    /// he sails, and appears beside him in a puff of stars when he gets far away (door teleports, respawns).
    /// Interact next to her (when nothing else wants the button) pets her. At night her stars glow brighter and a
    /// small point light (no shadows) lights the way. She has no collider and never pushes Asa.
    /// Debug: <see cref="DebugAdopt"/> (also on the component's context menu).
    /// </summary>
    [DefaultExecutionOrder(1010)] // after the player, his visual and the camera have moved this frame
    public sealed class StarlightPurr : MonoBehaviour, IWorldFlag
    {
        public const string AdoptedFlagId = "pet:purr-adopted";

        public static StarlightPurr Instance { get; private set; }
        public static bool IsAdopted => Instance != null && Instance._adopted;
        /// <summary>Set by DarachHorse while Asa rides: Purr sits here on the horse's back (like the boat's bow).</summary>
        public static Transform RideAnchor;

        [Header("Rig (assigned by the builder; found by name if empty)")]
        public Transform model;
        public Transform body;
        public Transform head;
        public Transform earL, earR, eyeL, eyeR;
        [Tooltip("Shoulder / hip pivots: FL, FR, BL, BR.")]
        public Transform[] legs = new Transform[0];
        public Transform[] knees = new Transform[0];
        public Transform[] paws = new Transform[0];
        [Tooltip("Tail segments from the root out.")]
        public Transform[] tail = new Transform[0];
        public Transform tailTip;
        [Tooltip("Additive glow parts (stars, sparkles, ear insides): brighter at night.")]
        public Renderer[] glowRenderers = new Renderer[0];
        [Tooltip("Additive material for her sparkle particles (a soft star texture is made for it at runtime).")]
        public Material sparkleMaterial;

        [Header("Following")]
        public float teleportDistance = 40f;
        public float maxSpeed = 9.5f;

        [Header("Treasure sense")]
        public float treasureRange = 12f;

        [Header("Petting")]
        public float petReach = 0.95f;

        [Header("Night")]
        public float lightRange = 3.4f;
        public float lightIntensity = 0.9f;
        public Color lightColour = new Color(1f, 0.84f, 0.55f);

        public bool Adopted => _adopted;
        public bool BirthPlaying => _mode == Mode.Birth;

        // ------------------------------------------------------------ save
        public string FlagId => AdoptedFlagId;
        public bool FlagSet => _adopted;

        /// <summary>From a save: she is simply at Asa's side (no scene, no message).</summary>
        public void RestoreFlag()
        {
            if (_adopted) return;
            _adopted = true;
            _needsSnap = true;
        }

        // ------------------------------------------------------------ constants
        private const float PawH = 0.014f;
        private static readonly float[] TrotPhase = { 0f, 0.5f, 0.5f, 0f };
        private static readonly float[] BoundPhase = { 0.55f, 0.65f, 0f, 0.1f };
        private static readonly float[] Steer = { 45f, -45f, 90f, -90f, 135f, -135f };
        private static readonly RaycastHit[] Hits = new RaycastHit[12];
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly Color Gold = new Color(1f, 0.82f, 0.45f);

        // Tail poses: pitch (and yaw) of the root segment, then each next segment relative to the one before.
        private static readonly float[] TailUpP = { 62f, 6f, 6f, 8f, 12f, 22f, 26f };
        private static readonly float[] TailRunP = { 16f, -3f, 2f, 3f, 3f, 4f, 4f };
        private static readonly float[] TailSitP = { 22f, 0f, -1f, -1f, -1f, -1f, -1f };
        private static readonly float[] TailSitY = { 20f, 22f, 26f, 28f, 28f, 26f, 24f };
        private static readonly float[] TailLieP = { -24f, 8f, 6f, 4f, 2f, 0f, 0f };
        private static readonly float[] TailLieY = { 35f, 28f, 30f, 30f, 30f, 28f, 26f };
        private static readonly float[] TailLowP = { -28f, 4f, 4f, 4f, 4f, 4f, 4f };
        private static readonly float[] TailHangP = { -78f, 2f, 2f, 2f, 2f, 2f, 2f };

        private enum Mode { Hidden, Birth, Follow, Sit, Sleep, Pounce, Leap, Treasure, Pet, Perch, Bow, WaitClimb, Hide }
        private enum LeapGoal { Point, Shoulder, Bow }

        // ------------------------------------------------------------ state
        private bool _adopted, _needsSnap, _visible = true;
        private Mode _mode = Mode.Hidden;
        private float _modeT;

        private Vector3 _pos;
        private float _yaw, _speed, _vy, _matchSpeed, _stuck, _noGround, _snapWait;
        private float _side = 1f;
        private Quaternion _attachRot = Quaternion.identity;
        private bool _attached;

        private Vector3 _leapFrom, _leapTo;
        private float _leapT, _leapDur, _leapH, _leapVy;
        private LeapGoal _leapGoal;
        private Mode _leapAfter;

        // Asa
        private PlayerController _pc;
        private Transform _asaBody;
        private Vector3 _asaPos, _asaFwd = Vector3.forward, _asaStillAt;
        private float _asaSpeed, _asaStill, _climbFor;
        private Vector3 _climbBase;

        // behaviour
        private float _actT, _actDur;
        private int _act;               // sit sub-action: 0 none, 1 groom, 2 purr, 3 look around
        private Vector3 _sitAsaPos;
        private float _pounceTimer = 9f, _treasureTimer = 6f, _hideCalm;
        private int _pouncePhase;
        private Transform _pounceTarget;
        private Vector3 _pouncePoint;
        private bool _firefly;
        private float _fireflyT, _fireflyEmit;
        private Vector3 _fireflyBase;
        private Vector3 _treasureAt;
        private int _treasurePhase;
        private readonly Dictionary<Object, float> _treasureSeen = new Dictionary<Object, float>();
        private float _petT, _petAngle;
        private int _petCount;
        private bool _purrSaid;
        private Vector3 _trailFrom, _trailTo;
        private float _trailT = -1f, _trailEmit;
        private float _sleepZ;

        // pose
        private float _tSit, _tLie, _tCurl, _tCrouch, _tStretch, _tGroom, _tRub, _tLow, _tHang, _tAir;
        private float _wSit, _wLie, _wCurl, _wCrouch, _wStretch, _wGroom, _wRub, _wLow, _wHang, _wAir;
        private float _cycle, _animSpeed, _slopeTan, _slopePitch, _bodyPitchNow, _airPitch;
        private float _tailSide = 1f;
        private float _sniff;
        private bool _hasLook;
        private Vector3 _lookAt;
        private float _headYaw, _headPitch, _headRoll, _headTilt, _headTiltTarget, _headTiltT;
        private readonly float[] _earTurn = new float[2], _earTurnNow = new float[2];
        private float _earFlat, _earFlatNow, _earTwitchT = 2f;
        private float _eyeOpen = 1f, _eyeTarget = 1f, _blinkT = 3f, _blink;
        private float[] _tailP, _tailY;
        private float _scale = 1f;

        // rig rest data
        private Vector3 _bodyRest;
        private Vector3[] _legPivot;
        private float[] _l1, _l2;
        private Quaternion _earRestL, _earRestR;
        private Vector3 _eyeScaleL = Vector3.one, _eyeScaleR = Vector3.one;
        private bool _rigOk;

        // glow, light, sound, particles
        private MaterialPropertyBlock _mpb;
        private float[] _glowBase;
        private float _glowBoost = -1f;
        private Light _light;
        private AudioSource _sfx, _purr;
        private AudioClip _meowClip, _purrClip, _chirpClip;
        private float _purrTarget, _purrVol;
        private ParticleSystem _fx;
        private Material _fxMat;
        private Texture2D _fxTex;

        // world caches
        private readonly List<Transform> _butterflies = new List<Transform>();
        private readonly List<TreasureChest> _chests = new List<TreasureChest>();
        private float _chestRefresh;

        private bool _promptOn;
        private static GUIStyle _promptStyle;

        // ============================================================ lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            FindRig();
            _mpb = new MaterialPropertyBlock();
            _glowBase = new float[glowRenderers != null ? glowRenderers.Length : 0];
            for (int i = 0; i < _glowBase.Length; i++)
            {
                var r = glowRenderers[i];
                var mat = r != null ? r.sharedMaterial : null;
                _glowBase[i] = mat != null && mat.HasProperty(IntensityId) ? mat.GetFloat(IntensityId) : 1.3f;
            }
            _pos = transform.position;
            _yaw = transform.eulerAngles.y;
            MakeLight();
            MakeAudio();
            SetVisible(false); // hidden until she is adopted
        }

        private void OnEnable() { WorldFlags.Register(this); }
        private void OnDisable() { WorldFlags.Unregister(this); }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_fxMat != null) Destroy(_fxMat);
            if (_fxTex != null) Destroy(_fxTex);
        }

        private void Start()
        {
            foreach (var f in FindObjectsByType<AmbientFlock>(FindObjectsSortMode.None))
            {
                if (f == null || f.kind != AmbientFlock.Kind.Butterfly) continue;
                for (int i = 0; i < f.transform.childCount; i++) _butterflies.Add(f.transform.GetChild(i));
            }
        }

        private void FindRig()
        {
            if (model == null) model = transform.Find("Pet NPC Model");
            if (model == null && transform.childCount > 0) model = transform.GetChild(0);
            if (body == null && model != null) body = model.Find("Body");
            if (head == null && body != null) head = body.Find("Head");
            if (head != null)
            {
                if (earL == null) earL = head.Find("EarL");
                if (earR == null) earR = head.Find("EarR");
                if (eyeL == null) eyeL = head.Find("EyeL");
                if (eyeR == null) eyeR = head.Find("EyeR");
            }
            string[] ln = { "FL", "FR", "BL", "BR" };
            if (body != null && (legs == null || legs.Length != 4 || knees == null || knees.Length != 4 || paws == null || paws.Length != 4))
            {
                legs = new Transform[4]; knees = new Transform[4]; paws = new Transform[4];
                for (int i = 0; i < 4; i++)
                {
                    legs[i] = body.Find("Leg" + ln[i]);
                    knees[i] = legs[i] != null ? legs[i].Find("Knee" + ln[i]) : null;
                    paws[i] = knees[i] != null ? knees[i].Find("Paw" + ln[i]) : null;
                }
            }
            if (body != null && (tail == null || tail.Length == 0))
            {
                var list = new List<Transform>();
                Transform t = body.Find("Tail0");
                for (int i = 1; t != null && i < 16; i++)
                {
                    list.Add(t);
                    t = t.Find("Tail" + i);
                }
                tail = list.ToArray();
            }

            _rigOk = model != null && body != null && head != null && legs != null && legs.Length == 4;
            for (int i = 0; _rigOk && i < 4; i++) _rigOk = legs[i] != null && knees[i] != null && paws[i] != null;
            if (!_rigOk)
            {
                Debug.LogWarning("[God's Rhythm] Starlight Purr: rig incomplete; rebuild the island (God's Rhythm > Build Prototype Island).");
                return;
            }
            _bodyRest = body.localPosition;
            _legPivot = new Vector3[4];
            _l1 = new float[4];
            _l2 = new float[4];
            for (int i = 0; i < 4; i++)
            {
                _legPivot[i] = legs[i].localPosition;
                _l1[i] = Mathf.Max(0.01f, knees[i].localPosition.magnitude);
                _l2[i] = Mathf.Max(0.01f, paws[i].localPosition.magnitude);
            }
            if (earL != null) _earRestL = earL.localRotation;
            if (earR != null) _earRestR = earR.localRotation;
            if (eyeL != null) _eyeScaleL = eyeL.localScale;
            if (eyeR != null) _eyeScaleR = eyeR.localScale;
            int n = tail != null ? tail.Length : 0;
            _tailP = new float[n];
            _tailY = new float[n];
        }

        private void SetVisible(bool on)
        {
            _visible = on;
            if (model != null && model.gameObject.activeSelf != on) model.gameObject.SetActive(on);
            if (_light != null && !on) _light.enabled = false;
        }

        // ============================================================ public API

        /// <summary>Debug / testing: Purr is adopted instantly and appears at Asa's side (saved like a real adoption).</summary>
        public static void DebugAdopt()
        {
            var p = Instance;
            if (p == null) { Debug.LogWarning("[God's Rhythm] Starlight Purr is not in this scene (rebuild the island)."); return; }
            p.AdoptNow(true);
        }

        [ContextMenu("Debug: Adopt Purr now")]
        private void DebugAdoptMenu() => AdoptNow(true);

        private void AdoptNow(bool withEffects)
        {
            if (_mode == Mode.Birth) return;
            _adopted = true;
            _needsSnap = false;
            SnapNearAsa(withEffects);
            if (withEffects) HUD.ShowMessage("Starlight Purr has chosen you!", 3f);
        }

        /// <summary>The birth scene in the crater (PurrStarfall runs it, holding the camera): a curled ball of starlight
        /// uncurls into the kitten, she stretches, trots up to Asa, sniffs him and purrs a Helix note. Ends adopted.</summary>
        public IEnumerator PlayBirth(Vector3 at, Vector3 asaPos)
        {
            if (!_rigOk) { _adopted = true; _needsSnap = true; yield break; }
            _mode = Mode.Birth;
            _modeT = 0f;
            SetVisible(true);
            _pos = at;
            _yaw = YawOf(asaPos - at);
            _speed = 0f;
            _attached = false;
            _tLie = _wLie = 1f; _tCurl = _wCurl = 1f;
            _tSit = _wSit = _tCrouch = _wCrouch = _tStretch = _wStretch = 0f;
            _tAir = _wAir = _tHang = _wHang = _tLow = _wLow = _tRub = _wRub = _tGroom = _wGroom = 0f;
            _eyeTarget = _eyeOpen = 0.1f;
            _hasLook = false;
            _scale = 0.25f;
            _tailSide = 1f;

            // Uncurl from the ball of light.
            for (float t = 0f; t < 1.4f; t += Time.deltaTime)
            {
                _scale = Mathf.Lerp(0.25f, 1f, Mathf.SmoothStep(0f, 1f, t / 1.4f));
                if (Random.value < 0.5f) EmitSparkles(at + Vector3.up * 0.15f, 1, 0.18f, 0.4f, 0.05f, Gold);
                yield return null;
            }
            _scale = 1f;
            _purrTarget = 0.25f;

            // Wakes, blinks, looks at Asa.
            _eyeTarget = 1f;
            _blinkT = 0.35f;
            _hasLook = true;
            _lookAt = asaPos + Vector3.up * 0.95f;
            for (float t = 0f; t < 0.7f; t += Time.deltaTime) yield return null;

            // Stands and stretches (a play bow), then a little shake of the ears.
            _tLie = 0f; _tCurl = 0f; _tStretch = 1f;
            for (float t = 0f; t < 0.9f; t += Time.deltaTime) yield return null;
            _tStretch = 0f;
            _earTurn[0] = -25f; _earTurn[1] = 25f;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime) yield return null;
            _earTurn[0] = _earTurn[1] = 0f;

            // Trots up to Asa.
            Vector3 to = Flat(asaPos - at);
            Vector3 dir = to.sqrMagnitude > 1e-4f ? to.normalized : Vector3.forward;
            Vector3 stop = asaPos - dir * 0.5f;
            _matchSpeed = 0f;
            for (float t = 0f; t < 2.5f; t += Time.deltaTime)
            {
                if (MoveToward(stop, 1.3f, 0.06f, Time.deltaTime)) break;
                Settle(Time.deltaTime);
                yield return null;
            }
            _speed = 0f;
            _yaw = YawOf(asaPos - _pos);

            // Sniffs him...
            _lookAt = asaPos + Vector3.up * 0.45f;
            _sniff = 1f;
            for (int i = 0; i < 3; i++)
            {
                PlayClip(_chirpClip, 0.25f, Random.Range(1.1f, 1.3f));
                for (float t = 0f; t < 0.42f; t += Time.deltaTime) yield return null;
            }
            _sniff = 0f;

            // ...and purrs a Helix note.
            _lookAt = asaPos + Vector3.up * 1f;
            _tSit = 1f;
            _eyeTarget = 0.45f;
            _purrTarget = 0.55f;
            GameAudio.PlayNote(Base.C, 0.32f);
            EmitSparkles(_pos + Vector3.up * 0.3f, 10, 0.15f, 0.6f, 0.05f, Gold);
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                if (Random.value < 0.25f) EmitSparkles(_pos + Vector3.up * 0.25f, 1, 0.12f, 0.5f, 0.04f, Gold);
                yield return null;
            }
            _eyeTarget = 1f;
            _purrTarget = 0f;
            _adopted = true;
            SetMode(Mode.Sit);
            _sitAsaPos = asaPos;
        }

        /// <summary>A few gold sparkle particles (small, cheap, pooled in Purr's own particle system).</summary>
        public static void Sparkle(Vector3 at, int count, float spread, float rise, float size = 0.05f)
        {
            var p = Instance;
            if (p != null) p.EmitSparkles(at, count, spread, rise, size, Gold);
        }

        // ============================================================ per frame

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (!_rigOk) return;
            if (!_adopted && _mode != Mode.Birth)
            {
                if (_visible) SetVisible(false);
                _mode = Mode.Hidden;
                _purrTarget = 0f;
                UpdateAudio(dt);
                return;
            }
            var pc = PlayerController.Instance;
            if (pc == null || dt <= 0f) return;
            _pc = pc;
            ReadAsa(pc, dt);
            _promptOn = false;

            if (_mode == Mode.Birth)
            {
                Settle(dt);
                Finish(dt);
                return;
            }

            if (!_visible) SetVisible(true);
            if (_needsSnap || _mode == Mode.Hidden)
            {
                _needsSnap = false;
                SnapNearAsa(false);
            }
            _modeT += dt;

            if (UpdateAnchors(pc, dt)) { Finish(dt); return; }

            // Far away (a door, a respawn, a fall) or stuck for good: a puff of stars and she is back.
            if (_mode != Mode.Leap && (Vector3.Distance(_pos, _asaPos) > teleportDistance || _noGround > 1.2f))
            {
                if (TryTeleportNearAsa()) { Finish(dt); return; }
            }

            if (_mode == Mode.Leap) { UpdateLeap(dt); Finish(dt); return; }

            // Climbing: wait at the foot of the ladder / tree.
            if (pc.IsClimbing) _climbFor += dt; else _climbFor = 0f;
            if (_climbFor > 0.35f && _mode != Mode.WaitClimb)
            {
                _climbBase = FlatDist(_pos, _asaPos) < 4f ? _pos : _asaPos - _asaFwd * 0.9f;
                SetMode(Mode.WaitClimb);
            }
            else if (_mode == Mode.WaitClimb && !pc.IsClimbing) SetMode(Mode.Follow);

            // Combat: keep away from engaged enemies, behind Asa.
            if (_mode != Mode.WaitClimb)
            {
                bool threat = NearestEnemy(out _);
                if (threat) { _hideCalm = 0f; if (_mode != Mode.Hide) SetMode(Mode.Hide); }
                else if (_mode == Mode.Hide && (_hideCalm += dt) > 1.5f) SetMode(Mode.Follow);
            }

            ResetPoseTargets();
            switch (_mode)
            {
                case Mode.Follow: UpdateFollow(dt); break;
                case Mode.Sit: UpdateSit(dt); break;
                case Mode.Sleep: UpdateSleep(dt); break;
                case Mode.Pounce: UpdatePounce(dt); break;
                case Mode.Treasure: UpdateTreasure(dt); break;
                case Mode.Pet: UpdatePet(dt); break;
                case Mode.WaitClimb: UpdateWaitClimb(dt); break;
                case Mode.Hide: UpdateHide(dt); break;
                default: SetMode(Mode.Follow); break;
            }
            if (_mode != Mode.Leap) Settle(dt);
            UpdatePetInput(pc);
            Finish(dt);
        }

        private void Finish(float dt)
        {
            UpdateSlope();
            Animate(dt);
            UpdateTrail(dt);
            UpdateFirefly(dt);
            UpdateGlowAndLight(dt);
            UpdateAudio(dt);
        }

        private void SetMode(Mode m)
        {
            if (_mode == m) return;
            _mode = m;
            _modeT = 0f;
            _act = 0;
            _actT = Random.Range(2f, 4f);
            if (m == Mode.Sit) { _sitAsaPos = _asaPos; _tailSide = Random.value < 0.5f ? -1f : 1f; }
            if (m == Mode.Sleep) _sitAsaPos = _asaPos;
        }

        private void ResetPoseTargets()
        {
            _tSit = _tLie = _tCurl = _tCrouch = _tStretch = _tGroom = _tRub = _tLow = _tHang = _tAir = 0f;
            _hasLook = false;
            _earFlat = 0f;
            _eyeTarget = 1f;
            _sniff = 0f;
            _purrTarget = 0f;
        }

        private void ReadAsa(PlayerController pc, float dt)
        {
            Vector3 p = pc.transform.position;
            _asaSpeed = pc.HorizontalSpeed;
            _asaPos = p;
            Transform v = pc.visual != null ? pc.visual : pc.transform;
            Vector3 f = Flat(v.forward);
            _asaFwd = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            if (_asaSpeed < 0.25f && FlatDist(p, _asaStillAt) < 0.35f) _asaStill += dt;
            else { _asaStill = 0f; _asaStillAt = p; }
            if (_asaBody == null && pc.visual != null) _asaBody = pc.visual.Find("Body");
        }

        private Vector3 AsaHead => _asaPos + Vector3.up * 1.0f;

        // ============================================================ shoulder, boat

        /// <summary>Swimming / diving: on Asa's shoulders. Sailing: in the bow. Returns true when that took the frame.</summary>
        private bool UpdateAnchors(PlayerController pc, float dt)
        {
            bool swim = (pc.Motor != null && pc.Motor.State == MoveState.Swimming) || UnderwaterZone.DiverActive;
            BoatController boat = pc.IsOnBoat ? WorldQuery.OccupiedBoat() : null;
            bool shoulder = swim || (pc.IsOnBoat && boat == null);
            bool bow = !shoulder && (boat != null || RideAnchor != null);

            if (shoulder || bow)
            {
                LeapGoal goal = shoulder ? LeapGoal.Shoulder : LeapGoal.Bow;
                Mode want = shoulder ? Mode.Perch : Mode.Bow;
                if (_mode == Mode.Leap && _leapGoal == goal) { UpdateLeap(dt); return true; }
                if (_mode != want)
                {
                    Vector3 anchor = AnchorPos(goal, out _);
                    if (Vector3.Distance(_pos, anchor) < 6f) BeginLeap(anchor, goal, want, 0.35f);
                    else { Puff(_pos); _attached = true; _mode = want; _modeT = 0f; Puff(anchor); }
                    if (_mode == Mode.Leap) { UpdateLeap(dt); return true; }
                }
                // Attached.
                Vector3 at = AnchorPos(goal, out Quaternion rot);
                _pos = at;
                _attachRot = rot;
                _attached = true;
                _yaw = rot.eulerAngles.y;
                _speed = 0f;
                _vy = 0f;
                ResetPoseTargets();
                if (shoulder) { _tLie = 1f; _tHang = 1f; _eyeTarget = 0.9f; }
                else { _tSit = 1f; }
                _hasLook = true;
                _lookAt = shoulder ? at + _asaFwd * 3f + Vector3.up * 0.2f : at + (boat != null ? boat.transform.forward : rot * Vector3.forward) * 6f;
                if (bow && boat != null && TreasureCheck(dt, false, true)) { }
                if (shoulder && UnderwaterZone.DiverActive && TreasureCheck(dt, true, false)) { }
                return true;
            }

            // Back on land: hop down beside Asa (stay put while there is nowhere dry to land).
            if (_mode == Mode.Perch || _mode == Mode.Bow || (_mode == Mode.Leap && _leapGoal != LeapGoal.Point))
            {
                if (FindSpotNear(_asaPos, out Vector3 spot))
                {
                    _attached = false;
                    BeginLeap(spot, LeapGoal.Point, Mode.Follow, 0.35f);
                    UpdateLeap(dt);
                    return true;
                }
                if (_mode == Mode.Leap) { UpdateLeap(dt); return true; }
                // Keep riding: Asa is still wading.
                Vector3 at = AnchorPos(LeapGoal.Shoulder, out Quaternion rot);
                _pos = at;
                _attachRot = rot;
                _attached = true;
                _mode = Mode.Perch;
                ResetPoseTargets();
                _tLie = 1f; _tHang = 1f;
                return true;
            }
            _attached = false;
            return false;
        }

        private Vector3 AnchorPos(LeapGoal goal, out Quaternion rot)
        {
            if (goal == LeapGoal.Bow && RideAnchor != null)
            {
                rot = RideAnchor.rotation; // on Darach's back, behind Asa
                return RideAnchor.position;
            }
            if (goal == LeapGoal.Bow)
            {
                var boat = WorldQuery.OccupiedBoat();
                if (boat != null)
                {
                    rot = boat.transform.rotation;
                    return boat.transform.TransformPoint(new Vector3(0f, 0.3f, 1.1f));
                }
            }
            // On the shoulders, lying across them (her head over his right shoulder, tail down his left side).
            Transform b = _asaBody != null ? _asaBody : (_pc != null && _pc.visual != null ? _pc.visual : (_pc != null ? _pc.transform : transform));
            rot = Quaternion.LookRotation(b.right, b.up);
            return b.TransformPoint(new Vector3(0f, 0.95f, -0.17f));
        }

        // ============================================================ leaping, teleporting

        private void BeginLeap(Vector3 to, LeapGoal goal, Mode after, float height = -1f)
        {
            _leapFrom = _pos;
            _leapTo = to;
            _leapGoal = goal;
            _leapAfter = after;
            float d = FlatDist(_pos, to), dy = to.y - _pos.y;
            _leapDur = Mathf.Clamp(0.28f + d * 0.09f, 0.32f, 0.85f);
            _leapH = height > 0f ? height + Mathf.Max(0f, dy) * 0.5f : Mathf.Clamp(0.18f + d * 0.12f + Mathf.Max(0f, dy) * 0.6f, 0.2f, 1.6f);
            _leapT = 0f;
            _speed = 0f;
            _vy = 0f;
            _attached = false;
            _mode = Mode.Leap;
            _modeT = 0f;
            Vector3 f = Flat(to - _pos);
            if (f.sqrMagnitude > 1e-4f) _yaw = YawOf(f);
            GameAudio.Play(GameAudio.Sfx.Jump, _pos, 0.2f, 2.3f);
        }

        private void UpdateLeap(float dt)
        {
            _leapT += dt;
            float u = Mathf.Clamp01(_leapT / Mathf.Max(0.05f, _leapDur));
            Vector3 to = _leapGoal == LeapGoal.Point ? _leapTo : AnchorPos(_leapGoal, out _);
            float yPrev = _pos.y;
            Vector3 p = Vector3.Lerp(_leapFrom, to, u);
            p.y += 4f * _leapH * u * (1f - u);
            _pos = p;
            _leapVy = (p.y - yPrev) / Mathf.Max(dt, 1e-4f);
            Vector3 f = Flat(to - _leapFrom);
            if (f.sqrMagnitude > 1e-4f) _yaw = Mathf.MoveTowardsAngle(_yaw, YawOf(f), 720f * dt);
            ResetPoseTargets();
            _tAir = u > 0.08f && u < 0.9f ? 1f : 0f;
            _airPitch = Mathf.Clamp(-_leapVy * 3f, -18f, 16f);
            _speed = 0f;
            if (u < 1f) return;

            _pos = to;
            if (_leapGoal == LeapGoal.Point) GameFX.Dust(_pos, 2, 0.12f, 0.4f);
            _mode = _leapAfter;
            _modeT = 0f;
            _attached = _leapGoal != LeapGoal.Point;
            _stuck = 0f;
        }

        private bool TryTeleportNearAsa()
        {
            if (FindSpotNear(_asaPos, out Vector3 spot))
            {
                TeleportTo(spot);
                return true;
            }
            // Nowhere dry and open (a tiny room, a ledge): after a moment just appear at his feet.
            _snapWait += Time.deltaTime;
            if (_snapWait > 2f && !_pc.IsOnBoat)
            {
                TeleportTo(_asaPos - _asaFwd * 0.3f);
                return true;
            }
            return false;
        }

        private void TeleportTo(Vector3 p)
        {
            Puff(_pos);
            _pos = p;
            _yaw = YawOf(_asaPos - p);
            _speed = 0f;
            _vy = 0f;
            _stuck = 0f;
            _noGround = 0f;
            _snapWait = 0f;
            _attached = false;
            _scale = 0.55f;
            Puff(p);
            GameAudio.Play(GameAudio.Sfx.PickupShard, p, 0.35f, 1.8f);
            SetMode(Mode.Follow);
        }

        private void SnapNearAsa(bool withEffects)
        {
            if (_pc == null) _pc = PlayerController.Instance;
            if (_pc == null) return;
            _asaPos = _pc.transform.position;
            Vector3 spot;
            if (!FindSpotNear(_asaPos, out spot)) spot = _asaPos - _asaFwd * 0.4f;
            if (withEffects) TeleportTo(spot);
            else
            {
                _pos = spot;
                _yaw = YawOf(_asaPos - spot);
                _speed = 0f;
                _vy = 0f;
                _scale = 1f;
                SetMode(Mode.Follow);
            }
            SetVisible(true);
        }

        private void Puff(Vector3 at)
        {
            EmitSparkles(at + Vector3.up * 0.18f, 18, 0.2f, 0.9f, 0.06f, Gold);
        }

        // ============================================================ behaviours

        private Vector3 FollowSpot()
        {
            Vector3 right = Vector3.Cross(Vector3.up, _asaFwd);
            if (FlatDist(_pos, _asaPos) > 2.5f)
            {
                float s = Vector3.Dot(_pos - _asaPos, right);
                if (Mathf.Abs(s) > 0.3f) _side = Mathf.Sign(s);
            }
            if (_asaSpeed > 0.4f) return _asaPos - _asaFwd * (0.7f + 0.08f * _asaSpeed) + right * (_side * 0.55f);
            return _asaPos + right * (_side * 0.75f) - _asaFwd * 0.25f;
        }

        private void UpdateFollow(float dt)
        {
            Vector3 spot = FollowSpot();
            float dAsa = FlatDist(_pos, _asaPos);
            _matchSpeed = _asaSpeed * 0.95f;
            bool arrived = MoveToward(spot, maxSpeed, 0.3f, dt);

            if (_speed < 2f) { _hasLook = true; _lookAt = AsaHead; }
            if (arrived && _speed < 0.1f)
            {
                // Standing by him: turn to face the way he faces (or him, when he's still).
                Vector3 face = _asaStill > 0.5f ? _asaPos - _pos : _asaFwd;
                TurnTo(YawOf(face), dt, 200f);
                if (_asaStill > 1.4f) { SetMode(Mode.Sit); return; }
            }

            // Blocked (a wall, a ledge, water): leap to him if he's close enough, else she'll catch up by teleport.
            if (_stuck > 1f && dAsa > 2.5f)
            {
                if (FindSpotNear(_asaPos, out Vector3 to) && FlatDist(_pos, to) < 7f && Mathf.Abs(to.y - _pos.y) < 2.5f)
                    BeginLeap(to, LeapGoal.Point, Mode.Follow);
                else if (_stuck > 3f && dAsa > 6f) TryTeleportNearAsa();
                if (_mode != Mode.Follow) return;
            }

            if (arrived || _asaSpeed < 1.5f) MaybeStartSomething(dt);
        }

        private void UpdateSit(float dt)
        {
            _tSit = 1f;
            _hasLook = true;
            _lookAt = AsaHead;
            if (FlatDist(_asaPos, _sitAsaPos) > 0.8f || FlatDist(_pos, _asaPos) > 2.6f) { SetMode(Mode.Follow); return; }
            TurnTo(YawOf(_asaPos - _pos) + 25f * _side, dt, 120f);

            _actT -= dt;
            if (_actT <= 0f)
            {
                if (_act != 0) { _act = 0; _actT = Random.Range(2.5f, 6f); }
                else
                {
                    float r = Random.value;
                    _act = r < 0.3f ? 1 : r < 0.6f ? 2 : 3;
                    _actDur = _act == 1 ? 2.6f : _act == 2 ? 2.4f : 1.6f;
                    _actT = _actDur;
                    if (_act == 3) _lookPoint = _pos + YawDir(_yaw + Random.Range(-120f, 120f)) * 3f + Vector3.up * Random.Range(0f, 1.5f);
                    if (_act == 2) GameAudio.PlayNote(Bases.All[Random.Range(0, Bases.All.Length)], 0.12f);
                }
            }
            if (_act == 1) { _tGroom = 1f; _hasLook = false; _eyeTarget = 0.5f; }
            else if (_act == 2)
            {
                _purrTarget = 0.3f;
                _eyeTarget = 0.45f;
                if (Random.value < dt * 3f) EmitSparkles(_pos + Vector3.up * 0.28f, 1, 0.1f, 0.4f, 0.035f, Gold);
            }
            else if (_act == 3) _lookAt = _lookPoint;

            if (_asaStill > 32f && _modeT > 20f) { SetMode(Mode.Sleep); return; }
            MaybeStartSomething(dt);
        }

        private Vector3 _lookPoint;

        private void UpdateSleep(float dt)
        {
            _tLie = 1f;
            _tCurl = 1f;
            _eyeTarget = 0.08f;
            _purrTarget = 0.14f;
            if (FlatDist(_asaPos, _sitAsaPos) > 0.8f || FlatDist(_pos, _asaPos) > 3f)
            {
                SetMode(Mode.Follow);
                _blinkT = 0.2f;
                return;
            }
            _sleepZ -= dt;
            if (_sleepZ <= 0f)
            {
                _sleepZ = 2.2f;
                EmitSparkles(head.position + Vector3.up * 0.08f, 1, 0.02f, 0.25f, 0.035f, new Color(0.75f, 0.8f, 1f));
            }
        }

        private void UpdateWaitClimb(float dt)
        {
            _matchSpeed = 0f;
            bool arrived = MoveToward(_climbBase, 4f, 0.25f, dt);
            if (arrived) { _tSit = 1f; TurnTo(YawOf(_asaPos - _pos), dt, 180f); }
            _hasLook = true;
            _lookAt = AsaHead;
        }

        private void UpdateHide(float dt)
        {
            if (!NearestEnemy(out Vector3 enemy)) return;
            Vector3 away = Flat(_asaPos - enemy);
            away = away.sqrMagnitude > 1e-4f ? away.normalized : -_asaFwd;
            Vector3 spot = _asaPos + away * 1.0f;
            _matchSpeed = _asaSpeed;
            bool arrived = MoveToward(spot, maxSpeed, 0.25f, dt);
            _tCrouch = arrived ? 0.75f : 0.3f;
            _tLow = 1f;
            _earFlat = 1f;
            _hasLook = true;
            _lookAt = enemy + Vector3.up * 0.8f;
            if (arrived) TurnTo(YawOf(enemy - _pos), dt, 240f);
        }

        private bool NearestEnemy(out Vector3 at)
        {
            at = Vector3.zero;
            var all = EnemyRegistry.All;
            float best = 13f * 13f;
            bool found = false;
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i];
                if (e == null || !e.ShowBar) continue;
                Vector3 p = e.BarPosition - Vector3.up * 2f;
                float d = (Flat(p - _asaPos)).sqrMagnitude;
                if (d < best) { best = d; at = p; found = true; }
            }
            return found;
        }

        // ------------------------------------------------------------ random little things

        private void MaybeStartSomething(float dt)
        {
            _pounceTimer -= dt;
            if (_pounceTimer <= 0f)
            {
                _pounceTimer = Random.Range(8f, 18f);
                if (TryStartPounce()) return;
            }
            TreasureCheck(dt, false, false);
        }

        private bool TryStartPounce()
        {
            // A butterfly fluttering low nearby.
            Transform best = null;
            float bestD = 5.5f;
            for (int i = 0; i < _butterflies.Count; i++)
            {
                var b = _butterflies[i];
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                Vector3 d = b.position - _pos;
                if (d.y < -0.5f || d.y > 1.8f) continue;
                float fd = Flat(d).magnitude;
                if (fd < bestD && fd > 0.8f) { bestD = fd; best = b; }
            }
            if (best != null)
            {
                _pounceTarget = best;
                _firefly = false;
            }
            else
            {
                float night = DayNightCycle.Instance != null ? DayNightCycle.Instance.NightAmount : 0f;
                _pounceTarget = null;
                if (night > 0.4f)
                {
                    // At night, one of her own little fireflies.
                    _firefly = true;
                    _fireflyT = 0f;
                    _fireflyBase = _pos + YawDir(_yaw + Random.Range(-60f, 60f)) * Random.Range(1.6f, 2.6f);
                }
                else if (Random.value < 0.35f)
                {
                    // A leaf in the grass.
                    _firefly = false;
                    _pouncePoint = _pos + YawDir(_yaw + Random.Range(-50f, 50f)) * Random.Range(1.2f, 2f);
                }
                else return false;
            }
            _pouncePhase = 0;
            SetMode(Mode.Pounce);
            return true;
        }

        private Vector3 PounceTargetPos()
        {
            if (_pounceTarget != null) return _pounceTarget.position;
            if (_firefly) return FireflyPos();
            return _pouncePoint;
        }

        private Vector3 FireflyPos()
        {
            float t = _fireflyT;
            return _fireflyBase + new Vector3(Mathf.Sin(t * 1.3f) * 0.5f, 0.35f + 0.15f * Mathf.Sin(t * 2.1f), Mathf.Cos(t * 1.1f) * 0.5f);
        }

        private void UpdatePounce(float dt)
        {
            Vector3 target = PounceTargetPos();
            _hasLook = true;
            _lookAt = target;
            Vector3 flat = Flat(target - _pos);
            if (_pouncePhase == 0)
            {
                // Stalk: crouch low, eyes on it, rear wiggling.
                TurnTo(YawOf(flat), dt, 360f);
                _tCrouch = 1f;
                _earTurn[0] = _earTurn[1] = 0f;
                if (_modeT > 1.0f)
                {
                    Vector3 land = new Vector3(target.x, _pos.y, target.z);
                    if (FindGroundNear(land, out Vector3 g)) land = g;
                    else land = _pos + flat.normalized * Mathf.Min(flat.magnitude, 1.5f);
                    _pouncePhase = 1;
                    BeginLeap(land, LeapGoal.Point, Mode.Pounce, 0.3f + Mathf.Clamp01(target.y - _pos.y) * 0.5f);
                }
                if (FlatDist(_pos, _asaPos) > 8f) SetMode(Mode.Follow);
                return;
            }
            // Landed: bat at it with a paw, then back to Asa.
            _tCrouch = 0.4f;
            _tGroom = _modeT < 0.5f ? 0.6f : 0f;
            if (_modeT < 0.05f)
            {
                if (_firefly) EmitSparkles(target, 6, 0.08f, 1.2f, 0.04f, new Color(0.85f, 1f, 0.55f));
                else if (_pounceTarget == null) GameFX.Dust(_pos + YawDir(_yaw) * 0.15f, 3, 0.12f, 0.5f);
                _firefly = false;
            }
            if (_modeT > 0.9f) SetMode(Mode.Follow);
        }

        private void UpdateFirefly(float dt)
        {
            if (!_firefly) return;
            _fireflyT += dt;
            _fireflyEmit -= dt;
            if (_fireflyEmit > 0f) return;
            _fireflyEmit = 0.09f;
            float blink = 0.5f + 0.5f * Mathf.Sin(_fireflyT * 5f);
            if (blink > 0.3f) EmitSparkles(FireflyPos(), 1, 0.005f, 0.02f, 0.035f + 0.02f * blink, new Color(0.85f, 1f, 0.5f));
            if (_fireflyT > 8f) _firefly = false;
        }

        // ------------------------------------------------------------ treasure sense

        /// <summary>Now and then, when something hidden is near Asa, she points it out. True if she started.</summary>
        private bool TreasureCheck(float dt, bool underwater, bool atSea)
        {
            _treasureTimer -= dt;
            if (_treasureTimer > 0f) return false;
            _treasureTimer = Random.Range(3.5f, 6f);
            if (Random.value > 0.4f) return false;
            if (!FindTreasure(underwater, atSea, out Vector3 at, out Object key)) return false;
            _treasureSeen[key] = Time.time;
            if (underwater || atSea)
            {
                // From the shoulder / the bow: a meow and a trail of sparkles pointing at it.
                Meow();
                StartTrail(head.position, at);
                return true;
            }
            _treasureAt = at;
            _treasurePhase = 0;
            SetMode(Mode.Treasure);
            return true;
        }

        private bool FindTreasure(bool underwater, bool atSea, out Vector3 at, out Object key)
        {
            at = Vector3.zero;
            key = null;
            float best = treasureRange;
            Vector3 a = _asaPos;
            if (underwater)
            {
                foreach (var b in HiddenBubble.All)
                    if (b != null && !b.Taken && b.isActiveAndEnabled) Consider(b, b.transform.position, a, 6f, ref best, ref at, ref key);
                return key != null;
            }
            if (atSea)
            {
                var sunk = SunkenTreasure.All;
                for (int i = 0; i < sunk.Count; i++)
                {
                    var s = sunk[i];
                    if (s != null && !s.Opened && s.isActiveAndEnabled) Consider(s, s.transform.position, a, 40f, ref best, ref at, ref key);
                }
                return key != null;
            }
            foreach (var l in InteriorLoot.All)
                if (l != null && !l.Taken && l.isActiveAndEnabled) Consider(l, l.transform.position, a, 3f, ref best, ref at, ref key);
            if (Time.time >= _chestRefresh)
            {
                _chestRefresh = Time.time + 10f;
                _chests.Clear();
                _chests.AddRange(FindObjectsByType<TreasureChest>(FindObjectsSortMode.None));
            }
            for (int i = 0; i < _chests.Count; i++)
            {
                var c = _chests[i];
                if (c != null && !c.Opened && c.isActiveAndEnabled) Consider(c, c.transform.position, a, 3f, ref best, ref at, ref key);
            }
            return key != null;
        }

        private void Consider(Object o, Vector3 p, Vector3 from, float maxDy, ref float best, ref Vector3 at, ref Object key)
        {
            if (_treasureSeen.TryGetValue(o, out float seen) && Time.time - seen < 45f) return;
            if (Mathf.Abs(p.y - from.y) > maxDy) return;
            float d = FlatDist(p, from);
            if (d >= best) return;
            best = d;
            at = p;
            key = o;
        }

        private void UpdateTreasure(float dt)
        {
            Vector3 to = Flat(_treasureAt - _asaPos);
            float dist = to.magnitude;
            Vector3 dir = dist > 1e-3f ? to / dist : _asaFwd;
            Vector3 spot = _asaPos + dir * Mathf.Min(2.2f, dist * 0.6f);
            _hasLook = true;
            _lookAt = _treasureAt;
            if (_treasurePhase == 0)
            {
                _matchSpeed = 0f;
                bool arrived = MoveToward(spot, 3.2f, 0.25f, dt);
                if (arrived || _modeT > 4f)
                {
                    _treasurePhase = 1;
                    _modeT = 0f;
                }
                return;
            }
            // Sit facing it, meow, and leave a short trail of gold sparkles pointing the way.
            _tSit = 1f;
            TurnTo(YawOf(_treasureAt - _pos), dt, 360f);
            if (_treasurePhase == 1 && _modeT > 0.35f)
            {
                _treasurePhase = 2;
                Meow();
                StartTrail(_pos + Vector3.up * 0.2f, _treasureAt);
            }
            if (_modeT > 2.8f || FlatDist(_asaPos, _pos) > 6f) SetMode(Mode.Follow);
        }

        private void StartTrail(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float len = Mathf.Min(d.magnitude, 4f);
            _trailFrom = from;
            _trailTo = from + (d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward) * len;
            _trailT = 0f;
            _trailEmit = 0f;
        }

        private void UpdateTrail(float dt)
        {
            if (_trailT < 0f) return;
            _trailT += dt;
            _trailEmit -= dt;
            if (_trailEmit <= 0f && _trailT <= 1.1f)
            {
                _trailEmit = 0.05f;
                Vector3 p = Vector3.Lerp(_trailFrom, _trailTo, Mathf.Clamp01(_trailT / 1.0f));
                EmitSparkles(p, 2, 0.05f, 0.15f, 0.05f, Gold);
            }
            if (_trailT > 1.1f) _trailT = -1f;
        }

        // ------------------------------------------------------------ petting

        private void UpdatePetInput(PlayerController pc)
        {
            if (_mode != Mode.Follow && _mode != Mode.Sit && _mode != Mode.Sleep) return;
            if (!CanPetNow(pc)) return;
            _promptOn = true;
            if (!GameInput.Current.InteractPressed) return;
            _petT = 0f;
            Vector3 off = Flat(_pos - _asaPos);
            _petAngle = Mathf.Atan2(off.z, off.x);
            _petCount++;
            _purrSaid = false;
            SetMode(Mode.Pet);
            GameAudio.PlayNote(Base.C, 0.28f);
        }

        private bool CanPetNow(PlayerController pc)
        {
            if (!InteractFree(pc)) return false;
            Vector3 d = _pos - pc.transform.position;
            if (Mathf.Abs(d.y) > 0.6f) return false;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist > petReach) return false;
            // Asa faces her (so the prompt doesn't nag while she sits at his side).
            if (dist > 0.25f && Vector3.Dot(_asaFwd, d / dist) < 0.2f) return false;
            Vector3 p = pc.transform.position;
            float reach = pc.Controller != null ? pc.Controller.radius + 0.5f : 0.8f;
            if (FoliageInteraction.NearestTree(p, reach, true) != null) return false; // the tree takes the button
            if (DoorNear(p)) return false;
            return true;
        }

        /// <summary>Nothing else wants the Interact button here (the same checks as ContextPrompt, the doors, trees).</summary>
        internal static bool InteractFree(PlayerController pc)
        {
            if (pc == null || pc.IsOnBoat || pc.IsClimbing || pc.InputLocked || !pc.IsOnGround) return false;
            if (pc.Health != null && pc.Health.IsDead) return false;
            if (TitleScreen.Active || HUD.IsMenuOpen || DialogueBox.IsOpen || GameOverScreen.Active || ChapterOne.CutscenePlaying) return false;
            if (Time.frameCount == DialogueBox.LastClosedFrame) return false;
            if (HelixController.Instance != null && HelixController.Instance.IsOut) return false;
            if (HidingSpot.Occupied != null || InteriorDirector.Busy) return false;
            Vector3 p = pc.transform.position;
            if (WorldQuery.FreeBoatInReach(p) != null) return false;
            if (Villager.FindTalkable(pc) != null || CastPresence.FindTalkable(pc) != null) return false;
            if (TreasureChest.FindOpenable(pc) != null || HidingSpot.FindEnterable(pc) != null) return false;
            if (pc.LadderInReach != null || InteriorLoot.FindUsable(pc) != null) return false;
            if (Moralith.FindTalkable(pc) != null) return false;
            return true;
        }

        private static bool DoorNear(Vector3 p)
        {
            var all = HouseInterior.All;
            for (int i = 0; i < all.Count; i++)
            {
                var h = all[i];
                if (h == null || !h.isActiveAndEnabled) continue;
                for (int s = 0; s < 2; s++)
                {
                    Transform door = s == 0 ? h.outsideDoor : h.insideDoor;
                    if (door == null) continue;
                    Vector3 d = door.position - p;
                    if (Mathf.Abs(d.y) > 1.3f) continue;
                    d.y = 0f;
                    if (d.magnitude < h.doorRadius + 0.4f) return true;
                }
            }
            return false;
        }

        private void UpdatePet(float dt)
        {
            // She rubs round his legs, purring, tail high, little gold stars rising.
            _petT += dt;
            _petAngle += dt * 1.7f * _side;
            Vector3 spot = _asaPos + new Vector3(Mathf.Cos(_petAngle), 0f, Mathf.Sin(_petAngle)) * 0.36f;
            _matchSpeed = 0f;
            MoveToward(spot, 1.1f, 0.03f, dt);
            _tRub = 1f;
            _eyeTarget = 0.4f;
            _purrTarget = 0.6f;
            _hasLook = true;
            _lookAt = AsaHead;
            if (Random.value < dt * 6f) EmitSparkles(_pos + Vector3.up * 0.3f + Random.insideUnitSphere * 0.08f, 1, 0.06f, 0.5f, 0.04f, Gold);
            if (!_purrSaid && _petT > 1.2f)
            {
                _purrSaid = true;
                GameAudio.PlayNote(Base.G, 0.22f);
                if (_petCount == 1 || _petCount % 5 == 0) HUD.ShowMessage("Purr purrs happily.", 1.8f);
            }
            if (_petT > 3.2f || FlatDist(_asaPos, _pos) > 1.6f)
            {
                SetMode(Mode.Sit);
                _purrTarget = 0.3f;
            }
        }

        // ============================================================ moving on the ground

        private bool MoveToward(Vector3 target, float maxV, float stopDist, float dt)
        {
            Vector3 to = Flat(target - _pos);
            float d = to.magnitude;
            float want = 0f;
            if (d > stopDist) want = Mathf.Clamp(_matchSpeed + (d - stopDist) * 2.6f, 0.7f, maxV);
            if (d < 0.6f) want = Mathf.Min(want, Mathf.Max(0.4f, d * 2.5f));
            _speed = Mathf.MoveTowards(_speed, want, (want > _speed ? 9f : 14f) * dt);
            if (d > 0.02f && (want > 0.01f || _speed > 0.05f)) TurnTo(YawOf(to), dt, _speed > 3f ? 720f : 420f);
            if (_speed > 0.001f) Step(dt);
            return d <= stopDist + 0.05f;
        }

        private void TurnTo(float yaw, float dt, float rate)
        {
            _yaw = Mathf.MoveTowardsAngle(_yaw, yaw, rate * dt);
        }

        private void Step(float dt)
        {
            float dist = _speed * dt;
            Vector3 dir = YawDir(_yaw);
            if (!CanStep(_pos, dir, dist))
            {
                bool found = false;
                for (int i = 0; i < Steer.Length; i++)
                {
                    Vector3 d2 = YawDir(_yaw + Steer[i]);
                    if (!CanStep(_pos, d2, Mathf.Max(dist, 0.06f))) continue;
                    _yaw = Mathf.MoveTowardsAngle(_yaw, _yaw + Steer[i], 600f * dt);
                    dir = d2;
                    found = true;
                    break;
                }
                if (!found)
                {
                    _speed = Mathf.MoveTowards(_speed, 0f, 20f * dt);
                    _stuck += dt;
                    return;
                }
                _stuck += dt * 0.25f;
            }
            else _stuck = Mathf.Max(0f, _stuck - dt * 0.5f);
            Vector3 p = _pos + dir * dist;
            p.y = _pos.y;
            _pos = p;
        }

        private bool CanStep(Vector3 from, Vector3 dir, float dist)
        {
            if (RayHits(from + Vector3.up * 0.14f, dir, dist + 0.12f)) return false; // a wall, a trunk
            if (!GroundAt(from + dir * (dist + 0.05f), 0.42f, 2.2f, out Vector3 g, out _)) return false; // an edge
            return !IsWater(g);
        }

        /// <summary>Keeps her feet on the ground (steps up, falls off ledges).</summary>
        private void Settle(float dt)
        {
            if (_attached) return;
            if (GroundAt(_pos, 0.42f, 3f, out Vector3 g, out _))
            {
                _noGround = 0f;
                if (g.y < _pos.y - 0.03f)
                {
                    _vy -= 9.8f * dt;
                    _pos.y = Mathf.Max(g.y, _pos.y + _vy * dt);
                    if (_pos.y <= g.y + 1e-4f) _vy = 0f;
                }
                else
                {
                    _vy = 0f;
                    _pos.y = Mathf.MoveTowards(_pos.y, g.y, Mathf.Max(1.5f, (g.y - _pos.y) * 12f) * dt);
                }
            }
            else
            {
                _noGround += dt;
                _vy = Mathf.Max(_vy - 9.8f * dt, -12f);
                _pos.y += _vy * dt;
            }
        }

        private void UpdateSlope()
        {
            _slopeTan = 0f;
            if (_attached || _mode == Mode.Leap || _mode == Mode.Hidden) { _slopePitch = Mathf.Lerp(_slopePitch, 0f, 0.2f); return; }
            Vector3 f = YawDir(_yaw) * 0.12f;
            if (GroundAt(_pos + f, 0.3f, 0.5f, out Vector3 a, out _) && GroundAt(_pos - f, 0.3f, 0.5f, out Vector3 b, out _))
                _slopeTan = Mathf.Clamp((a.y - b.y) / 0.24f, -0.8f, 0.8f);
            _slopePitch = Mathf.Lerp(_slopePitch, -Mathf.Atan(_slopeTan) * Mathf.Rad2Deg, 0.25f);
        }

        private bool GroundAt(Vector3 p, float up, float down, out Vector3 point, out Vector3 normal)
        {
            point = p;
            normal = Vector3.up;
            var origin = new Vector3(p.x, p.y + up, p.z);
            int n = Physics.RaycastNonAlloc(origin, Vector3.down, Hits, up + down, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool ok = false;
            for (int i = 0; i < n; i++)
            {
                var h = Hits[i];
                if (h.collider == null || Ignored(h.collider)) continue;
                if (h.distance < best) { best = h.distance; point = h.point; normal = h.normal; ok = true; }
            }
            return ok;
        }

        private bool RayHits(Vector3 origin, Vector3 dir, float len)
        {
            int n = Physics.RaycastNonAlloc(origin, dir, Hits, len, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                if (c != null && !Ignored(c)) return true;
            }
            return false;
        }

        private bool Ignored(Collider c)
        {
            if (_pc != null && c.transform.IsChildOf(_pc.transform)) return true;
            return c.transform.IsChildOf(transform);
        }

        private static bool IsWater(Vector3 g)
        {
            var o = OceanSystem.Instance;
            return o != null && g.y < o.HeightAt(g) - 0.1f;
        }

        /// <summary>Open dry ground right beside Asa (behind him first).</summary>
        private bool FindSpotNear(Vector3 centre, out Vector3 spot)
        {
            Vector3 right = Vector3.Cross(Vector3.up, _asaFwd);
            for (int i = 0; i < 8; i++)
            {
                float a = (i % 2 == 0 ? 1f : -1f) * (35f + (i / 2) * 40f);
                Vector3 dir = Quaternion.AngleAxis(a, Vector3.up) * -_asaFwd;
                for (int k = 0; k < 2; k++)
                {
                    Vector3 c = centre + dir * (k == 0 ? 0.8f : 0.5f);
                    if (!GroundAt(c, 0.9f, 2.5f, out Vector3 g, out _) || IsWater(g) || Mathf.Abs(g.y - centre.y) > 1.2f) continue;
                    if (RayHits(centre + Vector3.up * 0.3f, Flat(g - centre).normalized, Flat(g - centre).magnitude)) continue;
                    spot = g;
                    return true;
                }
            }
            spot = centre;
            if (!GroundAt(centre, 0.5f, 1.5f, out Vector3 under, out _) || IsWater(under)) return false;
            spot = under - _asaFwd * 0.25f + right * 0.1f;
            spot.y = under.y;
            return true;
        }

        private bool FindGroundNear(Vector3 p, out Vector3 g)
        {
            return GroundAt(p, 0.6f, 2f, out g, out _) && !IsWater(g);
        }

        // ============================================================ animation

        private void Animate(float dt)
        {
            float t = Time.time;
            float k = 1f - Mathf.Exp(-7f * dt);
            _wSit = Mathf.Lerp(_wSit, _tSit, k);
            _wLie = Mathf.Lerp(_wLie, _tLie, k);
            _wCurl = Mathf.Lerp(_wCurl, _tCurl, k);
            _wCrouch = Mathf.Lerp(_wCrouch, _tCrouch, k);
            _wStretch = Mathf.Lerp(_wStretch, _tStretch, k);
            _wGroom = Mathf.Lerp(_wGroom, _tGroom, k);
            _wRub = Mathf.Lerp(_wRub, _tRub, k);
            _wLow = Mathf.Lerp(_wLow, _tLow, k);
            _wHang = Mathf.Lerp(_wHang, _tHang, k);
            _wAir = Mathf.Lerp(_wAir, _tAir, 1f - Mathf.Exp(-14f * dt));
            _scale = Mathf.MoveTowards(_scale, 1f, dt * (_mode == Mode.Birth ? 0f : 2.5f));

            // Root.
            transform.SetPositionAndRotation(_pos, _attached ? _attachRot : Quaternion.Euler(0f, _yaw, 0f));
            model.localScale = Vector3.one * _scale;

            // Gait: a trot that blends into a bounding run.
            _animSpeed = _mode == Mode.Leap || _attached ? 0f : _speed;
            float v = _animSpeed;
            float run = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.4f, 4.5f, v));
            float stride = Mathf.Min(Mathf.Lerp(0.18f + 0.1f * v, 0.3f + 0.09f * v, run), 1.2f);
            float duty = Mathf.Lerp(0.56f, 0.38f, run);
            if (v > 0.02f) _cycle += dt * v / stride;
            _cycle = Mathf.Repeat(_cycle, 1000f);
            float still = Mathf.Max(_wSit, Mathf.Max(_wLie, _wAir));
            float amp = Mathf.Clamp01(v / 0.35f) * (1f - still);
            float reach = Mathf.Min(stride * duty * 0.5f, 0.085f);
            float lift = Mathf.Lerp(0.022f, 0.045f, run);
            float twoPi = Mathf.PI * 2f;
            float trotBob = 0.004f * Mathf.Cos(_cycle * twoPi * 2f);
            float flight = Mathf.Max(0f, Mathf.Sin((_cycle - 0.2f) * twoPi));
            float boundBob = flight * Mathf.Lerp(0.02f, 0.07f, Mathf.Clamp01((v - 5f) / 4f));
            float gaitBob = Mathf.Lerp(trotBob, boundBob, run) * amp;
            float gaitPitch = Mathf.Lerp(0f, 8f * Mathf.Sin(_cycle * twoPi), run) * amp;
            float gaitRoll = Mathf.Lerp(1.6f * Mathf.Sin(_cycle * twoPi), 0f, run) * amp;

            // Body.
            float breathe = 0.0015f * Mathf.Sin(t * (_mode == Mode.Sleep ? 1.4f : 2.6f));
            float rubRoll = 13f * _wRub * -_side;
            float y = _bodyRest.y + gaitBob + breathe - 0.03f * _wSit - 0.072f * _wLie - 0.045f * _wCrouch - 0.03f * _wStretch + 0.01f * _wAir;
            float z = _bodyRest.z - 0.01f * _wSit;
            float wiggle = _mode == Mode.Pounce && _pouncePhase == 0 ? Mathf.Sin(t * 22f) * 2.5f * _wCrouch : 0f;
            float slope = _slopePitch * (1f - _wLie);
            float pitch = slope + gaitPitch - 30f * _wSit + 5f * _wCrouch + 16f * _wStretch + _airPitch * _wAir;
            float roll = gaitRoll + rubRoll + 8f * _wCurl + wiggle;
            body.localPosition = new Vector3(_bodyRest.x, y, z);
            body.localRotation = Quaternion.Euler(pitch, wiggle * 0.6f, roll);
            _bodyPitchNow = pitch - slope;

            // Legs.
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                float side = i % 2 == 0 ? -1f : 1f;
                float px = _legPivot[i].x * 1.05f;
                var neutral = new Vector3(px, PawH, front ? 0.088f : -0.098f);
                float ph = Mathf.Repeat(_cycle + Mathf.Lerp(TrotPhase[i], BoundPhase[i], run), 1f);
                Vector3 g = neutral;
                float curl = 0f;
                if (ph < duty) g.z += Mathf.Lerp(reach, -reach, ph / duty) * amp;
                else
                {
                    float w = (ph - duty) / (1f - duty);
                    float e = w * w * (3f - 2f * w);
                    g.z += Mathf.Lerp(-reach, reach, e) * amp;
                    g.y += Mathf.Sin(w * Mathf.PI) * lift * amp;
                    curl = 40f * Mathf.Sin(w * Mathf.PI) * amp;
                }
                Vector3 tgt = g;
                tgt = Vector3.Lerp(tgt, front ? new Vector3(0.033f * side, PawH, 0.105f) : new Vector3(0.048f * side, PawH, -0.075f), _wCrouch);
                tgt = Vector3.Lerp(tgt, front ? new Vector3(0.03f * side, PawH, 0.165f) : new Vector3(0.046f * side, PawH, -0.1f), _wStretch);
                tgt = Vector3.Lerp(tgt, front ? new Vector3(0.03f * side, PawH, 0.085f) : new Vector3(0.05f * side, PawH, -0.035f), _wSit);
                tgt = Vector3.Lerp(tgt, front ? new Vector3(0.032f * side, 0.012f, 0.13f) : new Vector3(0.055f * side, 0.012f, -0.02f), _wLie);
                tgt = Vector3.Lerp(tgt, front ? new Vector3(0.03f * side, 0.07f, 0.15f) : new Vector3(0.045f * side, 0.06f, -0.165f), _wAir);
                if (i == 1 && _wGroom > 0.001f)
                {
                    // Grooming: the right fore paw comes up to the mouth and gets licked.
                    var groom = new Vector3(0.012f, 0.2f + 0.006f * Mathf.Sin(t * 14f), 0.14f);
                    tgt = Vector3.Lerp(tgt, groom, _wGroom);
                    curl = Mathf.Lerp(curl, 30f, _wGroom);
                }
                tgt.y += _slopeTan * tgt.z * (1f - _wLie);
                SolveLeg(i, transform.TransformPoint(tgt), curl);
            }

            AnimateHead(dt, t, gaitPitch);
            AnimateEars(dt, t);
            AnimateEyes(dt);
            AnimateTail(dt, t, run);
        }

        private void SolveLeg(int i, Vector3 targetWorld, float pawExtra)
        {
            Vector3 tl = body.InverseTransformPoint(targetWorld);
            Vector3 piv = _legPivot[i];
            float dy = tl.y - piv.y, dz = tl.z - piv.z;
            float l1 = _l1[i], l2 = _l2[i];
            float dist = Mathf.Clamp(Mathf.Sqrt(dy * dy + dz * dz), (l1 + l2) * 0.25f, (l1 + l2) * 0.995f);
            float thD = Mathf.Atan2(-dz, -dy);
            float a1 = Mathf.Acos(Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f));
            float a2 = Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - dist * dist) / (2f * l1 * l2), -1f, 1f));
            float th1, th2;
            if (i < 2) { th1 = thD + a1; th2 = -(Mathf.PI - a2); } // fore leg: the elbow sits behind
            else { th1 = thD - a1; th2 = Mathf.PI - a2; }          // hind leg: the knee sits in front
            float d1 = th1 * Mathf.Rad2Deg, d2 = th2 * Mathf.Rad2Deg;
            legs[i].localRotation = Quaternion.Euler(d1, 0f, 0f);
            knees[i].localRotation = Quaternion.Euler(d2, 0f, 0f);
            paws[i].localRotation = Quaternion.Euler(-(d1 + d2) - _bodyPitchNow + pawExtra, 0f, 0f);
        }

        private void AnimateHead(float dt, float t, float gaitPitch)
        {
            float yawT = 0f, pitchT = 0f;
            if (_hasLook)
            {
                Vector3 d = body.InverseTransformDirection(_lookAt - head.position);
                yawT = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -70f, 70f);
                pitchT = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -50f, 40f);
            }
            else pitchT = 30f * _wSit * 0f - _bodyPitchNow * 0.8f; // keep the head level
            pitchT -= gaitPitch * 0.7f;
            // Grooming: head down and round to the paw. Sleeping: head down on the paws, turned to the side.
            yawT = Mathf.Lerp(yawT, 12f, _wGroom);
            pitchT = Mathf.Lerp(pitchT, 28f + 4f * Mathf.Sin(t * 14f), _wGroom);
            yawT = Mathf.Lerp(yawT, 45f * _tailSide, _wCurl);
            pitchT = Mathf.Lerp(pitchT, 26f, _wCurl);
            pitchT = Mathf.Lerp(pitchT, -10f, _wHang * 0.5f);
            pitchT += _sniff * Mathf.Sin(t * 26f) * 4f + _sniff * 8f;

            // Now and then a curious head tilt.
            _headTiltT -= dt;
            if (_headTiltT <= 0f)
            {
                _headTiltT = Random.Range(2.5f, 7f);
                _headTiltTarget = Random.value < 0.4f ? Random.Range(-16f, 16f) : 0f;
            }
            float rollT = _headTiltTarget * (1f - _wCurl) + 10f * _wRub * _side;
            float k = 1f - Mathf.Exp(-9f * dt);
            _headYaw = Mathf.LerpAngle(_headYaw, yawT, k);
            _headPitch = Mathf.LerpAngle(_headPitch, pitchT, k);
            _headRoll = Mathf.LerpAngle(_headRoll, rollT, 1f - Mathf.Exp(-5f * dt));
            head.localRotation = Quaternion.Euler(_headPitch, _headYaw, _headRoll);
        }

        private void AnimateEars(float dt, float t)
        {
            _earTwitchT -= dt;
            if (_earTwitchT <= 0f)
            {
                _earTwitchT = Random.Range(1.5f, 4.5f);
                int e = Random.Range(0, 2);
                _earTurn[e] = Random.value < 0.5f ? Random.Range(-35f, 40f) : 0f;
            }
            _earFlatNow = Mathf.Lerp(_earFlatNow, _earFlat, 1f - Mathf.Exp(-8f * dt));
            for (int e = 0; e < 2; e++)
            {
                Transform ear = e == 0 ? earL : earR;
                if (ear == null) continue;
                float side = e == 0 ? -1f : 1f;
                _earTurnNow[e] = Mathf.Lerp(_earTurnNow[e], _earTurn[e] * (1f - _wCurl * 0.5f), 1f - Mathf.Exp(-14f * dt));
                float turn = _earTurnNow[e] + 25f * _earFlatNow;
                float flat = 45f * _earFlatNow + 12f * _wCurl;
                ear.localRotation = (e == 0 ? _earRestL : _earRestR) * Quaternion.Euler(-flat * 0.6f, side * turn, -side * flat * 0.8f);
            }
        }

        private void AnimateEyes(float dt)
        {
            _blinkT -= dt;
            if (_blinkT <= 0f && _blink <= 0f)
            {
                _blink = 0.16f;
                _blinkT = Random.Range(2.5f, 6f);
            }
            float target = _eyeTarget;
            if (_blink > 0f)
            {
                _blink -= dt;
                target = 0.08f;
            }
            _eyeOpen = Mathf.MoveTowards(_eyeOpen, target, dt * (target < _eyeOpen ? 14f : 6f));
            if (eyeL != null) eyeL.localScale = new Vector3(_eyeScaleL.x, _eyeScaleL.y * _eyeOpen, _eyeScaleL.z);
            if (eyeR != null) eyeR.localScale = new Vector3(_eyeScaleR.x, _eyeScaleR.y * _eyeOpen, _eyeScaleR.z);
        }

        private void AnimateTail(float dt, float t, float run)
        {
            if (tail == null || _tailP == null) return;
            int n = Mathf.Min(tail.Length, _tailP.Length);
            float k = 1f - Mathf.Exp(-8f * dt);
            float swayAmp = Mathf.Lerp(5f, 2f, run) + 9f * _wRub + 3f * _wSit;
            float swayFreq = 2.2f + 2f * _wRub - 1.2f * _wLie;
            for (int i = 0; i < n; i++)
            {
                float p = At(TailUpP, i);
                p = Mathf.Lerp(p, At(TailRunP, i), run * (1f - _wSit));
                p = Mathf.Lerp(p, At(TailLowP, i), _wLow);
                p = Mathf.Lerp(p, At(TailSitP, i), _wSit);
                p = Mathf.Lerp(p, At(TailLieP, i), _wLie);
                p = Mathf.Lerp(p, At(TailHangP, i), _wHang);
                p += 10f * _wAir * (i == 0 ? 1f : 0f);
                float yv = At(TailSitY, i) * _wSit * (1f - _wLie) + At(TailLieY, i) * _wLie * (1f - _wHang);
                yv *= _tailSide;
                float sway = swayAmp * Mathf.Sin(t * swayFreq - i * 0.75f) * (0.3f + i * 0.15f);
                // A lazy flick of the tip while sitting.
                if (i >= n - 2) sway += _wSit * 8f * Mathf.Sin(t * 3.1f + 1f) * Mathf.Max(0f, Mathf.Sin(t * 0.7f));
                _tailP[i] = Mathf.LerpAngle(_tailP[i], p, k);
                _tailY[i] = Mathf.LerpAngle(_tailY[i], yv + sway, k);
                if (tail[i] != null) tail[i].localRotation = Quaternion.Euler(_tailP[i], _tailY[i], 0f);
            }
        }

        private static float At(float[] a, int i) => a[Mathf.Clamp(i, 0, a.Length - 1)];

        // ============================================================ glow, light, sound, particles

        private void UpdateGlowAndLight(float dt)
        {
            float night = DayNightCycle.Instance != null ? DayNightCycle.Instance.NightAmount : 0f;
            bool indoors = InteriorDirector.IsIndoors;
            float dark = Mathf.Max(night, indoors ? 0.6f : 0f);
            float boost = Mathf.Lerp(0.92f, 1.32f, dark) + (_purrVol > 0.2f ? 0.06f : 0f);
            if (Mathf.Abs(boost - _glowBoost) > 0.01f && glowRenderers != null)
            {
                _glowBoost = boost;
                for (int i = 0; i < glowRenderers.Length && i < _glowBase.Length; i++)
                {
                    var r = glowRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetFloat(IntensityId, _glowBase[i] * boost);
                    r.SetPropertyBlock(_mpb);
                }
            }
            if (_light == null) return;
            float lightAmt = _visible ? Mathf.Clamp01((dark - 0.25f) / 0.45f) : 0f;
            if (_mode == Mode.Sleep) lightAmt *= 0.55f;
            bool on = lightAmt > 0.02f;
            if (_light.enabled != on) _light.enabled = on;
            if (!on) return;
            _light.intensity = lightIntensity * lightAmt * (1f + 0.05f * Mathf.Sin(Time.time * 2.3f));
            _light.transform.position = body.position + Vector3.up * 0.14f;
        }

        private void MakeLight()
        {
            var go = new GameObject("Purr Light");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            _light = go.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.range = lightRange;
            _light.color = lightColour;
            _light.intensity = 0f;
            _light.shadows = LightShadows.None;
            _light.enabled = false;
        }

        private void MakeAudio()
        {
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0.85f;
            _sfx.rolloffMode = AudioRolloffMode.Linear;
            _sfx.minDistance = 1.5f;
            _sfx.maxDistance = 18f;
            _sfx.dopplerLevel = 0f;
            _purr = gameObject.AddComponent<AudioSource>();
            _purr.playOnAwake = false;
            _purr.loop = true;
            _purr.spatialBlend = 0.8f;
            _purr.rolloffMode = AudioRolloffMode.Linear;
            _purr.minDistance = 1.2f;
            _purr.maxDistance = 9f;
            _purr.dopplerLevel = 0f;
            _purr.volume = 0f;
            _meowClip = MakeMeow();
            _purrClip = MakePurr();
            _chirpClip = MakeChirp();
            _purr.clip = _purrClip;
        }

        private static float SfxLevel
        {
            get
            {
                var a = GameAudio.Instance;
                return GameAudio.SfxVolume * (a != null ? a.masterVolume * a.sfxVolume : 0.6f);
            }
        }

        private void UpdateAudio(float dt)
        {
            if (_purr == null) return;
            _purrVol = Mathf.MoveTowards(_purrVol, _purrTarget, dt * 0.8f);
            float vol = _purrVol * SfxLevel * 0.9f;
            _purr.volume = vol;
            if (vol > 0.002f && !_purr.isPlaying) _purr.Play();
            else if (vol <= 0.002f && _purr.isPlaying) _purr.Stop();
            _purr.transform.position = transform.position; // (the sources live on the root)
        }

        private void PlayClip(AudioClip clip, float volume, float pitch)
        {
            if (_sfx == null || clip == null) return;
            _sfx.pitch = pitch;
            _sfx.PlayOneShot(clip, volume * SfxLevel);
        }

        private void Meow()
        {
            PlayClip(_meowClip, 0.7f, Random.Range(0.95f, 1.12f));
            _headTiltTarget = Random.Range(-10f, 10f);
        }

        private static AudioClip MakeMeow()
        {
            const int rate = 44100;
            const float len = 0.46f;
            int n = Mathf.CeilToInt(rate * len);
            var d = new float[n];
            double ph = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, u = t / len;
                // "mi-aow": the pitch rises, then falls away.
                float f = u < 0.4f ? Mathf.Lerp(640f, 980f, Mathf.Sin(u / 0.4f * Mathf.PI * 0.5f)) : Mathf.Lerp(980f, 560f, (u - 0.4f) / 0.6f);
                f *= 1f + 0.012f * Mathf.Sin(t * 38f);
                ph += 2.0 * System.Math.PI * f / rate;
                float open = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.2f));
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.75f)), 1.2f);
                float s = Mathf.Sin((float)ph) * 0.6f + Mathf.Sin((float)(ph * 2.0)) * (0.1f + 0.35f * open) +
                          Mathf.Sin((float)(ph * 3.0)) * 0.2f * open + Mathf.Sin((float)(ph * 4.0)) * 0.07f;
                d[i] = s * env * 0.32f;
            }
            var clip = AudioClip.Create("Purr Meow", n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        private static AudioClip MakeChirp()
        {
            const int rate = 44100;
            const float len = 0.12f;
            int n = Mathf.CeilToInt(rate * len);
            var d = new float[n];
            double ph = 0;
            var rng = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, u = t / len;
                float f = Mathf.Lerp(1500f, 2100f, u);
                ph += 2.0 * System.Math.PI * f / rate;
                float env = Mathf.Sin(Mathf.PI * u);
                float sniff = ((float)rng.NextDouble() * 2f - 1f) * 0.5f;
                d[i] = (Mathf.Sin((float)ph) * 0.25f + sniff * 0.35f) * env * env * 0.4f;
            }
            var clip = AudioClip.Create("Purr Sniff", n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        private static AudioClip MakePurr()
        {
            // A soft rumble: low-passed noise and a 50 Hz hum, pulsing 25 times a second; silent at the loop seam.
            const int rate = 44100;
            const float len = 1.2f;
            int n = Mathf.CeilToInt(rate * len);
            var d = new float[n];
            var rng = new System.Random(25);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp += (noise - lp) * 0.03f;
                float am = Mathf.Pow(0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * 25f * t), 1.5f);
                float breath = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * t / len);
                d[i] = (lp * 2.2f + Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.35f) * am * breath * 0.35f;
            }
            var clip = AudioClip.Create("Purr Purr", n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        private ParticleSystem EnsureFx()
        {
            if (_fx != null) return _fx;
            Material src = sparkleMaterial != null ? sparkleMaterial : (GameFX.Instance != null ? GameFX.Instance.glowMaterial : null);
            if (src == null) return null;
            _fxMat = new Material(src) { name = "Purr Sparkle (runtime)" };
            _fxTex = StarTexture(32);
            if (_fxMat.HasProperty("_BaseMap")) _fxMat.SetTexture("_BaseMap", _fxTex);
            _fxMat.mainTexture = _fxTex;
            if (_fxMat.HasProperty("_FresnelStrength")) _fxMat.SetFloat("_FresnelStrength", 0f);
            if (_fxMat.HasProperty("_PulseAmount")) _fxMat.SetFloat("_PulseAmount", 0f);
            if (_fxMat.HasProperty(IntensityId)) _fxMat.SetFloat(IntensityId, 1.2f);

            var go = new GameObject("Purr Sparkles");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.02f;
            main.maxParticles = 400;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.drag = 1.6f; limit.multiplyDragByParticleSize = false;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _fxMat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            _fx = ps;
            return _fx;
        }

        private void EmitSparkles(Vector3 at, int count, float spread, float rise, float size, Color c)
        {
            var ps = EnsureFx();
            if (ps == null) return;
            for (int i = 0; i < count; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * spread,
                    velocity = Random.insideUnitSphere * 0.25f + Vector3.up * rise * Random.Range(0.6f, 1.2f),
                    startSize = size * Random.Range(0.6f, 1.3f),
                    startLifetime = Random.Range(0.5f, 1.1f),
                    startColor = c * Random.Range(0.85f, 1.15f),
                    rotation = Random.Range(0f, 360f),
                };
                ps.Emit(p, 1);
            }
        }

        /// <summary>A soft four-point star (small rays, no wide halo).</summary>
        private static Texture2D StarTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Purr Star Dot", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Clamp01(1f - d * 2.4f);
                    core *= core;
                    float rays = Mathf.Max(0f, 1f - Mathf.Abs(dx) * 10f) * Mathf.Clamp01(1f - Mathf.Abs(dy)) +
                                 Mathf.Max(0f, 1f - Mathf.Abs(dy) * 10f) * Mathf.Clamp01(1f - Mathf.Abs(dx));
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - d), 3f) * 0.25f;
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(core + rays * 0.5f * (1f - d) + halo));
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        // ============================================================ prompt

        private void OnGUI()
        {
            if (!_promptOn || !_visible || head == null) return;
            DrawWorldPrompt("Pet Purr", head.position + Vector3.up * 0.25f);
        }

        /// <summary>A small rounded "[key] label" badge over a world point (call from OnGUI).</summary>
        internal static void DrawWorldPrompt(string label, Vector3 world)
        {
            if (ChapterOne.CutscenePlaying || DialogueBox.IsOpen || HUD.Hidden || HUD.IsMenuOpen || TitleScreen.Active) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0.1f) return;
            float s = Screen.height / 1080f;
            if (_promptStyle == null)
                _promptStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            _promptStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(22f * s * GameSettings.TextScale));
            string key = GameInput.InteractKey;
            _promptStyle.alignment = TextAnchor.MiddleLeft;
            Vector2 ts = _promptStyle.CalcSize(new GUIContent(label));
            Vector2 ks = _promptStyle.CalcSize(new GUIContent(key));
            float h = 40f * s, kw = Mathf.Max(34f * s, ks.x + 14f * s);
            var r = new Rect(sp.x - (ts.x + kw + 30f * s) * 0.5f, Screen.height - sp.y - h, ts.x + kw + 30f * s, h);
            PromptDraw.Round(r, new Color(0.08f, 0.1f, 0.2f, 0.82f), h * 0.5f);
            var kr = new Rect(r.x + 6f * s, r.y + 5f * s, kw, h - 10f * s);
            PromptDraw.Round(kr, new Color(1f, 0.86f, 0.45f, 1f), (h - 10f * s) * 0.5f);
            _promptStyle.alignment = TextAnchor.MiddleCenter;
            _promptStyle.normal.textColor = new Color(0.2f, 0.12f, 0.05f);
            GUI.Label(kr, key, _promptStyle);
            _promptStyle.alignment = TextAnchor.MiddleLeft;
            _promptStyle.normal.textColor = new Color(1f, 0.98f, 0.92f);
            GUI.Label(new Rect(kr.xMax + 10f * s, r.y, ts.x + 8f * s, h), label, _promptStyle);
        }

        // ============================================================ small helpers

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        private static float FlatDist(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
        private static Vector3 YawDir(float yaw) { float r = yaw * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r)); }
        private static float YawOf(Vector3 d) { d.y = 0f; return d.sqrMagnitude > 1e-8f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : 0f; }
    }
}
