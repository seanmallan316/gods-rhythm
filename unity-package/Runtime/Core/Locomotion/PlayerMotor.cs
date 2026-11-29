using System;

namespace GodsRhythm.Core.Locomotion
{
    public enum MoveState
    {
        Grounded,
        Skid,
        Roll,
        Air,
        Landing,
        Stunned,
        SideHop,
        Backflip,
        Climbing,
        Swimming,
    }

    public enum LedgeAction { None, Step, HopUp, PullUp, JumpGrab }

    public enum FallOutcome { Normal, Stun, Damage, HeavyDamage }

    /// <summary>Per-step player intent, already converted to world space by the camera.</summary>
    public struct LocomotionInput
    {
        /// <summary>Desired move direction in the world horizontal plane, magnitude 0..1 (analog).</summary>
        public Float2 Move;
        public bool JumpPressed;
        public bool JumpHeld;
        public bool RollPressed;
        /// <summary>True while locked on to a target (strafing, side hops, backflips).</summary>
        public bool LockedOn;
        /// <summary>World direction from the player to the lock-on target (only used when LockedOn).</summary>
        public Float2 LockOnDirection;
        /// <summary>True while crouched (held, or forced by a low ceiling): slow walk, no jump/roll/vault/auto-jump.</summary>
        public bool Crouch;
    }

    /// <summary>What the engine's collision queries found this step.</summary>
    public struct EnvironmentProbe
    {
        public bool Grounded;
        public bool InDeepWater;
        /// <summary>World height of the player's feet.</summary>
        public float FeetHeight;
        /// <summary>True if the ground ends just ahead (a drop deeper than a step).</summary>
        public bool DropAhead;
        /// <summary>True if a wall is directly ahead in the facing direction.</summary>
        public bool WallAhead;
        /// <summary>Height of the top of the obstacle ahead above the feet (only meaningful if WallAhead).</summary>
        public float LedgeTopAbove;
        /// <summary>True if there is room to stand on top of the obstacle ahead.</summary>
        public bool LedgeHasRoom;
    }

    public struct MotorOutput
    {
        /// <summary>Velocity to apply this step: X/Z horizontal, Y vertical (m/s).</summary>
        public float VelocityX, VelocityY, VelocityZ;
        /// <summary>Facing heading in radians (0 = +Z, clockwise positive).</summary>
        public float Heading;
    }

    /// <summary>
    /// Engine-independent player movement model. The engine layer gathers input and
    /// collision probes, calls <see cref="Step"/> on a fixed timestep, applies the
    /// returned velocity with its own collision, and feeds the results back next step.
    /// </summary>
    public sealed class PlayerMotor
    {
        public LocomotionTuning Tuning { get; }

        public MoveState State { get; private set; } = MoveState.Grounded;
        public float Heading { get; private set; }
        /// <summary>Signed forward ground speed along <see cref="Heading"/> (m/s).</summary>
        public float Speed { get; private set; }
        /// <summary>Horizontal velocity used in the air and during hops (m/s).</summary>
        public Float2 AirVelocity { get; private set; }
        public float VerticalVelocity { get; private set; }
        public float StateTime { get; private set; }
        public LedgeAction PendingLedgeAction { get; private set; }
        public float PendingLedgeHeight { get; private set; }
        public float SwimAir { get; private set; }

        public event Action Jumped;
        public event Action Rolled;
        public event Action Bonked;
        public event Action<FallOutcome, float> Landed;
        public event Action<LedgeAction, float> LedgeStarted;
        public event Action Drowned;

        private readonly InputBuffer _jumpBuffer;
        private readonly InputBuffer _rollBuffer;
        private float _coyoteTimer;
        private float _airPeakHeight;
        private bool _jumpRising;
        private bool _rollingInAir;
        private float _currentGravity;

        public PlayerMotor(LocomotionTuning tuning = null)
        {
            Tuning = tuning ?? new LocomotionTuning();
            _jumpBuffer = new InputBuffer(Tuning.InputBufferTime);
            _rollBuffer = new InputBuffer(Tuning.InputBufferTime);
            _currentGravity = Tuning.Gravity;
            SwimAir = Tuning.SwimAirSeconds;
        }

        public void Teleport(float heading)
        {
            Heading = heading;
            Speed = 0f;
            AirVelocity = Float2.Zero;
            VerticalVelocity = 0f;
            SetState(MoveState.Grounded);
        }

        /// <summary>Call when the engine has finished animating a ledge climb.</summary>
        public void FinishLedgeAction()
        {
            PendingLedgeAction = LedgeAction.None;
            Speed = 0f;
            SetState(MoveState.Grounded);
        }

        /// <summary>
        /// The engine takes over (ladder, ledge hang): the motor idles in <see cref="MoveState.Climbing"/>
        /// facing <paramref name="heading"/> until <see cref="ReleaseHold"/> or <see cref="FinishLedgeAction"/>.
        /// </summary>
        public void BeginHold(float heading)
        {
            Heading = heading;
            Speed = 0f;
            AirVelocity = Float2.Zero;
            VerticalVelocity = 0f;
            PendingLedgeAction = LedgeAction.None;
            _jumpBuffer.Clear();
            _rollBuffer.Clear();
            _rollingInAir = false;
            SetState(MoveState.Climbing);
        }

        /// <summary>Turns the facing while held (shimmying round a corner, mounting a ladder).</summary>
        public void SetHeading(float heading) => Heading = heading;

        /// <summary>Lets go of a hold into the air with the given velocity (a drop or a push off).</summary>
        public void ReleaseHold(Float2 horizontal, float up)
        {
            AirVelocity = horizontal;
            VerticalVelocity = up;
            Speed = 0f;
            _airPeakHeight = float.NaN;
            _jumpRising = false;
            _coyoteTimer = 0f;
            _currentGravity = Tuning.Gravity;
            _jumpBuffer.Clear();
            _rollBuffer.Clear();
            SetState(MoveState.Air);
        }

        /// <summary>Knock the player back (for example when hit). Puts them in the air.</summary>
        public void ApplyKnockback(Float2 horizontal, float up)
        {
            AirVelocity = horizontal;
            VerticalVelocity = up;
            _airPeakHeight = float.NaN;
            _currentGravity = Tuning.Gravity;
            SetState(MoveState.Air);
        }

        // ---- GR: hooks for learned moves (Game/Player/AbilityMoves.cs: double jump, glide, air dash, swim dash)

        /// <summary>True in the short window after walking off an edge, where a jump press is still a normal jump.</summary>
        public bool InCoyoteTime => _coyoteTimer > 0f;

        /// <summary>
        /// Overrides the velocity without changing state. In <see cref="MoveState.Air"/> it sets the horizontal and
        /// vertical velocity (<paramref name="rising"/> = a fresh jump whose height the held button controls;
        /// <paramref name="resetFallHeight"/> = fall damage counts only from here). In <see cref="MoveState.Swimming"/>
        /// it sets the horizontal velocity only. Ignored in every other state.
        /// </summary>
        public void SetAirMotion(Float2 horizontal, float vertical, bool rising, bool resetFallHeight)
        {
            if (State == MoveState.Swimming) { AirVelocity = horizontal; return; }
            if (State != MoveState.Air) return;
            AirVelocity = horizontal;
            VerticalVelocity = vertical;
            _jumpRising = rising;
            _coyoteTimer = 0f;
            _currentGravity = Tuning.Gravity;
            if (resetFallHeight) _airPeakHeight = float.NaN;
        }

        public static LedgeAction ClassifyLedge(float heightAboveFeet, LocomotionTuning t)
        {
            if (heightAboveFeet <= 0f) return LedgeAction.None;
            if (heightAboveFeet <= t.StepHeight) return LedgeAction.Step;
            if (heightAboveFeet <= t.HopUpMaxHeight) return LedgeAction.HopUp;
            if (heightAboveFeet <= t.PullUpMaxHeight) return LedgeAction.PullUp;
            if (heightAboveFeet <= t.JumpGrabMaxHeight) return LedgeAction.JumpGrab;
            return LedgeAction.None;
        }

        public static FallOutcome ClassifyFall(float fallHeight, LocomotionTuning t)
        {
            if (fallHeight >= t.HeavyDamageFallHeight) return FallOutcome.HeavyDamage;
            if (fallHeight >= t.DamageFallHeight) return FallOutcome.Damage;
            if (fallHeight >= t.StunFallHeight) return FallOutcome.Stun;
            return FallOutcome.Normal;
        }

        /// <summary>Applies the analog curve: magnitude^exponent, with a start threshold from rest.</summary>
        public float CurvedStick(float magnitude, bool fromRest)
        {
            magnitude = GMath.Clamp01(magnitude);
            if (fromRest && magnitude < Tuning.StartThreshold) return 0f;
            return (float)Math.Pow(magnitude, Tuning.StickCurveExponent);
        }

        public MotorOutput Step(float dt, LocomotionInput input, EnvironmentProbe probe)
        {
            if (dt <= 0f) return Output();

            if (input.JumpPressed) _jumpBuffer.Press();
            if (input.RollPressed) _rollBuffer.Press();
            _jumpBuffer.Tick(dt);
            _rollBuffer.Tick(dt);
            StateTime += dt;

            bool strafing = input.LockedOn && !input.Crouch && State == MoveState.Grounded;
            if (strafing && !_strafing) AirVelocity = Float2.FromHeading(Heading) * Speed;
            if (!strafing && _strafing && State == MoveState.Grounded) Speed = Math.Max(0f, Float2.Dot(AirVelocity, Float2.FromHeading(Heading)));
            _strafing = strafing;

            if (probe.InDeepWater && State != MoveState.Swimming && State != MoveState.Climbing)
            {
                EnterSwim();
            }

            switch (State)
            {
                case MoveState.Grounded: StepGrounded(dt, input, probe); break;
                case MoveState.Skid: StepSkid(dt, input, probe); break;
                case MoveState.Roll: StepRoll(dt, input, probe); break;
                case MoveState.Air: StepAir(dt, input, probe); break;
                case MoveState.Landing: StepLanding(dt, input, probe); break;
                case MoveState.Stunned: StepStunned(dt, probe); break;
                case MoveState.SideHop:
                case MoveState.Backflip: StepHop(dt, probe); break;
                case MoveState.Climbing: break; // engine animates; FinishLedgeAction ends it
                case MoveState.Swimming: StepSwim(dt, input, probe); break;
            }

            return Output();
        }

        // ------------------------------------------------------------------ states

        private void StepGrounded(float dt, LocomotionInput input, EnvironmentProbe probe)
        {
            if (!probe.Grounded)
            {
                // Crouch-walking off an edge just drops (no auto-jump).
                LeaveGround(input, autoJumpAllowed: !input.Crouch);
                return;
            }

            _coyoteTimer = Tuning.CoyoteTime;
            var t = Tuning;
            float mag = GMath.Clamp01(input.Move.Length);

            if (input.Crouch)
            {
                StepCrouched(dt, input, probe);
                return;
            }

            // Ledge in front of us while pushing into it: climb.
            if (probe.WallAhead && probe.LedgeHasRoom && mag > 0.5f)
            {
                var action = ClassifyLedge(probe.LedgeTopAbove, t);
                if (action == LedgeAction.HopUp || action == LedgeAction.PullUp ||
                    (action == LedgeAction.JumpGrab && _jumpBuffer.IsPending))
                {
                    _jumpBuffer.Clear();
                    StartLedge(action, probe.LedgeTopAbove);
                    return;
                }
            }

            if (input.LockedOn)
            {
                StepLockedOnGround(dt, input, probe);
                return;
            }

            if (_rollBuffer.Consume())
            {
                StartRoll();
                return;
            }

            if (_jumpBuffer.Consume())
            {
                StartJump(Float2.FromHeading(Heading) * Speed);
                return;
            }

            float curved = CurvedStick(mag, fromRest: Math.Abs(Speed) < 0.05f);
            float targetSpeed = curved * t.RunSpeed;
            if (curved > 0f)
            {
                float inputHeading = input.Move.Heading;
                float diff = Math.Abs(GMath.WrapAngle(inputHeading - Heading));

                // Hard reverse at speed -> skid.
                if (Speed > t.SkidSpeedFraction * t.RunSpeed && diff > t.SkidAngleDeg * GMath.Deg2Rad && mag > 0.8f)
                {
                    SetState(MoveState.Skid);
                    return;
                }

                float turnRate = (Speed < 0.5f ? t.IdleTurnRateDeg : t.RunTurnRateDeg * Math.Max(curved, 0.35f)) * GMath.Deg2Rad;
                Heading = GMath.MoveTowardsAngle(Heading, inputHeading, turnRate * dt);
                // Running against the facing direction slows you while you turn.
                targetSpeed *= Math.Max(0f, (float)Math.Cos(Math.Min(diff, GMath.Pi / 2f)));
                if (probe.WallAhead) targetSpeed *= 0.4f;
            }

            float rate = targetSpeed > Speed ? t.RunAcceleration : t.RunDeceleration;
            Speed = GMath.MoveTowards(Speed, targetSpeed, rate * dt);
            VerticalVelocity = -2f; // small down force keeps the controller glued to slopes
        }

        /// <summary>GR: crouch-walk. Slow, linear stick, no jump, roll, vault or skid (presses are dropped, not buffered).</summary>
        private void StepCrouched(float dt, LocomotionInput input, EnvironmentProbe probe)
        {
            var t = Tuning;
            _jumpBuffer.Clear();
            _rollBuffer.Clear();
            float mag = GMath.Clamp01(input.Move.Length);
            float targetSpeed = 0f;
            if (mag > 0.15f)
            {
                float inputHeading = input.Move.Heading;
                Heading = GMath.MoveTowardsAngle(Heading, inputHeading, t.CrouchTurnRateDeg * GMath.Deg2Rad * dt);
                float diff = Math.Abs(GMath.WrapAngle(inputHeading - Heading));
                targetSpeed = mag * t.CrouchSpeed * Math.Max(0f, (float)Math.Cos(Math.Min(diff, GMath.Pi / 2f)));
            }
            float rate = targetSpeed > Speed ? t.RunAcceleration : t.RunDeceleration;
            Speed = GMath.MoveTowards(Speed, targetSpeed, rate * dt);
            VerticalVelocity = -2f;
        }

        private void StepLockedOnGround(float dt, LocomotionInput input, EnvironmentProbe probe)
        {
            var t = Tuning;
            var toTarget = input.LockOnDirection.Normalized;
            if (toTarget.LengthSquared > 0f) Heading = toTarget.Heading;

            var move = input.Move;
            float mag = GMath.Clamp01(move.Length);
            var forward = Float2.FromHeading(Heading);
            var right = new Float2(forward.Y, -forward.X);
            float fwd = Float2.Dot(move, forward);
            float side = Float2.Dot(move, right);

            if (_jumpBuffer.Consume())
            {
                if (fwd < -0.5f && Math.Abs(side) < 0.5f)
                {
                    // Backflip away from the target.
                    AirVelocity = -forward * t.BackflipHorizontalSpeed;
                    VerticalVelocity = t.BackflipVerticalSpeed;
                    _currentGravity = t.BackflipGravity;
                    SetState(MoveState.Backflip);
                    return;
                }
                if (Math.Abs(side) >= 0.5f)
                {
                    AirVelocity = right * (Math.Sign(side) * t.SideHopHorizontalSpeed);
                    VerticalVelocity = t.SideHopVerticalSpeed;
                    _currentGravity = t.SideHopGravity;
                    SetState(MoveState.SideHop);
                    return;
                }
                StartJump(forward * Math.Max(Speed, 0f));
                return;
            }
            if (_rollBuffer.Consume())
            {
                if (mag > 0.2f) Heading = move.Heading;
                StartRoll();
                return;
            }

            // Strafe: velocity follows the stick directly at strafe speed.
            float curved = CurvedStick(mag, fromRest: false);
            var desired = mag > 1e-4f ? move.Normalized * (curved * t.StrafeSpeed) : Float2.Zero;
            var current = AirVelocity;
            var delta = desired - current;
            float maxDelta = t.RunAcceleration * dt;
            if (delta.Length > maxDelta) delta = delta.Normalized * maxDelta;
            AirVelocity = current + delta;
            Speed = Float2.Dot(AirVelocity, forward);
            VerticalVelocity = -2f;
        }

        private void StepSkid(float dt, LocomotionInput input, EnvironmentProbe probe)
        {
            if (!probe.Grounded) { LeaveGround(input, autoJumpAllowed: false); return; }
            var t = Tuning;
            float decel = t.RunSpeed / Math.Max(t.SkidDuration, 0.01f);
            Speed = GMath.MoveTowards(Speed, 0f, decel * dt);
            if (StateTime >= t.SkidDuration)
            {
                if (input.Move.LengthSquared > 0.01f) Heading = input.Move.Heading;
                else Heading = GMath.WrapAngle(Heading + GMath.Pi);
                Speed = input.Move.LengthSquared > 0.01f ? t.SkidExitSpeed : 0f;
                SetState(MoveState.Grounded);
            }
        }

        private void StartRoll()
        {
            var t = Tuning;
            float s = GMath.Clamp(Math.Max(Speed, 0f) * t.RollSpeedScale + t.RollSpeedBias, t.RollMinSpeed, t.RollMaxSpeed);
            Speed = s;
            _rollingInAir = false;
            SetState(MoveState.Roll);
            Rolled?.Invoke();
        }

        private void StepRoll(float dt, LocomotionInput input, EnvironmentProbe probe)
        {
            var t = Tuning;
            if (!probe.Grounded)
            {
                // Rolling off a ledge: carry momentum into the air (no auto-jump from a roll).
                LeaveGround(input, autoJumpAllowed: false);
                return;
            }
            if (probe.WallAhead && Speed >= t.RollBonkSpeed && StateTime > 0.1f)
            {
                Bonked?.Invoke();
                ApplyKnockback(Float2.FromHeading(Heading) * -2f, 3f);
                return;
            }
            // Slight steering during the roll.
            if (input.Move.LengthSquared > 0.04f)
                Heading = GMath.MoveTowardsAngle(Heading, input.Move.Heading, 120f * GMath.Deg2Rad * dt);
            VerticalVelocity = -2f;

            bool canCancel = StateTime >= t.RollCancelTime;
            if (canCancel && _jumpBuffer.Consume()) { StartJump(Float2.FromHeading(Heading) * Speed); return; }
            if (canCancel && _rollBuffer.Consume()) { StartRoll(); return; }
            if (StateTime >= t.RollDuration)
            {
                Speed = Math.Min(Speed, t.RunSpeed);
                SetState(MoveState.Grounded);
            }
        }

        private void StartJump(Float2 horizontal)
        {
            AirVelocity = horizontal;
            VerticalVelocity = Tuning.JumpLaunchSpeed;
            _jumpRising = true;
            _currentGravity = Tuning.Gravity;
            _airPeakHeight = float.NaN;
            _coyoteTimer = 0f;
            SetState(MoveState.Air);
            Jumped?.Invoke();
        }

        private void LeaveGround(LocomotionInput input, bool autoJumpAllowed)
        {
            var t = Tuning;
            var horizontal = Float2.FromHeading(Heading) * Speed;
            float mag = input.Move.Length;
            bool aligned = mag > 0f && Math.Abs(GMath.WrapAngle(input.Move.Heading - Heading)) < 11.25f * GMath.Deg2Rad;
            _airPeakHeight = float.NaN;
            _currentGravity = t.Gravity;

            if (autoJumpAllowed && Speed >= t.AutoJumpMinSpeed && mag >= t.AutoJumpMinStick && aligned)
            {
                // Ref: launch = clamp(speed, 9, 17 u/f) * 1.6 at 60.4 degrees.
                float launch = GMath.Clamp(Speed, t.AutoJumpMinSpeed, t.RunSpeed) * t.AutoJumpLaunchScale;
                float a = t.AutoJumpAngleDeg * GMath.Deg2Rad;
                AirVelocity = Float2.FromHeading(Heading) * (launch * (float)Math.Cos(a));
                VerticalVelocity = launch * (float)Math.Sin(a);
                _jumpRising = false;
                SetState(MoveState.Air);
                Jumped?.Invoke();
                return;
            }

            AirVelocity = horizontal;
            VerticalVelocity = 0f;
            _jumpRising = false;
            _coyoteTimer = t.CoyoteTime;
            SetState(MoveState.Air);
        }

        private void StepAir(float dt, LocomotionInput input, EnvironmentProbe probe)
        {
            var t = Tuning;
            if (float.IsNaN(_airPeakHeight) || probe.FeetHeight > _airPeakHeight) _airPeakHeight = probe.FeetHeight;

            if (_coyoteTimer > 0f)
            {
                _coyoteTimer -= dt;
                if (_jumpBuffer.Consume()) { StartJump(AirVelocity); return; }
            }

            if (_rollBuffer.Consume()) _rollingInAir = true; // a roll held into the landing avoids stun

            if (probe.Grounded && VerticalVelocity <= 0f)
            {
                Land(probe);
                return;
            }

            // Variable jump height: release early -> stronger gravity while rising.
            float g = _currentGravity;
            if (_jumpRising && VerticalVelocity > 0f && !input.JumpHeld) g *= t.JumpReleaseGravityMultiplier;
            if (VerticalVelocity <= 0f) _jumpRising = false;
            VerticalVelocity = Math.Max(VerticalVelocity - g * dt, -t.TerminalFallSpeed);

            // Light air steering, never faster than run speed from input alone.
            if (input.Move.LengthSquared > 0.0001f)
            {
                var desired = input.Move * t.RunSpeed;
                var v = AirVelocity;
                var delta = desired - v;
                float maxDelta = t.AirAcceleration * dt;
                if (delta.Length > maxDelta) delta = delta.Normalized * maxDelta;
                var next = v + delta;
                // Don't let steering add speed beyond what we already had (preserves launches).
                float cap = Math.Max(v.Length, t.RunSpeed);
                if (next.Length > cap) next = next.Normalized * cap;
                AirVelocity = next;
                if (input.Move.LengthSquared > 0.04f)
                    Heading = GMath.MoveTowardsAngle(Heading, input.Move.Heading, 360f * GMath.Deg2Rad * dt);
            }
        }

        private void Land(EnvironmentProbe probe)
        {
            var t = Tuning;
            float fall = float.IsNaN(_airPeakHeight) ? 0f : Math.Max(0f, _airPeakHeight - probe.FeetHeight);
            var outcome = ClassifyFall(fall, t);
            // Carry horizontal momentum into running speed.
            var fwd = Float2.FromHeading(Heading);
            Speed = Math.Max(0f, Float2.Dot(AirVelocity, fwd));
            VerticalVelocity = -2f;
            _currentGravity = t.Gravity;

            if (outcome == FallOutcome.Stun && _rollingInAir)
            {
                outcome = FallOutcome.Normal;
                _rollingInAir = false;
                Landed?.Invoke(outcome, fall);
                StartRoll();
                return;
            }
            _rollingInAir = false;
            Landed?.Invoke(outcome, fall);
            if (outcome != FallOutcome.Normal)
            {
                Speed = 0f;
                SetState(MoveState.Stunned);
                return;
            }
            if (_jumpBuffer.Consume()) { StartJump(Float2.FromHeading(Heading) * Speed); return; }
            SetState(MoveState.Landing);
        }

        private void StepLanding(float dt, LocomotionInput input, EnvironmentProbe probe)
        {
            if (!probe.Grounded) { LeaveGround(input, autoJumpAllowed: false); return; }
            // GR: a buffered jump fires straight away so chained jumps feel responsive.
            if (_jumpBuffer.Consume()) { StartJump(Float2.FromHeading(Heading) * Speed); return; }
            // Momentum keeps carrying you; other input cancels after the short recovery.
            if (StateTime >= Tuning.LandingCancelTime)
            {
                SetState(MoveState.Grounded);
                StepGrounded(dt, input, probe);
            }
            else
            {
                Speed = GMath.MoveTowards(Speed, 0f, Tuning.RunDeceleration * 0.5f * dt);
            }
        }

        private void StepStunned(float dt, EnvironmentProbe probe)
        {
            Speed = 0f;
            VerticalVelocity = probe.Grounded ? -2f : VerticalVelocity - Tuning.Gravity * dt;
            if (StateTime >= Tuning.StunDuration) SetState(MoveState.Grounded);
        }

        private void StepHop(float dt, EnvironmentProbe probe)
        {
            VerticalVelocity -= _currentGravity * dt;
            if (probe.Grounded && VerticalVelocity <= 0f && StateTime > 0.05f)
            {
                AirVelocity = Float2.Zero;
                Speed = 0f;
                VerticalVelocity = -2f;
                _currentGravity = Tuning.Gravity;
                SetState(MoveState.Landing);
            }
        }

        private void StartLedge(LedgeAction action, float height)
        {
            PendingLedgeAction = action;
            PendingLedgeHeight = height;
            Speed = 0f;
            VerticalVelocity = 0f;
            SetState(MoveState.Climbing);
            LedgeStarted?.Invoke(action, height);
        }

        private void EnterSwim()
        {
            AirVelocity = Float2.FromHeading(Heading) * Math.Min(Speed, Tuning.SwimSpeed);
            VerticalVelocity = 0f;
            SetState(MoveState.Swimming);
        }

        private void StepSwim(float dt, LocomotionInput input, EnvironmentProbe probe)
        {
            var t = Tuning;
            if (!probe.InDeepWater)
            {
                SwimAir = t.SwimAirSeconds;
                Speed = AirVelocity.Length;
                SetState(probe.Grounded ? MoveState.Grounded : MoveState.Air);
                return;
            }

            SwimAir -= dt;
            if (SwimAir <= 0f)
            {
                SwimAir = t.SwimAirSeconds;
                Drowned?.Invoke();
            }

            float mag = GMath.Clamp01(input.Move.Length);
            float stroke = 0.5f + 0.5f * (float)Math.Cos(StateTime * GMath.TwoPi / Math.Max(t.SwimStrokePeriod, 0.1f));
            float pulse = GMath.Lerp(t.SwimPulseMin, 1f, stroke);
            var desired = mag > 0.05f ? input.Move.Normalized * (CurvedStick(mag, false) * t.SwimSpeed * pulse) : Float2.Zero;
            var v = AirVelocity;
            float accel = mag > 0.05f ? t.SwimSpeed / 0.2f : t.SwimSpeed / 1.2f; // ~6 frames up, ~36 frames glide
            var delta = desired - v;
            float maxDelta = accel * dt;
            if (delta.Length > maxDelta) delta = delta.Normalized * maxDelta;
            AirVelocity = v + delta;
            if (mag > 0.05f) Heading = GMath.MoveTowardsAngle(Heading, input.Move.Heading, 270f * GMath.Deg2Rad * dt);
            VerticalVelocity = 0f; // the engine keeps the swimmer on the water surface
        }

        // ------------------------------------------------------------------ helpers

        private void SetState(MoveState s)
        {
            State = s;
            StateTime = 0f;
        }

        private MotorOutput Output()
        {
            Float2 h;
            switch (State)
            {
                case MoveState.Air:
                case MoveState.SideHop:
                case MoveState.Backflip:
                case MoveState.Swimming:
                    h = AirVelocity; break;
                case MoveState.Grounded when _strafing:
                    h = AirVelocity; break;
                case MoveState.Climbing:
                case MoveState.Stunned:
                    h = Float2.Zero; break;
                default:
                    h = Float2.FromHeading(Heading) * Speed; break;
            }
            return new MotorOutput { VelocityX = h.X, VelocityY = VerticalVelocity, VelocityZ = h.Y, Heading = Heading };
        }

        private bool _strafing;
    }
}
