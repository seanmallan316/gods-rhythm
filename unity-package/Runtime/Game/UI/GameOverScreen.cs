using System.Collections;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// When Asa's hearts run out: input freezes, the world drops into slow motion, the screen fades to
    /// black with "Your song fades..." and a hint, then she wakes at her last safe spot and the picture
    /// fades back in. Drawn with IMGUI like the HUD.
    ///
    /// Respawning itself is left to <see cref="PlayerController"/>'s own death handling (it revives and
    /// respawns two game-seconds after death); this screen only covers it, and runs the revive itself
    /// as a fallback if that ever stops happening.
    /// </summary>
    public sealed class GameOverScreen : MonoBehaviour
    {
        /// <summary>True from the moment of death until the picture has faded back in.</summary>
        public static bool Active { get; private set; }

        [Tooltip("Time scale during the death slow-motion.")]
        [Range(0.05f, 1f)] public float slowMotionScale = 0.25f;
        [Tooltip("Real seconds of slow motion before the fade starts.")]
        public float slowMotionSeconds = 0.35f;
        [Tooltip("Real seconds to fade to black.")]
        public float fadeOutSeconds = 1.0f;
        [Tooltip("Minimum real seconds the black screen (and its text) is held.")]
        public float holdSeconds = 2.2f;
        [Tooltip("Real seconds to fade back in after respawning.")]
        public float fadeInSeconds = 1.1f;
        [Tooltip("If the player has not been revived this long after the screen went black, revive and respawn here.")]
        public float fallbackReviveSeconds = 3.5f;

        public string title = "Your song fades...";
        public string[] hints =
        {
            "Hint: strike on the beat - your sword hits harder and wisps' orbs fly back faster.",
            "Hint: when a husk's eyes flare, swing as PARRY! appears to stagger it.",
            "Hint: cut the grass when you're hurt - hearts hide in it.",
            "Hint: the Grey Warden's shockwave rolls along the ground. Jump it!",
            "Hint: hold right mouse / LT to lock on, then jump sideways to dodge.",
            "Hint: a husk that blocks you is reading your swings. Mix them up.",
        };

        private float _black;       // 0..1 overlay alpha
        private float _textAlpha;
        private string _hint = "";
        private GUIStyle _titleStyle, _hintStyle;
        private Texture2D _white;
        private bool _touchedTimeScale;

        private void OnDisable()
        {
            if (Active) RestoreTimeScale();
            Active = false;
        }

        private void Update()
        {
            if (Active || TitleScreen.Active) return;
            var pc = PlayerController.Instance;
            if (pc == null || pc.Health == null) return;
            if (pc.Health.IsDead) StartCoroutine(Sequence(pc));
        }

        private IEnumerator Sequence(PlayerController pc)
        {
            Active = true;
            _hint = hints != null && hints.Length > 0 ? hints[Random.Range(0, hints.Length)] : "";
            pc.InputLocked = true;

            // 1. Slow motion as Asa crumples.
            SetTimeScale(slowMotionScale);
            ThirdPersonCamera.Instance?.Shake(0.12f);
            GameAudio.Play(GameAudio.Sfx.Restore, Vector3.zero, 0.35f, 0.55f);
            yield return WaitReal(slowMotionSeconds, pc);

            // 2. Fade to black (still slowed), the words rising with it.
            for (float t = 0f; t < fadeOutSeconds; t += Time.unscaledDeltaTime)
            {
                float u = Mathf.Clamp01(t / fadeOutSeconds);
                _black = u * u * (3f - 2f * u);
                _textAlpha = Mathf.Clamp01((u - 0.4f) / 0.6f);
                if (pc != null) pc.InputLocked = true;
                yield return null;
            }
            _black = 1f;
            _textAlpha = 1f;

            // 3. Black: normal time again, so PlayerController's own death routine revives and respawns.
            SetTimeScale(1f);
            float held = 0f;
            while (true)
            {
                pc = PlayerController.Instance;
                if (pc == null) break;
                pc.InputLocked = true; // its routine unlocks input as soon as it respawns; keep it frozen until we fade in
                bool revived = !pc.Health.IsDead;
                if (!revived && held >= fallbackReviveSeconds)
                {
                    // Nobody revived Asa: do it here.
                    pc.Health.Revive(pc.Health.MaxQuarters);
                    pc.Respawn();
                    revived = true;
                }
                if (revived && held >= holdSeconds) break;
                if (!HUD.IsMenuOpen) held += Time.unscaledDeltaTime;
                yield return null;
            }

            // 4. Wake up: fade back in.
            GameAudio.Play(GameAudio.Sfx.SongLearned, Vector3.zero, 0.45f);
            if (pc != null) GameFX.Notes(pc.transform.position + Vector3.up, new Color(1f, 0.9f, 0.6f), 12);
            for (float t = 0f; t < fadeInSeconds; t += Time.unscaledDeltaTime)
            {
                float u = Mathf.Clamp01(t / fadeInSeconds);
                _black = 1f - u * u * (3f - 2f * u);
                _textAlpha = Mathf.Clamp01(1f - u * 2.5f);
                if (pc != null) pc.InputLocked = true;
                yield return null;
            }
            _black = 0f;
            _textAlpha = 0f;
            if (pc != null) pc.InputLocked = false;
            RestoreTimeScale();
            Active = false;
        }

        private IEnumerator WaitReal(float seconds, PlayerController pc)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (pc != null) pc.InputLocked = true;
                yield return null;
            }
        }

        private void SetTimeScale(float scale)
        {
            if (HUD.IsMenuOpen) return; // the pause menu owns the clock while it's open
            Time.timeScale = scale;
            _touchedTimeScale = true;
        }

        private void RestoreTimeScale()
        {
            if (_touchedTimeScale && !HUD.IsMenuOpen) Time.timeScale = 1f;
            _touchedTimeScale = false;
        }

        private void OnGUI()
        {
            if (_black <= 0.001f && _textAlpha <= 0.001f) return;
            GUI.depth = -100; // over the HUD (lower depth draws on top)
            if (_white == null) _white = Texture2D.whiteTexture;
            if (_titleStyle == null)
            {
                _titleStyle = CelticStyle.NewStyle(CelticFont.Title, TextAnchor.MiddleCenter);
                _hintStyle = CelticStyle.NewStyle(CelticFont.Italic, TextAnchor.MiddleCenter, wrap: true);
            }
            float s = Screen.height / 1080f;
            _titleStyle.fontSize = CelticStyle.FontPx(CelticFont.Title, 66f * s * CelticStyle.SoftScale(0.4f), 16);
            CelticStyle.FitWidth(_titleStyle, title, Screen.width - 120f * s, 14);
            _hintStyle.fontSize = CelticStyle.FontPx(CelticFont.Italic, 26f * s * GameSettings.TextScale, 11);

            var old = GUI.color;
            GUI.color = new Color(0.02f, 0.02f, 0.05f, _black);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _white);
            GUI.color = old;

            if (_textAlpha > 0.001f)
            {
                // The words drift up slightly as they appear.
                float rise = (1f - _textAlpha) * 18f * s;
                // Pale, tarnished silver-gold lettering (the song is fading), a knot line, then the hint.
                var titleRect = new Rect(0, Screen.height * 0.40f + rise, Screen.width, 100f * s);
                CelticStyle.TitleText(titleRect, title, _titleStyle, s, _textAlpha, 4f * s, true, new Color(0.96f, 0.93f, 0.86f), new Color(0.78f, 0.72f, 0.62f));
                CelticStyle.Divider(Screen.width * 0.5f, titleRect.yMax + 8f * s, Mathf.Min(560f * s, Screen.width * 0.5f), s, _textAlpha * 0.8f);
                var hintRect = new Rect(Screen.width * 0.2f, Screen.height * 0.55f + rise, Screen.width * 0.6f, 80f * s * GameSettings.TextScale);
                Label(hintRect, _hint, _hintStyle, new Color(0.80f, 0.86f, 0.97f, _textAlpha * 0.92f));
            }
        }

        private static void Label(Rect r, string text, GUIStyle style, Color c)
        {
            var prev = style.normal.textColor;
            style.normal.textColor = c;
            GUI.Label(r, text, style);
            style.normal.textColor = prev;
        }
    }
}
