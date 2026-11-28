using System.Linq;
using GodsRhythm.Core;
using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Music;
using GodsRhythm.Core.Ocean;
using GodsRhythm.Core.Sailing;
using GodsRhythm.Core.World;
using NUnit.Framework;

namespace GodsRhythm.Core.Tests
{
    public class MusicTests
    {
        [Test]
        public void ComplementPairsBases()
        {
            Assert.That(Base.A.Complement(), Is.EqualTo(Base.T));
            Assert.That(Base.T.Complement(), Is.EqualTo(Base.A));
            Assert.That(Base.C.Complement(), Is.EqualTo(Base.G));
            Assert.That(Base.G.Complement(), Is.EqualTo(Base.C));
            Assert.That(Codon.Parse("GAC").Complement().ToString(), Is.EqualTo("CTG"));
        }

        [Test]
        public void CodonIndicesAreUnique()
        {
            var all = from a in Bases.All from b in Bases.All from c in Bases.All select new Codon(a, b, c).Index;
            Assert.That(all.Distinct().Count(), Is.EqualTo(64));
        }

        [Test]
        public void SongParsesNotation()
        {
            var s = Song.FromNotation("x", "X", SongEffect.None, 90, "GAC-CAG");
            Assert.That(s.NoteCount, Is.EqualTo(6));
            Assert.That(s.Notation, Is.EqualTo("GAC-CAG"));
            Assert.That(s.Note(3), Is.EqualTo(Base.C));
        }

        [Test]
        public void BadNotationThrows()
        {
            Assert.Throws<System.FormatException>(() => Song.FromNotation("x", "X", SongEffect.None, 90, "GA"));
            Assert.Throws<System.FormatException>(() => Song.FromNotation("x", "X", SongEffect.None, 90, "GAX"));
        }

        [Test]
        public void SongBookRecognisesSongAfterNoise()
        {
            var book = new SongBook();
            book.Learn(StarterSongs.SongOfBreath);
            Song got = null;
            book.SongRecognised += s => got = s;
            double t = 0;
            foreach (var b in new[] { Base.T, Base.T }) book.Play(b, t += 0.3);
            foreach (char c in "GACCAG") { Bases.TryParse(c, out var b); book.Play(b, t += 0.3); }
            Assert.That(got, Is.SameAs(StarterSongs.SongOfBreath));
        }

        [Test]
        public void LongPauseResetsPhrase()
        {
            var book = new SongBook();
            book.Learn(StarterSongs.SongOfBreath);
            double t = 0;
            foreach (char c in "GAC") { Bases.TryParse(c, out var b); book.Play(b, t += 0.3); }
            t += 5.0;
            Song got = null;
            foreach (char c in "CAG") { Bases.TryParse(c, out var b); got = book.Play(b, t += 0.3) ?? got; }
            Assert.That(got, Is.Null);
        }

        [Test]
        public void StarterSongsAreDistinctAndNoneIsASuffixOfAnother()
        {
            var songs = StarterSongs.All().ToList();
            Assert.That(songs.Select(s => s.Notation).Distinct().Count(), Is.EqualTo(songs.Count));
            foreach (var a in songs)
                foreach (var b in songs)
                    if (a != b) Assert.That(b.Notation.Replace("-", "").EndsWith(a.Notation.Replace("-", "")), Is.False, $"{a} is a suffix of {b}");
        }

        [Test]
        public void PrefixProgressCountsCorrectStart()
        {
            var book = new SongBook();
            book.Learn(StarterSongs.SongOfRoots); // ACT-TCA
            book.Play(Base.A, 0.1); book.Play(Base.C, 0.2);
            Assert.That(book.PrefixProgress(StarterSongs.SongOfRoots), Is.EqualTo(2));
        }

        [Test]
        public void BeatClockGradesTiming()
        {
            var clock = new BeatClock(120f); // 0.5 s per beat
            Assert.That(BeatJudge.Grade(clock, 1.0), Is.EqualTo(BeatGrade.Perfect));
            Assert.That(BeatJudge.Grade(clock, 1.07), Is.EqualTo(BeatGrade.Great));
            Assert.That(BeatJudge.Grade(clock, 0.88), Is.EqualTo(BeatGrade.Good));
            Assert.That(BeatJudge.Grade(clock, 1.25), Is.EqualTo(BeatGrade.Miss));
        }

        [Test]
        public void TempoChangeKeepsBeatContinuous()
        {
            var clock = new BeatClock(120f);
            double before = clock.BeatAt(3.0);
            clock.SetBpm(90f, 3.0);
            Assert.That(clock.BeatAt(3.0), Is.EqualTo(before).Within(1e-9));
        }
    }

    public class SailingTests
    {
        [TestCase(0f, 1f)]
        [TestCase(90f, 0.75f)]
        [TestCase(135f, 0.30f)]
        [TestCase(150f, 0f)]
        [TestCase(-90f, 0.75f)]
        public void AngleFactorMatchesReferenceTable(float deg, float expected)
        {
            Assert.That(SailModel.AngleFactor(deg * GMath.Deg2Rad), Is.EqualTo(expected).Within(0.001f));
        }

        [Test]
        public void TailwindReachesTopSpeed()
        {
            var b = new SailModel();
            b.SetWind(0f, 1f, instant: true);
            b.RaiseSail();
            for (int i = 0; i < 60 * 10; i++) b.Step(1f / 60f, 0f);
            Assert.That(b.Speed, Is.EqualTo(16.5f).Within(0.05f));
        }

        [Test]
        public void RaisingSailSurgesAboveTarget()
        {
            var b = new SailModel();
            b.SetWind(0f, 1f, instant: true);
            b.RaiseSail();
            float peak = 0f;
            for (int i = 0; i < 60; i++) { b.Step(1f / 60f, 0f); peak = System.Math.Max(peak, b.Speed); }
            Assert.That(peak, Is.GreaterThan(16.5f * 1.2f));
        }

        [Test]
        public void HeadwindStopsTheBoat()
        {
            var b = new SailModel();
            b.SetWind(GMath.Pi, 1f, instant: true);
            b.RaiseSail();
            for (int i = 0; i < 600; i++) b.Step(1f / 60f, 0f);
            Assert.That(b.Speed, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void TurnsFasterWhenSlow()
        {
            var b = new SailModel();
            Assert.That(b.CurrentTurnRateDeg, Is.EqualTo(76f).Within(0.01f));
            b.SetWind(0f, 1f, instant: true);
            b.RaiseSail();
            for (int i = 0; i < 600; i++) b.Step(1f / 60f, 0f);
            Assert.That(b.CurrentTurnRateDeg, Is.EqualTo(21f).Within(1f));
        }

        [Test]
        public void HopNeedsSpeedThenLandsWithAgility()
        {
            var b = new SailModel();
            b.SetWind(0f, 1f, instant: true);
            Assert.That(b.TryHop(), Is.False);
            b.RaiseSail();
            for (int i = 0; i < 300; i++) b.Step(1f / 60f, 0f);
            Assert.That(b.TryHop(), Is.True);
            bool splashed = false;
            b.Splashed += () => splashed = true;
            for (int i = 0; i < 120; i++) b.Step(1f / 60f, 0f);
            Assert.That(splashed, Is.True);
            Assert.That(b.Airborne, Is.False);
        }
    }

    public class OceanTests
    {
        [Test]
        public void FlatSeaWhenNoWaves()
        {
            var w = new GerstnerWaves();
            Assert.That(w.HeightAt(12f, -7f, 3f), Is.EqualTo(0f));
        }

        [Test]
        public void HeightAtInvertsHorizontalDisplacement()
        {
            var w = GerstnerWaves.CreateDefault();
            const float t = 4.2f;
            // Displace a rest point, then ask for the height where it ended up.
            float rx = 13f, rz = -21f;
            w.Displace(rx, rz, t, out float dx, out float dy, out float dz);
            float h = w.HeightAt(rx + dx, rz + dz, t, 0f, 8);
            Assert.That(h, Is.EqualTo(dy).Within(0.01f));
        }

        [Test]
        public void WavesStayWithinAmplitudeSum()
        {
            var w = GerstnerWaves.CreateDefault();
            float sum = w.Waves.Sum(x => x.Amplitude);
            for (int i = 0; i < 200; i++)
            {
                float h = w.HeightAt(i * 1.7f, i * -0.9f, i * 0.13f);
                Assert.That(System.Math.Abs(h), Is.LessThanOrEqualTo(sum + 1e-3f));
            }
        }

        [Test]
        public void DeepWaterPeriodIsSensible()
        {
            // A 38 m swell has a ~4.9 s period in deep water.
            Assert.That(GerstnerWaves.Period(38f), Is.EqualTo(4.93f).Within(0.05f));
        }
    }

    public class CombatTests
    {
        [Test]
        public void HealthUsesQuarterHearts()
        {
            var h = new Health(3);
            Assert.That(h.MaxQuarters, Is.EqualTo(12));
            Assert.That(h.Damage(1, 1.5f), Is.True);
            Assert.That(h.Damage(1, 1.5f), Is.False, "invincible right after a hit");
            h.Tick(2f);
            Assert.That(h.Damage(11, 0f), Is.True);
            Assert.That(h.IsDead, Is.True);
        }

        [Test]
        public void ComboChainsBufferedPressesIntoFinisher()
        {
            var c = new ComboChain();
            var kinds = new System.Collections.Generic.List<SwingKind>();
            c.SwingStarted += s => kinds.Add(s.Kind);
            double t = 0;
            c.PressAttack(t);
            for (int i = 0; i < 60 * 3; i++)
            {
                if (i % 10 == 5) c.PressAttack(t); // mash
                c.Tick(1f / 60f);
                t += 1f / 60f;
            }
            Assert.That(kinds.Take(4), Is.EqualTo(new[] { SwingKind.Basic, SwingKind.Basic, SwingKind.Basic, SwingKind.Finisher }));
        }

        [Test]
        public void OnBeatSwingDealsBonusDamage()
        {
            var clock = new BeatClock(120f);
            var c = new ComboChain();
            c.PressAttack(1.0, clock);
            Assert.That(c.Current.Grade, Is.EqualTo(BeatGrade.Perfect));
            Assert.That(c.Current.Damage, Is.EqualTo(2));
            var c2 = new ComboChain();
            c2.PressAttack(1.25, clock);
            Assert.That(c2.Current.Damage, Is.EqualTo(1));
        }

        [Test]
        public void HitStopMatchesReferenceFrames()
        {
            var c = new ComboChain();
            Assert.That(c.Tuning.HitStopNormal, Is.EqualTo(1f / 30f).Within(1e-6f));
            Assert.That(c.HitStopFor(new SwingInfo(4, SwingKind.Finisher, 2, BeatGrade.Miss), false), Is.EqualTo(4f / 30f).Within(1e-6f));
            Assert.That(c.HitStopFor(new SwingInfo(1, SwingKind.Basic, 1, BeatGrade.Miss), true), Is.EqualTo(6f / 30f).Within(1e-6f));
        }

        [Test]
        public void ParryWindowWidensOnBeat()
        {
            var t = new CombatTuning();
            var w = new ParryWindow(0.5f, 0.8f);
            Assert.That(w.Accepts(0.4f, t, onBeat: false), Is.False);
            Assert.That(w.Accepts(0.4f, t, onBeat: true), Is.True);
            Assert.That(w.PromptVisible(0.46f, t), Is.True);
        }
    }

    public class WorldTests
    {
        [Test]
        public void RestorationEasesInAndFires()
        {
            var p = new SongOfPlace("home", 0f);
            bool restored = false;
            p.FullyRestored += _ => restored = true;
            p.RestoreBy(1f);
            for (int i = 0; i < 60 * 6; i++) p.Tick(1f / 60f);
            Assert.That(p.Current, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(restored, Is.True);
            Assert.That(p.Silence, Is.EqualTo(0f).Within(1e-3f));
        }
    }
}
