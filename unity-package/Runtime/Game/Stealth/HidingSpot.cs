using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Somewhere Asa can hide from <see cref="HushSentry"/>s and <see cref="Searchlight"/>s.
    ///  - TallGrass: a box (centred on the transform, oriented with it). Asa is hidden while crouched with his
    ///    feet inside it. Pure maths, no collider.
    ///  - Barrel: press Interact next to it to duck inside (Asa vanishes, the lid pops), Interact or Jump to
    ///    climb back out. Hidden the whole time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HidingSpot : MonoBehaviour
    {
        public enum Kind { TallGrass, Barrel }

        private static readonly List<HidingSpot> AllSpots = new List<HidingSpot>();
        public static IReadOnlyList<HidingSpot> All => AllSpots;

        public Kind kind = Kind.TallGrass;

        [Header("Tall grass")]
        [Tooltip("Size of the hiding box (local X = across, Y = up, Z = along). The box sits on the transform's floor.")]
        public Vector3 size = new Vector3(3f, 1.4f, 3f);

        [Header("Barrel")]
        [Tooltip("How close Asa must stand to climb in.")]
        public float enterRange = 1.5f;
        [Tooltip("The lid (pops up when Asa climbs in or out).")]
        public Transform lid;
        [Tooltip("The barrel's own collider (switched off while Asa is inside it).")]
        public Collider barrelCollider;

        /// <summary>The barrel Asa is inside, or null.</summary>
        public static HidingSpot Occupied { get; private set; }

        private static int _cacheFrame = -1;
        private static bool _hiddenCache, _grassCache;
        private static bool _hinted;
        private static int _lastExitFrame = -1;

        private Renderer[] _hiddenRenderers;
        private bool[] _hiddenWasOn;
        private Vector3 _entryPos;
        private float _entryYaw;
        private float _occupiedAt;
        private Vector3 _lidRest;
        private Quaternion _lidRestRot;
        private float _lidPop;

        /// <summary>True while Asa is hidden (in a barrel, or crouched in tall grass).</summary>
        public static bool PlayerHidden { get { Refresh(); return _hiddenCache; } }
        /// <summary>True while Asa's feet are in tall grass (crouched or not).</summary>
        public static bool PlayerInGrass { get { Refresh(); return _grassCache; } }

        private void Awake()
        {
            if (lid != null) { _lidRest = lid.localPosition; _lidRestRot = lid.localRotation; }
        }

        private void OnEnable() { if (!AllSpots.Contains(this)) AllSpots.Add(this); }

        private void OnDisable()
        {
            AllSpots.Remove(this);
            if (Occupied == this) Exit(false);
        }

        // ------------------------------------------------------------ queries

        public bool Contains(Vector3 world)
        {
            Vector3 l = Quaternion.Inverse(transform.rotation) * (world - transform.position);
            return Mathf.Abs(l.x) <= size.x * 0.5f && Mathf.Abs(l.z) <= size.z * 0.5f && l.y >= -0.4f && l.y <= size.y;
        }

        private static void Refresh()
        {
            if (_cacheFrame == Time.frameCount) return;
            _cacheFrame = Time.frameCount;
            _hiddenCache = false;
            _grassCache = false;
            var pc = PlayerController.Instance;
            if (pc == null) return;
            if (Occupied != null) { _hiddenCache = true; return; }
            Vector3 feet = pc.transform.position + Vector3.up * 0.1f;
            for (int i = 0; i < AllSpots.Count; i++)
            {
                var s = AllSpots[i];
                if (s == null || !s.isActiveAndEnabled || s.kind != Kind.TallGrass || !s.Contains(feet)) continue;
                _grassCache = true;
                if (pc.IsCrouching) { _hiddenCache = true; return; }
            }
        }

        /// <summary>The barrel Asa would climb into by pressing Interact now, or null.</summary>
        public static HidingSpot FindEnterable(PlayerController pc)
        {
            if (pc == null || pc.IsOnBoat || pc.IsClimbing || pc.InputLocked || !pc.IsOnGround || Occupied != null) return null;
            if (TitleScreen.Active || HUD.IsMenuOpen || DialogueBox.IsOpen) return null;
            if (HelixController.Instance != null && HelixController.Instance.IsOut) return null;
            if (FortressStage.IsCatching) return null;
            Vector3 p = pc.transform.position;
            HidingSpot best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < AllSpots.Count; i++)
            {
                var s = AllSpots[i];
                if (s == null || !s.isActiveAndEnabled || s.kind != Kind.Barrel) continue;
                Vector3 d = s.transform.position - p;
                if (Mathf.Abs(d.y) > 1.2f) continue;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist <= s.enterRange && dist < bestD) { best = s; bestD = dist; }
            }
            return best;
        }

        /// <summary>Pops Asa out of any barrel at once (caught, stage over).</summary>
        public static void ForceExit()
        {
            if (Occupied != null) Occupied.Exit(false);
        }

        // ------------------------------------------------------------ behaviour

        private void Update()
        {
            AnimateLid(Time.deltaTime);
            if (kind != Kind.Barrel) return;
            var pc = PlayerController.Instance;
            if (pc == null) return;

            if (Occupied == this)
            {
                // A little shuffle now and then so it reads as "someone is in there".
                if (lid != null && Random.value < Time.deltaTime * 0.25f) _lidPop = Mathf.Max(_lidPop, 0.35f);
                if (HUD.IsMenuOpen || Time.time - _occupiedAt < 0.35f) return;
                var input = GameInput.Current;
                if (input.InteractPressed || input.JumpPressed) Exit(true);
                return;
            }

            if (FindEnterable(pc) != this) return;
            if (!_hinted)
            {
                _hinted = true;
                HUD.ShowMessage($"A barrel. Press {GameInput.InteractKey} to hide inside.", 2.6f);
            }
            if (Time.frameCount == DialogueBox.LastClosedFrame || Time.frameCount == _lastExitFrame || !GameInput.Current.InteractPressed) return;
            Enter(pc);
        }

        private void Enter(PlayerController pc)
        {
            Occupied = this;
            _occupiedAt = Time.time;
            _entryPos = pc.transform.position;
            _entryYaw = pc.visual != null ? pc.visual.eulerAngles.y : 0f;
            pc.InputLocked = true;

            // Hide Asa (every renderer under him, remembering which were on).
            _hiddenRenderers = pc.GetComponentsInChildren<Renderer>();
            _hiddenWasOn = new bool[_hiddenRenderers.Length];
            for (int i = 0; i < _hiddenRenderers.Length; i++)
            {
                _hiddenWasOn[i] = _hiddenRenderers[i] != null && _hiddenRenderers[i].enabled;
                if (_hiddenRenderers[i] != null) _hiddenRenderers[i].enabled = false;
            }
            if (barrelCollider != null) barrelCollider.enabled = false;
            FortressStage.TeleportPlayer(pc, transform.position + Vector3.up * 0.05f, _entryYaw);

            _lidPop = 1f;
            GameAudio.Play(GameAudio.Sfx.FootstepWood, transform.position, 0.9f, 0.8f);
            GameFX.Dust(transform.position + Vector3.up * 1.1f, 4, 0.2f, 0.6f);
            HUD.ShowMessage($"Hidden in the barrel. Press {GameInput.InteractKey} to climb out.", 2.4f);
        }

        private void Exit(bool withEffects)
        {
            if (Occupied != this) return;
            Occupied = null;
            _lastExitFrame = Time.frameCount;
            var pc = PlayerController.Instance;
            if (_hiddenRenderers != null)
                for (int i = 0; i < _hiddenRenderers.Length; i++)
                    if (_hiddenRenderers[i] != null) _hiddenRenderers[i].enabled = _hiddenWasOn[i];
            _hiddenRenderers = null;
            _hiddenWasOn = null;

            if (pc != null)
            {
                Vector3 outAt = FreeSpotBeside(pc);
                FortressStage.TeleportPlayer(pc, outAt, _entryYaw);
                pc.InputLocked = false;
            }
            if (barrelCollider != null) barrelCollider.enabled = true;
            if (withEffects)
            {
                _lidPop = 1f;
                GameAudio.Play(GameAudio.Sfx.FootstepWood, transform.position, 0.9f, 1.1f);
                GameFX.Dust(transform.position + Vector3.up * 1.1f, 4, 0.2f, 0.6f);
            }
        }

        /// <summary>The entry point if it is still free, else the first clear spot around the barrel.</summary>
        private Vector3 FreeSpotBeside(PlayerController pc)
        {
            float r = pc.Controller != null ? pc.Controller.radius : 0.3f;
            float h = pc.Controller != null ? pc.Controller.height : 1.25f;
            if (IsFree(_entryPos, r, h, pc)) return _entryPos + Vector3.up * 0.05f;
            Vector3 c = transform.position;
            Vector3 first = _entryPos - c; first.y = 0f;
            float a0 = first.sqrMagnitude > 0.01f ? Mathf.Atan2(first.z, first.x) : 0f;
            for (int i = 0; i < 8; i++)
            {
                float a = a0 + i * Mathf.PI * 0.25f;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (enterRange * 0.75f + 0.3f);
                if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out RaycastHit g, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                    p.y = g.point.y;
                if (IsFree(p, r, h, pc)) return p + Vector3.up * 0.05f;
            }
            return _entryPos + Vector3.up * 0.1f;
        }

        private bool IsFree(Vector3 feet, float r, float h, PlayerController pc)
        {
            Vector3 a = feet + Vector3.up * (r + 0.08f), b = feet + Vector3.up * Mathf.Max(r + 0.1f, h - r);
            var hits = Physics.OverlapCapsule(a, b, r * 0.95f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var c in hits)
            {
                if (c == null || c == barrelCollider) continue;
                if (c.transform.IsChildOf(pc.transform)) continue;
                return false;
            }
            return true;
        }

        private void AnimateLid(float dt)
        {
            if (lid == null) return;
            _lidPop = Mathf.MoveTowards(_lidPop, 0f, dt * 2.2f);
            float k = Mathf.Sin(_lidPop * Mathf.PI); // up and back down
            lid.localPosition = _lidRest + Vector3.up * (0.22f * k);
            lid.localRotation = _lidRestRot * Quaternion.Euler(Mathf.Sin(Time.time * 23f) * 9f * k, 0f, 14f * k);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = kind == Kind.TallGrass ? new Color(0.5f, 0.9f, 0.4f, 0.5f) : new Color(0.9f, 0.7f, 0.3f, 0.6f);
            if (kind == Kind.TallGrass)
            {
                Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
                Gizmos.DrawWireCube(new Vector3(0f, size.y * 0.5f, 0f), size);
                Gizmos.matrix = Matrix4x4.identity;
            }
            else Gizmos.DrawWireSphere(transform.position, enterRange);
        }
    }
}
