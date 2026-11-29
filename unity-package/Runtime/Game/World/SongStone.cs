using System.Collections;
using System.Collections.Generic;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A silenced standing stone that remembers a phrase. Walk close and it sings its
    /// phrase; answer with the complementary strand (A-T, C-G swapped) on the Helix to
    /// restore it. Restoring raises the song of its zone and can teach a new song.
    /// </summary>
    public sealed class SongStone : MonoBehaviour
    {
        private static readonly List<SongStone> Stones = new List<SongStone>();

        [Tooltip("The phrase the stone sings, e.g. \"GAC\" or \"TAG-GAT\".")]
        public string phrase = "GAC";
        public float hearRadius = 7f;
        [Range(0f, 1f)] public float restoreAmount = 0.35f;
        [Tooltip("Song taught when restored (id of a StarterSongs entry, or empty).")]
        public string teachesSongId = "roots";
        public Renderer[] glowRenderers = new Renderer[0];

        public bool Restored { get; private set; }

        private Song _phrase;
        private Song _answer;
        private readonly List<Base> _heard = new List<Base>();
        private float _lastHeardTime;
        private float _nextSingTime;
        private MaterialPropertyBlock _mpb;
        private static readonly int SatId = Shader.PropertyToID("_Saturation");

        private void Awake()
        {
            _phrase = Song.FromNotation("stone-" + name, "Stone phrase", SongEffect.None, 90f, phrase);
            _answer = _phrase.ComplementSong("stone-answer-" + name);
            _mpb = new MaterialPropertyBlock();
            SetSaturation(0f);
        }

        private void OnEnable() => Stones.Add(this);
        private void OnDisable() => Stones.Remove(this);

        public string AnswerNotation => _answer != null ? _answer.Notation : "";

        private void Update()
        {
            if (Restored) return;
            var player = PlayerController.Instance;
            if (player == null) return;
            float d = Vector3.Distance(player.transform.position, transform.position);
            if (d < hearRadius && Time.time >= _nextSingTime)
            {
                _nextSingTime = Time.time + 7f;
                StartCoroutine(Sing());
                HUD.ShowMessage($"The stone is singing... hold {GameInput.HelixKey} and answer it with the matching notes.\n(A answers T, C answers G)", 4f);
            }
        }

        private IEnumerator Sing()
        {
            var beat = GameSession.Instance != null ? (float)GameSession.Instance.Beat.SecondsPerBeat : 0.6f;
            for (int i = 0; i < _phrase.NoteCount; i++)
            {
                GameAudio.PlayNote(_phrase.Note(i), 0.6f);
                yield return new WaitForSeconds(beat);
            }
        }

        public static void BroadcastNote(Base note, Vector3 from, float radius)
        {
            foreach (var s in Stones)
            {
                if (s == null || s.Restored) continue;
                if (Vector3.Distance(s.transform.position, from) <= Mathf.Min(radius, s.hearRadius * 1.5f)) s.Hear(note);
            }
        }

        private void Hear(Base note)
        {
            if (Time.time - _lastHeardTime > 3f) _heard.Clear();
            _lastHeardTime = Time.time;
            _heard.Add(note);
            int n = _answer.NoteCount;
            if (_heard.Count > n) _heard.RemoveAt(0);
            if (_heard.Count < n) return;
            for (int i = 0; i < n; i++) if (_heard[i] != _answer.Note(i)) return;
            Restore();
        }

        public void Restore()
        {
            if (Restored) return;
            Restored = true;
            StartCoroutine(RestoreRoutine());
        }

        private IEnumerator RestoreRoutine()
        {
            GameAudio.Play(GameAudio.Sfx.Restore, transform.position);
            // Colour pours out of the stone across the ground, in the notes it was waiting to hear.
            var palette = GameFX.HelixPalette();
            GameFX.Ring(transform.position, new Color(0.75f, 0.95f, 1f), 10f, 72, 0.28f);
            for (int i = 0; i < 3; i++) GameFX.Notes(transform.position + Vector3.up * (1f + i * 0.6f), palette[i], 10);
            var zone = SongZone.At(transform.position);
            if (zone != null) zone.Place.RestoreBy(restoreAmount);
            for (float t = 0f; t < 2f; t += Time.deltaTime)
            {
                SetSaturation(Mathf.SmoothStep(0f, 1.2f, t / 2f));
                transform.localScale = Vector3.one * (1f + Mathf.Sin(t * Mathf.PI) * 0.08f);
                yield return null;
            }
            transform.localScale = Vector3.one;
            if (!string.IsNullOrEmpty(teachesSongId) && GameSession.Instance != null)
            {
                foreach (var s in StarterSongs.All())
                    if (s.Id == teachesSongId) GameSession.Instance.LearnSong(s);
            }
            else HUD.ShowMessage("The stone's song returns!", 2.5f);
        }

        /// <summary>Restored state from a save: no effects or messages.</summary>
        public void RestoreSilently() { if (Restored) return; Restored = true; ShowRestoreGlows(); SetSaturation(1.2f); }

        [Tooltip("Shown once restored (gem halos, light). Assigned by the builder.")]
        public GameObject[] restoreGlows = new GameObject[0];
        private void ShowRestoreGlows() { if (restoreGlows != null) foreach (var g in restoreGlows) if (g != null) g.SetActive(true); }

        private void SetSaturation(float s)
        {
            foreach (var r in glowRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(SatId, s);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
