using System.Collections;
using System.Collections.Generic;
using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Mini-boss: an old guardian husk in stone armour, kneeling silent until Asa comes near.
    /// Phase 1 (armoured): plain hits only chip it (1 damage, with a clang). Parrying its sweep staggers
    /// it and opens the armour, so hits land double. Its ground slam sends out a shockwave to jump over.
    /// Phase 2 (below half health): the armour shatters; it moves faster and adds a three-swing combo.
    /// Beaten, it kneels again and its song floods back over the island.
    /// </summary>
    public sealed class GreyWarden : MonoBehaviour, IHittable, IEnemyStatus, IParryable
    {
        public enum State { Dormant, Rising, Stalk, SweepWindUp, Sweep, SlamWindUp, Slam, Recover, Stagger, Shatter, Freed }

        [Header("Stats")]
        public int hitPoints = 30;
        public int sweepDamage = 4;   // quarter hearts
        public int slamDamage = 4;
        public int shockDamage = 3;
        public float wakeRange = 10f;
        public float leashRange = 26f;
        [Header("Movement")]
        public float moveSpeed = 2.1f;
        public float sweepReach = 4.4f;
        [Range(30f, 200f)] public float sweepArc = 150f;
        [Header("Timing (seconds)")]
        public float sweepWindUp = 1.0f;
        [Tooltip("Parry window, relative to sweep wind-up start.")]
        public float parryStart = 0.55f, parryEnd = 1.0f;
        public float slamWindUp = 1.15f;
        public float shockSpeed = 7.5f;
        public float shockRange = 11f;
        public float staggerTime = 2.2f;
        [Header("Parts")]
        public Transform body;
        public Renderer[] bodyRenderers = new Renderer[0];
        [Tooltip("Armour plates: knocked loose in phase 2.")]
        public Transform[] armorPlates = new Transform[0];
        [Tooltip("Additive glow for the shockwave line.")]
        public Material shockMaterial;

        public State Current { get; private set; } = State.Dormant;
        public bool Armoured => !_shattered;

        // ---- IEnemyStatus
        public string DisplayName => _shattered ? "The Grey Warden  -  unbroken song" : "The Grey Warden";
        public float Health01 => Mathf.Clamp01(_hp / (float)Mathf.Max(1, hitPoints));
        public bool IsBoss => true;
        public bool ShowBar => Current != State.Dormant && Current != State.Freed;
        public Vector3 BarPosition => transform.position + Vector3.up * 4.2f;

        // ---- IParryable (the sweep, and the last swing of the combo)
        public Vector3 ParryPosition => transform.position;
        public bool CanParry => Current == State.SweepWindUp && _parryable &&
                                new ParryWindow(parryStart * _tempo, parryEnd * _tempo).Accepts(_stateTime, _tuning, false);
        public bool ParryPromptVisible => Current == State.SweepWindUp && _parryable &&
                                          new ParryWindow(parryStart * _tempo, parryEnd * _tempo).PromptVisible(_stateTime, _tuning);

        private int _hp;
        private float _stateTime;
        private bool _shattered;
        private bool _parryable;
        private int _comboLeft;
        private float _tempo = 1f; // < 1 = faster (phase 2)
        private bool _hitThisSwing;
        private float _nextAttack;
        private int _attackCount;
        private int _hitsSinceGuard; // phase 2: after a few clean hits it raises its guard until parried
        private int _staggerHits;
        private float _hintAt;
        private bool _lockedPlayer;
        private Vector3 _home;
        private Quaternion _homeRot;
        private CombatTuning _tuning = new CombatTuning();
        private MaterialPropertyBlock _mpb;
        private float _flash;
        private LockOnTarget _lock;
        private readonly List<Renderer> _eyes = new List<Renderer>();
        private readonly List<Vector3> _eyeScale = new List<Vector3>();
        private float _eyeGlow;
        private HitReaction _react;
        private readonly List<Shockwave> _waves = new List<Shockwave>();
        private static readonly int SatId = Shader.PropertyToID("_Saturation");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private sealed class Shockwave
        {
            public Vector3 Center;
            public float Radius;
            public bool HitPlayer;
            public LineRenderer Line;
        }

        private void Awake()
        {
            _hp = hitPoints;
            _home = transform.position;
            _homeRot = transform.rotation;
            _mpb = new MaterialPropertyBlock();
            _lock = GetComponent<LockOnTarget>();
            if (_lock != null) _lock.enabled = false; // nothing to lock on to while it's a statue
            foreach (var r in bodyRenderers)
                if (r != null && r.name == "Glint") { _eyes.Add(r); _eyeScale.Add(r.transform.localScale); }
            SetSaturation(0.05f);
            // Heavy: barely shoved, no hop, a stiffer wobble.
            _react = new HitReaction(transform, bodyRenderers, 0.25f, false);
        }

        private void OnEnable() => EnemyRegistry.Register(this);
        private void OnDisable()
        {
            EnemyRegistry.Unregister(this);
            AttackTokens.Forget(this);
            foreach (var w in _waves) if (w.Line != null) Destroy(w.Line.gameObject);
            _waves.Clear();
        }

        /// <summary>Grey Wardens only walk after dark: by day they lie sunk in the earth, unseen and asleep.</summary>
        public static bool DarkEnough => DayNightCycle.Instance == null || DayNightCycle.Instance.NightAmount > 0.35f;

        /// <summary>For a Warden whose script is switched off (the story keeps it asleep until its chapter): still
        /// hide it by day and show it at night. Called every frame by whoever disabled it.</summary>
        public void KeepSleepingByDay()
        {
            if (enabled) return;
            SetDayHidden(Current != State.Freed && !DarkEnough);
        }

        private Renderer[] _dayRenderers;
        private Collider[] _dayColliders;
        private bool _dayHidden;

        /// <summary>Sinks the sleeping Warden out of sight at dawn and raises it again at dusk (a burst of dust and a
        /// low rumble either way, if Asa is near enough to see it).</summary>
        private void SetDayHidden(bool hide)
        {
            if (_dayHidden == hide) return;
            if (_dayRenderers == null)
            {
                _dayRenderers = GetComponentsInChildren<Renderer>(true);
                _dayColliders = GetComponentsInChildren<Collider>(true);
            }
            _dayHidden = hide;
            foreach (var r in _dayRenderers) if (r != null && !(r is TrailRenderer) && !(r is LineRenderer)) r.enabled = !hide;
            foreach (var c in _dayColliders) if (c != null) c.enabled = !hide;
            if (_lock != null && hide) _lock.enabled = false;
            var p = PlayerController.Instance;
            if (p != null && (p.transform.position - transform.position).sqrMagnitude < 60f * 60f)
            {
                GameFX.Dust(transform.position + Vector3.up * 0.3f, 26, 1.4f, 3.2f);
                GameAudio.Play(GameAudio.Sfx.WardenRoar, transform.position + Vector3.up, hide ? 0.25f : 0.45f, hide ? 0.45f : 0.55f);
            }
        }

        private void Update()
        {
            _stateTime += Time.deltaTime;
            _react.Tick(Time.deltaTime);
            UpdateWaves();
            var player = PlayerController.Instance;
            if (Current == State.Freed) SetDayHidden(false); // a freed Warden is a friend, day or night
            if (Current == State.Freed || player == null) { Animate(); return; }

            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;

            // Dawn: an awake Warden breaks off between attacks and goes back to its rest; asleep, it sinks away.
            bool dark = DarkEnough;
            if (!dark && (Current == State.Stalk || Current == State.Recover || Current == State.Rising))
            {
                MoveToward(_home, moveSpeed * 1.2f);
                if ((transform.position - _home).magnitude < 0.6f || Current == State.Rising) ReturnToDormant();
                Animate();
                return;
            }
            SetDayHidden(Current == State.Dormant && !dark);

            switch (Current)
            {
                case State.Dormant:
                    if (dark && dist < wakeRange && !player.IsOnBoat) Enter(State.Rising);
                    break;
                case State.Rising:
                    Face(to, 2f);
                    if (_stateTime > 2.2f)
                    {
                        Enter(State.Stalk);
                        _nextAttack = Time.time + 0.8f;
                    }
                    break;
                case State.Stalk:
                    if ((transform.position - _home).magnitude > leashRange || player.IsOnBoat)
                    {
                        // Asa left the arena: walk home and wait.
                        MoveToward(_home, moveSpeed);
                        if ((transform.position - _home).magnitude < 0.5f && (dist > wakeRange * 1.5f || player.IsOnBoat)) ReturnToDormant();
                        break;
                    }
                    Face(to, 5f);
                    if (dist > sweepReach * 0.8f) transform.position += to.normalized * (moveSpeed / _tempo * Time.deltaTime);
                    if (Time.time >= _nextAttack && AttackTokens.TryTake(this)) ChooseAttack(dist);
                    break;
                case State.SweepWindUp:
                    if (_stateTime < sweepWindUp * _tempo * 0.55f) Face(to, 6f);
                    if (_stateTime >= sweepWindUp * _tempo) Enter(State.Sweep);
                    break;
                case State.Sweep:
                    transform.position += transform.forward * (3f * Time.deltaTime);
                    if (!_hitThisSwing && _stateTime > 0.06f && dist < sweepReach && Vector3.Angle(transform.forward, to) < sweepArc * 0.5f)
                    {
                        _hitThisSwing = true;
                        player.TakeDamage(sweepDamage, transform.position);
                    }
                    if (_stateTime > 0.3f)
                    {
                        if (_comboLeft > 0) StartSweep(_comboLeft == 1);
                        else Enter(State.Recover);
                    }
                    break;
                case State.SlamWindUp:
                    if (_stateTime < slamWindUp * _tempo * 0.7f) Face(to, 4f);
                    if (_stateTime >= slamWindUp * _tempo) Slam(player);
                    break;
                case State.Slam:
                    if (_stateTime > 0.55f) Enter(State.Recover);
                    break;
                case State.Recover:
                    if (_stateTime > 0.9f * _tempo) { Enter(State.Stalk); _nextAttack = Time.time + Random.Range(0.6f, 1.4f) * _tempo; }
                    break;
                case State.Stagger:
                    if (_stateTime > staggerTime) { Enter(State.Stalk); _nextAttack = Time.time + 0.6f; }
                    break;
                case State.Shatter:
                    if (_stateTime > 1.6f) { Enter(State.Stalk); _nextAttack = Time.time + 0.4f; }
                    break;
            }
            SnapToGround();
            Animate();
        }

        private void ChooseAttack(float dist)
        {
            _attackCount++;
            // Far away: slam (the shockwave reaches). Close: mostly sweep. Phase 2 adds the combo.
            if (dist > sweepReach + 1f || (_attackCount % 3 == 0))
            {
                Enter(State.SlamWindUp);
                GameAudio.Play(GameAudio.Sfx.HuskWindup, transform.position + Vector3.up * 2f, 1f, 0.55f);
                return;
            }
            _comboLeft = _shattered && Random.value < 0.6f ? 2 : 0;
            StartSweep(_comboLeft == 0);
        }

        private void StartSweep(bool parryable)
        {
            if (Current == State.Sweep && _comboLeft > 0) _comboLeft--;
            _parryable = parryable;
            _hitThisSwing = false;
            Enter(State.SweepWindUp);
            // Combo swings come quicker; the parryable one gets the full, readable wind-up.
            if (!parryable) _stateTime = sweepWindUp * _tempo * 0.45f;
            GameAudio.Play(GameAudio.Sfx.HuskWindup, transform.position + Vector3.up * 2f, 0.9f, parryable ? 0.7f : 0.85f);
        }

        private void Slam(PlayerController player)
        {
            Enter(State.Slam);
            Vector3 at = transform.position + transform.forward * 2.2f;
            GameAudio.Play(GameAudio.Sfx.Bonk, at, 1f, 0.45f);
            GameAudio.Play(GameAudio.Sfx.Land, at, 1f, 0.5f);
            ThirdPersonCamera.Instance?.Shake(0.35f);
            if ((player.transform.position - at).sqrMagnitude < 14f * 14f) Rumble.Heavy();
            GameFX.Dust(at, 22, 1.1f, 2.6f);
            GameFX.Sparks(at + Vector3.up * 0.3f, transform.position, new Color(0.85f, 0.8f, 0.95f), 18, 5f);
            Vector3 toAt = player.transform.position - at; toAt.y = 0f;
            if (toAt.magnitude < 2.3f) player.TakeDamage(slamDamage, at);
            SpawnWave(at);
            if (_shattered) StartCoroutine(SecondWave(at)); // phase 2: a second ring follows the first
        }

        private IEnumerator SecondWave(Vector3 at)
        {
            yield return new WaitForSeconds(0.55f);
            if (Current != State.Freed) SpawnWave(at);
        }

        private void SpawnWave(Vector3 at)
        {
            var go = new GameObject("Shockwave");
            var lr = go.AddComponent<LineRenderer>();
            lr.loop = true;
            lr.positionCount = 72;
            lr.useWorldSpace = true;
            lr.widthMultiplier = 0.45f;
            lr.numCapVertices = 0;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (shockMaterial != null) lr.sharedMaterial = shockMaterial;
            lr.startColor = lr.endColor = new Color(1.6f, 1.3f, 2.2f, 1f);
            _waves.Add(new Shockwave { Center = at, Radius = 0.3f, Line = lr });
        }

        private void UpdateWaves()
        {
            var player = PlayerController.Instance;
            for (int i = _waves.Count - 1; i >= 0; i--)
            {
                var w = _waves[i];
                w.Radius += shockSpeed * Time.deltaTime;
                float fade = 1f - Mathf.Clamp01(w.Radius / shockRange);
                if (w.Radius > shockRange || w.Line == null)
                {
                    if (w.Line != null) Destroy(w.Line.gameObject);
                    _waves.RemoveAt(i);
                    continue;
                }
                // Hugs the ground: each point is raycast down so the ring rolls over the terrain.
                for (int k = 0; k < w.Line.positionCount; k++)
                {
                    float a = k / (float)w.Line.positionCount * Mathf.PI * 2f;
                    Vector3 p = w.Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * w.Radius;
                    float y = w.Center.y;
                    if ((k & 3) == 0 && Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore))
                        y = hit.point.y;
                    else if (k > 0) y = w.Line.GetPosition(k - 1).y;
                    w.Line.SetPosition(k, new Vector3(p.x, y + 0.15f, p.z));
                }
                w.Line.widthMultiplier = Mathf.Lerp(0.15f, 0.55f, fade);
                var c = new Color(1.6f, 1.3f, 2.2f, 1f) * fade;
                w.Line.startColor = w.Line.endColor = c;
                if (Random.value < 0.5f)
                {
                    float a = Random.value * Mathf.PI * 2f;
                    GameFX.Dust(w.Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * w.Radius, 1, 0.6f, 0.6f);
                }
                if (player == null || w.HitPlayer) continue;
                Vector3 d = player.transform.position - w.Center; d.y = 0f;
                // Jump it: only feet on the ground get caught.
                if (Mathf.Abs(d.magnitude - w.Radius) < 0.55f && player.IsOnGround &&
                    Mathf.Abs(player.transform.position.y - w.Center.y) < 1.5f)
                {
                    w.HitPlayer = true;
                    player.TakeDamage(shockDamage, w.Center);
                }
            }
        }

        public bool TryParry(bool onBeat)
        {
            if (!CanParry && !(onBeat && Current == State.SweepWindUp && _parryable)) return false;
            _comboLeft = 0;
            _hitsSinceGuard = 0;
            _staggerHits = 0;
            Enter(State.Stagger);
            GameFX.Ring(transform.position, new Color(1f, 0.85f, 0.45f), 8f, 48);
            HUD.ShowMessage(_shattered ? "Staggered! Strike!" : "Its guard is broken! Strike now!", 1.6f);
            Damage(onBeat ? 2 : 1);
            if (PlayerController.Instance != null) _react.Strike(PlayerController.Instance.transform.position, 3f, true, Health01);
            return true;
        }

        public bool TakeHit(int damage, Vector3 from, SwingInfo swing, out bool killed)
        {
            killed = false;
            if (Current == State.Dormant || Current == State.Freed || Current == State.Shatter) return false;
            if (Current == State.Rising) return false;
            bool opened = Current == State.Stagger;
            int dmg;
            bool guarding = _shattered && !opened && _hitsSinceGuard >= 3;
            if ((!_shattered && !opened) || guarding)
            {
                // Armour (or its raised guard): a clang. Only a strike right on the beat chips it.
                dmg = swing.Grade == BeatGrade.Perfect ? 1 : 0;
                GameAudio.Play(GameAudio.Sfx.Parry, transform.position + Vector3.up * 1.5f, 0.55f, 0.7f);
                GameFX.Sparks(transform.position + Vector3.up * 1.6f, from, new Color(0.85f, 0.85f, 0.9f), 10, 5f);
                if (Time.time > _hintAt)
                {
                    _hintAt = Time.time + 6f;
                    HUD.ShowMessage(guarding ? "It's guarding! Parry its swing." : "Its armour holds. Parry its sweep to break its guard!", 2f);
                }
                // Hammering at its guard just makes it swing back sooner.
                if (Current == State.Stalk) _nextAttack = Mathf.Min(_nextAttack, Time.time + 0.25f);
                if (dmg == 0) { _flash = 0.4f; _react.Jolt(from, 1f); return true; }
            }
            else
            {
                dmg = opened ? damage * 2 : damage;
                if (!opened) _hitsSinceGuard++;
                GameAudio.Play(GameAudio.Sfx.HuskHurt, transform.position + Vector3.up * 2f, 1f, 0.6f);
            }
            _flash = 1f;
            killed = Damage(dmg);
            _react.Hit(from, swing, Health01);
            // A staggered Warden takes three heavy blows, then shakes it off.
            if (!killed && opened && ++_staggerHits >= 3 && Current == State.Stagger)
            {
                Enter(State.Stalk);
                _nextAttack = Time.time + 0.35f;
            }
            return true;
        }

        /// <summary>Dev/test hook: deal damage as if a hit landed (editor tooling only).</summary>
        public void DebugDamage(int amount) { if (Current != State.Dormant && Current != State.Freed) Damage(amount); }

        private bool Damage(int amount)
        {
            if (Current == State.Freed) return true;
            _hp -= amount;
            if (_hp <= 0) { _hp = 0; StartCoroutine(Free()); return true; }
            if (!_shattered && _hp <= hitPoints / 2) StartCoroutine(ShatterArmour());
            return false;
        }

        private IEnumerator ShatterArmour()
        {
            _shattered = true;
            _tempo = 0.78f;
            moveSpeed *= 1.25f;
            Enter(State.Shatter);
            GameAudio.Play(GameAudio.Sfx.WardenRoar, transform.position + Vector3.up * 2f);
            GameAudio.Play(GameAudio.Sfx.Bonk, transform.position + Vector3.up * 2f, 0.7f, 0.6f);
            ThirdPersonCamera.Instance?.Shake(0.3f);
            HUD.ShowMessage("Its armour shatters!", 2f);
            foreach (var plate in armorPlates)
            {
                if (plate == null) continue;
                // Plates fly off with real physics, then sink into the ground.
                plate.SetParent(null, true);
                var rb = plate.gameObject.AddComponent<Rigidbody>();
                rb.mass = 4f;
                var bc = plate.gameObject.AddComponent<BoxCollider>();
                bc.size = Vector3.one * 0.9f; // mesh is roughly unit sized
                Vector3 out_ = (plate.position - (transform.position + Vector3.up * 2f)).normalized;
                rb.AddForce((out_ + Vector3.up * 0.8f) * Random.Range(5f, 8f), ForceMode.VelocityChange);
                rb.AddTorque(Random.insideUnitSphere * 8f, ForceMode.VelocityChange);
                GameFX.Sparks(plate.position, transform.position, new Color(0.8f, 0.8f, 0.85f), 8, 4f);
                StartCoroutine(SinkLater(plate, 4f + Random.value * 2f));
            }
            yield break;
        }

        private IEnumerator SinkLater(Transform plate, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (plate == null) yield break;
            var rb = plate.GetComponent<Rigidbody>();
            if (rb != null) Destroy(rb);
            var col = plate.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Vector3 s = plate.localScale;
            for (float t = 0f; t < 1f && plate != null; t += Time.deltaTime)
            {
                plate.position += Vector3.down * Time.deltaTime * 0.4f;
                plate.localScale = s * (1f - t);
                yield return null;
            }
            if (plate != null) Destroy(plate.gameObject);
        }

        /// <summary>Freed state from a save: kneeling, coloured, armour gone, no effects or rewards.</summary>
        public void SetFreedImmediate()
        {
            if (Current == State.Freed) return;
            _hp = 0;
            _shattered = true;
            foreach (var p in armorPlates) if (p != null) p.gameObject.SetActive(false);
            Enter(State.Freed);
            AttackTokens.Release(this);
            _react?.Release();
            SetSaturation(1.15f);
        }

        private IEnumerator Free()
        {
            Enter(State.Freed);
            // Stop the per-hit colour bleed now; the restore below starts from whatever colour shows through.
            float fromSat = _react.Saturation;
            _react.Release();
            Vector3 drop = transform.position + transform.forward * 1.5f + Vector3.up;
            Pickup.SpawnBurst(drop, PickupKind.Heart, 3);
            Pickup.SpawnBurst(drop, PickupKind.SongShard, 2);
            AttackTokens.Release(this);
            if (_lock != null) _lock.enabled = false;
            ThirdPersonCamera.Instance?.Shake(0.25f);
            GameAudio.Play(GameAudio.Sfx.Restore, transform.position, 1f, 0.8f);
            GameAudio.Play(GameAudio.Sfx.HuskFreed, transform.position + Vector3.up * 2f, 1f, 0.6f);
            HUD.ShowMessage("The Warden remembers its song.", 3f);
            var zone = SongZone.At(transform.position);
            for (int i = 0; i < 4; i++)
            {
                GameFX.ColourBurst(transform.position + Vector3.up * (1.5f + i * 0.6f), GameFX.HelixPalette(), 40);
                GameFX.Ring(transform.position, new Color(1f, 0.9f, 0.7f), 6f + i * 2f, 56);
                if (zone != null) zone.Place.RestoreBy(0.08f);
                yield return new WaitForSeconds(0.35f);
            }
            for (float t = 0f; t < 2f; t += Time.deltaTime)
            {
                SetSaturation(Mathf.Lerp(fromSat, 1.15f, t / 2f));
                yield return null;
            }
            GameAudio.Play(GameAudio.Sfx.SongLearned, transform.position, 0.9f);
        }

        // (Not named Reset: Unity calls a component's Reset() in the editor when it is added.)
        private void ReturnToDormant()
        {
            transform.SetPositionAndRotation(_home, _homeRot);
            _hp = Mathf.Max(_hp, _shattered ? _hp : hitPoints); // armour phase heals fully; shattered keeps its wounds
            Enter(State.Dormant);
            AttackTokens.Release(this);
        }

        private void MoveToward(Vector3 target, float speed)
        {
            Vector3 d = target - transform.position; d.y = 0f;
            if (d.magnitude < 0.3f) return;
            Face(d, 5f);
            transform.position += d.normalized * (speed * Time.deltaTime);
        }

        private void Face(Vector3 dir, float rate)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-rate * Time.deltaTime));
        }

        private void SnapToGround()
        {
            Vector3 p = transform.position;
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform))
                transform.position = new Vector3(p.x, Mathf.Lerp(p.y, hit.point.y, 1f - Mathf.Exp(-15f * Time.deltaTime)), p.z);
        }

        private void Enter(State s)
        {
            Current = s;
            _stateTime = 0f;
            bool attacking = s == State.SweepWindUp || s == State.Sweep || s == State.SlamWindUp || s == State.Slam;
            if (!attacking && s != State.Recover) AttackTokens.Release(this);
            if (_lock != null)
            {
                _lock.enabled = s != State.Dormant && s != State.Freed;
                _lock.priority = 8f;
            }
            if (s == State.Rising)
            {
                GameAudio.Play(GameAudio.Sfx.WardenRoar, transform.position + Vector3.up * 2f);
                ThirdPersonCamera.Instance?.Shake(0.2f);
                GameFX.Dust(transform.position, 16, 1f, 2f);
                HUD.ShowMessage("The Grey Warden stirs...", 2.2f);
                // Boss intro: a low shot sweeping across its face as it rises; Asa waits.
                ThirdPersonCamera.Instance?.PlayCinematic(transform, new Vector3(3f, 1.0f, 6.5f), new Vector3(-2.2f, 2.4f, 7.5f), 2.6f, 2.5f);
                if (PlayerController.Instance != null) { PlayerController.Instance.InputLocked = true; _lockedPlayer = true; }
            }
            else if (_lockedPlayer && PlayerController.Instance != null)
            {
                PlayerController.Instance.InputLocked = false;
                _lockedPlayer = false;
            }
        }

        private void Animate()
        {
            float target = Current == State.SweepWindUp || Current == State.SlamWindUp ? 1f : Current == State.Stagger ? 0f : 0.25f;
            if (Current == State.Dormant || Current == State.Freed) target = 0f;
            _eyeGlow = Mathf.MoveTowards(_eyeGlow, target, Time.deltaTime * 4f);
            for (int i = 0; i < _eyes.Count; i++)
            {
                var r = _eyes[i];
                if (r == null) continue;
                r.transform.localScale = _eyeScale[i] * (1f + 1.4f * _eyeGlow);
                r.GetPropertyBlock(_mpb);
                Color hot = _parryable || Current == State.SlamWindUp ? new Color(4f, 1.4f, 0.4f) : new Color(3.2f, 0.6f, 0.4f);
                _mpb.SetColor(ColorId, Color.Lerp(new Color(0.5f, 0.45f, 0.4f), hot, _eyeGlow));
                r.SetPropertyBlock(_mpb);
            }
            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - Time.deltaTime * 7f);
                foreach (var r in bodyRenderers)
                {
                    if (r == null || _eyes.Contains(r)) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(EmissionId, Color.white * (_flash * _flash * 0.7f));
                    r.SetPropertyBlock(_mpb);
                }
            }
            if (body == null) return;
            _react.StripPose(body);
            // Poses: kneeling statue, rising, rearing for the sweep (twist) or slam (lean back), reeling.
            Vector3 pos = Vector3.zero;
            Quaternion rot = Quaternion.identity;
            float k = 1f - Mathf.Exp(-10f * Time.deltaTime);
            switch (Current)
            {
                case State.Dormant: pos = new Vector3(0f, -0.9f, 0f); rot = Quaternion.Euler(28f, 0f, 0f); break;
                case State.Freed: pos = new Vector3(0f, -0.9f, 0f); rot = Quaternion.Euler(20f, 0f, 0f); k *= 0.3f; break;
                case State.Rising:
                    float u = Mathf.SmoothStep(0f, 1f, _stateTime / 2f);
                    pos = new Vector3(0f, Mathf.Lerp(-0.9f, 0f, u), 0f);
                    rot = Quaternion.Euler(Mathf.Lerp(28f, -10f, u) + Mathf.Sin(_stateTime * 40f) * 1.5f * (1f - u), 0f, 0f);
                    break;
                case State.SweepWindUp:
                    float w = Mathf.Clamp01(_stateTime / (sweepWindUp * _tempo));
                    rot = Quaternion.Euler(-6f, -70f * w, 0f);
                    break;
                case State.Sweep: rot = Quaternion.Euler(8f, 80f, 0f); k = 1f - Mathf.Exp(-30f * Time.deltaTime); break;
                case State.SlamWindUp:
                    float v = Mathf.Clamp01(_stateTime / (slamWindUp * _tempo));
                    rot = Quaternion.Euler(-30f * v, 0f, 0f); pos = new Vector3(0f, 0.35f * v, 0f);
                    break;
                case State.Slam: rot = Quaternion.Euler(38f, 0f, 0f); pos = new Vector3(0f, -0.35f, 0f); k = 1f - Mathf.Exp(-35f * Time.deltaTime); break;
                case State.Stagger: rot = Quaternion.Euler(-18f + Mathf.Sin(_stateTime * 9f) * 6f, Mathf.Sin(_stateTime * 5f) * 10f, Mathf.Sin(_stateTime * 7f) * 6f); break;
                case State.Shatter: rot = Quaternion.Euler(-25f, 0f, Mathf.Sin(_stateTime * 30f) * 4f); break;
                default:
                    // A heavy, swaying walk.
                    float t = Time.time * 3.2f / _tempo;
                    rot = Quaternion.Euler(4f, 0f, Mathf.Sin(t) * 3.5f); pos = new Vector3(0f, Mathf.Abs(Mathf.Sin(t)) * 0.08f, 0f);
                    break;
            }
            body.localPosition = Vector3.Lerp(body.localPosition, pos, k);
            body.localRotation = Quaternion.Slerp(body.localRotation, rot, k);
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
}
