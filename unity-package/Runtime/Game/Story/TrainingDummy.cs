using System;
using GodsRhythm.Core;
using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// One piece of Teodor's training ground (see <see cref="ChapterOne"/>):
    /// - Dummy: a straw practice dummy on a post. Every staff hit knocks it into a springy wobble with a
    ///   puff of straw (gold notes on a perfect, on-beat hit).
    /// - SpinTarget: a totem with a crown of paddles and bells. A charged spin sets it whirling and ringing;
    ///   other hits only nudge it.
    /// - SwingingLog: a log hung from a frame that swings at Asa on the beat. It is an <see cref="IParryable"/>:
    ///   meet it with a swing as it arrives and it rebounds; flinch and it bowls her over (a shove, no damage).
    ///   The swing is locked to the beat clock: a 6-beat cycle, released on beat 2 and arriving on beat 3.
    /// Hits and parries are announced through static events so the story can count them.
    /// </summary>
    public sealed class TrainingDummy : MonoBehaviour, IHittable, IParryable
    {
        public enum Kind { Dummy, SpinTarget, SwingingLog }

        /// <summary>Any training piece was struck by the staff (the dummy, the swing).</summary>
        public static event Action<TrainingDummy, SwingInfo> Struck;
        /// <summary>The swinging log was parried (true = on the beat).</summary>
        public static event Action<TrainingDummy, bool> LogParried;
        /// <summary>The swinging log knocked Asa over.</summary>
        public static event Action<TrainingDummy> LogHitPlayer;

        public Kind kind = Kind.Dummy;

        [Header("Dummy")]
        [Tooltip("Pivot at the top of the post: the straw body tilts and springs back around it.")]
        public Transform wobble;
        public float wobbleDegrees = 22f;
        public float spring = 90f, damping = 7f;

        [Header("Spin target")]
        [Tooltip("The crown that whirls round its local Y when a spin hits it.")]
        public Transform spinner;

        [Header("Swinging log")]
        [Tooltip("Hinge on the cross beam; the log swings round its local X (positive = away, toward -Z).")]
        public Transform logPivot;
        [Tooltip("The log itself (its position is where the parry happens).")]
        public Transform logBody;
        public float swingDegrees = 58f;
        [Tooltip("How close (horizontal, metres) to the bottom of the swing Asa must be for the log to reach her.")]
        public float strikeRadius = 1.7f;
        [Tooltip("Parry window around the arrival (seconds early / late).")]
        public float parryEarly = 0.24f, parryLate = 0.12f;

        // Dummy spring (world-space tilt axis and angle).
        private Quaternion _restRot = Quaternion.identity;
        private Vector3 _tiltAxis = Vector3.right;
        private float _tilt, _tiltVel;
        private Vector3 _restScale = Vector3.one;
        private float _squash;

        // Spinner.
        private float _spinSpeed;
        private float _hintAt;

        // Log.
        private const int CycleBeats = 6;
        private const float ReleaseBeat = 2f, ArriveBeat = 3f;
        private int _parriedCycle = int.MinValue, _resolvedCycle = int.MinValue, _creakAt = int.MinValue;

        private void Awake()
        {
            if (wobble != null) { _restRot = wobble.rotation; _restScale = wobble.localScale; }
        }

        private void OnEnable() { if (kind == Kind.SwingingLog) EnemyRegistry.Register(this); }
        private void OnDisable() { EnemyRegistry.Unregister(this); }

        private void Update()
        {
            float dt = Time.deltaTime;
            switch (kind)
            {
                case Kind.Dummy: UpdateWobble(dt); break;
                case Kind.SpinTarget: UpdateSpinner(dt); UpdateWobble(dt); break;
                case Kind.SwingingLog: UpdateLog(); break;
            }
        }

        // ------------------------------------------------------------------ hits

        public bool TakeHit(int damage, Vector3 from, SwingInfo swing, out bool killed)
        {
            killed = false;
            if (kind == Kind.SwingingLog) return false; // the log is parried, not struck

            Vector3 at = transform.position + Vector3.up * 1.2f;
            Vector3 push = at - from;
            push.y = 0f;
            if (push.sqrMagnitude < 0.0001f) push = transform.forward;
            push.Normalize();
            bool perfect = swing.Grade == BeatGrade.Perfect;
            bool heavy = swing.Kind != SwingKind.Basic;

            if (kind == Kind.SpinTarget)
            {
                if (swing.Kind == SwingKind.Spin)
                {
                    _spinSpeed = perfect ? 1440f : 1080f;
                    Kick(push, 0.5f);
                    GameAudio.Play(GameAudio.Sfx.Parry, at, 0.6f, perfect ? 1.8f : 1.55f);
                    GameFX.Ring(transform.position + Vector3.up * 0.2f, new Color(1f, 0.85f, 0.45f), 6f, 40, 0.3f);
                    GameFX.Notes(at + Vector3.up * 0.6f, new Color(1f, 0.85f, 0.45f), perfect ? 10 : 6);
                    if (perfect) GameFX.ColourBurst(at + Vector3.up * 0.5f, GameFX.HelixPalette(), 30);
                }
                else
                {
                    _spinSpeed = Mathf.Max(_spinSpeed, 160f);
                    Kick(push, 0.35f);
                    if (Time.time > _hintAt)
                    {
                        _hintAt = Time.time + 6f;
                        HUD.ShowMessage($"It barely turns. Hold {GameInput.AttackKey} until the staff glows, then let go to spin!", 2.5f);
                    }
                }
            }
            else
            {
                Kick(push, heavy ? 1.4f : 1f);
                GameFX.Dust(at - Vector3.up * 0.2f, heavy ? 8 : 4, 0.25f, 0.8f);
                if (perfect) GameFX.Notes(at + Vector3.up * 0.4f, new Color(1f, 0.85f, 0.45f), 4);
                GameAudio.Play(GameAudio.Sfx.BushRustle, at, 0.6f, 1.2f);
            }

            Struck?.Invoke(this, swing);
            return true;
        }

        private void Kick(Vector3 pushDir, float strength)
        {
            _tiltAxis = Vector3.Cross(Vector3.up, pushDir).normalized;
            if (_tiltAxis.sqrMagnitude < 0.01f) _tiltAxis = Vector3.right;
            _tiltVel += wobbleDegrees * 9f * strength;
            _squash = Mathf.Max(_squash, 0.12f * strength);
        }

        private void UpdateWobble(float dt)
        {
            if (wobble == null) return;
            // Damped spring back to upright.
            float acc = -spring * _tilt - damping * _tiltVel;
            _tiltVel += acc * dt;
            _tilt += _tiltVel * dt;
            _tilt = Mathf.Clamp(_tilt, -wobbleDegrees * 1.6f, wobbleDegrees * 1.6f);
            wobble.rotation = Quaternion.AngleAxis(_tilt, _tiltAxis) * _restRot;
            _squash = Mathf.MoveTowards(_squash, 0f, dt * 0.8f);
            float s = Mathf.Sin(Time.time * 40f) * _squash;
            wobble.localScale = Vector3.Scale(_restScale, new Vector3(1f + s, 1f - s, 1f + s));
        }

        private void UpdateSpinner(float dt)
        {
            if (spinner == null) return;
            _spinSpeed = Mathf.MoveTowards(_spinSpeed, 0f, dt * (180f + _spinSpeed * 0.6f));
            spinner.Rotate(0f, _spinSpeed * dt, 0f, Space.Self);
            // Bells: a soft chime now and then while it whirls.
            if (_spinSpeed > 400f && UnityEngine.Random.value < dt * 6f)
                GameAudio.Play(GameAudio.Sfx.Parry, spinner.position, 0.18f, UnityEngine.Random.Range(1.7f, 2.1f));
        }

        // ------------------------------------------------------------------ the swinging log

        private static double CurrentBeat()
        {
            var s = GameSession.Instance;
            if (s != null && s.Beat != null) return s.Beat.CurrentBeat;
            return Time.time / 0.625;
        }

        private static float SecondsPerBeat()
        {
            var s = GameSession.Instance;
            return s != null && s.Beat != null ? (float)s.Beat.SecondsPerBeat : 0.625f;
        }

        private int Cycle(double beat) => (int)Math.Floor(beat / CycleBeats);
        private float Phase(double beat) => (float)(beat - Math.Floor(beat / CycleBeats) * CycleBeats); // 0..6 beats

        private Vector3 StrikePoint
        {
            get
            {
                if (logPivot == null) return transform.position + Vector3.up;
                float len = logBody != null ? Vector3.Distance(logPivot.position, logBody.position) : 2.4f;
                return logPivot.position + Vector3.down * len;
            }
        }

        private bool PlayerInStrikeZone(out PlayerController pc)
        {
            pc = PlayerController.Instance;
            if (pc == null || pc.IsOnBoat) return false;
            Vector3 d = pc.transform.position - StrikePoint;
            if (Mathf.Abs(d.y + 0.9f) > 1.6f) return false; // the log hangs about chest high
            d.y = 0f;
            return d.magnitude <= strikeRadius;
        }

        /// <summary>Seconds from now until the log arrives at the bottom of this cycle (negative = it already has).</summary>
        private float SecondsToArrival(double beat) => (ArriveBeat - Phase(beat)) * SecondsPerBeat();

        private void UpdateLog()
        {
            if (logPivot == null) return;
            double beat = CurrentBeat();
            int cycle = Cycle(beat);
            float p = Phase(beat);
            bool parried = _parriedCycle == cycle;
            float A = swingDegrees;
            float angle;

            if (p < ReleaseBeat)
            {
                // Held up and back, creaking (a little tremble just before it lets go).
                float tremble = p > ReleaseBeat - 0.5f ? Mathf.Sin(Time.time * 50f) * 1.2f : 0f;
                angle = A + tremble;
                if (p > ReleaseBeat - 0.5f && _creakAt != cycle)
                {
                    _creakAt = cycle;
                    GameAudio.Play(GameAudio.Sfx.LadderCreak, logPivot.position, 0.45f, 0.8f);
                }
            }
            else if (p < ArriveBeat)
            {
                // Falls like a pendulum: slow at the top, fastest at the bottom (on the beat).
                angle = A * Mathf.Cos((p - ReleaseBeat) * Mathf.PI * 0.5f);
            }
            else if (parried)
            {
                // Knocked back up to where it started.
                float u = Mathf.Clamp01(p - ArriveBeat);
                angle = A * Mathf.Sin(u * Mathf.PI * 0.5f);
            }
            else if (p < ArriveBeat + 1f)
            {
                // Swings through Asa's side and back to the bottom...
                angle = -A * 0.55f * Mathf.Sin((p - ArriveBeat) * Mathf.PI);
            }
            else
            {
                // ...then is hauled back up for the next one.
                float u = Mathf.Clamp01(p - ArriveBeat - 1f);
                angle = A * Mathf.Sin(u * Mathf.PI * 0.5f);
            }
            logPivot.localRotation = Quaternion.Euler(angle, 0f, 0f);

            // Unparried past the late window: it bowls Asa over if she is standing in its path.
            if (p >= ArriveBeat && !parried && _resolvedCycle != cycle && -SecondsToArrival(beat) > parryLate)
            {
                _resolvedCycle = cycle;
                if (PlayerInStrikeZone(out var pc) && !pc.InputLocked)
                {
                    Vector3 away = pc.transform.position - StrikePoint;
                    away.y = 0f;
                    // The log falls from the frame's -Z side and carries on toward +Z.
                    Vector3 swingDir = logPivot.parent != null ? logPivot.parent.forward : transform.forward;
                    swingDir.y = 0f;
                    Vector3 dir = (away.normalized * 0.4f + swingDir.normalized).normalized;
                    if (pc.Motor != null) pc.Motor.ApplyKnockback(new Float2(dir.x * 5.5f, dir.z * 5.5f), 4f);
                    GameAudio.Play(GameAudio.Sfx.Bonk, pc.transform.position + Vector3.up, 0.9f, 0.8f);
                    GameFX.Dust(pc.transform.position, 6, 0.3f, 1.2f);
                    ThirdPersonCamera.Instance?.Shake(0.12f);
                    Rumble.Hit(0.8f);
                    LogHitPlayer?.Invoke(this);
                }
            }
        }

        // ------------------------------------------------------------------ IParryable

        public Vector3 ParryPosition => logBody != null ? logBody.position : StrikePoint;

        public bool CanParry
        {
            get
            {
                if (kind != Kind.SwingingLog || logPivot == null) return false;
                double beat = CurrentBeat();
                int cycle = Cycle(beat);
                if (_parriedCycle == cycle || _resolvedCycle == cycle) return false;
                float s = SecondsToArrival(beat);
                return s <= parryEarly && s >= -parryLate && PlayerInStrikeZone(out _);
            }
        }

        public bool ParryPromptVisible
        {
            get
            {
                if (kind != Kind.SwingingLog || logPivot == null) return false;
                double beat = CurrentBeat();
                int cycle = Cycle(beat);
                if (_parriedCycle == cycle || _resolvedCycle == cycle) return false;
                float s = SecondsToArrival(beat);
                return s <= parryEarly + 0.15f && s >= -parryLate && PlayerInStrikeZone(out _);
            }
        }

        public bool TryParry(bool onBeat)
        {
            if (kind != Kind.SwingingLog || logPivot == null) return false;
            double beat = CurrentBeat();
            int cycle = Cycle(beat);
            if (_parriedCycle == cycle || _resolvedCycle == cycle) return false;
            float s = SecondsToArrival(beat);
            float bonus = onBeat ? 0.08f : 0f;
            if (s > parryEarly + bonus || s < -parryLate - bonus || !PlayerInStrikeZone(out _)) return false;
            _parriedCycle = cycle;
            _resolvedCycle = cycle;
            GameAudio.Play(GameAudio.Sfx.Bonk, ParryPosition, 0.7f, 1.1f);
            GameFX.Dust(ParryPosition, 5, 0.25f, 0.8f);
            if (onBeat)
            {
                GameFX.Notes(ParryPosition + Vector3.up * 0.4f, new Color(1f, 0.85f, 0.45f), 6);
                HUD.ShowMessage("On the beat!", 0.8f);
            }
            LogParried?.Invoke(this, onBeat);
            return true;
        }
    }
}
