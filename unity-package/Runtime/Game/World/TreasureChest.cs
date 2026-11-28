using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>A one-way world state worth saving (a chest opened, a puzzle solved).</summary>
    public interface IWorldFlag
    {
        /// <summary>Unique, stable id ("chest:ledge-top").</summary>
        string FlagId { get; }
        bool FlagSet { get; }
        /// <summary>Sets the flag from a save: no effects, cutscenes or messages.</summary>
        void RestoreFlag();
    }

    /// <summary>
    /// Registry of <see cref="IWorldFlag"/>s in the scene, so <see cref="SaveSystem"/> can save and
    /// restore them with one list of ids.
    /// </summary>
    public static class WorldFlags
    {
        private static readonly List<IWorldFlag> Registered = new List<IWorldFlag>();

        public static IReadOnlyList<IWorldFlag> All => Registered;

        public static void Register(IWorldFlag f) { if (f != null && !Registered.Contains(f)) Registered.Add(f); }
        public static void Unregister(IWorldFlag f) { Registered.Remove(f); }

        /// <summary>Adds the id of every set flag to the list.</summary>
        public static void Capture(List<string> into)
        {
            if (into == null) return;
            for (int i = 0; i < Registered.Count; i++)
            {
                var f = Registered[i];
                if (f != null && f.FlagSet && !into.Contains(f.FlagId)) into.Add(f.FlagId);
            }
        }

        /// <summary>Silently sets every registered flag whose id is in the list.</summary>
        public static void Restore(IList<string> ids)
        {
            if (ids == null || ids.Count == 0) return;
            // Copy: restoring may register or unregister things.
            var all = new List<IWorldFlag>(Registered);
            foreach (var f in all)
                if (f != null && !f.FlagSet && ids.Contains(f.FlagId)) f.RestoreFlag();
        }
    }

    public enum ChestContents { SongShards, HeartContainer }

    /// <summary>
    /// A treasure chest. Asa presses Interact in front of it: the camera frames the chest, the lid
    /// creaks open, warm light spills out, and the treasure rises in a ring of light and notes with a
    /// fanfare, then a dialogue box names it. Holds song shards or a Heart Container (+1 max heart).
    /// A chest can be sealed (locked) until something (a shrine puzzle) calls <see cref="Unlock"/>.
    /// Opened state is saved through <see cref="WorldFlags"/>.
    /// </summary>
    public sealed class TreasureChest : MonoBehaviour, IWorldFlag
    {
        private static readonly List<TreasureChest> All = new List<TreasureChest>();

        [Tooltip("Save id (unique). Empty = the GameObject name.")]
        public string chestId = "";
        public ChestContents contents = ChestContents.SongShards;
        [Min(1)] public int shardCount = 5;

        [Header("Seal")]
        public bool locked;
        [TextArea] public string lockedMessage = "The chest is bound shut by a silent song.";
        [Tooltip("Shown while locked; bursts when the chest is unlocked.")]
        public Transform seal;

        [Header("Parts (assigned by the builder)")]
        [Tooltip("Hinge at the back top edge; the lid opens by rotating around its local X.")]
        public Transform lidPivot;
        public float openAngle = -105f;
        [Tooltip("Glow inside the chest (scaled up as the lid opens).")]
        public Transform glow;
        [Tooltip("Shaft of light rising from the chest.")]
        public Transform beam;
        public Light glowLight;
        public float lightIntensity = 2.5f;
        [Tooltip("The treasure model; starts hidden inside the chest and rises out.")]
        public Transform item;
        public Color lightColour = new Color(1f, 0.86f, 0.5f);

        [Header("Use")]
        public float openRange = 1.9f;

        public bool Opened { get; private set; }
        public bool Busy { get; private set; }
        public bool IsLocked => locked;

        public string FlagId => "chest:" + (string.IsNullOrEmpty(chestId) ? name : chestId);
        public bool FlagSet => Opened;

        private Vector3 _glowScale = Vector3.one, _beamScale = Vector3.one, _itemScale = Vector3.one, _sealScale = Vector3.one;
        private Vector3 _itemRest;
        private bool _hinted;
        private bool _dialogueDone;

        private void Awake()
        {
            if (glow != null) { _glowScale = glow.localScale; glow.gameObject.SetActive(false); }
            if (beam != null) { _beamScale = beam.localScale; beam.gameObject.SetActive(false); }
            if (item != null) { _itemScale = item.localScale; _itemRest = item.localPosition; item.gameObject.SetActive(false); }
            if (seal != null) { _sealScale = seal.localScale; seal.gameObject.SetActive(locked); }
            if (glowLight != null) { glowLight.intensity = 0f; glowLight.enabled = false; }
        }

        private void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
            WorldFlags.Register(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
            WorldFlags.Unregister(this);
        }

        // ------------------------------------------------------------ queries

        /// <summary>
        /// The chest Asa would open (or check, if sealed) by pressing Interact now, or null. A free boat
        /// or a villager in reach wins, as in <see cref="Villager.FindTalkable"/>.
        /// </summary>
        public static TreasureChest FindOpenable(PlayerController player)
        {
            if (player == null || player.IsOnBoat || player.IsClimbing || player.InputLocked || !player.IsOnGround) return null;
            if (TitleScreen.Active || HUD.IsMenuOpen || DialogueBox.IsOpen) return null;
            if (HelixController.Instance != null && HelixController.Instance.IsOut) return null;
            Vector3 p = player.transform.position;
            if (WorldQuery.FreeBoatInReach(p) != null || Villager.FindTalkable(player) != null) return null;
            TreasureChest best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < All.Count; i++)
            {
                var c = All[i];
                if (c == null || c.Opened || c.Busy || !c.isActiveAndEnabled) continue;
                Vector3 d = c.transform.position - p;
                if (d.y > 1.2f || d.y < -1.6f) continue;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist <= c.openRange && dist < bestD) { best = c; bestD = dist; }
            }
            return best;
        }

        // ------------------------------------------------------------ behaviour

        private void Update()
        {
            if (Opened || Busy) return;
            var pc = PlayerController.Instance;
            if (pc == null) return;
            bool reachable = FindOpenable(pc) == this;

            // A one-time hint the first time Asa walks up to it.
            if (reachable && !_hinted)
            {
                _hinted = true;
                HUD.ShowMessage(locked ? "A treasure chest... sealed by silence." : $"A treasure chest! Press {GameInput.InteractKey} to open it.", 2.5f);
            }

            if (!reachable || Time.frameCount == DialogueBox.LastClosedFrame || !GameInput.Current.InteractPressed) return;
            if (locked)
            {
                GameAudio.Play(GameAudio.Sfx.Bonk, transform.position, 0.6f, 1.3f);
                if (seal != null) GameFX.Sparks(seal.position, pc.transform.position, new Color(0.55f, 0.45f, 0.9f), 10, 2.5f);
                HUD.ShowMessage(lockedMessage, 3f);
                return;
            }
            StartCoroutine(OpenRoutine(pc));
        }

        private IEnumerator OpenRoutine(PlayerController pc)
        {
            Busy = true;
            bool lockedHere = !pc.InputLocked;
            pc.InputLocked = true;

            // Face the chest.
            if (pc.visual != null)
            {
                Vector3 to = transform.position - pc.transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.001f) pc.visual.rotation = Quaternion.LookRotation(to.normalized);
            }
            ThirdPersonCamera.Instance?.PlayCinematic(transform, new Vector3(2.1f, 1.3f, 3.2f), new Vector3(1.15f, 1.75f, 2.4f), 0.95f, 4.8f);

            yield return new WaitForSeconds(0.45f);

            // The latch gives: a rattle and a shiver of the lid.
            GameAudio.Play(GameAudio.Sfx.Bonk, transform.position, 0.5f, 1.45f);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                SetLid(Mathf.Sin(t * 70f) * 2.5f * (1f - t / 0.3f));
                yield return null;
            }

            // The lid creaks open and light spills out.
            if (glow != null) { glow.gameObject.SetActive(true); glow.localScale = Vector3.zero; }
            if (beam != null) { beam.gameObject.SetActive(true); beam.localScale = Vector3.zero; }
            if (glowLight != null) { glowLight.color = lightColour; glowLight.enabled = true; }
            const float lidTime = 1.25f;
            float nextCreak = 0f;
            bool burst = false;
            for (float t = 0f; t < lidTime; t += Time.deltaTime)
            {
                float u = t / lidTime;
                // Slow start (stiff hinge), then it swings and settles.
                float e = u < 0.35f ? Mathf.SmoothStep(0f, 0.18f, u / 0.35f) : Mathf.Lerp(0.18f, 1f, EaseOutBack((u - 0.35f) / 0.65f));
                SetLid(openAngle * e);
                if (t >= nextCreak && u < 0.75f)
                {
                    GameAudio.Play(GameAudio.Sfx.FootstepWood, transform.position, 0.7f, Random.Range(0.42f, 0.55f));
                    nextCreak = t + 0.28f;
                }
                float l = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.2f) / 0.6f));
                if (glow != null) glow.localScale = _glowScale * l;
                if (beam != null) beam.localScale = new Vector3(_beamScale.x * l, _beamScale.y * l, _beamScale.z * l);
                if (glowLight != null) glowLight.intensity = lightIntensity * l;
                if (!burst && u > 0.4f)
                {
                    burst = true;
                    Vector3 top = transform.position + Vector3.up * 0.7f;
                    GameFX.Sparks(top, top - Vector3.up, lightColour, 26, 4.5f);
                    GameFX.Notes(top, lightColour, 10);
                }
                yield return null;
            }
            SetLid(openAngle);

            // The treasure rises, spinning, into the light.
            if (item != null)
            {
                item.gameObject.SetActive(true);
                Vector3 from = _itemRest, to = _itemRest + Vector3.up * 1.25f;
                for (float t = 0f; t < 1.3f; t += Time.deltaTime)
                {
                    float u = Mathf.SmoothStep(0f, 1f, t / 1.3f);
                    item.localPosition = Vector3.Lerp(from, to, u);
                    item.localScale = _itemScale * Mathf.Lerp(0.25f, 1f, u);
                    item.rotation = Quaternion.Euler(0f, Time.time * 200f, 0f);
                    yield return null;
                }
                item.localPosition = to;
                item.localScale = _itemScale;
            }

            // Fanfare.
            Vector3 at = item != null ? item.position : transform.position + Vector3.up * 1.6f;
            GameAudio.Play(GameAudio.Sfx.SongLearned, Vector3.zero);
            GameFX.Ring(transform.position, new Color(1f, 0.88f, 0.5f), 5f, 56, 0.25f);
            var palette = GameFX.HelixPalette();
            for (int i = 0; i < palette.Length; i++)
            {
                float a = i / (float)palette.Length * Mathf.PI * 2f;
                GameFX.Notes(at + new Vector3(Mathf.Cos(a) * 0.5f, -0.2f, Mathf.Sin(a) * 0.5f), palette[i], 8);
            }
            if (contents == ChestContents.HeartContainer) GameFX.ColourBurst(at, palette, 36);
            ThirdPersonCamera.Instance?.Shake(0.05f);

            Grant(pc);
            Opened = true;

            // Keep the item turning while the box is up.
            _dialogueDone = false;
            string speaker;
            string[] lines;
            Color nameColour;
            if (contents == ChestContents.HeartContainer)
            {
                speaker = "Heart Container";
                nameColour = new Color(1f, 0.55f, 0.6f);
                lines = new[]
                {
                    "You got a Heart Container!",
                    "Your heart grows by one whole heart, and it fills right up with song.",
                };
            }
            else
            {
                speaker = "Song Shards";
                nameColour = new Color(0.6f, 0.9f, 1f);
                lines = new[]
                {
                    $"You found {shardCount} song shards!",
                    $"Each one still hums a note of the island's song. (Shards: {Pickup.Shards})",
                };
            }
            bool opened = DialogueBox.Open(speaker, lines, nameColour, this, 1.6f, () => _dialogueDone = true);
            if (!opened)
            {
                HUD.ShowMessage(lines[0], 3f);
                for (float t = 0f; t < 2.5f; t += Time.deltaTime) { SpinItem(); yield return null; }
            }
            else
            {
                while (!_dialogueDone) { SpinItem(); yield return null; }
            }

            // The treasure flies into Asa.
            if (item != null)
            {
                Vector3 start = item.position;
                for (float t = 0f; t < 0.35f; t += Time.deltaTime)
                {
                    float u = t / 0.35f;
                    Vector3 target = pc != null ? pc.transform.position + Vector3.up * 0.9f : start;
                    item.position = Vector3.Lerp(start, target, u * u);
                    item.localScale = _itemScale * (1f - u * 0.85f);
                    yield return null;
                }
                if (pc != null) GameFX.Notes(pc.transform.position + Vector3.up * 0.9f, lightColour, 12);
                item.gameObject.SetActive(false);
            }
            GameAudio.PlayNote(GodsRhythm.Core.Music.Base.C, 0.6f);

            // The light settles.
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                float l = 1f - t / 0.8f;
                if (glow != null) glow.localScale = _glowScale * l;
                if (beam != null) beam.localScale = new Vector3(_beamScale.x * l, _beamScale.y * l, _beamScale.z * l);
                if (glowLight != null) glowLight.intensity = lightIntensity * l;
                yield return null;
            }
            ShowOpenedState();

            if (pc != null && lockedHere && !DialogueBox.IsOpen) pc.InputLocked = false;
            Busy = false;
        }

        private void SpinItem()
        {
            if (item == null) return;
            item.rotation = Quaternion.Euler(0f, Time.time * 120f, 0f);
            item.localPosition = _itemRest + Vector3.up * (1.25f + Mathf.Sin(Time.time * 2.4f) * 0.06f);
        }

        private void Grant(PlayerController pc)
        {
            if (contents == ChestContents.HeartContainer)
            {
                if (pc != null && pc.Health != null) pc.Health.AddHeartContainer();
            }
            else Pickup.SetShards(Pickup.Shards + shardCount);
        }

        private void SetLid(float angle)
        {
            if (lidPivot != null) lidPivot.localRotation = Quaternion.Euler(angle, 0f, 0f);
        }

        private void ShowOpenedState()
        {
            SetLid(openAngle);
            if (glow != null) glow.gameObject.SetActive(false);
            if (beam != null) beam.gameObject.SetActive(false);
            if (item != null) item.gameObject.SetActive(false);
            if (seal != null) seal.gameObject.SetActive(false);
            if (glowLight != null) { glowLight.intensity = 0f; glowLight.enabled = false; }
        }

        private static float EaseOutBack(float x)
        {
            x = Mathf.Clamp01(x);
            const float c1 = 1.4f, c3 = c1 + 1f;
            float k = x - 1f;
            return 1f + c3 * k * k * k + c1 * k * k;
        }

        // ------------------------------------------------------------ seal

        /// <summary>Breaks the seal (with effects; optionally a short camera shot of the chest).</summary>
        public void Unlock(bool cinematic)
        {
            if (!locked) return;
            locked = false;
            StartCoroutine(UnlockRoutine(cinematic));
        }

        private IEnumerator UnlockRoutine(bool cinematic)
        {
            if (cinematic) ThirdPersonCamera.Instance?.PlayCinematic(transform, new Vector3(0.4f, 2.0f, 4.6f), new Vector3(0.2f, 1.6f, 3.3f), 0.6f, 2.6f);
            yield return new WaitForSeconds(cinematic ? 0.7f : 0f);
            Vector3 at = seal != null ? seal.position : transform.position + Vector3.up * 0.5f;
            if (seal != null)
            {
                for (float t = 0f; t < 0.4f; t += Time.deltaTime)
                {
                    seal.localScale = _sealScale * (1f + t * 1.5f);
                    yield return null;
                }
                seal.gameObject.SetActive(false);
            }
            GameAudio.Play(GameAudio.Sfx.Restore, at);
            GameFX.Sparks(at, at - transform.forward, new Color(0.8f, 0.7f, 1f), 28, 5f);
            GameFX.Ring(transform.position, new Color(0.85f, 0.8f, 1f), 6f, 48, 0.3f);
            GameFX.ColourBurst(at, GameFX.HelixPalette(), 24);
        }

        /// <summary>Unsealed from a save: no effects.</summary>
        public void UnlockSilently()
        {
            locked = false;
            if (seal != null) seal.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------ save

        public void RestoreFlag()
        {
            if (Opened) return;
            Opened = true;
            locked = false;
            ShowOpenedState();
            // A Heart Container's extra heart isn't stored anywhere else: give it back here.
            if (contents == ChestContents.HeartContainer)
            {
                var pc = PlayerController.Instance;
                if (pc != null && pc.Health != null) pc.Health.AddHeartContainer();
            }
        }
    }
}
