using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A small autosave icon bottom-left: a spinning double helix of the four note colours with "Saving",
    /// shown for about 1.2 s whenever the game saves. It notices saves by watching the save entry in
    /// PlayerPrefs (no hook needed); <see cref="Flash"/> can also be called directly.
    /// </summary>
    public sealed class SaveIndicator : MonoBehaviour
    {
        public static SaveIndicator Instance { get; private set; }

        [Tooltip("Seconds the icon stays up after a save.")]
        public float showSeconds = 1.2f;
        [Tooltip("Seconds between checks of the save entry.")]
        public float pollInterval = 0.25f;

        private string _lastSave;
        private bool _primed;
        private float _nextPoll;
        private float _shownAt = -100f;
        private GUIStyle _style;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Shows the icon now (e.g. from SaveSystem right after it writes).</summary>
        public static void Flash()
        {
            if (Instance != null) Instance._shownAt = Time.unscaledTime;
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + pollInterval;
            string now = PlayerPrefs.GetString(SaveSystem.Key, "");
            if (!_primed)
            {
                // The first read is the save we started with, not a new one.
                _primed = true;
                _lastSave = now;
                return;
            }
            if (!string.Equals(now, _lastSave, System.StringComparison.Ordinal))
            {
                _lastSave = now;
                if (!string.IsNullOrEmpty(now) && !TitleScreen.Active) Flash();
            }
        }

        private void OnGUI()
        {
            float age = Time.unscaledTime - _shownAt;
            if (age < 0f || age > showSeconds || PhotoMode.Active) return;
            GUI.depth = -8;
            float s = Screen.height / 1080f;
            // Fade in quickly, out over the last 0.3 s.
            float a = Mathf.Clamp01(age / 0.15f) * Mathf.Clamp01((showSeconds - age) / 0.3f);

            float size = 46f * s;
            var c = new Vector2(30f * s + size * 0.5f, Screen.height - 30f * s - size * 0.5f);
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            _style.fontSize = Mathf.Max(10, Mathf.RoundToInt(18f * s * GameSettings.TextScale));
            Vector2 ts = _style.CalcSize(new GUIContent("Saving"));

            var plate = new Rect(c.x - size * 0.5f - 8f * s, c.y - size * 0.5f - 6f * s, size + ts.x + 30f * s, size + 12f * s);
            PromptDraw.Round(plate, new Color(0.03f, 0.04f, 0.1f, 0.55f * a), plate.height * 0.5f);

            // Two strands of dots twisting around a vertical axis: the front dots are bigger and brighter.
            float t = Time.unscaledTime * 4f;
            const int pairs = 4;
            for (int i = 0; i < pairs; i++)
            {
                float y = c.y + (i - (pairs - 1) * 0.5f) * (size / pairs);
                float ph = t + i * 0.9f;
                for (int strand = 0; strand < 2; strand++)
                {
                    float ang = ph + strand * Mathf.PI;
                    float x = c.x + Mathf.Sin(ang) * size * 0.32f;
                    float depth = 0.5f + 0.5f * Mathf.Cos(ang); // 1 = front
                    var b = Bases.All[(i + strand * 2) % 4];
                    Color col = GameSettings.HelixColor(b);
                    float d = Mathf.Lerp(5f, 10f, depth) * s;
                    col = Color.Lerp(col * 0.55f, col, depth);
                    col.a = a * Mathf.Lerp(0.6f, 1f, depth);
                    PromptDraw.Round(new Rect(x - d * 0.5f, y - d * 0.5f, d, d), col, d * 0.5f);
                }
                // The rung between the pair, faint.
                float rx = Mathf.Abs(Mathf.Sin(ph)) * size * 0.32f;
                PromptDraw.Round(new Rect(c.x - rx, y - 1f * s, rx * 2f, 2f * s), new Color(1f, 1f, 1f, 0.18f * a), 1f * s);
            }

            var lr = new Rect(c.x + size * 0.5f + 8f * s, c.y - ts.y * 0.5f, ts.x + 8f * s, ts.y);
            _style.normal.textColor = new Color(0f, 0f, 0f, 0.5f * a);
            GUI.Label(new Rect(lr.x + 1.5f * s, lr.y + 1.5f * s, lr.width, lr.height), "Saving", _style);
            _style.normal.textColor = new Color(1f, 0.97f, 0.88f, a);
            GUI.Label(lr, "Saving", _style);
        }
    }
}
