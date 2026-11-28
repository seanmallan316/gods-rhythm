using System;
using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Story handle on a <see cref="Villager"/> (same GameObject), driven by <see cref="ChapterOne"/> through the
    /// villager's public API: swaps what they say as the story moves on, reports when Asa finishes talking to
    /// them, holds them still at story spots, walks them somewhere (ground-following), opens scripted lines
    /// with their own mouth and voice, and floats a "!" over their head while they have something new to say.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StoryNpc : MonoBehaviour
    {
        /// <summary>Every enabled story NPC.</summary>
        public static readonly List<StoryNpc> All = new List<StoryNpc>();

        [Tooltip("Id the story uses to find this character (marigold, teodor, pip, captain, tamsin, wick, oyo).")]
        public string storyId = "";
        [Tooltip("Name and colour used if there is no Villager on this object.")]
        public string fallbackName = "";
        public Color fallbackColor = new Color(1f, 0.8f, 0.5f);
        [Tooltip("Height of the head above the root, for the '!' marker.")]
        public float markerHeight = 0f;

        /// <summary>Asa finished a conversation she started with this character (not a scripted one).</summary>
        public event Action<StoryNpc> Talked;

        /// <summary>Show the "!" marker (something new to say).</summary>
        public bool HasNews { get; set; }
        public Villager Villager { get; private set; }
        public bool IsWalking => _walking;
        public Vector3 HomePosition { get; private set; }
        public Quaternion HomeRotation { get; private set; }

        public string DisplayName => Villager != null ? Villager.displayName : (string.IsNullOrEmpty(fallbackName) ? name : fallbackName);
        public Color NameColor => Villager != null ? Villager.nameColor : fallbackColor;

        private string[] _lines0, _lines1, _lines2;
        private float _wander0 = -1f;
        private bool _captured;
        private bool _wasTalking, _scripted;
        private bool _walking;
        private Vector3 _walkTarget;
        private float _walkSpeed;
        private Action _onArrive;
        private float _walkPhase;
        private readonly RaycastHit[] _hits = new RaycastHit[12];
        private GUIStyle _markStyle;

        private void Awake() => Capture();

        private void Capture()
        {
            // May run before Awake (an inactive crew member driven by the story), so fetch the Villager here too.
            if (Villager == null) Villager = GetComponent<Villager>();
            if (_captured) return;
            _captured = true;
            HomePosition = transform.position;
            HomeRotation = transform.rotation;
            if (Villager != null)
            {
                _lines0 = Villager.lines;
                _lines1 = Villager.linesAfterStone;
                _lines2 = Villager.linesAfterWarden;
                _wander0 = Villager.wanderRadius;
            }
            if (markerHeight <= 0f)
            {
                var cap = GetComponent<CapsuleCollider>();
                markerHeight = cap != null ? cap.height + 0.35f : 1.9f;
            }
        }

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); _walking = false; }

        /// <summary>Finds a story NPC by id (including inactive ones).</summary>
        public static StoryNpc Find(string id)
        {
            foreach (var n in All) if (n != null && n.storyId == id) return n;
            foreach (var n in FindObjectsByType<StoryNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (n.storyId == id) return n;
            return null;
        }

        // ------------------------------------------------------------------ lines

        /// <summary>What they say when Asa talks to them (null = their own lines from the builder).</summary>
        public void SetLines(string[] lines)
        {
            Capture();
            if (Villager == null) return;
            if (lines == null) { RestoreLines(); return; }
            Villager.lines = lines;
            Villager.linesAfterStone = lines;
            Villager.linesAfterWarden = lines;
        }

        public void RestoreLines()
        {
            Capture();
            if (Villager == null) return;
            Villager.lines = _lines0;
            Villager.linesAfterStone = _lines1;
            Villager.linesAfterWarden = _lines2;
        }

        /// <summary>Opens scripted lines in this character's voice (their mouth moves). False if a box is already open.</summary>
        public bool Say(IList<string> lines, Action onClosed = null)
        {
            bool ok = DialogueBox.Open(DisplayName, lines, NameColor, (object)Villager ?? this,
                Villager != null ? Villager.voicePitch : 1.8f, onClosed);
            if (ok) { _scripted = true; _wasTalking = true; }
            return ok;
        }

        /// <summary>Timed (narration-style) lines in this character's voice; presses don't advance them.</summary>
        public bool SayTimed(IList<string> lines, float secondsPerLine, Action onClosed = null)
        {
            bool ok = DialogueBox.OpenTimed(DisplayName, lines, NameColor, secondsPerLine, (object)Villager ?? this,
                Villager != null ? Villager.voicePitch : 1.8f, onClosed);
            if (ok) { _scripted = true; _wasTalking = true; }
            return ok;
        }

        // ------------------------------------------------------------------ placement

        /// <summary>Stops (or lets them resume) ambling around.</summary>
        public void HoldStill(bool hold)
        {
            Capture();
            if (Villager == null) return;
            Villager.wanderRadius = hold ? 0f : Mathf.Max(0f, _wander0);
        }

        /// <summary>Teleports them (keeps them still there).</summary>
        public void PlaceAt(Vector3 position, float yawDegrees)
        {
            _walking = false;
            HoldStill(true);
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
        }

        /// <summary>Back to where the builder put them, ambling as before.</summary>
        public void GoHome()
        {
            Capture();
            _walking = false;
            transform.SetPositionAndRotation(HomePosition, HomeRotation);
            HoldStill(false);
        }

        /// <summary>Walks (or runs) to a point over the ground, then calls back.</summary>
        public void WalkTo(Vector3 target, float speed, Action onArrive = null)
        {
            HoldStill(true);
            _walkTarget = target;
            _walkSpeed = Mathf.Max(0.2f, speed);
            _onArrive = onArrive;
            _walking = true;
        }

        public void StopWalking() { _walking = false; _onArrive = null; }

        /// <summary>Freezes them completely (no talking, blinking or turning), e.g. while held by the silence.</summary>
        public void Freeze(bool frozen)
        {
            if (Villager != null) Villager.enabled = !frozen;
            if (frozen) _walking = false;
        }

        // ------------------------------------------------------------------ update

        private void Update()
        {
            bool talking = Villager != null ? Villager.IsTalking : DialogueBox.IsOpen && ReferenceEquals(DialogueBox.Owner, this);
            if (_wasTalking && !talking)
            {
                bool scripted = _scripted;
                _scripted = false;
                if (!scripted) Talked?.Invoke(this);
            }
            _wasTalking = talking;
        }

        private void LateUpdate()
        {
            if (!_walking) return;
            float dt = Time.deltaTime;
            Vector3 to = _walkTarget - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.15f)
            {
                _walking = false;
                var cb = _onArrive;
                _onArrive = null;
                cb?.Invoke();
                return;
            }
            Vector3 dir = to / dist;
            float step = Mathf.Min(dist, _walkSpeed * dt);
            Vector3 p = transform.position + dir * step;
            if (GroundAt(p, out float gy)) p.y = Mathf.Lerp(transform.position.y, gy, 1f - Mathf.Exp(-18f * dt));
            _walkPhase += step * 6f;
            transform.position = p;
            // Face the way they run (after the Villager has turned them this frame).
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, Mathf.Sin(_walkPhase) * 4f);
        }

        private bool GroundAt(Vector3 p, out float y)
        {
            y = p.y;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 2.5f, Vector3.down, _hits, 6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if (c == null || c.transform.IsChildOf(transform)) continue;
                if (c.GetComponentInParent<PlayerController>() != null || c.GetComponentInParent<Villager>() != null) continue;
                if (_hits[i].distance < best) { best = _hits[i].distance; y = _hits[i].point.y; found = true; }
            }
            return found;
        }

        // ------------------------------------------------------------------ "!" marker

        private void OnGUI()
        {
            if (!HasNews || TitleScreen.Active || HUD.Hidden || HUD.IsMenuOpen || DialogueBox.IsOpen) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 world = transform.position + Vector3.up * markerHeight;
            float dist = Vector3.Distance(cam.transform.position, world);
            if (dist > 45f) return;
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0.1f) return;
            float s = Screen.height / 1080f;
            float bob = Mathf.Sin(Time.unscaledTime * 4f) * 5f * s;
            float size = Mathf.Lerp(46f, 26f, Mathf.InverseLerp(4f, 40f, dist)) * s;
            var r = new Rect(sp.x - size * 0.5f, Screen.height - sp.y - size + bob, size, size);
            if (_markStyle == null)
                _markStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow };
            _markStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(size * 0.7f));
            PromptDraw.Round(new Rect(r.x - 2f * s, r.y - 2f * s, r.width + 4f * s, r.height + 4f * s), new Color(0.05f, 0.04f, 0.1f, 0.6f), size * 0.5f);
            PromptDraw.Round(r, new Color(1f, 0.82f, 0.36f, 0.95f), size * 0.5f);
            _markStyle.normal.textColor = new Color(0.25f, 0.12f, 0.05f);
            GUI.Label(r, "!", _markStyle);
        }
    }
}
