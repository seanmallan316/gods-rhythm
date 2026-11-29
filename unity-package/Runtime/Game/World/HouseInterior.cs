using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The inside of a village house. The room is built out of sight (high above its house, inside a dark
    /// void box) and reached through the front door: <see cref="InteriorDirector"/> fades the screen and moves
    /// Asa between <see cref="outsideDoor"/> and <see cref="insideSpawn"/>. While Asa is inside the volume the
    /// camera switches to its indoor framing and the room's warm light comes on.
    /// </summary>
    public sealed class HouseInterior : MonoBehaviour
    {
        public static readonly List<HouseInterior> All = new List<HouseInterior>();

        public string houseName = "Cottage";
        [Tooltip("Indoor volume in local space (centre and size). Asa inside it = indoors.")]
        public Vector3 volumeCentre = new Vector3(0f, 2f, 0f);
        public Vector3 volumeSize = new Vector3(5f, 4.5f, 4.4f);

        [Header("Doors")]
        [Tooltip("Where Asa appears inside (its forward = facing into the room).")]
        public Transform insideSpawn;
        [Tooltip("Stand here (inside, by the door) to leave.")]
        public Transform insideDoor;
        [Tooltip("Stand here (on the porch, at the front door) to go in.")]
        public Transform outsideDoor;
        [Tooltip("Where Asa appears outside (its forward = facing away from the door).")]
        public Transform outsideSpawn;
        public float doorRadius = 1.15f;

        [Header("Light")]
        public Light roomLight;
        public float lightIntensity = 1.6f;
        [Tooltip("Optional hearth fire glow that flickers with the light.")]
        public Transform fire;

        private Vector3 _fireScale = Vector3.one;
        private float _seed;

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        private void Awake()
        {
            _seed = Random.value * 20f;
            if (fire != null) _fireScale = fire.localScale;
            if (roomLight != null) roomLight.enabled = false;
        }

        /// <summary>True if the world point is inside the room volume.</summary>
        public bool Contains(Vector3 world)
        {
            Vector3 l = transform.InverseTransformPoint(world) - volumeCentre;
            return Mathf.Abs(l.x) <= volumeSize.x * 0.5f && Mathf.Abs(l.y) <= volumeSize.y * 0.5f && Mathf.Abs(l.z) <= volumeSize.z * 0.5f;
        }

        /// <summary>Light on (only for the room Asa is in: one cheap light at a time).</summary>
        public void SetLit(bool on)
        {
            if (roomLight != null) roomLight.enabled = on;
        }

        /// <summary>Hearth flicker (called by the director for the occupied room only).</summary>
        public void Animate()
        {
            float t = Time.time + _seed;
            float flick = 0.88f + 0.08f * Mathf.Sin(t * 7.3f) + 0.05f * Mathf.Sin(t * 13.1f + 1.7f) + 0.04f * Mathf.PerlinNoise(t * 3f, _seed);
            if (roomLight != null) roomLight.intensity = lightIntensity * flick;
            if (fire != null) fire.localScale = new Vector3(_fireScale.x * (0.94f + 0.06f * flick), _fireScale.y * flick, _fireScale.z * (0.94f + 0.06f * flick));
        }

        public static HouseInterior Containing(Vector3 world)
        {
            for (int i = 0; i < All.Count; i++)
            {
                var h = All[i];
                if (h != null && h.isActiveAndEnabled && h.Contains(world)) return h;
            }
            return null;
        }
    }

}
