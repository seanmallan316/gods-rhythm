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
    /// When beaten it is not destroyed: its song returns and it becomes a friendly creature.
    /// </summary>
    public sealed class SilentHusk : MonoBehaviour, IHittable, IEnemyStatus, IParryable
    {
        private static readonly List<SilentHusk> All = new List<SilentHusk>();

        public enum State { Idle, Surprised, Circle, WindUp, Strike, Recover, Stagger, Freed }

        [Header("Stats (reference grunt: HP 5)")]
        public int hitPoints = 5;
        public int attackDamage = 2;  // quarter hearts
        [Header("Perception")]
        public float sightRange = 11f;
        [Range(10f, 360f)] public float sightAngle = 150f;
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
        private float _flash;
        private Vector3 _home;
        private float _hurtAt = -99f;
        private float _eyeGlow;
        private readonly List<Renderer> _eyes = new List<Renderer>();
        private readonly List<Vector3> _eyeScale = new List<Vector3>();
        private LockOnTarget _lock;

        // ---- IEnemyStatus (HUD health bars)
        public string DisplayName => "Silent Husk";
        public float Health01 => Mathf.Clamp01(_hp / (float)Mathf.Max(1, hitPoints));
        public bool IsBoss => false;
        public bool ShowBar => Current != State.Freed && _hp < hitPoints && (Current != State.Idle || Time.time - _hurtAt < 3f);
        public Vector3 BarPosition => transform.position + Vector3.up * 2.25f;
        /// <summary>True while this husk holds the attack token (or is mid-attack).</summary>
        public bool Attacking => Current == State.WindUp || Current == State.Strike || Current == State.Recover;

        private void Awake()
        {
            _hp = hitPoints;
            _mpb = new MaterialPropertyBlock();
            _home = transform.position;
            _lock = GetComponent<LockOnTarget>();
            foreach (var r in bodyRenderers)
                if (r != null && r.name == "Glint") { _eyes.Add(r); _eyeScale.Add(r.transform.localScale); }
            SetSaturation(0.05f);
        }

        private void OnEnable() { All.Add(this); EnemyRegistry.Register(this); }
        private void OnDisable() { All.Remove(this); EnemyRegistry.Unregister(this); AttackTokens.Forget(this); }

        // ---- IParryable
        public Vector3 ParryPosition => transform.position;
        public bool CanParry => Current == State.WindUp && new ParryWindow(parryStart, parryEnd).Accepts(_stateTime, _tuning, false);
        /// <summary>True while the parry prompt should show (for the HUD).</summary>
        public bool ParryPromptVisible => Current == State.WindUp && new ParryWindow(parryStart, parryEnd).PromptVisible(_stateTime, _tuning);

        public bool TryParry(bool onBeat)
        {
            if (Current != State.WindUp) return false;
            if (!new ParryWindow(parryStart, parryEnd).Accepts(_stateTime, _tuning, onBeat)) return false;
            // A parry staggers the husk and opens it up.
            Enter(State.Stagger);
            Damage(2);
            return true;
        }

        private void Update()
        {
            var player = PlayerController.Instance;
            _stateTime += Time.deltaTime;
            if (Current == State.Freed) { Wander(); return; }
            if (player == null) return;

            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;

            switch (Current)
            {
                case State.Idle:
                    // Drift back home; look for the player.
                    MoveToward(_home, moveSpeed * 0.5f, 0.5f);
                    if (dist < sightRange && Vector3.Angle(transform.forward, to) < sightAngle * 0.5f && !player.IsOnBoat)
                        Enter(State.Surprised);
                    break;
                case State.Surprised:
                    Face(to);
                    if (_stateTime >= 1f) { Enter(State.Circle); _nextRoll = Time.time + attackRollInterval; }
                    break;
                case State.Circle:
                    if (dist > sightRange * 1.6f || player.IsOnBoat) { Enter(State.Idle); break; }
                    Face(to);
                    // Keep at ring distance and strafe around the player. Husks waiting for their turn
                    // hang back a little further so the one attacking reads clearly.
                    Vector3 dir = to.normalized;
                    Vector3 tangent = Vector3.Cross(Vector3.up, dir) * _circleDir;
                    float ring = ringDistance + (OtherAttacking() ? 1.4f : 0f);
                    float radial = Mathf.Clamp(dist - ring, -1f, 1f);
                    Vector3 move = dir * radial + tangent * 0.55f + Separation() * 0.8f;
                    transform.position += move * (moveSpeed * Time.deltaTime);
                    if (Random.value < 0.004f) _circleDir = -_circleDir;
                    if (Time.time >= _nextRoll)
                    {
                        _nextRoll = Time.time + attackRollInterval;
                        // Only one enemy swings at Asa at a time (attack token).
                        if (Random.value < attackChance && dist < ringDistance + 1.5f && AttackTokens.TryTake(this)) Enter(State.WindUp);
                    }
                    break;
                case State.WindUp:
                    // Tracks the player only during the first part of the wind-up (ref: stops after ~10 frames).
                    if (_stateTime < 0.33f) Face(to);
                    if (_stateTime >= windUpTime) Enter(State.Strike);
                    break;
                case State.Strike:
                    transform.position += transform.forward * (5f * Time.deltaTime);
                    if (_stateTime >= 0.08f && _stateTime < 0.08f + Time.deltaTime * 1.5f && dist < strikeReach &&
                        Vector3.Angle(transform.forward, to) < 70f)
                        player.TakeDamage(attackDamage, transform.position);
                    if (_stateTime >= strikeTime) Enter(State.Recover);
                    break;
                case State.Recover:
                    if (_stateTime >= recoverTime) Enter(State.Circle);
                    break;
                case State.Stagger:
                    if (_stateTime >= 0.8f) Enter(State.Circle);
                    break;
            }
            SnapToGround();
            AnimateBody();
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
            // Remembers which cut keeps hitting it and starts blocking that one.
            int cut = swing.Kind == SwingKind.Finisher ? 9 : swing.Index % 2;
            _hitsByCut.TryGetValue(cut, out int count);
            if (count >= 2 && Current != State.Stagger && Current != State.WindUp && swing.Grade != BeatGrade.Perfect)
            {
                _hitsByCut[cut] = 0;
                GameAudio.Play(GameAudio.Sfx.Parry, transform.position, 0.5f, 0.6f);
                HUD.ShowMessage("It blocked! Mix up your swings, or strike on the beat.", 2f);
                return false;
            }
            _hitsByCut[cut] = count + 1;
            _hurtAt = Time.time;
            GameAudio.Play(GameAudio.Sfx.HuskHurt, transform.position + Vector3.up, 0.9f);
            _flash = 1f; // white hit flash
            Vector3 away = transform.position - from;
            away.y = 0f;
            transform.position += away.normalized * 0.35f;
            killed = Damage(damage);
            if (!killed && Current != State.WindUp) Enter(State.Stagger);
            return true;
        }

        private bool Damage(int amount)
        {
            _hp -= amount;
            if (_hp > 0) return false;
            StartCoroutine(Free());
            return true;
        }

        /// <summary>Its song returns: colour floods back and it becomes friendly (pillar 2: restore, don't destroy).</summary>
        /// <summary>Freed state from a save: no effects or rewards.</summary>
        public void SetFreedImmediate()
        {
            if (Current == State.Freed) return;
            Enter(State.Freed);
            if (_lock != null) _lock.enabled = false;
            SetSaturation(1.15f);
            transform.localScale = Vector3.one;
        }

        private IEnumerator Free()
        {
            Enter(State.Freed);
            Pickup.Spawn(transform.position + Vector3.up * 0.6f, Pickup.IsPlayerHurt() ? PickupKind.Heart : PickupKind.SongShard);
            if (_lock != null) _lock.enabled = false;
            GameAudio.Play(GameAudio.Sfx.Restore, transform.position, 0.8f);
            GameAudio.Play(GameAudio.Sfx.HuskFreed, transform.position + Vector3.up);
            GameFX.ColourBurst(transform.position + Vector3.up * 1.1f, GameFX.HelixPalette(), 48);
            GameFX.Ring(transform.position, new Color(1f, 0.9f, 0.7f), 6f, 40);
            var zone = SongZone.At(transform.position);
            if (zone != null) zone.Place.RestoreBy(0.1f);
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                SetSaturation(Mathf.Lerp(0.05f, 1.15f, t / 1.5f));
                transform.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(t / 1.5f * Mathf.PI));
                yield return null;
            }
            transform.localScale = Vector3.one;
            HUD.ShowMessage("Its song returned. It is free.", 2.5f);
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
            Face(d);
            transform.position += d.normalized * (speed * Time.deltaTime);
        }

        private void Face(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-10f * Time.deltaTime));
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
            if (!Attacking) AttackTokens.Release(this);
            if (_lock != null) _lock.priority = s == State.Idle || s == State.Freed ? 0f : (Attacking ? 6f : 3f);
            // Telegraph: the hollow eyes flare and gleam as it rears back.
            if (s == State.WindUp && _eyes.Count > 0)
                GameFX.Sparks(_eyes[0].transform.position + transform.forward * 0.1f, transform.position - transform.forward, new Color(1f, 0.55f, 0.3f), 10, 2.5f);
            // Voice: a hollow groan when it spots you, a strained growl as it winds up a swing.
            if (s == State.Surprised) GameAudio.Play(GameAudio.Sfx.HuskAlert, transform.position + Vector3.up);
            else if (s == State.WindUp) GameAudio.Play(GameAudio.Sfx.HuskWindup, transform.position + Vector3.up);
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
            if (body == null) return;
            Vector3 scale = Vector3.one;
            float tilt = 0f;
            switch (Current)
            {
                case State.Surprised: scale = new Vector3(0.9f, 1.25f, 0.9f); break;
                case State.WindUp: tilt = -25f * Mathf.Clamp01(_stateTime / windUpTime); scale = new Vector3(1.1f, 0.9f, 1.1f); break;
                case State.Strike: tilt = 30f; break;
                case State.Stagger: tilt = -15f + Mathf.Sin(_stateTime * 30f) * 6f; break;
            }
            body.localScale = Vector3.Lerp(body.localScale, scale, 1f - Mathf.Exp(-15f * Time.deltaTime));
            body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(tilt, 0f, 0f), 1f - Mathf.Exp(-15f * Time.deltaTime));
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
