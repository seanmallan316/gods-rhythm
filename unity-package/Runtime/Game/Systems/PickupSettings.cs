using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Shared look and tuning for runtime pickups (hearts, song shards). The scene builder assigns the
    /// meshes and materials; <see cref="Pickup.Spawn"/> builds each pickup from these, so no prefabs are needed.
    /// (Lives in its own file so Unity can serialize it on the Systems object.)
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PickupSettings : MonoBehaviour
    {
        public static PickupSettings Instance { get; private set; }

        [Header("Heart")]
        public Mesh heartMesh;
        public Material heartMaterial;
        public float heartScale = 0.22f;
        public Color heartSparkle = new Color(1f, 0.45f, 0.5f);

        [Header("Song shard")]
        public Mesh shardMesh;
        public Material shardMaterial;
        public float shardScale = 0.22f;
        public Color shardSparkle = new Color(0.55f, 0.9f, 1f);

        [Header("Halo (optional)")]
        [Tooltip("Soft additive glow drawn around every pickup (HelixGlow material on a sphere).")]
        public Mesh haloMesh;
        public Material heartHaloMaterial;
        public Material shardHaloMaterial;

        [Header("Behaviour")]
        [Tooltip("Pickups fly to Asa inside this distance.")]
        public float magnetRadius = 2.5f;
        [Tooltip("Seconds before an uncollected pickup vanishes (it blinks for the last few).")]
        public float lifetime = 25f;
        public float blinkTime = 5f;
        [Tooltip("Height the pickup floats above the ground once it settles.")]
        public float restHeight = 0.45f;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // Cutting tall grass can turn up a heart or a shard.
        private void OnEnable() { CuttableGrass.Cut += Pickup.OnGrassCut; }
        private void OnDisable() { CuttableGrass.Cut -= Pickup.OnGrassCut; }
    }
}
