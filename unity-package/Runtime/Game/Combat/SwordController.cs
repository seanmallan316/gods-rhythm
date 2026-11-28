using System.Collections;
using GodsRhythm.Core.Combat;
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
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public sealed class SwordController : MonoBehaviour
    {
        [SerializeField] private CombatTuning tuning = new CombatTuning();
        public Transform swordVisual;
        [Tooltip("Glowing trail on the staff tip, shown only during a swing.")]
        public TrailRenderer trail;
        public float reach = 1.7f;
        [Range(10f, 180f)] public float arcDegrees = 110f;
        public LayerMask hitMask = ~0;

        public ComboChain Combo { get; private set; }
        public CombatTuning Tuning => tuning;

        private PlayerController _player;
        private bool _hitStopping;
        private readonly Collider[] _overlap = new Collider[16];

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            Combo = new ComboChain(tuning);
            Combo.SwingStarted += s =>
            {
                GameAudio.Play(GameAudio.Sfx.Swing, transform.position, 1f, s.Kind == SwingKind.Finisher ? 0.8f : 1f + 0.06f * s.Index);
                if (s.Kind == SwingKind.Finisher) GameAudio.Voice(GameAudio.VoiceLine.Finisher);
                else GameAudio.Voice(GameAudio.VoiceLine.Attack, 0.45f);
            };
        }

        private void Update()
        {
            if (_player.IsOnBoat || _player.IsClimbing || HUD.IsMenuOpen) return;
            var input = GameInput.Current;
            var session = GameSession.Instance;

            // The click that captures the mouse shouldn't also swing.
            bool attack = input.AttackPressed && (GameInput.CursorLocked || input.UsingGamepad);
            if (attack && !input.HelixHeld && !_player.InputLocked)
            {
                double now = AudioSettings.dspTime;
                // A parry takes priority when an enemy attack is inside its window.
                var parryable = EnemyRegistry.FindParryable(transform.position, 3.6f);
                if (parryable != null && parryable.TryParry(session != null && session.Beat.IsOnBeat(now, BeatJudge.GoodWindow)))
                {
                    GameAudio.Play(GameAudio.Sfx.Parry, transform.position);
                    Rumble.Parry();
                    ThirdPersonCamera.Instance?.Shake(0.12f);
                    Vector3 mid = Vector3.Lerp(transform.position, parryable.ParryPosition, 0.5f) + Vector3.up;
                    GameFX.Sparks(mid, transform.position, new Color(1f, 0.85f, 0.45f), 22, 7f);
                    GameFX.Ring(transform.position, new Color(1f, 0.85f, 0.45f), 7f, 40);
                    StartCoroutine(HitStop(tuning.HitStopFinisher));
                }
                else if (session != null) Combo.PressAttack(now, session.Beat);
                else Combo.PressAttack(now);
            }

            Combo.Tick(Time.deltaTime, session != null ? session.Beat : null);
            if (Combo.HitActive) CheckHits();
            AnimateSword();
        }

        private void CheckHits()
        {
            Vector3 fwd = _player.visual != null ? _player.visual.forward : transform.forward;
            Vector3 center = transform.position + Vector3.up * 0.8f + fwd * (reach * 0.5f);
            int n = Physics.OverlapSphereNonAlloc(center, reach * 0.75f, _overlap, hitMask, QueryTriggerInteraction.Collide);
            bool any = false;
            bool touched = false;
            bool killed = false;
            Vector3 contact = center;
            for (int i = 0; i < n; i++)
            {
                var c = _overlap[i];
                if (c == null || c.transform.IsChildOf(transform)) continue;
                var hittable = c.GetComponentInParent<IHittable>();
                if (hittable == null) continue;
                Vector3 to = c.transform.position - transform.position;
                to.y = 0f;
                if (Vector3.Angle(fwd, to) > arcDegrees * 0.5f && to.magnitude > 0.6f) continue;
                touched = true;
                if (hittable.TakeHit(Combo.Current.Damage, transform.position, Combo.Current, out bool k))
                {
                    any = true;
                    killed |= k;
                    contact = c.ClosestPoint(center);
                }
            }
            // One contact per swing, even if it was blocked (otherwise the next frame gets through).
            if (touched) Combo.RegisterHit();
            if (any)
            {
                bool perfect = Combo.Current.Grade == BeatGrade.Perfect;
                GameAudio.Play(GameAudio.Sfx.Hit, transform.position, 1f, perfect ? 1.25f : 1f);
                Rumble.Hit(perfect ? 1.3f : 1f);
                // Sparks at the point of contact: bigger and golden on the beat, a burst on a finisher.
                bool finisher = Combo.Current.Kind == SwingKind.Finisher;
                GameFX.Sparks(contact, transform.position, perfect ? new Color(1f, 0.82f, 0.35f) : new Color(1f, 0.95f, 0.85f),
                    finisher ? 30 : perfect ? 22 : 14, finisher ? 8f : 6f);
                if (finisher || killed) GameFX.Dust(contact - Vector3.up * 0.8f, 6, 0.4f, 1.6f);
                ThirdPersonCamera.Instance?.Shake(Combo.Current.Kind == SwingKind.Finisher ? 0.12f : 0.05f);
                StartCoroutine(HitStop(Combo.HitStopFor(Combo.Current, killed)));
            }
        }

        /// <summary>Freeze the game for a few frames on impact (the reference's key "feel" trick).</summary>
        private IEnumerator HitStop(float seconds)
        {
            if (_hitStopping) yield break;
            _hitStopping = true;
            float prev = Time.timeScale;
            Time.timeScale = 0.02f;
            yield return new WaitForSecondsRealtime(seconds);
            Time.timeScale = HUD.IsMenuOpen ? 0f : (prev <= 0.02f ? 1f : prev);
            _hitStopping = false;
        }

        private void AnimateSword()
        {
            if (swordVisual == null) return;
            // The trail draws only through the fast part of each swing.
            if (trail != null) trail.emitting = Combo.Swinging && Combo.SwingTime < Combo.CurrentDuration * 0.55f;
            if (!Combo.Swinging)
            {
                swordVisual.localRotation = Quaternion.Slerp(swordVisual.localRotation, Quaternion.Euler(30f, 0f, -20f), 1f - Mathf.Exp(-12f * Time.deltaTime));
                return;
            }
            float u = Mathf.Clamp01(Combo.SwingTime / Combo.CurrentDuration);
            float swing = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 2.2f));
            // Alternate directions through the combo; the finisher is an overhead chop.
            Quaternion from, to;
            switch (Combo.Current.Kind == SwingKind.Finisher ? 3 : Combo.Current.Index % 2)
            {
                case 1: from = Quaternion.Euler(10f, -80f, -70f); to = Quaternion.Euler(10f, 80f, -70f); break;
                case 0: from = Quaternion.Euler(10f, 80f, 70f); to = Quaternion.Euler(10f, -80f, 70f); break;
                default: from = Quaternion.Euler(-80f, 0f, 0f); to = Quaternion.Euler(90f, 0f, 0f); break;
            }
            swordVisual.localRotation = Quaternion.Slerp(from, to, swing);
        }
    }
}
