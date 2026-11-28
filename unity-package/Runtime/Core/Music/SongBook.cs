using System;
using System.Collections.Generic;

namespace GodsRhythm.Core.Music
{
    /// <summary>
    /// Holds the songs the player has learned and recognises them as the player plays notes.
    /// A song is recognised when the most recently played notes match it exactly.
    /// </summary>
    public sealed class SongBook
    {
        private readonly List<Song> _known = new List<Song>();
        private readonly List<(Base note, double time)> _history = new List<(Base, double)>();
        private int _maxLength;

        /// <summary>Notes older than this (seconds) are forgotten, so a pause resets the phrase.</summary>
        public double PhraseTimeout { get; set; } = 2.5;

        public IReadOnlyList<Song> Known => _known;
        public IReadOnlyList<(Base note, double time)> History => _history;

        public event Action<Base, double> NotePlayed;
        public event Action<Song> SongRecognised;

        public void Learn(Song song)
        {
            if (song == null) throw new ArgumentNullException(nameof(song));
            foreach (var s in _known) if (s.Id == song.Id) return;
            _known.Add(song);
            _maxLength = Math.Max(_maxLength, song.NoteCount);
        }

        public bool Knows(string id)
        {
            foreach (var s in _known) if (s.Id == id) return true;
            return false;
        }

        public void ClearPhrase() => _history.Clear();

        /// <summary>Play a note at a time (seconds). Returns the song completed by this note, if any.</summary>
        public Song Play(Base note, double time)
        {
            if (_history.Count > 0 && time - _history[_history.Count - 1].time > PhraseTimeout) _history.Clear();
            _history.Add((note, time));
            int keep = Math.Max(_maxLength, 12);
            if (_history.Count > keep) _history.RemoveRange(0, _history.Count - keep);
            NotePlayed?.Invoke(note, time);

            Song match = null;
            foreach (var song in _known)
            {
                if (EndsWith(song)) { if (match == null || song.NoteCount > match.NoteCount) match = song; }
            }
            if (match != null)
            {
                _history.Clear();
                SongRecognised?.Invoke(match);
            }
            return match;
        }

        /// <summary>How many notes at the end of the phrase are a correct start of <paramref name="song"/> (for UI hints).</summary>
        public int PrefixProgress(Song song)
        {
            int best = 0;
            int n = _history.Count;
            for (int len = Math.Min(n, song.NoteCount - 1); len >= 1; len--)
            {
                bool ok = true;
                for (int i = 0; i < len; i++)
                {
                    if (_history[n - len + i].note != song.Note(i)) { ok = false; break; }
                }
                if (ok) { best = len; break; }
            }
            return best;
        }

        private bool EndsWith(Song song)
        {
            int len = song.NoteCount;
            int n = _history.Count;
            if (n < len) return false;
            for (int i = 0; i < len; i++)
                if (_history[n - len + i].note != song.Note(i)) return false;
            return true;
        }
    }

    /// <summary>The songs Asa learns over the story (first draft).</summary>
    public static class StarterSongs
    {
        /// <summary>Taught by the vision in Act 1; restores a silenced creature when answered.</summary>
        public static readonly Song SongOfBreath = Song.FromNotation("breath", "Song of Breath", SongEffect.TurnWind, 96f, "GAC-CAG");
        public static readonly Song SongOfRoots = Song.FromNotation("roots", "Song of Roots", SongEffect.Growth, 84f, "ACT-TCA");
        public static readonly Song SongOfStillWaters = Song.FromNotation("still", "Song of Still Waters", SongEffect.Calm, 72f, "CCG-GTA");
        public static readonly Song SongOfMorning = Song.FromNotation("morning", "Song of Morning", SongEffect.Awaken, 108f, "TAG-GAT");
        public static readonly Song SongOfSeeing = Song.FromNotation("seeing", "Song of Seeing", SongEffect.Reveal, 90f, "ATC-GCA");
        public static readonly Song SongOfMending = Song.FromNotation("mending", "Song of Mending", SongEffect.Heal, 80f, "GGA-ATC");

        public static IEnumerable<Song> All()
        {
            yield return SongOfBreath;
            yield return SongOfRoots;
            yield return SongOfStillWaters;
            yield return SongOfMorning;
            yield return SongOfSeeing;
            yield return SongOfMending;
        }
    }
}
