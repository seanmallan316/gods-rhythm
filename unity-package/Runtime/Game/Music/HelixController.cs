using System.Collections.Generic;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The Helix: hold the Helix button to draw it out (the double strand untwists into
    /// four glowing keys), then press A/T/C/G to play. Learned songs trigger world effects.
    /// Also handles listening/answering song stones.
    /// </summary>
    public sealed class HelixController : MonoBehaviour
    {
        public static HelixController Instance { get; private set; }

        public HelixVisual visual;
        [Tooltip("How far song effects reach.")]
        public float songRadius = 18f;

        public bool IsOut { get; private set; }
        /// <summary>Notes played recently, for the HUD (newest last).</summary>
        public IReadOnlyList<(Base note, float time)> RecentNotes => _recent;
        public BeatGrade LastGrade { get; private set; }

        private readonly List<(Base note, float time)> _recent = new List<(Base, float)>();

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Update()
        {
            var session = GameSession.Instance;
            var player = PlayerController.Instance;
            if (session == null) return;

            var input = HUD.IsMenuOpen ? default : GameInput.Current;
            bool wantOut = input.HelixHeld && (player == null || (!player.InputLocked && !player.IsClimbing));
            if (wantOut != IsOut)
            {
                IsOut = wantOut;
                if (visual != null) visual.SetOut(IsOut);
                if (!IsOut) session.Songs.ClearPhrase();
            }
            if (!IsOut) return;

            if (input.NoteA) Play(Base.A);
            if (input.NoteT) Play(Base.T);
            if (input.NoteC) Play(Base.C);
            if (input.NoteG) Play(Base.G);

            while (_recent.Count > 0 && Time.time - _recent[0].time > 3f) _recent.RemoveAt(0);
        }

        public void Play(Base note)
        {
            var session = GameSession.Instance;
            if (session == null) return;
            double now = AudioSettings.dspTime;
            LastGrade = BeatJudge.Grade(session.Beat, now);
            GameAudio.PlayNote(note);
            if (visual != null) visual.Pulse(note, LastGrade);
            var (cr, cg, cb) = note.Color();
            Vector3 fxAt = visual != null ? visual.transform.position : transform.position + Vector3.up;
            GameFX.Notes(fxAt, new Color(cr, cg, cb), LastGrade == BeatGrade.Perfect ? 14 : 8);
            _recent.Add((note, Time.time));
            if (_recent.Count > 12) _recent.RemoveAt(0);

            // Listening stones nearby hear every note (for answer puzzles).
            SongStone.BroadcastNote(note, transform.position, songRadius);

            var song = session.Songs.Play(note, now);
            if (song != null)
            {
                Vector3 facing = transform.forward;
                var pc = PlayerController.Instance;
                if (pc != null && pc.visual != null) facing = pc.visual.forward;
                HUD.ShowMessage(song.DisplayName, 2f);
                GameFX.Ring(transform.position, new Color(1f, 0.9f, 0.6f), 9f, 64, 0.26f); // the song rolls out over the land
                if (visual != null) visual.Celebrate();
                GameSession.RaiseSongPlayed(song, transform.position, facing);
                ApplyBuiltInEffect(song, facing);
            }
        }

        private void ApplyBuiltInEffect(Song song, Vector3 facing)
        {
            switch (song.Effect)
            {
                case SongEffect.TurnWind:
                    if (WindSystem.Instance != null)
                    {
                        WindSystem.Instance.SetWindToward(facing);
                        HUD.ShowMessage("The wind turns with your song.", 2f);
                    }
                    break;
                case SongEffect.Heal:
                    var pc = PlayerController.Instance;
                    if (pc != null) pc.Health.Heal(4);
                    break;
                case SongEffect.Calm:
                    if (OceanSystem.Instance != null)
                    {
                        if (_calmRoutine != null) StopCoroutine(_calmRoutine);
                        else _seaScaleBeforeCalm = OceanSystem.Instance.waveScale;
                        _calmRoutine = StartCoroutine(CalmSea());
                    }
                    break;
            }
        }

        private Coroutine _calmRoutine;
        private float _seaScaleBeforeCalm = 1f;

        private System.Collections.IEnumerator CalmSea()
        {
            var ocean = OceanSystem.Instance;
            float from = ocean.waveScale;
            float original = _seaScaleBeforeCalm;
            for (float t = 0f; t < 2f; t += Time.deltaTime) { ocean.waveScale = Mathf.Lerp(from, 0.25f, t / 2f); yield return null; }
            yield return new WaitForSeconds(30f);
            for (float t = 0f; t < 4f; t += Time.deltaTime) { ocean.waveScale = Mathf.Lerp(0.25f, original, t / 4f); yield return null; }
            ocean.waveScale = original;
            _calmRoutine = null;
        }
    }
}
