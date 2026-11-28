using System;

namespace GodsRhythm.Core.Locomotion
{
    /// <summary>
    /// All movement tuning in SI units (metres, seconds).
    /// Defaults start from the measured reference baseline in
    /// docs/reference/wind-waker/10-player-locomotion.md (converted from 30 fps, 1 unit = 1 cm),
    /// then adjusted where noted ("GR:") for God's Rhythm's own feel and modern PC controls.
    /// </summary>
    [Serializable]
    public class LocomotionTuning
    {
        // --- Ground running ---
        /// <summary>Top run speed. Ref: 17 u/f = 5.1 m/s.</summary>
        public float RunSpeed = 5.1f;
        /// <summary>Acceleration toward target speed. Ref: +3.5 u/f per frame = 31.5 m/s^2 (0 to top in ~0.17 s).</summary>
        public float RunAcceleration = 31.5f;
        /// <summary>Deceleration when the stick is released. Ref: stop from top speed in ~0.27 s with ~0.5 m slide.</summary>
        public float RunDeceleration = 19f;
        /// <summary>Stick magnitude needed to start moving from a standstill. Ref: 0.5. GR: lowered for keyboard-free analog comfort.</summary>
        public float StartThreshold = 0.3f;
        /// <summary>Exponent of the analog stick curve. Ref: quadratic (half tilt = 25% speed).</summary>
        public float StickCurveExponent = 2f;
        /// <summary>Max heading turn rate at full stick while running. Ref: 16.5 deg/frame = 495 deg/s.</summary>
        public float RunTurnRateDeg = 495f;
        /// <summary>Heading turn rate when (nearly) stopped. Ref: 180 deg in 5 frames = 1080 deg/s.</summary>
        public float IdleTurnRateDeg = 1080f;

        // --- Skid (reversing the stick at speed) ---
        /// <summary>Speed fraction above which a hard reverse causes a skid. Ref: 60% of run speed.</summary>
        public float SkidSpeedFraction = 0.6f;
        /// <summary>Angle between input and heading that counts as a reverse.</summary>
        public float SkidAngleDeg = 135f;
        /// <summary>Skid duration. Ref: ~18 frames = 0.6 s. GR: shortened to 0.35 s so PC play stays snappy.</summary>
        public float SkidDuration = 0.35f;
        /// <summary>Speed when running restarts after a skid. Ref: 8.5 u/f = 2.55 m/s.</summary>
        public float SkidExitSpeed = 2.55f;

        // --- Gravity / air ---
        /// <summary>Gravity. Ref: -2.5 u/f^2 = 22.5 m/s^2 (snappy, heavier than real 9.81).</summary>
        public float Gravity = 22.5f;
        /// <summary>Terminal fall speed. Ref: 175 u/f (effectively uncapped). GR: capped at 40 m/s for camera readability.</summary>
        public float TerminalFallSpeed = 40f;
        /// <summary>GR: manual jump (reference has no jump button). Apex height in metres.</summary>
        public float JumpApexHeight = 1.15f;
        /// <summary>GR: gravity multiplier while rising and jump is released early (variable jump height).</summary>
        public float JumpReleaseGravityMultiplier = 2.2f;
        /// <summary>GR: air steering acceleration (reference has none on auto-jump; a little control feels modern).</summary>
        public float AirAcceleration = 9f;
        /// <summary>GR: grace period after leaving a ledge where a jump still counts.</summary>
        public float CoyoteTime = 0.1f;

        // --- Auto-jump off ledges while running ---
        /// <summary>Minimum speed for an auto-jump. Ref: 9 u/f = 2.7 m/s.</summary>
        public float AutoJumpMinSpeed = 2.7f;
        /// <summary>Stick magnitude required. Ref: 0.85.</summary>
        public float AutoJumpMinStick = 0.85f;
        /// <summary>Launch speed multiplier. Ref: clamp(speed, 9, 17) * 1.6 at 60.4 degrees.</summary>
        public float AutoJumpLaunchScale = 1.6f;
        public float AutoJumpAngleDeg = 60.4f;

        // --- Landing ---
        /// <summary>Landing recovery before input cancels. Ref: ~3 frames = 0.1 s.</summary>
        public float LandingCancelTime = 0.1f;
        /// <summary>Fall height (m) that causes a stun landing unless rolling. Ref: 10 m.</summary>
        public float StunFallHeight = 10f;
        /// <summary>Fall height (m) that deals damage. Ref: 20 m.</summary>
        public float DamageFallHeight = 20f;
        /// <summary>Fall height (m) that deals heavy damage. Ref: 60 m.</summary>
        public float HeavyDamageFallHeight = 60f;
        public float StunDuration = 0.8f;

        // --- Roll ---
        /// <summary>Roll speed = speed * scale + bias, clamped. Ref: 1.5x + 0.5 u/f, clamp 5..26 u/f (1.5..7.8 m/s).</summary>
        public float RollSpeedScale = 1.5f;
        public float RollSpeedBias = 0.15f;
        public float RollMinSpeed = 1.5f;
        public float RollMaxSpeed = 7.8f;
        /// <summary>Roll duration. Ref: 17.3 frames = 0.58 s.</summary>
        public float RollDuration = 0.58f;
        /// <summary>Time into the roll after which a new action may cancel it. Ref: 15.5 frames = 0.52 s.</summary>
        public float RollCancelTime = 0.45f;
        /// <summary>Speed at or above which rolling into a wall makes you bonk. Ref: 10 u/f = 3 m/s.</summary>
        public float RollBonkSpeed = 3f;

        // --- Targeted (lock-on) hops ---
        /// <summary>Side hop. Ref: 30 u/f at 34 deg with gravity 2.4 u/f^2 -> ~3.5 m in 0.47 s.</summary>
        public float SideHopHorizontalSpeed = 7.46f;
        public float SideHopVerticalSpeed = 5.03f;
        public float SideHopGravity = 21.6f;
        /// <summary>Backflip. Ref: 22.5 u/f back, 19 u/f up, gravity 3 u/f^2 -> ~2.7 m in 0.4 s.</summary>
        public float BackflipHorizontalSpeed = 6.75f;
        public float BackflipVerticalSpeed = 5.7f;
        public float BackflipGravity = 27f;
        /// <summary>Strafe speed while locked on. Ref: 12 u/f = 3.6 m/s.</summary>
        public float StrafeSpeed = 3.6f;

        // --- Ledges (heights in metres above the player's feet). Ref: section 7 ---
        public float StepHeight = 0.27f;
        public float HopUpMaxHeight = 0.75f;
        public float PullUpMaxHeight = 1.1f;
        public float JumpGrabMaxHeight = 1.7f;

        // --- Input buffering (GR: the reference has none for movement) ---
        /// <summary>How long a jump/roll/attack press is remembered if it can't be used yet.</summary>
        public float InputBufferTime = 0.15f;

        // --- Swimming ---
        /// <summary>Ref: 18 u/f = 5.4 m/s nominal, pulsing 60-100% with strokes.</summary>
        public float SwimSpeed = 5.4f;
        public float SwimStrokePeriod = 0.8f;
        public float SwimPulseMin = 0.6f;
        /// <summary>Ref: 900 frames = 30 s of air in deep water.</summary>
        public float SwimAirSeconds = 30f;

        // --- Crouch / crawl (GR) ---
        /// <summary>Crouch-walk top speed (a slow shuffle; full stick = this speed).</summary>
        public float CrouchSpeed = 1.5f;
        /// <summary>Heading turn rate while crouched.</summary>
        public float CrouchTurnRateDeg = 540f;
        /// <summary>Collision capsule height while crouched (standing is the CharacterController's own height).</summary>
        public float CrouchHeight = 0.72f;

        // --- Ladders (GR) ---
        /// <summary>Distance between rungs; each climb step moves one rung.</summary>
        public float LadderRungSpacing = 0.3f;
        /// <summary>Time for one rung step (the climbing rhythm).</summary>
        public float LadderRungTime = 0.2f;
        /// <summary>Distance from the ladder plane to the climber's centre.</summary>
        public float LadderStandOff = 0.36f;

        // --- Ledge hang (GR) ---
        /// <summary>How far the feet hang below the ledge top while hanging.</summary>
        public float HangDepth = 1.2f;
        /// <summary>Walking (not running) off an edge with at least this drop below grabs the edge instead of falling.</summary>
        public float HangMinDrop = 1.9f;
        /// <summary>In the air, a ledge top this far above the feet (min..max) can be grabbed. The max is kept below
        /// what a jump reaches for the "too high" 2.6 m block, so that one stays out of reach.</summary>
        public float HangGrabMinAbove = 0.9f;
        public float HangGrabMaxAbove = 1.4f;
        /// <summary>Sideways shimmy speed while hanging.</summary>
        public float ShimmySpeed = 1.3f;
        /// <summary>After letting go, no new grab for this long.</summary>
        public float HangRegrabDelay = 0.45f;

        /// <summary>Upward speed needed to reach <see cref="JumpApexHeight"/>.</summary>
        public float JumpLaunchSpeed => (float)Math.Sqrt(2f * Gravity * JumpApexHeight);
    }
}
