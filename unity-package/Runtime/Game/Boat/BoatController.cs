using GodsRhythm.Core;
using GodsRhythm.Core.Sailing;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Asa's sailboat. Uses <see cref="SailModel"/> for wind-driven speed and steering,
    /// samples the ocean at four hull points for heave, pitch and roll, and handles
    /// boarding and leaving (E near the boat / near shore).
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

        public SailModel Model { get; private set; }
        public bool Occupied { get; private set; }
        /// <summary>True while the bow is pressed against land (the boat was stopped this frame). Effects read it.</summary>
        public bool Beached { get; private set; }
        /// <summary>The optional wake and spray effects on this boat (set up by the scene builder).</summary>
        public BoatWake Wake { get; private set; }

        private float _heaveVel;
        private float _pitch, _roll;
        private float _bank;
        private float _sailAmount;

        private void Awake()
        {
            Model = new SailModel(tuning);
            Model.SetHeading(transform.eulerAngles.y * Mathf.Deg2Rad);
            Model.Hopped += () => GameAudio.Play(GameAudio.Sfx.Jump, transform.position, 1f, 0.7f);
            Model.Splashed += () => { GameAudio.Play(GameAudio.Sfx.Splash, transform.position); ThirdPersonCamera.Instance?.Shake(0.15f); };
            Wake = GetComponent<BoatWake>(); // purely visual; it listens to Model.Splashed itself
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

            float steer = 0f;
            if (Occupied && !(player != null && player.InputLocked)) // no steering during cinematics (e.g. a treasure haul)
            {
                steer = input.Move.x;
                if (input.SailTogglePressed)
                {
                    if (Model.SailUp) Model.LowerSail();
                    else { Model.RaiseSail(); GameAudio.Play(GameAudio.Sfx.SailUp, transform.position); ThirdPersonCamera.Instance?.FovKick(6f); }
                }
                if (input.BoatHopPressed) Model.TryHop();
            }

            if (WindSystem.Instance != null)
                Model.SetWind(WindSystem.Instance.HeadingRadians, WindSystem.Instance.strength);

            Model.Step(Time.deltaTime, steer);

            // Move across the water.
            var v = Model.Velocity;
            Vector3 pos = transform.position + new Vector3(v.X, 0f, v.Y) * Time.deltaTime;

            // Don't sail onto land: stop if the bow would hit something solid.
            Vector3 fwd = new Vector3(Mathf.Sin(Model.Heading), 0f, Mathf.Cos(Model.Heading));
            Beached = false;
            if (Model.Speed > 0.1f && Physics.Raycast(transform.position + Vector3.up * 0.4f, fwd, out RaycastHit hit,
                    halfLength + Model.Speed * Time.deltaTime + 0.2f, landMask, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform))
            {
                pos = transform.position;
                Model.LowerSail();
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
        }

        private void Float(ref Vector3 pos)
        {
            var ocean = OceanSystem.Instance;
            float yaw = Model.Heading * Mathf.Rad2Deg;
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

            float dt = Time.deltaTime;
            if (Model.Airborne)
            {
                pos.y = water + Model.Height;
            }
            else
            {
                // Spring-damper heave toward the water surface.
                float k = 60f, c = 12f;
                float accel = (water - pos.y) * k - _heaveVel * c;
                _heaveVel += accel * dt;
                pos.y += _heaveVel * dt;
            }

            float wantPitch = Mathf.Atan2(hB - hF, halfLength * 2f) * Mathf.Rad2Deg;
            float wantRoll = Mathf.Atan2(hL - hR, halfWidth * 2f) * Mathf.Rad2Deg;
            if (Model.Airborne) wantPitch = -Mathf.Clamp(Model.VerticalVelocity * 2f, -15f, 15f);
            _pitch = Mathf.Lerp(_pitch, wantPitch, 1f - Mathf.Exp(-6f * dt));
            _roll = Mathf.Lerp(_roll, wantRoll, 1f - Mathf.Exp(-6f * dt));
            // Bank into turns.
            _bank = Mathf.Lerp(_bank, -Model.Tiller * Mathf.Clamp01(Model.Speed / 8f) * 12f, 1f - Mathf.Exp(-4f * dt));

            transform.rotation = Quaternion.Euler(_pitch, yaw, _roll + _bank);
        }

        public void Board(PlayerController player)
        {
            Occupied = true;
            player.EnterBoat(seat != null ? seat : transform);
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
                            return;
                        }
                    }
                }
            }
            HUD.ShowMessage("Sail closer to land to go ashore.", 2f);
        }
    }
}
