using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The world's wind. The Song of Breath turns it to where Asa faces.
    /// Boats read it; grass, flags and clouds can read the shader global _GR_Wind.
    /// </summary>
    public sealed class WindSystem : MonoBehaviour
    {
        public static WindSystem Instance { get; private set; }

        [Tooltip("Direction the wind blows TOWARD, in degrees (0 = +Z / north).")]
        public float windYaw = 45f;
        [Range(0f, 1f)] public float strength = 0.75f;
        [Tooltip("How dark the cloud shadows drifting over the world with the wind are (0 = none).")]
        [Range(0f, 1f)] public float cloudShadow = 0.5f;

        private static readonly int WindId = Shader.PropertyToID("_GR_Wind");
        private static readonly int CloudShadowId = Shader.PropertyToID("_GR_CloudShadow");

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public Vector3 Direction => Quaternion.Euler(0f, windYaw, 0f) * Vector3.forward;
        public float HeadingRadians => windYaw * Mathf.Deg2Rad;

        public void SetWindToward(Vector3 worldDirection)
        {
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude < 0.0001f) return;
            // Snap to 8 directions like a compass, which reads clearly on the HUD.
            float yaw = Quaternion.LookRotation(worldDirection).eulerAngles.y;
            windYaw = Mathf.Round(yaw / 45f) * 45f;
        }

        private void Update()
        {
            var d = Direction * strength;
            // Foliage (vertex sway), cloud shadows and anything else wind-driven read these globals.
            Shader.SetGlobalVector(WindId, new Vector4(d.x, d.z, Mathf.Max(strength, 0.002f), Time.time));
            Shader.SetGlobalFloat(CloudShadowId, cloudShadow);
        }

        private void OnDisable()
        {
            // Back to the shaders' editor defaults when Play stops.
            Shader.SetGlobalVector(WindId, Vector4.zero);
        }
    }
}
