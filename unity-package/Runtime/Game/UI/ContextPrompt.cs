using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The context action label: small rounded badges in the bottom-right corner showing the button
    /// and what it does right now ("E  Talk", "E  Board", "Space  Sail", "Click  Attack"...). Worked out
    /// each frame from public game state; hidden on the title, in the pause menu and during dialogue.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class ContextPrompt : MonoBehaviour
    {
        public static ContextPrompt Instance { get; private set; }

        [Tooltip("Show Attack when an engaged enemy is this close (metres), even without lock-on.")]
        public float enemyRange = 7f;
        [Tooltip("Show Parry when a parryable attack is winding up this close (metres).")]
        public float parryRange = 4.2f;

        private struct Entry
        {
            public string Key, Label;
            public bool Urgent;
            public Entry(string key, string label, bool urgent = false) { Key = key; Label = label; Urgent = urgent; }
        }

        private readonly List<Entry> _entries = new List<Entry>(4);
        private readonly List<Entry> _shown = new List<Entry>(4);
        private string _sig = "", _shownSig = "";
        private float _alpha;      // fades the whole stack in/out
        private float _change = 1f; // 0 right after the content changes (for a little pop)
        private GUIStyle _keyStyle, _labelStyle;

        private void Awake() { Instance = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Update()
        {
            Collect();
            float dt = Time.unscaledDeltaTime;
            bool any = _entries.Count > 0;
            if (any && _sig != _shownSig)
            {
                // New content: swap it in (a quick pop instead of a cross-fade).
                _shown.Clear();
                _shown.AddRange(_entries);
                _shownSig = _sig;
                _change = 0f;
            }
            _alpha = Mathf.MoveTowards(_alpha, any ? 1f : 0f, dt * (any ? 8f : 5f));
            if (_alpha <= 0f) { _shown.Clear(); _shownSig = ""; }
            _change = Mathf.MoveTowards(_change, 1f, dt * 6f);
        }

        /// <summary>Works out which actions apply right now.</summary>
        private void Collect()
        {
            _entries.Clear();
            _sig = "";
            var player = PlayerController.Instance;
            if (player == null || TitleScreen.Active || HUD.IsMenuOpen || DialogueBox.IsOpen) return;

            if (player.IsOnBoat)
            {
                if (!SunkenTreasure.HaulInProgress)
                {
                    var boat = WorldQuery.OccupiedBoat();
                    var sunk = SunkenTreasure.FindHaulable(player);
                    var dragon = Moralith.FindTalkable(player);
                    _entries.Add(sunk != null ? new Entry(GameInput.InteractKey, "Haul up", urgent: true)
                               : dragon != null ? new Entry(GameInput.InteractKey, "Talk", urgent: true)
                               : new Entry(GameInput.InteractKey, "Go ashore"));
                    if (boat != null)
                    {
                        bool sailUp = boat.Model != null && boat.Model.SailUp;
                        if (sunk == null && sailUp && SunkenTreasure.OverSpot(boat) != null)
                            _entries.Add(new Entry(GameInput.SailKey, "Lower sail to stop", urgent: true));
                        else
                            _entries.Add(new Entry(GameInput.SailKey, sailUp ? "Lower sail" : "Raise sail"));
                        _entries.Add(new Entry(GameInput.HopKey, "Hop"));
                    }
                }
            }
            else if (player.IsOnLadder || player.IsHanging)
            {
                if (!player.InputLocked && player.CanLetGo)
                {
                    if (player.IsHanging && player.CanClimbUp) _entries.Add(new Entry(GameInput.JumpKey, "Climb up"));
                    if (player.IsOnLadder) _entries.Add(new Entry(GameInput.JumpKey, "Jump off"));
                    _entries.Add(new Entry(GameInput.HopKey, "Let go"));
                }
            }
            else if (!player.IsClimbing && !player.InputLocked)
            {
                // The ledge climb is a short automatic vault with no input, so nothing shows while climbing.
                bool helixOut = HelixController.Instance != null && HelixController.Instance.IsOut;
                if (!helixOut)
                {
                    Vector3 p = player.transform.position;
                    if (WorldQuery.FreeBoatInReach(p) != null)
                        _entries.Add(new Entry(GameInput.InteractKey, "Board"));
                    else if (Villager.FindTalkable(player) != null)
                        _entries.Add(new Entry(GameInput.InteractKey, "Talk"));
                    else if (CastPresence.FindTalkable(player) != null)
                        _entries.Add(new Entry(GameInput.InteractKey, "Talk"));
                    else if (TreasureChest.FindOpenable(player) is TreasureChest chest)
                        _entries.Add(new Entry(GameInput.InteractKey, chest.IsLocked ? "Check" : "Open"));
                    else if (player.LadderInReach != null)
                        _entries.Add(new Entry(GameInput.InteractKey, "Climb"));

                    if (EnemyRegistry.ParryPromptNear(p, parryRange) != null)
                        _entries.Add(new Entry(GameInput.AttackKey, "Parry!", urgent: true));
                    else if (player.CurrentLockTarget != null || EnemyNear(p))
                        _entries.Add(new Entry(GameInput.AttackKey, "Attack"));
                }
            }

            for (int i = 0; i < _entries.Count; i++) _sig += _entries[i].Key + _entries[i].Label + "|";
        }

        private bool EnemyNear(Vector3 p)
        {
            var all = EnemyRegistry.All;
            float r2 = enemyRange * enemyRange;
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i];
                if (e == null || !e.ShowBar) continue;
                if ((e.BarPosition - p).sqrMagnitude < r2 + 16f) return true; // bar sits a couple of metres up
            }
            return false;
        }

        private void EnsureStyles()
        {
            if (_keyStyle != null) return;
            _keyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            _labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
        }

        private void OnGUI()
        {
            if (_alpha <= 0.001f || _shown.Count == 0 || TitleScreen.Active || DialogueBox.IsOpen || HUD.Hidden) return;
            EnsureStyles();
            float s = Screen.height / 1080f;
            _keyStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(21f * s));
            _labelStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(25f * s));

            float h = 50f * s, gap = 12f * s, pad = 9f * s;
            float right = Screen.width - 30f * s;
            float y = Screen.height - 74f * s - h;
            float slide = (1f - _alpha) * 40f * s;

            for (int i = _shown.Count - 1; i >= 0; i--)
            {
                var e = _shown[i];
                // Each row pops a little when the prompt changes, staggered from the bottom up.
                float stagger = Mathf.Clamp01(_change * 1.3f - (_shown.Count - 1 - i) * 0.15f);
                float pop = 1f + Mathf.Sin(stagger * Mathf.PI) * 0.08f;
                float a = _alpha * Mathf.Lerp(0.4f, 1f, stagger);

                Vector2 ks = _keyStyle.CalcSize(new GUIContent(e.Key));
                Vector2 ls = _labelStyle.CalcSize(new GUIContent(e.Label));
                float keyW = Mathf.Max(h - 2f * pad, ks.x + 18f * s);
                float w = pad + keyW + 14f * s + ls.x + 20f * s;
                float hh = h * pop, ww = w * pop;
                var r = new Rect(right - ww + slide, y - (hh - h) * 0.5f, ww, hh);

                // Badge: dark outline, translucent body, soft top sheen.
                float rad = hh * 0.5f;
                PromptDraw.Round(new Rect(r.x - 2.5f * s, r.y - 2.5f * s, r.width + 5f * s, r.height + 5f * s), new Color(0.02f, 0.03f, 0.07f, 0.45f * a), rad + 2.5f * s);
                Color body = e.Urgent ? new Color(0.48f, 0.16f, 0.36f, 0.88f * a) : new Color(0.08f, 0.10f, 0.20f, 0.80f * a);
                PromptDraw.Round(r, body, rad);
                PromptDraw.Round(new Rect(r.x + 5f * s, r.y + 3f * s, r.width - 10f * s, r.height * 0.4f), new Color(1f, 1f, 1f, 0.07f * a), rad * 0.7f);

                // Key cap: a cream rounded button with a darker lip.
                float kh = hh - 2f * pad * pop;
                var key = new Rect(r.x + pad * pop, r.y + pad * pop, keyW * pop, kh);
                PromptDraw.Round(new Rect(key.x, key.y + 3f * s, key.width, key.height), new Color(0.55f, 0.47f, 0.33f, a), kh * 0.32f);
                PromptDraw.Round(key, e.Urgent ? new Color(1f, 0.84f, 0.45f, a) : new Color(1f, 0.95f, 0.82f, a), kh * 0.32f);
                _keyStyle.normal.textColor = new Color(0.16f, 0.12f, 0.12f, a);
                GUI.Label(key, e.Key, _keyStyle);

                var lr = new Rect(key.xMax + 14f * s, r.y, ls.x + 10f * s, r.height);
                _labelStyle.normal.textColor = new Color(0f, 0f, 0f, 0.5f * a);
                GUI.Label(new Rect(lr.x + 2f * s, lr.y + 2f * s, lr.width, lr.height), e.Label, _labelStyle);
                _labelStyle.normal.textColor = e.Urgent ? new Color(1f, 0.9f, 0.6f, a) : new Color(1f, 0.98f, 0.92f, a);
                GUI.Label(lr, e.Label, _labelStyle);

                y -= h + gap;
            }
        }
    }

    /// <summary>Rounded-rectangle drawing for the IMGUI prompts and dialogue box.</summary>
    public static class PromptDraw
    {
        /// <summary>Fills a rounded rectangle (radius clamped to half the shorter side).</summary>
        public static void Round(Rect r, Color c, float radius)
        {
            if (r.width <= 0f || r.height <= 0f || c.a <= 0.001f) return;
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(r.width, r.height) * 0.5f);
            // borderWidth 0 = filled; borderRadius rounds the corners.
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);
        }
    }
}
