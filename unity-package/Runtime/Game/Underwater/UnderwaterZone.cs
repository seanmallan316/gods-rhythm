using System.Collections;
using GodsRhythm.Core.Locomotion;
using UnityEngine;
#if GR_URP
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#endif
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GodsRhythm.Game
{
    /// <summary>
    /// The Drowned Choir: a sunken temple of song in a deep basin beneath the Moralith's waters.
    ///
    /// The dive. Once Asa has met the Moralith she carries its gift, the Breath of the Deep. While she swims
    /// inside this zone (a flat circle of <see cref="radius"/> around this transform) this component takes
    /// over her movement from <see cref="PlayerController"/> (which is disabled meanwhile, so its surface
    /// swim, air timer and fall-out-of-world check stay out of the way):
    ///  - at the surface she floats and strokes like the normal swim; hold Dive (Shift / C / Ctrl, pad B or
    ///    right trigger) to go under;
    ///  - under water she swims in 3D: the stick moves her camera-relative (pushing forward also follows the
    ///    camera's pitch), Jump (Space / pad A) rises, Dive sinks;
    ///  - her breath runs down while her head is under (the charm gives a long breath); air-bubble vents and
    ///    the surface refill it; out of breath she loses a quarter heart every 1.5 s;
    ///  - control goes back to the player controller at the zone edge, on the stairs up the Choir Spire,
    ///    when she boards the boat, or after a faint (the normal respawn).
    /// While the camera is below the surface: a runtime URP volume (blue-green grade, depth darkening,
    /// vignette), thick tinted fog and a solid-colour sky, the surface seen from below, a low-pass filter on
    /// the audio listener plus a soft underwater hum, and bubbles from Asa.
    ///
    /// The temple. Three <see cref="DrownedBell"/>s ring when a Helix song is played beside them; when all
    /// have rung the round <see cref="sanctumDoor"/> rolls aside and the treasure inside (a Heart Container and
    /// song shards) can be taken. That is saved through <see cref="WorldFlags"/> (<see cref="rewardFlagId"/>);
    /// the door state follows the bells' own flags. Also animates the fish schools, scrolls the caustics and
    /// switches the decor (<see cref="world"/>) on only while the camera is near.
    /// </summary>
    [DefaultExecutionOrder(200)] // after ThirdPersonCamera (0) and DayNightCycle (100): the camera and fog overrides win
    [DisallowMultipleComponent]
    public sealed class UnderwaterZone : MonoBehaviour, IWorldFlag
    {
        public static UnderwaterZone Instance { get; private set; }
        /// <summary>True while the zone drives Asa (at the surface of the zone or diving).</summary>
        public static bool DiverActive => Instance != null && Instance._mode != Mode.Off;
        /// <summary>True while Asa is below the surface in the zone.</summary>
        public static bool Submerged => Instance != null && Instance._mode == Mode.Under;
        /// <summary>Set by <see cref="GrantBreathCharm"/> (the Moralith's gift). Having met the Moralith counts too.</summary>
        public static bool CharmGranted { get; private set; }

        /// <summary>What the Moralith says when it gives the charm (for its dialogue).</summary>
        public static readonly string[] BreathGiftLines =
        {
            "One more thing, small singer. Beneath my waters lies the Drowned Choir, a temple that sang the tides to sleep.",
            "The silence reached even there. Its bells lie buried in the sand, and their voices are lost.",
            "Take this: the Breath of the Deep. With it you may dive where only I have gone. Hold your breath... and your song.",
        };

        [Header("Zone")]
        [Tooltip("Flat radius (m) of the dive zone around this transform.")]
        public float radius = 58f;
        [Tooltip("Deepest Asa may swim (world y).")]
        public float floorLimit = -47f;
        [Tooltip("Decor root (seabed, ruins, kelp, coral, fish, jellies): only active while the camera is this near.")]
        public GameObject world;
        public float activateRange = 190f;

        [Header("Swimming")]
        public float surfaceSpeed = 5f;
        public float swimSpeed = 5.6f;
        public float verticalSpeed = 3.8f;
        [Tooltip("How quickly the swim velocity follows the stick (m/s per second).")]
        public float acceleration = 9f;
        [Tooltip("Feet below the sea surface while floating (matches the normal swim).")]
        public float surfaceFloat = 1.05f;

        [Header("Breath")]
        [Tooltip("How long Asa can hold his breath on his own (seconds). Hidden bubbles add to this for good.")]
        public float baseBreathSeconds = 60f;
        [Tooltip("Current maximum breath (base + every hidden bubble found). Kept up to date at runtime.")]
        public float breathSeconds = 60f;
        public float surfaceRefill = 40f;
        public float ventRefill = 30f;
        public float ventRadius = 2.4f;
        public float ventHeight = 40f;
        public Transform[] airVents = new Transform[0];

        [Header("Sanctum")]
        public int bellsRequired = 3;
        [Tooltip("The round stone door (it carries its own collider).")]
        public Transform sanctumDoor;
        [Tooltip("Local offset the door rolls by when it opens.")]
        public Vector3 doorOpenOffset = new Vector3(3.6f, 0f, 0.6f);
        [Tooltip("Degrees the door turns about its local Z (rolling) as it opens.")]
        public float doorOpenRoll = -150f;
        [Tooltip("The treasure inside (spun and bobbed; hidden once taken).")]
        public Transform reward;
        public Light rewardLight;
        public int rewardShards = 15;
        public string rewardFlagId = "underwater:choir-heart";

        [Header("Life")]
        public Transform[] schools = new Transform[0];
        public Vector3[] schoolCentres = new Vector3[0];
        public float[] schoolRadius = new float[0];
        public float[] schoolSpeed = new float[0];

        [Header("Look")]
        [Tooltip("HelixGlow-based material for bubbles (a runtime copy gets a bubble texture).")]
        public Material bubbleMaterial;
        [Tooltip("HelixGlow overlays on the seabed (runtime copies get a caustic texture and scroll).")]
        public Renderer[] causticRenderers = new Renderer[0];
        [Tooltip("Shafts of sunlight (HelixGlow): dimmed at night.")]
        public Renderer[] godRays = new Renderer[0];
        [Tooltip("A big downward-facing plane: the sea surface seen from below.")]
        public Transform surfaceUnderside;
        public Color shallowColour = new Color(0.12f, 0.50f, 0.56f);
        public Color deepColour = new Color(0.02f, 0.11f, 0.21f);
        public float fogEndShallow = 62f;
        public float fogEndDeep = 34f;
        [Tooltip("Depth (m) at which the water is fully dark.")]
        public float darkenDepth = 42f;

        // ------------------------------------------------------------ state

        private enum Mode { Off, Surface, Under }
        private Mode _mode = Mode.Off;

        public bool SanctumOpen { get; private set; }
        public bool RewardTaken { get; private set; }
        public float Breath01 => breathSeconds > 0f ? Mathf.Clamp01(_breath / breathSeconds) : 1f;
        // Asa breathes underwater on his own (no charm or gear): only time limits him.
        public static bool HasCharm => true;

        public string FlagId => rewardFlagId;
        public bool FlagSet => RewardTaken;

        private PlayerController _pc;
        private PlayerVisual _pv;
        private Vector3 _vel, _push;
        private float _heading;
        private float _pitch = 14f;
        private float _visualTilt;
        private float _strokeT;
        private float _breath;
        private float _drownTimer;
        private bool _deadWait, _lowWarned, _ventHinted, _noCharmHinted, _diveHinted;
        private float _camBlend;
        private Vector3 _camFocus;
        private float _camDist = 5.2f;
        private float _shake;
        private bool _worldOn = true;
        private float _nextWorldCheck;
        private bool _metSeen, _announceCharm;
        private bool _rewardBusy;
        private Vector3 _rewardRest, _rewardScale = Vector3.one;
        private Vector3 _doorClosedPos;
        private Quaternion _doorClosedRot;
        private float _nextVentSound;

        // Fish schools
        private Transform[][] _fish;
        private Vector3[][] _fishRest;
        private Vector3[] _schoolFlee;

        // Look
        private bool _lookUnder;
        private bool _savedFog;
        private FogMode _savedFogMode;
        private float _savedFogStart, _savedFogEnd;
        private Color _savedFogColour, _savedAmbSky, _savedAmbEq, _savedAmbGround;
        private CameraClearFlags _savedClear;
        private Color _savedBackground;
        private Camera _savedCam;
        private AudioLowPassFilter _lowPass;
        private AudioSource _hum;
        private ParticleSystem _bubbles;
        private ParticleSystem[] _ventFx;
        private Material _bubbleMat, _rayMat;
        private Material[] _causticMats;
        private Texture2D _bubbleTex, _causticTex;
        private AudioClip _humClip;
        private float _rayBase = 1f;
        private GUIStyle _depthStyle;
#if GR_URP
        private Volume _volume;
        private VolumeProfile _profile;
        private ColorAdjustments _grade;
        private Vignette _vignette;
#endif

        // ------------------------------------------------------------ setup

        private void Awake()
        {
            Instance = this;
            _breath = breathSeconds;
            if (world != null) { world.SetActive(false); _worldOn = false; }
            if (surfaceUnderside != null) surfaceUnderside.gameObject.SetActive(false);
            if (sanctumDoor != null) { _doorClosedPos = sanctumDoor.localPosition; _doorClosedRot = sanctumDoor.localRotation; }
            if (reward != null) { _rewardRest = reward.localPosition; _rewardScale = reward.localScale; }
            if (rewardLight != null) { rewardLight.enabled = false; rewardLight.intensity = 0f; }

            // Bubbles and caustics: textures made here, so the builder needs no texture assets.
            _bubbleTex = MakeBubbleTexture(64);
            if (bubbleMaterial != null)
            {
                _bubbleMat = new Material(bubbleMaterial) { name = "Underwater Bubbles (runtime)" };
                SetTex(_bubbleMat, _bubbleTex);
                if (_bubbleMat.HasProperty("_PulseAmount")) _bubbleMat.SetFloat("_PulseAmount", 0f);
                if (_bubbleMat.HasProperty("_FresnelStrength")) _bubbleMat.SetFloat("_FresnelStrength", 0f);
                _bubbles = MakeBubbleSystem("Diver Bubbles", transform, 220, false);
                if (airVents != null)
                {
                    _ventFx = new ParticleSystem[airVents.Length];
                    for (int i = 0; i < airVents.Length; i++)
                        if (airVents[i] != null) _ventFx[i] = MakeBubbleSystem("Vent Bubbles", airVents[i], 260, true);
                }
            }
            if (causticRenderers != null && causticRenderers.Length > 0)
            {
                _causticTex = MakeCausticTexture(256, 7, 4242);
                _causticMats = new Material[causticRenderers.Length];
                for (int i = 0; i < causticRenderers.Length; i++)
                {
                    var r = causticRenderers[i];
                    if (r == null || r.sharedMaterial == null) continue;
                    var mat = new Material(r.sharedMaterial) { name = "Underwater Caustics (runtime)" };
                    SetTex(mat, _causticTex);
                    if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", Vector2.one * (i == 0 ? 1f : 1.37f));
                    r.sharedMaterial = mat;
                    _causticMats[i] = mat;
                }
            }
            if (godRays != null && godRays.Length > 0 && godRays[0] != null && godRays[0].sharedMaterial != null)
            {
                _rayMat = new Material(godRays[0].sharedMaterial) { name = "Underwater God Rays (runtime)" };
                if (_rayMat.HasProperty("_Intensity")) _rayBase = _rayMat.GetFloat("_Intensity");
                foreach (var r in godRays) if (r != null) r.sharedMaterial = _rayMat;
            }

            // Fish schools: remember each fish's place in its school.
            int ns = schools != null ? schools.Length : 0;
            _fish = new Transform[ns][];
            _fishRest = new Vector3[ns][];
            _schoolFlee = new Vector3[ns];
            for (int i = 0; i < ns; i++)
            {
                if (schools[i] == null) { _fish[i] = new Transform[0]; _fishRest[i] = new Vector3[0]; continue; }
                int n = schools[i].childCount;
                _fish[i] = new Transform[n];
                _fishRest[i] = new Vector3[n];
                for (int k = 0; k < n; k++) { _fish[i][k] = schools[i].GetChild(k); _fishRest[i][k] = _fish[i][k].localPosition; }
            }

            // The underwater hum (heard only while the camera is under).
            _humClip = MakeHumClip();
            _hum = gameObject.AddComponent<AudioSource>();
            _hum.clip = _humClip;
            _hum.loop = true;
            _hum.playOnAwake = false;
            _hum.spatialBlend = 0f;
            _hum.volume = 0f;

#if GR_URP
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "Underwater Grade (runtime)";
            _grade = _profile.Add<ColorAdjustments>(false);
            _grade.colorFilter.overrideState = true;
            _grade.postExposure.overrideState = true;
            _grade.saturation.overrideState = true;
            _grade.contrast.overrideState = true;
            _vignette = _profile.Add<Vignette>(false);
            _vignette.intensity.overrideState = true;
            _vignette.smoothness.overrideState = true;
            _vignette.color.overrideState = true;
            var vgo = new GameObject("Underwater Grade");
            vgo.transform.SetParent(transform, false);
            _volume = vgo.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 60f; // above the day/night grade (50)
            _volume.weight = 0f;
            _volume.sharedProfile = _profile;
#endif
        }

        private void OnEnable()
        {
            WorldFlags.Register(this);
            DrownedBell.Rang += OnBellRang;
        }

        private void OnDisable()
        {
            WorldFlags.Unregister(this);
            DrownedBell.Rang -= OnBellRang;
            if (_mode != Mode.Off) EndDive(true);
            ApplyLook(false, 0f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_bubbleMat != null) Destroy(_bubbleMat);
            if (_rayMat != null) Destroy(_rayMat);
            if (_causticMats != null) foreach (var m in _causticMats) if (m != null) Destroy(m);
            if (_bubbleTex != null) Destroy(_bubbleTex);
            if (_causticTex != null) Destroy(_causticTex);
            if (_humClip != null) Destroy(_humClip);
#if GR_URP
            if (_profile != null) Destroy(_profile);
#endif
        }

        private void Start()
        {
            // A save may already have rung the bells before this Start (their events fire on restore).
            CheckSanctum(true);
        }

        // ------------------------------------------------------------ public API

        /// <summary>The Moralith's gift (call after its first talk). Shows the gift and how to dive.</summary>
        public static void GrantBreathCharm()
        {
            bool had = CharmGranted;
            CharmGranted = true;
            if (Instance != null) { Instance._metSeen = true; Instance._announceCharm = false; }
            if (had) return;
            AnnounceCharm();
        }

        /// <summary>A shove through the water (a jelly sting). Ignored unless the zone is driving Asa.</summary>
        public void Push(Vector3 velocity)
        {
            if (_mode == Mode.Off) return;
            _push += velocity;
            _shake = Mathf.Max(_shake, 0.12f);
        }

        /// <summary>A burst of speed Asa makes himself (the Tide Rush move, AbilityMoves.cs): like
        /// <see cref="Push"/> but without the sting's camera jolt; level only while at the surface.
        /// Returns false unless the zone is driving Asa.</summary>
        public bool Surge(Vector3 velocity)
        {
            if (_mode == Mode.Off) return false;
            if (_mode == Mode.Surface) velocity.y = 0f;
            _push += velocity;
            return true;
        }

        public void RestoreFlag()
        {
            if (RewardTaken) return;
            RewardTaken = true;
            if (reward != null) reward.gameObject.SetActive(false);
            if (rewardLight != null) { rewardLight.enabled = false; rewardLight.intensity = 0f; }
            // The Heart Container isn't stored anywhere else: give it back here (as TreasureChest does).
            var pc = PlayerController.Instance;
            if (pc != null && pc.Health != null) pc.Health.AddHeartContainer();
        }

        private static void AnnounceCharm()
        {
            GameAudio.Play(GameAudio.Sfx.SongLearned, Vector3.zero);
            var pc = PlayerController.Instance;
            if (pc != null) GameFX.Ring(pc.transform.position, new Color(0.45f, 0.95f, 1f), 5f, 56, 0.3f);
            string dive = GameInput.DiveKey;
            HUD.ShowMessage($"You received the Breath of the Deep!\nIn the Moralith's waters, swim and hold {dive} to dive.", 5f);
        }

        // ------------------------------------------------------------ update

        private void Update()
        {
            float dt = Time.deltaTime;
            _pc = PlayerController.Instance;
            if (_pc != null && _pv == null) _pv = _pc.GetComponentInChildren<PlayerVisual>();

            UpdateWorldActivation();
            UpdateCharmNews();
            if (_worldOn) { AnimateSchools(dt); AnimateLook(); }
            AnimateReward(dt);

            if (_pc == null) { if (_mode != Mode.Off) _mode = Mode.Off; return; }
            if (_mode == Mode.Off) TryBegin();
            else Drive(dt);
        }

        private void UpdateWorldActivation()
        {
            if (world == null || Time.unscaledTime < _nextWorldCheck) return;
            _nextWorldCheck = Time.unscaledTime + 0.25f;
            var cam = Camera.main;
            Vector3 c = cam != null ? cam.transform.position : (_pc != null ? _pc.transform.position : transform.position);
            float d = FlatDistance(c);
            bool want = _worldOn ? d < activateRange + 25f : d < activateRange;
            if (_mode != Mode.Off) want = true;
            if (want == _worldOn) return;
            _worldOn = want;
            world.SetActive(want);
            if (want && _ventFx != null)
                foreach (var ps in _ventFx) if (ps != null && !ps.isPlaying) ps.Play();
        }

        private void UpdateCharmNews()
        {
            var mor = Moralith.Instance;
            if (mor != null && mor.Met && !_metSeen)
            {
                _metSeen = true;
                // Met in play (not just restored from a save at load): tell Asa about the gift once the talk ends.
                // (No gift to announce: Asa can already dive.)
            }
            if (_announceCharm && !DialogueBox.IsOpen && (ThirdPersonCamera.Instance == null || !ThirdPersonCamera.Instance.InCinematic))
            {
                _announceCharm = false;
                CharmGranted = true;
                AnnounceCharm();
            }
        }

        private void TryBegin()
        {
            var pc = _pc;
            if (!pc.enabled || pc.IsOnBoat || pc.IsClimbing || pc.Motor == null || pc.Health == null || pc.Health.IsDead) return;
            if (pc.Motor.State != MoveState.Swimming || TitleScreen.Active) return;
            if (FlatDistance(pc.transform.position) > radius - 2f) return;
            if (!HasCharm)
            {
                if (!_noCharmHinted)
                {
                    _noCharmHinted = true;
                    HUD.ShowMessage("The water here is impossibly deep, and far below, something glimmers.\nPerhaps the guardian of these waters knows a way down.", 4.5f);
                }
                return;
            }
            if (GroundBelow(pc.transform.position, 1.6f)) return; // on the spire's steps: let Asa walk out
            BeginDive();
        }

        private void BeginDive()
        {
            var pc = _pc;
            _mode = Mode.Surface;
            _vel = pc.Velocity; _vel.y = 0f;
            _push = Vector3.zero;
            _heading = pc.visual != null ? pc.visual.eulerAngles.y : pc.transform.eulerAngles.y;
            _visualTilt = 0f;
            _deadWait = false;
            _lowWarned = false;
            _camBlend = 0f;
            _camFocus = pc.transform.position + Vector3.up * 1f;
            pc.enabled = false; // the zone moves Asa now (the CharacterController stays on)
            if (!_diveHinted)
            {
                _diveHinted = true;
                string dive = GameInput.DiveKey;
                string up = GameInput.JumpKey;
                HUD.ShowMessage($"The Breath of the Deep stirs. Hold {dive} to dive, {up} to rise.", 4f);
            }
        }

        /// <summary>Hands Asa back to the player controller.</summary>
        private void EndDive(bool resetMotor)
        {
            var pc = _pc != null ? _pc : PlayerController.Instance;
            _mode = Mode.Off;
            _vel = _push = Vector3.zero;
            _deadWait = false;
            if (_bubbles != null) { var em = _bubbles.emission; em.rateOverTime = 0f; }
            if (pc == null) return;
            if (pc.visual != null) pc.visual.localPosition = Vector3.zero;
            pc.enabled = true;
            // Re-seat through the public boat-exit path: re-enables the controller and resets the motor
            // (it floats on as a normal swimmer, or walks up the steps). Never while on the boat.
            if (resetMotor && !pc.IsOnBoat) pc.ExitBoat(pc.transform.position, _heading);
        }

        private void Drive(float dt)
        {
            var pc = _pc;
            if (pc.Health != null) pc.Health.Tick(dt); // the disabled controller can't tick its hurt invincibility

            // Boarded the boat (BoatController does that on Interact): it owns Asa now.
            if (pc.IsOnBoat) { EndDive(false); return; }
            // Someone else switched the controller back on (a cutscene, a load): step aside.
            if (pc.enabled) { _mode = Mode.Off; return; }
            // Fainted: wait (still) for the controller's own revive-and-respawn, then hand back.
            if (pc.Health != null && pc.Health.IsDead) { _deadWait = true; _vel = Vector3.zero; return; }
            if (_deadWait) { EndDive(true); return; }
            // Moved far away by something else (respawn, teleport).
            if (FlatDistance(pc.transform.position) > radius + 12f) { EndDive(true); return; }

            bool locked = pc.InputLocked || HUD.IsMenuOpen || DialogueBox.IsOpen || TitleScreen.Active;
            var raw = locked ? default : GameInput.Current;
            bool helix = raw.HelixHeld;
            float rise = !helix && raw.JumpHeld ? 1f : 0f;
            float sink = !helix && !locked && DiveHeld() ? 1f : 0f;
            Vector2 mv = raw.Move;
            if (helix) mv *= 0.35f;
            if (!locked) _pitch = Mathf.Clamp(_pitch + raw.Look.y, -70f, 75f);

            float yaw = ThirdPersonCamera.Instance != null ? ThirdPersonCamera.Instance.Yaw : _heading;
            Vector3 wish = Quaternion.Euler(0f, yaw, 0f) * new Vector3(mv.x, 0f, mv.y);
            Vector3 pos = pc.transform.position;
            float sea = SeaAt(pos);

            _strokeT += dt;
            // Each push follows the animation: under water the breaststroke surges on the arm pull and again on
            // the kick, then glides; the surface crawl pulls steadily.
            float pulse = 0.95f;
            if (_mode == Mode.Under && _pv != null)
            {
                float p = _pv.SwimPhase;
                float pull = Mathf.Exp(-Mathf.Pow((p - 0.5f) / 0.1f, 2f));
                float kick = Mathf.Exp(-Mathf.Pow((p - 0.88f) / 0.07f, 2f));
                pulse = Mathf.Lerp(1f, 0.62f + 0.5f * Mathf.Max(pull, kick * 1.1f), _pv.SwimStroking);
            }

            if (_mode == Mode.Surface)
            {
                Vector3 target = wish * (surfaceSpeed * pulse);
                Vector3 h = new Vector3(_vel.x, 0f, _vel.z);
                float rate = wish.sqrMagnitude > 0.0025f ? surfaceSpeed / 0.2f : surfaceSpeed / 1.2f;
                h = Vector3.MoveTowards(h, target, rate * dt);
                float vy = Mathf.Clamp((sea - surfaceFloat - pos.y) * 4f, -4f, 4f);
                _vel = new Vector3(h.x, vy, h.z);

                if (sink > 0f)
                {
                    _mode = Mode.Under;
                    _vel.y = -verticalSpeed;
                    _breath = Mathf.Max(_breath, breathSeconds * 0.98f);
                    _lowWarned = false;
                    GameAudio.Play(GameAudio.Sfx.Splash, pos, 0.8f, 0.85f);
                    BurstBubbles(pos + Vector3.up * 1.2f, 18);
                }
                else
                {
                    // Reached the steps of the spire (or any shallow ground): let Asa walk out.
                    if (GroundBelow(pos, 1.0f)) { EndDive(true); return; }
                    if (FlatDistance(pos) > radius) { EndDive(true); return; }
                }
            }
            else
            {
                // Under water: camera-relative, forward follows the camera's pitch a little, Jump / Dive go up and down.
                float pitchSteer = mv.y > 0.1f ? -Mathf.Sin(_pitch * Mathf.Deg2Rad) * mv.y * 0.75f : 0f;
                Vector3 target = wish * (swimSpeed * Mathf.Lerp(0.8f, 1f, pulse));
                target.y = (rise - sink) * verticalSpeed + pitchSteer * swimSpeed;
                if (target.magnitude > swimSpeed * 1.1f) target = target.normalized * swimSpeed * 1.1f;
                float rate = target.sqrMagnitude > 0.01f ? acceleration : acceleration * 0.45f;
                _vel = Vector3.MoveTowards(_vel, target, rate * dt);
                // Idle: tread water with a slow bob.
                if (target.sqrMagnitude < 0.01f) _vel.y += Mathf.Sin(Time.time * 1.6f) * 0.25f * dt;

                // Soft wall at the zone edge, a floor limit, and never above the floating height.
                Vector3 flat = pos - transform.position; flat.y = 0f;
                float fd = flat.magnitude;
                if (fd > radius - 4f && fd > 0.01f)
                {
                    Vector3 inward = -flat / fd;
                    float k = Mathf.InverseLerp(radius - 4f, radius, fd);
                    float outSpeed = Vector3.Dot(_vel, -inward);
                    if (outSpeed > 0f) _vel += inward * outSpeed * k;
                    _vel += inward * (2f * k * dt * 10f);
                }
                if (pos.y < floorLimit && _vel.y < 0f) _vel.y = 0f;

                float top = sea - surfaceFloat;
                if (pos.y >= top - 0.05f && sink <= 0f && target.y >= 0f)
                {
                    // Surfacing: a gasp of air.
                    _mode = Mode.Surface;
                    GameAudio.Play(GameAudio.Sfx.Splash, pos, 0.6f, 1.2f);
                    if (_breath < breathSeconds * 0.5f) HUD.ShowMessage("Air!", 1.2f);
                }
                else if (pos.y > top && _vel.y > 0f) _vel.y = 0f;
            }

            // Move with collisions (the ruins and seabed are solid).
            Vector3 step = (_vel + _push) * dt;
            if (pc.Controller != null && pc.Controller.enabled) pc.Controller.Move(step);
            else pc.transform.position += step;
            _push *= Mathf.Exp(-4f * dt);
            if (_push.sqrMagnitude < 0.0004f) _push = Vector3.zero;

            UpdateBreath(dt);
            UpdateVisual(dt, locked);
            UpdateBubbles(dt);
            TryTakeReward();
        }

        /// <summary>A hidden bubble was found: the new, longer breath is filled to the top.</summary>
        public static void OnBubbleFound()
        {
            var z = Instance;
            if (z == null) return;
            z.breathSeconds = z.baseBreathSeconds + HiddenBubble.TotalBonus;
            z._breath = z.breathSeconds;
        }

        private void UpdateBreath(float dt)
        {
            breathSeconds = baseBreathSeconds + HiddenBubble.TotalBonus;
            var pc = _pc;
            Vector3 pos = pc.transform.position;
            bool headUnder = _mode == Mode.Under && pos.y + 1.45f < SeaAt(pos);
            bool talking = DialogueBox.IsOpen;

            bool inVent = false;
            if (headUnder && airVents != null)
                for (int i = 0; i < airVents.Length; i++)
                {
                    var v = airVents[i];
                    if (v == null) continue;
                    Vector3 d = pos + Vector3.up * 1f - v.position;
                    if (d.y < -1.5f || d.y > ventHeight) continue;
                    d.y = 0f;
                    if (d.sqrMagnitude < ventRadius * ventRadius) { inVent = true; break; }
                }

            if (!headUnder) _breath += surfaceRefill * dt;
            else if (inVent)
            {
                _breath += ventRefill * dt;
                if (!_ventHinted) { _ventHinted = true; HUD.ShowMessage("Bubbles of air! Asa breathes deep.", 2f); }
                if (Time.time >= _nextVentSound)
                {
                    _nextVentSound = Time.time + 0.9f;
                    GameAudio.Play(GameAudio.Sfx.FishSplash, pos + Vector3.up, 0.35f, 1.5f);
                    BurstBubbles(pos + Vector3.up * 1.3f, 4);
                }
            }
            else if (!talking) _breath -= dt;
            _breath = Mathf.Clamp(_breath, 0f, breathSeconds);
            if (_breath > breathSeconds * 0.3f) _lowWarned = false;

            if (headUnder && !inVent && _breath < breathSeconds * 0.25f && !_lowWarned)
            {
                _lowWarned = true;
                HUD.ShowMessage("Your breath is running out! Swim up, find a vent, or a hidden bubble of air.", 3f);
            }
            if (headUnder && _breath <= 0f && !talking)
            {
                _drownTimer -= dt;
                if (_drownTimer <= 0f)
                {
                    _drownTimer = 1.5f;
                    pc.TakeDamage(1, Vector3.zero);
                    BurstBubbles(pos + Vector3.up * 1.3f, 10);
                }
            }
            else _drownTimer = 0.4f;
        }

        private void UpdateVisual(float dt, bool locked)
        {
            var pc = _pc;
            Vector3 hv = new Vector3(_vel.x, 0f, _vel.z);
            float hs = hv.magnitude;
            if (hs > 0.35f)
            {
                float want = Mathf.Atan2(hv.x, hv.z) * Mathf.Rad2Deg;
                _heading = Mathf.MoveTowardsAngle(_heading, want, 300f * dt);
            }
            // PlayerVisual lies Asa flat for the strokes (and nearly upright to hover): here diving tips his
            // head down and rising tips it up, turning about his waist.
            float tilt = 0f;
            if (_mode == Mode.Under)
            {
                float total = _vel.magnitude;
                if (total > 0.6f) tilt = Mathf.Clamp(-Mathf.Atan2(_vel.y, Mathf.Max(hs, 0.01f)) * Mathf.Rad2Deg * 0.85f, -60f, 60f);
                // Straight up or down with no forward speed: the hover pose (about upright) leans into it a little.
                if (hs < 0.5f && Mathf.Abs(_vel.y) > 0.6f) tilt = _vel.y > 0f ? -10f : 25f;
            }
            _visualTilt = Mathf.Lerp(_visualTilt, tilt, 1f - Mathf.Exp(-5f * dt));
            if (pc.visual != null)
            {
                var rot = Quaternion.Euler(_visualTilt, _heading, 0f);
                pc.visual.rotation = Quaternion.Slerp(pc.visual.rotation, rot, 1f - Mathf.Exp(-12f * dt));
                Quaternion local = Quaternion.Inverse(pc.transform.rotation) * pc.visual.rotation;
                Vector3 waist = new Vector3(0f, 0.6f, 0f);
                pc.visual.localPosition = waist - local * waist;
            }
            if (_pv != null) _pv.SetMotion(Mathf.Clamp01(_vel.magnitude / Mathf.Max(0.1f, swimSpeed)), MoveState.Swimming, dt);
        }

        private bool GroundBelow(Vector3 feet, float within)
        {
            var pc = _pc;
            int mask = pc != null ? (int)pc.groundMask : ~0;
            if (!Physics.Raycast(feet + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, within + 0.3f, mask, QueryTriggerInteraction.Ignore)) return false;
            if (pc != null && hit.transform.IsChildOf(pc.transform)) return false;
            return hit.normal.y > 0.55f;
        }

        // ------------------------------------------------------------ reward and sanctum

        private void OnBellRang(DrownedBell bell, bool fromSave) => CheckSanctum(fromSave);

        private void CheckSanctum(bool fromSave)
        {
            if (SanctumOpen) return;
            int need = Mathf.Max(1, Mathf.Min(bellsRequired, DrownedBell.All.Count > 0 ? DrownedBell.All.Count : bellsRequired));
            if (DrownedBell.RungCount < need) return;
            SanctumOpen = true;
            if (fromSave || !isActiveAndEnabled) SetDoor(1f);
            else StartCoroutine(OpenSanctumRoutine());
        }

        private IEnumerator OpenSanctumRoutine()
        {
            yield return new WaitForSeconds(1.4f);
            // All three bells answer each other, and the great door rolls aside.
            foreach (var b in DrownedBell.All) if (b != null) b.Toll(0.7f);
            HUD.ShowMessage("The three bells sing as one... the sanctum door rolls open!", 4f);
            Vector3 at = sanctumDoor != null ? sanctumDoor.position : transform.position;
            GameAudio.Play(GameAudio.Sfx.WardenRoar, at, 0.5f, 0.35f);
            GameAudio.Play(GameAudio.Sfx.Restore, at, 1f, 0.7f);
            Rumble.Play(0.6f, 0.25f, 1.6f);
            const float duration = 3.6f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float u = t / duration;
                SetDoor(Mathf.SmoothStep(0f, 1f, u));
                _shake = Mathf.Max(_shake, 0.06f * (1f - u));
                ThirdPersonCamera.Instance?.Shake(0.05f * (1f - u));
                yield return null;
            }
            SetDoor(1f);
            GameFX.Ring(at, new Color(1f, 0.88f, 0.55f), 6f, 56, 0.35f);
            GameFX.ColourBurst(at + Vector3.up, GameFX.HelixPalette(), 30);
        }

        private void SetDoor(float open)
        {
            if (sanctumDoor != null)
            {
                sanctumDoor.localPosition = _doorClosedPos + doorOpenOffset * open;
                sanctumDoor.localRotation = _doorClosedRot * Quaternion.Euler(0f, 0f, doorOpenRoll * open);
            }
            if (rewardLight != null && !RewardTaken)
            {
                rewardLight.enabled = open > 0.01f;
                rewardLight.intensity = 3f * open;
            }
        }

        private void AnimateReward(float dt)
        {
            if (reward == null || RewardTaken || _rewardBusy) return;
            float t = Time.time;
            reward.localPosition = _rewardRest + Vector3.up * (Mathf.Sin(t * 1.6f) * 0.12f);
            reward.localRotation = Quaternion.Euler(0f, t * 50f, 0f);
            if (rewardLight != null && SanctumOpen) rewardLight.intensity = 3f * (0.85f + 0.15f * Mathf.Sin(t * 2.4f));
        }

        private void TryTakeReward()
        {
            if (!SanctumOpen || RewardTaken || _rewardBusy || reward == null || _pc == null) return;
            Vector3 chest = _pc.transform.position + Vector3.up * 0.9f;
            if ((reward.position - chest).sqrMagnitude > 1.9f * 1.9f) return;
            StartCoroutine(TakeRewardRoutine());
        }

        private IEnumerator TakeRewardRoutine()
        {
            _rewardBusy = true;
            RewardTaken = true; // set at once: saving mid-flight keeps it
            var pc = _pc;
            Vector3 start = reward.position;
            GameAudio.Play(GameAudio.Sfx.Restore, start, 0.8f, 1.2f);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                float u = t / 0.6f;
                Vector3 target = pc != null ? pc.transform.position + Vector3.up * 1.1f : start;
                reward.position = Vector3.Lerp(start, target, u * u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.6f);
                reward.rotation = Quaternion.Euler(0f, Time.time * 600f, 0f);
                reward.localScale = _rewardScale * Mathf.Lerp(1f, 0.3f, u);
                yield return null;
            }
            reward.gameObject.SetActive(false);
            if (rewardLight != null) { rewardLight.enabled = false; rewardLight.intensity = 0f; }

            if (pc != null && pc.Health != null) pc.Health.AddHeartContainer();
            Pickup.SetShards(Pickup.Shards + rewardShards);
            _breath = breathSeconds;
            Vector3 at = pc != null ? pc.transform.position + Vector3.up * 1.1f : start;
            GameAudio.Play(GameAudio.Sfx.SongLearned, Vector3.zero);
            GameFX.ColourBurst(at, GameFX.HelixPalette(), 40);
            GameFX.Ring(pc != null ? pc.transform.position : start, new Color(1f, 0.6f, 0.65f), 6f, 64, 0.3f);
            Rumble.Play(0.3f, 0.6f, 0.3f);

            string[] lines =
            {
                "You found the Choir's Heart!",
                "The last breath of the Drowned Choir's song, kept safe in the dark. Your heart grows by one whole heart.",
                $"Around it lay {rewardShards} song shards, still humming. (Shards: {Pickup.Shards})",
            };
            if (!DialogueBox.Open("The Choir's Heart", lines, new Color(1f, 0.6f, 0.65f), this, 1.4f, null))
                HUD.ShowMessage(lines[0] + "\n+1 heart, +" + rewardShards + " song shards", 4f);
            _rewardBusy = false;
        }

        // ------------------------------------------------------------ camera, look and sound

        // Underwater everything (music included: the filter sits on the listener) sounds muffled. The cutoff
        // glides down as Asa goes under and back up to clear when he surfaces, instead of snapping.
        private bool _muffled;
        private float _muffleTarget = 900f, _cutoff = 22000f;

        private void TickMuffle(float dt)
        {
            if (_lowPass == null) return;
            float target = _muffled ? _muffleTarget : 22000f;
            // Glide in log space (pitch-like), ~0.35 s to dip under, ~0.6 s to clear on surfacing.
            float rate = _muffled ? 9f : 5f;
            float lc = Mathf.Lerp(Mathf.Log(_cutoff), Mathf.Log(target), 1f - Mathf.Exp(-rate * dt));
            _cutoff = Mathf.Exp(lc);
            if (_muffled || _cutoff < 21000f)
            {
                if (!_lowPass.enabled) _lowPass.enabled = true;
                _lowPass.cutoffFrequency = _cutoff;
            }
            else if (_lowPass.enabled) { _lowPass.enabled = false; _cutoff = 22000f; }
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            TickMuffle(Time.unscaledDeltaTime);
            var cam = Camera.main;
            UpdateCamera(cam, Time.unscaledDeltaTime);
            bool under = false;
            float depth = 0f;
            if (cam != null && _mode != Mode.Off)
            {
                depth = SeaAt(cam.transform.position) - cam.transform.position.y;
                under = depth > 0.02f;
            }
            ApplyLook(under, Mathf.Max(0f, depth));
            if (_shake > 0f) _shake = Mathf.MoveTowards(_shake, 0f, dt * 0.8f);
        }

        private void UpdateCamera(Camera cam, float dt)
        {
            var tpc = ThirdPersonCamera.Instance;
            bool want = _mode == Mode.Under && _pc != null && cam != null && tpc != null && tpc.isActiveAndEnabled &&
                        !HUD.IsMenuOpen && !tpc.InCinematic && cam.transform == tpc.transform;
            _camBlend = Mathf.MoveTowards(_camBlend, want ? 1f : 0f, dt / 0.45f);
            if (cam == null || tpc == null || cam.transform != tpc.transform || _pc == null || _camBlend <= 0f || HUD.IsMenuOpen || tpc.InCinematic)
            {
                if (_pc != null) _camFocus = _pc.transform.position + Vector3.up * 1f;
                return;
            }

            // The orbit the gameplay camera would use, but free to go below the surface.
            Vector3 focus = _pc.transform.position + Vector3.up * 1f;
            _camFocus = Vector3.Lerp(_camFocus, focus, 1f - Mathf.Exp(-10f * dt));
            var rot = Quaternion.Euler(_pitch, tpc.Yaw, 0f);
            Vector3 dir = rot * Vector3.back;
            float want2 = tpc.distance + 0.6f;
            float hitDist = want2;
            if (Physics.SphereCast(_camFocus, tpc.collisionRadius, dir, out RaycastHit hit, want2, tpc.collisionMask, QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(_pc.transform))
                hitDist = Mathf.Max(0.8f, hit.distance - 0.1f);
            _camDist = hitDist < _camDist ? hitDist : Mathf.Lerp(_camDist, hitDist, 1f - Mathf.Exp(-4f * dt));
            Vector3 pos = _camFocus + dir * _camDist;
            float ceiling = SeaAt(pos) - 0.35f;
            if (pos.y > ceiling) pos.y = ceiling;
            if (_shake > 0f) pos += Random.insideUnitSphere * _shake;
            Vector3 look = _camFocus - pos;
            Quaternion lookRot = look.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(look) : cam.transform.rotation;

            float w = Mathf.SmoothStep(0f, 1f, _camBlend);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(cam.transform.position, pos, w), Quaternion.Slerp(cam.transform.rotation, lookRot, w));
        }

        private void ApplyLook(bool under, float depth)
        {
            var cam = Camera.main;
            if (under != _lookUnder)
            {
                _lookUnder = under;
                if (under)
                {
                    _savedFog = RenderSettings.fog;
                    _savedFogMode = RenderSettings.fogMode;
                    _savedFogStart = RenderSettings.fogStartDistance;
                    _savedFogEnd = RenderSettings.fogEndDistance;
                    _savedFogColour = RenderSettings.fogColor;
                    _savedAmbSky = RenderSettings.ambientSkyColor;
                    _savedAmbEq = RenderSettings.ambientEquatorColor;
                    _savedAmbGround = RenderSettings.ambientGroundColor;
                    _savedCam = cam;
                    if (cam != null) { _savedClear = cam.clearFlags; _savedBackground = cam.backgroundColor; }
                    EnsureLowPass();
                    if (_lowPass != null) _lowPass.enabled = true;
                    if (_hum != null && !_hum.isPlaying) _hum.Play();
                    GameAudio.Play(GameAudio.Sfx.Splash, cam != null ? cam.transform.position : transform.position, 0.5f, 0.6f);
                }
                else
                {
                    // DayNightCycle rewrites colours and distances every frame; the rest is put back here.
                    RenderSettings.fog = _savedFog;
                    RenderSettings.fogMode = _savedFogMode;
                    RenderSettings.fogStartDistance = _savedFogStart;
                    RenderSettings.fogEndDistance = _savedFogEnd;
                    RenderSettings.fogColor = _savedFogColour;
                    RenderSettings.ambientSkyColor = _savedAmbSky;
                    RenderSettings.ambientEquatorColor = _savedAmbEq;
                    RenderSettings.ambientGroundColor = _savedAmbGround;
                    if (_savedCam != null) { _savedCam.clearFlags = _savedClear; _savedCam.backgroundColor = _savedBackground; }
                    _muffled = false; // the filter opens back up smoothly (TickMuffle), then switches off
                    if (_hum != null) { _hum.volume = 0f; _hum.Stop(); }
                    if (surfaceUnderside != null) surfaceUnderside.gameObject.SetActive(false);
#if GR_URP
                    if (_volume != null) _volume.weight = 0f;
#endif
                }
            }
            if (!under) return;

            float deep = Mathf.Clamp01(depth / Mathf.Max(1f, darkenDepth));
            float night = DayNightCycle.Instance != null ? DayNightCycle.Instance.NightAmount : 0f;
            Color water = Color.Lerp(shallowColour, deepColour, Mathf.Pow(deep, 0.8f)) * Mathf.Lerp(1f, 0.45f, night);
            water.a = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 0.5f;
            RenderSettings.fogEndDistance = Mathf.Lerp(fogEndShallow, fogEndDeep, deep);
            RenderSettings.fogColor = water;
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.35f, 0.62f, 0.68f), new Color(0.08f, 0.2f, 0.3f), deep) * Mathf.Lerp(1f, 0.5f, night);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.22f, 0.45f, 0.5f), new Color(0.05f, 0.13f, 0.2f), deep) * Mathf.Lerp(1f, 0.5f, night);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.12f, 0.24f, 0.26f), new Color(0.03f, 0.07f, 0.1f), deep) * Mathf.Lerp(1f, 0.5f, night);
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = water; }

            if (surfaceUnderside != null && cam != null)
            {
                if (!surfaceUnderside.gameObject.activeSelf) surfaceUnderside.gameObject.SetActive(true);
                float sea = OceanSystem.Instance != null ? OceanSystem.Instance.seaLevel : 0f;
                surfaceUnderside.position = new Vector3(cam.transform.position.x, sea - 0.15f, cam.transform.position.z);
            }
            _muffled = true;
            _muffleTarget = Mathf.Lerp(1100f, 650f, deep);
            if (_hum != null) _hum.volume = Mathf.Lerp(0.22f, 0.4f, deep) * GameAudio.SfxVolume;

#if GR_URP
            if (_volume != null)
            {
                _volume.weight = 1f;
                _grade.colorFilter.value = Color.Lerp(new Color(0.78f, 0.97f, 1f), new Color(0.55f, 0.78f, 0.98f), deep);
                _grade.postExposure.value = Mathf.Lerp(-0.1f, -1.05f, deep);
                _grade.saturation.value = Mathf.Lerp(-6f, -22f, deep);
                _grade.contrast.value = Mathf.Lerp(6f, 14f, deep);
                _vignette.intensity.value = Mathf.Lerp(0.28f, 0.42f, deep);
                _vignette.smoothness.value = 0.55f;
                _vignette.color.value = new Color(0.01f, 0.05f, 0.08f);
            }
#endif
        }

        private void EnsureLowPass()
        {
            if (_lowPass != null) return;
            var listener = FindFirstObjectByType<AudioListener>();
            if (listener == null) return;
            _lowPass = listener.GetComponent<AudioLowPassFilter>();
            if (_lowPass == null) _lowPass = listener.gameObject.AddComponent<AudioLowPassFilter>();
            _lowPass.lowpassResonanceQ = 1.2f;
            _lowPass.enabled = false;
        }

        private void AnimateLook()
        {
            float t = Time.time;
            if (_causticMats != null)
                for (int i = 0; i < _causticMats.Length; i++)
                {
                    var m = _causticMats[i];
                    if (m == null || !m.HasProperty("_BaseMap")) continue;
                    Vector2 off = i == 0 ? new Vector2(t * 0.011f, t * 0.007f) : new Vector2(-t * 0.008f, t * 0.012f);
                    m.SetTextureOffset("_BaseMap", off);
                }
            if (_rayMat != null && _rayMat.HasProperty("_Intensity"))
            {
                float night = DayNightCycle.Instance != null ? DayNightCycle.Instance.NightAmount : 0f;
                _rayMat.SetFloat("_Intensity", _rayBase * Mathf.Lerp(1f, 0.12f, night) * (0.85f + 0.15f * Mathf.Sin(t * 0.7f)));
            }
        }

        // ------------------------------------------------------------ fish

        private void AnimateSchools(float dt)
        {
            if (schools == null) return;
            float t = Time.time;
            Vector3 asa = _pc != null ? _pc.transform.position : new Vector3(0f, 9999f, 0f);
            for (int i = 0; i < schools.Length; i++)
            {
                var s = schools[i];
                if (s == null) continue;
                Vector3 c = i < schoolCentres.Length ? schoolCentres[i] : transform.position + Vector3.down * 20f;
                float r = i < schoolRadius.Length ? Mathf.Max(2f, schoolRadius[i]) : 10f;
                float speed = i < schoolSpeed.Length ? schoolSpeed[i] : 2f;
                float a = t * speed / r + i * 1.7f;
                // A wandering loop: an ellipse that breathes in and out and rises and falls.
                float rr = r * (0.85f + 0.15f * Mathf.Sin(t * 0.13f + i));
                Vector3 p = c + new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(t * 0.21f + i * 2.1f) * 2.2f, Mathf.Sin(a) * rr * 0.75f);
                Vector3 tangent = new Vector3(-Mathf.Sin(a) * rr, Mathf.Cos(t * 0.21f + i * 2.1f) * 0.4f, Mathf.Cos(a) * rr * 0.75f);

                // Scatter from Asa.
                Vector3 away = p + _schoolFlee[i] - asa;
                float near = away.magnitude;
                Vector3 fleeWant = near < 5f && near > 0.01f ? away / near * (5f - near) * 1.4f : Vector3.zero;
                _schoolFlee[i] = Vector3.Lerp(_schoolFlee[i], fleeWant, 1f - Mathf.Exp(-(near < 5f ? 4f : 0.8f) * dt));
                s.position = p + _schoolFlee[i];
                if (tangent.sqrMagnitude > 1e-6f) s.rotation = Quaternion.Slerp(s.rotation, Quaternion.LookRotation(tangent.normalized), 1f - Mathf.Exp(-3f * dt));

                var fish = _fish != null && i < _fish.Length ? _fish[i] : null;
                if (fish == null) continue;
                for (int k = 0; k < fish.Length; k++)
                {
                    var f = fish[k];
                    if (f == null) continue;
                    float ph = k * 1.37f;
                    f.localPosition = _fishRest[i][k] + new Vector3(Mathf.Sin(t * 0.9f + ph) * 0.25f, Mathf.Sin(t * 1.3f + ph) * 0.18f, Mathf.Sin(t * 0.7f + ph * 0.5f) * 0.3f);
                    f.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 9f + ph) * 14f, 0f);
                }
            }
        }

        // ------------------------------------------------------------ bubbles

        private ParticleSystem MakeBubbleSystem(string name, Transform parent, int max, bool vent)
        {
            if (_bubbleMat == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = vent; // vents sit in the decor root, which starts inactive: they start when it switches on
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startColor = new Color(0.85f, 0.97f, 1f, 0.9f);
            main.gravityModifier = 0f;
            if (vent)
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 13f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 3.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.32f);
            }
            else
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
            }
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = vent ? 16f : 0f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = vent ? 6f : 18f;
            shape.radius = vent ? 0.45f : 0.08f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // the cone opens upwards
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(vent ? 0.2f : 0.6f, vent ? 0.6f : 1.2f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = vent ? 0.5f : 0.35f;
            noise.frequency = 0.9f;
            noise.scrollSpeed = 0.4f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.2f, 1f), new Keyframe(0.9f, 1.25f), new Keyframe(1f, 0f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _bubbleMat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        private void UpdateBubbles(float dt)
        {
            if (_bubbles == null || _pc == null) return;
            Vector3 head = _pc.transform.position + Vector3.up * 1.35f;
            _bubbles.transform.position = head;
            bool headUnder = _mode == Mode.Under && head.y < SeaAt(head) - 0.2f;
            var em = _bubbles.emission;
            em.rateOverTime = headUnder ? 2.5f + _vel.magnitude * 1.2f : 0f;
        }

        private void BurstBubbles(Vector3 at, int count)
        {
            if (_bubbles == null) return;
            for (int i = 0; i < count; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.35f,
                    velocity = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.8f, 2f), Random.Range(-0.4f, 0.4f)),
                    startSize = Random.Range(0.05f, 0.18f),
                    startLifetime = Random.Range(1.2f, 2.4f),
                    startColor = new Color(0.85f, 0.97f, 1f, 0.9f),
                };
                _bubbles.Emit(p, 1);
            }
        }

        // ------------------------------------------------------------ breath meter

        private void OnGUI()
        {
            if (_mode == Mode.Off || _bubbleTex == null || TitleScreen.Active) return;
            if (_mode == Mode.Surface && _breath >= breathSeconds - 0.01f) return;
            GUI.depth = -50;
            float s = Screen.height / 1080f;
            const int Count = 10;
            float size = 30f * s, gap = 6f * s;
            float total = Count * size + (Count - 1) * gap;
            float x0 = (Screen.width - total) * 0.5f, y0 = 70f * s;
            float b = Breath01 * Count;
            bool low = Breath01 < 0.25f;
            float blink = low ? 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 10f) : 1f;
            var prev = GUI.color;
            for (int i = 0; i < Count; i++)
            {
                float fill = Mathf.Clamp01(b - i);
                var r = new Rect(x0 + i * (size + gap), y0, size, size);
                GUI.color = new Color(0.1f, 0.2f, 0.25f, 0.45f);
                GUI.DrawTexture(r, _bubbleTex);
                if (fill <= 0f) continue;
                float sz = size * Mathf.Lerp(0.45f, 1f, fill);
                var rf = new Rect(r.center.x - sz * 0.5f, r.center.y - sz * 0.5f, sz, sz);
                GUI.color = low ? new Color(1f, 0.55f, 0.5f, blink) : new Color(0.75f, 0.97f, 1f, 0.95f);
                GUI.DrawTexture(rf, _bubbleTex);
            }
            if (_mode == Mode.Under && _pc != null)
            {
                if (_depthStyle == null) _depthStyle = CelticStyle.NewStyle(CelticFont.HeadingBold, TextAnchor.UpperCenter);
                _depthStyle.fontSize = CelticStyle.FontPx(CelticFont.HeadingBold, 20f * s * CelticStyle.SoftScale(0.6f), 10);
                float depth = Mathf.Max(0f, SeaAt(_pc.transform.position) - _pc.transform.position.y);
                GUI.color = new Color(0.8f, 0.95f, 1f, 0.85f);
                GUI.Label(new Rect(0f, y0 + size + 6f * s, Screen.width, 30f * s), $"Depth {depth:0} m", _depthStyle);
            }
            GUI.color = prev;
        }

        // ------------------------------------------------------------ helpers

        private float FlatDistance(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private static float SeaAt(Vector3 p) => OceanSystem.Instance != null ? OceanSystem.Instance.HeightAt(p) : 0f;

        /// <summary>Dive: Shift / C / Ctrl held, or pad B / right trigger.</summary>
        private static bool DiveHeld()
        {
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool k = kb != null && (kb.leftShiftKey.isPressed || kb.cKey.isPressed || kb.leftCtrlKey.isPressed);
            bool p = pad != null && !pad.leftShoulder.isPressed && (pad.buttonEast.isPressed || pad.rightTrigger.ReadValue() > 0.4f);
            return k || p;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.JoystickButton1);
#else
            return false;
#endif
        }

        private static void SetTex(Material m, Texture2D tex)
        {
            if (m == null || tex == null) return;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        }

        /// <summary>A bubble: a bright rim and a highlight, see-through in the middle.</summary>
        private static Texture2D MakeBubbleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Bubble", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 0.8f) / 0.14f);
                    float fill = d < 0.8f ? 0.18f : 0f;
                    float hx = dx + 0.32f, hy = dy - 0.32f;
                    float hl = Mathf.Clamp01(1f - Mathf.Sqrt(hx * hx + hy * hy) / 0.22f);
                    float a = Mathf.Clamp01(rim * rim + fill + hl * hl * 1.2f);
                    if (d > 1f) a = 0f;
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Tileable rippling light lines (cellular F2 - F1 edges).</summary>
        private static Texture2D MakeCausticTexture(int size, int cells, int seed)
        {
            var rng = new System.Random(seed);
            var pts = new Vector2[cells * cells];
            for (int j = 0; j < cells; j++)
                for (int i = 0; i < cells; i++)
                    pts[j * cells + i] = new Vector2(i + 0.15f + 0.7f * (float)rng.NextDouble(), j + 0.15f + 0.7f * (float)rng.NextDouble());
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Caustics", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * cells, v = (y + 0.5f) / size * cells;
                    int ci = Mathf.FloorToInt(u), cj = Mathf.FloorToInt(v);
                    float f1 = 99f, f2 = 99f;
                    for (int dj = -1; dj <= 1; dj++)
                        for (int di = -1; di <= 1; di++)
                        {
                            int ni = ci + di, nj = cj + dj;
                            int wi = ((ni % cells) + cells) % cells, wj = ((nj % cells) + cells) % cells;
                            Vector2 p = pts[wj * cells + wi] + new Vector2(ni - wi, nj - wj);
                            float d = Vector2.Distance(new Vector2(u, v), p);
                            if (d < f1) { f2 = f1; f1 = d; }
                            else if (d < f2) f2 = d;
                        }
                    float e = f2 - f1;
                    float line = 1f - Mathf.SmoothStep(0f, 0.14f, e);
                    line = line * line;
                    px[y * size + x] = new Color(line, line, line, line);
                }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>A soft, deep rumble of moving water (seamless loop).</summary>
        private static AudioClip MakeHumClip()
        {
            const int Rate = 44100;
            int n = Rate * 4, fade = Rate / 2;
            var d = new float[n + fade];
            var rng = new System.Random(77);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp1 += (white - lp1) * 0.025f;
                lp2 += (lp1 - lp2) * 0.05f;
                float t = i / (float)Rate;
                d[i] = lp2 * 5f * (0.8f + 0.2f * Mathf.Sin(t * Mathf.PI * 0.5f));
            }
            var o = new float[n];
            for (int i = 0; i < n; i++) o[i] = d[i];
            for (int k = 0; k < fade; k++)
            {
                float w = k / (float)fade;
                o[k] = d[k] * w + d[n + k] * (1f - w);
            }
            var clip = AudioClip.Create("Underwater Hum", n, 1, Rate, false);
            clip.SetData(o, 0);
            return clip;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.7f, 0.9f, 0.6f);
            const int Seg = 48;
            Vector3 prev = transform.position + new Vector3(radius, 0f, 0f);
            for (int i = 1; i <= Seg; i++)
            {
                float a = i / (float)Seg * Mathf.PI * 2f;
                Vector3 p = transform.position + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                Gizmos.DrawLine(prev, p);
                prev = p;
            }
            if (airVents == null) return;
            Gizmos.color = new Color(0.8f, 0.95f, 1f, 0.6f);
            foreach (var v in airVents) if (v != null) Gizmos.DrawWireSphere(v.position, ventRadius);
        }
    }
}
