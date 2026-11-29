using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The current objective, a small line top-left under the hearts. While <see cref="ChapterOne"/> is in
    /// progress it follows the chapter's objective; otherwise it is worked out from live world state:
    /// Answer the Singing Stone, Grow the Song Plant, Free the husks (x/n), Free the wisps (x/n),
    /// Face the Grey Warden, Sail to the far island. Steps whose objects don't exist are skipped.
    /// A finished step flashes a tick before the next one slides in.
    /// </summary>
    public sealed class QuestTracker : MonoBehaviour
    {
        public static QuestTracker Instance { get; private set; }

        /// <summary>The objective being shown (empty when everything is done).</summary>
        public static string Current => Instance != null ? Instance._text : "";

        private const string ReachedKey = "GodsRhythm.Quest.ReachedFarIsland";

        [Tooltip("Seconds between state checks.")]
        public float pollInterval = 0.5f;
        [Tooltip("Screen position (1080p pixels) of the line's top-left corner.")]
        public Vector2 offset = new Vector2(24f, 76f);

        private string _text = "", _shownText = "", _doneText = "";
        private int _step = -1;
        private float _nextPoll, _changeT = 10f, _doneT = 10f;
        private bool _reachedFar;
        private GUIStyle _style, _head;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            _reachedFar = PlayerPrefs.GetInt(ReachedKey, 0) != 0;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Forgets saved quest progress (New Game).</summary>
        public static void ClearProgress()
        {
            PlayerPrefs.DeleteKey(ReachedKey);
            if (Instance != null) Instance._reachedFar = false;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _changeT += dt;
            _doneT += dt;
            if (_changeT >= 0f) _shownText = _text;
            if (Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + pollInterval;
            if (!SaveSystem.Loaded && SaveSystem.Instance != null) return; // wait until a saved game is applied

            int step = Evaluate(out string text);
            if (text != _text)
            {
                bool advanced = step > _step && _step >= 0 && !TitleScreen.Active;
                if (advanced && !string.IsNullOrEmpty(_shownText))
                {
                    _doneText = _shownText;
                    _doneT = 0f;
                    GameAudio.Play(GameAudio.Sfx.Restore, Vector3.zero, 0.35f, 1.3f);
                }
                _text = text;
                if (step != _step) _changeT = advanced ? -1.6f : 0f; // after the tick, the new one slides in
                else _changeT = Mathf.Max(_changeT, 0.3f);           // just a count update: no slide
                _step = step;
                if (_changeT >= 0f) _shownText = _text;
            }
        }

        /// <summary>Works out the first unfinished objective.</summary>
        private int Evaluate(out string text)
        {
            // 0. Chapter One owns the quest line while it is being played (empty until it starts after the intro).
            //    Its steps count from 1000 so each new objective reads as progress; when the chapter ends the
            //    free-play steps below (0..6) take over without a tick.
            // The boss fight outranks everything while it's on.
            if (MaestroBoss.FightActive) { text = "Silence the Maestro"; return 2000; }
            var choirQ = UnderwaterZone.Instance;
            if (choirQ != null && UnderwaterZone.DiverActive && !choirQ.RewardTaken)
            {
                int rung = DrownedBell.RungCount, totalBells = Mathf.Max(1, DrownedBell.All.Count);
                text = choirQ.SanctumOpen ? "Claim the treasure in the sanctum" : $"Ring the drowned bells ({rung}/{totalBells})";
                return choirQ.SanctumOpen ? -90 : -100 + rung;
            }
            if (ChapterOne.InProgress)
            {
                text = ChapterOne.Objective;
                return 1000 + ChapterOne.ObjectiveIndex;
            }
            // After Chapter One the Tidecallers send Asa to the Hush Fortress, where Pip's song is kept.
            if (ChapterOne.Instance != null && FortressStage.Instance != null && !FortressStage.IsCompleted)
            {
                var pcq = PlayerController.Instance;
                text = FortressStage.Active && pcq != null && !pcq.IsOnBoat
                    ? "Sneak to the top of the Hush Fortress"
                    : "Sail north-west to the Hush Fortress";
                return 1500;
            }
            // Pip's song is back: the storm on the far horizon is where the Maestro waits.
            if (ChapterOne.Instance != null && FortressStage.IsCompleted && MaestroBoss.Instance != null && !MaestroBoss.Instance.Defeated)
            {
                var organQ = SilentOrgan.Instance;
                text = organQ != null && organQ.HasBeenApproached ? "Silence the Maestro in the Silent Organ" : "Sail east-south-east, into the storm";
                return 1600;
            }

            // 1. The Singing Stone
            var stones = FindObjectsByType<SongStone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var st in stones)
                if (!st.Restored) { text = "Answer the Singing Stone"; return 0; }

            // 2. The Song Plant
            var plants = FindObjectsByType<SongPlant>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var pl in plants)
                if (!pl.Grown) { text = "Grow the Song Plant"; return 1; }

            // 3. Husks
            // (The guardians of the wilderness ruins, under the "Wilds" root, are an optional side area, not this quest.)
            var husks = FindObjectsByType<SilentHusk>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int hf = 0, ht = 0;
            foreach (var h in husks)
            {
                if (h.transform.root.name == "Wilds") continue;
                ht++;
                if (h.Current == SilentHusk.State.Freed) hf++;
            }
            if (ht > 0 && hf < ht) { text = $"Free the husks ({hf}/{ht})"; return 2; }

            // 4. Wisps
            var wisps = FindObjectsByType<MuteWisp>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int wf = 0;
            foreach (var w in wisps) if (w.Current == MuteWisp.State.Freed) wf++;
            if (wisps.Length > 0 && wf < wisps.Length) { text = $"Free the wisps ({wf}/{wisps.Length})"; return 3; }

            // 5. The Grey Warden
            var wardens = FindObjectsByType<GreyWarden>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var g in wardens)
                if (g.Current != GreyWarden.State.Freed) { text = "Face the Grey Warden"; return 4; }

            // 6. The far island
            if (!_reachedFar && CheckReachedFar()) { _reachedFar = true; PlayerPrefs.SetInt(ReachedKey, 1); PlayerPrefs.Save(); }
            if (!_reachedFar) { text = "Sail to the far island"; return 5; }
            var organ = SilentOrgan.Instance;
            if (organ != null && !organ.HasBeenApproached) { text = "Sail east-south-east, towards the storm on the horizon"; return 6; }
            var maestro = MaestroBoss.Instance;
            if (maestro != null && !maestro.Defeated) { text = "Silence the Maestro"; return 7; }

            text = "";
            return 8;
        }

        private static bool CheckReachedFar()
        {
            var pc = PlayerController.Instance;
            if (pc == null) return false;
            Vector3 p = pc.transform.position;
            if (MapLandmarks.TryFarBounds(out var b))
            {
                b.Expand(new Vector3(16f, 200f, 16f));
                return b.Contains(p);
            }
            var far = MapLandmarks.FarIsland;
            if (far != null) return (new Vector2(p.x - far.position.x, p.z - far.position.z)).sqrMagnitude < 60f * 60f;
            // No second island in this build: sailing well out to sea counts.
            return new Vector2(p.x, p.z).sqrMagnitude > 280f * 280f; // past the (2.5x) home coast
        }

        private void OnGUI()
        {
            if (TitleScreen.Active || GameOverScreen.Active || HUD.Hidden) return;
            if (string.IsNullOrEmpty(_shownText) && _doneT > 1.6f) return;
            if (_style == null)
            {
                _style = CelticStyle.NewStyle(CelticFont.BodySemi, TextAnchor.MiddleLeft);
                _head = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Overflow }; // built-in font: it has the tick
            }
            float s = Screen.height / 1080f;
            float k = CelticStyle.SoftScale(0.6f);
            _style.fontSize = CelticStyle.FontPx(CelticFont.BodySemi, 23f * s * k, 11);
            _head.fontSize = Mathf.Max(9, Mathf.RoundToInt(15f * s));
            float menuDim = HUD.IsMenuOpen ? 0.35f : 1f;

            bool showDone = _doneT < 1.6f && !string.IsNullOrEmpty(_doneText);
            string text = showDone ? _doneText : _shownText;
            float slide = showDone ? 0f : Mathf.Clamp01(_changeT / 0.35f);
            float ease = 1f - (1f - slide) * (1f - slide);
            float a = (showDone ? Mathf.Clamp01((1.6f - _doneT) * 3f) : ease) * menuDim;
            if (a <= 0.01f) return;

            Vector2 ts = _style.CalcSize(CelticStyle.Temp(text));
            float iconW = 32f * s;
            float h = 44f * s * k;
            float w = ts.x + iconW + 46f * s;
            float x = offset.x * s - (1f - ease) * 30f * s;
            float y = offset.y * s;
            var r = new Rect(x, y, w, h);

            // An enamel plaque with a gold rule.
            CelticStyle.Plate(r, CelticPlate.Normal, s, 0.9f * a);

            // Icon: a slowly turning gold triskele, or a green tick circle when a step was just finished.
            float d = 22f * s;
            var ic = new Rect(r.x + 14f * s, r.center.y - d * 0.5f, d, d);
            if (showDone)
            {
                float pop = 1f + 0.25f * Mathf.Sin(Mathf.Clamp01(_doneT / 0.3f) * Mathf.PI);
                var pr = new Rect(ic.center.x - d * 0.5f * pop, ic.center.y - d * 0.5f * pop, d * pop, d * pop);
                PromptDraw.Round(pr, new Color(0.45f, 0.85f, 0.5f, a), d);
                _head.alignment = TextAnchor.MiddleCenter;
                _head.normal.textColor = new Color(0.05f, 0.2f, 0.08f, a);
                _head.fontStyle = FontStyle.Bold;
                GUI.Label(pr, "✓", _head);
                _head.fontStyle = FontStyle.Normal;
                _head.alignment = TextAnchor.MiddleLeft;
            }
            else
            {
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 3f);
                CelticStyle.Tex(CelticStyle.Expand(ic, d * 0.4f), CelticStyle.GlowTexture, new Color(1f, 0.86f, 0.45f, 0.35f * a * pulse));
                CelticStyle.Triskele(ic, Time.unscaledTime * 25f, new Color(1f, 1f, 1f, a));
            }

            var lr = new Rect(ic.xMax + 12f * s, r.y, ts.x + 8f * s, h);
            Color tc = showDone ? new Color(0.75f, 0.95f, 0.78f, a) : new Color(1f, 0.96f, 0.86f, a);
            _style.normal.textColor = new Color(0f, 0f, 0f, 0.5f * a);
            GUI.Label(new Rect(lr.x + 2f * s, lr.y + 2f * s, lr.width, lr.height), text, _style);
            _style.normal.textColor = tc;
            GUI.Label(lr, text, _style);
            if (showDone)
            {
                // Strike-through as it completes.
                float sw = ts.x * Mathf.Clamp01(_doneT / 0.4f);
                PromptDraw.Round(new Rect(lr.x, lr.center.y - 1.5f * s, sw, 3f * s), new Color(0.75f, 0.95f, 0.78f, a), 1.5f * s);
            }
        }
    }
}
