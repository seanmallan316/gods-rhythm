using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A Hush Sentry: a tall hooded keeper of the silence that drifts along a patrol loop. It sees in a cone
    /// in front of its pale eyes (shown by a faint eye light on the ground) and hears running, rolling,
    /// hard landings and songs. Seeing Asa fills a suspicion meter shown above it as "?"; when the meter is
    /// full it turns to "!" and gives chase. If it reaches him he is caught (no damage: the stage fades
    /// out and puts him back at the last checkpoint). Lose it and it searches, then returns to its post.
    ///
    /// Movement is simple and kinematic: straight lines between patrol points (designed on flat walkways),
    /// snapped to the floor, and careful steps (no walking off edges or into walls) while investigating.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HushSentry : MonoBehaviour
    {
        public enum State { Patrol, Suspicious, Investigate, Alert, Search, Return, Calm }

        private static readonly List<HushSentry> AllSentries = new List<HushSentry>();
        public static IReadOnlyList<HushSentry> All => AllSentries;
        private static readonly RaycastHit[] Hits = new RaycastHit[24];
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static Texture2D _disc;
        private static GUIStyle _glyph;

        [Header("Patrol (world points)")]
        public Vector3[] patrol = new Vector3[0];
        [Tooltip("Walk the points there and back instead of round in a loop.")]
        public bool pingPong;
        public float walkSpeed = 1.45f;
        public float runSpeed = 3.7f;
        [Tooltip("Pause at each patrol point, looking around (seconds).")]
        public float waitAtPoint = 1.6f;
        public float turnSpeed = 200f;

        [Header("Senses")]
        public float sightRange = 10f;
        [Tooltip("Half the width of the vision cone (degrees).")]
        public float sightHalfAngle = 46f;
        public float eyeHeight = 1.72f;
        [Tooltip("Closer than this it notices Asa whichever way it faces (unless he is hidden).")]
        public float closeRange = 1.6f;
        [Tooltip("A crouched Asa is only seen within this fraction of the sight range.")]
        public float crouchSightScale = 0.6f;
        public float hearingScale = 1f;
        [Tooltip("It only leaves its post to investigate this far (metres from the middle of its patrol).")]
        public float leashRadius = 14f;

        [Header("Suspicion")]
        public float suspicionRiseNear = 2.4f;
        public float suspicionRiseFar = 0.65f;
        public float suspicionDecay = 0.2f;
        [Range(0f, 1f)] public float suspiciousAt = 0.3f;
        public float catchRadius = 1.35f;

        [Header("Parts (assigned by the builder)")]
        [Tooltip("The model (it bobs and sways; the root does the moving and turning).")]
        public Transform body;
        public Light eyeLight;
        [Tooltip("Glowing eye slits (HelixGlow), tinted with the mood.")]
        public Renderer[] eyeGlows = new Renderer[0];
        [Tooltip("Where the ? / ! icon floats (optional).")]
        public Transform iconAnchor;

        [Header("Look extras (assigned by the builder, optional)")]
        [Tooltip("The lantern hanging from the belt: it swings behind the sentry's drift.")]
        public Transform lantern;
        [Tooltip("The small light inside the lantern (it flickers).")]
        public Light lanternLight;
        [Tooltip("Alpha-blended particle material for the smoky trailing hem (none = no smoke).")]
        public Material smokeMaterial;
        [Tooltip("Where the smoke trails from (default: the body).")]
        public Transform smokeAnchor;
        public Color smokeColour = new Color(0.6f, 0.56f, 0.7f, 0.3f);

        [Header("Colours")]
        public Color calmEye = new Color(0.72f, 0.82f, 1f);
        public Color suspiciousEye = new Color(1f, 0.78f, 0.35f);
        public Color alertEye = new Color(1f, 0.3f, 0.25f);
        public Color freedEye = new Color(1f, 0.9f, 0.62f);

        public State Current { get; private set; } = State.Patrol;
        /// <summary>0..1: 1 = alerted.</summary>
        public float Suspicion { get; private set; }

        private Vector3 _spawnPos;
        private Quaternion _spawnRot;
        private Vector3 _home;
        private float _homeY;
        private int _index, _dir = 1;
        private float _wait;
        private Vector3 _lastSeen, _investigateAt;
        private float _lastSeenTime = -99f, _stateTime, _blocked, _stuck;
        private float _lookBase;
        private float _bob;
        private float _eyeLightBase = 2.5f;
        private Color _eyeShown;
        private MaterialPropertyBlock _mpb;
        private float _alertPop;
        // Look extras (visual only).
        private Quaternion _lanternRest = Quaternion.identity;
        private float _lanternLightBase = 1.2f;
        private Vector3 _lastPos;
        private Vector2 _lanternSwing;
        private ParticleSystem _smoke;

        private void Awake()
        {
            _spawnPos = transform.position;
            _spawnRot = transform.rotation;
            _mpb = new MaterialPropertyBlock();
            if (eyeLight != null) _eyeLightBase = eyeLight.intensity;
            ComputeHome();
            _index = patrol != null && patrol.Length > 1 ? 1 : 0;
            _eyeShown = calmEye;
            _bob = Random.value * 10f;
            _lastPos = transform.position;
            if (lantern != null) _lanternRest = lantern.localRotation;
            if (lanternLight != null) _lanternLightBase = lanternLight.intensity;
            if (smokeMaterial != null) _smoke = BuildSmoke();
        }

        /// <summary>The wispy smoke that trails from the hem (world space, so it streams behind the drift).</summary>
        private ParticleSystem BuildSmoke()
        {
            Transform at = smokeAnchor != null ? smokeAnchor : (body != null ? body : transform);
            var ps = CastPresence.CreateMist(at, smokeMaterial, "Hem Smoke", Vector3.zero, 70);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.16f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.65f);
            main.startColor = smokeColour;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.01f;
            var em = ps.emission; em.enabled = true; em.rateOverTime = 16f;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.28f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            CastPresence.FadeInOut(ps, 0.15f, 2.2f);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.15f; noise.frequency = 0.8f;
            ps.Play();
            return ps;
        }

        private void OnEnable() { if (!AllSentries.Contains(this)) AllSentries.Add(this); }
        private void OnDisable() { AllSentries.Remove(this); }

        private void ComputeHome()
        {
            if (patrol == null || patrol.Length == 0) { _home = transform.position; _homeY = _home.y; return; }
            Vector3 sum = Vector3.zero;
            foreach (var p in patrol) sum += p;
            _home = sum / patrol.Length;
            _homeY = patrol[0].y;
        }

        // ------------------------------------------------------------ static API

        /// <summary>A noise: every sentry within the radius (times its hearing) comes to look.</summary>
        public static void HearNoise(Vector3 at, float radius)
        {
            for (int i = 0; i < AllSentries.Count; i++)
            {
                var s = AllSentries[i];
                if (s == null || !s.isActiveAndEnabled) continue;
                if (s.Current == State.Calm || s.Current == State.Alert) continue;
                float r = radius * s.hearingScale;
                if ((s.transform.position - at).sqrMagnitude > r * r) continue;
                if (Mathf.Abs(at.y - s.transform.position.y) > 3.5f) continue; // a floor away: muffled
                s.Suspicion = Mathf.Max(s.Suspicion, s.suspiciousAt);
                s._lastSeen = at;
                s.StartInvestigate(at);
            }
        }

        /// <summary>Everyone back to their starting post, calm (after a respawn or leaving the stage).</summary>
        public static void ResetAll()
        {
            for (int i = 0; i < AllSentries.Count; i++)
            {
                var s = AllSentries[i];
                if (s == null || s.Current == State.Calm) continue;
                s.transform.SetPositionAndRotation(s._spawnPos, s._spawnRot);
                s._index = s.patrol != null && s.patrol.Length > 1 ? 1 : 0;
                s._dir = 1;
                s._wait = 0f;
                s.Suspicion = 0f;
                s.Enter(State.Patrol);
            }
        }

        /// <summary>The song is free: the sentries stop, soften and listen.</summary>
        public static void CalmAll(bool withEffects)
        {
            for (int i = 0; i < AllSentries.Count; i++)
            {
                var s = AllSentries[i];
                if (s == null) continue;
                s.Suspicion = 0f;
                s.Enter(State.Calm);
                if (withEffects && s.isActiveAndEnabled)
                {
                    GameFX.ColourBurst(s.transform.position + Vector3.up * 1.6f, GameFX.HelixPalette(), 24);
                    GameAudio.Play(GameAudio.Sfx.HuskFreed, s.transform.position, 0.6f, 1.15f);
                }
            }
        }

        /// <summary>Another sentry raised the alarm: those close by come to the spot.</summary>
        private static void AlarmNearby(HushSentry from, Vector3 at)
        {
            for (int i = 0; i < AllSentries.Count; i++)
            {
                var s = AllSentries[i];
                if (s == null || s == from || !s.isActiveAndEnabled) continue;
                if (s.Current == State.Calm || s.Current == State.Alert) continue;
                if ((s.transform.position - from.transform.position).sqrMagnitude > 14f * 14f) continue;
                s.Suspicion = Mathf.Max(s.Suspicion, 0.6f);
                s._lastSeen = at;
                s.StartInvestigate(at);
            }
        }

        // ------------------------------------------------------------ update

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _stateTime += dt;
            _alertPop = Mathf.MoveTowards(_alertPop, 0f, dt * 2.5f);

            var pc = PlayerController.Instance;
            bool live = Current != State.Calm && pc != null && (FortressStage.Instance == null || FortressStage.Active) &&
                        !FortressStage.InGrace && !FortressStage.IsCatching;
            Vector3 seenAt = Vector3.zero;
            bool sees = live && CanSeePlayer(pc, out seenAt);
            if (sees)
            {
                _lastSeen = seenAt;
                _lastSeenTime = Time.time;
                float range = Mathf.Max(0.5f, sightRange * (pc.IsCrouching ? crouchSightScale : 1f));
                Vector3 flat = seenAt - transform.position; flat.y = 0f;
                float rate = Mathf.Lerp(suspicionRiseNear, suspicionRiseFar, Mathf.Clamp01(flat.magnitude / range));
                if (Current == State.Investigate || Current == State.Search) rate *= 1.5f;
                Suspicion = Mathf.Min(1f, Suspicion + rate * dt);
            }
            else if (Current != State.Alert)
                Suspicion = Mathf.Max(0f, Suspicion - suspicionDecay * dt);

            switch (Current)
            {
                case State.Patrol:
                    DoPatrol(dt);
                    if (sees && Suspicion >= suspiciousAt) Enter(State.Suspicious);
                    break;

                case State.Suspicious:
                    Face(_lastSeen, dt);
                    if (Suspicion >= 1f) Enter(State.Alert);
                    else if (!sees && Time.time - _lastSeenTime > 1.2f) StartInvestigate(_lastSeen);
                    else if (Suspicion <= 0.02f) Enter(State.Return);
                    break;

                case State.Investigate:
                    if (sees && Suspicion >= 1f) { Enter(State.Alert); break; }
                    if (sees) { Face(_lastSeen, dt); break; } // stop and stare
                    if (MoveToward(_investigateAt, walkSpeed * 1.25f, dt, careful: true) || _stateTime > 12f) Enter(State.Search);
                    break;

                case State.Alert:
                    if (!live) { Enter(State.Return); break; }
                    if (sees && pc != null && Mathf.Abs(pc.transform.position.y - transform.position.y) < 1.6f)
                    {
                        Vector3 d = pc.transform.position - transform.position; d.y = 0f;
                        if (d.magnitude <= catchRadius) { FortressStage.Catch("A Hush Sentry caught you!"); break; }
                    }
                    MoveToward(sees ? pc.transform.position : _lastSeen, runSpeed, dt, careful: true);
                    if (!sees && Time.time - _lastSeenTime > 3f) { Suspicion = 0.6f; Enter(State.Search); }
                    break;

                case State.Search:
                    LookAround(dt, 70f);
                    if (sees && Suspicion >= 1f) Enter(State.Alert);
                    else if (sees && Suspicion >= suspiciousAt) Enter(State.Suspicious);
                    else if (_stateTime > 4.5f) Enter(State.Return);
                    break;

                case State.Return:
                    if (sees && Suspicion >= suspiciousAt) { Enter(State.Suspicious); break; }
                    DoReturn(dt);
                    break;

                case State.Calm:
                    break;
            }

            Animate(dt);
        }

        private void Enter(State s)
        {
            if (s == State.Alert && Current != State.Alert)
            {
                Suspicion = 1f;
                _alertPop = 1f;
                GameAudio.Play(GameAudio.Sfx.HuskAlert, transform.position, 1f, 0.75f);
                HUD.Caption("[A sentry's silence breaks: it has seen you]", 1.6f);
                AlarmNearby(this, _lastSeen);
            }
            if (s == State.Suspicious && Current == State.Patrol)
                GameAudio.Play(GameAudio.Sfx.HuskWindup, transform.position, 0.45f, 1.5f);
            if (s == State.Search || s == State.Suspicious) _lookBase = transform.eulerAngles.y;
            Current = s;
            _stateTime = 0f;
            _blocked = 0f;
            _stuck = 0f;
        }

        private void StartInvestigate(Vector3 at)
        {
            if (Current == State.Calm || Current == State.Alert) return;
            Vector3 fromHome = at - _home; fromHome.y = 0f;
            bool reachable = fromHome.magnitude <= leashRadius && Mathf.Abs(at.y - _homeY) < 1.6f;
            if (!reachable)
            {
                // Can't get there: stand and stare toward it.
                _lastSeen = at;
                _lastSeenTime = Time.time;
                if (Current != State.Suspicious) Enter(State.Suspicious);
                return;
            }
            _investigateAt = at;
            Enter(State.Investigate);
        }

        // ------------------------------------------------------------ patrol and movement

        private void DoPatrol(float dt)
        {
            if (patrol == null || patrol.Length == 0) { LookAround(dt, 40f); return; }
            if (_wait > 0f)
            {
                _wait -= dt;
                LookAround(dt, 40f);
                return;
            }
            Vector3 target = patrol[Mathf.Clamp(_index, 0, patrol.Length - 1)];
            if (MoveToward(target, walkSpeed, dt, careful: false))
            {
                _wait = waitAtPoint;
                _lookBase = transform.eulerAngles.y;
                _stateTime = 0f;
                if (patrol.Length > 1)
                {
                    if (pingPong)
                    {
                        if (_index + _dir >= patrol.Length || _index + _dir < 0) _dir = -_dir;
                        _index += _dir;
                    }
                    else _index = (_index + 1) % patrol.Length;
                }
            }
        }

        private void DoReturn(float dt)
        {
            if (patrol == null || patrol.Length == 0) { Enter(State.Patrol); return; }
            int nearest = 0;
            float best = float.MaxValue;
            for (int i = 0; i < patrol.Length; i++)
            {
                float d = (patrol[i] - transform.position).sqrMagnitude;
                if (d < best) { best = d; nearest = i; }
            }
            Vector3 before = transform.position;
            if (MoveToward(patrol[nearest], walkSpeed, dt, careful: false))
            {
                _index = nearest;
                _wait = 0.5f;
                Enter(State.Patrol);
                return;
            }
            // Stuck (a wall in the straight line home): give it a moment, then slip back to the post.
            if ((transform.position - before).sqrMagnitude < 1e-6f) _stuck += dt; else _stuck = 0f;
            if (_stuck > 4f)
            {
                transform.position = patrol[nearest];
                _index = nearest;
                Enter(State.Patrol);
            }
        }

        /// <summary>Turns toward and steps to a point. True when there (or, careful, when blocked for a moment).</summary>
        private bool MoveToward(Vector3 target, float speed, float dt, bool careful)
        {
            Vector3 pos = transform.position;
            Vector3 to = target - pos; to.y = 0f;
            float d = to.magnitude;
            if (d < 0.3f) return true;
            Vector3 dir = to / d;
            TurnToward(dir, dt);
            Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
            float facing = Vector3.Dot(fwd, dir);
            if (facing < 0.4f) return false; // turn on the spot first
            float step = Mathf.Min(d, speed * dt * Mathf.Clamp01(facing * 1.2f));
            if (careful && Blocked(pos, dir, step))
            {
                _blocked += dt;
                return _blocked > 0.6f;
            }
            _blocked = 0f;
            Vector3 next = pos + dir * step;
            next.y = GroundY(next, pos.y);
            transform.position = next;
            return false;
        }

        private void Face(Vector3 point, float dt)
        {
            Vector3 to = point - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f) TurnToward(to.normalized, dt);
        }

        private void TurnToward(Vector3 dir, float dt)
        {
            if (dir.sqrMagnitude < 1e-4f) return;
            var want = Quaternion.LookRotation(dir, Vector3.up);
            float sp = Current == State.Alert ? turnSpeed * 1.6f : turnSpeed;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, sp * dt);
        }

        private void LookAround(float dt, float amplitude)
        {
            float yaw = _lookBase + Mathf.Sin(_stateTime * 1.3f) * amplitude;
            var want = Quaternion.Euler(0f, yaw, 0f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * 0.5f * dt);
        }

        private bool Blocked(Vector3 pos, Vector3 dir, float step)
        {
            // A wall ahead at knee and chest height.
            if (Cast(pos + Vector3.up * 0.5f, dir, 0.55f + step, out _)) return true;
            if (Cast(pos + Vector3.up * 1.3f, dir, 0.55f + step, out _)) return true;
            // No floor ahead (an edge): don't walk off it.
            Vector3 ahead = pos + dir * (0.6f + step) + Vector3.up * 0.8f;
            if (!Cast(ahead, Vector3.down, 1.6f, out RaycastHit g)) return true;
            return Mathf.Abs(g.point.y - pos.y) > 0.6f;
        }

        private float GroundY(Vector3 p, float currentY)
        {
            if (Cast(new Vector3(p.x, currentY + 1.2f, p.z), Vector3.down, 2.6f, out RaycastHit g) && Mathf.Abs(g.point.y - currentY) < 0.75f)
                return Mathf.Lerp(currentY, g.point.y, 0.5f);
            return currentY;
        }

        /// <summary>Raycast that ignores this sentry, Asa and triggers. Returns the nearest hit.</summary>
        private bool Cast(Vector3 origin, Vector3 dir, float len, out RaycastHit best)
        {
            best = default;
            var pc = PlayerController.Instance;
            int n = Physics.RaycastNonAlloc(origin, dir, Hits, len, ~0, QueryTriggerInteraction.Ignore);
            float bd = float.MaxValue;
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                if (c == null || c.transform.IsChildOf(transform)) continue;
                if (pc != null && c.transform.IsChildOf(pc.transform)) continue;
                if (Hits[i].distance < bd) { bd = Hits[i].distance; best = Hits[i]; any = true; }
            }
            return any;
        }

        // ------------------------------------------------------------ senses

        private bool CanSeePlayer(PlayerController pc, out Vector3 at)
        {
            at = pc.transform.position;
            if (pc.IsOnBoat || HidingSpot.PlayerHidden) return false;
            if (pc.Health != null && pc.Health.IsDead) return false;
            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            Vector3 target = at + Vector3.up * (pc.IsCrouching ? 0.45f : 0.95f);
            Vector3 to = target - eye;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float hd = flat.magnitude;
            if (hd > 0.01f)
            {
                bool close = hd <= closeRange && Mathf.Abs(to.y) < 2f;
                if (!close)
                {
                    float range = sightRange * (pc.IsCrouching ? crouchSightScale : 1f);
                    if (to.magnitude > range) return false;
                    Vector3 fwd = transform.forward; fwd.y = 0f;
                    if (Vector3.Angle(fwd, flat) > sightHalfAngle) return false;
                    float elev = Mathf.Atan2(to.y, hd) * Mathf.Rad2Deg; // + up, - down
                    if (elev > 30f || elev < -50f) return false;
                }
            }
            return ClearLine(eye, target, pc);
        }

        private bool ClearLine(Vector3 from, Vector3 to, PlayerController pc)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.01f) return true;
            int n = Physics.RaycastNonAlloc(from, d / len, Hits, len - 0.05f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                if (c == null) continue;
                if (c.transform.IsChildOf(transform) || c.transform.IsChildOf(pc.transform)) continue;
                if (c.GetComponentInParent<HushSentry>() != null) continue; // other sentries don't block the view
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------ look

        private void Animate(float dt)
        {
            _bob += dt;
            if (body != null)
            {
                // Drifting hover: a slow bob, a lean into the walk, a shiver when alerted.
                float bob = Mathf.Sin(_bob * (Current == State.Alert ? 5f : 2.1f)) * 0.05f;
                float lean = Current == State.Alert ? 10f : (Current == State.Patrol || Current == State.Return || Current == State.Investigate) ? 4f : 0f;
                float shiver = _alertPop > 0f ? Mathf.Sin(Time.time * 60f) * 4f * _alertPop : 0f;
                if (Current == State.Calm) { bob = Mathf.Sin(_bob * 1.2f) * 0.07f; lean = -6f; } // swaying, head lifted, listening
                body.localPosition = new Vector3(0f, 0.12f + bob + _alertPop * 0.15f, 0f);
                body.localRotation = Quaternion.Euler(lean + Mathf.Sin(_bob * 0.9f + 1.1f) * 1.2f, 0f, Mathf.Sin(_bob * 1.3f) * 2.6f + shiver);
            }

            // The lantern trails behind the drift like a pendulum and swings a little at rest; its flame flickers.
            Vector3 vel = (transform.position - _lastPos) / Mathf.Max(dt, 1e-4f);
            _lastPos = transform.position;
            if (vel.sqrMagnitude > 36f) vel = Vector3.zero; // a teleport back to the post, not a movement
            Vector3 lv = transform.InverseTransformDirection(vel);
            Vector2 wantSwing = new Vector2(-lv.z * 7f, lv.x * 7f);
            _lanternSwing = Vector2.Lerp(_lanternSwing, wantSwing, 1f - Mathf.Exp(-3.5f * dt));
            if (lantern != null)
                lantern.localRotation = _lanternRest * Quaternion.Euler(_lanternSwing.x + Mathf.Sin(_bob * 2.1f) * 4f, 0f, _lanternSwing.y + Mathf.Sin(_bob * 1.7f + 0.5f) * 3f + _alertPop * Mathf.Sin(Time.time * 40f) * 6f);
            if (lanternLight != null)
                lanternLight.intensity = _lanternLightBase * (0.82f + 0.3f * Mathf.PerlinNoise(Time.time * 6f, _bob * 0.1f)) * (Current == State.Calm ? 1.2f : 1f);
            if (_smoke != null)
            {
                var em = _smoke.emission;
                em.rateOverTime = Current == State.Calm ? 6f : (Current == State.Alert ? 26f : 16f);
            }

            Color want;
            switch (Current)
            {
                case State.Alert: want = alertEye; break;
                case State.Calm: want = freedEye; break;
                case State.Patrol:
                case State.Return: want = Color.Lerp(calmEye, suspiciousEye, Suspicion); break;
                default: want = Color.Lerp(suspiciousEye, alertEye, Mathf.Clamp01((Suspicion - 0.5f) * 2f)); break;
            }
            _eyeShown = Color.Lerp(_eyeShown, want, 1f - Mathf.Exp(-8f * dt));
            if (eyeLight != null)
            {
                eyeLight.color = _eyeShown;
                eyeLight.intensity = Current == State.Calm ? _eyeLightBase * 0.35f : _eyeLightBase * (Current == State.Alert ? 1.5f : 1f);
            }
            if (eyeGlows != null)
                foreach (var r in eyeGlows)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(ColorId, _eyeShown * (Current == State.Alert ? 1.6f : 1f));
                    r.SetPropertyBlock(_mpb);
                }
        }

        private void OnGUI()
        {
            if (Current == State.Calm) return;
            if (Current == State.Patrol && Suspicion < 0.03f) return;
            if (Current == State.Return && Suspicion < 0.03f) return;
            if (HUD.Hidden || TitleScreen.Active || FortressStage.IsCatching) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 anchor = iconAnchor != null ? iconAnchor.position : transform.position + Vector3.up * 2.55f;
            Vector3 sp = cam.WorldToScreenPoint(anchor);
            if (sp.z <= 0.2f || sp.z > 45f) return;

            if (_disc == null) _disc = MakeDisc(64);
            if (_glyph == null)
                _glyph = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };

            bool alert = Current == State.Alert;
            float scale = Screen.height / 1080f * Mathf.Clamp(14f / sp.z, 0.6f, 1.35f) * (1f + _alertPop * 0.5f);
            float size = 48f * scale;
            var r = new Rect(sp.x - size * 0.5f, Screen.height - sp.y - size, size, size);
            var prev = GUI.color;

            // Dark disc, then the meter filling up from the bottom, then the glyph.
            GUI.color = new Color(0.08f, 0.08f, 0.12f, 0.7f);
            GUI.DrawTexture(r, _disc);
            float fill = alert ? 1f : Mathf.Clamp01(Suspicion);
            if (fill > 0.01f)
            {
                float h = r.height * fill;
                GUI.BeginGroup(new Rect(r.x, r.yMax - h, r.width, h));
                GUI.color = alert ? new Color(0.95f, 0.25f, 0.2f, 0.95f) : new Color(1f, 0.74f, 0.28f, 0.9f);
                GUI.DrawTexture(new Rect(0f, h - r.height, r.width, r.height), _disc);
                GUI.EndGroup();
            }
            _glyph.fontSize = Mathf.Max(10, Mathf.RoundToInt(size * 0.66f));
            GUI.color = Color.white;
            GUI.Label(r, alert ? "!" : "?", _glyph);
            GUI.color = prev;
        }

        private static Texture2D MakeDisc(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Sentry Icon Disc", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((1f - d) * size * 0.5f); // anti-aliased edge
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.7f, 0.8f, 1f, 0.7f);
            if (patrol != null)
                for (int i = 0; i < patrol.Length; i++)
                {
                    Gizmos.DrawWireSphere(patrol[i], 0.3f);
                    if (i + 1 < patrol.Length || !pingPong) Gizmos.DrawLine(patrol[i], patrol[(i + 1) % patrol.Length]);
                }
            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            Vector3 f = transform.forward;
            Gizmos.DrawLine(eye, eye + Quaternion.Euler(0f, sightHalfAngle, 0f) * f * sightRange);
            Gizmos.DrawLine(eye, eye + Quaternion.Euler(0f, -sightHalfAngle, 0f) * f * sightRange);
        }
    }
}
