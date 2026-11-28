using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Prototype on-screen display drawn with IMGUI (no UI assets needed): hearts, wind
    /// compass, Helix notes and song hints, beat pulse, parry prompt, lock-on marker,
    /// messages, help (F1) and pause (Esc). To be replaced by a styled UI Toolkit HUD.
    /// </summary>
    public sealed class HUD : MonoBehaviour
    {
        public static HUD Instance { get; private set; }
        public static bool IsMenuOpen { get; private set; }

        private static string _message;
        private static float _messageUntil;
        private bool _showHelp = true;
        private float _helpAutoHide;
        private GUIStyle _big, _small, _center, _box;
        private Texture2D _white;

        private void Awake()
        {
            Instance = this;
            _helpAutoHide = Time.unscaledTime + 14f;
        }

        private void OnDestroy() { if (Instance == this) { Instance = null; IsMenuOpen = false; } }

        public static void ShowMessage(string text, float seconds)
        {
            _message = text;
            _messageUntil = Time.unscaledTime + seconds;
        }

        private void Update()
        {
            if (TitleScreen.Active) return; // the title owns the screen and the keys until the game starts
            var input = GameInput.Current;
            if (input.HelpPressed) _showHelp = !_showHelp;
            if (_showHelp && Time.unscaledTime > _helpAutoHide && _helpAutoHide > 0f) { _showHelp = false; _helpAutoHide = -1f; }
            if (input.PausePressed)
            {
                IsMenuOpen = !IsMenuOpen;
                Time.timeScale = IsMenuOpen ? 0f : 1f;
                GameInput.LockCursor(!IsMenuOpen);
            }
        }

        private void EnsureStyles()
        {
            if (_big != null) return;
            _white = Texture2D.whiteTexture;
            _big = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _big.normal.textColor = Color.white;
            _small = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
            _small.normal.textColor = Color.white;
            _center = new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            _box = new GUIStyle(GUI.skin.box) { fontSize = 15, alignment = TextAnchor.UpperLeft, wordWrap = true, padding = new RectOffset(14, 14, 12, 12) };
            _box.normal.textColor = Color.white;
        }

        private void OnGUI()
        {
            if (TitleScreen.Active) return;
            EnsureStyles();
            float s = Screen.height / 1080f;
            var player = PlayerController.Instance;

            if (player != null) DrawHearts(player.Health, s);
            DrawWind(s);
            DrawHelix(s);
            DrawEnemyBars(player, s);
            DrawCombatMarkers(player, s);

            if (!string.IsNullOrEmpty(_message) && Time.unscaledTime < _messageUntil)
            {
                float a = Mathf.Clamp01((_messageUntil - Time.unscaledTime) * 2f);
                var r = new Rect(Screen.width * 0.2f, Screen.height * 0.68f, Screen.width * 0.6f, 110f * s);
                Shadowed(r, _message, _big, a);
            }

            if (!GameInput.CursorLocked && !IsMenuOpen)
                Shadowed(new Rect(0, Screen.height - 40f * s, Screen.width, 30f * s), "Click the game to control the camera with the mouse", _center, 0.8f);

            if (_showHelp) DrawHelp(s);
            if (IsMenuOpen) DrawPause(s);
        }

        private void Shadowed(Rect r, string text, GUIStyle style, float alpha)
        {
            var c = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.6f * alpha);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
            style.normal.textColor = new Color(c.r, c.g, c.b, alpha);
            GUI.Label(r, text, style);
            style.normal.textColor = c;
        }

        private void Fill(Rect r, Color c)
        {
            var prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = prev;
        }

        private void DrawHearts(Health h, float s)
        {
            int hearts = h.MaxQuarters / Health.QuartersPerHeart;
            float size = 34f * s;
            for (int i = 0; i < hearts; i++)
            {
                int q = Mathf.Clamp(h.Quarters - i * Health.QuartersPerHeart, 0, Health.QuartersPerHeart);
                var r = new Rect(24f * s + i * (size + 6f * s), 24f * s, size, size);
                Fill(r, new Color(0.15f, 0.05f, 0.08f, 0.6f));
                // Fill quarters as pie-like segments (left-to-right strips for the prototype).
                var fill = new Rect(r.x + 3, r.y + 3, (r.width - 6) * (q / 4f), r.height - 6);
                Fill(fill, new Color(0.95f, 0.25f, 0.32f, 1f));
            }
        }

        private void DrawWind(float s)
        {
            var wind = WindSystem.Instance;
            var cam = ThirdPersonCamera.Instance;
            if (wind == null || cam == null) return;
            float size = 90f * s;
            var center = new Vector2(Screen.width - 24f * s - size * 0.5f, 24f * s + size * 0.5f);
            Fill(new Rect(center.x - size / 2, center.y - size / 2, size, size), new Color(0.05f, 0.1f, 0.2f, 0.45f));
            // Arrow relative to camera yaw.
            float rel = (wind.windYaw - cam.Yaw) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Sin(rel), -Mathf.Cos(rel));
            for (int i = 0; i < 9; i++)
            {
                float u = i / 8f;
                var p = center + dir * Mathf.Lerp(-size * 0.35f, size * 0.38f, u);
                float d = Mathf.Lerp(5f, 11f, u) * s;
                Fill(new Rect(p.x - d / 2, p.y - d / 2, d, d), new Color(1f, 1f, 1f, Mathf.Lerp(0.35f, 1f, u)));
            }
            Shadowed(new Rect(center.x - size / 2, center.y + size / 2, size, 24f * s), "WIND", _center, 0.9f);
        }

        private void DrawHelix(float s)
        {
            var helix = HelixController.Instance;
            var session = GameSession.Instance;
            if (helix == null || session == null) return;

            // Beat pulse: a small ring at the bottom centre that flashes on every beat.
            float phase = session.Beat.BeatPhase;
            float pulse = Mathf.Pow(1f - phase, 6f);
            float ps = (16f + 10f * pulse) * s;
            Fill(new Rect(Screen.width * 0.5f - ps / 2, Screen.height - 70f * s - ps / 2, ps, ps), new Color(1f, 0.95f, 0.7f, 0.25f + 0.6f * pulse * (helix.IsOut ? 1f : 0.4f)));

            if (!helix.IsOut) return;

            // Keys and their bindings.
            string[] keys = { "1 / J", "2 / K", "3 / L", "4 / ;" };
            float w = 120f * s, h = 54f * s;
            float x0 = Screen.width * 0.5f - 2f * (w + 10f * s);
            for (int k = 0; k < 4; k++)
            {
                var b = Bases.All[k];
                var (cr, cg, cb) = b.Color();
                var r = new Rect(x0 + k * (w + 10f * s), Screen.height - 170f * s, w, h);
                Fill(r, new Color(cr, cg, cb, 0.85f));
                Shadowed(r, $"{b}   [{keys[k]}]", _center, 1f);
            }

            // Recently played notes.
            var sb = new System.Text.StringBuilder();
            foreach (var n in helix.RecentNotes) sb.Append(n.note).Append(' ');
            Shadowed(new Rect(0, Screen.height - 230f * s, Screen.width, 40f * s), sb.ToString(), _big, 1f);

            // Song list with progress hints.
            var list = new System.Text.StringBuilder("Songs you know:\n");
            foreach (var song in session.Songs.Known)
            {
                int prog = session.Songs.PrefixProgress(song);
                list.Append(prog > 0 ? "> " : "   ").Append(song.DisplayName).Append("   ").Append(song.Notation).Append('\n');
            }
            GUI.Box(new Rect(24f * s, Screen.height * 0.35f, 360f * s, (40f + 26f * session.Songs.Known.Count) * s), list.ToString(), _box);
        }

        private void DrawCombatMarkers(PlayerController player, float s)
        {
            var cam = Camera.main;
            if (player == null || cam == null) return;

            if (player.CurrentLockTarget != null)
            {
                Vector3 sp = cam.WorldToScreenPoint(player.CurrentLockTarget.MarkerPosition);
                if (sp.z > 0f)
                {
                    float d = 18f * s;
                    Fill(new Rect(sp.x - d / 2, Screen.height - sp.y - d / 2, d, d), new Color(1f, 0.85f, 0.2f, 0.9f));
                }
            }

            var parry = EnemyRegistry.ParryPromptNear(player.transform.position, 4.2f);
            if (parry != null)
            {
                Vector3 sp = cam.WorldToScreenPoint(parry.ParryPosition + Vector3.up * 2.9f);
                if (sp.z > 0f)
                    Shadowed(new Rect(sp.x - 120f * s, Screen.height - sp.y - 30f * s, 240f * s, 50f * s), "PARRY! (attack now)", _big, 1f);
            }
        }

        /// <summary>
        /// Small bars over enemies you've hurt, and a big named bar at the top of the screen for a boss.
        /// Each bar keeps a trailing "recent damage" segment that drains after the hit, so chunks read clearly.
        /// </summary>
        private readonly System.Collections.Generic.Dictionary<IEnemyStatus, float> _trail = new System.Collections.Generic.Dictionary<IEnemyStatus, float>();

        private void DrawEnemyBars(PlayerController player, float s)
        {
            var cam = Camera.main;
            if (player == null || cam == null) return;
            IEnemyStatus boss = null;
            foreach (var e in EnemyRegistry.All)
            {
                if (e == null) continue;
                if (!_trail.TryGetValue(e, out float trail)) trail = e.Health01;
                trail = trail > e.Health01 ? Mathf.MoveTowards(trail, e.Health01, Time.unscaledDeltaTime * 0.35f) : e.Health01;
                _trail[e] = trail;
                if (!e.ShowBar) continue;
                if (e.IsBoss) { boss = e; continue; }
                Vector3 wp = e.BarPosition;
                if ((wp - player.transform.position).sqrMagnitude > 30f * 30f) continue;
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0f) continue;
                float w = 84f * s, h = 9f * s;
                var r = new Rect(sp.x - w / 2, Screen.height - sp.y - h / 2, w, h);
                Bar(r, e.Health01, trail, new Color(0.95f, 0.34f, 0.3f), s);
            }
            if (boss != null)
            {
                _trail.TryGetValue(boss, out float bt);
                float w = Mathf.Min(760f * s, Screen.width * 0.6f), h = 18f * s;
                var r = new Rect(Screen.width * 0.5f - w / 2, 70f * s, w, h);
                Shadowed(new Rect(r.x, r.y - 34f * s, w, 30f * s), boss.DisplayName, _center, 1f);
                Bar(r, boss.Health01, bt, new Color(0.86f, 0.3f, 0.95f), s);
            }
        }

        private void Bar(Rect r, float value, float trail, Color fill, float s)
        {
            float b = Mathf.Max(1f, 2f * s);
            Fill(new Rect(r.x - b, r.y - b, r.width + 2 * b, r.height + 2 * b), new Color(0f, 0f, 0f, 0.65f));
            Fill(r, new Color(0.12f, 0.1f, 0.14f, 0.85f));
            Fill(new Rect(r.x, r.y, r.width * trail, r.height), new Color(1f, 0.92f, 0.75f, 0.85f));
            Fill(new Rect(r.x, r.y, r.width * value, r.height), fill);
            Fill(new Rect(r.x, r.y, r.width * value, r.height * 0.35f), new Color(1f, 1f, 1f, 0.22f)); // sheen
        }

        private void DrawHelp(float s)
        {
            string text =
                "GOD'S RHYTHM - prototype controls   (F1 to hide/show)\n\n" +
                "Move: WASD / left stick     Walk: hold Alt\n" +
                "Camera: mouse / right stick\n" +
                "Jump: Space / A     Roll: Left Shift / B\n" +
                "Sword: left mouse / X     Lock on: hold right mouse / LT\n" +
                "  While locked on: Jump + left/right = side hop, Jump + back = backflip\n" +
                "Helix: hold Q / LB, then play notes 1 2 3 4 (A T C G)\n" +
                "  Gamepad: hold LB and press A B X Y\n" +
                "Boat: E to board / go ashore, Space sail, A/D steer, Shift hop\n" +
                "Talk: E / Y near villagers\n\n" +
                "Try: answer the singing stone, play the Song of Breath (G A C  C A G)\n" +
                "to turn the wind, then sail. Free the grey husks.\n" +
                "Wisps: swing at their silence orbs to bat them back (on the beat = faster).";
            GUI.Box(new Rect(Screen.width - 640f * s, Screen.height - 470f * s, 610f * s, 430f * s), text, _box);
        }

        private void DrawPause(float s)
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.5f));
            var r = new Rect(Screen.width * 0.5f - 200f * s, Screen.height * 0.5f - 120f * s, 400f * s, 240f * s);
            GUI.Box(r, "", _box);
            Shadowed(new Rect(r.x, r.y + 20f * s, r.width, 40f * s), "Paused", _big, 1f);
            if (GUI.Button(new Rect(r.x + 60f * s, r.y + 90f * s, r.width - 120f * s, 50f * s), "Resume"))
            {
                IsMenuOpen = false;
                Time.timeScale = 1f;
                GameInput.LockCursor(true);
            }
            if (GUI.Button(new Rect(r.x + 60f * s, r.y + 155f * s, r.width - 120f * s, 50f * s), "Quit"))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }
    }
}
