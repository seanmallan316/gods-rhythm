using UnityEngine;
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GodsRhythm.Game
{
    /// <summary>
    /// Opening title: the camera glides around the island while the logo fades in; any key or button
    /// starts the game, and the shot sweeps down into the gameplay camera behind Asa. Player input stays
    /// locked until then. Runs after the gameplay camera so it can override and then blend out of it.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class TitleScreen : MonoBehaviour
    {
        public static bool Active { get; private set; }

        public string title = "GOD'S RHYTHM";
        public string subtitle = "Every heart holds a song";
        [Tooltip("The flyover circles this point.")]
        public Vector3 orbitCenter = new Vector3(0f, 6f, -4f);
        public float orbitRadius = 72f;
        public float orbitHeight = 24f;
        [Tooltip("Degrees per second.")]
        public float orbitSpeed = 4f;
        public float blendSeconds = 1.8f;

        private Camera _cam;
        private ThirdPersonCamera _gameplayCam;
        private float _t, _blend = -1f, _fade;
        private Vector3 _fromPos;
        private Quaternion _fromRot;
        private GUIStyle _titleStyle, _subStyle, _promptStyle;
        private Texture2D _vignette;

        private void Start()
        {
            _cam = Camera.main;
            if (_cam == null) { enabled = false; return; }
            _gameplayCam = _cam.GetComponent<ThirdPersonCamera>();
            Active = true;
            SetPlayerLocked(true);
            _vignette = MakeVignette(128);
        }

        private void OnDisable()
        {
            Active = false;
        }

        private void LateUpdate()
        {
            if (_cam == null) return;
            _t += Time.unscaledDeltaTime;

            if (_blend < 0f)
            {
                // Flyover: a slow orbit that looks across the island.
                _fade = Mathf.Clamp01(_t / 2.5f);
                float a = (_t * orbitSpeed + 200f) * Mathf.Deg2Rad;
                Vector3 pos = orbitCenter + new Vector3(Mathf.Cos(a) * orbitRadius, orbitHeight + Mathf.Sin(_t * 0.15f) * 3f, Mathf.Sin(a) * orbitRadius);
                _cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(orbitCenter + Vector3.down * 2f - pos));
                if (_t > 1.2f && AnyPressed()) BeginGame();
                return;
            }

            // Sweep from the flyover pose down into the gameplay camera (which has already run this frame).
            _blend += Time.unscaledDeltaTime / blendSeconds;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_blend));
            u = u * u * (3f - 2f * u);
            Vector3 targetPos = _cam.transform.position;
            Quaternion targetRot = _cam.transform.rotation;
            // Arc over the top rather than cutting through the hill.
            Vector3 p = Vector3.Lerp(_fromPos, targetPos, u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 8f);
            _cam.transform.SetPositionAndRotation(p, Quaternion.Slerp(_fromRot, targetRot, u));
            _fade = 1f - Mathf.Clamp01(_blend * 2.5f);
            if (_blend >= 1f)
            {
                SetPlayerLocked(false);
                enabled = false;
            }
        }

        private void BeginGame()
        {
            _fromPos = _cam.transform.position;
            _fromRot = _cam.transform.rotation;
            _blend = 0f;
            Active = false; // the HUD can come back while the camera sweeps in
            if (_gameplayCam != null) _gameplayCam.enabled = true; // it runs first each frame; we blend out of the flyover into it
            GameAudio.Play(GameAudio.Sfx.SongLearned, Vector3.zero, 0.7f);
        }

        private void SetPlayerLocked(bool locked)
        {
            var pc = PlayerController.Instance != null ? PlayerController.Instance : FindFirstObjectByType<PlayerController>();
            if (pc != null) pc.InputLocked = locked;
            if (locked && _gameplayCam != null) _gameplayCam.enabled = false;
            if (locked) GameInput.LockCursor(false);
        }

        private static bool AnyPressed()
        {
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            var pad = Gamepad.current;
            if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) return true;
            return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.anyKeyDown;
#else
            return false;
#endif
        }

        private void OnGUI()
        {
            if (_fade <= 0.001f) return;
            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                _subStyle = new GUIStyle(_titleStyle) { fontStyle = FontStyle.Italic };
                _promptStyle = new GUIStyle(_titleStyle) { fontStyle = FontStyle.Normal };
            }
            float s = Screen.height / 1080f;
            _titleStyle.fontSize = Mathf.RoundToInt(118 * s);
            _subStyle.fontSize = Mathf.RoundToInt(34 * s);
            _promptStyle.fontSize = Mathf.RoundToInt(28 * s);

            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, _fade * 0.85f);
            if (_vignette != null) GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _vignette, ScaleMode.StretchToFill);

            // Title with a soft drop shadow and a slow breath of scale.
            float breathe = 1f + Mathf.Sin(_t * 0.8f) * 0.01f;
            var titleRect = new Rect(0, Screen.height * 0.24f, Screen.width, 160 * s * breathe);
            Shadowed(titleRect, title, _titleStyle, new Color(1f, 0.97f, 0.88f, _fade), 5f * s);
            var subRect = new Rect(0, titleRect.yMax + 4 * s, Screen.width, 50 * s);
            Shadowed(subRect, subtitle, _subStyle, new Color(0.85f, 0.93f, 1f, _fade * Mathf.Clamp01((_t - 1f) / 1.5f)), 3f * s);

            if (_blend < 0f)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(_t * 2.6f);
                var promptRect = new Rect(0, Screen.height * 0.8f, Screen.width, 40 * s);
                Shadowed(promptRect, "press any key", _promptStyle, new Color(1f, 1f, 1f, _fade * pulse * Mathf.Clamp01((_t - 2f) / 1f)), 2f * s);
            }
            GUI.color = old;
        }

        private static void Shadowed(Rect r, string text, GUIStyle style, Color color, float offset)
        {
            var c = style.normal.textColor;
            style.normal.textColor = new Color(0.05f, 0.07f, 0.15f, color.a * 0.55f);
            GUI.Label(new Rect(r.x + offset, r.y + offset, r.width, r.height), text, style);
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            style.normal.textColor = c;
        }

        private static Texture2D MakeVignette(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Title Vignette" };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx * 0.7f + dy * dy) - 0.35f);
                    px[y * size + x] = new Color(0.04f, 0.06f, 0.14f, Mathf.SmoothStep(0f, 0.75f, d));
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
