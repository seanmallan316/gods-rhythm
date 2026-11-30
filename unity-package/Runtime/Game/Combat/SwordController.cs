using System.Collections.Generic;
using GodsRhythm.Core;
using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Locomotion;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>Something that can be struck by the sword.</summary>
    public interface IHittable
    {
        /// <returns>True if the hit was taken; sets killed if it ended the target.</returns>
        bool TakeHit(int damage, Vector3 from, SwingInfo swing, out bool killed);
    }

    /// <summary>
    /// Asa's sword (a carved song-staff in the story draft): buffered combo chain from
    /// <see cref="ComboChain"/>, a short arc hitbox, hit-stop on contact, and parrying
    /// telegraphed enemy attacks. Swings on the beat hit harder.
    ///
    /// Round 3 moves:
    /// - Charged spin: hold attack ~0.7 s (the staff tip glows, a rising tick), release for a 360 degree spin
    ///   that hits everything around; released on the beat it is Perfect.
    /// - Plunge: attack in the air drives the staff down on landing (extra damage, a dust shockwave).
    /// - Perfect dodge: an enemy attack landing inside the roll's invincibility (PlayerController) slows time,
    ///   flashes, and makes the next swing Perfect.
    /// - Finishing blows freeze, slow and push the camera in (<see cref="CombatFX"/> owns Time.timeScale).
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public sealed class SwordController : MonoBehaviour
    {
        [SerializeField] private CombatTuning tuning = new CombatTuning();
        public Transform swordVisual;
        [Header("Rig fit (defaults are the cartoon Asa; the scene builder sets them for other bodies)")]
        [Tooltip("Where the middle of the slung staff rests on his back, in Body space.")]
        public Vector3 slingCentre = StaffSling.Centre;
        [Tooltip("Direction of the slung staff (pommel to crystal), in Body space.")]
        public Vector3 slingAxis = StaffSling.Axis;
        [Tooltip("Distance along the staff (from the grip) that sits at the sling centre.")]
        public float slingCentreAlong = StaffSling.CentreAlongStaff;
        [Tooltip("Walking-staff grip: while idle the staff slides down through his hand by this much (m), so its foot rests by the ground; it slides back to the fighting grip for swings. 0 = off.")]
        public float restSlide = 0f;
        [Tooltip("The staff model that slides (a child of the sword pivot); the tip slides with it.")]
        public Transform staffModel;
        [Tooltip("Glowing trail on the staff tip, shown only during a swing.")]
        public TrailRenderer trail;
        public float reach = 1.7f;
        [Range(10f, 180f)] public float arcDegrees = 110f;
        public LayerMask hitMask = ~0;
        [Header("Specials")]
        [Tooltip("Spin attack reach all around Asa.")]
        public float spinRadius = 2.5f;
        [Tooltip("Plunge shockwave radius on landing.")]
        public float plungeRadius = 2.4f;
        [Tooltip("An air attack only becomes a plunge this high above the ground (lower is a normal swing).")]
        public float plungeMinHeight = 0.7f;

        public ComboChain Combo { get; private set; }
        public CombatTuning Tuning => tuning;

        // ---- Pose hooks (PlayerVisual can read these for the arm / body).
        /// <summary>Holding attack to charge a spin (staff drawn back low).</summary>
        public bool IsCharging => _charging;
        /// <summary>Spin charge 0..1 (1 = ready to release).</summary>
        public float Charge01 => _charging ? _charge : 0f;
        /// <summary>The 360 degree spin attack is playing.</summary>
        public bool IsSpinning => Combo != null && Combo.Swinging && Combo.Current.Kind == SwingKind.Spin;
        /// <summary>Airborne plunge: rising with the staff overhead, or dropping with it pointed down.</summary>
        public bool IsPlunging => _plunge != PlungePhase.None;
        /// <summary>The plunge has landed and the staff is planted (recovering).</summary>
        public bool IsPlanted => Combo != null && Combo.Swinging && Combo.Current.Kind == SwingKind.Plunge;
        /// <summary>0..1 through the current swing (any kind), or -1 when not swinging.</summary>
        public float SwingProgress => Combo != null && Combo.Swinging ? Mathf.Clamp01(Combo.SwingTime / Combo.CurrentDuration) : -1f;
        /// <summary>Multiplier PlayerController applies to movement input (slow while charging or spinning).</summary>
        public float MoveSpeedScale
        {
            get
            {
                if (IsPlanted) return 0.15f;
                if (IsSpinning) return 0.5f;
                if (_charging) return 0.4f;
                return 1f;
            }
        }

        private enum PlungePhase { None, Rise, Drop }
        private enum HitShape { Arc, Spin, Around }

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly Color Gold = new Color(1f, 0.82f, 0.35f);

        private PlayerController _player;
        private readonly Collider[] _overlap = new Collider[24];
        private readonly HashSet<IHittable> _struck = new HashSet<IHittable>();
        private bool _subscribed;

        // Staff pose
        // At rest Asa carries the staff upright like a walking staff, crystal up (as on his concept sheet).
        private static readonly Quaternion RestRot = Quaternion.Euler(-72f, 0f, -10f);
        private Vector3 _restPos;
        // The in-hand pose the swing animation works on (kept apart from what LateUpdate shows when slung).
        private Vector3 _animPos;
        private Quaternion _animRot = Quaternion.identity;
        private Quaternion _swingFromRot = Quaternion.identity;

        // Sling: the staff is put away on Asa's back (R / d-pad down, and always before swimming, climbing or
        // sailing); attacking takes it straight back out.
        private Transform _body;
        private bool _sheathed;
        private float _stow; // 0 = in his hand, 1 = on his back
        private Vector3 _trailTipPrev;
        /// <summary>0 = the staff is in his hand, 1 = slung on his back (in between while he puts it away or draws it).</summary>
        public float StowAmount => _stow;
        /// <summary>True while the staff is put away on Asa's back (or on its way there).</summary>
        public bool Stowed => _sheathed;
        private Vector3 _swingFromPos;
        private bool _slammed;

        // Staff tip glow
        private Transform _tip;
        private MeshRenderer _tipRenderer;
        private Vector3 _tipScale = Vector3.one;
        private Color _tipBase = new Color(1f, 0.95f, 0.8f);
        private MaterialPropertyBlock _mpb;
        private float _glow;
        private bool _glowWritten;

        // Charge
        private bool _holdTracking, _charging;
        private float _holdTime, _charge, _chargeTick;

        // Plunge
        private PlungePhase _plunge;
        private float _plungeTime;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            _mpb = new MaterialPropertyBlock();
            Combo = new ComboChain(tuning);
            Combo.SwingStarted += OnSwingStarted;
            if (swordVisual != null)
            {
                _restPos = swordVisual.localPosition;
                _animPos = _restPos;
                _animRot = RestRot;
                _body = swordVisual.parent != null ? swordVisual.parent.Find("Body") : null;
            }
            if (trail != null)
            {
                _tip = trail.transform;
                _tipRenderer = _tip.GetComponent<MeshRenderer>();
                _tipScale = _tip.localScale;
                var mat = _tipRenderer != null ? _tipRenderer.sharedMaterial : null;
                if (mat != null && mat.HasProperty(ColorId)) _tipBase = mat.GetColor(ColorId);
            }
        }

        private void Start()
        {
            if (_player != null && _player.Motor != null)
            {
                _player.Motor.Landed += OnLanded;
                _player.PerfectDodge += OnPerfectDodge;
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (!_subscribed || _player == null) return;
            if (_player.Motor != null) _player.Motor.Landed -= OnLanded;
            _player.PerfectDodge -= OnPerfectDodge;
        }

        private void OnSwingStarted(SwingInfo s)
        {
            _struck.Clear();
            _slammed = false;
            if (swordVisual != null)
            {
                _swingFromRot = _animRot;
                _swingFromPos = _animPos;
            }
            Vector3 p = transform.position;
            switch (s.Kind)
            {
                case SwingKind.Spin:
                    GameAudio.Play(GameAudio.Sfx.SpinAttack, p);
                    GameAudio.Play(GameAudio.Sfx.Swing, p, 0.6f, 1.15f);
                    GameAudio.Voice(GameAudio.VoiceLine.Finisher);
                    break;
                case SwingKind.Plunge:
                    GameAudio.Voice(GameAudio.VoiceLine.Attack, 0.6f);
                    break;
                case SwingKind.Finisher:
                    GameAudio.Play(GameAudio.Sfx.Swing, p, 1f, 0.8f);
                    GameAudio.Voice(GameAudio.VoiceLine.Finisher);
                    break;
                default:
                    GameAudio.Play(GameAudio.Sfx.Swing, p, 1f, 1f + 0.06f * s.Index);
                    GameAudio.Voice(GameAudio.VoiceLine.Attack, 0.45f);
                    break;
            }
        }

        private void Update()
        {
            if (HUD.IsMenuOpen) return;
            float dt = Time.deltaTime;
            // Hands are needed to swim, climb and sail: the staff goes on his back first, and stays there after.
            bool handsBusy = _player.IsOnBoat || _player.IsClimbing || InWater();
            if (handsBusy && !_sheathed) SetSheathed(true);
            else if (!handsBusy && GameInput.Current.StowPressed && !_player.InputLocked && !GameInput.Current.HelixHeld &&
                     !Combo.Swinging && _plunge == PlungePhase.None)
            {
                StopCharge();
                SetSheathed(!_sheathed);
            }
            if (handsBusy)
            {
                StopCharge();
                _plunge = PlungePhase.None;
                _player.VisualSpinDegrees = 0f;
                if (trail != null) trail.emitting = false;
                UpdateTipGlow();
                return;
            }

            var input = GameInput.Current;
            var session = GameSession.Instance;
            BeatClock clock = session != null ? session.Beat : null;
            bool canAct = !input.HelixHeld && !_player.InputLocked;

            // The click that captures the mouse shouldn't also swing.
            bool attack = input.AttackPressed && (GameInput.CursorLocked || input.UsingGamepad);
            if (attack && canAct)
            {
                if (_sheathed) SetSheathed(false, quiet: true); // drawn and swung in one move
                double now = AudioSettings.dspTime;
                // A parry takes priority when an enemy attack is inside its window.
                var parryable = EnemyRegistry.FindParryable(transform.position, 3.6f);
                if (parryable != null && parryable.TryParry(clock != null && clock.IsOnBeat(now, BeatJudge.GoodWindow)))
                {
                    GameAudio.Play(GameAudio.Sfx.Parry, transform.position);
                    Rumble.Parry();
                    ThirdPersonCamera.Instance?.Shake(0.12f);
                    Vector3 mid = Vector3.Lerp(transform.position, parryable.ParryPosition, 0.5f) + Vector3.up;
                    GameFX.Sparks(mid, transform.position, new Color(1f, 0.85f, 0.45f), 22, 7f);
                    GameFX.Ring(transform.position, new Color(1f, 0.85f, 0.45f), 7f, 40);
                    CombatFX.HitStop(tuning.HitStopFinisher);
                    StopCharge();
                }
                else if (_plunge == PlungePhase.None && CanPlunge()) StartPlunge();
                else if (_plunge == PlungePhase.None)
                {
                    if (clock != null) Combo.PressAttack(now, clock);
                    else Combo.PressAttack(now);
                    // Keep holding to charge a spin.
                    _holdTracking = true;
                    _holdTime = 0f;
                    _charge = 0f;
                    _chargeTick = 0f;
                }
            }

            UpdateCharge(dt, canAct, clock);
            UpdatePlunge(dt);

            Combo.Tick(dt, clock);
            if (Combo.Swinging)
            {
                switch (Combo.Current.Kind)
                {
                    case SwingKind.Spin:
                        float u = Combo.SwingTime / Combo.CurrentDuration;
                        if (u >= 0.08f && u <= 0.9f) DoHits(HitShape.Spin, transform.position + Vector3.up * 0.8f, spinRadius, u);
                        break;
                    case SwingKind.Plunge:
                        break; // dealt on the landing frame
                    default:
                        if (Combo.HitActive)
                        {
                            Vector3 fwd = Facing();
                            DoHits(HitShape.Arc, transform.position + Vector3.up * 0.8f + fwd * (reach * 0.5f), reach * 0.75f, 0f);
                        }
                        if (Combo.Current.Kind == SwingKind.Finisher && !_slammed && Combo.SwingTime / Combo.CurrentDuration >= 0.42f)
                        {
                            _slammed = true;
                            FinisherSlam();
                        }
                        break;
                }
            }

            UpdateSpinVisual();
            AnimateSword(dt);
            UpdateTipGlow();
        }

        private Vector3 Facing() => _player.visual != null ? _player.visual.forward : transform.forward;

        private Vector3 HeadingForward()
        {
            float h = _player.Motor != null ? _player.Motor.Heading : 0f;
            return new Vector3(Mathf.Sin(h), 0f, Mathf.Cos(h));
        }

        private Vector3 TipPosition => _tip != null ? _tip.position : transform.position + Vector3.up * 1.2f + Facing() * 0.8f;

        // =====================================================================
        // Hits
        // =====================================================================

        /// <summary>
        /// Strikes what the shape covers. Arc: the classic swing (one contact per swing). Spin: whatever the
        /// staff sweeps past (each target once per spin). Around: everything in the radius at once (plunge).
        /// </summary>
        private void DoHits(HitShape shape, Vector3 center, float radius, float spinU)
        {
            int n = Physics.OverlapSphereNonAlloc(center, radius, _overlap, hitMask, QueryTriggerInteraction.Collide);
            bool any = false, touched = false, killed = false, bossKilled = false;
            Vector3 contact = center, killAt = center;
            Vector3 fwd = Facing();
            // The staff points out to Asa's right while spinning.
            Vector3 staffDir = _player.visual != null ? _player.visual.right : transform.right;
            for (int i = 0; i < n; i++)
            {
                var c = _overlap[i];
                if (c == null || c.transform.IsChildOf(transform)) continue;
                var hittable = c.GetComponentInParent<IHittable>();
                if (hittable == null || _struck.Contains(hittable)) continue;
                Vector3 to = c.transform.position - transform.position;
                to.y = 0f;
                if (shape == HitShape.Arc)
                {
                    if (Vector3.Angle(fwd, to) > arcDegrees * 0.5f && to.magnitude > 0.6f) continue;
                }
                else if (shape == HitShape.Spin)
                {
                    // Hit as the staff sweeps past (anything missed is caught at the end of the turn).
                    if (to.magnitude > 0.6f && spinU < 0.8f && Vector3.Angle(staffDir, to) > 65f) continue;
                }
                touched = true;
                _struck.Add(hittable);
                if (hittable.TakeHit(Combo.Current.Damage, transform.position, Combo.Current, out bool k))
                {
                    any = true;
                    contact = SafeClosestPoint(c, center);
                    if (k && c.GetComponentInParent<IEnemyStatus>() != null)
                    {
                        killed = true;
                        killAt = c.transform.position;
                        var status = c.GetComponentInParent<IEnemyStatus>();
                        bossKilled |= status != null && status.IsBoss;
                    }
                }
            }
            // One contact per swing, even if it was blocked (otherwise the next frame gets through).
            if (shape == HitShape.Arc && touched) Combo.RegisterHit();
            if (any) ImpactFeedback(contact, killed, killAt, bossKilled);
        }

        private static Vector3 SafeClosestPoint(Collider c, Vector3 p)
        {
            var mc = c as MeshCollider;
            if (mc != null && !mc.convex) return c.bounds.ClosestPoint(p);
            return c.ClosestPoint(p);
        }

        private void ImpactFeedback(Vector3 contact, bool killed, Vector3 killAt, bool boss)
        {
            var swing = Combo.Current;
            bool perfect = swing.Grade == BeatGrade.Perfect;
            bool heavy = swing.Kind != SwingKind.Basic;
            GameAudio.Play(GameAudio.Sfx.Hit, transform.position, 1f, perfect ? 1.25f : heavy ? 0.85f : 1f);
            Rumble.Hit(perfect || heavy ? 1.3f : 1f);
            // Sparks at the point of contact: bigger and golden on the beat, a burst on a heavy blow.
            GameFX.Sparks(contact, transform.position, perfect ? Gold : new Color(1f, 0.95f, 0.85f),
                heavy ? 30 : perfect ? 22 : 14, heavy ? 8f : 6f);
            if (heavy || killed) GameFX.Dust(contact - Vector3.up * 0.8f, 6, 0.4f, 1.6f);
            ThirdPersonCamera.Instance?.Shake(heavy ? 0.12f : 0.05f);
            if (killed) CombatFX.FinishingBlow(killAt + Vector3.up * (boss ? 2f : 1f), boss);
            else CombatFX.HitStop(Combo.HitStopFor(swing, false));
        }

        /// <summary>The overhead finisher hits the ground: a slam of dust and a thud, hit or miss.</summary>
        private void FinisherSlam()
        {
            Vector3 p = transform.position + Facing() * 1.5f;
            if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 3.5f, ~0, QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(transform))
                p = hit.point;
            else p.y = transform.position.y;
            GameFX.Dust(p, 10, 0.45f, 2f);
            GameFX.Ring(p, new Color(1f, 0.93f, 0.78f), 4.5f, 28, 0.3f);
            GameFX.Sparks(p + Vector3.up * 0.1f, transform.position, new Color(1f, 0.9f, 0.7f), 8, 3.5f);
            GameAudio.Play(GameAudio.Sfx.Land, p, 0.9f, 0.75f);
            ThirdPersonCamera.Instance?.Shake(0.1f);
            Rumble.Hit(0.9f);
        }

        // =====================================================================
        // Charged spin
        // =====================================================================

        private void UpdateCharge(float dt, bool canAct, BeatClock clock)
        {
            if (!_holdTracking) return;
            var st = _player.Motor.State;
            bool footed = _player.IsOnGround && st != MoveState.Roll && _plunge == PlungePhase.None;
            if (!canAct || !footed) { StopCharge(); return; }

            if (!ReadAttackHeld())
            {
                if (_charging && _charge >= 1f) ReleaseSpin(clock);
                else if (_charging) GameAudio.Play(GameAudio.Sfx.Swing, transform.position, 0.25f, 1.6f); // fizzles out
                StopCharge();
                return;
            }

            _holdTime += dt;
            if (!_charging && _holdTime >= 0.2f) _charging = true;
            if (!_charging) return;

            float prev = _charge;
            _charge = Mathf.Clamp01(_holdTime / Mathf.Max(0.1f, tuning.SpinChargeTime));
            if (_charge < 1f)
            {
                // A rising tick, faster and higher as the charge builds.
                _chargeTick -= dt;
                if (_chargeTick <= 0f)
                {
                    _chargeTick = Mathf.Lerp(0.13f, 0.055f, _charge);
                    GameAudio.Play(GameAudio.Sfx.ChargeUp, TipPosition, 0.2f + 0.3f * _charge, Mathf.Lerp(0.9f, 1.4f, _charge));
                }
                if (Random.value < dt * 14f * _charge)
                    GameFX.Sparks(TipPosition, TipPosition - Vector3.up, Gold, 1, 1.2f);
            }
            else if (prev < 1f)
            {
                // Fully charged: a bright ring of the bell and a flare at the tip.
                GameAudio.Play(GameAudio.Sfx.Parry, TipPosition, 0.5f, 1.7f);
                GameFX.Sparks(TipPosition, transform.position, Gold, 14, 3f);
                Rumble.Hit(0.5f);
            }
            else if (Random.value < dt * 6f) GameFX.Notes(TipPosition, Gold, 1);
        }

        private void StopCharge()
        {
            _holdTracking = false;
            _charging = false;
            _charge = 0f;
            _holdTime = 0f;
        }

        private void ReleaseSpin(BeatClock clock)
        {
            double now = AudioSettings.dspTime;
            // Released on the beat: Perfect (a little more generous than a normal swing's Perfect window).
            bool onBeat = clock != null && clock.IsOnBeat(now, BeatJudge.GreatWindow);
            Combo.StartSpecial(SwingKind.Spin, now, clock, onBeat);
            Vector3 p = transform.position;
            GameFX.Ring(p, onBeat ? Gold : new Color(0.85f, 0.95f, 1f), 6f, 36, 0.35f);
            GameFX.Dust(p, 10, 0.35f, 2f);
            ThirdPersonCamera.Instance?.FovKick(5f);
            if (onBeat) HUD.ShowMessage("Perfect spin!", 0.8f);
        }

        private void UpdateSpinVisual()
        {
            if (!IsSpinning) { _player.VisualSpinDegrees = 0f; return; }
            float u = Combo.SwingTime / Combo.CurrentDuration;
            float s = Mathf.Clamp01((u - 0.04f) / 0.8f);
            s = s * s * (3f - 2f * s);
            // Negative yaw swings the staff (held out to the right) round through the front.
            _player.VisualSpinDegrees = s >= 1f ? 0f : -360f * s;
        }

        private static bool ReadAttackHeld()
        {
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            bool held = false;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null) held = mouse.leftButton.isPressed;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (pad != null && !pad.leftShoulder.isPressed) held |= GameInput.AttackButton(pad).isPressed;
            return held;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButton(0);
#else
            return false;
#endif
        }

        // =====================================================================
        // Plunge (jump attack)
        // =====================================================================

        private bool CanPlunge()
        {
            if (_player.Motor == null || _player.Motor.State != MoveState.Air) return false;
            if (Combo.Swinging && Combo.Current.Kind != SwingKind.Basic) return false;
            // Too close to the ground: just a normal swing.
            return !Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, plungeMinHeight + 0.1f, ~0, QueryTriggerInteraction.Ignore);
        }

        private void StartPlunge()
        {
            StopCharge();
            _plunge = PlungePhase.Rise;
            _plungeTime = 0f;
            // Anticipation: a little hop with the staff raised overhead...
            Vector3 fwd = HeadingForward();
            _player.Motor.ApplyKnockback(new Float2(fwd.x * 1.2f, fwd.z * 1.2f), 4.5f);
            if (swordVisual != null) { _swingFromRot = swordVisual.localRotation; _swingFromPos = swordVisual.localPosition; }
            GameAudio.Play(GameAudio.Sfx.Swing, transform.position, 0.5f, 0.75f);
            GameAudio.Voice(GameAudio.VoiceLine.Attack, 0.7f);
        }

        private void UpdatePlunge(float dt)
        {
            if (_plunge == PlungePhase.None) return;
            _plungeTime += dt;
            var st = _player.Motor.State;
            if (st == MoveState.Swimming || _plungeTime > 3f) { _plunge = PlungePhase.None; return; }
            if (_plunge == PlungePhase.Rise && _plungeTime >= 0.16f)
            {
                // ...then straight down, staff first.
                _plunge = PlungePhase.Drop;
                Vector3 fwd = HeadingForward();
                _player.Motor.ApplyKnockback(new Float2(fwd.x * 0.6f, fwd.z * 0.6f), -22f);
                GameAudio.Play(GameAudio.Sfx.Swing, transform.position, 0.9f, 0.6f);
                if (swordVisual != null) { _swingFromRot = swordVisual.localRotation; _swingFromPos = swordVisual.localPosition; }
            }
            // Landed without the event (a step down onto something): strike anyway.
            if (_plungeTime > 0.1f && _player.IsOnGround) PlungeImpact();
        }

        private void OnLanded(FallOutcome outcome, float height)
        {
            if (_plunge != PlungePhase.None) PlungeImpact();
        }

        private void PlungeImpact()
        {
            if (_plunge == PlungePhase.None) return;
            _plunge = PlungePhase.None;
            var session = GameSession.Instance;
            BeatClock clock = session != null ? session.Beat : null;
            Combo.StartSpecial(SwingKind.Plunge, AudioSettings.dspTime, clock);
            Vector3 p = transform.position;
            bool perfect = Combo.Current.Grade == BeatGrade.Perfect;
            // The shockwave: a ring of dust and light rolling out from the planted staff.
            GameFX.Dust(p, 18, 0.5f, 2.6f);
            GameFX.Ring(p, perfect ? Gold : new Color(1f, 0.92f, 0.75f), 6.5f, 36, 0.3f);
            GameFX.Sparks(p + Facing() * 0.5f + Vector3.up * 0.1f, p, new Color(1f, 0.9f, 0.7f), 12, 4f);
            GameAudio.Play(GameAudio.Sfx.Land, p, 1f, 0.7f);
            GameAudio.Play(GameAudio.Sfx.Bonk, p, 0.55f, 0.7f);
            ThirdPersonCamera.Instance?.Shake(0.16f);
            Rumble.Hit(1.2f);
            DoHits(HitShape.Around, p + Vector3.up * 0.6f, plungeRadius, 0f);
        }

        // =====================================================================
        // Perfect dodge
        // =====================================================================

        private void OnPerfectDodge(Vector3 from)
        {
            Combo.GrantPerfectBonus();
            CombatFX.SlowMo(0.3f, 0.3f, 0.2f);
            CombatFX.Flash(new Color(1f, 0.93f, 0.7f, 0.28f), 0.3f);
            Vector3 p = transform.position;
            GameAudio.Play(GameAudio.Sfx.Parry, p, 0.7f, 1.45f);
            GameFX.Ring(p, Gold, 5f, 32, 0.3f);
            GameFX.Sparks(p + Vector3.up, from, Gold, 12, 4f);
            ThirdPersonCamera.Instance?.FovKick(3f);
            Rumble.Parry();
            HUD.ShowMessage("Perfect dodge! Your next strike lands on the beat.", 1.2f);
        }

        // =====================================================================
        // Staff animation
        // =====================================================================

        /// <summary>Key poses (Euler degrees: pitch down +, yaw right +; the staff lies along local +Z).</summary>
        private struct SwingShape
        {
            public Vector3 Wind, StrikeEnd, Follow;   // anticipation, end of the fast strike, follow-through
            public Vector3 WindPos, StrikePos;        // pivot offsets from rest (wound back, lunging in)
        }

        private static SwingShape ShapeFor(SwingInfo s)
        {
            if (s.Kind == SwingKind.Finisher)
                return new SwingShape // overhead: up behind the head, then down into the ground
                {
                    Wind = new Vector3(-150f, 0f, 0f), StrikeEnd = new Vector3(70f, 0f, 0f), Follow = new Vector3(88f, 0f, 0f),
                    WindPos = new Vector3(-0.08f, 0.32f, -0.12f), StrikePos = new Vector3(-0.1f, -0.18f, 0.24f),
                };
            switch ((s.Index - 1) % 3)
            {
                case 0:
                    return new SwingShape // forehand: right to left
                    {
                        Wind = new Vector3(-22f, 128f, 70f), StrikeEnd = new Vector3(18f, -85f, 60f), Follow = new Vector3(28f, -118f, 50f),
                        WindPos = new Vector3(0.06f, 0.08f, -0.14f), StrikePos = new Vector3(-0.06f, -0.02f, 0.18f),
                    };
                case 1:
                    return new SwingShape // backhand: left to right, rising
                    {
                        Wind = new Vector3(25f, -125f, -70f), StrikeEnd = new Vector3(-18f, 88f, -60f), Follow = new Vector3(-28f, 115f, -50f),
                        WindPos = new Vector3(-0.14f, 0f, -0.1f), StrikePos = new Vector3(0.06f, 0.05f, 0.18f),
                    };
                default:
                    return new SwingShape // rising diagonal: low right up to high left
                    {
                        Wind = new Vector3(70f, 55f, 20f), StrikeEnd = new Vector3(-65f, -35f, -10f), Follow = new Vector3(-85f, -50f, -20f),
                        WindPos = new Vector3(0.04f, -0.14f, -0.08f), StrikePos = new Vector3(-0.04f, 0.14f, 0.16f),
                    };
            }
        }

        private static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }
        private static float EaseInOut(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        private static float EaseInOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }
        // Euler lerp (not slerp) so wide arcs go the way they are written, through the front.
        private static Quaternion EulerLerp(Vector3 a, Vector3 b, float t) => Quaternion.Euler(Vector3.LerpUnclamped(a, b, t));

        private bool InWater()
        {
            if (UnderwaterZone.DiverActive) return true;
            return _player.Motor != null && _player.Motor.State == MoveState.Swimming;
        }

        private void SetSheathed(bool on, bool quiet = false)
        {
            if (_sheathed == on) return;
            _sheathed = on;
            if (!quiet) GameAudio.Play(GameAudio.Sfx.Swing, transform.position, 0.3f, on ? 0.62f : 0.78f);
            if (on && !_stowHinted && !TitleScreen.Active)
            {
                _stowHinted = true;
                HUD.ShowMessage($"Asa slings his staff on his back. {GameInput.StowKey} puts it away or takes it out; attacking draws it.", 3.2f);
            }
        }
        private static bool _stowHinted;

        private static readonly Vector3 StowArc = new Vector3(0.06f, 0.28f, -0.12f);

        /// <summary>Shows the staff in his hand, on his back, or on the way between (lifted up and over his
        /// shoulder so it never cuts through him). Runs after the body pose for this frame is set.</summary>
        private void LateUpdate()
        {
            if (swordVisual == null) return;
            float dt = Time.deltaTime;
            float target = _sheathed ? 1f : 0f;
            // Putting it away takes a moment; drawing to strike is almost instant.
            float rate = target > _stow ? 3.4f : (Combo != null && Combo.Swinging ? 10f : 4.5f);
            float before = _stow;
            _stow = Mathf.MoveTowards(_stow, target, rate * dt);
            if (_stow <= 0f)
            {
                if (before > 0f) { swordVisual.localPosition = _animPos; swordVisual.localRotation = _animRot; }
                return;
            }
            if (trail != null) trail.emitting = false;
            ApplySlide(0f, 12f, dt); // slung: measured from the fighting grip

            Transform parent = swordVisual.parent;
            Transform body = _body != null ? _body : parent;
            Vector3 axis = slingAxis.sqrMagnitude > 1e-6f ? slingAxis.normalized : StaffSling.Axis;
            Vector3 backPos = parent.InverseTransformPoint(body.TransformPoint(slingCentre - axis * slingCentreAlong));
            Quaternion backRot = Quaternion.Inverse(parent.rotation) * (body.rotation * Quaternion.LookRotation(axis, Vector3.back));
            float e = EaseInOut(_stow);
            swordVisual.localPosition = Vector3.Lerp(_animPos, backPos, e) + StowArc * Mathf.Sin(e * Mathf.PI);
            swordVisual.localRotation = Quaternion.Slerp(_animRot, backRot, e);
        }

        private void AnimateSword(float dt)
        {
            if (swordVisual == null) return;
            // Work on the in-hand pose (LateUpdate may be showing the staff on his back).
            swordVisual.localPosition = _animPos;
            swordVisual.localRotation = _animRot;
            Quaternion rot;
            Vector3 pos;
            bool trailOn = false;
            float follow = 1f - Mathf.Exp(-14f * dt);

            if (_plunge != PlungePhase.None)
            {
                // Rise: staff whipped overhead. Drop: pointed straight down, braced.
                float t = EaseOut(_plunge == PlungePhase.Rise ? _plungeTime / 0.12f : (_plungeTime - 0.16f) / 0.08f);
                Vector3 target = _plunge == PlungePhase.Rise ? new Vector3(-120f, 0f, 0f) : new Vector3(95f, 0f, 0f);
                Vector3 tpos = _restPos + (_plunge == PlungePhase.Rise ? new Vector3(-0.1f, 0.35f, 0f) : new Vector3(-0.12f, -0.1f, 0.2f));
                rot = Quaternion.Slerp(_swingFromRot, Quaternion.Euler(target), t);
                pos = Vector3.Lerp(_swingFromPos, tpos, t);
                trailOn = _plunge == PlungePhase.Drop;
            }
            else if (Combo.Swinging)
            {
                float u = Mathf.Clamp01(Combo.SwingTime / Combo.CurrentDuration);
                var kind = Combo.Current.Kind;
                if (kind == SwingKind.Spin)
                {
                    // Staff swung out to the side and held level while the body turns.
                    Quaternion outRot = Quaternion.Euler(5f, 95f, 0f);
                    Vector3 outPos = _restPos + new Vector3(0.1f, 0.02f, 0.05f);
                    if (u < 0.12f) { float t = EaseOut(u / 0.12f); rot = Quaternion.Slerp(_swingFromRot, outRot, t); pos = Vector3.Lerp(_swingFromPos, outPos, t); }
                    else if (u < 0.85f) { rot = outRot; pos = outPos; }
                    else { float t = EaseInOut((u - 0.85f) / 0.15f); rot = Quaternion.Slerp(outRot, RestRot, t); pos = Vector3.Lerp(outPos, _restPos, t); }
                    trailOn = u > 0.04f && u < 0.9f;
                }
                else if (kind == SwingKind.Plunge)
                {
                    // Planted in the ground, a beat of weight, then pulled free and settled.
                    Quaternion planted = Quaternion.Euler(95f, 0f, 0f);
                    Vector3 plantedPos = _restPos + new Vector3(-0.12f, -0.12f, 0.22f);
                    if (u < 0.45f) { rot = Quaternion.Slerp(_swingFromRot, planted, EaseOut(u / 0.08f)); pos = plantedPos; }
                    else { float t = EaseInOut((u - 0.45f) / 0.55f); rot = Quaternion.Slerp(planted, RestRot, t); pos = Vector3.Lerp(plantedPos, _restPos, t); }
                    trailOn = u < 0.06f;
                }
                else
                {
                    // Anticipation -> fast strike -> follow-through -> settle. The hit frames (u 0.24..0.52)
                    // sit in the middle of the strike.
                    var sh = ShapeFor(Combo.Current);
                    bool finisher = kind == SwingKind.Finisher;
                    const float a = 0.18f, b = 0.42f, c = 0.62f;
                    if (u < a)
                    {
                        float t = EaseOut(u / a);
                        rot = Quaternion.Slerp(_swingFromRot, Quaternion.Euler(sh.Wind), t);
                        pos = Vector3.Lerp(_swingFromPos, _restPos + sh.WindPos, t);
                    }
                    else if (u < b)
                    {
                        float t = EaseInOutCubic((u - a) / (b - a));
                        rot = EulerLerp(sh.Wind, sh.StrikeEnd, t);
                        pos = Vector3.Lerp(_restPos + sh.WindPos, _restPos + sh.StrikePos, EaseInOut((u - a) / (b - a)));
                    }
                    else if (u < c)
                    {
                        float t = EaseOut((u - b) / (c - b));
                        rot = EulerLerp(sh.StrikeEnd, sh.Follow, t);
                        pos = _restPos + sh.StrikePos * (finisher ? 1f : 1f - 0.3f * t);
                    }
                    else
                    {
                        // Settle: the finisher holds its slam a moment longer before lifting.
                        float t = EaseInOut((u - c) / (1f - c));
                        if (finisher) t = EaseInOut(Mathf.Clamp01((u - 0.75f) / 0.25f));
                        rot = Quaternion.Slerp(Quaternion.Euler(sh.Follow), RestRot, t);
                        pos = Vector3.Lerp(_restPos + sh.StrikePos * (finisher ? 1f : 0.7f), _restPos, t);
                    }
                    trailOn = u > 0.15f && u < 0.6f;
                }
            }
            else if (_charging)
            {
                // Drawn back low behind the right side, trembling harder as the charge builds.
                float tremble = _charge * (_charge >= 1f ? 2.5f : 3.5f) * Mathf.Sin(Time.time * 60f);
                Quaternion charge = Quaternion.Euler(35f + tremble, 150f + tremble * 0.6f, 30f);
                rot = Quaternion.Slerp(swordVisual.localRotation, charge, follow);
                pos = Vector3.Lerp(swordVisual.localPosition, _restPos + new Vector3(0.06f, -0.06f, -0.16f), follow);
            }
            else
            {
                rot = Quaternion.Slerp(swordVisual.localRotation, RestRot, 1f - Mathf.Exp(-12f * dt));
                pos = Vector3.Lerp(swordVisual.localPosition, _restPos, 1f - Mathf.Exp(-12f * dt));
            }

            swordVisual.localRotation = rot;
            swordVisual.localPosition = pos;
            _animRot = rot;
            _animPos = pos;
            // Walking-staff grip when idle, fighting grip (hand near the foot of the staff) for every move.
            bool fighting = (Combo != null && Combo.Swinging) || _plunge != PlungePhase.None || _charging || trailOn;
            ApplySlide(fighting ? 0f : restSlide, fighting ? 30f : 7f, dt);
            // The trail (the smear) draws only through the fast part of each move.
            if (trail != null)
            {
                // Never let the smear bridge a jump: start each one clean, and drop it if the tip teleports
                // (respawns, cutscene moves, mounting) so it cannot stretch into a metres-long slab.
                Vector3 tipNow = trail.transform.position;
                if (trailOn && (!trail.emitting || (tipNow - _trailTipPrev).sqrMagnitude > 1.5f * 1.5f)) trail.Clear();
                _trailTipPrev = tipNow;
                trail.emitting = trailOn;
            }
        }

        private float _slide;
        private bool _slideInit;
        private Vector3 _modelRest, _tipRest;

        /// <summary>Slides the staff model (and the tip) back along the staff through his hand.</summary>
        private void ApplySlide(float target, float rate, float dt)
        {
            if (staffModel == null || (restSlide <= 0f && _slide <= 0f)) return;
            if (!_slideInit)
            {
                _slideInit = true;
                _modelRest = staffModel.localPosition;
                if (_tip != null) _tipRest = _tip.localPosition;
            }
            _slide = Mathf.Lerp(_slide, target, 1f - Mathf.Exp(-rate * dt));
            if (target <= 0f && _slide < 0.002f) _slide = 0f;
            Vector3 off = new Vector3(0f, 0f, -_slide);
            staffModel.localPosition = _modelRest + off;
            if (_tip != null) _tip.localPosition = _tipRest + off;
        }

        /// <summary>The staff tip glows as a spin charges, and pulses gold while a perfect-dodge bonus waits.</summary>
        private void UpdateTipGlow()
        {
            if (_tip == null || _tipRenderer == null) return;
            float udt = Time.unscaledDeltaTime;
            float target = _charging ? _charge : 0f;
            bool bonus = Combo != null && Combo.NextSwingPerfect;
            if (bonus) target = Mathf.Max(target, 0.45f + 0.25f * Mathf.Sin(Time.unscaledTime * 10f));
            _glow = Mathf.MoveTowards(_glow, target, udt * (target > _glow ? 4f : 6f));
            if (_glow <= 0.001f)
            {
                if (_glowWritten)
                {
                    _glowWritten = false;
                    _tip.localScale = _tipScale;
                    _tipRenderer.SetPropertyBlock(null);
                }
                return;
            }
            bool full = _charging && _charge >= 1f;
            float pulse = full ? 0.22f * Mathf.Sin(Time.unscaledTime * 24f) : 0f;
            _tip.localScale = _tipScale * (1f + 1.3f * _glow + pulse);
            Color hot = new Color(3.2f, 2.3f, 0.9f, 1f) * (1f + pulse);
            _tipRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(ColorId, Color.Lerp(_tipBase, hot, _glow));
            _tipRenderer.SetPropertyBlock(_mpb);
            _glowWritten = true;
        }
    }
}
