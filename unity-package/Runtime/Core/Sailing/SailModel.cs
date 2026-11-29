using System;

namespace GodsRhythm.Core.Sailing
{
    [Serializable]
    public class SailTuning
    {
        /// <summary>Top speed with full tailwind. Ref: 55 u/f = 16.5 m/s.</summary>
        public float TopSpeed = 16.5f;
        /// <summary>Wind strength (0..1) at or above which the boat reaches full speed. Ref: speed x min(1, wind / 0.5).</summary>
        public float FullWindStrength = 0.5f;
        /// <summary>Max acceleration toward target speed. Ref: 0.5 u/f per frame = 4.5 m/s^2.</summary>
        public float Acceleration = 4.5f;
        /// <summary>Max coasting deceleration with sail down. Ref: 0.1 u/f per frame = 0.9 m/s^2.</summary>
        public float CoastDeceleration = 0.9f;
        /// <summary>Extra drag when pushing against the target speed with the sail up (GR).</summary>
        public float SailDeceleration = 2.5f;
        /// <summary>Raising the sail surges speed to this multiple of the target. Ref: 2x, capped at 80 u/f (24 m/s).</summary>
        public float SurgeMultiplier = 2f;
        public float SurgeCap = 24f;
        /// <summary>Time for the surge to settle back to the target speed. Ref: about 1 s.</summary>
        public float SurgeSettleTime = 1f;
        /// <summary>Turn rate at rest and at top speed (deg/s). Ref: about 76 deg/s at rest and 21 deg/s at cruise.</summary>
        public float TurnRateAtRest = 76f;
        public float TurnRateAtTopSpeed = 21f;
        public float MinTurnRate = 6f;
        /// <summary>Time for the tiller to swing to full lock. Ref: about 0.4 s.</summary>
        public float TillerTime = 0.4f;
        /// <summary>Hop: needs forward speed above this and a wind-driven target of at least MinTargetForJump. Ref: 16.5 u/f and 11 u/f.</summary>
        public float MinSpeedForJump = 4.95f;
        public float MinTargetForJump = 3.3f;
        /// <summary>Hop launch speed is the wind target clamped to this range. Ref: 15..40 u/f.</summary>
        public float JumpMinLaunch = 4.5f;
        public float JumpMaxLaunch = 12f;
        public float Gravity = 22.5f;
        /// <summary>Speed kept on landing a hop. Ref: lose 15%.</summary>
        public float LandingSpeedKeep = 0.85f;
        /// <summary>Full agility (rest turn rate) after landing. Ref: 0.5 s.</summary>
        public float LandingAgilityTime = 0.5f;
        /// <summary>Wind direction/strength smoothing time constant. Ref: about 10 frames (0.33 s).</summary>
        public float WindSmoothing = 0.33f;
        /// <summary>With the sail up the boat always makes at least this much headway, even close to the wind
        /// (an arcade sailing feel: the player can always go where they point).</summary>
        public float MinSailSpeed = 6f;
        /// <summary>Rowing with the sail down: forward and backward speed, and how fast the oars bite.</summary>
        public float PaddleSpeed = 3.5f;
        public float ReverseSpeed = 2.2f;
        public float PaddleAcceleration = 2.5f;
    }

    /// <summary>
    /// Engine-independent sailboat model: wind-driven speed, steering and hops.
    /// Buoyancy (heave, pitch, roll on the waves) is handled by the engine layer using
    /// <see cref="Ocean.GerstnerWaves"/>.
    /// </summary>
    public sealed class SailModel
    {
        public SailTuning Tuning { get; }

        public float Heading { get; private set; }
        public float Speed { get; private set; }
        public bool SailUp { get; private set; }
        public float Tiller { get; private set; }
        public bool Airborne { get; private set; }
        public float VerticalVelocity { get; private set; }
        public float Height { get; private set; }

        /// <summary>Smoothed wind heading (radians, direction the wind blows TOWARD) and strength 0..1.</summary>
        public float WindHeading { get; private set; }
        public float WindStrength { get; private set; }
        private float _windTargetHeading;
        private float _windTargetStrength;

        private float _surgeTimer;
        private float _surgeStart;
        private float _agilityTimer;

        public event Action Hopped;
        public event Action Splashed;

        public SailModel(SailTuning tuning = null) { Tuning = tuning ?? new SailTuning(); }

        public void SetWind(float headingRadians, float strength, bool instant = false)
        {
            _windTargetHeading = GMath.WrapAngle(headingRadians);
            _windTargetStrength = GMath.Clamp01(strength);
            if (instant) { WindHeading = _windTargetHeading; WindStrength = _windTargetStrength; }
        }

        public void SetHeading(float heading) => Heading = GMath.WrapAngle(heading);

        /// <summary>
        /// Speed factor from the angle between the boat heading and the wind direction.
        /// Ref table: 0 deg (dead downwind) 1.0, 90 deg 0.75, 135 deg 0.30, beyond ~140 deg 0.
        /// </summary>
        public static float AngleFactor(float angleRadians)
        {
            float deg = Math.Abs(GMath.WrapAngle(angleRadians)) * GMath.Rad2Deg;
            if (deg <= 90f) return GMath.Lerp(1f, 0.75f, deg / 90f);
            if (deg <= 135f) return GMath.Lerp(0.75f, 0.30f, (deg - 90f) / 45f);
            if (deg <= 140f) return GMath.Lerp(0.30f, 0f, (deg - 135f) / 5f);
            return 0f;
        }

        /// <summary>Wind-driven target speed for the current heading and wind.</summary>
        public float TargetSpeed
        {
            get
            {
                var t = Tuning;
                float power = Math.Min(1f, WindStrength / Math.Max(t.FullWindStrength, 1e-3f));
                return Math.Max(t.MinSailSpeed, t.TopSpeed * power * AngleFactor(Heading - WindHeading));
            }
        }

        public float CurrentTurnRateDeg
        {
            get
            {
                var t = Tuning;
                if (_agilityTimer > 0f) return t.TurnRateAtRest;
                float u = GMath.Clamp01(Speed / t.TopSpeed);
                return Math.Max(t.MinTurnRate, GMath.Lerp(t.TurnRateAtRest, t.TurnRateAtTopSpeed, u));
            }
        }

        public void RaiseSail()
        {
            if (SailUp) return;
            SailUp = true;
            float target = TargetSpeed;
            if (target > Speed)
            {
                _surgeStart = Math.Min(Math.Max(Speed, target * Tuning.SurgeMultiplier), Tuning.SurgeCap);
                _surgeTimer = Tuning.SurgeSettleTime;
                Speed = Math.Max(Speed, _surgeStart * 0.5f);
            }
        }

        public void LowerSail()
        {
            SailUp = false;
            _surgeTimer = 0f;
        }

        public bool TryHop()
        {
            var t = Tuning;
            if (Airborne || !SailUp) return false;
            float target = TargetSpeed;
            if (Speed <= t.MinSpeedForJump || target < t.MinTargetForJump) return false;
            VerticalVelocity = GMath.Clamp(target, t.JumpMinLaunch, t.JumpMaxLaunch);
            Airborne = true;
            Hopped?.Invoke();
            return true;
        }

        /// <param name="steer">-1 (left) .. 1 (right).</param>
        /// <param name="row">With the sail down: 1 rows forward, -1 backs the boat up, 0 coasts.</param>
        public void Step(float dt, float steer, float row = 0f)
        {
            var t = Tuning;
            // Wind smoothing.
            float a = GMath.SmoothFactor(dt, t.WindSmoothing);
            WindHeading = GMath.WrapAngle(WindHeading + GMath.WrapAngle(_windTargetHeading - WindHeading) * a);
            WindStrength += (_windTargetStrength - WindStrength) * a;

            // Tiller slews toward the steer input.
            float tillerRate = 1f / Math.Max(t.TillerTime, 0.01f);
            Tiller = GMath.MoveTowards(Tiller, GMath.Clamp(steer, -1f, 1f), tillerRate * dt);

            // Turning (no steering while airborne).
            if (!Airborne)
                Heading = GMath.WrapAngle(Heading + Tiller * CurrentTurnRateDeg * GMath.Deg2Rad * dt);

            // Speed.
            if (SailUp)
            {
                float target = TargetSpeed;
                if (_surgeTimer > 0f)
                {
                    _surgeTimer -= dt;
                    float u = GMath.Clamp01(1f - _surgeTimer / Math.Max(t.SurgeSettleTime, 0.01f));
                    float surge = GMath.Lerp(_surgeStart, target, u);
                    Speed = GMath.MoveTowards(Speed, surge, t.Acceleration * 4f * dt);
                }
                else if (target > Speed) Speed = GMath.MoveTowards(Speed, target, t.Acceleration * dt);
                else Speed = GMath.MoveTowards(Speed, target, t.SailDeceleration * dt);
            }
            else if (Math.Abs(row) > 0.1f && !Airborne)
            {
                float want = row > 0f ? t.PaddleSpeed * row : t.ReverseSpeed * row;
                // Rowing never slows a boat that is already coasting faster than the oars could push it.
                if (row > 0f && Speed > want) Speed = GMath.MoveTowards(Speed, want, t.CoastDeceleration * dt);
                else Speed = GMath.MoveTowards(Speed, want, t.PaddleAcceleration * dt);
            }
            else
            {
                Speed = GMath.MoveTowards(Speed, 0f, t.CoastDeceleration * dt);
            }

            if (_agilityTimer > 0f) _agilityTimer -= dt;

            // Hop arc.
            if (Airborne)
            {
                VerticalVelocity -= t.Gravity * dt;
                Height += VerticalVelocity * dt;
                if (Height <= 0f)
                {
                    Height = 0f;
                    VerticalVelocity = 0f;
                    Airborne = false;
                    Speed *= t.LandingSpeedKeep;
                    _agilityTimer = t.LandingAgilityTime;
                    Splashed?.Invoke();
                }
            }
        }

        /// <summary>Forward velocity in the XZ plane.</summary>
        public Float2 Velocity => Float2.FromHeading(Heading) * Speed;
    }
}
