using System.Collections.Generic;
using GodsRhythm.Core.World;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A region (an island, a dungeon room) with its own song level. While the player is
    /// inside, the world's colour follows this zone: silenced zones are grey and quiet,
    /// restored zones are full colour. Drives the shader global _GR_Silence.
    /// </summary>
    public sealed class SongZone : MonoBehaviour
    {
        private static readonly List<SongZone> Zones = new List<SongZone>();
        private static readonly int SilenceId = Shader.PropertyToID("_GR_Silence");
        private static float _globalSilence;

        public string zoneId = "home-island";
        [Range(0f, 1f)] public float startingSong = 0.25f;
        public float radius = 70f;
        [Tooltip("Centre of the zone, local to this transform (an island's land can be centred off its origin).")]
        public Vector3 centreOffset = Vector3.zero;
        [Tooltip("Higher priority zones win where they overlap (dungeons inside islands).")]
        public int priority = 0;

        public SongOfPlace Place { get; private set; }

        private void Awake() => Place = new SongOfPlace(zoneId, startingSong);
        private void OnEnable() => Zones.Add(this);
        private void OnDisable()
        {
            Zones.Remove(this);
            if (Zones.Count == 0)
            {
                _globalSilence = 0f;
                Shader.SetGlobalFloat(SilenceId, 0f); // don't leave the editor grey after Play
            }
        }

        private void Update() => Place.Tick(Time.deltaTime);

        public bool Contains(Vector3 p)
        {
            Vector3 d = p - transform.TransformPoint(centreOffset);
            d.y = 0f;
            return d.sqrMagnitude <= radius * radius;
        }

        /// <summary>The zone the given point is in (highest priority), or null.</summary>
        public static SongZone At(Vector3 p)
        {
            SongZone best = null;
            foreach (var z in Zones)
                if (z.Contains(p) && (best == null || z.priority > best.priority)) best = z;
            return best;
        }

        private void LateUpdate()
        {
            // Only the first zone each frame updates the global (cheap, and avoids fighting).
            if (Zones.Count == 0 || Zones[0] != this) return;
            var player = PlayerController.Instance;
            float target = 0f;
            if (player != null)
            {
                var zone = At(player.transform.position);
                target = zone != null ? zone.Place.Silence : 0f;
                if (GameAudio.Instance != null) GameAudio.Instance.SetAmbientLevel(1f - target);
            }
            _globalSilence = Mathf.Lerp(_globalSilence, target, 1f - Mathf.Exp(-Time.deltaTime * 2f));
            Shader.SetGlobalFloat(SilenceId, _globalSilence);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.5f);
            Gizmos.DrawWireSphere(transform.TransformPoint(centreOffset), radius);
        }
    }
}
