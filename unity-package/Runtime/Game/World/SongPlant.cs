using System.Collections;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A dormant seed that grows when the Song of Roots is played nearby. The grown
    /// shape (a bridge, a ladder of leaves) is any child object, scaled up from zero.
    /// </summary>
    public sealed class SongPlant : MonoBehaviour
    {
        public Transform grownShape;
        public float growRadius = 12f;
        public float growTime = 2.5f;
        public bool Grown { get; private set; }

        private void Awake()
        {
            if (grownShape != null) { grownShape.localScale = new Vector3(1f, 1f, 0.001f); grownShape.gameObject.SetActive(false); }
        }

        private void OnEnable() => GameSession.SongPlayed += OnSong;
        private void OnDisable() => GameSession.SongPlayed -= OnSong;

        private void OnSong(Song song, Vector3 where, Vector3 facing)
        {
            if (Grown || song.Effect != SongEffect.Growth) return;
            if (Vector3.Distance(where, transform.position) > growRadius) return;
            Grown = true;
            StartCoroutine(Grow());
        }

        private IEnumerator Grow()
        {
            if (grownShape == null) yield break;
            grownShape.gameObject.SetActive(true);
            GameAudio.Play(GameAudio.Sfx.Restore, transform.position, 0.6f, 1.3f);
            for (float t = 0f; t < growTime; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / growTime);
                // Overshoot a little for a springy, storybook feel.
                float s = u + Mathf.Sin(u * Mathf.PI) * 0.08f;
                grownShape.localScale = new Vector3(1f, 1f, Mathf.Max(0.001f, s));
                yield return null;
            }
            grownShape.localScale = Vector3.one;
            HUD.ShowMessage("The roots answer your song.", 2f);
        }
    }
}
