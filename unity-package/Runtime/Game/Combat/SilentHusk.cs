using System.Collections;
using System.Collections.Generic;
using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// First enemy type: a creature whose song was stolen, now a grey hollow husk.
    /// Behaviour follows the reference grunt pattern (see docs/reference 20-combat-and-ai):
    /// notices you with a surprised pause, circles at a ring distance, rolls to attack on a
    /// timer, telegraphs with a parry window, and blocks a cut it has been hit by twice.
    /// Polish: it calls out to idle husks nearby when it spots Asa, sometimes feints (rears back,
    /// no parry prompt, then cancels) and sometimes dodge-steps away from a swing.
    ///
    /// Shield variant (<see cref="shielded"/>): carries a driftwood shield that blocks frontal hits
    /// unless the hit is a finisher or lands Perfect on the beat. It attacks with a shield bash; parrying
    /// the bash knocks the shield arm wide open for <see cref="shieldOpenTime"/> seconds. It turns
    /// slowly, so strafing round to its side or back gets hits in. Freed, it drops the shield.
    ///
    /// When beaten it is not destroyed: its song returns and it becomes a friendly creature.
    /// </summary>
    public sealed class SilentHusk : MonoBehaviour, IHittable, IEnemyStatus, IParryable
    {
        private static readonly List<SilentHusk> All = new List<SilentHusk>();

        public enum State { Idle, Surprised, Circle, WindUp, Strike, Recover, Stagger, Freed, Dodge }

        [Header("Stats (reference grunt: HP 5)")]
        public int hitPoints = 5;
        public int attackDamage = 2;  // quarter hearts
        [Header("Perception")]
        public float sightRange = 11f;
        [Range(10f, 360f)] public float sightAngle = 150f;
        [Tooltip("Idle husks within this radius are alerted when this one spots Asa.")]
        public float callOutRadius = 10f;
        [Header("Combat")]
        public float ringDistance = 2.6f;
        public float moveSpeed = 2.4f;
        [Tooltip("Seconds between attack rolls. Ref: every 35 frames (~1.2 s).")]
        public float attackRollInterval = 1.2f;
        [Range(0f, 1f)] public float attackChance = 0.5f;
        public float windUpTime = 0.7f;
        public float strikeTime = 0.25f;
        public float recoverTime = 0.6f;
        public float strikeReach = 2.9f;
        [Tooltip("Parry window, relative to wind-up start (seconds).")]
        public float parryStart = 0.35f;
        public float parryEnd = 0.7f;
        [Header("Tricks")]
        [Tooltip("Chance that an attack is a feint: it rears back (no parry prompt) and cancels.")]
        [Range(0f, 1f)] public float feintChance = 0.2f;
        [Tooltip("Chance to dodge-step away when Asa starts a swing nearby while it circles.")]
        [Range(0f, 1f)] public float dodgeChance = 0.2f;
        [Header("Shield variant")]
        public bool shielded;
        [Tooltip("The shield visual (child of the body). Dropped when freed.")]
        public Transform shield;
        [Tooltip("Total frontal arc the shield covers (degrees).")]
        [Range(30f, 240f)] public float shieldArc = 120f;
        [Tooltip("Seconds the shield arm stays knocked open after a parried bash.")]
        public float shieldOpenTime = 1.5f;
        [Tooltip("Max turn speed while circling (degrees/s), so Asa can strafe round it.")]
        public float shieldTurnSpeed = 95f;

        public Renderer[] bodyRenderers = new Renderer[0];
        [Tooltip("Root of the visual body (animated for telegraphs).")]
        public Transform body;

        public State Current { get; private set; } = State.Idle;

        private float _stateTime;
        private float _nextRoll;
        private int _hp;
        private int _circleDir = 1;
        private readonly Dictionary<int, int> _hitsByCut = new Dictionary<int, int>();
        private CombatTuning _tuning = new CombatTuning();
        private MaterialPropertyBlock _mpb;
        private static readonly int SatId = Shader.PropertyToID("_Saturation");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly Color EyeIdle = new Color(1f, 0.95f, 0.8f);
        private static float _shieldHintAt;
        private float _flash;
        private Vector3 _home;
        private float _hurtAt = -99f;
        private float _eyeGlow;
        private readonly List<Renderer> _eyes = new List<Renderer>();
        private readonly List<Vector3> _eyeScale = new List<Vector3>();
        private LockOnTarget _lock;
        private HitReaction _react;

        // Tricks
        private bool _feint;
        private float _alertAt = -1f;
        private float _engagedUntil;
        private int _seenSwing;
        private Vector3 _dodgeDir;
        private float _staggerTime = 0.8f;
        private static SwordController _sword;

        // Shield
        private float _guardOpenUntil = -99f;
        private bool _shieldDropped;
        private Vector3 _shieldRestPos;
        private Quaternion _shieldRestRot = Quaternion.identity;

        // ---- IEnemyStatus (HUD health bars)
        public string DisplayName => shielded ? "Shield Husk" : "Silent Husk";
        public float Health01 => Mathf.Clamp01(_hp / (float)Mathf.Max(1, hitPoints));
        public bool IsBoss => false;
        public bool ShowBar => Current != State.Freed && _hp < hitPoints && (Current != State.Idle || Time.time - _hurtAt < 3f);
        public Vector3 BarPosition => transform.position + Vector3.up * 2.25f;
        /// <summary>True while this husk holds the attack token (or is mid-attack).</summary>
        public bool Attacking => Current == State.WindUp || Current == State.Strike || Current == State.Recover;
        /// <summary>Shield variant: true while the shield guards its front.</summary>
        public bool GuardUp => shielded && !_shieldDropped && Current != State.Freed && Time.time >= _guardOpenUntil;

        private void Awake()
        {
            _hp = hitPoints;
            _mpb = new MaterialPropertyBlock();
            _home = transform.position;
            _lock = GetComponent<LockOnTarget>();
            foreach (var r in bodyRenderers)
                if (r != null && r.name == "Glint") { _eyes.Add(r); _eyeScale.Add(r.transform.localScale); }
            if (shield != null) { _shieldRestPos = shield.localPosition; _shieldRestRot = shield.localRotation; }
            SetSaturation(0.05f);
            // Light: knocked back with a hop (the shield husk is a bit heavier).
            _react = new HitReaction(transform, bodyRenderers, shielded ? 0.7f : 1f, true);
        }

        private void OnEnable() { All.Add(this); EnemyRegistry.Register(this); }
        private void OnDisable() { All.Remove(this); EnemyRegistry.Unregister(this); AttackTokens.Forget(this); }

        // ---- IParryable
        public Vector3 ParryPosition => transform.position;
        public bool CanParry => Current == State.WindUp && !_feint && new ParryWindow(parryStart, parryEnd).Accepts(_stateTime, _tuning, false);
        /// <summary>True while the parry prompt should show (for the HUD). Never during a feint: the prompt means it's real.</summary>
        public bool ParryPromptVisible => Current == State.WindUp && !_feint && new ParryWindow(parryStart, parryEnd).PromptVisible(_stateTime, _tuning);

        public bool TryParry(bool onBeat)
        {
            if (Current != State.WindUp || _feint) return false;
            if (!new ParryWindow(parryStart, parryEnd).Accepts(_stateTime, _tuning, onBeat)) return false;
            if (shielded && !_shieldDropped)
            {
                // The bash is turned aside: the shield arm flies wide open.
                _guardOpenUntil = Time.time + shieldOpenTime;
                Enter(State.Stagger);
                _staggerTime = shieldOpenTime;
                if (shield != null)
                    GameFX.Sparks(shield.position, PlayerController.Instance != null ? PlayerController.Instance.transform.position : transform.position - transform.forward,
                        new Color(1f, 0.85f, 0.5f), 16, 5f);
                HUD.ShowMessage("Its shield is wide open! Strike now!", 1.4f);
                Damage(1);
                return true;
            }
            // A parry staggers the husk and opens it up.
            Enter(State.Stagger);
            Damage(2);
            if (PlayerController.Instance != null) _react.Strike(PlayerController.Instance.transform.position, 3f, true, Health01);
            return true;
        }

        /// <summary>Another husk spotted Asa nearby: become alert too, after a short beat.</summary>
        public void Alert(float delay)
        {
            if (Current != State.Idle || _alertAt > 0f) return;
            _alertAt = Time.time + Mathf.Max(0.05f, delay);
        }

        private void Update()
        {
            var player = PlayerController.Instance;
            _stateTime += Time.deltaTime;
            _react.Tick(Time.deltaTime);
            if (Current == State.Freed) { Wander(); return; }
            if (player == null) return;

            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;

            switch (Current)
            {
                case State.Idle:
                    // Drift back home; look for the player (or answer another husk's call).
                    MoveToward(_home, moveSpeed * 0.5f, 0.5f);
                    if (dist < sightRange && Vector3.Angle(transform.forward, to) < sightAngle * 0.5f && !player.IsOnBoat)
                    {
                        _alertAt = -1f;
                        Enter(State.Surprised);
                        CallOut();
                    }
                    else if (_alertAt > 0f && Time.time >= _alertAt)
                    {
                        _alertAt = -1f;
                        if (!player.IsOnBoat && dist < sightRange * 2.2f)
                        {
                            _engagedUntil = Time.time + 5f;
                            Enter(State.Surprised);
                        }
                    }
                    break;
                case State.Surprised:
                    Face(to, 10f);
                    if (_stateTime >= 1f) { Enter(State.Circle); _nextRoll = Time.time + attackRollInterval; }
                    break;
                case State.Circle:
                    if (player.IsOnBoat || (dist > sightRange * 1.6f && Time.time > _engagedUntil)) { Enter(State.Idle); break; }
                    if (shielded) FaceClamped(to, shieldTurnSpeed);
                    else Face(to, 10f);
                    // Keep at ring distance and strafe around the player. Husks waiting for their turn
                    // hang back a little further so the one attacking reads clearly.
                    Vector3 dir = to.normalized;
                    Vector3 tangent = Vector3.Cross(Vector3.up, dir) * _circleDir;
                    float ring = ringDistance + (OtherAttacking() ? 1.4f : 0f);
                    float radial = Mathf.Clamp(dist - ring, -1f, 1f);
                    Vector3 move = dir * radial + tangent * (shielded ? 0.3f : 0.55f) + Separation() * 0.8f;
                    transform.position += move * (moveSpeed * Time.deltaTime);
                    if (Random.value < 0.004f) _circleDir = -_circleDir;
                    if (TryDodge(player, to, dist)) break;
                    if (Time.time >= _nextRoll)
                    {
                        _nextRoll = Time.time + attackRollInterval;
                        // Only one enemy swings at Asa at a time (attack token).
                        if (Random.value < attackChance && dist < ringDistance + 1.5f && AttackTokens.TryTake(this))
                        {
                            _feint = !shielded && Random.value < feintChance;
                            Enter(State.WindUp);
                        }
                    }
                    break;
                case State.WindUp:
                    // Tracks the player only during the first part of the wind-up (ref: stops after ~10 frames).
                    if (_stateTime < 0.33f) Face(to, shielded ? 6f : 10f);
                    if (_feint && _stateTime >= windUpTime * 0.55f)
                    {
                        // Feint: it rears back, then thinks better of it and hops back, ready to go again soon.
                        _feint = false;
                        Enter(State.Circle);
                        _nextRoll = Time.time + 0.45f;
                        transform.position -= transform.forward * 0.3f;
                        GameFX.Dust(transform.position, 4, 0.3f, 0.8f);
                        break;
                    }
                    if (_stateTime >= windUpTime) Enter(State.Strike);
                    break;
                case State.Strike:
                    transform.position += transform.forward * ((shielded ? 7f : 5f) * Time.deltaTime);
                    if (_stateTime >= 0.08f && _stateTime < 0.08f + Time.deltaTime * 1.5f && dist < strikeReach &&
                        Vector3.Angle(transform.forward, to) < 70f)
                    {
                        player.TakeDamage(attackDamage, transform.position);
                        if (shielded && shield != null) GameAudio.Play(GameAudio.Sfx.ShieldBlock, shield.position, 0.8f);
                    }
                    if (_stateTime >= strikeTime) Enter(State.Recover);
                    break;
                case State.Recover:
                    if (_stateTime >= recoverTime * (shielded ? 1.3f : 1f)) Enter(State.Circle);
                    break;
                case State.Stagger:
                    if (_stateTime >= _staggerTime) Enter(State.Circle);
                    break;
                case State.Dodge:
                    float k = 1f - Mathf.Clamp01(_stateTime / 0.35f);
                    transform.position += _dodgeDir * (7.5f * k * Time.deltaTime);
                    Face(to, 10f);
                    if (_stateTime >= 0.35f) { Enter(State.Circle); _nextRoll = Mathf.Max(_nextRoll, Time.time + 0.3f); }
                    break;
            }
            SnapToGround();
            AnimateBody();
        }

        /// <summary>When Asa starts a new swing close by, sometimes hop away from it.</summary>
        private bool TryDodge(PlayerController player, Vector3 to, float dist)
        {
            if (_sword == null || _sword.gameObject != player.gameObject) _sword = player.GetComponent<SwordController>();
            if (_sword == null || _sword.Combo == null) return false;
            var combo = _sword.Combo;
            if (!combo.Swinging) { _seenSwing = 0; return false; }
            if (combo.ComboIndex == _seenSwing) return false;
            _seenSwing = combo.ComboIndex;
            if (dist > 3.4f || combo.SwingTime > 0.12f || shielded) return false;
            // Only dodge a swing aimed roughly at it.
            Vector3 aim = player.visual != null ? player.visual.forward : player.transform.forward;
            aim.y = 0f;
            if (Vector3.Angle(aim, -to) > 50f) return false;
            if (Random.value >= dodgeChance) return false;
            Vector3 away = -to.normalized;
            Vector3 side = Vector3.Cross(Vector3.up, away) * (Random.value < 0.5f ? -1f : 1f);
            _dodgeDir = (away + side * 0.6f).normalized;
            Enter(State.Dodge);
            GameFX.Dust(transform.position, 6, 0.35f, 1.2f);
            GameAudio.Play(GameAudio.Sfx.Roll, transform.position, 0.5f, 1.2f);
            return true;
        }

        /// <summary>It spotted Asa: a hollow call that wakes idle husks nearby.</summary>
        private void CallOut()
        {
            _engagedUntil = Time.time + 3f;
            bool any = false;
            foreach (var h in All)
            {
                if (h == this || h == null || h.Current != State.Idle) continue;
                if ((h.transform.position - transform.position).sqrMagnitude > callOutRadius * callOutRadius) continue;
                h.Alert(Random.Range(0.25f, 0.7f));
                any = true;
            }
            if (any)
            {
                GameAudio.Play(GameAudio.Sfx.HuskAlert, transform.position + Vector3.up * 1.4f, 0.8f, 0.8f);
                GameFX.Ring(transform.position, new Color(0.6f, 0.58f, 0.68f), 5f, 24, 0.3f);
            }
        }

        private void SnapToGround()
        {
            Vector3 p = transform.position;
            if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(transform))
                transform.position = new Vector3(p.x, Mathf.Lerp(p.y, hit.point.y, 1f - Mathf.Exp(-20f * Time.deltaTime)), p.z);
        }

        public bool TakeHit(int damage, Vector3 from, SwingInfo swing, out bool killed)
        {
            killed = false;
            if (Current == State.Freed) return false;

            // Mid dodge-step: the swing whiffs.
            if (Current == State.Dodge && _stateTime < 0.3f)
            {
                GameFX.Dust(transform.position, 3, 0.3f, 0.6f);
                return false;
            }

            // Heavy blows (finisher, charged spin, plunge) all count as a finisher against guards.
            bool finisher = swing.Kind != SwingKind.Basic;
            bool perfect = swing.Grade == BeatGrade.Perfect;
            if (GuardUp)
            {
                Vector3 fromDir = from - transform.position;
                fromDir.y = 0f;
                bool frontal = fromDir.sqrMagnitude < 0.0001f || Vector3.Angle(transform.forward, fromDir) < shieldArc * 0.5f;
                if (frontal && !finisher && !perfect)
                {
                    BlockWithShield(from);
                    return false;
                }
                // A finisher into the shield knocks it aside for a moment.
                if (frontal && finisher) _guardOpenUntil = Time.time + 1f;
            }
            else if (!shielded)
            {
                // Remembers which cut keeps hitting it and starts blocking that one.
                int cut = finisher ? 9 : swing.Index % 2;
                _hitsByCut.TryGetValue(cut, out int count);
                if (count >= 2 && Current != State.Stagger && Current != State.WindUp && !perfect)
                {
                    _hitsByCut[cut] = 0;
                    GameAudio.Play(GameAudio.Sfx.Parry, transform.position, 0.5f, 0.6f);
                    HUD.ShowMessage("It blocked! Mix up your swings, or strike on the beat.", 2f);
                    return false;
                }
                _hitsByCut[cut] = count + 1;
            }
            _hurtAt = Time.time;
            _engagedUntil = Time.time + 3f;
            GameAudio.Play(GameAudio.Sfx.HuskHurt, transform.position + Vector3.up, 0.9f);
            _flash = 1f; // white hit flash
            killed = Damage(damage);
            // Knockback + hop, squash wobble and a bleed of its true colour (more as it weakens).
            _react.Hit(from, swing, Health01);
            if (!killed)
            {
                // Hit while idle (sneak attack): wake up and call the others.
                if (Current == State.Idle) { Enter(State.Surprised); CallOut(); }
                // Each hit re-staggers it, except during a shield husk's long "arm knocked open" stagger.
                else if (Current != State.WindUp && !(Current == State.Stagger && _staggerTime > 0.8f)) Enter(State.Stagger);
            }
            return true;
        }

        private void BlockWithShield(Vector3 from)
        {
            Vector3 at = shield != null ? shield.position : transform.position + Vector3.up * 1f + transform.forward * 0.5f;
            GameAudio.Play(GameAudio.Sfx.Parry, at, 0.6f, 0.72f);
            GameAudio.Play(GameAudio.Sfx.Bonk, at, 0.5f, 1.1f);
            GameFX.Sparks(at, from, new Color(0.95f, 0.85f, 0.65f), 14, 5f);
            ThirdPersonCamera.Instance?.Shake(0.04f);
            _flash = Mathf.Max(_flash, 0.25f);
            // Shoved back a touch by the blow; hammering at the shield makes it bash back sooner.
            Vector3 away = transform.position - from;
            away.y = 0f;
            transform.position += away.normalized * 0.15f;
            if (Current == State.Circle) _nextRoll = Mathf.Min(_nextRoll, Time.time + 0.3f);
            if (Current == State.Idle) { Enter(State.Surprised); CallOut(); }
            if (Time.time > _shieldHintAt)
            {
                _shieldHintAt = Time.time + 6f;
                HUD.ShowMessage("The shield holds! Strike its side or back, parry its bash, or hit on the beat.", 2.4f);
            }
        }

        private bool Damage(int amount)
        {
            if (Current == State.Freed) return true;
            _hp -= amount;
            if (_hp > 0) return false;
            StartCoroutine(Free());
            return true;
        }

        /// <summary>Freed state from a save: no effects or rewards.</summary>
        public void SetFreedImmediate()
        {
            if (Current == State.Freed) return;
            _hp = 0;
            Enter(State.Freed);
            if (_lock != null) _lock.enabled = false;
            _react?.Release();
            SetSaturation(1.15f);
            transform.localScale = Vector3.one;
            DropShield(true);
        }

        /// <summary>Its song returns: colour floods back and it becomes friendly (pillar 2: restore, don't destroy).</summary>
        private IEnumerator Free()
        {
            Enter(State.Freed);
            Pickup.Spawn(transform.position + Vector3.up * 0.6f, Pickup.IsPlayerHurt() ? PickupKind.Heart : PickupKind.SongShard);
            if (_lock != null) _lock.enabled = false;
            DropShield(false);
            GameAudio.Play(GameAudio.Sfx.Restore, transform.position, 0.8f);
            GameAudio.Play(GameAudio.Sfx.HuskFreed, transform.position + Vector3.up);
            GameFX.ColourBurst(transform.position + Vector3.up * 1.1f, GameFX.HelixPalette(), 48);
            GameFX.Ring(transform.position, new Color(1f, 0.9f, 0.7f), 6f, 40);
            var zone = SongZone.At(transform.position);
            if (zone != null) zone.Place.RestoreBy(0.1f);
            // The colour already bleeding through carries on into the full restore.
            float fromSat = _react.Saturation;
            _react.Release();
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                SetSaturation(Mathf.Lerp(fromSat, 1.15f, t / 1.5f));
                transform.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(t / 1.5f * Mathf.PI));
                yield return null;
            }
            SetSaturation(1.15f);
            transform.localScale = Vector3.one;
            HUD.ShowMessage("Its song returned. It is free.", 2.5f);
        }

        /// <summary>Shield variant: lets the shield fall (tossed with physics, or laid on the ground at once).</summary>
        private void DropShield(bool immediate)
        {
            if (!shielded || shield == null || _shieldDropped) return;
            _shieldDropped = true;
            shield.SetParent(null, true);
            if (immediate)
            {
                Vector3 p = transform.position + transform.right * -0.9f + transform.forward * 0.3f;
                float y = p.y;
                if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform))
                    y = hit.point.y;
                shield.position = new Vector3(p.x, y + 0.08f, p.z);
                shield.rotation = Quaternion.Euler(-90f, transform.eulerAngles.y + 30f, 0f);
                return;
            }
            var rb = shield.gameObject.AddComponent<Rigidbody>();
            rb.mass = 2f;
            var bc = shield.gameObject.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.8f, 0.9f, 0.12f);
            Vector3 toss = -transform.right * 1.6f + Vector3.up * 2.2f + transform.forward * 0.4f;
            rb.AddForce(toss, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 4f, ForceMode.VelocityChange);
            GameAudio.Play(GameAudio.Sfx.ShieldBlock, shield.position, 0.7f);
            StartCoroutine(SettleShield(rb));
        }

        private IEnumerator SettleShield(Rigidbody rb)
        {
            yield return new WaitForSeconds(4f);
            if (rb != null) rb.isKinematic = true; // stays where it fell, no more physics cost
        }

        private void Wander()
        {
            float a = Time.time * 0.4f + GetInstanceID();
            Vector3 target = _home + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 3f;
            MoveToward(target, 1.2f, 0.3f);
            SnapToGround();
            AnimateBody();
        }

        private void MoveToward(Vector3 target, float speed, float stopDist)
        {
            Vector3 d = target - transform.position;
            d.y = 0f;
            if (d.magnitude < stopDist) return;
            Face(d, 10f);
            transform.position += d.normalized * (speed * Time.deltaTime);
        }

        private void Face(Vector3 dir, float rate)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-rate * Time.deltaTime));
        }

        /// <summary>Turn toward a direction at a capped speed (the shield husk is slow to turn).</summary>
        private void FaceClamped(Vector3 dir, float degPerSec)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), degPerSec * Time.deltaTime);
        }

        private bool OtherAttacking()
        {
            foreach (var h in All)
                if (h != this && h != null && h.Attacking) return true;
            return false;
        }

        /// <summary>Push away from nearby husks so they don't stack on one spot.</summary>
        private Vector3 Separation()
        {
            Vector3 push = Vector3.zero;
            foreach (var h in All)
            {
                if (h == this || h == null || h.Current == State.Freed) continue;
                Vector3 d = transform.position - h.transform.position;
                d.y = 0f;
                float m = d.magnitude;
                if (m > 0.01f && m < 2.2f) push += d / m * (2.2f - m);
            }
            return Vector3.ClampMagnitude(push, 1f);
        }

        private void Enter(State s)
        {
            Current = s;
            _stateTime = 0f;
            if (s != State.WindUp) _feint = false;
            if (s == State.Stagger) _staggerTime = 0.8f;
            if (!Attacking) AttackTokens.Release(this);
            if (_lock != null) _lock.priority = s == State.Idle || s == State.Freed ? 0f : (Attacking ? 6f : 3f);
            // Telegraph: the hollow eyes flare and gleam as it rears back.
            if (s == State.WindUp && _eyes.Count > 0)
                GameFX.Sparks(_eyes[0].transform.position + transform.forward * 0.1f, transform.position - transform.forward, new Color(1f, 0.55f, 0.3f), 10, 2.5f);
            // Voice: a hollow groan when it spots you, a strained growl as it winds up a swing.
            if (s == State.Surprised) GameAudio.Play(GameAudio.Sfx.HuskAlert, transform.position + Vector3.up, 1f, Random.Range(0.92f, 1.08f));
            else if (s == State.WindUp) GameAudio.Play(GameAudio.Sfx.HuskWindup, transform.position + Vector3.up, 1f, shielded ? 0.85f : 1f);
        }

        private void AnimateBody()
        {
            // Eyes flare hot during the wind-up: the main "it's about to swing" read.
            float eyeTarget = Current == State.WindUp ? 1f : Current == State.Strike ? 0.6f : 0f;
            float prevGlow = _eyeGlow;
            _eyeGlow = Mathf.MoveTowards(_eyeGlow, eyeTarget, Time.deltaTime * (eyeTarget > _eyeGlow ? 6f : 3f));
            if (_eyeGlow > 0f || prevGlow > 0f)
                for (int i = 0; i < _eyes.Count; i++)
                {
                    var r = _eyes[i];
                    if (r == null) continue;
                    float pulse = 1f + 0.25f * Mathf.Sin(Time.time * 30f) * _eyeGlow;
                    r.transform.localScale = _eyeScale[i] * (1f + 1.6f * _eyeGlow * pulse);
                    r.GetPropertyBlock(_mpb);
                    // Eyes use the HelixGlow shader (HDR _Color): from a faint ember to white-hot orange.
                    _mpb.SetColor(ColorId, Color.Lerp(EyeIdle, new Color(4f, 1.5f, 0.5f), _eyeGlow));
                    r.SetPropertyBlock(_mpb);
                }
            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - Time.deltaTime * 7f);
                foreach (var r in bodyRenderers)
                {
                    if (r == null || _eyes.Contains(r)) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(EmissionId, Color.white * (_flash * _flash * 0.9f));
                    r.SetPropertyBlock(_mpb);
                }
            }
            AnimateShield();
            if (body == null) return;
            _react.StripPose(body); // take off last frame's hit wobble before posing
            Vector3 scale = Vector3.one;
            float tilt = 0f;
            switch (Current)
            {
                case State.Surprised: scale = new Vector3(0.9f, 1.25f, 0.9f); break;
                case State.WindUp: tilt = -25f * Mathf.Clamp01(_stateTime / windUpTime); scale = new Vector3(1.1f, 0.9f, 1.1f); break;
                case State.Strike: tilt = 30f; break;
                case State.Stagger: tilt = -15f + Mathf.Sin(_stateTime * 30f) * 6f; break;
                case State.Dodge: tilt = -12f; scale = new Vector3(1.05f, 0.88f, 1.05f); break;
            }
            body.localScale = Vector3.Lerp(body.localScale, scale, 1f - Mathf.Exp(-15f * Time.deltaTime));
            body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(tilt, 0f, 0f), 1f - Mathf.Exp(-15f * Time.deltaTime));
            _react.ApplyPose(body);
        }

        /// <summary>Shield poses: braced in front, pulled back for the bash, thrust out, or flung wide open.</summary>
        private void AnimateShield()
        {
            if (!shielded || shield == null || _shieldDropped) return;
            Vector3 pos = _shieldRestPos;
            Quaternion rot = _shieldRestRot;
            float rate = 14f;
            if (!GuardUp)
            {
                // Arm knocked wide: the shield swings out to the side, its face turned away.
                pos += new Vector3(-0.35f, 0.15f, -0.35f);
                rot = _shieldRestRot * Quaternion.Euler(-15f, -80f, 20f);
                rate = 18f;
            }
            else if (Current == State.WindUp)
            {
                float u = Mathf.Clamp01(_stateTime / windUpTime);
                pos += new Vector3(0.1f, 0.05f, -0.3f * u);
                rot = _shieldRestRot * Quaternion.Euler(-12f * u, 15f * u, 0f);
            }
            else if (Current == State.Strike)
            {
                pos += new Vector3(0.12f, 0f, 0.45f);
                rate = 30f;
            }
            float k = 1f - Mathf.Exp(-rate * Time.deltaTime);
            shield.localPosition = Vector3.Lerp(shield.localPosition, pos, k);
            shield.localRotation = Quaternion.Slerp(shield.localRotation, rot, k);
        }

        private void SetSaturation(float s)
        {
            foreach (var r in bodyRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(SatId, s);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
