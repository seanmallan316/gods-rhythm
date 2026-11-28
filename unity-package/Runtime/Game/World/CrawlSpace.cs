using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A low gap Asa has to crawl through. Inside the box (centred on the transform, oriented with it)
    /// <see cref="PlayerController"/> crouches automatically, so walking into the opening just works; the
    /// low ceiling itself (real colliders) is what stops him standing up. Pure maths, no collider, so it
    /// never interferes with other physics queries. Optionally a one-time reward pops out at
    /// <see cref="rewardSpot"/> when Asa reaches the middle of the gap.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CrawlSpace : MonoBehaviour
    {
        private static readonly List<CrawlSpace> AllSpaces = new List<CrawlSpace>();
        public static IReadOnlyList<CrawlSpace> All => AllSpaces;

        [Tooltip("Size of the auto-crouch box (local X = across, Y = up, Z = along the gap). Make it a little " +
                 "longer than the low roof so Asa is already down when he reaches it.")]
        public Vector3 size = new Vector3(1.3f, 1.4f, 4.2f);

        [Header("Reward (optional)")]
        public Transform rewardSpot;
        public PickupKind rewardKind = PickupKind.SongShard;
        [Min(0)] public int rewardCount = 1;
        [Tooltip("Asa must get this close (metres, along the gap) to the middle for the reward to pop out.")]
        public float rewardTriggerDistance = 0.9f;

        public bool RewardGiven { get; private set; }

        private void OnEnable() { if (!AllSpaces.Contains(this)) AllSpaces.Add(this); }
        private void OnDisable() { AllSpaces.Remove(this); }

        /// <summary>Point relative to the box centre, in the box's own axes (ignores scale).</summary>
        public Vector3 Local(Vector3 world) => Quaternion.Inverse(transform.rotation) * (world - transform.position);

        public bool Contains(Vector3 world)
        {
            Vector3 l = Local(world);
            Vector3 h = size * 0.5f;
            return Mathf.Abs(l.x) <= h.x && Mathf.Abs(l.y) <= h.y && Mathf.Abs(l.z) <= h.z;
        }

        /// <summary>True if Asa's feet at <paramref name="feet"/> are inside any crawl space.</summary>
        public static bool AnyContains(Vector3 feet)
        {
            Vector3 probe = feet + Vector3.up * 0.3f;
            for (int i = 0; i < AllSpaces.Count; i++)
            {
                var c = AllSpaces[i];
                if (c != null && c.isActiveAndEnabled && c.Contains(probe)) return true;
            }
            return false;
        }

        private void Update()
        {
            if (RewardGiven || rewardSpot == null || rewardCount <= 0) return;
            var pc = PlayerController.Instance;
            if (pc == null || pc.IsOnBoat) return;
            Vector3 feet = pc.transform.position + Vector3.up * 0.3f;
            if (!Contains(feet)) return;
            if (Mathf.Abs(Local(feet).z) > rewardTriggerDistance) return;
            Vector3 at = rewardSpot.position;
            for (int i = 0; i < rewardCount; i++) Pickup.Spawn(at, rewardKind);
            GameFX.Notes(at + Vector3.up * 0.4f, new Color(0.6f, 0.9f, 1f), 8);
            MarkRewardTaken();
        }

        /// <summary>Marks the reward as taken (also for SaveSystem on load) and hides the spot's marker.</summary>
        public void MarkRewardTaken()
        {
            RewardGiven = true;
            if (rewardSpot != null && rewardSpot != transform)
                foreach (var r in rewardSpot.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.6f);
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, size);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
