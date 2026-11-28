using System;
using System.Collections;
using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Music;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The song-pillar shrine: a few stone pillars, each crowned with a crystal that rings one Helix
    /// note. When Asa comes close the pillars sing a phrase, lighting up one after another. Ring them
    /// back in the same order (strike them with the staff, or play the notes on the Helix nearby) and
    /// the shrine's song returns: its zone regains colour and the sealed chest opens up.
    /// Pillar colliders must be children of this object (the sword finds the puzzle through them).
    /// Solved state is saved through <see cref="WorldFlags"/>.
    /// </summary>
    public sealed class IslandPuzzle : MonoBehaviour, IHittable, IWorldFlag
    {
        [Serializable]
        public sealed class Pillar
        {
            public Transform root;
            public Base note = Base.A;
            [Tooltip("Spinning crystal on top.")]
            public Transform crystal;
            [Tooltip("Glow around the crystal, scaled with how lit the pillar is.")]
            public Transform glow;
            [NonSerialized] public float Lit;
            [NonSerialized] public Vector3 GlowScale;
            [NonSerialized] public Vector3 CrystalPos;
            [NonSerialized] public float Spin;
        }

        [Tooltip("Save id (unique). Empty = the GameObject name.")]
        public string puzzleId = "";
        public Pillar[] pillars = new Pillar[0];
        [Tooltip("The phrase: indexes into pillars, in the order they must be rung.")]
        public int[] order = { 1, 2, 0 };
        [Tooltip("Opened up when the puzzle is solved.")]
        public TreasureChest chest;
        [Tooltip("The pillars sing (and hear the Helix) while Asa is this close.")]
        public float hearRadius = 11f;
        public float singInterval = 10f;
        [Range(0f, 1f)] public float restoreAmount = 0.5f;

        public bool Solved { get; private set; }
        public string FlagId => "puzzle:" + (string.IsNullOrEmpty(puzzleId) ? name : puzzleId);
        public bool FlagSet => Solved;

        private int _progress;
        private float _lastRing = -10f;
        private float _lastHit = -10f;
        private float _nextSing;
        private bool _singing;
        private bool _introduced;
        private SongBook _listening;

        private void Awake()
        {
            foreach (var p in pillars)
            {
                if (p == null) continue;
                if (p.glow != null) { p.GlowScale = p.glow.localScale; p.glow.gameObject.SetActive(false); }
                if (p.crystal != null) p.CrystalPos = p.crystal.localPosition;
            }
        }

        private void OnEnable() => WorldFlags.Register(this);

        private void OnDisable()
        {
            WorldFlags.Unregister(this);
            if (_listening != null) { _listening.NotePlayed -= OnHelixNote; _listening = null; }
        }

        private void Update()
        {
            // Hear the Helix (GameSession may come up after us).
            if (_listening == null && GameSession.Instance != null)
            {
                _listening = GameSession.Instance.Songs;
                _listening.NotePlayed += OnHelixNote;
            }

            float dt = Time.deltaTime;
            for (int i = 0; i < pillars.Length; i++) AnimatePillar(pillars[i], dt);

            if (Solved || _singing) return;
            if (_progress > 0 && Time.time - _lastRing > 6f) _progress = 0;

            if (PlayerNear() && Time.time >= _nextSing && Time.time - _lastRing > 4f)
            {
                if (!_introduced)
                {
                    _introduced = true;
                    HUD.ShowMessage("The pillars sing in turn...\nRing them back in the same order: strike them, or answer on the Helix.", 5f);
                }
                StartCoroutine(Sing());
            }
        }

        private bool PlayerNear()
        {
            var pc = PlayerController.Instance;
            if (pc == null || pc.IsOnBoat) return false;
            Vector3 d = pc.transform.position - transform.position;
            d.y = 0f;
            return d.sqrMagnitude < hearRadius * hearRadius;
        }

        private void AnimatePillar(Pillar p, float dt)
        {
            if (p == null) return;
            float floor = Solved ? 0.55f : 0f;
            p.Lit = Mathf.MoveTowards(p.Lit, floor, dt * 1.1f);
            if (p.glow != null)
            {
                bool on = p.Lit > 0.02f;
                if (p.glow.gameObject.activeSelf != on) p.glow.gameObject.SetActive(on);
                if (on) p.glow.localScale = p.GlowScale * (0.35f + 0.65f * p.Lit) * (1f + Mathf.Sin(Time.time * 9f) * 0.05f * p.Lit);
            }
            if (p.crystal != null)
            {
                p.Spin += dt * (25f + 400f * p.Lit);
                p.crystal.localRotation = Quaternion.Euler(0f, p.Spin, 0f);
                p.crystal.localPosition = p.CrystalPos + Vector3.up * (Mathf.Sin(Time.time * 1.7f + p.CrystalPos.x) * 0.05f + 0.12f * p.Lit);
            }
        }

        // ------------------------------------------------------------ the phrase

        private IEnumerator Sing()
        {
            _singing = true;
            _progress = 0;
            float beat = GameSession.Instance != null ? (float)GameSession.Instance.Beat.SecondsPerBeat : 0.62f;
            for (int k = 0; k < order.Length; k++)
            {
                int i = order[k];
                if (i < 0 || i >= pillars.Length || pillars[i] == null) continue;
                var p = pillars[i];
                p.Lit = 1f;
                GameAudio.PlayNote(p.note, 0.7f);
                GameFX.Notes(TopOf(p), NoteColour(p.note), 8);
                yield return new WaitForSeconds(beat * 1.5f);
                if (Solved) break;
            }
            _nextSing = Time.time + singInterval;
            _singing = false;
        }

        // ------------------------------------------------------------ input

        public bool TakeHit(int damage, Vector3 from, SwingInfo swing, out bool killed)
        {
            killed = false;
            // One pillar per swing, even if the swing brushes two.
            if (Time.time - _lastHit < 0.2f) return false;
            int i = PillarFacing(from);
            if (i < 0) return false;
            _lastHit = Time.time;
            var p = pillars[i];
            GameAudio.PlayNote(p.note, 0.9f);
            GameFX.Sparks(TopOf(p) - Vector3.up * 0.9f, from, NoteColour(p.note), 12, 4f);
            Ring(i);
            return true;
        }

        /// <summary>The pillar Asa is swinging at: in reach, closest to where she faces.</summary>
        private int PillarFacing(Vector3 from)
        {
            var pc = PlayerController.Instance;
            Vector3 fwd = pc != null && pc.visual != null ? pc.visual.forward : Vector3.forward;
            fwd.y = 0f;
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < pillars.Length; i++)
            {
                var p = pillars[i];
                if (p == null || p.root == null) continue;
                Vector3 to = p.root.position - from;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist > 2.8f) continue;
                float angle = dist > 0.01f ? Vector3.Angle(fwd, to) : 0f;
                float score = dist + angle * 0.03f;
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        private void OnHelixNote(Base note, double time)
        {
            if (!PlayerNear()) return;
            for (int i = 0; i < pillars.Length; i++)
            {
                if (pillars[i] == null || pillars[i].note != note) continue;
                GameFX.Notes(TopOf(pillars[i]), NoteColour(note), 6);
                Ring(i);
                return;
            }
            // A note no pillar knows breaks the phrase.
            if (!Solved && !_singing && _progress > 0) Wrong();
        }

        private void Ring(int i)
        {
            pillars[i].Lit = 1f;
            _lastRing = Time.time;
            if (Solved || _singing) return;

            if (order.Length > 0 && order[_progress] == i)
            {
                _progress++;
                if (_progress >= order.Length) StartCoroutine(SolveRoutine());
                return;
            }
            Wrong();
            // The wrong note may still be the start of a fresh attempt.
            if (order.Length > 0 && order[0] == i) { _progress = 1; pillars[i].Lit = 1f; }
        }

        private void Wrong()
        {
            _progress = 0;
            GameAudio.Play(GameAudio.Sfx.Bonk, transform.position + Vector3.up, 0.45f, 0.7f);
            for (int k = 0; k < pillars.Length; k++) if (pillars[k] != null) pillars[k].Lit = Mathf.Min(pillars[k].Lit, 0.25f);
            _nextSing = Mathf.Min(_nextSing, Time.time + 2.5f);
        }

        // ------------------------------------------------------------ solved

        private IEnumerator SolveRoutine()
        {
            Solved = true;
            yield return new WaitForSeconds(0.35f);
            GameAudio.Play(GameAudio.Sfx.Restore, transform.position);
            ThirdPersonCamera.Instance?.Shake(0.08f);
            var palette = GameFX.HelixPalette();
            GameFX.Ring(transform.position, new Color(0.8f, 0.95f, 1f), 10f, 72, 0.3f);
            foreach (var p in pillars)
            {
                if (p == null) continue;
                p.Lit = 1f;
                GameFX.ColourBurst(TopOf(p), palette, 20);
            }
            var zone = SongZone.At(transform.position);
            if (zone != null && zone.Place != null) zone.Place.RestoreBy(restoreAmount);
            HUD.ShowMessage("The shrine's song returns!", 3f);
            yield return new WaitForSeconds(1.2f);
            if (chest != null && chest.IsLocked) chest.Unlock(true);
        }

        public void RestoreFlag()
        {
            if (Solved) return;
            Solved = true;
            foreach (var p in pillars) if (p != null) p.Lit = 0.55f;
            if (chest != null) chest.UnlockSilently();
        }

        // ------------------------------------------------------------ helpers

        private static Vector3 TopOf(Pillar p)
        {
            if (p.crystal != null) return p.crystal.position;
            return p.root != null ? p.root.position + Vector3.up * 2.6f : Vector3.zero;
        }

        private static Color NoteColour(Base b)
        {
            var (r, g, bl) = b.Color();
            return new Color(r, g, bl);
        }
    }
}
