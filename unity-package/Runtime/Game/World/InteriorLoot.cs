using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    public enum InteriorLootKind
    {
        /// <summary>A handful of song shards (they pop out as pickups).</summary>
        SongShards,
        /// <summary>Hearts that pop out as pickups (health).</summary>
        Hearts,
        /// <summary>A Piece of Heart: every <see cref="InteriorLoot.PiecesPerHeart"/> make a new heart.</summary>
        HeartPiece,
        /// <summary>A torn piece of a sea chart: marks places on the map.</summary>
        MapFragment,
    }

    public enum InteriorLootSpot
    {
        /// <summary>Inside a clay pot: smash it with the staff (or roll into it).</summary>
        Pot,
        /// <summary>In a drawer: Interact slides it open.</summary>
        Drawer,
        /// <summary>Under the bed: Interact to look.</summary>
        UnderBed,
    }

    /// <summary>
    /// Something hidden inside a village house: song shards, hearts, a Piece of Heart or a map fragment, tucked
    /// in a pot (smash it), a drawer or under the bed (Interact, prompted by <see cref="InteriorDirector"/>).
    /// Found once: saved through <see cref="WorldFlags"/>. Never deactivated (so it stays registered): when
    /// found or restored only its parts are hidden or moved.
    /// </summary>
    public sealed class InteriorLoot : MonoBehaviour, IWorldFlag
    {
        public static readonly List<InteriorLoot> All = new List<InteriorLoot>();
        public const int PiecesPerHeart = 4;

        [Tooltip("Save id (unique). Empty = the GameObject name.")]
        public string lootId = "";
        public InteriorLootKind kind = InteriorLootKind.SongShards;
        public InteriorLootSpot spot = InteriorLootSpot.Pot;
        [Min(1)] public int amount = 5;
        [Tooltip("Map fragment: point-of-interest ids it marks (MapScreen ids; a trailing * matches a prefix).")]
        public string[] revealIds = new string[0];

        [Header("Parts (assigned by the builder)")]
        [Tooltip("Pot spot: the breakable pot it hides in (on this object).")]
        public Breakable pot;
        [Tooltip("Drawer spot: the drawer that slides out.")]
        public Transform drawer;
        public Vector3 drawerOpenOffset = new Vector3(0f, 0f, 0.3f);
        [Tooltip("Model shown rising when a Piece of Heart or map fragment is found (hidden until then).")]
        public Transform item;
        [Tooltip("Where Asa stands to search (drawer / bed). Defaults to this object.")]
        public Transform usePoint;
        public float useRange = 1.2f;
        [Tooltip("Prompt label (\"Open drawer\", \"Look under bed\").")]
        public string searchLabel = "Search";
        [Tooltip("Shown once when Asa first comes within reach (the key is added).")]
        public string hint = "";

        public bool Taken { get; private set; }
        public bool Busy { get; private set; }

        public string FlagId => "houseloot:" + (string.IsNullOrEmpty(lootId) ? name : lootId);
        public bool FlagSet => Taken;

        /// <summary>Pieces of Heart found so far (this save).</summary>
        public static int HeartPiecesFound
        {
            get
            {
                int n = 0;
                foreach (var l in All) if (l != null && l.Taken && l.kind == InteriorLootKind.HeartPiece) n++;
                return n;
            }
        }

        private Vector3 _drawerClosed;
        private Vector3 _itemScale = Vector3.one;
        private bool _hinted;

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); WorldFlags.Register(this); }
        private void OnDisable() { All.Remove(this); WorldFlags.Unregister(this); }

        private void Awake()
        {
            if (drawer != null) _drawerClosed = drawer.localPosition;
            if (item != null)
            {
                _itemScale = item.localScale;
                item.gameObject.SetActive(false); // a child, not this registered object
            }
        }

        // ------------------------------------------------------------ queries

        private Vector3 UseAt => usePoint != null ? usePoint.position : transform.position;

        private bool InReach(PlayerController pc)
        {
            if (spot == InteriorLootSpot.Pot || pc == null) return false;
            Vector3 d = UseAt - pc.transform.position;
            if (d.y > 1.2f || d.y < -1.2f) return false;
            d.y = 0f;
            return d.magnitude <= useRange;
        }

        /// <summary>The drawer or bed Asa would search by pressing Interact now (the director gates the rest).</summary>
        public static InteriorLoot FindUsable(PlayerController pc)
        {
            if (pc == null) return null;
            InteriorLoot best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < All.Count; i++)
            {
                var l = All[i];
                if (l == null || l.Taken || l.Busy || !l.isActiveAndEnabled || !l.InReach(pc)) continue;
                Vector3 d = l.UseAt - pc.transform.position;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist < bestD) { best = l; bestD = dist; }
            }
            return best;
        }

        // ------------------------------------------------------------ behaviour

        private void Update()
        {
            if (Taken || Busy) return;
            if (spot == InteriorLootSpot.Pot)
            {
                // The staff (or a roll) broke the pot: what it held tumbles out.
                if (pot != null && pot.Broken) StartCoroutine(FindRoutine(PlayerController.Instance));
                return;
            }
            if (_hinted || string.IsNullOrEmpty(hint)) return;
            var pc = PlayerController.Instance;
            if (pc != null && InReach(pc) && !InteriorDirector.Busy)
            {
                _hinted = true;
                HUD.ShowMessage($"{hint}  ({GameInput.InteractKey}: {searchLabel})", 2.5f);
            }
        }

        /// <summary>Search the drawer / under the bed (Interact).</summary>
        public void Use(PlayerController pc)
        {
            if (Taken || Busy || spot == InteriorLootSpot.Pot) return;
            StartCoroutine(FindRoutine(pc));
        }

        private IEnumerator FindRoutine(PlayerController pc)
        {
            Busy = true;
            bool lockedHere = false;
            if (spot != InteriorLootSpot.Pot && pc != null && !pc.InputLocked)
            {
                pc.InputLocked = true;
                lockedHere = true;
                if (pc.visual != null)
                {
                    Vector3 to = transform.position - pc.transform.position;
                    to.y = 0f;
                    if (to.sqrMagnitude > 0.001f) pc.visual.rotation = Quaternion.LookRotation(to.normalized);
                }
            }

            Vector3 at = transform.position + Vector3.up * 0.3f;
            if (spot == InteriorLootSpot.Pot && pot != null) at = pot.transform.position + Vector3.up * Mathf.Max(0.2f, pot.centreHeight);

            if (spot == InteriorLootSpot.Drawer && drawer != null)
            {
                GameAudio.Play(GameAudio.Sfx.ChestOpen, drawer.position, 0.45f, 1.7f);
                Vector3 open = _drawerClosed + drawerOpenOffset;
                for (float t = 0f; t < 0.4f; t += Time.deltaTime)
                {
                    float u = 1f - Mathf.Pow(1f - t / 0.4f, 3f);
                    drawer.localPosition = Vector3.Lerp(_drawerClosed, open, u);
                    yield return null;
                }
                drawer.localPosition = open;
            }
            else if (spot == InteriorLootSpot.UnderBed)
            {
                GameAudio.Play(GameAudio.Sfx.BushRustle, at, 0.6f, 1.3f);
                GameFX.Dust(transform.position, 6, 0.3f, 1.1f);
                yield return new WaitForSeconds(0.45f);
            }
            else yield return new WaitForSeconds(0.12f);

            Taken = true;
            switch (kind)
            {
                case InteriorLootKind.SongShards:
                    Pickup.SpawnBurst(at, PickupKind.SongShard, amount);
                    GameFX.Notes(at, new Color(0.6f, 0.9f, 1f), 10);
                    GameAudio.Play(GameAudio.Sfx.PickupShard, at, 0.7f, 1.2f);
                    if (spot != InteriorLootSpot.Pot) HUD.ShowMessage($"Song shards were hidden here!  (+{amount})", 2f);
                    break;
                case InteriorLootKind.Hearts:
                    Pickup.SpawnBurst(at, PickupKind.Heart, amount);
                    GameFX.Notes(at, new Color(1f, 0.5f, 0.55f), 10);
                    break;
                default:
                    yield return RiseAndGrant(pc, at);
                    break;
            }

            if (pc != null && lockedHere && !DialogueBox.IsOpen) pc.InputLocked = false;
            Busy = false;
        }

        private IEnumerator RiseAndGrant(PlayerController pc, Vector3 at)
        {
            Color glow = kind == InteriorLootKind.HeartPiece ? new Color(1f, 0.55f, 0.6f) : new Color(1f, 0.88f, 0.55f);
            if (item != null)
            {
                item.gameObject.SetActive(true);
                item.position = at;
                item.localScale = _itemScale * 0.3f;
            }
            GameAudio.Play(GameAudio.Sfx.SongLearned, Vector3.zero, 0.8f);
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / 0.9f);
                if (item != null)
                {
                    item.position = at + Vector3.up * (0.95f * u);
                    item.localScale = _itemScale * Mathf.Lerp(0.3f, 1f, u);
                    item.rotation = Quaternion.Euler(0f, Time.time * 220f, 0f);
                }
                yield return null;
            }
            Vector3 top = at + Vector3.up * 0.95f;
            GameFX.Ring(top - Vector3.up * 0.8f, glow, 4f, 44, 0.25f);
            GameFX.Notes(top, glow, 12);
            if (kind == InteriorLootKind.HeartPiece) GameFX.ColourBurst(top, GameFX.HelixPalette(), 20);
            ThirdPersonCamera.Instance?.Shake(0.04f);

            Grant(pc, false);

            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                if (item != null)
                {
                    item.position = top + Vector3.up * (Mathf.Sin(Time.time * 2.4f) * 0.05f);
                    item.rotation = Quaternion.Euler(0f, Time.time * 120f, 0f);
                }
                yield return null;
            }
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
                item.gameObject.SetActive(false);
            }
            if (pc != null) GameFX.Notes(pc.transform.position + Vector3.up * 0.9f, glow, 10);
            GameAudio.PlayNote(GodsRhythm.Core.Music.Base.C, 0.6f);
        }

        // What it gives. Silent = restoring from a save (no messages, nothing given twice).
        private void Grant(PlayerController pc, bool silent)
        {
            if (kind == InteriorLootKind.HeartPiece)
            {
                int found = HeartPiecesFound;
                int inSet = found % PiecesPerHeart;
                bool whole = found > 0 && inSet == 0;
                if (whole && pc != null && pc.Health != null) pc.Health.AddHeartContainer();
                if (silent) return;
                if (whole) HUD.ShowMessage($"A Piece of Heart! That makes {PiecesPerHeart}: your heart grows by one whole heart!", 4f);
                else HUD.ShowMessage($"You found a Piece of Heart!  ({inSet}/{PiecesPerHeart})  Gather {PiecesPerHeart} to grow a new heart.", 4f);
            }
            else if (kind == InteriorLootKind.MapFragment)
            {
                var names = new List<string>();
                MapScreen.Reveal(revealIds, silent, names);
                if (silent) return;
                string mapKey = GameInput.LastUsedGamepad ? GameInput.PadView : "M";
                if (names.Count > 0)
                    HUD.ShowMessage($"A torn piece of an old sea chart! Your map now marks: {string.Join(", ", names)}.  ({mapKey}: map)", 5f);
                else
                    HUD.ShowMessage($"A torn piece of an old sea chart! Its marks will show on your map when those waters are near.  ({mapKey}: map)", 5f);
            }
        }

        // ------------------------------------------------------------ save

        public void RestoreFlag()
        {
            if (Taken) return;
            Taken = true;
            ShowTakenState();
            if (kind == InteriorLootKind.HeartPiece || kind == InteriorLootKind.MapFragment)
                Grant(PlayerController.Instance, true);
        }

        private void ShowTakenState()
        {
            StopAllCoroutines();
            Busy = false;
            if (item != null) item.gameObject.SetActive(false);
            if (drawer != null) drawer.localPosition = _drawerClosed + drawerOpenOffset;
            if (pot != null)
            {
                // Stays broken: no pot, no collider, no respawn.
                if (pot.visual != null) pot.visual.gameObject.SetActive(false);
                foreach (var c in pot.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = false;
                pot.enabled = false;
            }
        }
    }
}
