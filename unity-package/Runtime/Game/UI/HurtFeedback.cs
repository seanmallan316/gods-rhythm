using GodsRhythm.Core.Combat;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Screen feedback for the player's health: a red flash at the screen edges and a short camera shake
    /// whenever hearts are lost, and a slow red heartbeat at the edges while on one heart or less.
    /// Polls <see cref="PlayerController.Instance"/>'s Health each frame (no events, no allocations) and
    /// draws one generated radial-gradient texture with IMGUI, only while it is visible.
    /// </summary>
    public sealed class HurtFeedback : MonoBehaviour
    {
        [Tooltip("Edge colour of the vignette.")]
        public Color tint = new Color(0.85f, 0.05f, 0.05f);
        [Tooltip("Peak opacity of the hit flash.")]
        [Range(0f, 1f)] public float flashStrength = 0.75f;
        [Tooltip("Seconds for the hit flash to fade.")]
        public float flashFade = 0.55f;
        [Tooltip("Low health: at or below this many quarter hearts the edges pulse (4 = one heart).")]
        public int lowHealthQuarters = Health.QuartersPerHeart;
        [Tooltip("Seconds per heartbeat (lub-dub) at low health.")]
        public float heartbeatPeriod = 1.1f;
        [Range(0f, 1f)] public float lowHealthStrength = 0.45f;

        private Texture2D _vignette;
        private int _lastQuarters = -1;
        private float _flash;       // 0..1, decays after a hit
        private float _low;         // 0..1, blends the low-health pulse in and out
        private float _beatTime;
        private float _alpha;       // what OnGUI draws this frame

        private void Awake()
        {
            _vignette = MakeVignette(128);
        }

        private void OnDestroy()
        {
            if (_vignette != null) Destroy(_vignette);
        }

        private void Update()
        {
            // Unscaled time: hit-stop slows time right when you are hit, and the flash should still read.
            float dt = Time.unscaledDeltaTime;
            var pc = PlayerController.Instance;
            var health = pc != null ? pc.Health : null;
            if (health == null)
            {
                _lastQuarters = -1;
                _flash = 0f;
                _low = 0f;
                _alpha = 0f;
                return;
            }

            int q = health.Quarters;
            if (_lastQuarters >= 0 && q < _lastQuarters)
            {
                int lost = _lastQuarters - q;
                _flash = Mathf.Clamp01(0.6f + 0.15f * lost);
                ThirdPersonCamera.Instance?.Shake(Mathf.Clamp(0.12f + 0.04f * lost, 0.12f, 0.35f));
            }
            _lastQuarters = q;

            if (_flash > 0f) _flash = Mathf.Max(0f, _flash - dt / Mathf.Max(0.05f, flashFade));

            bool low = q > 0 && q <= lowHealthQuarters;
            _low = Mathf.MoveTowards(_low, low ? 1f : 0f, dt * 1.5f);
            if (_low > 0f) _beatTime = Mathf.Repeat(_beatTime + dt, Mathf.Max(0.3f, heartbeatPeriod));
            else _beatTime = 0f;

            float pulse = 0f;
            if (_low > 0f)
            {
                // Lub-dub: a strong beat then a softer one shortly after, then rest.
                float t = _beatTime;
                float lub = Bump(t, 0.06f, 0.07f);
                float dub = Bump(t, 0.30f, 0.08f) * 0.7f;
                pulse = (0.35f + 0.65f * Mathf.Max(lub, dub)) * lowHealthStrength * _low;
            }

            float flashEase = _flash * _flash * (3f - 2f * _flash); // smooth tail
            _alpha = Mathf.Clamp01(Mathf.Max(flashEase * flashStrength, pulse));
        }

        /// <summary>Smooth bump centred on <paramref name="centre"/> with the given half-width.</summary>
        private static float Bump(float t, float centre, float width)
        {
            float x = (t - centre) / width;
            return Mathf.Exp(-x * x);
        }

        private void OnGUI()
        {
            if (_alpha <= 0.003f || _vignette == null) return;
            if (TitleScreen.Active || HUD.IsMenuOpen) return;
            if (Event.current == null || Event.current.type != EventType.Repaint) return;

            GUI.depth = 10; // behind the HUD (lower depth draws on top)
            var old = GUI.color;
            GUI.color = new Color(tint.r, tint.g, tint.b, _alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _vignette, ScaleMode.StretchToFill);
            GUI.color = old;
        }

        /// <summary>White radial gradient: clear in the middle, opaque toward the edges (tinted by GUI.color).</summary>
        private static Texture2D MakeVignette(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Hurt Vignette",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    // Slightly squarer than a circle so the corners and sides both glow on a wide screen.
                    float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(dx), 3f) + Mathf.Pow(Mathf.Abs(dy), 3f), 1f / 3f);
                    float a = Mathf.InverseLerp(0.55f, 1.05f, d);
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
