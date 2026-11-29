using System.Collections;
using GodsRhythm.Core;
using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Locomotion;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Connects the engine-independent <see cref="PlayerMotor"/> to Unity: reads input,
    /// probes the world with physics queries, moves a CharacterController on a fixed
    /// 60 Hz step, and handles ledge climbs, ladders, ledge hangs, crouching, swimming,
    /// falls and respawning.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public sealed class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        [SerializeField] private LocomotionTuning tuning = new LocomotionTuning();
        [Tooltip("Hearts at the start.")]
        public int startingHearts = 3;
        public LayerMask groundMask = ~0;
        [Tooltip("Lock-on search radius in metres.")]
        public float lockOnRange = 14f;
        [Tooltip("Visual child that turns to face the movement direction.")]
        public Transform visual;
        [Tooltip("Squash the visual child while crouched (a stand-in until PlayerVisual has a real crouch pose).")]
        public bool squashVisualWhenCrouched = true;
        [Tooltip("Invincibility at the start of a roll (seconds). An enemy attack landing inside it is a perfect dodge.")]
        public float dodgeInvincibility = 0.25f;

        /// <summary>An enemy attack (from the given position) would have hit during the roll's invincibility.</summary>
        public event System.Action<Vector3> PerfectDodge;
        /// <summary>True during the roll's invincibility frames.</summary>
        public bool IsDodgeInvincible => _dodgeTimer > 0f;
        /// <summary>Extra yaw (degrees) added to the visual on top of the heading: the sword's spin attack drives it.</summary>
        public float VisualSpinDegrees { get; set; }

        public PlayerMotor Motor { get; private set; }
        public Health Health { get; private set; }
        public CharacterController Controller { get; private set; }
        public float HorizontalSpeed { get; private set; }
        public bool InputLocked { get; set; }
        public bool IsOnBoat { get; private set; }
        /// <summary>Riding Darach (DarachHorse moves and poses Asa; his controller is off). See EnterRide.</summary>
        public bool IsRiding { get; private set; }
        public LockOnTarget CurrentLockTarget { get; private set; }
        public Vector3 Velocity { get; private set; }

        private const float StepDt = 1f / 60f;
        private static readonly Vector3 CrouchVisualScale = new Vector3(1.12f, 0.6f, 1.12f);
        private static readonly Collider[] OverlapBuffer = new Collider[16];

        private float _accumulator;
        private Vector3 _lastSafePosition;
        private float _lastSafeYaw;
        private bool _climbing;
        private float _hurtTimer;
        private float _dodgeTimer;
        private bool _perfectDodgedThisRoll;
        private SwordController _sword;
        private PlayerVisual _visualFx;
        private AbilityMoves _abilities;  // learned moves (AbilityMoves.cs): hooked into FixedStep
        private bool _pendingJump, _pendingRoll;
        private Vector3 _prevStepPos, _currStepPos;

        // ---- Traversal: ladders and ledge hangs (the engine drives these; the motor idles in Climbing).
        private enum Hold { None, Ladder, Hang }
        private Hold _hold;
        private Coroutine _holdRoutine;
        private bool _holdBusy;           // a grab / mount transition is still animating
        private float _regrabTimer;
        private Ladder _ladder;
        private float _ladderS;           // feet height above the ladder's foot
        private float _rungFrom, _rungTo, _rungT = 1f;
        private int _rungCount;
        private Vector3 _hangNormal;      // horizontal, pointing out of the wall
        private float _hangTopY;
        private float _hangTime;
        private bool _hangInputReady;     // the stick has been centred since the grab (or it was a deliberate air grab)
        private bool _hangHasRoom;
        private float _shimmyDist;
        private bool _walkedOff;          // left the ground by walking (no jump, no roll): may grab the edge behind
        private Vector3 _walkOffDir;
        private bool _jumpedThisStep;
        private TreeClimbing _tree;       // tree climbing (TreeClimbing.cs drives it like a ladder)

        // ---- Crouch
        private bool _crouched;
        private bool _padCrouch;          // gamepad right-stick click toggles crouch
        private float _standHeight;
        private Vector3 _standCenter;

        /// <summary>True during the short automatic ledge vault, and also while on a ladder or hanging
        /// (other systems use it to mean "busy climbing": no talking, boarding or saving). Riding counts too
        /// (the staff stays slung, no saving, no Helix).</summary>
        public bool IsClimbing => _climbing || _hold != Hold.None || (_tree != null && _tree.IsActive) || IsRiding;
        /// <summary>On a ladder (climbing, or mounting it).</summary>
        public bool IsOnLadder => _hold == Hold.Ladder;
        /// <summary>Hanging from a ledge by the hands.</summary>
        public bool IsHanging => _hold == Hold.Hang;
        /// <summary>Crouched (held, toggled on the pad, inside a crawl space, or kept down by a low ceiling).</summary>
        public bool IsCrouching => _crouched;
        /// <summary>A let-go input (roll, or pulling away / jumping off a ladder) would drop Asa right now.</summary>
        public bool CanLetGo => !_holdBusy && (_hold == Hold.Ladder || (_hold == Hold.Hang && _hangTime >= 0.2f));
        /// <summary>Hanging with room to climb up onto the ledge.</summary>
        public bool CanClimbUp => _hold == Hold.Hang && !_holdBusy && _hangHasRoom;
        /// <summary>The ladder Asa is on, or null.</summary>
        public Ladder CurrentLadder => _ladder;
        /// <summary>A ladder whose foot or top Asa is standing at (so a "Climb" prompt can show), or null.</summary>
        public Ladder LadderInReach { get; private set; }

        /// <summary>Feet on the ground (walking, skidding, rolling or landing). Ground shockwaves hit only then.</summary>
        public bool IsOnGround => Motor.State == MoveState.Grounded || Motor.State == MoveState.Skid ||
                                  Motor.State == MoveState.Roll || Motor.State == MoveState.Landing;

        private void Awake()
        {
            Instance = this;
            Controller = GetComponent<CharacterController>();
            _standHeight = Controller.height;
            _standCenter = Controller.center;
            Motor = new PlayerMotor(tuning);
            Health = new Health(startingHearts);
            Motor.Teleport(transform.eulerAngles.y * Mathf.Deg2Rad);
            _lastSafePosition = transform.position;
            _lastSafeYaw = transform.eulerAngles.y;
            _visualFx = GetComponentInChildren<PlayerVisual>();
            if (visual == null && _visualFx != null) visual = _visualFx.transform;

            Motor.LedgeStarted += OnLedgeStarted;
            Motor.Landed += OnLanded;
            Motor.Jumped += () => { if (_visualFx != null) _visualFx.Stretch(); GameAudio.Play(GameAudio.Sfx.Jump, transform.position); if (!IsOnBoat) GameFX.Dust(transform.position, 5, 0.28f); };
            Motor.Jumped += () => { _jumpedThisStep = true; _walkedOff = false; };
            Motor.Rolled += () => { if (_visualFx != null) _visualFx.Roll(Motor.Tuning.RollDuration); ThirdPersonCamera.Instance?.FovKick(4f); GameAudio.Play(GameAudio.Sfx.Roll, transform.position); GameFX.Dust(transform.position, 7, 0.36f, 1.4f); };
            Motor.Rolled += () => { _dodgeTimer = dodgeInvincibility; _perfectDodgedThisRoll = false; };
            _sword = GetComponent<SwordController>();
            // Learned moves (double jump, glide, air dash...): added here so scenes built before it existed get it too.
            _abilities = GetComponent<AbilityMoves>();
            if (_abilities == null) _abilities = gameObject.AddComponent<AbilityMoves>();
            Motor.Bonked += () => { ThirdPersonCamera.Instance?.Shake(0.15f); GameAudio.Play(GameAudio.Sfx.Bonk, transform.position); };
            Motor.Drowned += () => { TakeDamage(2, Vector3.zero); Respawn(); };
            Health.Died += () => StartCoroutine(RespawnAfterDeath());
            // Tree climbing: added here too, so scenes built before it existed get it.
            _tree = GetComponent<TreeClimbing>();
            if (_tree == null) _tree = gameObject.AddComponent<TreeClimbing>();
            _prevStepPos = _currStepPos = transform.position;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Health.Tick(dt);
            if (_hurtTimer > 0f) _hurtTimer -= dt;
            if (_dodgeTimer > 0f) _dodgeTimer -= dt;
            if (_regrabTimer > 0f) _regrabTimer -= dt;
            if (IsOnBoat || IsRiding || _climbing)
            {
                HorizontalSpeed = 0f;
                _pendingJump = _pendingRoll = false;
                LadderInReach = null;
                if (visual != null) visual.localPosition = Vector3.zero;
                UpdateVisualScale(dt);
                _prevStepPos = _currStepPos = transform.position;
                return;
            }

            var raw = GameInput.Current;
            bool locked = InputLocked || HUD.IsMenuOpen;
            if (locked) raw = default;

            // Ladder or ledge hang: driven here, frame by frame, instead of by the motor.
            if (_hold != Hold.None)
            {
                HorizontalSpeed = 0f;
                Velocity = Vector3.zero;
                _pendingJump = _pendingRoll = false;
                _accumulator = 0f;
                LadderInReach = null;
                if (_hold == Hold.Ladder) UpdateLadder(raw, dt);
                else UpdateHang(raw, dt);
                _prevStepPos = _currStepPos = transform.position;
                if (visual != null)
                {
                    visual.localPosition = Vector3.zero;
                    var holdRot = Quaternion.Euler(0f, Motor.Heading * Mathf.Rad2Deg, 0f);
                    visual.rotation = Quaternion.Slerp(visual.rotation, holdRot, 1f - Mathf.Exp(-20f * dt));
                }
                UpdateVisualScale(dt);
                if (_visualFx != null) _visualFx.SetMotion(0f, Motor.State, dt);
                return;
            }

            // Tree climbing: TreeClimbing drives Asa (and poses the visual) frame by frame, like a ladder.
            if (_tree != null && _tree.IsActive)
            {
                HorizontalSpeed = 0f;
                Velocity = Vector3.zero;
                _pendingJump = _pendingRoll = false;
                _accumulator = 0f;
                LadderInReach = null;
                _tree.Tick(raw, dt);
                _prevStepPos = _currStepPos = transform.position;
                UpdateVisualScale(dt);
                return;
            }

            // Lock-on target selection.
            UpdateLockOn(raw.LockOnHeld);

            var cam = ThirdPersonCamera.Instance;
            Vector3 worldMove = cam != null ? cam.CameraRelative(raw.Move) : new Vector3(raw.Move.x, 0f, raw.Move.y);
            if (raw.HelixHeld) worldMove *= 0.35f; // you can shuffle while playing the Helix, not run
            if (_sword != null) worldMove *= _sword.MoveSpeedScale; // charging / spinning the staff slows Asa

            UpdateCrouch(raw, locked);

            // Ladders: walk into the foot (or toward it from the landing on top), or press Interact.
            if (TryStartLadder(raw, worldMove)) return;
            // Trees: press Interact at a trunk, or push into one in the air (TreeClimbing.cs).
            if (_tree != null && _hurtTimer <= 0f && _tree.WantsToStart(raw, worldMove)) { EnterHoldCommon(); _tree.Begin(); return; }

            var input = new LocomotionInput
            {
                Move = new Float2(worldMove.x, worldMove.z),
                JumpPressed = raw.JumpPressed && !raw.HelixHeld,
                JumpHeld = raw.JumpHeld && !raw.HelixHeld,
                RollPressed = raw.RollPressed && !raw.HelixHeld,
                LockedOn = CurrentLockTarget != null,
                Crouch = _crouched,
            };
            if (CurrentLockTarget != null)
            {
                Vector3 to = CurrentLockTarget.transform.position - transform.position;
                input.LockOnDirection = new Float2(to.x, to.z);
            }
            if (_hurtTimer > 0f) { input.Move = Float2.Zero; input.JumpPressed = false; input.RollPressed = false; }

            // Presses are latched until a 60 Hz step uses them, so none are lost at high frame rates.
            _pendingJump |= input.JumpPressed;
            _pendingRoll |= input.RollPressed;
            if (locked) _pendingJump = _pendingRoll = false;

            _accumulator += Mathf.Min(dt, 0.1f);
            while (_accumulator >= StepDt)
            {
                _accumulator -= StepDt;
                var stepInput = input;
                stepInput.JumpPressed = _pendingJump;
                stepInput.RollPressed = _pendingRoll;
                _pendingJump = _pendingRoll = false;
                _prevStepPos = transform.position;
                FixedStep(stepInput);
                _currStepPos = transform.position;
                if (_climbing || IsOnBoat || _hold != Hold.None) break;
            }

            // Interpolate the visual between physics steps so movement is smooth above 60 fps.
            if (visual != null)
            {
                if (!_climbing && !IsOnBoat && _hold == Hold.None)
                {
                    Vector3 smooth = Vector3.Lerp(_prevStepPos, _currStepPos, Mathf.Clamp01(_accumulator / StepDt));
                    visual.position = smooth;
                }
                else visual.localPosition = Vector3.zero;
            }

            if (visual != null)
            {
                var targetRot = Quaternion.Euler(0f, Motor.Heading * Mathf.Rad2Deg, 0f);
                visual.rotation = Quaternion.Slerp(visual.rotation, targetRot, 1f - Mathf.Exp(-20f * dt));
                // Spin attack: the whole body turns a full circle on top of the heading.
                if (VisualSpinDegrees != 0f) visual.rotation = targetRot * Quaternion.Euler(0f, VisualSpinDegrees, 0f);
            }
            UpdateVisualScale(dt);
            if (_visualFx != null) _visualFx.SetMotion(HorizontalSpeed / Motor.Tuning.RunSpeed, Motor.State, dt);

            // Fell out of the world.
            if (transform.position.y < -40f) Respawn();
        }

        private void FixedStep(LocomotionInput input)
        {
            var before = Motor.State;
            _jumpedThisStep = false;
            var probe = Probe();
            // Learned moves (AbilityMoves.cs): may spend a jump / roll press on an air move before the motor sees it.
            if (_abilities != null) _abilities.BeforeMotorStep(ref input, probe);
            var o = Motor.Step(StepDt, input, probe);
            var v = new Vector3(o.VelocityX, o.VelocityY, o.VelocityZ);
            // Learned moves: glide / dash / swim-dash velocity for this step.
            if (_abilities != null) v = _abilities.AfterMotorStep(before, v);

            if (Motor.State == MoveState.Swimming && OceanSystem.Instance != null)
            {
                // Float at chest depth on the waves.
                float sea = OceanSystem.Instance.HeightAt(transform.position);
                float wantY = sea - 1.05f;
                v.y = (wantY - transform.position.y) / StepDt * 0.25f;
            }

            // Press down hard enough to stay glued to slopes up to the slope limit (stops false auto-jumps downhill).
            var st = Motor.State;
            if ((st == MoveState.Grounded || st == MoveState.Skid || st == MoveState.Roll || st == MoveState.Landing) && v.y <= 0f)
            {
                float hs = new Vector2(v.x, v.z).magnitude;
                v.y = -Mathf.Max(2f, hs * Mathf.Tan(Controller.slopeLimit * Mathf.Deg2Rad));
            }

            if (Controller.enabled) Controller.Move(v * StepDt);
            if (st == MoveState.Grounded || st == MoveState.Skid || st == MoveState.Roll || st == MoveState.Landing)
                v.y = Mathf.Max(v.y, -2f); // don't report the glue force as real velocity
            Velocity = v;
            HorizontalSpeed = new Vector2(v.x, v.z).magnitude;

            if (probe.Grounded && Motor.State == MoveState.Grounded && !probe.InDeepWater)
            {
                _lastSafePosition = transform.position;
                _lastSafeYaw = Motor.Heading * Mathf.Rad2Deg;
            }

            // Ledge hang: grab an edge Asa walked off, or a ledge he jumped / fell at but can't vault.
            if (Motor.State == MoveState.Air)
            {
                if (!_jumpedThisStep && (before == MoveState.Grounded || before == MoveState.Landing || before == MoveState.Skid))
                {
                    _walkedOff = true;
                    Vector3 hv = new Vector3(v.x, 0f, v.z);
                    _walkOffDir = hv.sqrMagnitude > 0.04f ? hv.normalized : new Vector3(Mathf.Sin(Motor.Heading), 0f, Mathf.Cos(Motor.Heading));
                }
                if (_hurtTimer <= 0f && _regrabTimer <= 0f && !IsOnBoat) TryLedgeGrab(input);
            }
            else _walkedOff = false;
        }

        private EnvironmentProbe Probe()
        {
            var t = Motor.Tuning;
            Vector3 feet = transform.position;
            float radius = Controller.radius;
            var probe = new EnvironmentProbe { FeetHeight = feet.y };

            // Ground: the controller's own flag, plus a short cast so we stick to downward slopes.
            probe.Grounded = Controller.isGrounded;
            if (!probe.Grounded && Motor.VerticalVelocity <= 0f)
            {
                Vector3 origin = feet + Vector3.up * (radius + 0.05f);
                if (Physics.SphereCast(origin, radius * 0.9f, Vector3.down, out RaycastHit g, 0.2f, groundMask, QueryTriggerInteraction.Ignore))
                    probe.Grounded = g.normal.y > 0.6f;
            }

            Vector3 fwd = new Vector3(Mathf.Sin(Motor.Heading), 0f, Mathf.Cos(Motor.Heading));

            // Wall directly ahead, probed below step height. The CharacterController auto-steps only
            // what is lower than its stepOffset, so probing any higher (it used to be 0.35 m) left a dead
            // zone where ledges just over the step height were neither stepped nor detected: the player
            // walked into them and stuck. Anything this ray finds that is too tall to step gets a hop-up.
            Vector3 knee = feet + Vector3.up * (t.StepHeight * 0.5f);
            if (Physics.Raycast(knee, fwd, out RaycastHit wall, radius + 0.35f, groundMask, QueryTriggerInteraction.Ignore) && wall.normal.y < 0.5f)
            {
                probe.WallAhead = true;
                // Find the top of the obstacle.
                Vector3 above = feet + fwd * (radius + 0.45f) + Vector3.up * (t.JumpGrabMaxHeight + 0.35f);
                if (Physics.Raycast(above, Vector3.down, out RaycastHit top, t.JumpGrabMaxHeight + 0.35f, groundMask, QueryTriggerInteraction.Ignore) && top.normal.y > 0.7f)
                {
                    probe.LedgeTopAbove = top.point.y - feet.y;
                    Vector3 standAt = top.point + Vector3.up * (Controller.height * 0.5f + 0.05f);
                    probe.LedgeHasRoom = !Physics.CheckCapsule(
                        standAt + Vector3.up * (Controller.height * 0.5f - radius),
                        standAt - Vector3.up * (Controller.height * 0.5f - radius - 0.02f),
                        radius * 0.9f, groundMask, QueryTriggerInteraction.Ignore);
                    // Low enough for the controller to step over by itself: not a wall (no slow-down, no roll bonk).
                    if (probe.LedgeTopAbove <= t.StepHeight) probe.WallAhead = false;
                }
                else probe.LedgeTopAbove = 99f;
            }

            // Deep water: sea surface well above the feet and no ground close below.
            if (OceanSystem.Instance != null)
            {
                // Decide on depth alone, with hysteresis so the swim state doesn't flicker at the waterline.
                float depth = OceanSystem.Instance.HeightAt(feet) - feet.y;
                probe.InDeepWater = depth > 0.95f ||
                                    (Motor.State == MoveState.Swimming && depth > 0.75f && !probe.Grounded);
            }
            return probe;
        }

        private void OnLedgeStarted(LedgeAction action, float height)
        {
            StartCoroutine(ClimbRoutine(action, height, null));
        }

        private IEnumerator ClimbRoutine(LedgeAction action, float height, System.Action onDone)
        {
            _climbing = true;
            float duration = action == LedgeAction.HopUp ? 0.28f : action == LedgeAction.PullUp ? 0.55f : 0.8f;
            Vector3 fwd = new Vector3(Mathf.Sin(Motor.Heading), 0f, Mathf.Cos(Motor.Heading));
            Vector3 start = transform.position;
            Vector3 end = start + fwd * (Controller.radius + 0.55f) + Vector3.up * (height + 0.02f);
            Controller.enabled = false;
            if (_visualFx != null) _visualFx.Climb(duration);
            GameAudio.Play(GameAudio.Sfx.Climb, transform.position);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duration);
                // Rise first, then move forward onto the ledge.
                float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.65f));
                float fw = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.45f) / 0.55f));
                transform.position = new Vector3(
                    Mathf.Lerp(start.x, end.x, fw),
                    Mathf.Lerp(start.y, end.y, up),
                    Mathf.Lerp(start.z, end.z, fw));
                yield return null;
            }
            transform.position = end;
            _prevStepPos = _currStepPos = end;
            Controller.enabled = true;
            _climbing = false;
            Motor.FinishLedgeAction();
            onDone?.Invoke();
        }

        private void OnLanded(FallOutcome outcome, float height)
        {
            if (_visualFx != null) _visualFx.Squash(Mathf.Clamp01(height / 4f));
            if (height > 0.6f)
            {
                GameAudio.Play(GameAudio.Sfx.Land, transform.position);
                // A ring of dust, bigger for bigger drops.
                GameFX.Dust(transform.position, Mathf.Clamp(Mathf.RoundToInt(5f + height * 3f), 5, 16), Mathf.Lerp(0.3f, 0.5f, Mathf.InverseLerp(0.6f, 4f, height)), 1.6f);
            }
            switch (outcome)
            {
                case FallOutcome.Stun:
                    ThirdPersonCamera.Instance?.Shake(0.25f);
                    break;
                case FallOutcome.Damage:
                    TakeDamage(2, Vector3.zero);
                    break;
                case FallOutcome.HeavyDamage:
                    TakeDamage(4, Vector3.zero);
                    break;
            }
        }

        // =====================================================================
        // Crouch
        // =====================================================================

        private void UpdateCrouch(InputFrame raw, bool locked)
        {
            var st = Motor.State;
            bool onFeet = st == MoveState.Grounded || st == MoveState.Skid || st == MoveState.Landing ||
                          st == MoveState.Roll || st == MoveState.Stunned;
            if (!locked && ReadCrouchTogglePressed()) _padCrouch = !_padCrouch;
            if (raw.JumpPressed || raw.RollPressed || !onFeet) _padCrouch = false;

            bool held = (!locked && ReadCrouchHeld()) || _padCrouch;
            bool forced = CrawlSpace.AnyContains(transform.position);
            bool want = (held || forced) && onFeet;
            if (want && !_crouched) SetCrouched(true);
            else if (!want && _crouched && CanStand()) SetCrouched(false); // a low ceiling keeps Asa down
        }

        private void SetCrouched(bool crouched)
        {
            _crouched = crouched;
            float h = crouched ? Mathf.Max(Motor.Tuning.CrouchHeight, Controller.radius * 2f + 0.02f) : _standHeight;
            float bottom = _standCenter.y - _standHeight * 0.5f;
            Controller.height = h;
            Controller.center = new Vector3(_standCenter.x, bottom + h * 0.5f, _standCenter.z);
        }

        /// <summary>True if the space between crouched and standing head height is free.</summary>
        private bool CanStand()
        {
            float r = Controller.radius * 0.7f;
            float bottom = _standCenter.y - _standHeight * 0.5f;
            Vector3 feet = transform.position;
            Vector3 a = feet + Vector3.up * (bottom + Mathf.Max(Motor.Tuning.CrouchHeight, r * 2f));
            Vector3 b = feet + Vector3.up * (bottom + _standHeight - r);
            if (b.y < a.y) b = a;
            int n = Physics.OverlapCapsuleNonAlloc(a, b, r, OverlapBuffer, groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = OverlapBuffer[i];
                if (c == null || c == Controller || c.transform.IsChildOf(transform)) continue;
                return false;
            }
            return true;
        }

        private void UpdateVisualScale(float dt)
        {
            if (visual == null || !squashVisualWhenCrouched) return;
            Vector3 target = _crouched ? CrouchVisualScale : Vector3.one;
            visual.localScale = Vector3.Lerp(visual.localScale, target, 1f - Mathf.Exp(-18f * dt));
        }

        // Crouch keys are read here until GameInput has its own CrouchHeld / CrouchTogglePressed fields.
        private static bool ReadCrouchHeld()
        {
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && (kb.cKey.isPressed || kb.leftCtrlKey.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl);
#else
            return false;
#endif
        }

        private static bool ReadCrouchTogglePressed()
        {
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var pad = UnityEngine.InputSystem.Gamepad.current;
            return pad != null && pad.rightStickButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.JoystickButton9);
#else
            return false;
#endif
        }

        // =====================================================================
        // Holds (shared by ladders and ledge hangs)
        // =====================================================================

        private void EnterHoldCommon()
        {
            if (_crouched) SetCrouched(false);
            _padCrouch = false;
            SetLockTarget(null);
            StopHoldRoutine();
            Controller.enabled = false;
            _walkedOff = false;
            _pendingJump = _pendingRoll = false;
            Velocity = Vector3.zero;
            HorizontalSpeed = 0f;
            if (_visualFx != null) _visualFx.Climb(0.2f);
        }

        private void StopHoldRoutine()
        {
            if (_holdRoutine != null) StopCoroutine(_holdRoutine);
            _holdRoutine = null;
            _holdBusy = false;
        }

        private IEnumerator HoldMoveTo(Vector3 target, float duration)
        {
            _holdBusy = true;
            Vector3 start = transform.position;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                transform.position = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration)));
                yield return null;
            }
            transform.position = target;
            _holdBusy = false;
            _holdRoutine = null;
        }

        /// <summary>Lets go of a ladder or ledge into the air with the given velocity.</summary>
        private void DropHold(Vector3 horizontal, float up)
        {
            StopHoldRoutine();
            _hold = Hold.None;
            _ladder = null;
            Controller.enabled = true;
            Motor.ReleaseHold(new Float2(horizontal.x, horizontal.z), up);
            _regrabTimer = Motor.Tuning.HangRegrabDelay;
            _prevStepPos = _currStepPos = transform.position;
        }

        /// <summary>Drops any hold without moving (respawn, boarding the boat).</summary>
        private void CancelHold()
        {
            StopHoldRoutine();
            _hold = Hold.None;
            _ladder = null;
            _walkedOff = false;
            _padCrouch = false;
            if (_crouched) SetCrouched(false);
            if (visual != null) visual.localScale = Vector3.one;
        }

        private static float HeadingOf(Vector3 dir) => Mathf.Atan2(dir.x, dir.z);

        // =====================================================================
        // Ladders
        // =====================================================================

        private bool TryStartLadder(InputFrame raw, Vector3 worldMove)
        {
            LadderInReach = null;
            var st = Motor.State;
            if (!(st == MoveState.Grounded || st == MoveState.Landing || st == MoveState.Skid)) return false;
            if (raw.HelixHeld || _hurtTimer > 0f) return false;
            var lad = Ladder.FindInReach(transform.position, Motor.Tuning.LadderStandOff, out bool top);
            if (lad == null) return false;
            LadderInReach = lad;
            if (_regrabTimer > 0f) return false;
            // At the foot, walk into the ladder; on the landing, walk toward the gap it comes up through.
            Vector3 toward = top ? -lad.Forward : lad.Forward;
            Vector3 facing = new Vector3(Mathf.Sin(Motor.Heading), 0f, Mathf.Cos(Motor.Heading));
            bool pushing = worldMove.magnitude > 0.3f && Vector3.Dot(worldMove.normalized, toward) > 0.6f &&
                           Vector3.Dot(facing, toward) > 0.3f;
            if (!pushing && !raw.InteractPressed) return false;
            StartLadder(lad, top);
            return true;
        }

        private static float LadderTopS(Ladder l) => Mathf.Max(0f, l.height - 1.1f);

        private void StartLadder(Ladder lad, bool fromTop)
        {
            var t = Motor.Tuning;
            EnterHoldCommon();
            _hold = Hold.Ladder;
            _ladder = lad;
            Motor.BeginHold(lad.Heading);
            float sMax = LadderTopS(lad);
            float sp = Mathf.Max(0.05f, t.LadderRungSpacing);
            float s = fromTop ? sMax : Mathf.Clamp(transform.position.y - lad.Base.y, 0f, sMax);
            if (!fromTop) s = Mathf.Min(sMax, Mathf.Round(s / sp) * sp);
            _ladderS = _rungFrom = _rungTo = s;
            _rungT = 1f;
            _rungCount = 0;
            _holdRoutine = StartCoroutine(HoldMoveTo(lad.ClimbPosition(s, t.LadderStandOff), fromTop ? 0.4f : 0.15f));
            GameAudio.Play(GameAudio.Sfx.Climb, transform.position, 0.6f);
        }

        private void UpdateLadder(InputFrame raw, float dt)
        {
            var t = Motor.Tuning;
            var lad = _ladder;
            if (lad == null || !lad.isActiveAndEnabled) { DropHold(Vector3.zero, 0f); return; }
            // Safety: if something moved Asa away from the ladder (a respawn, a cutscene, a save load), let go,
            // so the hold can never stick and lock out talking and interacting.
            {
                Vector3 off = transform.position - lad.Base; off.y = 0f;
                if (off.magnitude > 2.5f || transform.position.y < lad.Base.y - 1.5f || transform.position.y > lad.Base.y + lad.height + 2.5f)
                { DropHold(Vector3.zero, 0f); return; }
            }
            if (_holdBusy) return;

            // Jump pushes off backwards; roll just lets go.
            if (raw.JumpPressed)
            {
                GameAudio.Play(GameAudio.Sfx.Jump, transform.position);
                DropHold(-lad.Forward * 2.2f, 3f);
                return;
            }
            if (raw.RollPressed) { DropHold(-lad.Forward * 0.6f, 0f); return; }

            // One rung at a time: each step eases over LadderRungTime, giving the climb its rhythm.
            if (_rungT < 1f)
            {
                _rungT = Mathf.Min(1f, _rungT + dt / Mathf.Max(0.05f, t.LadderRungTime));
                _ladderS = Mathf.Lerp(_rungFrom, _rungTo, Mathf.SmoothStep(0f, 1f, _rungT));
                transform.position = lad.ClimbPosition(_ladderS, t.LadderStandOff);
                if (_rungT >= 1f)
                {
                    _rungCount++;
                    // A wooden knock on each rung (Sfx.Climb also plays a voice grunt, so it is kept for mounts).
                    GameAudio.Play(GameAudio.Sfx.LadderCreak, transform.position, 1f, (_rungCount & 1) == 0 ? 1.05f : 0.95f);
                    if ((_rungCount & 1) == 0 && _visualFx != null) _visualFx.Climb(t.LadderRungTime);
                }
                return;
            }

            float sMax = LadderTopS(lad);
            float sp = Mathf.Max(0.05f, t.LadderRungSpacing);
            float v = raw.Move.y; // the stick itself, not camera-relative: up is up on a ladder
            if (v > 0.35f)
            {
                if (_ladderS >= sMax - 0.01f) { ClimbOffLadderTop(); return; }
                StartRung(Mathf.Min(sMax, _ladderS + sp));
            }
            else if (v < -0.35f)
            {
                if (_ladderS <= 0.01f || FeetNearGround()) { StepOffLadderBottom(); return; }
                StartRung(Mathf.Max(0f, _ladderS - sp));
            }
        }

        private void StartRung(float to)
        {
            _rungFrom = _ladderS;
            _rungTo = to;
            _rungT = 0f;
        }

        private bool FeetNearGround()
        {
            Vector3 feet = transform.position;
            return Physics.Raycast(feet + Vector3.up * 0.2f, Vector3.down, 0.3f, groundMask, QueryTriggerInteraction.Ignore);
        }

        private void ClimbOffLadderTop()
        {
            var lad = _ladder;
            float h = lad.height - _ladderS;
            StopHoldRoutine();
            _hold = Hold.None;
            _ladder = null;
            Motor.SetHeading(lad.Heading);
            // The same rise-then-step-forward as a ledge pull-up; the reward (if any) pops at the end.
            StartCoroutine(ClimbRoutine(LedgeAction.PullUp, h, lad.NotifyTopReached));
            _regrabTimer = 0.5f;
        }

        private void StepOffLadderBottom()
        {
            var lad = _ladder;
            StopHoldRoutine();
            _hold = Hold.None;
            _ladder = null;
            transform.position = transform.position - lad.Forward * 0.1f + Vector3.up * 0.03f;
            Controller.enabled = true;
            Motor.Teleport(lad.Heading);
            _regrabTimer = 0.5f;
            _prevStepPos = _currStepPos = transform.position;
        }

        // =====================================================================
        // Ledge hang
        // =====================================================================

        private void TryLedgeGrab(LocomotionInput input)
        {
            var t = Motor.Tuning;
            Vector3 feet = transform.position;

            // 1) Walked (or crouch-walked) off an edge with a big drop below: turn and grab the edge.
            //    Checked just after the coyote window so a late jump still wins. Running auto-jumps and rolls
            //    never get here (they are not walk-offs).
            if (_walkedOff && Motor.StateTime >= t.CoyoteTime)
            {
                _walkedOff = false; // one try per walk-off
                var lad = Ladder.FindInReach(feet + Vector3.up * 0.15f, t.LadderStandOff, out bool atTop);
                if (lad != null && atTop) { StartLadder(lad, true); return; }
                bool deepDrop = !Physics.Raycast(feet + Vector3.up * 0.1f, Vector3.down, t.HangMinDrop + 0.1f, groundMask, QueryTriggerInteraction.Ignore);
                if (deepDrop &&
                    ProbeLedge(feet + _walkOffDir * 0.1f, -_walkOffDir, feet.y - 0.3f, feet.y - 0.7f, feet.y + 0.45f,
                        out Vector3 wp, out Vector3 n, out float topY))
                {
                    StartHang(wp, n, topY, fromAir: false);
                    return;
                }
            }

            // 2) In the air, pushing toward a wall whose top is just out of reach of a vault: catch it.
            if (Motor.VerticalVelocity < 1.5f && Motor.StateTime > 0.05f)
            {
                Vector3 m = new Vector3(input.Move.X, 0f, input.Move.Y);
                if (m.sqrMagnitude < 0.09f) return;
                Vector3 dir = m.normalized;
                float minTop = feet.y + t.HangGrabMinAbove, maxTop = feet.y + t.HangGrabMaxAbove;
                if (!ProbeLedge(feet, dir, minTop - 0.15f, minTop, maxTop, out Vector3 wp2, out Vector3 n2, out float top2)) return;
                // Not when the hanging feet would be almost on the ground: low blocks are for the grounded
                // vault (the ledge course's "jump + grab 1.5 m" keeps working as before).
                float hangFeet = top2 - t.HangDepth;
                if (Physics.Raycast(feet + Vector3.up * 0.1f, Vector3.down, out RaycastHit below, 30f, groundMask, QueryTriggerInteraction.Ignore) &&
                    below.point.y > hangFeet - 0.5f) return;
                StartHang(wp2, n2, top2, fromAir: true);
            }
        }

        /// <summary>
        /// Looks for a grabbable edge: a steep face hit by a horizontal ray at <paramref name="rayY"/> from
        /// <paramref name="from"/> along <paramref name="toWall"/>, a flat top between minTop and maxTop just
        /// behind the face, and a top deep enough to stand on (so fence rails and thin walls don't count).
        /// </summary>
        private bool ProbeLedge(Vector3 from, Vector3 toWall, float rayY, float minTop, float maxTop,
                                out Vector3 wallPoint, out Vector3 normal, out float topY)
        {
            wallPoint = Vector3.zero; normal = Vector3.zero; topY = 0f;
            toWall.y = 0f;
            if (toWall.sqrMagnitude < 1e-4f) return false;
            toWall.Normalize();
            var ig = QueryTriggerInteraction.Ignore;
            Vector3 o = new Vector3(from.x, rayY, from.z);
            if (!Physics.Raycast(o, toWall, out RaycastHit side, Controller.radius + 0.9f, groundMask, ig)) return false;
            if (Mathf.Abs(side.normal.y) > 0.55f || side.collider.attachedRigidbody != null) return false;
            Vector3 n = side.normal; n.y = 0f;
            if (n.sqrMagnitude < 1e-4f) return false;
            n.Normalize();
            if (Vector3.Dot(n, -toWall) < 0.5f) return false;

            float startY = maxTop + 0.15f;
            float len = startY - (minTop - 0.05f);
            Vector3 topO = side.point - n * 0.15f; topO.y = startY;
            if (!Physics.Raycast(topO, Vector3.down, out RaycastHit top, len, groundMask, ig) || top.normal.y < 0.7f) return false;
            Vector3 deepO = side.point - n * 0.5f; deepO.y = startY;
            if (!Physics.Raycast(deepO, Vector3.down, out RaycastHit deep, len + 0.3f, groundMask, ig) ||
                Mathf.Abs(deep.point.y - top.point.y) > 0.3f) return false;

            wallPoint = side.point;
            normal = n;
            topY = top.point.y;
            return true;
        }

        /// <summary>Where Asa's feet go when hanging from an edge at <paramref name="topY"/>.</summary>
        private Vector3 HangPosition(Vector3 wallPoint, Vector3 n, float topY)
        {
            float r = Controller.radius;
            Vector3 p = wallPoint + n * (r + 0.06f);
            p.y = topY - Motor.Tuning.HangDepth;
            // A face that leans out further down (a sloping cliff) pushes the hanging body off it.
            Vector3 o = p + Vector3.up * 0.35f + n * 0.6f;
            if (Physics.Raycast(o, -n, out RaycastHit low, 0.6f + r + 0.06f, groundMask, QueryTriggerInteraction.Ignore))
            {
                float faceRel = 0.6f - low.distance; // where the lower face is along n, relative to p
                float need = r + 0.04f + faceRel;
                if (need > 0f) p += n * Mathf.Min(need, 0.5f);
            }
            return p;
        }

        /// <summary>Room to stand where the climb-up from a hang (or ladder top) will put Asa.</summary>
        private bool LedgeHasRoomAt(float topY, Vector3 n, Vector3 hangPos)
        {
            float r = Controller.radius;
            Vector3 standAt = hangPos - n * (r + 0.55f);
            standAt.y = topY + 0.02f;
            return !Physics.CheckCapsule(standAt + Vector3.up * (r + 0.05f), standAt + Vector3.up * (_standHeight - r),
                r * 0.9f, groundMask, QueryTriggerInteraction.Ignore);
        }

        private void StartHang(Vector3 wallPoint, Vector3 n, float topY, bool fromAir)
        {
            EnterHoldCommon();
            _hold = Hold.Hang;
            _hangNormal = n;
            _hangTopY = topY;
            _hangTime = 0f;
            _hangInputReady = fromAir; // a walk-off grab waits for the stick to centre, so walking on doesn't drop
            _shimmyDist = 0f;
            Motor.BeginHold(HeadingOf(-n));
            Vector3 target = HangPosition(wallPoint, n, topY);
            _hangHasRoom = LedgeHasRoomAt(topY, n, target);
            _holdRoutine = StartCoroutine(HoldMoveTo(target, fromAir ? 0.08f : 0.16f));
            GameAudio.Play(GameAudio.Sfx.Climb, new Vector3(wallPoint.x, topY, wallPoint.z), 0.6f);
            GameFX.Dust(new Vector3(wallPoint.x, topY, wallPoint.z) + n * 0.1f, 3, 0.18f);
        }

        private void UpdateHang(InputFrame raw, float dt)
        {
            if (_holdBusy) return;
            _hangTime += dt;
            var t = Motor.Tuning;
            if (!_hangInputReady && raw.Move.sqrMagnitude < 0.09f) _hangInputReady = true;
            if (_hangTime < 0.2f) return;

            // Deliberate presses work straight away: roll lets go, jump climbs up.
            if (raw.RollPressed) { DropHold(_hangNormal * 0.8f, 0f); return; }
            if (raw.JumpPressed) { TryClimbUpFromHang(); return; }
            if (!_hangInputReady) return;

            var cam = ThirdPersonCamera.Instance;
            Vector3 move = cam != null ? cam.CameraRelative(raw.Move) : new Vector3(raw.Move.x, 0f, raw.Move.y);
            move.y = 0f;
            Vector3 toWall = -_hangNormal;
            Vector3 right = Vector3.Cross(Vector3.up, toWall);
            float push = Vector3.Dot(move, toWall);
            float side = Vector3.Dot(move, right);
            if (push > 0.6f) { TryClimbUpFromHang(); return; }
            if (push < -0.6f) { DropHold(_hangNormal * 0.8f, 0f); return; }
            if (Mathf.Abs(side) > 0.3f) Shimmy(Mathf.Sign(side) * Mathf.Min(1f, Mathf.Abs(side)) * t.ShimmySpeed * dt);
        }

        private void TryClimbUpFromHang()
        {
            Vector3 pos = transform.position;
            _hangHasRoom = LedgeHasRoomAt(_hangTopY, _hangNormal, pos);
            if (!_hangHasRoom) return;
            float h = _hangTopY - pos.y;
            StopHoldRoutine();
            _hold = Hold.None;
            Motor.SetHeading(HeadingOf(-_hangNormal));
            StartCoroutine(ClimbRoutine(LedgeAction.JumpGrab, h, null));
        }

        private void Shimmy(float delta)
        {
            Vector3 right = Vector3.Cross(Vector3.up, -_hangNormal);
            Vector3 next = transform.position + right * delta;
            // The edge has to carry on at about the same height, and the way sideways has to be clear.
            if (!ProbeLedge(next, -_hangNormal, _hangTopY - 0.2f, _hangTopY - 0.3f, _hangTopY + 0.3f,
                    out Vector3 wp, out Vector3 n, out float topY)) return;
            Vector3 target = HangPosition(wp, n, topY);
            if (Physics.CheckCapsule(target + Vector3.up * 0.45f, target + Vector3.up * 0.85f, Controller.radius * 0.85f,
                    groundMask, QueryTriggerInteraction.Ignore)) return;
            _shimmyDist += (target - transform.position).magnitude;
            transform.position = target;
            _hangNormal = n;
            _hangTopY = topY;
            Motor.SetHeading(HeadingOf(-n));
            _hangHasRoom = LedgeHasRoomAt(topY, n, target);
            if (_shimmyDist > 0.6f)
            {
                _shimmyDist = 0f;
                GameAudio.Play(GameAudio.Sfx.Footstep, new Vector3(target.x, topY, target.z), 0.3f, 1.2f);
            }
        }

        // =====================================================================
        // Lock-on, damage, respawn, boat
        // =====================================================================

        private void UpdateLockOn(bool held)
        {
            if (!held)
            {
                if (CurrentLockTarget != null) SetLockTarget(null);
                return;
            }
            if (CurrentLockTarget != null)
            {
                if (!CurrentLockTarget.isActiveAndEnabled ||
                    Vector3.Distance(CurrentLockTarget.transform.position, transform.position) > lockOnRange * 1.3f)
                    SetLockTarget(null);
                return;
            }
            var cam = ThirdPersonCamera.Instance;
            Vector3 camFwd = cam != null ? cam.transform.forward : transform.forward;
            SetLockTarget(LockOnTarget.FindBest(transform.position, camFwd, lockOnRange));
        }

        private void SetLockTarget(LockOnTarget t)
        {
            CurrentLockTarget = t;
            if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.lockTarget = t != null ? t.transform : null;
        }

        /// <summary>Damage in quarter hearts with knockback away from <paramref name="from"/> (zero = none).</summary>
        /// <summary>Dev/testing only: Asa takes no damage (set by editor tooling, never saved).</summary>
        public static bool DebugInvincible;

        /// <summary>Dodge invincibility for a learned move (the Tempo Dash): like a roll's, an enemy attack landing
        /// inside it is a perfect dodge.</summary>
        public void GrantDodgeInvincibility(float seconds)
        {
            if (seconds <= _dodgeTimer) return;
            _dodgeTimer = seconds;
            _perfectDodgedThisRoll = false;
        }

        public bool TakeDamage(int quarters, Vector3 from)
        {
            if (DebugInvincible) return false;
            // Rolling through an enemy attack: invincible, and the first one per roll is a perfect dodge.
            // (Falls and drowning pass Vector3.zero and are never dodged.)
            if (_dodgeTimer > 0f && from != Vector3.zero && !IsOnBoat)
            {
                if (!_perfectDodgedThisRoll)
                {
                    _perfectDodgedThisRoll = true;
                    PerfectDodge?.Invoke(from);
                }
                return false;
            }
            if (!Health.Damage(quarters, 1.5f)) return false;
            GameAudio.Play(GameAudio.Sfx.Hurt, transform.position);
            Rumble.Hurt();
            ThirdPersonCamera.Instance?.Shake(0.2f);
            if (_visualFx != null) _visualFx.Flash(1.5f);
            if (from != Vector3.zero && !IsOnBoat)
            {
                // A hit knocks Asa off a ladder or ledge.
                if (_hold != Hold.None) DropHold(Vector3.zero, 0f);
                Vector3 away = transform.position - from;
                away.y = 0f;
                away = away.sqrMagnitude > 0.001f ? away.normalized : -transform.forward;
                Motor.ApplyKnockback(new Float2(away.x * 4f, away.z * 4f), 4.5f);
                _hurtTimer = 0.5f;
            }
            return true;
        }

        public void Respawn()
        {
            if (IsRiding) ExitRide(transform.position, transform.eulerAngles.y);
            CancelHold();
            Controller.enabled = false;
            transform.position = _lastSafePosition + Vector3.up * 0.1f;
            _prevStepPos = _currStepPos = transform.position;
            Controller.enabled = true;
            Motor.Teleport(_lastSafeYaw * Mathf.Deg2Rad);
        }

        private IEnumerator RespawnAfterDeath()
        {
            InputLocked = true;
            HUD.ShowMessage("The song in you is not finished...", 2.5f);
            yield return new WaitForSeconds(2f);
            Health.Revive(Health.MaxQuarters);
            Respawn();
            InputLocked = false;
        }

        // ---- Boat hooks ----

        public void EnterBoat(Transform seat)
        {
            StopAllCoroutines();
            _holdRoutine = null;
            CancelHold();
            _climbing = false;
            IsOnBoat = true;
            SetLockTarget(null);
            Controller.enabled = false;
            transform.SetParent(seat, worldPositionStays: false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            if (visual != null) { visual.localRotation = Quaternion.identity; visual.localPosition = Vector3.zero; }
            if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.OnBoat = true;
        }

        public void ExitBoat(Vector3 landingPosition, float yawDegrees)
        {
            transform.SetParent(null, worldPositionStays: true);
            transform.position = landingPosition;
            transform.rotation = Quaternion.identity;
            Controller.enabled = true;
            Motor.Teleport(yawDegrees * Mathf.Deg2Rad);
            _prevStepPos = _currStepPos = transform.position;
            IsOnBoat = false;
            if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.OnBoat = false;
        }

        // ---- Riding hooks (DarachHorse) ----

        /// <summary>Asa gets on Darach: parented to the saddle (keeping his world position, so the horse can
        /// animate him up onto it), controller off. DarachHorse poses him from then on.</summary>
        public void EnterRide(Transform seat)
        {
            StopAllCoroutines();
            _holdRoutine = null;
            CancelHold();
            _climbing = false;
            IsRiding = true;
            SetLockTarget(null);
            HorizontalSpeed = 0f;
            Velocity = Vector3.zero;
            Controller.enabled = false;
            transform.SetParent(seat, worldPositionStays: true);
            transform.localRotation = Quaternion.identity;
            if (visual != null) { visual.localRotation = Quaternion.identity; visual.localPosition = Vector3.zero; }
        }

        public void ExitRide(Vector3 landingPosition, float yawDegrees)
        {
            transform.SetParent(null, worldPositionStays: true);
            transform.position = landingPosition;
            transform.rotation = Quaternion.identity;
            Controller.enabled = true;
            Motor.Teleport(yawDegrees * Mathf.Deg2Rad);
            _prevStepPos = _currStepPos = transform.position;
            IsRiding = false;
        }
    }
}
