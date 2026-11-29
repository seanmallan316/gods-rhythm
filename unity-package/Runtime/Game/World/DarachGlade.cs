using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Darach's hidden glade: fireflies drift and blink over the ferns, and the soft green light shaft and its
    /// light breathe slowly. (Built by PrototypeSceneBuilder.Darach.cs.)
    /// </summary>
    public sealed class DarachGlade : MonoBehaviour
    {
        public Transform[] fireflies = new Transform[0];
        public Transform shaft;
        public Light glowLight;
        [Tooltip("Skip the animation while Asa is further than this (metres).")]
        public float activeRange = 90f;

        private Vector3[] _home = new Vector3[0];
        private float[] _seed = new float[0];
        private Vector3 _flyScale = Vector3.one, _shaftScale = Vector3.one;
        private float _lightBase = 1f;

        private void Awake()
        {
            int n = fireflies != null ? fireflies.Length : 0;
            _home = new Vector3[n];
            _seed = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (fireflies[i] == null) continue;
                _home[i] = fireflies[i].localPosition;
                _seed[i] = Random.value * 20f;
                _flyScale = fireflies[i].localScale;
            }
            if (shaft != null) _shaftScale = shaft.localScale;
            if (glowLight != null) _lightBase = glowLight.intensity;
        }

        private void Update()
        {
            var pc = PlayerController.Instance;
            if (pc != null && (pc.transform.position - transform.position).sqrMagnitude > activeRange * activeRange) return;
            float t = Time.time;
            for (int i = 0; i < _home.Length; i++)
            {
                var f = fireflies[i];
                if (f == null) continue;
                float s = _seed[i], u = t * 0.35f + s;
                f.localPosition = _home[i] + new Vector3(Mathf.Sin(u * 1.3f + s) * 0.9f, Mathf.Sin(u * 0.9f + s * 2f) * 0.45f, Mathf.Cos(u * 1.1f + s) * 0.9f);
                float blink = 0.5f + 0.5f * Mathf.Sin(t * (2.2f + (s % 1.5f)) + s * 3f);
                f.localScale = _flyScale * (0.35f + 0.65f * blink * blink);
            }
            if (shaft != null)
            {
                float b = 1f + 0.035f * Mathf.Sin(t * 0.45f);
                shaft.localScale = new Vector3(_shaftScale.x * b, _shaftScale.y, _shaftScale.z * b);
            }
            if (glowLight != null) glowLight.intensity = _lightBase * (0.85f + 0.15f * Mathf.Sin(t * 0.7f));
        }
    }
}
