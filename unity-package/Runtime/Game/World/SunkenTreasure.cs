using System.Collections;
using System.Collections.Generic;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A chest lying on the sea bed, marked on the surface by a ring of gulls circling low, a faint glimmer
    /// and a trickle of bubbles. Stopping the boat over it and pressing Interact (or landing a boat hop on
    /// it, the splash shakes it loose) hauls it up beside the boat in a short, splashy cinematic: bubbles
    /// boil, the chest breaches in a burst of spray, bobs, creaks open in a spill of light and gives its song
    /// shards, then sinks back. Opened state is saved through <see cref="WorldFlags"/>.
    /// </summary>
    [DefaultExecutionOrder(100)] // after BoatController, so its "Sail closer to land" message is replaced
    public sealed class SunkenTreasure : MonoBehaviour, IWorldFlag
    {
        private static readonly List<SunkenTreasure> AllList = new List<SunkenTreasure>();
        public static IReadOnlyList<SunkenTreasure> All => AllList;

        /// <summary>True while any treasure is being hauled up (the boat prompt should step aside).</summary>
        public static bool HaulInProgress { get; private set; }

        [Tooltip("Save id (unique). Empty = the GameObject name.")]
        public string treasureId = "";
        [Min(1)] public int shardCount = 4;
        [Tooltip("First line of the treasure's dialogue box.")]
        [TextArea] public string flavour = "A barnacled sea chest, lost long ago.";
        [Tooltip("The biggest haul: a colour burst and a bigger fanfare.")]
        public bool grand;

        [Header("Hauling")]
        [Tooltip("The boat must be within this many metres (flat) of the spot.")]
        public float haulRadius = 7f;
        [Tooltip("...and going no faster than this (m/s).")]
        public float maxHaulSpeed = 3f;
        [Tooltip("A boat hop that lands within this distance also hauls it up.")]
        public float hopRadius = 10f;
        [Tooltip("A one-time hint when the boat first comes this close.")]
        public float hintRadius = 32f;

        [Header("Parts (assigned by the builder)")]
        [Tooltip("The chest model (hidden until hauled). Forward = latch side.")]
        public Transform chest;
        [Tooltip("Hinge at the back top edge; opens around local X.")]
        public Transform lidPivot;
        public float openAngle = -100f;
        [Tooltip("Glow inside the chest (scaled up as the lid opens).")]
        public Transform chestGlow;
        public Light chestLight;
        [Tooltip("Surface glints: this follows the waves; its children twinkle.")]
        public Transform glimmer;
        [Tooltip("The gulls circling low over the spot.")]
        public AmbientFlock gulls;
        public Color glimmerColour = new Color(1f, 0.9f, 0.6f);
        public Color bubbleColour = new Color(0.82f, 0.95f, 1f);

        public bool Opened { get; private set; }
        public bool Busy { get; private set; }
        public string TreasureId => string.IsNullOrEmpty(treasureId) ? name : treasureId;
        public string FlagId => "sunken:" + TreasureId;
        public bool FlagSet => Opened;

        private Transform[] _glints = new Transform[0];
        private Vector3[] _glintScale = new Vector3[0];
        private float[] _glintPhase = new float[0];
        private Vector3 _glimmerScale = Vector3.one, _chestGlowScale = Vector3.one, _chestScale = Vector3.one;
        private float _nextBubble, _nextBlorp;
        private bool _hinted;
        private Transform _cine;
        private bool _dialogueDone;
        private readonly List<BoatController> _boats = new List<BoatController>();
        private readonly List<System.Action> _splashHandlers = new List<System.Action>();

        // ------------------------------------------------------------ lifecycle

        private void Awake()
        {
            if (chest != null) { _chestScale = chest.localScale; chest.gameObject.SetActive(false); }
            if (chestGlow != null) { _chestGlowScale = chestGlow.localScale; chestGlow.gameObject.SetActive(false); }
            if (chestLight != null) { chestLight.intensity = 0f; chestLight.enabled = false; }
            if (glimmer != null)
            {
                _glimmerScale = glimmer.localScale;
                int n = glimmer.childCount;
                _glints = new Transform[n];
                _glintScale = new Vector3[n];
                _glintPhase = new float[n];
                for (int i = 0; i < n; i++)
                {
                    _glints[i] = glimmer.GetChild(i);
                    _glintScale[i] = _glints[i].localScale;
                    _glintPhase[i] = Random.value * 10f;
                }
            }
            var cineGo = new GameObject("Haul Camera Anchor");
            cineGo.transform.SetParent(transform, false);
            _cine = cineGo.transform;
        }

        private void OnEnable()
        {
            if (!AllList.Contains(this)) AllList.Add(this);
            WorldFlags.Register(this);
        }

        private void OnDisable()
        {
            AllList.Remove(this);
            WorldFlags.Unregister(this);
            if (Busy) { Busy = false; HaulInProgress = false; }
        }

        private void Start()
        {
            // A hop that lands on the spot also hauls it up.
            foreach (var b in FindObjectsByType<BoatController>(FindObjectsSortMode.None))
            {
                if (b == null || b.Model == null) continue;
                var boat = b;
                System.Action h = () => OnBoatSplashed(boat);
                boat.Model.Splashed += h;
                _boats.Add(boat);
                _splashHandlers.Add(h);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _boats.Count; i++)
                if (_boats[i] != null && _boats[i].Model != null) _boats[i].Model.Splashed -= _splashHandlers[i];
            _boats.Clear();
            _splashHandlers.Clear();
        }

        // ------------------------------------------------------------ queries

        /// <summary>
        /// The treasure Asa would haul up by pressing Interact right now (she is sailing, slowly enough,
        /// over a spot), or null. ContextPrompt and BoatController can use it.
        /// </summary>
        public static SunkenTreasure FindHaulable(PlayerController pc)
        {
            if (pc == null || !pc.IsOnBoat || pc.InputLocked || HaulInProgress) return null;
            if (TitleScreen.Active || HUD.IsMenuOpen || DialogueBox.IsOpen) return null;
            var boat = WorldQuery.OccupiedBoat();
            if (boat == null || boat.Model == null || boat.Model.Airborne) return null;
            Vector3 bp = boat.transform.position;
            SunkenTreasure best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < AllList.Count; i++)
            {
                var t = AllList[i];
                if (t == null || t.Opened || t.Busy || !t.isActiveAndEnabled) continue;
                float d = FlatDist(t.transform.position, bp);
                if (d <= t.haulRadius && d < bestD) { best = t; bestD = d; }
            }
            if (best != null && boat.Model.Speed > best.maxHaulSpeed) return null;
            return best;
        }

        /// <summary>An unopened treasure within its haul radius of the boat, whatever the boat's speed (for a "slow down" hint).</summary>
        public static SunkenTreasure OverSpot(BoatController boat)
        {
            if (boat == null) return null;
            Vector3 bp = boat.transform.position;
            for (int i = 0; i < AllList.Count; i++)
            {
                var t = AllList[i];
                if (t != null && !t.Opened && !t.Busy && t.isActiveAndEnabled && FlatDist(t.transform.position, bp) <= t.haulRadius) return t;
            }
            return null;
        }

        private static float FlatDist(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // ------------------------------------------------------------ per frame

        private void Update()
        {
            SeaLoot.Tick();
            if (Opened) return;

            var cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : transform.position;
            float camD = FlatDist(camPos, transform.position);
            var ocean = OceanSystem.Instance;

            // Surface glints, riding the waves.
            if (glimmer != null && glimmer.gameObject.activeSelf && camD < 260f)
            {
                Vector3 g = transform.position;
                g.y = (ocean != null ? ocean.HeightAt(g) : 0f) + 0.08f;
                glimmer.position = g;
                glimmer.rotation = Quaternion.Euler(0f, Time.time * 6f, 0f);
                float t = Time.time;
                for (int i = 0; i < _glints.Length; i++)
                {
                    if (_glints[i] == null) continue;
                    float s = Mathf.Sin(t * (1.7f + i * 0.31f) + _glintPhase[i]);
                    s = Mathf.Max(0f, s);
                    _glints[i].localScale = _glintScale[i] * (0.15f + 0.85f * s * s);
                }
            }

            // Bubbles: a steady trickle, and now and then a bigger blorp.
            if (camD < 140f && !Busy)
            {
                if (Time.time >= _nextBubble)
                {
                    _nextBubble = Time.time + Random.Range(0.18f, 0.4f);
                    Vector2 r = Random.insideUnitCircle * 1.8f;
                    Vector3 b = transform.position + new Vector3(r.x, 0f, r.y);
                    b.y = (ocean != null ? ocean.HeightAt(b) : 0f) + 0.05f;
                    GameFX.Notes(b, bubbleColour, 1);
                }
                if (Time.time >= _nextBlorp)
                {
                    _nextBlorp = Time.time + Random.Range(2.5f, 5.5f);
                    Vector3 b = transform.position;
                    b.y = (ocean != null ? ocean.HeightAt(b) : 0f) + 0.05f;
                    GameFX.Notes(b, bubbleColour, 5);
                    GameFX.Notes(b, glimmerColour, 1);
                }
            }

            var pc = PlayerController.Instance;
            if (pc == null || Busy || HaulInProgress) return;

            // A one-time hint as the boat comes near.
            if (!_hinted && pc.IsOnBoat)
            {
                var boat = WorldQuery.OccupiedBoat();
                if (boat != null && FlatDist(boat.transform.position, transform.position) < hintRadius)
                {
                    _hinted = true;
                    HUD.ShowMessage($"Gulls circling low over a glimmer... Stop the boat over it and press {GameInput.InteractKey}.", 4f);
                }
            }

            if (Time.frameCount == DialogueBox.LastClosedFrame || !GameInput.Current.InteractPressed) return;
            if (FindHaulable(pc) == this) StartCoroutine(HaulRoutine(WorldQuery.OccupiedBoat(), pc, false));
            else if (pc.IsOnBoat && OverSpot(WorldQuery.OccupiedBoat()) == this)
                HUD.ShowMessage("Too fast! Lower the sail and stop over the glimmer to haul it up.", 2.5f);
        }

        private void OnBoatSplashed(BoatController boat)
        {
            if (Opened || Busy || HaulInProgress || boat == null || !boat.Occupied) return;
            var pc = PlayerController.Instance;
            if (pc == null || !pc.IsOnBoat || DialogueBox.IsOpen || HUD.IsMenuOpen) return;
            if (FlatDist(boat.transform.position, transform.position) > hopRadius) return;
            StartCoroutine(HaulRoutine(boat, pc, true));
        }

        // ------------------------------------------------------------ the haul

        /// <summary>Where the chest comes up: just off the boat's starboard side, on the water.</summary>
        private Vector3 BesideBoat(BoatController boat, out Vector3 outward)
        {
            Vector3 right = boat.transform.right; right.y = 0f;
            right = right.sqrMagnitude > 1e-4f ? right.normalized : Vector3.right;
            outward = right;
            Vector3 p = boat.transform.position + right * 2.4f;
            var ocean = OceanSystem.Instance;
            p.y = ocean != null ? ocean.HeightAt(p) : 0f;
            return p;
        }

        private IEnumerator HaulRoutine(BoatController boat, PlayerController pc, bool fromHop)
        {
            if (boat == null || chest == null) yield break;
            Busy = true;
            HaulInProgress = true;
            bool lockedHere = !pc.InputLocked;
            pc.InputLocked = true;
            boat.Model.LowerSail();
            HUD.ShowMessage(fromHop ? "The splash shakes something loose below!" : "Hauling it up...", 2.2f);

            Vector3 surf = BesideBoat(boat, out Vector3 outward);
            _cine.SetPositionAndRotation(surf, Quaternion.LookRotation(outward));
            // Camera out past the chest, looking back at it with the boat behind.
            ThirdPersonCamera.Instance?.PlayCinematic(_cine, new Vector3(3.2f, 2.8f, 6.2f), new Vector3(1.8f, 1.7f, 4.4f), 0.9f, 6.2f);

            // 1) The water boils.
            GameAudio.Play(GameAudio.Sfx.Splash, surf, 0.7f, 0.6f);
            for (float t = 0f; t < 1.1f; t += Time.deltaTime)
            {
                surf = BesideBoat(boat, out outward);
                _cine.SetPositionAndRotation(surf, Quaternion.LookRotation(outward));
                Vector2 r = Random.insideUnitCircle * 1.1f;
                GameFX.Notes(surf + new Vector3(r.x, 0.05f, r.y), bubbleColour, 2);
                ThirdPersonCamera.Instance?.Shake(0.02f);
                yield return null;
            }

            // 2) The chest rises and breaches in a burst of spray.
            chest.gameObject.SetActive(true);
            chest.localScale = _chestScale;
            SetLid(0f);
            bool breached = false;
            const float riseTime = 1.5f;
            for (float t = 0f; t < riseTime; t += Time.deltaTime)
            {
                surf = BesideBoat(boat, out outward);
                _cine.SetPositionAndRotation(surf, Quaternion.LookRotation(outward));
                float u = t / riseTime;
                float e = 1f - (1f - u) * (1f - u) * (1f - u);
                float y = Mathf.Lerp(-4.5f, 1.1f, e);
                PoseChest(surf, outward, y, Mathf.Sin(t * 9f) * 10f * (1f - u));
                if (!breached && y > -0.25f)
                {
                    breached = true;
                    Splash(surf, 1f);
                }
                else if (!breached) GameFX.Notes(surf + Random.insideUnitSphere * 0.5f, bubbleColour, 1);
                yield return null;
            }

            // 3) It settles, bobbing and dripping.
            for (float t = 0f; t < 0.7f; t += Time.deltaTime)
            {
                surf = BesideBoat(boat, out outward);
                _cine.SetPositionAndRotation(surf, Quaternion.LookRotation(outward));
                float y = Mathf.Lerp(1.1f, 0.75f, Mathf.SmoothStep(0f, 1f, t / 0.7f)) + Mathf.Sin(Time.time * 2.6f) * 0.06f;
                PoseChest(surf, outward, y, Mathf.Sin(Time.time * 2.1f) * 4f);
                if (Random.value < 0.35f) GameFX.Sparks(chest.position + Vector3.up * 0.2f, chest.position + Vector3.up, bubbleColour, 2, 1.2f);
                yield return null;
            }

            // 4) The lid creaks open; light spills out.
            GameAudio.Play(GameAudio.Sfx.Bonk, chest.position, 0.5f, 1.4f);
            if (chestGlow != null) { chestGlow.gameObject.SetActive(true); chestGlow.localScale = Vector3.zero; }
            if (chestLight != null) { chestLight.enabled = true; chestLight.intensity = 0f; }
            float nextCreak = 0f;
            bool burst = false;
            const float lidTime = 1.1f;
            for (float t = 0f; t < lidTime; t += Time.deltaTime)
            {
                surf = BesideBoat(boat, out outward);
                _cine.SetPositionAndRotation(surf, Quaternion.LookRotation(outward));
                PoseChest(surf, outward, 0.75f + Mathf.Sin(Time.time * 2.6f) * 0.06f, Mathf.Sin(Time.time * 2.1f) * 4f);
                float u = t / lidTime;
                float e = u < 0.3f ? Mathf.SmoothStep(0f, 0.15f, u / 0.3f) : Mathf.Lerp(0.15f, 1f, Mathf.SmoothStep(0f, 1f, (u - 0.3f) / 0.7f));
                SetLid(openAngle * e);
                if (t >= nextCreak && u < 0.7f)
                {
                    GameAudio.Play(GameAudio.Sfx.FootstepWood, chest.position, 0.7f, Random.Range(0.42f, 0.55f));
                    nextCreak = t + 0.26f;
                }
                float l = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.2f) / 0.6f));
                if (chestGlow != null) chestGlow.localScale = _chestGlowScale * l;
                if (chestLight != null) chestLight.intensity = 2.5f * l;
                if (!burst && u > 0.45f)
                {
                    burst = true;
                    Vector3 top = chest.position + Vector3.up * 0.55f;
                    GameFX.Sparks(top, top - Vector3.up, glimmerColour, 24, 4.5f);
                    GameFX.Notes(top, glimmerColour, 10);
                }
                yield return null;
            }

            // 5) Fanfare, and the shards.
            Vector3 at = chest.position + Vector3.up * 0.9f;
            GameAudio.Play(GameAudio.Sfx.SongLearned, Vector3.zero);
            GameFX.Ring(new Vector3(surf.x, surf.y, surf.z), new Color(1f, 0.88f, 0.5f), 5f, 56, 0.25f);
            var palette = GameFX.HelixPalette();
            for (int i = 0; i < palette.Length; i++)
            {
                float a = i / (float)palette.Length * Mathf.PI * 2f;
                GameFX.Notes(at + new Vector3(Mathf.Cos(a) * 0.5f, -0.2f, Mathf.Sin(a) * 0.5f), palette[i], 8);
            }
            if (grand) GameFX.ColourBurst(at, palette, 40);
            ThirdPersonCamera.Instance?.Shake(0.05f);

            Pickup.SetShards(Pickup.Shards + shardCount);
            Opened = true; // saved from here on

            _dialogueDone = false;
            var lines = new[]
            {
                flavour,
                grand
                    ? $"Inside, a whole hoard: {shardCount} song shards! (Shards: {Pickup.Shards})"
                    : $"Inside: {shardCount} song shards, still humming. (Shards: {Pickup.Shards})",
            };
            bool opened = DialogueBox.Open("Sunken Treasure", lines, new Color(0.6f, 0.9f, 1f), this, 1.6f, () => _dialogueDone = true);
            float wait = 0f;
            while (opened ? !_dialogueDone : wait < 2.5f)
            {
                wait += Time.deltaTime;
                surf = BesideBoat(boat, out outward);
                _cine.SetPositionAndRotation(surf, Quaternion.LookRotation(outward));
                PoseChest(surf, outward, 0.75f + Mathf.Sin(Time.time * 2.6f) * 0.06f, Mathf.Sin(Time.time * 2.1f) * 4f);
                if (Random.value < 0.25f) GameFX.Notes(chest.position + Vector3.up * 0.6f, glimmerColour, 1);
                yield return null;
            }
            if (!opened) HUD.ShowMessage(lines[1], 3f);

            // Sparkles fly from the chest to Asa.
            GameFX.Notes(pc.transform.position + Vector3.up * 0.9f, new Color(0.55f, 0.9f, 1f), 14);
            GameAudio.PlayNote(Base.C, 0.6f);

            // 6) The lid shuts and the chest sinks back with a last gulp of bubbles.
            for (float t = 0f; t < 0.4f; t += Time.deltaTime)
            {
                float u = t / 0.4f;
                SetLid(openAngle * (1f - u));
                if (chestGlow != null) chestGlow.localScale = _chestGlowScale * (1f - u);
                if (chestLight != null) chestLight.intensity = 2.5f * (1f - u);
                yield return null;
            }
            SetLid(0f);
            if (chestGlow != null) chestGlow.gameObject.SetActive(false);
            if (chestLight != null) { chestLight.intensity = 0f; chestLight.enabled = false; }
            GameAudio.Play(GameAudio.Sfx.Splash, chest.position, 0.6f, 0.8f);
            Vector3 sinkFrom = chest.position;
            for (float t = 0f; t < 1.4f; t += Time.deltaTime)
            {
                float u = t / 1.4f;
                chest.position = sinkFrom + Vector3.down * (u * u * 4f);
                chest.rotation = chest.rotation * Quaternion.Euler(0f, 0f, 20f * Time.deltaTime);
                if (Random.value < 0.6f) GameFX.Notes(new Vector3(sinkFrom.x, surf.y + 0.05f, sinkFrom.z) + Random.insideUnitSphere * 0.4f, bubbleColour, 1);
                yield return null;
            }
            chest.gameObject.SetActive(false);

            if (pc != null && lockedHere && !DialogueBox.IsOpen) pc.InputLocked = false;
            Busy = false;
            HaulInProgress = false;

            // The marks fade: the glints go out and the gulls wheel up and away.
            StartCoroutine(FadeMarks());
        }

        private void PoseChest(Vector3 surf, Vector3 outward, float height, float rollDeg)
        {
            chest.position = surf + Vector3.up * height;
            chest.rotation = Quaternion.LookRotation(outward) * Quaternion.Euler(rollDeg * 0.4f, 0f, rollDeg);
        }

        private void Splash(Vector3 at, float size)
        {
            var foam = new Color(0.85f, 0.95f, 1f);
            GameAudio.Play(GameAudio.Sfx.Splash, at, 1f, 1.1f);
            GameFX.Ring(at, foam, 4f * size, 40, 0.35f);
            GameFX.Sparks(at + Vector3.up * 0.3f, at - Vector3.up * 2f, foam, Mathf.RoundToInt(30 * size), 7f);
            GameFX.Notes(at, foam, Mathf.RoundToInt(14 * size));
            ThirdPersonCamera.Instance?.Shake(0.12f * size);
        }

        private void SetLid(float angle)
        {
            if (lidPivot != null) lidPivot.localRotation = Quaternion.Euler(angle, 0f, 0f);
        }

        private IEnumerator FadeMarks()
        {
            Vector3 from = gulls != null ? gulls.center : Vector3.zero;
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                float u = t / 6f;
                if (glimmer != null) glimmer.localScale = _glimmerScale * Mathf.Clamp01(1f - u * 2f);
                if (gulls != null) gulls.center = from + Vector3.up * (u * u * 60f);
                yield return null;
            }
            HideMarks();
        }

        private void HideMarks()
        {
            if (glimmer != null) glimmer.gameObject.SetActive(false);
            if (gulls != null) gulls.gameObject.SetActive(false);
            if (chest != null) chest.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------ save

        public void RestoreFlag()
        {
            if (Opened) return;
            Opened = true;
            HideMarks();
        }
    }
}
