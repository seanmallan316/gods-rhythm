using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Overrides the cull distance <see cref="DistanceCull"/> would pick from a renderer's size: for this
    /// object's renderer and (optionally) every renderer below it. A distance of 0 or less means never cull
    /// (terrain chunks). Read once, when DistanceCull scans the scene on Start.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CullOverride : MonoBehaviour
    {
        [Tooltip("Cull distance in metres (0 or less = never culled by DistanceCull).")]
        public float distance = 120f;
        [Tooltip("Also applies to renderers on child objects.")]
        public bool includeChildren = true;
    }
}
