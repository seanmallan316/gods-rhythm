using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>Marks something the player can lock on to (enemies, song stones, targets).</summary>
    public sealed class LockOnTarget : MonoBehaviour
    {
        private static readonly List<LockOnTarget> All = new List<LockOnTarget>();

        [Tooltip("Height of the lock-on marker above the object's origin.")]
        public float markerHeight = 2f;
        [Tooltip("Set by enemies while they are fighting Asa: lock-on prefers whoever is engaging you.")]
        public float priority;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public Vector3 MarkerPosition => transform.position + Vector3.up * markerHeight;

        /// <summary>Picks the target closest to the view direction within range.</summary>
        public static LockOnTarget FindBest(Vector3 from, Vector3 viewForward, float range)
        {
            LockOnTarget best = null;
            float bestScore = float.MaxValue;
            viewForward.y = 0f;
            viewForward = viewForward.sqrMagnitude > 0.001f ? viewForward.normalized : Vector3.forward;
            foreach (var t in All)
            {
                if (t == null || !t.isActiveAndEnabled) continue;
                Vector3 to = t.transform.position - from;
                float dist = to.magnitude;
                if (dist > range || dist < 0.1f) continue;
                to.y = 0f;
                float angle = Vector3.Angle(viewForward, to);
                if (angle > 100f) continue;
                // Near and engaged beats merely centred: a husk swinging at you wins over one idling far off.
                float score = dist * 1.2f + angle * 0.05f - t.priority;
                if (score < bestScore) { bestScore = score; best = t; }
            }
            return best;
        }
    }
}
