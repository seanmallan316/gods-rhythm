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
    /// 60 Hz step, and handles ledge climbs, swimming, falls and respawning.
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

        public PlayerMotor Motor { get; private set; }
        public Health Health { get; private set; }
        public CharacterController Controller { get; private set; }
        public float HorizontalSpeed { get; private set; }
        public bool InputLocked { get; set; }
        public bool IsOnBoat { get; private set; }
        public LockOnTarget CurrentLockTarget { get; private set; }
        public Vector3 Velocity { get; private set; }

        private const float StepDt = 1f / 60f;
        private float _accumulator;
        private Vector3 _lastSafePosition;
        private float _lastSafeYaw;
        private bool _climbing;
        private float _hurtTimer;
        private PlayerVisual _visualFx;
        private bool _pendingJump, _pendingRoll;
        private Vector3 _prevStepPos, _currStepPos;

        public bool IsClimbing => _climbing;
        /// <summary>Feet on the ground (walking, skidding, rolling or landing). Ground shockwaves hit only then.</summary>
        public bool IsOnGround => Motor.State == MoveState.Grounded || Motor.State == MoveState.Skid ||
                                  Motor.State == MoveState.Roll || Motor.State == MoveState.Landing;

        private void Awake()
        {
            Instance = this;
            Controller = GetComponent<CharacterController>();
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
            Motor.Rolled += () => { if (_visualFx != null) _visualFx.Roll(Motor.Tuning.RollDuration); ThirdPersonCamera.Instance?.FovKick(4f); GameAudio.Play(GameAudio.Sfx.Roll, transform.position); GameFX.Dust(transform.position, 7, 0.36f, 1.4f); };
            Motor.Bonked += () => { ThirdPersonCamera.Instance?.Shake(0.15f); GameAudio.Play(GameAudio.Sfx.Bonk, transform.position); };
            Motor.Drowned += () => { TakeDamage(2, Vector3.zero); Respawn(); };
            Health.Died += () => StartCoroutine(RespawnAfterDeath());
            _prevStepPos = _currStepPos = transform.position;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            Health.Tick(Time.deltaTime);
            if (_hurtTimer > 0f) _hurtTimer -= Time.deltaTime;
            if (IsOnBoat || _climbing)
            {
                HorizontalSpeed = 0f;
                _pendingJump = _pendingRoll = false;
                if (visual != null) visual.localPosition = Vector3.zero;
                _prevStepPos = _currStepPos = transform.position;
                return;
            }

            var raw = GameInput.Current;
            if (InputLocked || HUD.IsMenuOpen) raw = default;

            // Lock-on target selection.
            UpdateLockOn(raw.LockOnHeld);

            var cam = ThirdPersonCamera.Instance;
            Vector3 worldMove = cam != null ? cam.CameraRelative(raw.Move) : new Vector3(raw.Move.x, 0f, raw.Move.y);
            if (raw.HelixHeld) worldMove *= 0.35f; // you can shuffle while playing the Helix, not run

            var input = new LocomotionInput
            {
                Move = new Float2(worldMove.x, worldMove.z),
                JumpPressed = raw.JumpPressed && !raw.HelixHeld,
                JumpHeld = raw.JumpHeld && !raw.HelixHeld,
                RollPressed = raw.RollPressed && !raw.HelixHeld,
                LockedOn = CurrentLockTarget != null,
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
            if (InputLocked || HUD.IsMenuOpen) _pendingJump = _pendingRoll = false;

            _accumulator += Mathf.Min(Time.deltaTime, 0.1f);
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
                if (_climbing || IsOnBoat) break;
            }

            // Interpolate the visual between physics steps so movement is smooth above 60 fps.
            if (visual != null && !_climbing && !IsOnBoat)
            {
                Vector3 smooth = Vector3.Lerp(_prevStepPos, _currStepPos, Mathf.Clamp01(_accumulator / StepDt));
                visual.position = smooth;
            }

            if (visual != null)
            {
                var targetRot = Quaternion.Euler(0f, Motor.Heading * Mathf.Rad2Deg, 0f);
                visual.rotation = Quaternion.Slerp(visual.rotation, targetRot, 1f - Mathf.Exp(-20f * Time.deltaTime));
            }
            if (_visualFx != null) _visualFx.SetMotion(HorizontalSpeed / Motor.Tuning.RunSpeed, Motor.State, Time.deltaTime);

            // Fell out of the world.
            if (transform.position.y < -40f) Respawn();
        }

        private void FixedStep(LocomotionInput input)
        {
            var probe = Probe();
            var o = Motor.Step(StepDt, input, probe);
            var v = new Vector3(o.VelocityX, o.VelocityY, o.VelocityZ);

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
            StartCoroutine(ClimbRoutine(action, height));
        }

        private IEnumerator ClimbRoutine(LedgeAction action, float height)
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
        public bool TakeDamage(int quarters, Vector3 from)
        {
            if (!Health.Damage(quarters, 1.5f)) return false;
            GameAudio.Play(GameAudio.Sfx.Hurt, transform.position);
            ThirdPersonCamera.Instance?.Shake(0.2f);
            if (_visualFx != null) _visualFx.Flash(1.5f);
            if (from != Vector3.zero && !IsOnBoat)
            {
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
    }
}
