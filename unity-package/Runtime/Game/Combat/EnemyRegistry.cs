using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>What the HUD needs to show an enemy's health bar.</summary>
    public interface IEnemyStatus
    {
        string DisplayName { get; }
        float Health01 { get; }
        bool IsBoss { get; }
        /// <summary>True while a bar should be drawn (engaged or recently hurt, and not yet freed).</summary>
        bool ShowBar { get; }
        Vector3 BarPosition { get; }
    }

    /// <summary>An enemy attack Asa can parry with a well-timed swing.</summary>
    public interface IParryable
    {
        Vector3 ParryPosition { get; }
        /// <summary>The swing would land the parry right now.</summary>
        bool CanParry { get; }
        /// <summary>Show the parry prompt (slightly before the window opens).</summary>
        bool ParryPromptVisible { get; }
        bool TryParry(bool onBeat);
    }

    /// <summary>All live enemies, for the HUD's health bars and the sword's parry check.</summary>
    public static class EnemyRegistry
    {
        private static readonly List<IEnemyStatus> _all = new List<IEnemyStatus>();
        private static readonly List<IParryable> _parry = new List<IParryable>();
        public static IReadOnlyList<IEnemyStatus> All => _all;

        public static void Register(object e)
        {
            if (e is IEnemyStatus s && !_all.Contains(s)) _all.Add(s);
            if (e is IParryable p && !_parry.Contains(p)) _parry.Add(p);
        }

        public static void Unregister(object e)
        {
            if (e is IEnemyStatus s) _all.Remove(s);
            if (e is IParryable p) _parry.Remove(p);
        }

        public static IParryable FindParryable(Vector3 from, float range)
        {
            foreach (var p in _parry)
                if (p != null && p.CanParry && Vector3.Distance(p.ParryPosition, from) <= range) return p;
            return null;
        }

        public static IParryable ParryPromptNear(Vector3 from, float range)
        {
            foreach (var p in _parry)
                if (p != null && p.ParryPromptVisible && Vector3.Distance(p.ParryPosition, from) <= range) return p;
            return null;
        }
    }

    /// <summary>
    /// Melee attack tokens: only one enemy winds up an attack on Asa at a time, with a short breath
    /// between attacks. Groups then feel like a choreographed fight instead of a pile-on.
    /// </summary>
    public static class AttackTokens
    {
        private static object _holder;
        private static float _freeAt;
        public static float Gap = 0.45f;

        public static bool TryTake(object who)
        {
            if (_holder == who) return true;
            if (_holder != null || Time.time < _freeAt) return false;
            _holder = who;
            return true;
        }

        public static void Release(object who)
        {
            if (_holder != who) return;
            _holder = null;
            _freeAt = Time.time + Gap;
        }

        /// <summary>For enemies that are destroyed or disabled while holding the token.</summary>
        public static void Forget(object who) { if (_holder == who) _holder = null; }
    }
}
