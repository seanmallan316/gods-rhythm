using System;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>Global game state for the play session: learned songs, the world's beat, progress flags.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameSession : MonoBehaviour
    {
        public static GameSession Instance { get; private set; }

        [Tooltip("Tempo of the world's pulse.")]
        public float worldBpm = 96f;
        [Tooltip("Start with every starter song learned (handy for testing).")]
        public bool learnAllSongsAtStart = false;

        public SongBook Songs { get; } = new SongBook();
        public BeatClock Beat { get; private set; }

        /// <summary>Raised when the player completes a song: (song, where, facing direction).</summary>
        public static event Action<Song, Vector3, Vector3> SongPlayed;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Beat = new BeatClock(worldBpm);
            Beat.SetTime(AudioSettings.dspTime);
            Songs.Learn(StarterSongs.SongOfBreath); // the vision teaches the first song
            if (learnAllSongsAtStart) foreach (var s in StarterSongs.All()) Songs.Learn(s);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            // Drive the beat from the audio clock so visuals and sound stay locked together.
            Beat.SetTime(AudioSettings.dspTime);
        }

        public void LearnSong(Song song)
        {
            if (Songs.Knows(song.Id)) return;
            Songs.Learn(song);
            GameAudio.Play(GameAudio.Sfx.SongLearned, Vector3.zero);
            // A burst of the song's own notes around Asa.
            var pc = PlayerController.Instance;
            if (pc != null)
            {
                Vector3 at = pc.transform.position;
                GameFX.Ring(at, new Color(1f, 0.88f, 0.5f), 5f, 56, 0.25f);
                for (int i = 0; i < song.NoteCount; i++)
                {
                    var (r, g, b) = song.Note(i).Color();
                    float a = i / (float)song.NoteCount * Mathf.PI * 2f;
                    GameFX.Notes(at + new Vector3(Mathf.Cos(a) * 0.8f, 1f, Mathf.Sin(a) * 0.8f), new Color(r, g, b), 10);
                }
            }
            HUD.ShowMessage($"You learned the {song.DisplayName}!\n{song.Notation}", 4f);
        }

        public static void RaiseSongPlayed(Song song, Vector3 where, Vector3 facing) => SongPlayed?.Invoke(song, where, facing);
    }
}
