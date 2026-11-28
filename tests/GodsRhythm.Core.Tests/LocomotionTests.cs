using GodsRhythm.Core;
using GodsRhythm.Core.Locomotion;
using NUnit.Framework;

namespace GodsRhythm.Core.Tests
{
    /// <summary>
    /// Simulates the motor on flat ground at 60 Hz and checks that the feel numbers
    /// land near the measured reference baseline (docs/reference/wind-waker/10-player-locomotion.md).
    /// </summary>
    public class LocomotionTests
    {
        private const float Dt = 1f / 60f;

        private sealed class FlatWorld
        {
            public float X, Y, Z;
            public float GroundHeight;
            public float? DropAtZ;   // ground ends at this Z (falls to GroundHeight - DropDepth)
            public float DropDepth = 0f;
            public float? WallAtZ;   // wall face at this Z
            public float WallTop;

            public float GroundAt(float z) => DropAtZ.HasValue && z > DropAtZ.Value ? GroundHeight - DropDepth : GroundHeight;

            public EnvironmentProbe Probe(PlayerMotor m)
            {
                float g = GroundAt(Z);
                bool grounded = Y <= g + 0.001f;
                var fwd = Float2.FromHeading(m.Heading);
                bool wallAhead = WallAtZ.HasValue && fwd.Y > 0.5f && WallAtZ.Value - Z < 0.4f && Z < WallAtZ.Value;
                return new EnvironmentProbe
                {
                    Grounded = grounded,
                    FeetHeight = Y,
                    WallAhead = wallAhead,
                    LedgeTopAbove = WallTop - Y,
                    LedgeHasRoom = true,
                    DropAhead = DropAtZ.HasValue && DropAtZ.Value - Z < 0.4f,
                };
            }

            public void Apply(MotorOutput o, float dt)
            {
                X += o.VelocityX * dt;
                Z += o.VelocityZ * dt;
                if (WallAtZ.HasValue && Z > WallAtZ.Value - 0.3f && Y < WallTop) Z = WallAtZ.Value - 0.3f;
                Y += o.VelocityY * dt;
                float g = GroundAt(Z);
                if (Y < g) Y = g;
            }
        }

        private static LocomotionInput Stick(float x, float y) => new LocomotionInput { Move = new Float2(x, y) };

        private static (PlayerMotor m, FlatWorld w) Make()
        {
            var m = new PlayerMotor();
            var w = new FlatWorld();
            return (m, w);
        }

        private static void Run(PlayerMotor m, FlatWorld w, LocomotionInput input, float seconds)
        {
            int steps = (int)System.Math.Round(seconds / Dt);
            for (int i = 0; i < steps; i++) w.Apply(m.Step(Dt, input, w.Probe(m)), Dt);
        }

        [Test]
        public void ReachesTopSpeedQuickly()
        {
            var (m, w) = Make();
            float t = 0f;
            while (m.Speed < m.Tuning.RunSpeed - 1e-3f && t < 2f)
            {
                w.Apply(m.Step(Dt, Stick(0, 1), w.Probe(m)), Dt);
                t += Dt;
            }
            Assert.That(m.Speed, Is.EqualTo(5.1f).Within(0.01f));
            Assert.That(t, Is.InRange(0.12f, 0.22f), "Reference: 0 to top speed in ~0.17 s");
        }

        [Test]
        public void StopsWithShortSlide()
        {
            var (m, w) = Make();
            Run(m, w, Stick(0, 1), 1f);
            float z0 = w.Z;
            float t = 0f;
            while (m.Speed > 0f && t < 2f) { w.Apply(m.Step(Dt, Stick(0, 0), w.Probe(m)), Dt); t += Dt; }
            Assert.That(t, Is.InRange(0.2f, 0.33f), "Reference: ~0.27 s to stop");
            Assert.That(w.Z - z0, Is.InRange(0.4f, 0.85f), "Reference: ~0.5 m slide");
        }

        [Test]
        public void HalfTiltGivesQuarterSpeed()
        {
            var (m, w) = Make();
            Run(m, w, Stick(0, 0.5f), 1f);
            Assert.That(m.Speed, Is.EqualTo(5.1f * 0.25f).Within(0.02f));
        }

        [Test]
        public void TinyTiltFromRestDoesNotMove()
        {
            var (m, w) = Make();
            Run(m, w, Stick(0, 0.2f), 0.5f);
            Assert.That(m.Speed, Is.EqualTo(0f));
        }

        [Test]
        public void RollCoversAboutFourAndAHalfMetres()
        {
            var (m, w) = Make();
            Run(m, w, Stick(0, 1), 1f);
            float z0 = w.Z;
            var press = Stick(0, 1); press.RollPressed = true;
            w.Apply(m.Step(Dt, press, w.Probe(m)), Dt);
            Assert.That(m.State, Is.EqualTo(MoveState.Roll));
            float t = Dt;
            while (m.State == MoveState.Roll && t < 2f) { w.Apply(m.Step(Dt, Stick(0, 1), w.Probe(m)), Dt); t += Dt; }
            Assert.That(t, Is.EqualTo(0.58f).Within(0.04f), "Reference roll: 0.58 s");
            Assert.That(w.Z - z0, Is.InRange(4.0f, 4.8f), "Reference roll: ~4.5 m from a full run");
        }

        [Test]
        public void ManualJumpReachesApexHeight()
        {
            var (m, w) = Make();
            var press = Stick(0, 0); press.JumpPressed = true; press.JumpHeld = true;
            var hold = Stick(0, 0); hold.JumpHeld = true;
            w.Apply(m.Step(Dt, press, w.Probe(m)), Dt);
            float peak = 0f;
            for (int i = 0; i < 120 && m.State == MoveState.Air; i++)
            {
                w.Apply(m.Step(Dt, hold, w.Probe(m)), Dt);
                peak = System.Math.Max(peak, w.Y);
            }
            Assert.That(peak, Is.EqualTo(m.Tuning.JumpApexHeight).Within(0.1f));
        }

        [Test]
        public void ReleasingJumpEarlyGivesLowerHop()
        {
            var (m, w) = Make();
            var press = Stick(0, 0); press.JumpPressed = true; press.JumpHeld = true;
            w.Apply(m.Step(Dt, press, w.Probe(m)), Dt);
            float peak = 0f;
            for (int i = 0; i < 120 && m.State == MoveState.Air; i++)
            {
                w.Apply(m.Step(Dt, Stick(0, 0), w.Probe(m)), Dt);
                peak = System.Math.Max(peak, w.Y);
            }
            Assert.That(peak, Is.LessThan(m.Tuning.JumpApexHeight * 0.75f));
        }

        [Test]
        public void JumpPressedJustBeforeLandingIsBuffered()
        {
            var (m, w) = Make();
            m.ApplyKnockback(Float2.Zero, 3f);
            w.Y = 0.01f;
            // Fall until just above the ground, press jump, then land.
            bool pressed = false;
            for (int i = 0; i < 120; i++)
            {
                var input = Stick(0, 0);
                if (!pressed && m.VerticalVelocity < 0f && w.Y < 0.3f) { input.JumpPressed = true; input.JumpHeld = true; pressed = true; }
                else input.JumpHeld = pressed;
                w.Apply(m.Step(Dt, input, w.Probe(m)), Dt);
                if (pressed && m.State == MoveState.Air && m.VerticalVelocity > 1f && i > 5) { Assert.Pass(); }
            }
            Assert.Fail("Buffered jump never fired after landing");
        }

        [Test]
        public void RunningOffLedgeAutoJumps()
        {
            var (m, w) = Make();
            w.DropAtZ = 6f; w.DropDepth = 3f;
            int jumps = 0;
            m.Jumped += () => jumps++;
            float peakAboveStart = 0f;
            for (int i = 0; i < 240; i++)
            {
                w.Apply(m.Step(Dt, Stick(0, 1), w.Probe(m)), Dt);
                if (w.Z > 6f) peakAboveStart = System.Math.Max(peakAboveStart, w.Y);
            }
            Assert.That(jumps, Is.EqualTo(1));
            Assert.That(peakAboveStart, Is.InRange(0.9f, 1.3f), "Reference: ~1.1 m apex from a full run");
        }

        [Test]
        public void WalkingSlowlyOffLedgeJustDrops()
        {
            var (m, w) = Make();
            w.DropAtZ = 1f; w.DropDepth = 2f;
            int jumps = 0;
            m.Jumped += () => jumps++;
            Run(m, w, Stick(0, 0.6f), 3f);
            Assert.That(jumps, Is.EqualTo(0));
        }

        [TestCase(0.2f, LedgeAction.Step)]
        [TestCase(0.5f, LedgeAction.HopUp)]
        [TestCase(0.9f, LedgeAction.PullUp)]
        [TestCase(1.5f, LedgeAction.JumpGrab)]
        [TestCase(2.5f, LedgeAction.None)]
        public void LedgeHeightsClassify(float h, LedgeAction expected)
        {
            Assert.That(PlayerMotor.ClassifyLedge(h, new LocomotionTuning()), Is.EqualTo(expected));
        }

        [Test]
        public void PushingIntoWaistHighLedgeStartsClimb()
        {
            var (m, w) = Make();
            w.WallAtZ = 2f; w.WallTop = 0.9f;
            LedgeAction got = LedgeAction.None;
            m.LedgeStarted += (a, h) => got = a;
            Run(m, w, Stick(0, 1), 1.5f);
            Assert.That(got, Is.EqualTo(LedgeAction.PullUp));
            Assert.That(m.State, Is.EqualTo(MoveState.Climbing));
            m.FinishLedgeAction();
            Assert.That(m.State, Is.EqualTo(MoveState.Grounded));
        }

        [TestCase(5f, FallOutcome.Normal)]
        [TestCase(12f, FallOutcome.Stun)]
        [TestCase(25f, FallOutcome.Damage)]
        [TestCase(70f, FallOutcome.HeavyDamage)]
        public void FallHeightsClassify(float h, FallOutcome expected)
        {
            Assert.That(PlayerMotor.ClassifyFall(h, new LocomotionTuning()), Is.EqualTo(expected));
        }

        [Test]
        public void LockedOnSideHopTravelsAboutThreeAndAHalfMetres()
        {
            var (m, w) = Make();
            var lockOn = new LocomotionInput { LockedOn = true, LockOnDirection = new Float2(0, 1) };
            Run(m, w, lockOn, 0.1f);
            float x0 = w.X;
            var hop = lockOn; hop.Move = new Float2(1, 0); hop.JumpPressed = true;
            w.Apply(m.Step(Dt, hop, w.Probe(m)), Dt);
            Assert.That(m.State, Is.EqualTo(MoveState.SideHop));
            for (int i = 0; i < 120 && m.State == MoveState.SideHop; i++) w.Apply(m.Step(Dt, lockOn, w.Probe(m)), Dt);
            Assert.That(System.Math.Abs(w.X - x0), Is.InRange(3.0f, 4.0f), "Reference side hop: ~3.5 m");
        }

        [Test]
        public void LockedOnBackflipTravelsAboutTwoPointSevenMetres()
        {
            var (m, w) = Make();
            var lockOn = new LocomotionInput { LockedOn = true, LockOnDirection = new Float2(0, 1) };
            Run(m, w, lockOn, 0.1f);
            float z0 = w.Z;
            var flip = lockOn; flip.Move = new Float2(0, -1); flip.JumpPressed = true;
            w.Apply(m.Step(Dt, flip, w.Probe(m)), Dt);
            Assert.That(m.State, Is.EqualTo(MoveState.Backflip));
            for (int i = 0; i < 120 && m.State == MoveState.Backflip; i++) w.Apply(m.Step(Dt, lockOn, w.Probe(m)), Dt);
            Assert.That(z0 - w.Z, Is.InRange(2.3f, 3.1f), "Reference backflip: ~2.7 m");
        }

        [Test]
        public void HardReverseAtSpeedSkids()
        {
            var (m, w) = Make();
            Run(m, w, Stick(0, 1), 1f);
            w.Apply(m.Step(Dt, Stick(0, -1), w.Probe(m)), Dt);
            Assert.That(m.State, Is.EqualTo(MoveState.Skid));
            Run(m, w, Stick(0, -1), 0.5f);
            Assert.That(m.State, Is.EqualTo(MoveState.Grounded));
            Assert.That(Float2.FromHeading(m.Heading).Y, Is.LessThan(-0.9f), "Faces the new direction after the skid");
        }
    }
}
