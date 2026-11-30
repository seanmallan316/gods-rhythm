using GodsRhythm.Core;
using GodsRhythm.Core.Sailing;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Asa's sailboat. Uses <see cref="SailModel"/> for wind-driven speed and steering,
    /// samples the ocean at four hull points for heave, pitch and roll, and handles
    /// boarding and leaving (E near the boat / near shore).
    /// The ride: pitch and roll follow the swell through under-damped springs, the bow lifts with speed,
    /// the boat heels to leeward under sail, and when the bow drops hard off a crest it slaps down with a
    /// spray burst, a splash and a small camera kick. Asa stands braced against the motion with his scarf
    /// streaming in the apparent wind, and an optional gull flock wheels after the boat.
    /// </summary>
    public sealed class BoatController : MonoBehaviour
    {
        [SerializeField] private SailTuning tuning = new SailTuning();
        public Transform seat;
        public Transform sail;
        [Tooltip("Hull sample points half-length and half-width (metres).")]
        public float halfLength = 1.6f;
        public float halfWidth = 0.75f;
        [Tooltip("How far into the water the hull sits.")]
        public float draft = 0.25f;
        public float boardRange = 3f;
        public LayerMask landMask = ~0;

        [Header("Ride on the swell")]
        [Tooltip("Pitch spring (stiffness, damping). Under-damped, so the bow overshoots a little over crests.")]
        public float pitchStiffness = 55f;
        public float pitchDamping = 8.5f;
        public float rollStiffness = 38f;
        public float rollDamping = 6.5f;
        [Tooltip("Exaggerates the sampled wave slope (a small boat rides the swell more than its length suggests).")]
        public float waveTiltGain = 1.35f;
        [Tooltip("Degrees the bow lifts at top speed.")]
        public float bowLift = 5f;
        [Tooltip("Degrees of heel to leeward with the sail full and the wind on the beam.")]
        public float maxHeel = 8f;

        [Header("Bow slap")]
        [Tooltip("Minimum boat speed (m/s) for the bow to slap.")]
        public float slapMinSpeed = 3.5f;
        [Tooltip("Nose-down pitch rate (deg/s) that counts as the bow dropping hard.")]
        public float slapRate = 18f;
        [Tooltip("How far (degrees) the bow must have risen before the drop.")]
        public float slapMinRise = 2.5f;
        public float slapCooldown = 0.45f;

        [Header("Gulls at sea")]
        [Tooltip("Optional gull flock that wheels after the boat (its centre is moved from here).")]
        public AmbientFlock seaGulls;
        [Tooltip("Where the flock circles relative to the boat (x = to starboard, z = ahead).")]
        public Vector2 gullOffset = new Vector2(5f, 4f);
        [Tooltip("How quickly the flock catches up with the boat (1/s).")]
        public float gullFollow = 0.7f;

        public SailModel Model { get; private set; }
        public bool Occupied { get; private set; }
        /// <summary>True while the bow is pressed against land (the boat was stopped this frame). Effects read it.</summary>
        public bool Beached { get; private set; }
        /// <summary>The optional wake and spray effects on this boat (set up by the scene builder).</summary>
        public BoatWake Wake { get; private set; }
        /// <summary>The optional curling bow wave and waterline foam (set up by the scene builder).</summary>
        public BowWave Bow { get; private set; }
        /// <summary>Current pitch (deg, positive = bow down), roll (deg, positive = starboard up) and heel.</summary>
        public float Pitch => _pitch;
        public float Roll => _roll + _bank;
        /// <summary>Raised for a bow slap, with its power (0..1).</summary>
        public event System.Action<float> BowSlapped;

        private float _heaveVel;
        private float _pitch, _roll;
        private float _pitchVel, _rollVel;
        private float _bank;
        private float _sailAmount;
        private float _bowUpPeak;
        private float _slapTimer;
        private float _wantPitch;

        // Rider pose.
        private PlayerVisual _riderVisual;
        private Transform _riderBody, _tailA, _tailB;
        private float _riderTall;
        [Tooltip("A long-legged rider (the stylised Asa) sits in the boat with his legs out in front instead of standing. The short cartoon rig always stands.")]
        public bool seatTallRider = true;
        private Transform[] _riderLimbs;
        private int[] _riderLimbGroup;
        private readonly Quaternion[] _limbTargets = new Quaternion[4];
        private float _riderDip, _riderDipVel;
        private Vector3 _gullCentre;
        private bool _gullInit;

        private void Awake()
        {
            Model = new SailModel(tuning);
            Model.SetHeading(transform.eulerAngles.y * Mathf.Deg2Rad);
            Model.Hopped += () => GameAudio.Play(GameAudio.Sfx.Jump, transform.position, 1f, 0.7f);
            Model.Splashed += () =>
            {
                GameAudio.Play(GameAudio.Sfx.Splash, transform.position);
                ThirdPersonCamera.Instance?.Shake(0.15f);
                _riderDipVel -= 1.6f; // knees soak up the landing
            };
            Wake = GetComponent<BoatWake>(); // purely visual; it listens to Model.Splashed itself
            Bow = GetComponent<BowWave>();
        }

        private void Update()
        {
            var input = (HUD.IsMenuOpen || DialogueBox.IsOpen) ? default : GameInput.Current;
            var player = PlayerController.Instance;

            if (!Occupied)
            {
                if (player != null && !player.IsOnBoat && !player.IsClimbing && input.InteractPressed &&
                    Vector3.Distance(player.transform.position, transform.position) < boardRange)
                    Board(player);
            }
            else if (input.InteractPressed && !SunkenTreasure.HaulInProgress && SunkenTreasure.FindHaulable(player) == null)
            {
                TryLeave(player);
            }

            float steer = 0f, row = 0f;
            if (Occupied && !(player != null && player.InputLocked)) // no steering during cinematics (e.g. a treasure haul)
            {
                steer = input.Move.x;
                float push = input.Move.y;
                if (input.SailTogglePressed)
                {
                    if (Model.SailUp) Model.LowerSail();
                    else RaiseSailNow();
                }
                // Stick / W forward sets sail; stick / S back furls it, then the oars brake and back the boat up.
                if (push > 0.55f && _pushArmed && !Model.SailUp && Model.Speed > -0.5f) RaiseSailNow();
                if (push < -0.55f && _pushArmed && Model.SailUp) { Model.LowerSail(); GameAudio.Play(GameAudio.Sfx.SailUp, transform.position, 0.6f, 0.8f); }
                _pushArmed = Mathf.Abs(push) < 0.3f || _pushArmed && Mathf.Abs(push) <= 0.55f;
                if (!Model.SailUp) row = Mathf.Clamp(push, -1f, 1f);
                if (input.BoatHopPressed) Model.TryHop();
                if (!_sailHinted)
                {
                    _sailHinted = true;
                    HUD.ShowMessage($"Push forward (or {GameInput.SailKey}) to set sail and steer left / right. Pull back to furl the sail and row backwards.", 4.5f);
                }
            }

            if (WindSystem.Instance != null)
                Model.SetWind(WindSystem.Instance.HeadingRadians, WindSystem.Instance.strength);

            Model.Step(Time.deltaTime, steer, row);

            // Move across the water.
            var v = Model.Velocity;
            Vector3 pos = transform.position + new Vector3(v.X, 0f, v.Y) * Time.deltaTime;

            // Don't sail onto land: stop if the bow would hit something solid.
            // (Checks the way the boat is actually moving, so backing away from a dock or beach always works.)
            Vector3 fwd = new Vector3(Mathf.Sin(Model.Heading), 0f, Mathf.Cos(Model.Heading));
            Vector3 moveDir = Model.Speed >= 0f ? fwd : -fwd;
            Beached = false;
            if (Mathf.Abs(Model.Speed) > 0.1f && Physics.Raycast(transform.position + Vector3.up * 0.4f, moveDir, out RaycastHit hit,
                    halfLength + Mathf.Abs(Model.Speed) * Time.deltaTime + 0.2f, landMask, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform))
            {
                pos = transform.position;
                if (Model.Speed > 0f) Model.LowerSail();
                Beached = true;
            }

            Float(ref pos);
            transform.position = pos;

            // Sail visual: billows when up.
            _sailAmount = Mathf.MoveTowards(_sailAmount, Model.SailUp ? 1f : 0f, Time.deltaTime * 3f);
            if (sail != null)
            {
                sail.localScale = new Vector3(1f, Mathf.Lerp(0.15f, 1f, _sailAmount), 1f);
                // Trim like a real sail: eased out to leeward as the wind comes from further aft (about
                // 80 degrees with the wind dead astern), sheeted in towards the centreline as it heads you.
                // windRel is where the wind blows to, relative to the bow (0 = straight behind you).
                float windRel = Mathf.DeltaAngle(Model.Heading * Mathf.Rad2Deg, Model.WindHeading * Mathf.Rad2Deg);
                float ease = Mathf.Clamp((180f - Mathf.Abs(windRel)) * 0.5f, 5f, 80f);
                float side = windRel >= 0f ? -1f : 1f; // the boom swings away from where the wind comes from
                var trim = Quaternion.Euler(0f, side * ease, 0f);
                sail.localRotation = Quaternion.Slerp(sail.localRotation, trim, 1f - Mathf.Exp(-4f * Time.deltaTime));
            }

            UpdateGulls(Time.deltaTime);
        }

        private void LateUpdate()
        {
            PoseRider(Time.deltaTime);
        }

        private bool _pushArmed = true;
        private static bool _sailHinted;

        private void RaiseSailNow()
        {
            if (Model.SailUp) return;
            Model.RaiseSail();
            GameAudio.Play(GameAudio.Sfx.SailUp, transform.position);
            ThirdPersonCamera.Instance?.FovKick(6f);
        }

        // ------------------------------------------------------------ buoyancy

        private void Float(ref Vector3 pos)
        {
            var ocean = OceanSystem.Instance;
            float yaw = Model.Heading * Mathf.Rad2Deg;
            float dt = Time.deltaTime;
            if (ocean == null)
            {
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                return;
            }
            var rotYaw = Quaternion.Euler(0f, yaw, 0f);
            Vector3 f = rotYaw * Vector3.forward * halfLength;
            Vector3 r = rotYaw * Vector3.right * halfWidth;
            float hF = ocean.HeightAt(pos + f), hB = ocean.HeightAt(pos - f);
            float hR = ocean.HeightAt(pos + r), hL = ocean.HeightAt(pos - r);
            float water = (hF + hB + hR + hL) * 0.25f - draft;

            if (Model.Airborne)
            {
                pos.y = water + Model.Height;
            }
            else
            {
                // Spring-damper heave toward the water surface.
                // Sub-stepped like the pitch/roll springs: one explicit step of a k=60, c=12 spring
                // diverges above ~0.17 s, and a load hitch or a long frame then launches the hull to infinity.
                float k = 60f, c = 12f;
                int hs = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 12);
                float hh = Mathf.Min(dt, 0.1f) / hs;
                for (int i = 0; i < hs; i++)
                {
                    float accel = (water - pos.y) * k - _heaveVel * c;
                    _heaveVel += accel * hh;
                    pos.y += _heaveVel * hh;
                }
                // Safety net: never let the hull wander far from the surface (or go NaN).
                if (float.IsNaN(pos.y) || Mathf.Abs(pos.y - water) > 6f) { pos.y = water; _heaveVel = 0f; }
            }

            float speed01 = Mathf.Clamp01(Mathf.Abs(Model.Speed) / Mathf.Max(1f, Model.Tuning.TopSpeed));

            // Wave slope along and across the hull. Positive pitch is bow down; positive roll lifts starboard.
            float wantPitch = Mathf.Atan2(hB - hF, halfLength * 2f) * Mathf.Rad2Deg * waveTiltGain;
            float wantRoll = Mathf.Atan2(hR - hL, halfWidth * 2f) * Mathf.Rad2Deg * waveTiltGain;
            // Bow lift: the hull climbs onto its own bow wave as it speeds up.
            wantPitch -= bowLift * speed01 * (0.6f + 0.4f * _sailAmount);

            // Heel to leeward: the wind's push across the boat, with the sail drawing.
            var wind = new Vector3(Mathf.Sin(Model.WindHeading), 0f, Mathf.Cos(Model.WindHeading));
            Vector3 right = rotYaw * Vector3.right;
            float lateral = Vector3.Dot(wind, right); // > 0: the wind blows toward starboard (starboard is the lee side)
            float windPower = Mathf.Clamp01(Model.WindStrength / Mathf.Max(0.05f, Model.Tuning.FullWindStrength));
            wantRoll += -maxHeel * lateral * _sailAmount * windPower * (0.5f + 0.5f * Mathf.Clamp01(speed01 * 2f));

            if (Model.Airborne)
            {
                wantPitch = -Mathf.Clamp(Model.VerticalVelocity * 2f, -15f, 15f);
                wantRoll *= 0.3f;
            }
            _wantPitch = wantPitch;

            // Springs (sub-stepped so a long frame can't blow them up).
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 12);
            float h = Mathf.Min(dt, 0.1f) / steps;
            for (int i = 0; i < steps; i++)
            {
                _pitchVel += ((wantPitch - _pitch) * pitchStiffness - _pitchVel * pitchDamping) * h;
                _pitch += _pitchVel * h;
                _rollVel += ((wantRoll - _roll) * rollStiffness - _rollVel * rollDamping) * h;
                _roll += _rollVel * h;
            }
            _pitch = Mathf.Clamp(_pitch, -30f, 30f);
            _roll = Mathf.Clamp(_roll, -30f, 30f);

            // Bank into turns.
            _bank = Mathf.Lerp(_bank, -Model.Tiller * Mathf.Clamp01(Model.Speed / 8f) * 12f, 1f - Mathf.Exp(-4f * dt));

            DetectSlap(speed01, dt);

            transform.rotation = Quaternion.Euler(_pitch, yaw, _roll + _bank);
        }

        /// <summary>The bow came up over a crest and is now dropping hard onto the water: slap.</summary>
        private void DetectSlap(float speed01, float dt)
        {
            if (_slapTimer > 0f) _slapTimer -= dt;
            // Remember how far the bow rose (slowly forgetting old crests).
            _bowUpPeak = Mathf.Min(_bowUpPeak, _pitch);
            _bowUpPeak = Mathf.MoveTowards(_bowUpPeak, _pitch, dt * 3f);
            if (Model.Airborne || Beached) { _bowUpPeak = _pitch; return; }

            float speed = Mathf.Abs(Model.Speed);
            if (_slapTimer > 0f || speed < slapMinSpeed) return;
            if (_pitchVel > slapRate && _pitch - _bowUpPeak > slapMinRise && _pitch >= _wantPitch - 0.75f)
            {
                float power = Mathf.Clamp01((_pitchVel - slapRate) / 35f + 0.25f + 0.35f * speed01 + (_pitch - _bowUpPeak - slapMinRise) * 0.04f);
                _slapTimer = slapCooldown;
                _bowUpPeak = _pitch;
                // The hull bounces off the water.
                _pitchVel *= -0.25f;
                _heaveVel += 0.35f * power;
                Slap(power);
            }
        }

        private void Slap(float power)
        {
            Vector3 fwd = new Vector3(Mathf.Sin(Model.Heading), 0f, Mathf.Cos(Model.Heading));
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 bow = transform.position + fwd * (halfLength + 0.15f);
            if (OceanSystem.Instance != null) bow.y = OceanSystem.Instance.HeightAt(bow);

            if (Wake != null) Wake.BowSlap(power);
            if (Bow != null) Bow.Slap(power);
            if (power > 0.45f && SurfSpray.Instance != null)
            {
                // A little mist off each shoulder of the bow.
                SurfSpray.Instance.Burst(bow + right * 0.45f - fwd * 0.3f, right, 0.9f, power * 0.6f);
                SurfSpray.Instance.Burst(bow - right * 0.45f - fwd * 0.3f, -right, 0.9f, power * 0.6f);
            }
            GameAudio.Play(GameAudio.Sfx.Splash, bow, 0.25f + 0.45f * power, Random.Range(0.95f, 1.2f));
            if (Occupied) ThirdPersonCamera.Instance?.Shake(0.04f + 0.08f * power);
            _riderDipVel -= 0.9f * power;
            BowSlapped?.Invoke(power);
        }

        // ------------------------------------------------------------ rider

        /// <summary>
        /// Asa stands braced while the boat is under him: feet apart and staggered, arms out a little for
        /// balance, the body counter-leaning against pitch and heel, the knees soaking up slaps, and the
        /// scarf tails streaming in the apparent wind. (PlayerVisual is idle while he's on the boat.)
        /// </summary>
        private void PoseRider(float dt)
        {
            var player = PlayerController.Instance;
            if (!Occupied || player == null || !player.IsOnBoat || dt <= 0f) return;
            if (_riderVisual == null)
            {
                _riderVisual = player.GetComponentInChildren<PlayerVisual>();
                if (_riderVisual == null) return;
                _riderBody = _riderVisual.transform.Find("Body");
                if (_riderBody == null) return;
                _tailA = _riderBody.Find("ScarfTail");
                _tailB = _riderBody.Find("ScarfTailB");
                CollectRiderLimbs();
            }
            if (_riderBody == null) return;

            float speed = Mathf.Abs(Model.Speed);
            float speed01 = Mathf.Clamp01(speed / Mathf.Max(1f, Model.Tuning.TopSpeed));

            // Knees: a soft spring that the slaps and landings push down.
            _riderDipVel += (-_riderDip * 90f - _riderDipVel * 11f) * dt;
            _riderDip = Mathf.Clamp(_riderDip + _riderDipVel * dt, -0.12f, 0.05f);

            // Counter-lean: keep the head over the feet against the pitch and roll, lag a little behind them,
            // and lean into the speed.
            float leanX = 3f + 5f * speed01 - _pitch * 0.65f - Mathf.Clamp(_pitchVel * 0.03f, -5f, 5f);
            float leanZ = -(_roll + _bank) * 0.6f - Mathf.Clamp(_rollVel * 0.03f, -5f, 5f);
            var want = Quaternion.Euler(leanX, 0f, leanZ);
            _riderBody.localRotation = Quaternion.Slerp(_riderBody.localRotation, want, 1f - Mathf.Exp(-12f * dt));
            // The short cartoon Asa stands at the seat. A longer-legged body sits instead: hips lowered to thwart
            // height, legs out in front (tall = 0 for the cartoon rig, so it is unchanged).
            _riderTall = seatTallRider ? Mathf.Clamp01(Mathf.InverseLerp(0.34f, 0.547f, _riderVisual.hipPivotL.y)) : 0f;
            float sitDrop = Mathf.Max(0f, _riderVisual.hipPivotL.y - 0.30f) * _riderTall;
            _riderBody.localPosition = new Vector3(0f, _riderDip * (1f - 0.6f * _riderTall) - sitDrop, 0f);

            if (_riderVisual.sculpted)
            {
                PoseRiderLimbs(speed01, dt);
                StreamScarf(speed, dt);
            }
        }

        private void CollectRiderLimbs()
        {
            // Sculpted rig: sleeves, arms and hands pivot at the shoulders; legs and boots at the hips.
            var names = new[] { "Sleeve", "Arm", "Hand", "Leg", "Boot" };
            var list = new System.Collections.Generic.List<Transform>();
            var groups = new System.Collections.Generic.List<int>();
            for (int s = 0; s < 2; s++)
            {
                string side = s == 0 ? "L" : "R";
                for (int n = 0; n < names.Length; n++)
                {
                    var t = _riderBody.Find(names[n] + side);
                    if (t == null) continue;
                    list.Add(t);
                    groups.Add(n < 3 ? s : 2 + s); // 0 = left arm, 1 = right arm, 2 = left leg, 3 = right leg
                }
            }
            _riderLimbs = list.ToArray();
            _riderLimbGroup = groups.ToArray();
        }

        private void PoseRiderLimbs(float speed01, float dt)
        {
            if (_riderLimbs == null) return;
            float t = Time.time;
            // Feet apart and staggered (left foot forward); arms held out from the sides, swaying with the roll.
            float legSpread = 10f;
            float balance = Mathf.Clamp(_roll + _bank, -15f, 15f);
            float armOut = 16f + 6f * speed01 + Mathf.Abs(balance) * 0.6f;
            var rot = _limbTargets;
            rot[0] = Quaternion.Euler(-10f + Mathf.Sin(t * 1.3f) * 3f, 0f, -(armOut - balance * 0.5f));
            rot[1] = Quaternion.Euler(-22f + Mathf.Sin(t * 1.1f + 1f) * 3f, 0f, armOut + balance * 0.5f);
            rot[2] = Quaternion.Euler(Mathf.Lerp(-12f, -64f, _riderTall), 0f, -Mathf.Lerp(legSpread, 9f, _riderTall));
            rot[3] = Quaternion.Euler(Mathf.Lerp(10f, -58f, _riderTall), 0f, Mathf.Lerp(legSpread, 9f, _riderTall));
            float k = 1f - Mathf.Exp(-10f * dt);
            for (int i = 0; i < _riderLimbs.Length; i++)
            {
                var limb = _riderLimbs[i];
                if (limb == null) continue;
                // The sculpted rig's limbs sit at their pivot with an identity rest rotation.
                limb.localRotation = Quaternion.Slerp(limb.localRotation, rot[_riderLimbGroup[i]], k);
            }
        }

        /// <summary>Scarf tails point down the apparent wind (true wind minus the boat's own speed) and flutter.</summary>
        private void StreamScarf(float speed, float dt)
        {
            if (_tailA == null && _tailB == null) return;
            Vector3 trueWind = Vector3.zero;
            var ws = WindSystem.Instance;
            if (ws != null) trueWind = ws.Direction * (ws.strength * 9f);
            Vector3 boatVel = new Vector3(Model.Velocity.X, 0f, Model.Velocity.Y);
            Vector3 apparent = trueWind - boatVel; // where the air flows past the boat
            float strength = Mathf.Clamp01(apparent.magnitude / 9f);
            Vector3 local = _riderBody.InverseTransformDirection(apparent.sqrMagnitude > 1e-4f ? apparent.normalized : Vector3.back);
            float t = Time.time;
            for (int i = 0; i < 2; i++)
            {
                var tail = i == 0 ? _tailA : _tailB;
                if (tail == null) continue;
                float ph = i * 1.7f;
                float flutter = (3f + 14f * strength);
                // Mostly downwind, sagging a little in a light breeze.
                Vector3 dir = (local * (0.3f + 1.6f * strength) + Vector3.down * (1.05f - 0.8f * strength)).normalized;
                var q = Quaternion.FromToRotation(Vector3.down, dir)
                        * Quaternion.Euler(Mathf.Sin(t * (11f + i * 2.3f) + ph) * flutter,
                                           Mathf.Sin(t * 7.3f + ph) * flutter * 0.6f,
                                           Mathf.Sin(t * (13f - i * 1.9f) + ph * 2f) * flutter * 0.8f);
                tail.localRotation = Quaternion.Slerp(tail.localRotation, q, 1f - Mathf.Exp(-14f * dt));
            }
        }

        // ------------------------------------------------------------ gulls

        private void UpdateGulls(float dt)
        {
            if (seaGulls == null) return;
            Vector3 fwd = new Vector3(Mathf.Sin(Model.Heading), 0f, Mathf.Cos(Model.Heading));
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            // The flock's spot drifts slowly from one side of the boat to the other.
            float swing = Mathf.Sin(Time.time * 0.05f);
            Vector3 target = transform.position + right * (gullOffset.x * swing) + fwd * gullOffset.y;
            target.y = OceanSystem.Instance != null ? OceanSystem.Instance.seaLevel : 0f;
            if (!_gullInit || (target - _gullCentre).sqrMagnitude > 200f * 200f) { _gullCentre = target; _gullInit = true; }
            _gullCentre = Vector3.Lerp(_gullCentre, target, 1f - Mathf.Exp(-gullFollow * dt));
            seaGulls.center = _gullCentre;
        }

        // ------------------------------------------------------------ boarding

        public void Board(PlayerController player)
        {
            Occupied = true;
            player.EnterBoat(seat != null ? seat : transform);
            _riderVisual = null; // re-find (the player may have been rebuilt)
            _riderDip = 0f; _riderDipVel = 0f;
            HUD.ShowMessage("Space: raise/lower sail   A/D: steer   Shift: hop   E: go ashore", 5f);
        }

        private void TryLeave(PlayerController player)
        {
            if (player == null) return;
            // Look for land on either side or ahead to step onto.
            var yawRot = Quaternion.Euler(0f, Model.Heading * Mathf.Rad2Deg, 0f);
            Vector3[] dirs = { yawRot * Vector3.right, yawRot * Vector3.left, yawRot * Vector3.forward, yawRot * Vector3.back };
            foreach (var d in dirs)
            {
                for (float dist = 1.5f; dist <= 4f; dist += 0.5f)
                {
                    Vector3 probe = transform.position + d * dist + Vector3.up * 6f;
                    if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 12f, landMask, QueryTriggerInteraction.Ignore) &&
                        !hit.transform.IsChildOf(transform) && hit.normal.y > 0.7f)
                    {
                        float sea = OceanSystem.Instance != null ? OceanSystem.Instance.HeightAt(hit.point) : 0f;
                        if (hit.point.y > sea + 0.1f)
                        {
                            Model.LowerSail();
                            Occupied = false;
                            player.ExitBoat(hit.point + Vector3.up * 0.1f, Model.Heading * Mathf.Rad2Deg);
                            ResetRiderPose();
                            return;
                        }
                    }
                }
            }
            HUD.ShowMessage("Sail closer to land to go ashore.", 2f);
        }

        /// <summary>Hands the scarf and body back to PlayerVisual, which animates them again from the next frame.</summary>
        private void ResetRiderPose()
        {
            if (_riderBody != null) _riderBody.localPosition = Vector3.zero;
            _riderVisual = null;
            _riderBody = _tailA = _tailB = null;
            _riderLimbs = null;
        }
    }
}
