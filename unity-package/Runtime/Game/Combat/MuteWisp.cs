using System.Collections;
using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Second enemy type: a hovering wisp that has swallowed its own song and spits it out as orbs of
    /// silence. It keeps its distance, gathers an orb over two beats and fires on the beat; each orb
    /// takes exactly two beats to reach Asa, so swinging on the beat bats it straight back.
    /// A batted orb knocks the wisp out of the air, where the staff can reach it.
    /// Like the husks it is freed, not destroyed.
    /// </summary>
    public sealed class MuteWisp : MonoBehaviour, IHittable, IEnemyStatus
    {
        public enum State { Idle, Alert, Hover, Charge, Stunned, Freed }

        public int hitPoints = 4;
        public int orbDamage = 2; // quarter hearts
        public float sightRange = 17f;
        public float keepDistance = 8f;
        public float hoverHeight = 3.1f;
        [Tooltip("Height it sinks to when knocked down (in staff reach).")]
        public float stunnedHeight = 1.15f;
        public float stunTime = 2.6f;
        [Tooltip("Beats between attacks.")]
        public int beatsBetweenShots = 4;
        public Transform body;
        public Renderer[] bodyRenderers = new Renderer[0];
        [Tooltip("Dark orb material (toon) and its pale halo (additive glow).")]
        public Material orbMaterial, orbHaloMaterial;

        public State Current { get; private set; } = State.Idle;

        // ---- IEnemyStatus
        public string DisplayName => "Mute Wisp";
        public float Health01 => Mathf.Clamp01(_hp / (float)Mathf.Max(1, hitPoints));
        public bool IsBoss => false;
        public bool ShowBar => Current != State.Freed && _hp < hitPoints;
        public Vector3 BarPosition => transform.position + Vector3.up * 1.3f;

        private int _hp;
        private float _stateTime;
        private Vector3 _home;
        private float _groundY;
        private float _height;
        private int _strafe = 1;
        private int _lastBeat = -1;
        private int _beatsUntilShot;
        private int _chargeBeats;
        private SilenceOrb _orb;
        private LockOnTarget _lock;
        private MaterialPropertyBlock _mpb;
        private float _flash;
        private HitReaction _react;
        private static readonly int SatId = Shader.PropertyToID("_Saturation");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _hp = hitPoints;
            _home = transform.position;
            _mpb = new MaterialPropertyBlock();
            _lock = GetComponent<LockOnTarget>();
            _groundY = GroundBelow(transform.position);
            _height = hoverHeight;
            _beatsUntilShot = 2;
            SetSaturation(0.05f);
            // Very light: knocked well back, with a jolt upward (the body hops, the hover height is untouched).
            _react = new HitReaction(transform, bodyRenderers, 1.3f, true);
        }

        private void OnEnable() => EnemyRegistry.Register(this);
        private void OnDisable() { EnemyRegistry.Unregister(this); if (_orb != null && !_orb.InFlight) Destroy(_orb.gameObject); }

        private void Update()
        {
            _stateTime += Time.deltaTime;
            _react.Tick(Time.deltaTime);
            var player = PlayerController.Instance;
            if (Current == State.Freed) { Drift(); Animate(); return; }
            if (player == null) return;

            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            bool beat = BeatTicked();

            switch (Current)
            {
                case State.Idle:
                    MoveFlat(_home, 1.2f);
                    _height = Mathf.Lerp(_height, hoverHeight, Time.deltaTime * 2f);
                    if (dist < sightRange && !player.IsOnBoat) Enter(State.Alert);
                    break;
                case State.Alert:
                    Face(to);
                    if (_stateTime > 0.7f) { Enter(State.Hover); _beatsUntilShot = 2; }
                    break;
                case State.Hover:
                    if (dist > sightRange * 1.5f || player.IsOnBoat) { Enter(State.Idle); break; }
                    Face(to);
                    Keep(to, dist);
                    _height = Mathf.Lerp(_height, hoverHeight, Time.deltaTime * 2.5f);
                    if (beat && --_beatsUntilShot <= 0 && dist < sightRange) BeginCharge();
                    break;
                case State.Charge:
                    Face(to);
                    Keep(to, dist);
                    if (_orb != null) _orb.transform.position = Muzzle();
                    if (beat && --_chargeBeats <= 0) Fire(player);
                    break;
                case State.Stunned:
                    // Knocked down into staff reach, spinning dizzily.
                    _height = Mathf.Lerp(_height, stunnedHeight, 1f - Mathf.Exp(-6f * Time.deltaTime));
                    if (_stateTime > stunTime) { Enter(State.Hover); _beatsUntilShot = 3; }
                    break;
            }
            ApplyHeight();
            Animate();
        }

        private bool BeatTicked()
        {
            var s = GameSession.Instance;
            int b = s != null ? s.Beat.BeatIndex : Mathf.FloorToInt(Time.time / 0.625f);
            if (b == _lastBeat) return false;
            bool first = _lastBeat < 0;
            _lastBeat = b;
            return !first;
        }

        private float SecondsPerBeat => GameSession.Instance != null ? (float)GameSession.Instance.Beat.SecondsPerBeat : 0.625f;

        private void Keep(Vector3 to, float dist)
        {
            Vector3 dir = dist > 0.01f ? to / dist : transform.forward;
            Vector3 tangent = Vector3.Cross(Vector3.up, dir) * _strafe;
            float radial = Mathf.Clamp(dist - keepDistance, -1f, 1f);
            Vector3 move = dir * radial * 1.4f + tangent * 0.6f;
            if (Random.value < 0.003f) _strafe = -_strafe;
            // Don't wander off the island chasing Asa.
            if ((transform.position + move - _home).sqrMagnitude > 18f * 18f) move = (_home - transform.position).normalized;
            transform.position += move * (2.2f * Time.deltaTime);
        }

        private void BeginCharge()
        {
            Enter(State.Charge);
            _chargeBeats = 2;
            _orb = SilenceOrb.Create(this, Muzzle(), orbMaterial, orbHaloMaterial);
            GameAudio.Play(GameAudio.Sfx.ChargeUp, transform.position, 0.6f, 0.8f);
        }

        private void Fire(PlayerController player)
        {
            _beatsUntilShot = beatsBetweenShots;
            Enter(State.Hover);
            if (_orb == null) return;
            // Two beats of flight: the orb arrives exactly on a beat, so a swing on the beat meets it.
            Vector3 target = player.transform.position + Vector3.up * 1.0f;
            _orb.Launch(target, SecondsPerBeat * 2f, orbDamage);
            _orb = null;
            GameAudio.Play(GameAudio.Sfx.WispOrb, transform.position);
            GameFX.Sparks(Muzzle(), transform.position, new Color(0.75f, 0.7f, 0.95f), 10, 3f);
        }

        private Vector3 Muzzle() => transform.position + transform.forward * 0.75f + Vector3.down * 0.1f;

        /// <summary>A batted orb hit it.</summary>
        public void HitByOrb(int damage)
        {
            if (Current == State.Freed) return;
            _flash = 1f;
            GameAudio.Play(GameAudio.Sfx.HuskHurt, transform.position, 1f, 1.5f);
            GameFX.Sparks(transform.position, transform.position + Vector3.up, new Color(0.9f, 0.85f, 1f), 26, 6f);
            ThirdPersonCamera.Instance?.Shake(0.06f);
            if (_orb != null) { _orb.Pop(); _orb = null; }
            Vector3 from = PlayerController.Instance != null ? PlayerController.Instance.transform.position : transform.position - transform.forward;
            bool freed = Damage(damage);
            _react.Strike(from, 3f, true, Health01);
            if (freed)
            {
                // Freed by its own batted orb: the finishing-blow beat still plays.
                CombatFX.FinishingBlow(transform.position);
                return;
            }
            Enter(State.Stunned);
            HUD.ShowMessage("It's down! Strike it while it's dazed.", 1.8f);
        }

        public bool TakeHit(int damage, Vector3 from, SwingInfo swing, out bool killed)
        {
            killed = false;
            // Only reachable when knocked down; otherwise it is floating above the staff.
            if (Current == State.Freed || transform.position.y - _groundY > 2.4f) return false;
            _flash = 1f;
            GameAudio.Play(GameAudio.Sfx.HuskHurt, transform.position, 0.9f, 1.4f);
            killed = Damage(damage);
            _react.Hit(from, swing, Health01);
            return true;
        }

        private bool Damage(int amount)
        {
            _hp -= amount;
            if (_hp > 0) return false;
            StartCoroutine(Free());
            return true;
        }

        /// <summary>Freed state from a save: no effects or rewards.</summary>
        public void SetFreedImmediate()
        {
            if (Current == State.Freed) return;
            if (_orb != null) { _orb.Pop(); _orb = null; }
            Enter(State.Freed);
            if (_lock != null) _lock.enabled = false;
            _react?.Release();
            SetSaturation(1.2f);
        }

        private IEnumerator Free()
        {
            Enter(State.Freed);
            Pickup.Spawn(transform.position, Pickup.IsPlayerHurt() ? PickupKind.Heart : PickupKind.SongShard);
            if (_lock != null) _lock.enabled = false;
            if (_orb != null) { _orb.Pop(); _orb = null; }
            GameAudio.Play(GameAudio.Sfx.Restore, transform.position, 0.8f, 1.2f);
            GameAudio.Play(GameAudio.Sfx.HuskFreed, transform.position, 0.9f, 1.5f);
            GameFX.ColourBurst(transform.position, GameFX.HelixPalette(), 40);
            GameFX.Notes(transform.position, new Color(1f, 0.9f, 0.6f), 10);
            var zone = SongZone.At(transform.position);
            if (zone != null) zone.Place.RestoreBy(0.08f);
            float fromSat = _react.Saturation;
            _react.Release();
            for (float t = 0f; t < 1.4f; t += Time.deltaTime)
            {
                SetSaturation(Mathf.Lerp(fromSat, 1.2f, t / 1.4f));
                yield return null;
            }
            HUD.ShowMessage("The wisp sings again.", 2.2f);
        }

        private void Drift()
        {
            float a = Time.time * 0.5f + GetInstanceID();
            MoveFlat(_home + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a * 0.8f)) * 4f, 1.5f);
            _height = Mathf.Lerp(_height, hoverHeight + 0.8f, Time.deltaTime);
            ApplyHeight();
            if (Random.value < Time.deltaTime * 0.4f) GameFX.Notes(transform.position, new Color(1f, 0.9f, 0.6f), 1);
        }

        private void MoveFlat(Vector3 target, float speed)
        {
            Vector3 d = target - transform.position; d.y = 0f;
            if (d.magnitude < 0.3f) return;
            Face(d);
            transform.position += d.normalized * (speed * Time.deltaTime);
        }

        private void ApplyHeight()
        {
            Vector3 p = transform.position;
            _groundY = Mathf.Lerp(_groundY, GroundBelow(p), Time.deltaTime * 4f);
            float bob = Current == State.Stunned ? 0f : Mathf.Sin(Time.time * 2.1f + GetInstanceID()) * 0.18f;
            transform.position = new Vector3(p.x, _groundY + _height + bob, p.z);
        }

        private float GroundBelow(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform))
                return hit.point.y;
            return Mathf.Max(0f, p.y - hoverHeight);
        }

        private void Face(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-6f * Time.deltaTime));
        }

        private void Enter(State s)
        {
            Current = s;
            _stateTime = 0f;
            if (_lock != null) _lock.priority = s == State.Idle || s == State.Freed ? 0f : 2f;
            if (s == State.Alert) GameAudio.Play(GameAudio.Sfx.HuskAlert, transform.position, 0.7f, 1.7f);
            if (s == State.Stunned && _orb != null) { _orb.Pop(); _orb = null; }
        }

        private void Animate()
        {
            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - Time.deltaTime * 6f);
                foreach (var r in bodyRenderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(EmissionId, Color.white * (_flash * _flash * 0.9f));
                    r.SetPropertyBlock(_mpb);
                }
            }
            if (body == null) return;
            _react.StripPose(body);
            float t = Time.time + GetInstanceID();
            Quaternion rot;
            Vector3 scale = Vector3.one;
            switch (Current)
            {
                case State.Charge:
                    // Swells and leans back as the orb gathers.
                    rot = Quaternion.Euler(-14f, 0f, Mathf.Sin(t * 9f) * 4f);
                    scale = Vector3.one * (1f + 0.08f * Mathf.Sin(t * 18f));
                    break;
                case State.Stunned:
                    rot = Quaternion.Euler(25f, _stateTime * 400f, 0f);
                    break;
                default:
                    rot = Quaternion.Euler(Mathf.Sin(t * 1.3f) * 6f, 0f, Mathf.Sin(t * 1.7f) * 7f);
                    break;
            }
            body.localRotation = Quaternion.Slerp(body.localRotation, rot, 1f - Mathf.Exp(-10f * Time.deltaTime));
            body.localScale = Vector3.Lerp(body.localScale, scale, 1f - Mathf.Exp(-12f * Time.deltaTime));
            // The tattered tail streams and ripples.
            var tail = body.Find("Tail");
            if (tail != null) tail.localRotation = Quaternion.Euler(Mathf.Sin(t * 3.1f) * 12f, Mathf.Sin(t * 2.3f) * 15f, 0f);
            _react.ApplyPose(body);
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

    /// <summary>
    /// A wisp's orb of silence. Hit by the staff it flies back at the wisp that fired it
    /// (faster on the beat, and harder). Touching Asa it hurts; touching the ground it bursts.
    /// </summary>
    public sealed class SilenceOrb : MonoBehaviour, IHittable
    {
        public bool InFlight { get; private set; }

        private MuteWisp _owner;
        private Vector3 _velocity;
        private float _life;
        private int _damage;
        private bool _returned;
        private float _trailTimer;
        private Transform _halo;

        public static SilenceOrb Create(MuteWisp owner, Vector3 at, Material core, Material halo)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Silence Orb";
            go.transform.position = at;
            go.transform.localScale = Vector3.one * 0.05f;
            var col = go.GetComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.8f; // generous: easier to bat back
            if (core != null) go.GetComponent<MeshRenderer>().sharedMaterial = core;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var orb = go.AddComponent<SilenceOrb>();
            orb._owner = owner;
            if (halo != null)
            {
                var h = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(h.GetComponent<Collider>());
                h.name = "Halo";
                h.transform.SetParent(go.transform, false);
                h.transform.localScale = Vector3.one * 1.7f;
                var hr = h.GetComponent<MeshRenderer>();
                hr.sharedMaterial = halo;
                hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                orb._halo = h.transform;
            }
            return orb;
        }

        public void Launch(Vector3 target, float flightTime, int damage)
        {
            _damage = damage;
            _velocity = (target - transform.position) / Mathf.Max(0.2f, flightTime);
            InFlight = true;
            _life = 0f;
        }

        private void Update()
        {
            float t = Time.time * 7f;
            if (!InFlight)
            {
                // Gathering in front of the wisp: grows over the two-beat charge.
                transform.localScale = Vector3.one * Mathf.MoveTowards(transform.localScale.x, 0.42f, Time.deltaTime * 0.35f);
                if (_halo != null) _halo.localScale = Vector3.one * (1.6f + 0.25f * Mathf.Sin(t * 2f));
                if (_owner == null) Destroy(gameObject);
                return;
            }
            _life += Time.deltaTime;
            Vector3 prev = transform.position;
            var player = PlayerController.Instance;

            if (_returned && _owner != null && _owner.Current != MuteWisp.State.Freed)
            {
                // Homes in on its wisp.
                Vector3 want = (_owner.transform.position - transform.position).normalized * _velocity.magnitude;
                _velocity = Vector3.Lerp(_velocity, want, 1f - Mathf.Exp(-8f * Time.deltaTime));
            }
            else if (!_returned && player != null && _life < 0.6f)
            {
                // Slight early homing, so a sidestep late still dodges it.
                Vector3 want = (player.transform.position + Vector3.up - transform.position).normalized * _velocity.magnitude;
                _velocity = Vector3.Lerp(_velocity, want, 1f - Mathf.Exp(-2f * Time.deltaTime));
            }
            transform.position += _velocity * Time.deltaTime;
            transform.Rotate(0f, 360f * Time.deltaTime, 0f);
            if (_halo != null) _halo.localScale = Vector3.one * (1.6f + 0.2f * Mathf.Sin(t * 3f));

            _trailTimer -= Time.deltaTime;
            if (_trailTimer <= 0f)
            {
                _trailTimer = 0.03f;
                GameFX.Sparks(transform.position, transform.position + _velocity, _returned ? new Color(1f, 0.85f, 0.45f) : new Color(0.55f, 0.5f, 0.75f), 1, 0.4f);
            }

            if (_returned)
            {
                if (_owner != null && Vector3.Distance(transform.position, _owner.transform.position) < 0.9f)
                {
                    _owner.HitByOrb(_damage);
                    Pop();
                    return;
                }
            }
            else if (player != null && Vector3.Distance(transform.position, player.transform.position + Vector3.up * 0.9f) < 0.65f)
            {
                player.TakeDamage(_damage, transform.position);
                Pop();
                return;
            }

            // Bursts on scenery (ignoring triggers, the player and its wisp).
            if (Physics.Linecast(prev, transform.position, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
            {
                bool own = _owner != null && hit.transform.IsChildOf(_owner.transform);
                bool isPlayer = player != null && hit.transform.IsChildOf(player.transform);
                if (!own && !isPlayer) { Pop(); return; }
            }
            if (_life > 6f) Pop();
        }

        public bool TakeHit(int damage, Vector3 from, SwingInfo swing, out bool killed)
        {
            killed = false;
            if (!InFlight || _returned) return false;
            _returned = true;
            bool perfect = swing.Grade == BeatGrade.Perfect;
            bool good = swing.Grade != BeatGrade.Miss;
            // On the beat it flies back twice as fast and hits twice as hard.
            float speed = Mathf.Max(_velocity.magnitude, 6f) * (perfect ? 2.4f : good ? 1.9f : 1.5f);
            Vector3 dir = _owner != null ? (_owner.transform.position - transform.position).normalized : (transform.position - from).normalized;
            _velocity = dir * speed;
            _damage = perfect ? 2 : 1;
            _life = 0f;
            GameAudio.Play(GameAudio.Sfx.Parry, transform.position, 0.9f, perfect ? 1.25f : 1.05f);
            GameFX.Ring(transform.position, new Color(1f, 0.85f, 0.45f), 4f, 24, 0.25f);
            if (perfect) HUD.ShowMessage("On the beat!", 0.8f);
            return true;
        }

        public void Pop()
        {
            GameFX.Sparks(transform.position, transform.position - _velocity, _returned ? new Color(1f, 0.85f, 0.5f) : new Color(0.6f, 0.55f, 0.8f), 14, 3.5f);
            GameAudio.Play(GameAudio.Sfx.HuskHurt, transform.position, 0.45f, 2f);
            Destroy(gameObject);
        }
    }
}
