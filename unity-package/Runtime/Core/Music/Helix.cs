using System;
using System.Collections.Generic;
using System.Text;

namespace GodsRhythm.Core.Music
{
    /// <summary>The four keys of the Helix, one per DNA base.</summary>
    public enum Base : byte { A = 0, T = 1, C = 2, G = 3 }

    public static class Bases
    {
        public static readonly Base[] All = { Base.A, Base.T, Base.C, Base.G };

        /// <summary>DNA base pairing: A pairs with T, C pairs with G.</summary>
        public static Base Complement(this Base b)
        {
            switch (b)
            {
                case Base.A: return Base.T;
                case Base.T: return Base.A;
                case Base.C: return Base.G;
                default: return Base.C;
            }
        }

        /// <summary>
        /// Pitch of each key in Hz. G4, A4, C5, E5 form a bright, consonant set
        /// (any combination sounds pleasant), so free play always sounds musical.
        /// </summary>
        public static float Frequency(this Base b)
        {
            switch (b)
            {
                case Base.G: return 392.00f;
                case Base.A: return 440.00f;
                case Base.C: return 523.25f;
                default: return 659.25f; // T = E5
            }
        }

        /// <summary>Display colour of each key as RGB 0..1 (matches the art direction's colour language).</summary>
        public static (float r, float g, float b) Color(this Base b)
        {
            switch (b)
            {
                case Base.A: return (0.98f, 0.36f, 0.33f); // warm red
                case Base.T: return (0.99f, 0.80f, 0.25f); // gold
                case Base.C: return (0.30f, 0.62f, 0.98f); // sky blue
                default: return (0.36f, 0.86f, 0.45f);     // leaf green
            }
        }

        public static bool TryParse(char c, out Base b)
        {
            switch (char.ToUpperInvariant(c))
            {
                case 'A': b = Base.A; return true;
                case 'T': b = Base.T; return true;
                case 'C': b = Base.C; return true;
                case 'G': b = Base.G; return true;
                default: b = Base.A; return false;
            }
        }
    }

    /// <summary>Three bases read together, like a codon in real DNA. 64 possible codons.</summary>
    public readonly struct Codon : IEquatable<Codon>
    {
        public readonly Base First, Second, Third;

        public Codon(Base first, Base second, Base third) { First = first; Second = second; Third = third; }

        public Base this[int i] => i == 0 ? First : (i == 1 ? Second : Third);

        /// <summary>Unique index 0..63.</summary>
        public int Index => ((int)First << 4) | ((int)Second << 2) | (int)Third;

        public Codon Complement() => new Codon(First.Complement(), Second.Complement(), Third.Complement());

        public static Codon Parse(string s)
        {
            if (s == null || s.Length != 3) throw new FormatException($"Codon must be 3 letters (A/T/C/G): '{s}'");
            if (!Bases.TryParse(s[0], out var a) || !Bases.TryParse(s[1], out var b) || !Bases.TryParse(s[2], out var c))
                throw new FormatException($"Codon has invalid base: '{s}'");
            return new Codon(a, b, c);
        }

        public bool Equals(Codon o) => First == o.First && Second == o.Second && Third == o.Third;
        public override bool Equals(object obj) => obj is Codon o && Equals(o);
        public override int GetHashCode() => Index;
        public override string ToString() => $"{First}{Second}{Third}";
    }

    /// <summary>What a song does when played. The game layer maps these to world effects.</summary>
    public enum SongEffect
    {
        None,
        /// <summary>Turn the wind to the direction the player faces.</summary>
        TurnWind,
        /// <summary>Make nearby song-plants grow into bridges and ladders.</summary>
        Growth,
        /// <summary>Calm storms and rough water nearby.</summary>
        Calm,
        /// <summary>Wake sleeping guardians and statues.</summary>
        Awaken,
        /// <summary>Reveal hidden paths and the true songs of creatures.</summary>
        Reveal,
        /// <summary>Restore health.</summary>
        Heal,
        /// <summary>Restore a silenced creature or place (used with listening/answering).</summary>
        Restore,
    }

    /// <summary>A named melody made of codons.</summary>
    public sealed class Song
    {
        public string Id { get; }
        public string DisplayName { get; }
        public SongEffect Effect { get; }
        public IReadOnlyList<Codon> Codons { get; }
        /// <summary>Beats per minute the song is meant to be played at.</summary>
        public float Bpm { get; }

        public Song(string id, string displayName, SongEffect effect, float bpm, params Codon[] codons)
        {
            if (codons == null || codons.Length == 0) throw new ArgumentException("A song needs at least one codon.");
            Id = id; DisplayName = displayName; Effect = effect; Bpm = bpm; Codons = codons;
        }

        /// <summary>Create from a string such as "GAC-TTA" (dashes and spaces ignored).</summary>
        public static Song FromNotation(string id, string displayName, SongEffect effect, float bpm, string notation)
        {
            var clean = new StringBuilder();
            foreach (char c in notation) if (!char.IsWhiteSpace(c) && c != '-') clean.Append(c);
            if (clean.Length % 3 != 0) throw new FormatException($"Song '{id}' length must be a multiple of 3: {notation}");
            var codons = new Codon[clean.Length / 3];
            for (int i = 0; i < codons.Length; i++) codons[i] = Codon.Parse(clean.ToString(i * 3, 3));
            return new Song(id, displayName, effect, bpm, codons);
        }

        public int NoteCount => Codons.Count * 3;

        public Base Note(int i) => Codons[i / 3][i % 3];

        /// <summary>The complementary strand (A-T, C-G swapped), used for "answer" puzzles.</summary>
        public Song ComplementSong(string id) =>
            new Song(id, DisplayName + " (answer)", SongEffect.Restore, Bpm, MapCodons(c => c.Complement()));

        private Codon[] MapCodons(Func<Codon, Codon> f)
        {
            var arr = new Codon[Codons.Count];
            for (int i = 0; i < arr.Length; i++) arr[i] = f(Codons[i]);
            return arr;
        }

        public string Notation
        {
            get
            {
                var sb = new StringBuilder();
                for (int i = 0; i < Codons.Count; i++)
                {
                    if (i > 0) sb.Append('-');
                    sb.Append(Codons[i]);
                }
                return sb.ToString();
            }
        }

        public override string ToString() => $"{DisplayName} [{Notation}]";
    }
}
