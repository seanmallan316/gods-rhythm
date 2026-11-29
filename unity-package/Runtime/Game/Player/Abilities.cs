using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>The moves Asa learns from the people he meets (see <see cref="AbilityMoves"/> for how they play).</summary>
    public enum Ability
    {
        /// <summary>Double jump off a ring of music (Pip).</summary>
        EchoLeap,
        /// <summary>Hold Jump while falling to glide on the cloak (Wick).</summary>
        CloakGlide,
        /// <summary>Roll button in the air: a quick dash with dodge invincibility (Bosun Tamsin).</summary>
        TempoDash,
        /// <summary>Jump off a wall or cliff face in mid-air (Old Teodor).</summary>
        WallKick,
        /// <summary>Jump out of a roll for a long, low leap (Marigold).</summary>
        RollingLeap,
        /// <summary>Attack while swimming: a burst of speed through the water (the Sea Elder).</summary>
        TideRush,
    }

    /// <summary>
    /// Which moves Asa has learned. Static API: <see cref="Has"/>, <see cref="Learn"/> (shows the "New move learned!"
    /// card), <see cref="LearnedMovesHelp"/> for a controls list, and <see cref="DebugLearnAll"/> for testing.
    /// Saved through <see cref="WorldFlags"/> ("ability:echo-leap" ...): the flags are registered by the
    /// <see cref="AbilityMoves"/> component on the player, so the regular <see cref="SaveSystem"/> autosave keeps them.
    /// </summary>
    public static class Abilities
    {
        public static readonly Ability[] All = (Ability[])Enum.GetValues(typeof(Ability));

        private static readonly bool[] Known = new bool[All.Length];

        /// <summary>Raised when a move is learned in play (not when restored from a save).</summary>
        public static event Action<Ability, string> Learned;

        /// <summary>True once Asa has learned the move.</summary>
        public static bool Has(Ability a)
        {
            int i = (int)a;
            return i >= 0 && i < Known.Length && Known[i];
        }

        /// <summary>
        /// Teaches a move (no effect if already known): shows the "New move learned!" card with how to use it,
        /// plays the fanfare, and the next autosave keeps it. Returns true if it was new.
        /// </summary>
        public static bool Learn(Ability a, string teacherName)
        {
            int i = (int)a;
            if (i < 0 || i >= Known.Length || Known[i]) return false;
            Known[i] = true;
            var moves = AbilityMoves.Instance;
            if (moves != null) moves.ShowLearnedCard(a, teacherName);
            else HUD.ShowMessage($"New move learned: {DisplayName(a)}!\n{HowTo(a)}", 6f);
            Learned?.Invoke(a, teacherName);
            return true;
        }

        /// <summary>Sets a move from a save: no card, sound or event.</summary>
        public static void RestoreSilently(Ability a)
        {
            int i = (int)a;
            if (i >= 0 && i < Known.Length) Known[i] = true;
        }

        /// <summary>Testing: learns every move at once (one card for the lot).</summary>
        public static void DebugLearnAll()
        {
            foreach (var a in All) RestoreSilently(a);
            HUD.ShowMessage("Debug: every move learned.\n" + LearnedMovesHelp(), 6f);
            Debug.Log("[God's Rhythm] Abilities: all moves learned (debug).");
        }

        /// <summary>Forgets every move (a new scene / new game; testing).</summary>
        public static void ForgetAll()
        {
            for (int i = 0; i < Known.Length; i++) Known[i] = false;
        }

        public static int CountLearned
        {
            get { int n = 0; for (int i = 0; i < Known.Length; i++) if (Known[i]) n++; return n; }
        }

        /// <summary>Save id of a move's flag.</summary>
        public static string FlagId(Ability a)
        {
            switch (a)
            {
                case Ability.EchoLeap: return "ability:echo-leap";
                case Ability.CloakGlide: return "ability:cloak-glide";
                case Ability.TempoDash: return "ability:tempo-dash";
                case Ability.WallKick: return "ability:wall-kick";
                case Ability.RollingLeap: return "ability:rolling-leap";
                case Ability.TideRush: return "ability:tide-rush";
                default: return "ability:" + a.ToString().ToLowerInvariant();
            }
        }

        public static string DisplayName(Ability a)
        {
            switch (a)
            {
                case Ability.EchoLeap: return "Echo Leap";
                case Ability.CloakGlide: return "Cloak Glide";
                case Ability.TempoDash: return "Tempo Dash";
                case Ability.WallKick: return "Wall Kick";
                case Ability.RollingLeap: return "Rolling Leap";
                case Ability.TideRush: return "Tide Rush";
                default: return a.ToString();
            }
        }

        /// <summary>How to do the move, with the button names of the device in use.</summary>
        public static string HowTo(Ability a)
        {
            string jump = GameInput.JumpKey, hop = GameInput.HopKey, attack = GameInput.AttackKey;
            switch (a)
            {
                case Ability.EchoLeap: return $"Press {jump} again in mid-air to spring off a ring of music.";
                case Ability.CloakGlide: return $"Hold {jump} while falling to spread your cloak and drift down gently. Glides end softly - no hard landings.";
                case Ability.TempoDash: return $"Press {hop} in mid-air to dash forward on the beat. Nothing can hurt you mid-dash.";
                case Ability.WallKick: return $"Jump at a wall or cliff face, then press {jump} as you touch it to kick off the other way.";
                case Ability.RollingLeap: return $"Press {jump} in the middle of a roll ({hop}) for a long, low leap.";
                case Ability.TideRush: return $"While swimming, press {attack} for a burst of speed through the water.";
                default: return "";
            }
        }

        /// <summary>One short line per move for a controls list ("Echo Leap - Space in mid-air").</summary>
        public static string ShortHowTo(Ability a)
        {
            string jump = GameInput.JumpKey, hop = GameInput.HopKey, attack = GameInput.AttackKey;
            switch (a)
            {
                case Ability.EchoLeap: return $"{jump} in mid-air: double jump";
                case Ability.CloakGlide: return $"hold {jump} while falling: glide";
                case Ability.TempoDash: return $"{hop} in mid-air: dash (can't be hurt)";
                case Ability.WallKick: return $"{jump} against a wall in mid-air: kick off it";
                case Ability.RollingLeap: return $"{jump} during a roll: long leap";
                case Ability.TideRush: return $"{attack} while swimming: burst of speed";
                default: return "";
            }
        }

        /// <summary>
        /// Lines describing the moves learned so far, for the F1 help / pause controls list ("" when none).
        /// One move per line: "Echo Leap - Space in mid-air: double jump".
        /// </summary>
        public static string LearnedMovesHelp()
        {
            var sb = new StringBuilder();
            foreach (var a in All)
            {
                if (!Has(a)) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(DisplayName(a)).Append(" - ").Append(ShortHowTo(a));
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------ saving

        private sealed class Flag : IWorldFlag
        {
            private readonly Ability _a;
            public Flag(Ability a) { _a = a; FlagId = Abilities.FlagId(a); }
            public string FlagId { get; }
            public bool FlagSet => Has(_a);
            public void RestoreFlag() => RestoreSilently(_a);
        }

        private static List<IWorldFlag> _flags;

        /// <summary>Registers the save flags (called by <see cref="AbilityMoves"/> while it is enabled).</summary>
        internal static void RegisterFlags()
        {
            if (_flags == null)
            {
                _flags = new List<IWorldFlag>();
                foreach (var a in All) _flags.Add(new Flag(a));
            }
            foreach (var f in _flags) WorldFlags.Register(f);
        }

        internal static void UnregisterFlags()
        {
            if (_flags == null) return;
            foreach (var f in _flags) WorldFlags.Unregister(f);
        }

        // Fresh state for each play session (also when the editor skips the domain reload).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ForgetAll();
            Learned = null;
        }
    }
}
