using System;
using GodsRhythm.Core.Music;

namespace GodsRhythm.Core.Combat
{
    /// <summary>Health counted in quarter hearts (4 quarters = 1 heart), like the reference.</summary>
    public sealed class Health
    {
        public const int QuartersPerHeart = 4;

        public int MaxQuarters { get; private set; }
        public int Quarters { get; private set; }
        public float InvincibleTime { get; private set; }
        public bool IsDead => Quarters <= 0;

        public event Action<int, int> Changed; // (current, max)
        public event Action Died;

        public Health(int hearts)
        {
            MaxQuarters = Math.Max(1, hearts) * QuartersPerHeart;
            Quarters = MaxQuarters;
        }

        public void Tick(float dt) { if (InvincibleTime > 0f) InvincibleTime -= dt; }

        /// <summary>Deal damage in quarters. Returns false if blocked by invincibility.</summary>
        public bool Damage(int quarters, float invincibility)
        {
            if (quarters <= 0 || IsDead || InvincibleTime > 0f) return false;
            Quarters = Math.Max(0, Quarters - quarters);
            InvincibleTime = invincibility;
            Changed?.Invoke(Quarters, MaxQuarters);
            if (Quarters == 0) Died?.Invoke();
            return true;
        }

        public void Heal(int quarters)
        {
            if (quarters <= 0 || IsDead) return;
            Quarters = Math.Min(MaxQuarters, Quarters + quarters);
            Changed?.Invoke(Quarters, MaxQuarters);
        }

        public void AddHeartContainer()
        {
            MaxQuarters += QuartersPerHeart;
            Quarters = MaxQuarters;
            Changed?.Invoke(Quarters, MaxQuarters);
        }

        public void Revive(int quarters)
        {
            Quarters = Math.Max(1, Math.Min(MaxQuarters, quarters));
            Changed?.Invoke(Quarters, MaxQuarters);
        }
    }

    [Serializable]
    public class CombatTuning
    {
        /// <summary>Length of a basic swing and the point it can chain. Ref: 12.5 frames, chain at ~10 frames.</summary>
        public float SwingDuration = 0.42f;
        public float ChainTime = 0.33f;
        /// <summary>Active hit frames within a swing (start, end).</summary>
        public float HitStart = 0.10f;
        public float HitEnd = 0.22f;
        /// <summary>Finisher swing length.</summary>
        public float FinisherDuration = 0.6f;
        /// <summary>Number of swings before the finisher (the finisher is swing ComboLength + 1).</summary>
        public int ComboLength = 3;
        /// <summary>Damage in quarters. Ref: basic sword 1 per cut, finisher/spin/jump 2.</summary>
        public int BasicDamage = 1;
        public int FinisherDamage = 2;
        /// <summary>Hit-stop. Ref: 1 frame normal, 4 frames finisher, 6 frames kill (at 30 fps).</summary>
        public float HitStopNormal = 1f / 30f;
        public float HitStopFinisher = 4f / 30f;
        public float HitStopKill = 6f / 30f;
        /// <summary>Taking a light hit. Ref: 15 frames stagger then 30 frames invincibility.</summary>
        public float HurtStagger = 0.5f;
        public float HurtInvincibility = 1.5f;
        /// <summary>Parry prompt lead time. Ref: shown 1.5 frames early.</summary>
        public float ParryLeadTime = 0.05f;
        /// <summary>Extra parry window granted when the parry input lands on the beat (GR rhythm layer).</summary>
        public float ParryBeatBonus = 0.08f;
    }

    public enum SwingKind { Basic, Finisher }

    public readonly struct SwingInfo
    {
        public readonly int Index;      // 1-based position in the combo
        public readonly SwingKind Kind;
        public readonly int Damage;
        public readonly BeatGrade Grade;
        public SwingInfo(int index, SwingKind kind, int damage, BeatGrade grade) { Index = index; Kind = kind; Damage = damage; Grade = grade; }
    }

    /// <summary>
    /// Sword combo chain. Attack presses are buffered for the whole swing (as in the reference),
    /// and the next swing starts once the current one passes its chain point.
    /// </summary>
    public sealed class ComboChain
    {
        public CombatTuning Tuning { get; }
        public bool Swinging { get; private set; }
        public int ComboIndex { get; private set; }
        public float SwingTime { get; private set; }
        public SwingInfo Current { get; private set; }

        private bool _buffered;
        private double _bufferedTime;
        private bool _hitThisSwing;

        public event Action<SwingInfo> SwingStarted;
        public event Action ComboEnded;

        public ComboChain(CombatTuning tuning = null) { Tuning = tuning ?? new CombatTuning(); }

        public float CurrentDuration => Current.Kind == SwingKind.Finisher ? Tuning.FinisherDuration : Tuning.SwingDuration;

        /// <summary>True while the swing's hitbox should be active.</summary>
        public bool HitActive
        {
            get
            {
                if (!Swinging) return false;
                float scale = CurrentDuration / Tuning.SwingDuration;
                return SwingTime >= Tuning.HitStart * scale && SwingTime <= Tuning.HitEnd * scale && !_hitThisSwing;
            }
        }

        public void PressAttack(double time)
        {
            if (!Swinging) StartSwing(time);
            else { _buffered = true; _bufferedTime = time; }
        }

        /// <summary>Call when the active hitbox connects; prevents multi-hits per swing.</summary>
        public void RegisterHit() => _hitThisSwing = true;

        /// <param name="clock">Optional beat clock; swings on the beat deal bonus damage.</param>
        public void Tick(float dt, BeatClock clock = null)
        {
            if (!Swinging) return;
            SwingTime += dt;
            float chain = Current.Kind == SwingKind.Finisher ? CurrentDuration : Tuning.ChainTime;
            if (_buffered && SwingTime >= chain && Current.Kind != SwingKind.Finisher)
            {
                _buffered = false;
                StartSwing(_bufferedTime, clock);
                return;
            }
            if (SwingTime >= CurrentDuration)
            {
                Swinging = false;
                ComboIndex = 0;
                _buffered = false;
                ComboEnded?.Invoke();
            }
        }

        private BeatClock _lastClock;

        private void StartSwing(double time, BeatClock clock = null)
        {
            clock = clock ?? _lastClock;
            _lastClock = clock;
            ComboIndex++;
            var kind = ComboIndex > Tuning.ComboLength ? SwingKind.Finisher : SwingKind.Basic;
            var grade = clock != null ? BeatJudge.Grade(clock, time) : BeatGrade.Miss;
            int baseDamage = kind == SwingKind.Finisher ? Tuning.FinisherDamage : Tuning.BasicDamage;
            int damage = (int)Math.Round(baseDamage * BeatJudge.DamageMultiplier(grade) + 0.0001, MidpointRounding.AwayFromZero);
            Current = new SwingInfo(ComboIndex, kind, Math.Max(1, damage), grade);
            SwingTime = 0f;
            _hitThisSwing = false;
            Swinging = true;
            SwingStarted?.Invoke(Current);
        }

        /// <summary>Use a beat clock for grading the first swing too.</summary>
        public void PressAttack(double time, BeatClock clock)
        {
            _lastClock = clock;
            PressAttack(time);
        }

        public float HitStopFor(SwingInfo swing, bool killed)
        {
            if (killed) return Tuning.HitStopKill;
            return swing.Kind == SwingKind.Finisher ? Tuning.HitStopFinisher : Tuning.HitStopNormal;
        }
    }

    /// <summary>
    /// An enemy attack announces its parry window (start/end time from the attack's own start).
    /// The player parries by pressing attack while the prompt is showing.
    /// </summary>
    public readonly struct ParryWindow
    {
        public readonly float Start;
        public readonly float End;
        public ParryWindow(float start, float end) { Start = start; End = end; }

        public bool PromptVisible(float attackTime, CombatTuning t) =>
            attackTime >= Start - t.ParryLeadTime && attackTime <= End;

        /// <param name="onBeat">Parry input landed on the beat: the window is widened (GR).</param>
        public bool Accepts(float attackTime, CombatTuning t, bool onBeat)
        {
            float bonus = onBeat ? t.ParryBeatBonus : 0f;
            return attackTime >= Start - t.ParryLeadTime - bonus && attackTime <= End + bonus;
        }
    }
}
