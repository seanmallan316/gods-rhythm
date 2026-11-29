using System;
using System.Collections.Generic;
using GodsRhythm.Core;
using GodsRhythm.Core.Locomotion;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The moves Asa learns along the way (<see cref="Abilities"/>), how they play, and who teaches them.
    ///
    /// Moves (each blocked until learned):
    ///  - Echo Leap (Pip): Jump again in mid-air springs off a ring of music (one per airtime; a wall kick refills it).
    ///  - Cloak Glide (Wick): hold Jump while falling to drift down slowly; glides never end in a hard landing.
    ///  - Tempo Dash (Bosun Tamsin): Roll / dodge in mid-air dashes forward, level, with dodge invincibility.
    ///  - Wall Kick (Old Teodor): Jump while touching a wall or cliff in mid-air kicks off it (not the same wall twice).
    ///  - Rolling Leap (Marigold): Jump during a roll launches a long, low leap.
    ///  - Tide Rush (the Sea Elder): Attack while swimming bursts forward (surface swimming and the Moralith's deep).
    ///
    /// <see cref="PlayerController"/> adds this component and calls <see cref="BeforeMotorStep"/> /
    /// <see cref="AfterMotorStep"/> around each 60 Hz motor step. Teaching: when Asa finishes a conversation he
    /// started with a teacher whose lesson is ready, the teacher follows up with a few lines of their own and the
    /// move is learned when the box closes (a "New move learned!" card explains the button). A small note badge
    /// floats over teachers with a lesson waiting.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(110)] // after Villager / CastPresence (0) and DialogueBox (100): sees talks open and close
    public sealed class AbilityMoves : MonoBehaviour
    {
        public static AbilityMoves Instance { get; private set; }

        private const float StepDt = 1f / 60f; // same fixed step as PlayerController

        [Header("Echo Leap (double jump)")]
        public float echoLeapSpeed = 6.8f;
        [Header("Cloak Glide")]
        public float glideFallSpeed = 2.2f;
        [Tooltip("Seconds in the air before holding Jump can start a glide.")]
        public float glideMinAirTime = 0.12f;
        [Header("Tempo Dash")]
        public float dashSpeed = 13f;
        public float dashDuration = 0.2f;
        public float dashInvincibility = 0.3f;
        [Header("Wall Kick")]
        public float wallKickUp = 8f;
        public float wallKickOut = 6.5f;
        [Tooltip("How far past the capsule a wall can be and still be kicked.")]
        public float wallReach = 0.5f;
        [Header("Rolling Leap")]
        public float leapForwardScale = 1.3f;
        public float leapUp = 6f;
        [Header("Tide Rush (swim dash)")]
        public float tideRushSpeed = 10.5f;
        public float tideRushDuration = 0.35f;
        public float tideRushCooldown = 0.7f;
        [Tooltip("Burst added to the Moralith's deep-water swimming (decays by itself).")]
        public float tideRushUnderwater = 9f;

        private static readonly Color Gold = new Color(1f, 0.82f, 0.4f);
        private static readonly Color WaterTeal = new Color(0.55f, 0.92f, 1f);

        private PlayerController _pc;
        private PlayerVisual _pv;
        private SwordController _sword;
        private readonly RaycastHit[] _hits = new RaycastHit[8];

        // ---- move state (fixed-step)
        private enum DashKind { None, Air, Swim }
        private int _echoCharges = 1;
        private bool _dashCharge = true;
        private DashKind _dashKind;
        private float _dashT;
        private Vector3 _dashDir;
        private float _kickLockT;
        private Vector3 _kickVel;
        private Vector3 _lastKickNormal;
        private bool _jumpHeld;
        private bool _gliding, _wasGliding;
        private int _noteIndex;
        private float _swimDashQueuedUntil, _swimCooldownUntil;
        // ---- per-frame FX timers
        private float _glideFxT, _dashFxT;

        // ---- "New move learned!" card
        private const float CardSeconds = 7.5f;
        private Ability _cardAbility;
        private string _cardTeacher = "";
        private float _cardT = -1f;
        private GUIStyle _cardTitle, _cardName, _cardBody, _cardSmall, _badge;

        // ============================================================ lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            Fetch();
            // A fresh scene starts with nothing learned; the save (loaded a couple of frames later) restores the rest.
            Abilities.ForgetAll();
            BuildLessons();
        }

        private void Fetch()
        {
            if (_pc == null) _pc = GetComponent<PlayerController>();
            if (_pv == null) _pv = GetComponentInChildren<PlayerVisual>();
            if (_sword == null) _sword = GetComponent<SwordController>();
        }

        private void OnEnable() => Abilities.RegisterFlags();
        private void OnDisable() => Abilities.UnregisterFlags();

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Inspector shortcut for testing (right-click the component while playing).</summary>
        [ContextMenu("Debug: Learn All Moves")]
        private void ContextLearnAll() => Abilities.DebugLearnAll();

        [ContextMenu("Debug: Forget All Moves")]
        private void ContextForgetAll() => Abilities.ForgetAll();

        // ============================================================ motor hooks (called by PlayerController)

        /// <summary>Before each motor step: starts air moves, consuming the press so the motor doesn't also buffer it.</summary>
        public void BeforeMotorStep(ref LocomotionInput input, EnvironmentProbe probe)
        {
            Fetch();
            if (_pc == null || _pc.Motor == null) return;
            var m = _pc.Motor;
            var st = m.State;
            _jumpHeld = input.JumpHeld;

            if (st != MoveState.Air)
            {
                // Back on the ground (or swimming, climbing...): the air moves recharge.
                _echoCharges = 1;
                _dashCharge = true;
                _lastKickNormal = Vector3.zero;
                _kickLockT = 0f;
            }
            if (_pc.IsOnBoat) return;
            bool plunging = _sword != null && _sword.IsPlunging;

            // Rolling Leap: Jump in the middle of a roll.
            if (st == MoveState.Roll && input.JumpPressed && !input.Crouch && Abilities.Has(Ability.RollingLeap) && m.StateTime >= 0.06f)
            {
                input.JumpPressed = false;
                DoRollingLeap();
                return;
            }

            // Tide Rush on the open sea (the Moralith's deep water is handled in Update, the zone drives Asa there).
            if (st == MoveState.Swimming)
            {
                if (Time.time < _swimDashQueuedUntil && Time.time >= _swimCooldownUntil && _dashKind == DashKind.None &&
                    Abilities.Has(Ability.TideRush))
                    StartSwimDash(input);
                return;
            }

            if (st != MoveState.Air || plunging) return;

            if (input.JumpPressed && !m.InCoyoteTime)
            {
                // About to land: leave the press to the motor (it jumps again on touchdown).
                bool landing = (probe.Grounded && m.VerticalVelocity <= 0f) || (m.VerticalVelocity < 0f && GroundWithin(0.55f));
                if (!landing && Abilities.Has(Ability.WallKick) && !GroundWithin(0.4f) && FindWall(input, out Vector3 n, out Vector3 at))
                {
                    input.JumpPressed = false;
                    DoWallKick(n, at);
                }
                else if (!landing && Abilities.Has(Ability.EchoLeap) && _echoCharges > 0)
                {
                    input.JumpPressed = false;
                    DoEchoLeap(input);
                }
            }

            if (input.RollPressed && _dashCharge && _dashKind == DashKind.None && Abilities.Has(Ability.TempoDash))
            {
                input.RollPressed = false;
                StartAirDash(input);
            }
        }

        /// <summary>After each motor step: dash, wall-kick and glide velocity. Returns the velocity to move by.</summary>
        public Vector3 AfterMotorStep(MoveState before, Vector3 v)
        {
            if (_pc == null || _pc.Motor == null) return v;
            var m = _pc.Motor;
            var st = m.State;
            _gliding = false;

            // ---- dashes (air and swim)
            if (_dashKind != DashKind.None)
            {
                bool air = _dashKind == DashKind.Air;
                bool ok = air ? st == MoveState.Air : st == MoveState.Swimming;
                float dur = air ? dashDuration : tideRushDuration;
                _dashT += StepDt;
                if (!ok) _dashKind = DashKind.None;
                else if (_dashT >= dur)
                {
                    _dashKind = DashKind.None;
                    if (air)
                    {
                        // Out of the dash: keep a little run speed and start to fall.
                        Vector3 h = _dashDir * (m.Tuning.RunSpeed * 1.15f);
                        m.SetAirMotion(new Float2(h.x, h.z), 0f, false, true);
                        v = new Vector3(h.x, 0f, h.z);
                    }
                }
                else
                {
                    if (air)
                    {
                        Vector3 h = _dashDir * dashSpeed;
                        m.SetAirMotion(new Float2(h.x, h.z), 0f, false, true); // level flight
                        return new Vector3(h.x, 0f, h.z);
                    }
                    float u = _dashT / Mathf.Max(0.01f, dur);
                    float sp = Mathf.Lerp(tideRushSpeed, m.Tuning.SwimSpeed, u * u);
                    Vector3 hs = _dashDir * sp;
                    m.SetAirMotion(new Float2(hs.x, hs.z), 0f, false, false);
                    v.x = hs.x;
                    v.z = hs.z;
                    return v;
                }
            }

            if (st != MoveState.Air) { _kickLockT = 0f; return v; }

            // ---- wall kick: hold the push-off for a moment so the stick doesn't steer straight back into the wall
            if (_kickLockT > 0f)
            {
                _kickLockT -= StepDt;
                m.SetAirMotion(new Float2(_kickVel.x, _kickVel.z), m.VerticalVelocity, m.VerticalVelocity > 0f, false);
                m.SetHeading(Mathf.Atan2(_kickVel.x, _kickVel.z));
                v.x = _kickVel.x;
                v.z = _kickVel.z;
                return v;
            }

            // ---- glide: hold Jump while falling
            bool plunging = _sword != null && _sword.IsPlunging;
            if (_jumpHeld && !plunging && m.VerticalVelocity < 0f && m.StateTime > glideMinAirTime &&
                Abilities.Has(Ability.CloakGlide) && !_pc.IsClimbing)
            {
                float vy = m.VerticalVelocity;
                if (vy < -glideFallSpeed) vy = Mathf.MoveTowards(vy, -glideFallSpeed, 60f * StepDt);
                // resetFallHeight: a glide always ends in a soft landing.
                m.SetAirMotion(m.AirVelocity, vy, false, true);
                v.y = vy;
                _gliding = true;
            }
            return v;
        }

        // ============================================================ the moves

        private void DoEchoLeap(LocomotionInput input)
        {
            var m = _pc.Motor;
            Float2 h = m.AirVelocity;
            // Leaping out of a dash keeps its direction, not its full speed.
            if (_dashKind == DashKind.Air && h.Length > m.Tuning.RunSpeed * 1.2f) h = h.Normalized * (m.Tuning.RunSpeed * 1.2f);
            float stick = input.Move.Length;
            if (stick > 0.2f)
            {
                // The second jump can change direction (mostly toward the stick).
                Float2 want = input.Move.Normalized;
                Float2 cur = h.Length > 0.05f ? h.Normalized : want;
                Float2 dir = (cur * 0.3f + want * 0.7f).Normalized;
                if (dir.LengthSquared < 0.01f) dir = want;
                float sp = Mathf.Max(h.Length, m.Tuning.RunSpeed * Mathf.Clamp01(stick) * 0.9f);
                h = dir * sp;
                m.SetHeading(want.Heading);
            }
            m.SetAirMotion(h, echoLeapSpeed, true, true);
            _echoCharges--;
            _dashKind = DashKind.None; // a leap out of a dash ends the dash

            // A ring of music under his feet, a note of the Helix, and a somersault.
            Vector3 feet = transform.position;
            Base note = Bases.All[_noteIndex++ % Bases.All.Length];
            var rgb = Bases.Color(note);
            var c = new Color(rgb.r, rgb.g, rgb.b);
            GameFX.Ring(feet - Vector3.up * 0.15f, c, 3.4f, 28, 0.3f);
            GameFX.Notes(feet, c, 7);
            GameAudio.PlayNote(note, 0.75f);
            GameAudio.Play(GameAudio.Sfx.Jump, feet, 0.7f, 1.22f);
            if (_pv != null) { _pv.Stretch(); _pv.Roll(0.42f); }
            Rumble.Play(0.1f, 0.3f, 0.08f);
        }

        private void DoWallKick(Vector3 n, Vector3 at)
        {
            var m = _pc.Motor;
            _kickVel = n * wallKickOut;
            _kickLockT = 0.2f;
            _lastKickNormal = n;
            m.SetHeading(Mathf.Atan2(n.x, n.z));
            m.SetAirMotion(new Float2(_kickVel.x, _kickVel.z), wallKickUp, true, true);
            // A kick off the wall refills the air moves (chain wall kicks, or kick then leap).
            _echoCharges = 1;
            _dashCharge = true;
            _dashKind = DashKind.None;

            GameFX.Dust(at, 6, 0.26f, 0.8f);
            GameFX.Sparks(at, at - n, Gold, 8, 3f);
            GameAudio.Play(GameAudio.Sfx.Climb, at, 0.75f, 1.05f);
            GameAudio.Play(GameAudio.Sfx.Jump, transform.position, 0.6f, 1.05f);
            if (_pv != null) { _pv.Stretch(); _pv.ShowMovePose(PlayerVisual.MovePose.WallKick, 0.28f); }
            var cam = ThirdPersonCamera.Instance;
            if (cam != null) cam.Shake(0.05f);
            Rumble.Play(0.25f, 0.3f, 0.1f);
        }

        private void StartAirDash(LocomotionInput input)
        {
            var m = _pc.Motor;
            Vector3 dir = new Vector3(input.Move.X, 0f, input.Move.Y);
            if (dir.sqrMagnitude < 0.04f) dir = new Vector3(Mathf.Sin(m.Heading), 0f, Mathf.Cos(m.Heading));
            dir.Normalize();
            _dashDir = dir;
            _dashKind = DashKind.Air;
            _dashT = 0f;
            _dashCharge = false;
            _dashFxT = 0f;
            m.SetHeading(Mathf.Atan2(dir.x, dir.z));
            _pc.GrantDodgeInvincibility(dashInvincibility);

            Vector3 p = transform.position;
            GameFX.Ring(p + Vector3.up * 0.5f, Gold, 5f, 22, 0.28f);
            GameAudio.Play(GameAudio.Sfx.Roll, p, 0.8f, 1.35f);
            GameAudio.PlayNote(Base.T, 0.55f);
            if (_pv != null) _pv.ShowMovePose(PlayerVisual.MovePose.Dash, dashDuration + 0.08f);
            var cam = ThirdPersonCamera.Instance;
            if (cam != null) cam.FovKick(7f);
            Rumble.Play(0.3f, 0.5f, 0.12f);
        }

        private void DoRollingLeap()
        {
            var m = _pc.Motor;
            float sp = Mathf.Max(m.Speed, m.Tuning.RunSpeed) * leapForwardScale;
            Float2 h = Float2.FromHeading(m.Heading) * sp;
            m.ApplyKnockback(h, leapUp);               // out of the roll, into the air
            m.SetAirMotion(h, leapUp, false, true);    // (also closes the coyote window)
            _echoCharges = 1;
            _dashCharge = true;

            Vector3 p = transform.position;
            GameFX.Dust(p, 9, 0.34f, 1.7f);
            GameAudio.Play(GameAudio.Sfx.Jump, p, 0.95f, 0.9f);
            GameAudio.Voice(GameAudio.VoiceLine.Jump, 0.6f);
            if (_pv != null)
            {
                _pv.Roll(0f); // stop the roll's somersault mid-turn
                _pv.Stretch();
                _pv.ShowMovePose(PlayerVisual.MovePose.LongJump, 0.5f);
            }
            var cam = ThirdPersonCamera.Instance;
            if (cam != null) cam.FovKick(5f);
        }

        private void StartSwimDash(LocomotionInput input)
        {
            var m = _pc.Motor;
            Vector3 dir = new Vector3(input.Move.X, 0f, input.Move.Y);
            if (dir.sqrMagnitude < 0.04f) dir = new Vector3(Mathf.Sin(m.Heading), 0f, Mathf.Cos(m.Heading));
            dir.Normalize();
            _dashDir = dir;
            _dashKind = DashKind.Swim;
            _dashT = 0f;
            _swimDashQueuedUntil = 0f;
            _swimCooldownUntil = Time.time + tideRushCooldown;
            m.SetHeading(Mathf.Atan2(dir.x, dir.z));
            TideRushFx(transform.position + Vector3.up * 0.9f, dir);
        }

        private void TideRushFx(Vector3 at, Vector3 dir)
        {
            GameAudio.Play(GameAudio.Sfx.Splash, at, 0.55f, 1.45f);
            GameAudio.PlayNote(Base.C, 0.5f);
            GameFX.Sparks(at, at + dir, WaterTeal, 12, 4f); // flung backwards, away from the way he surges
            GameFX.Notes(at, WaterTeal, 5);
            if (_pv != null) _pv.ShowMovePose(PlayerVisual.MovePose.SwimDash, 0.45f);
            var cam = ThirdPersonCamera.Instance;
            if (cam != null) cam.FovKick(5f);
            Rumble.Play(0.15f, 0.35f, 0.12f);
        }

        // ============================================================ probes

        /// <summary>Ground (not Asa himself) within <paramref name="dist"/> metres below the feet.</summary>
        private bool GroundWithin(float dist)
        {
            Vector3 o = transform.position + Vector3.up * 0.15f;
            int n = Physics.RaycastNonAlloc(o, Vector3.down, _hits, dist + 0.15f, _pc.groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var col = _hits[i].collider;
                if (col != null && !col.transform.IsChildOf(transform)) return true;
            }
            return false;
        }

        /// <summary>A steep wall within reach (ahead, toward the stick, or the way he is flying) to kick off.</summary>
        private bool FindWall(LocomotionInput input, out Vector3 normal, out Vector3 point)
        {
            normal = point = Vector3.zero;
            var m = _pc.Motor;
            Vector3 feet = transform.position;
            float reach = (_pc.Controller != null ? _pc.Controller.radius : 0.35f) + wallReach;
            for (int d = 0; d < 3; d++)
            {
                Vector3 dir = d == 0 ? new Vector3(Mathf.Sin(m.Heading), 0f, Mathf.Cos(m.Heading))
                            : d == 1 ? new Vector3(input.Move.X, 0f, input.Move.Y)
                            : new Vector3(m.AirVelocity.X, 0f, m.AirVelocity.Y);
                if (dir.sqrMagnitude < 0.04f) continue;
                dir.Normalize();
                for (int k = 0; k < 2; k++)
                {
                    Vector3 o = feet + Vector3.up * (k == 0 ? 0.95f : 0.45f);
                    int n = Physics.RaycastNonAlloc(o, dir, _hits, reach, _pc.groundMask, QueryTriggerInteraction.Ignore);
                    float best = float.MaxValue;
                    int bi = -1;
                    for (int i = 0; i < n; i++)
                    {
                        var col = _hits[i].collider;
                        if (col == null || col.transform.IsChildOf(transform)) continue;
                        if (_hits[i].distance < best) { best = _hits[i].distance; bi = i; }
                    }
                    if (bi < 0) continue;
                    var hit = _hits[bi];
                    if (Mathf.Abs(hit.normal.y) > 0.45f) continue;              // a slope or a ceiling, not a wall
                    if (hit.collider.attachedRigidbody != null) continue;         // boats, crates, moving things
                    if (hit.collider.GetComponentInParent<Villager>() != null || hit.collider.GetComponentInParent<CastPresence>() != null) continue;
                    Vector3 wn = hit.normal;
                    wn.y = 0f;
                    if (wn.sqrMagnitude < 1e-4f) continue;
                    wn.Normalize();
                    if (Vector3.Dot(wn, -dir) < 0.35f) continue;
                    // Not the same wall twice in a row (no climbing one wall forever); two facing walls are fine.
                    if (_lastKickNormal != Vector3.zero && Vector3.Dot(wn, _lastKickNormal) > 0.8f) continue;
                    normal = wn;
                    point = hit.point;
                    return true;
                }
            }
            return false;
        }

        // ============================================================ per frame

        private void Update()
        {
            Fetch();
            if (_pc == null) return;
            float dt = Time.deltaTime;
            var raw = GameInput.Current;
            bool canAct = !_pc.InputLocked && !HUD.IsMenuOpen && !raw.HelixHeld && !TitleScreen.Active;

            // Tide Rush: Attack while swimming (the staff is on his back in the water, so Attack is free).
            if (canAct && raw.AttackPressed && (GameInput.CursorLocked || raw.UsingGamepad) && Abilities.Has(Ability.TideRush))
                _swimDashQueuedUntil = Time.time + 0.15f;
            if (UnderwaterZone.DiverActive && !_pc.enabled && Time.time < _swimDashQueuedUntil && Time.time >= _swimCooldownUntil)
            {
                // The Moralith's deep: the zone moves Asa, so the burst goes through its hook.
                Vector3 dir = _pc.visual != null ? _pc.visual.forward : transform.forward;
                if (UnderwaterZone.Instance != null && UnderwaterZone.Instance.Surge(dir * tideRushUnderwater))
                {
                    _swimDashQueuedUntil = 0f;
                    _swimCooldownUntil = Time.time + tideRushCooldown;
                    TideRushFx(transform.position + Vector3.up * 0.9f, dir);
                }
            }

            // Glide and dash visuals (the motor hooks run inside PlayerController's update).
            bool airborne = _pc.enabled && !_pc.IsOnBoat && _pc.Motor != null && _pc.Motor.State == MoveState.Air;
            if (!airborne) { _gliding = false; if (_dashKind == DashKind.Air) _dashKind = DashKind.None; }
            if (_gliding)
            {
                if (_pv != null) _pv.ShowMovePose(PlayerVisual.MovePose.Glide, 0.12f);
                if (!_wasGliding) GameAudio.Play(GameAudio.Sfx.SailUp, transform.position, 0.35f, 1.45f);
                _glideFxT -= dt;
                if (_glideFxT <= 0f)
                {
                    _glideFxT = 0.14f;
                    GameFX.Notes(transform.position + Vector3.up * 1.2f, new Color(0.85f, 0.95f, 1f), 1);
                }
            }
            _wasGliding = _gliding;
            if (_dashKind == DashKind.Air)
            {
                _dashFxT -= dt;
                if (_dashFxT <= 0f)
                {
                    _dashFxT = 0.035f;
                    GameFX.Notes(transform.position + Vector3.up * 0.8f, Gold, 1);
                }
            }

            UpdateLessons();

            if (_cardT >= 0f && !HUD.IsMenuOpen)
            {
                _cardT += Time.unscaledDeltaTime;
                if (_cardT > CardSeconds) _cardT = -1f;
            }
        }

        // ============================================================ teaching

        private sealed class Lesson
        {
            public Ability Ability;
            public string StoryId;      // StoryNpc id (villagers)
            public string NameContains; // display name fallback (and cast members)
            public Func<bool> Ready;
            public string[] Lines;
        }

        private readonly List<Lesson> _lessons = new List<Lesson>();
        private int _lastInteractFrame = -100;
        private bool _watching, _watchByPlayer, _teaching;
        private object _watchOwner;
        private Lesson _pending;
        private object _pendingOwner;
        private float _pendingAt, _pendingGiveUp;

        private void BuildLessons()
        {
            _lessons.Clear();
            _lessons.Add(new Lesson
            {
                Ability = Ability.EchoLeap, StoryId = "pip", NameContains = "Pip",
                Ready = () => StoryFlag("ch1:tower-done"), // after racing him up the lookout tower
                Lines = new[]
                {
                    "Hey, Asa! Wanna know my secret? I figured it out up the tower, listening to the wind go round and round.",
                    "When you jump, the air hums. Mmmmmm. Hear it? If you jump again right on the hum, you bounce off it! Like a step made of music!",
                    "Press {jump} again while you're already in the air. BOING! Grandpa says it's impossible. Grandpa can't hear the air.",
                },
            });
            _lessons.Add(new Lesson
            {
                Ability = Ability.RollingLeap, StoryId = "marigold", NameContains = "Marigold",
                Ready = () => StoryFlag("ch1:salt-done"), // after the sea-salt errand
                Lines = new[]
                {
                    "Oh, and Asa - before you dash off. You're forever tumbling about like a dropped loaf, aren't you?",
                    "When I was a girl I won the harbour-gap race three summers running. The trick is to roll, then spring up out of the roll before it's done.",
                    "Roll with {hop}, and press {jump} while you're still tumbling. You'll fly twice as far. And don't tell Teodor - he still thinks he won.",
                },
            });
            _lessons.Add(new Lesson
            {
                Ability = Ability.WallKick, StoryId = "teodor", NameContains = "Teodor",
                Ready = () => StoryFlag("ch1:stage-2"), // after his training is finished
                Lines = new[]
                {
                    "Hold on, Asa. There's one thing I didn't show you in the ring.",
                    "When I was your age the cliffs of this island were my training ground. A wall's only a floor that's standing up. Use it.",
                    "Jump at a wall or a cliff face, and the moment your feet touch it, press {jump} again. Kick off - and kick between two walls to climb higher.",
                },
            });
            _lessons.Add(new Lesson
            {
                Ability = Ability.TempoDash, StoryId = "tamsin", NameContains = "Tamsin",
                Ready = () => true, // the crew only come ashore once the Refrain has docked
                Lines = new[]
                {
                    "Hold up, little drummer. You've got rhythm in those feet - I saw you hop off the jetty. Want a sailor's trick?",
                    "When the deck lurches under you, you don't fall. You hit the beat and move. Ba-DUM! Quick as that.",
                    "In mid-air, press {hop} and dash forward on the beat. Nothing can lay a finger on you mid-dash - the drum keeps you safe.",
                },
            });
            _lessons.Add(new Lesson
            {
                Ability = Ability.CloakGlide, StoryId = "wick", NameContains = "Wick",
                Ready = () => true,
                Lines = new[]
                {
                    "Psst. That cloak of yours. Saw it flap in the wind when you came down the dock. Good cloth, that.",
                    "I fall out of the crow's nest twice a week. Never hurt myself once. Know why? I spread my coat and the wind catches me, soft as a gull.",
                    "Next time you're falling, hold {jump} and spread that cloak. You'll float down like a feather. Just... don't tell the Captain about the crow's nest.",
                },
            });
            _lessons.Add(new Lesson
            {
                Ability = Ability.TideRush, StoryId = null, NameContains = "Sea Elder",
                Ready = () => true,
                Lines = new[]
                {
                    "Hrrmm. And you, little one... you swim like a pebble. All splash, no current.",
                    "The tide does not push. It gathers... and then it rushes. Let the old sea teach your limbs its breath.",
                    "When you swim, press {attack} and surge forward with the tide. On the waves or in the deep, the water will carry you.",
                },
            });
        }

        /// <summary>A Chapter One save flag ("ch1:tower-done"); true when there is no chapter in this scene.</summary>
        private static bool StoryFlag(string id)
        {
            if (ChapterOne.Instance == null) return true;
            var all = WorldFlags.All;
            for (int i = 0; i < all.Count; i++)
            {
                var f = all[i];
                if (f != null && f.FlagId == id) return f.FlagSet;
            }
            return true;
        }

        /// <summary>The lesson this talker (a Villager or CastPresence) can teach right now, or null.</summary>
        private Lesson LessonFor(object owner)
        {
            string id = null, display = null;
            if (owner is Villager v && v != null)
            {
                display = v.displayName;
                var npc = v.GetComponent<StoryNpc>();
                if (npc != null) id = npc.storyId;
            }
            else if (owner is CastPresence c && c != null) display = c.displayName;
            else return null;

            foreach (var l in _lessons)
            {
                if (Abilities.Has(l.Ability)) continue;
                bool match = (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(l.StoryId) && id == l.StoryId) ||
                             (string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(display) &&
                              display.IndexOf(l.NameContains, StringComparison.OrdinalIgnoreCase) >= 0);
                if (!match) continue;
                return l.Ready == null || l.Ready() ? l : null;
            }
            return null;
        }

        private void UpdateLessons()
        {
            if (GameInput.Current.InteractPressed) _lastInteractFrame = Time.frameCount;
            bool open = DialogueBox.IsOpen;
            if (open)
            {
                object owner = DialogueBox.Owner;
                if (!_watching || !ReferenceEquals(owner, _watchOwner))
                {
                    _watching = true;
                    _watchOwner = owner;
                    // Only talks Asa started himself (Interact), not cutscene or story lines.
                    _watchByPlayer = !_teaching && Time.frameCount - _lastInteractFrame <= 2;
                }
                if (!_teaching) _pending = null; // something else is talking: try again next conversation
            }
            else if (_watching)
            {
                _watching = false;
                if (_watchByPlayer && !_teaching && _watchOwner != null)
                {
                    var l = LessonFor(_watchOwner);
                    if (l != null)
                    {
                        _pending = l;
                        _pendingOwner = _watchOwner;
                        _pendingAt = Time.unscaledTime + 0.3f;
                        _pendingGiveUp = Time.unscaledTime + 4f;
                    }
                }
                _watchOwner = null;
            }

            if (_pending != null && !open && Time.unscaledTime >= _pendingAt)
            {
                if (Time.unscaledTime > _pendingGiveUp) { _pending = null; _pendingOwner = null; return; }
                TryStartLesson();
            }
        }

        private void TryStartLesson()
        {
            var lesson = _pending;
            var comp = _pendingOwner as Component;
            if (lesson == null || comp == null || !comp.gameObject.activeInHierarchy || Abilities.Has(lesson.Ability)) { _pending = null; return; }
            // Wait while the story is busy (a cutscene, a menu, Asa locked by something else).
            if (_pc.InputLocked || HUD.IsMenuOpen || HUD.Hidden || TitleScreen.Active || DialogueBox.IsOpen) return;
            var cam = ThirdPersonCamera.Instance;
            if (cam != null && cam.InCinematic) return;
            if (_pc.IsOnBoat || _pc.IsClimbing) return;
            Vector3 d = comp.transform.position - _pc.transform.position;
            if (d.magnitude > 9f) { _pending = null; return; } // walked off
            if (lesson.Ready != null && !lesson.Ready()) { _pending = null; return; }

            string teacher;
            bool opened;
            Action done = () =>
            {
                _teaching = false;
                Abilities.Learn(lesson.Ability, CardTeacherName(comp));
            };
            _teaching = true;
            if (comp is Villager v)
            {
                teacher = v.displayName;
                var npc = v.GetComponent<StoryNpc>();
                // StoryNpc.Say marks it as a scripted talk, so the story doesn't treat it as another conversation.
                opened = npc != null ? npc.Say(lesson.Lines, done) : DialogueBox.Open(v.displayName, lesson.Lines, v.nameColor, v, v.voicePitch, done);
            }
            else if (comp is CastPresence c)
            {
                teacher = c.displayName;
                opened = DialogueBox.Open(c.displayName, lesson.Lines, c.nameColor, c, c.voicePitch, done);
            }
            else { teacher = null; opened = false; }

            _pending = null;
            _pendingOwner = null;
            if (!opened) { _teaching = false; return; }
            if (_pv != null && teacher != null) _pv.LookAt(comp.transform, 4f);
        }

        private static string CardTeacherName(Component comp)
        {
            if (comp is Villager v && v != null) return v.displayName;
            if (comp is CastPresence c && c != null) return c.displayName;
            return "";
        }

        // ============================================================ "New move learned!" card

        /// <summary>Shows the learned-move card with its fanfare (called by <see cref="Abilities.Learn"/>).</summary>
        public void ShowLearnedCard(Ability a, string teacher)
        {
            _cardAbility = a;
            _cardTeacher = teacher ?? "";
            _cardT = 0f;
            Vector3 p = transform.position;
            GameAudio.Play(GameAudio.Sfx.SongLearned, p);
            GameFX.Ring(p, Gold, 6f, 48, 0.32f);
            GameFX.ColourBurst(p + Vector3.up * 1.2f, GameFX.HelixPalette(), 28);
            if (_pv != null) _pv.Emote(PlayerVisual.FaceMouth.OpenSmile, 2.2f, 0.6f, 0f, 1.15f);
            Rumble.Play(0.2f, 0.4f, 0.25f);
        }

        private void EnsureStyles()
        {
            if (_cardTitle != null) return;
            _cardTitle = CelticStyle.NewStyle(CelticFont.HeadingBold, TextAnchor.MiddleCenter);
            _cardName = CelticStyle.NewStyle(CelticFont.Title, TextAnchor.MiddleCenter);
            _cardBody = CelticStyle.NewStyle(CelticFont.Body, TextAnchor.UpperCenter, wrap: true);
            _cardSmall = CelticStyle.NewStyle(CelticFont.Italic, TextAnchor.MiddleCenter);
            _badge = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow };
        }

        private void OnGUI()
        {
            if (TitleScreen.Active || HUD.Hidden || HUD.IsMenuOpen) return;
            EnsureStyles();
            DrawTeacherBadges();
            if (_cardT >= 0f) DrawCard();
        }

        private void DrawCard()
        {
            float s = Screen.height / 1080f;
            float ts = GameSettings.TextScale;
            float tsSoft = Mathf.Lerp(1f, ts, 0.6f);
            _cardTitle.fontSize = CelticStyle.FontPx(CelticFont.HeadingBold, 21f * s * tsSoft, 10);
            _cardName.fontSize = CelticStyle.FontPx(CelticFont.Title, 44f * s * tsSoft, 14);
            _cardBody.fontSize = CelticStyle.FontPx(CelticFont.Body, 26f * s * ts, 11);
            _cardSmall.fontSize = CelticStyle.FontPx(CelticFont.Italic, 22f * s * tsSoft, 10);

            // Pop in from above, fade out at the end.
            float inU = Mathf.Clamp01(_cardT / 0.35f);
            float pop = 1f - (1f - inU) * (1f - inU) * (1f - inU);
            float alpha = Mathf.Clamp01((CardSeconds - _cardT) / 0.6f) * Mathf.Clamp01(_cardT / 0.15f);

            float w = Mathf.Min(760f * s * Mathf.Lerp(1f, ts, 0.5f), Screen.width - 48f * s);
            string body = Abilities.HowTo(_cardAbility);
            float bodyH = _cardBody.CalcHeight(CelticStyle.Temp(body), w - 80f * s);
            float h = 76f * s + 56f * s * tsSoft + 30f * s * tsSoft + bodyH + 44f * s;
            float x = (Screen.width - w) * 0.5f;
            float y = Mathf.Lerp(-h - 20f * s, 96f * s, pop);
            var box = new Rect(x, y, w, h);

            // A knotwork panel with the four Helix colours set as jewels in its top border.
            float band = 16f * s;
            CelticStyle.Panel(box, s, 0.96f * alpha, 1f, band);
            var pal = GameFX.HelixPalette();
            float stripeW = (box.width - 200f * s) / pal.Length;
            float jd = band * 1.1f;
            for (int i = 0; i < pal.Length; i++)
            {
                var c = pal[i];
                var jr = new Rect(box.x + 100f * s + (i + 0.5f) * stripeW - jd * 0.5f, box.y + band * 0.5f - jd * 0.5f, jd, jd);
                PromptDraw.Round(CelticStyle.Expand(jr, 2.5f * s), new Color(0.06f, 0.04f, 0.03f, 0.9f * alpha), jd * 0.5f + 2.5f * s);
                PromptDraw.Round(CelticStyle.Expand(jr, 1.2f * s), new Color(Gold.r, Gold.g, Gold.b, alpha), jd * 0.5f + 1.2f * s);
                PromptDraw.Round(jr, new Color(c.r, c.g, c.b, alpha), jd * 0.5f);
                PromptDraw.Round(new Rect(jr.x + jd * 0.2f, jr.y + jd * 0.15f, jd * 0.32f, jd * 0.32f), new Color(1f, 1f, 1f, 0.65f * alpha), jd * 0.16f);
            }

            // "NEW MOVE LEARNED!" on a gold ribbon.
            string title = "NEW MOVE LEARNED!";
            Vector2 ts2 = _cardTitle.CalcSize(CelticStyle.Temp(title));
            float th = 42f * s * tsSoft, tail = CelticStyle.RibbonTail(th);
            var tag = new Rect(box.center.x - (ts2.x + 2f * tail + 24f * s) * 0.5f, box.y + 30f * s, ts2.x + 2f * tail + 24f * s, th);
            CelticStyle.Ribbon(tag, alpha);
            CelticStyle.InkText(new Rect(tag.x, tag.y - 1f * s, tag.width, tag.height), title, _cardTitle, new Color(0.22f, 0.12f, 0.05f, alpha), Mathf.Max(1f, 1.2f * s));

            float cy = tag.yMax + 8f * s;
            var nameR = new Rect(box.x, cy, box.width, 56f * s * tsSoft);
            string moveName = Abilities.DisplayName(_cardAbility);
            CelticStyle.FitWidth(_cardName, moveName, box.width - 60f * s, 12);
            CelticStyle.TitleText(nameR, moveName, _cardName, s, alpha, 2f * s);
            cy = nameR.yMax;

            if (!string.IsNullOrEmpty(_cardTeacher))
            {
                _cardSmall.normal.textColor = new Color(0.78f, 0.88f, 1f, 0.92f * alpha);
                GUI.Label(new Rect(box.x, cy, box.width, 30f * s * tsSoft), "Taught by " + _cardTeacher, _cardSmall);
            }
            cy += 30f * s * tsSoft + 6f * s;

            _cardBody.normal.textColor = new Color(1f, 0.97f, 0.90f, alpha);
            GUI.Label(new Rect(box.x + 40f * s, cy, box.width - 80f * s, bodyH + 4f * s), body, _cardBody);
        }

        // ---- a note badge over teachers who have a lesson waiting

        private readonly List<Component> _badgeTargets = new List<Component>();
        private float _nextBadgeScan;

        private void DrawTeacherBadges()
        {
            if (DialogueBox.IsOpen || ChapterOne.CutscenePlaying) return;
            var cam = Camera.main;
            if (cam == null) return;

            if (Time.unscaledTime >= _nextBadgeScan)
            {
                _nextBadgeScan = Time.unscaledTime + 0.5f;
                _badgeTargets.Clear();
                foreach (var v in Villager.All)
                    if (v != null && v.isActiveAndEnabled && LessonFor(v) != null) _badgeTargets.Add(v);
                foreach (var c in CastPresence.All)
                    if (c != null && c.isActiveAndEnabled && c.talkable && c.IsPresent && LessonFor(c) != null) _badgeTargets.Add(c);
            }

            float s = Screen.height / 1080f;
            foreach (var t in _badgeTargets)
            {
                if (t == null) continue;
                var npc = t.GetComponent<StoryNpc>();
                if (npc != null && npc.HasNews) continue; // the story's "!" comes first
                Vector3 world = t.transform.position + Vector3.up * BadgeHeight(t, npc);
                float dist = Vector3.Distance(cam.transform.position, world);
                if (dist > 32f) continue;
                Vector3 sp = cam.WorldToScreenPoint(world);
                if (sp.z <= 0.1f) continue;
                float bob = Mathf.Sin(Time.unscaledTime * 3.2f) * 4f * s;
                float size = Mathf.Lerp(40f, 24f, Mathf.InverseLerp(4f, 30f, dist)) * s;
                var r = new Rect(sp.x - size * 0.5f, Screen.height - sp.y - size + bob, size, size);
                // A sea-glass medallion in a gold rim, with a soft glow.
                CelticStyle.Tex(CelticStyle.Expand(r, size * 0.35f), CelticStyle.GlowTexture, new Color(0.45f, 0.9f, 0.95f, 0.35f));
                PromptDraw.Round(new Rect(r.x - 4f * s, r.y - 4f * s, r.width + 8f * s, r.height + 8f * s), new Color(0.06f, 0.04f, 0.03f, 0.85f), size * 0.5f + 4f * s);
                PromptDraw.Round(new Rect(r.x - 2.5f * s, r.y - 2.5f * s, r.width + 5f * s, r.height + 5f * s), CelticStyle.Gold, size * 0.5f + 2.5f * s);
                PromptDraw.Round(r, new Color(0.30f, 0.78f, 0.86f, 0.97f), size * 0.5f);
                PromptDraw.Round(new Rect(r.x + size * 0.18f, r.y + size * 0.12f, size * 0.3f, size * 0.3f), new Color(1f, 1f, 1f, 0.5f), size * 0.15f);
                _badge.fontSize = Mathf.Max(10, Mathf.RoundToInt(size * 0.66f));
                _badge.normal.textColor = new Color(0.04f, 0.12f, 0.17f);
                GUI.Label(r, "♪", _badge);
            }
        }

        private static float BadgeHeight(Component t, StoryNpc npc)
        {
            if (npc != null && npc.markerHeight > 0f) return npc.markerHeight;
            var cap = t.GetComponent<CapsuleCollider>();
            if (cap != null) return (cap.center.y + cap.height * 0.5f) * t.transform.lossyScale.y + 0.4f;
            return 2.2f;
        }
    }
}
