using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A climbable ladder. The transform sits at the foot of the ladder on the ground, with +Z (forward)
    /// pointing into the thing it leans on (the direction Asa faces while climbing). The ladder reaches
    /// <see cref="height"/> metres up to a landing (a platform floor). Asa grabs it by walking into the foot
    /// facing it, by walking toward it from the landing at the top, or by pressing Interact nearby;
    /// <see cref="PlayerController"/> does the climbing. The grab volume is pure maths (no collider), so
    /// nothing else in the game (sword hits, pickups, camera rays) ever bumps into it.
    /// Optionally a one-time reward pops out at <see cref="rewardSpot"/> the first time Asa reaches the top.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Ladder : MonoBehaviour
    {
        private static readonly List<Ladder> AllLadders = new List<Ladder>();
        public static IReadOnlyList<Ladder> All => AllLadders;

        [Tooltip("Height from the foot of the ladder to the landing at the top (metres).")]
        public float height = 6f;
        [Tooltip("Width between the rails (metres).")]
        public float width = 0.62f;

        [Header("Reward at the top (optional)")]
        [Tooltip("Where the reward pops out. The spot's own renderers (a marker) are hidden once it is given.")]
        public Transform rewardSpot;
        public PickupKind rewardKind = PickupKind.SongShard;
        [Min(0)] public int rewardCount = 1;
        [Tooltip("Optional message shown when the reward pops out.")]
        public string rewardMessage = "";

        /// <summary>True once the top reward has been handed out (SaveSystem can set it on load).</summary>
        public bool RewardGiven { get; private set; }

        private void OnEnable() { if (!AllLadders.Contains(this)) AllLadders.Add(this); }
        private void OnDisable() { AllLadders.Remove(this); }

        /// <summary>Horizontal direction the climber faces (into the wall / platform).</summary>
        public Vector3 Forward
        {
            get
            {
                Vector3 f = transform.forward;
                f.y = 0f;
                return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            }
        }

        public Vector3 Right => Vector3.Cross(Vector3.up, Forward);

        /// <summary>Foot of the ladder (world).</summary>
        public Vector3 Base => transform.position;

        /// <summary>Facing heading in radians (0 = +Z, clockwise positive), the motor's convention.</summary>
        public float Heading
        {
            get { Vector3 f = Forward; return Mathf.Atan2(f.x, f.z); }
        }

        /// <summary>Where the climber's feet are at climb height <paramref name="s"/> (metres above the foot).</summary>
        public Vector3 ClimbPosition(float s, float standOff) => Base + Vector3.up * s - Forward * standOff;

        /// <summary>Position relative to the ladder: x = across, y = up from the foot, z = toward the wall.</summary>
        public Vector3 Local(Vector3 world)
        {
            Vector3 d = world - Base;
            return new Vector3(Vector3.Dot(d, Right), d.y, Vector3.Dot(d, Forward));
        }

        /// <summary>Feet close enough to the foot of the ladder to grab it.</summary>
        public bool InBottomReach(Vector3 feet, float standOff)
        {
            Vector3 l = Local(feet);
            return Mathf.Abs(l.x) < width * 0.5f + 0.35f && l.z > -standOff - 0.65f && l.z < 0.2f &&
                   l.y > -0.7f && l.y < Mathf.Max(0.5f, height - 1.3f);
        }

        /// <summary>Feet on the landing at the top, close enough to the ladder to climb down onto it.</summary>
        public bool InTopReach(Vector3 feet)
        {
            Vector3 l = Local(feet);
            return Mathf.Abs(l.x) < width * 0.5f + 0.25f && l.z > -0.15f && l.z < 1.25f && Mathf.Abs(l.y - height) < 0.5f;
        }

        /// <summary>The ladder whose foot or top Asa's feet are at, or null.</summary>
        public static Ladder FindInReach(Vector3 feet, float standOff, out bool atTop)
        {
            atTop = false;
            Ladder best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < AllLadders.Count; i++)
            {
                var l = AllLadders[i];
                if (l == null || !l.isActiveAndEnabled) continue;
                bool top = l.InTopReach(feet);
                bool bottom = !top && l.InBottomReach(feet, standOff);
                if (!top && !bottom) continue;
                Vector3 anchor = top ? l.Base + Vector3.up * l.height : l.Base;
                float d = (anchor - feet).sqrMagnitude;
                if (d < bestD) { bestD = d; best = l; atTop = top; }
            }
            return best;
        }

        /// <summary>Called by the player when they climb off the top. Hands out the reward the first time.</summary>
        public void NotifyTopReached()
        {
            if (RewardGiven || rewardSpot == null || rewardCount <= 0) return;
            Vector3 at = rewardSpot.position;
            for (int i = 0; i < rewardCount; i++) Pickup.Spawn(at, rewardKind);
            GameFX.Notes(at + Vector3.up * 0.4f, new Color(1f, 0.92f, 0.6f), 10);
            if (!string.IsNullOrEmpty(rewardMessage)) HUD.ShowMessage(rewardMessage, 2.2f);
            MarkRewardTaken();
        }

        /// <summary>Marks the reward as already taken (also for SaveSystem on load) and hides the spot's marker.</summary>
        public void MarkRewardTaken()
        {
            RewardGiven = true;
            if (rewardSpot != null && rewardSpot != transform)
                foreach (var r in rewardSpot.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.9f);
            Vector3 b = Base, r = Right * (width * 0.5f), up = Vector3.up * height;
            Gizmos.DrawLine(b - r, b - r + up);
            Gizmos.DrawLine(b + r, b + r + up);
            Gizmos.DrawLine(b + up, b + up + Forward * 0.6f);
            Gizmos.DrawWireSphere(b - Forward * 0.36f + Vector3.up * 0.1f, 0.15f);
        }
    }
}
