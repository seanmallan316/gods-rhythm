using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Runs the village house doors and interiors: the "Enter" / "Leave" prompts and their fade-through
    /// teleports, the indoor camera framing, the room light, hiding the rain and wind ribbons while under a
    /// roof, and the "Search" prompt of <see cref="InteriorLoot"/> drawers and beds.
    /// Added to the systems object by the scene builder.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class InteriorDirector : MonoBehaviour
    {
        public static InteriorDirector Instance { get; private set; }
        /// <summary>The house Asa is inside, or null.</summary>
        public static HouseInterior Current { get; private set; }
        public static bool IsIndoors => Current != null;
        /// <summary>A door transition is playing.</summary>
        public static bool Busy => Instance != null && Instance._busy;

        public float fadeSeconds = 0.32f;

        private bool _busy;
        private float _fade;
        private HouseInterior _promptHouse;
        private bool _promptEnter;
        private InteriorLoot _promptLoot;
        private HouseInterior _hintedNear;
        private readonly HashSet<HouseInterior> _hintedDoors = new HashSet<HouseInterior>();
        private readonly List<Renderer> _hiddenWeather = new List<Renderer>();
        private readonly List<Behaviour> _pausedFx = new List<Behaviour>();
        private GUIStyle _keyStyle, _labelStyle;
        private float _promptAlpha;
        private string _promptText = "";

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            RestoreWeather();
            Current = null;
            Instance = null;
        }

        // ------------------------------------------------------------ per frame

        private void Update()
        {
            var pc = PlayerController.Instance;
            if (!_busy) UpdateCurrent(pc);
            if (Current != null) Current.Animate();

            _promptHouse = null;
            _promptLoot = null;
            _promptText = "";
            if (!_busy && pc != null && CanAct(pc))
            {
                // Searchable furniture first (only ever indoors), then the doors.
                var loot = InteriorLoot.FindUsable(pc);
                if (loot != null)
                {
                    _promptLoot = loot;
                    _promptText = loot.searchLabel;
                }
                else
                {
                    _promptHouse = FindDoor(pc, out _promptEnter);
                    if (_promptHouse != null) _promptText = _promptEnter ? "Go in" : "Go outside";
                }
            }

            // A one-time hint the first time Asa walks up to each front door.
            if (_promptHouse != null && _promptEnter && _hintedNear != _promptHouse)
            {
                _hintedNear = _promptHouse;
                if (_hintedDoors.Add(_promptHouse))
                    HUD.ShowMessage($"{_promptHouse.houseName}. Press {GameInput.InteractKey} to go inside.", 2.5f);
            }
            else if (_promptHouse == null) _hintedNear = null;

            float dt = Time.unscaledDeltaTime;
            bool any = _promptText.Length > 0;
            _promptAlpha = Mathf.MoveTowards(_promptAlpha, any ? 1f : 0f, dt * (any ? 8f : 5f));

            if (!any || pc == null || Time.frameCount == DialogueBox.LastClosedFrame || !GameInput.Current.InteractPressed) return;
            if (_promptLoot != null) _promptLoot.Use(pc);
            else if (_promptHouse != null) StartCoroutine(DoorRoutine(pc, _promptHouse, _promptEnter));
        }

        /// <summary>Same gate as the other Interact actions (chests, jars): standing, free, nothing else to do.</summary>
        private static bool CanAct(PlayerController pc)
        {
            if (pc.IsOnBoat || pc.IsClimbing || pc.InputLocked || !pc.IsOnGround) return false;
            if (pc.Health != null && pc.Health.IsDead) return false;
            if (TitleScreen.Active || HUD.IsMenuOpen || DialogueBox.IsOpen || GameOverScreen.Active) return false;
            if (HelixController.Instance != null && HelixController.Instance.IsOut) return false;
            if (HidingSpot.Occupied != null) return false;
            // Anything else that owns the Interact button right here wins (as in ContextPrompt).
            if (WorldQuery.FreeBoatInReach(pc.transform.position) != null) return false;
            if (Villager.FindTalkable(pc) != null || CastPresence.FindTalkable(pc) != null) return false;
            if (TreasureChest.FindOpenable(pc) != null || pc.LadderInReach != null) return false;
            return true;
        }

        private static HouseInterior FindDoor(PlayerController pc, out bool enter)
        {
            enter = false;
            Vector3 p = pc.transform.position;
            // Asa has to be facing the door (so the prompt doesn't pop up the moment she steps through it).
            Vector3 fwd = pc.visual != null ? pc.visual.forward : pc.transform.forward;
            fwd.y = 0f;
            HouseInterior best = null;
            float bestD = float.MaxValue;
            var all = HouseInterior.All;
            for (int i = 0; i < all.Count; i++)
            {
                var h = all[i];
                if (h == null || !h.isActiveAndEnabled) continue;
                for (int side = 0; side < 2; side++)
                {
                    Transform door = side == 0 ? h.outsideDoor : h.insideDoor;
                    if (door == null) continue;
                    Vector3 d = door.position - p;
                    if (d.y > 1.2f || d.y < -1.2f) continue;
                    d.y = 0f;
                    float dist = d.magnitude;
                    if (dist > h.doorRadius || dist >= bestD) continue;
                    if (dist > 0.3f && fwd.sqrMagnitude > 0.01f && Vector3.Dot(fwd.normalized, d / dist) < 0.15f) continue;
                    best = h;
                    bestD = dist;
                    enter = side == 0;
                }
            }
            return best;
        }

        // ------------------------------------------------------------ indoors / outdoors

        private void UpdateCurrent(PlayerController pc)
        {
            var now = pc != null && !pc.IsOnBoat ? HouseInterior.Containing(pc.transform.position) : null;
            if (now == Current) return;
            if (Current != null) Current.SetLit(false);
            Current = now;
            if (Current != null) Current.SetLit(true);
            var cam = ThirdPersonCamera.Instance;
            if (cam != null) cam.SetIndoors(Current != null);
            if (Current != null) HideWeather(); else RestoreWeather();
        }

        // Rain falls from an emitter above the camera and wind ribbons drift around it: neither belongs indoors.
        private void HideWeather()
        {
            var w = Weather.Instance;
            if (w != null)
                foreach (var r in w.GetComponentsInChildren<ParticleSystemRenderer>(true))
                    if (r != null && r.enabled) { r.enabled = false; _hiddenWeather.Add(r); }
            foreach (var s in FindObjectsByType<WindStreaks>(FindObjectsSortMode.None))
                if (s != null && s.enabled)
                {
                    s.enabled = false;
                    _pausedFx.Add(s);
                    foreach (var lr in s.GetComponentsInChildren<LineRenderer>(true))
                        if (lr != null && lr.enabled) { lr.enabled = false; _hiddenWeather.Add(lr); }
                }
        }

        private void RestoreWeather()
        {
            for (int i = 0; i < _hiddenWeather.Count; i++) if (_hiddenWeather[i] != null) _hiddenWeather[i].enabled = true;
            _hiddenWeather.Clear();
            for (int i = 0; i < _pausedFx.Count; i++) if (_pausedFx[i] != null) _pausedFx[i].enabled = true;
            _pausedFx.Clear();
        }

        // ------------------------------------------------------------ doors

        private IEnumerator DoorRoutine(PlayerController pc, HouseInterior house, bool enter)
        {
            Transform to = enter ? house.insideSpawn : house.outsideSpawn;
            Transform from = enter ? house.outsideDoor : house.insideDoor;
            if (to == null) yield break;
            _busy = true;
            bool lockedHere = !pc.InputLocked;
            pc.InputLocked = true;

            Vector3 at = from != null ? from.position : pc.transform.position;
            GameAudio.Play(GameAudio.Sfx.ChestOpen, at, 0.45f, 1.45f); // the latch and a creak
            GameAudio.Play(GameAudio.Sfx.FootstepWood, at, 0.7f, 1f);

            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                _fade = Mathf.SmoothStep(0f, 1f, t / fadeSeconds);
                yield return null;
            }
            _fade = 1f;

            // Teleport through the public boat-exit path (re-enables the controller and resets the motor), as
            // the save system and the fortress checkpoints do.
            float yaw = to.eulerAngles.y;
            if (pc.Controller != null) pc.Controller.enabled = false;
            pc.ExitBoat(to.position + Vector3.up * 0.05f, yaw);
            if (pc.visual != null) pc.visual.rotation = Quaternion.Euler(0f, yaw, 0f);
            UpdateCurrent(pc);
            var cam = ThirdPersonCamera.Instance;
            if (cam != null) cam.SnapBehind(yaw);

            yield return null;
            yield return null;
            GameAudio.Play(GameAudio.Sfx.FootstepWood, to.position, 0.6f, 0.95f);

            for (float t = 0f; t < fadeSeconds * 1.2f; t += Time.unscaledDeltaTime)
            {
                _fade = 1f - Mathf.SmoothStep(0f, 1f, t / (fadeSeconds * 1.2f));
                yield return null;
            }
            _fade = 0f;

            if (enter) HUD.ShowMessage(house.houseName, 1.8f);
            if (pc != null && lockedHere && !DialogueBox.IsOpen) pc.InputLocked = false;
            _busy = false;
        }

        // ------------------------------------------------------------ drawing

        private void OnGUI()
        {
            if (_fade > 0.001f)
            {
                GUI.depth = -1500;
                var c = GUI.color;
                GUI.color = new Color(0.03f, 0.02f, 0.02f, _fade);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = c;
            }
            if (_promptAlpha <= 0.001f || string.IsNullOrEmpty(_promptText) || _busy) return;
            if (TitleScreen.Active || DialogueBox.IsOpen || HUD.Hidden || HUD.IsMenuOpen) return;
            DrawPrompt(GameInput.InteractKey, _promptText, _promptAlpha);
        }

        // Same badge as ContextPrompt, one row above its stack so the two never overlap.
        private void DrawPrompt(string keyText, string label, float a)
        {
            if (_keyStyle == null)
            {
                _keyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
                _labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            }
            float s = Screen.height / 1080f;
            _keyStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(21f * s));
            _labelStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(25f * s));
            float h = 50f * s, gap = 12f * s, pad = 9f * s;
            float right = Screen.width - 30f * s;
            float y = Screen.height - 74f * s - h - (h + gap);
            float slide = (1f - a) * 40f * s;

            Vector2 ks = _keyStyle.CalcSize(new GUIContent(keyText));
            Vector2 ls = _labelStyle.CalcSize(new GUIContent(label));
            float keyW = Mathf.Max(h - 2f * pad, ks.x + 18f * s);
            float w = pad + keyW + 14f * s + ls.x + 20f * s;
            var r = new Rect(right - w + slide, y, w, h);
            float rad = h * 0.5f;
            PromptDraw.Round(new Rect(r.x - 2.5f * s, r.y - 2.5f * s, r.width + 5f * s, r.height + 5f * s), new Color(0.02f, 0.03f, 0.07f, 0.45f * a), rad + 2.5f * s);
            PromptDraw.Round(r, new Color(0.08f, 0.10f, 0.20f, 0.80f * a), rad);
            PromptDraw.Round(new Rect(r.x + 5f * s, r.y + 3f * s, r.width - 10f * s, r.height * 0.4f), new Color(1f, 1f, 1f, 0.07f * a), rad * 0.7f);
            float kh = h - 2f * pad;
            var key = new Rect(r.x + pad, r.y + pad, keyW, kh);
            PromptDraw.Round(new Rect(key.x, key.y + 3f * s, key.width, key.height), new Color(0.55f, 0.47f, 0.33f, a), kh * 0.32f);
            PromptDraw.Round(key, new Color(1f, 0.95f, 0.82f, a), kh * 0.32f);
            _keyStyle.normal.textColor = new Color(0.16f, 0.12f, 0.12f, a);
            GUI.Label(key, keyText, _keyStyle);
            var lr = new Rect(key.xMax + 14f * s, r.y, ls.x + 10f * s, r.height);
            _labelStyle.normal.textColor = new Color(0f, 0f, 0f, 0.5f * a);
            GUI.Label(new Rect(lr.x + 2f * s, lr.y + 2f * s, lr.width, lr.height), label, _labelStyle);
            _labelStyle.normal.textColor = new Color(1f, 0.98f, 0.92f, a);
            GUI.Label(lr, label, _labelStyle);
        }
    }
}
