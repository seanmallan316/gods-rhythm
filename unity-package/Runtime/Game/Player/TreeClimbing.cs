using GodsRhythm.Core;
using GodsRhythm.Core.Locomotion;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Tree climbing for Asa: palms and broadleaf trees (any <see cref="FoliageInteraction"/> the builder marked
    /// <c>climbable</c>). It works like the ladder: <see cref="PlayerController"/> hands over control and the motor
    /// idles in <see cref="MoveState.Climbing"/> while this drives Asa frame by frame.
    ///
    /// Grab a trunk by pressing Interact next to it, or by pushing into it while jumping or falling past it.
    /// On the trunk: stick up / down climbs (arm over arm, each pull a little surge), left / right circles the
    /// trunk (screen-relative), Jump leaps off backwards, Roll / Hop lets go. Pushing up at the top pulls Asa up
    /// into the crown, where he perches: the stick turns him, Jump leaps from the treetop, Roll / Hop climbs
    /// back down. Leaves trickle from the canopy as he climbs, and bigger bursts fall when he grabs, pulls up
    /// through the crown or kicks off. While held, <see cref="PlayerController.IsClimbing"/> is true, so the staff
    /// is slung on his back, saving waits, and nothing else takes the Interact button.
    ///
    /// Also listens for bonks (rolling into a trunk) and hard landings beside a tree, which shake loose a burst
    /// of leaves (running into a trunk and staff hits are handled by FoliageInteraction itself).
    ///
    /// Added to the player at runtime by PlayerController.Awake, so existing scenes need no rebuild for the
    /// component itself; trees only become climbable once the scene builder has given them trunk data.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TreeClimbing : MonoBehaviour
    {
        [Tooltip("Climbing speed along the trunk at full stick (m/s, averaged over the arm-over-arm surges).")]
        public float climbSpeed = 1.5f;
        [Tooltip("Sliding back down is a little quicker than climbing up.")]
        public float descendSpeedScale = 1.3f;
        [Tooltip("Speed around the trunk at full stick (m/s of arc).")]
        public float circleSpeed = 1.4f;
        [Tooltip("Arm-over-arm cycles per metre moved (sets the climbing rhythm).")]
        public float strokesPerMetre = 1.2f;
        [Tooltip("How far from the bark Asa can grab the trunk (m, beyond his own radius).")]
        public float grabReach = 0.75f;
        [Tooltip("Leaves shaken loose from the canopy per metre climbed or circled.")]
        public float leavesPerMetre = 1.6f;
        [Tooltip("Leaping off the trunk backwards: horizontal and upward speed (m/s).")]
        public float leapBack = 3.6f, leapUp = 5.5f;
        [Tooltip("Leaping from a perch in the crown: horizontal and upward speed (m/s).")]
        public float perchLeapForward = 4f, perchLeapUp = 6.5f;

        private enum Phase { None, Mount, Climb, PullUp, Perch, Descend }

        /// <summary>Holding a trunk or perched in a crown (PlayerController counts this as climbing).</summary>
        public bool IsActive => _phase != Phase.None;
        /// <summary>Standing in the crown at the top of a tree.</summary>
        public bool IsPerched => _phase == Phase.Perch;
        /// <summary>The tree Asa is on, or null.</summary>
        public FoliageInteraction CurrentTree => _tree;
        /// <summary>A climbable trunk Asa is standing next to this frame (for hints), or null.</summary>
        public FoliageInteraction TreeInReach { get; private set; }
        /// <summary>How many times Asa has grabbed a trunk this session (the hints stop after a few).</summary>
        public int ClimbCount { get; private set; }

        private PlayerController _pc;
        private PlayerVisual _vis;
        private Phase _phase;
        private FoliageInteraction _tree, _pending;
        private bool _pendingFromAir;
        private float _t, _tMin, _tMax;         // where on the trunk (0 foot .. 1 crown) and the climbable range
        private Vector3 _out = Vector3.forward;  // horizontal unit vector from the trunk's centre line out to Asa
        private float _stroke;                   // arm-over-arm phase, in cycles (drives the pose and the surges)
        private float _leafMeter;                // metres moved since the last leaf fell, in leaves
        private float _cooldown;                 // no regrab right after letting go
        private float _moveT, _moveDur;          // mount / pull-up / climb-down transitions
        private Vector3 _moveFrom, _moveTo;
        private float _hintTime = -999f;
        private FoliageInteraction _hintTree;
        private bool _climbHintShown, _perchHintShown;
        private bool _subscribed;
        private Vector3 _lastPos;                // where Tick left him last frame (to notice being moved)
        private bool _hasLast;

        private void Awake()
        {
            _pc = GetComponent<PlayerController>();
            _vis = GetComponentInChildren<PlayerVisual>();
        }

        private void Start()
        {
            // The motor exists once PlayerController.Awake has run.
            if (_pc != null && _pc.Motor != null)
            {
                _pc.Motor.Bonked += OnBonked;
                _pc.Motor.Landed += OnLanded;
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && _pc != null && _pc.Motor != null)
            {
                _pc.Motor.Bonked -= OnBonked;
                _pc.Motor.Landed -= OnLanded;
            }
        }

        private void Update()
        {
            if (_cooldown > 0f) _cooldown -= Time.deltaTime;
        }

        private void LateUpdate()
        {
            // Boarded the boat some other way while holding a tree (a cutscene): just forget the tree.
            if (_phase != Phase.None && _pc != null && _pc.IsOnBoat) End();

            // A first-time hint near a climbable trunk (ContextPrompt has no tree line, so it goes through HUD).
            var tree = TreeInReach;
            TreeInReach = null; // PlayerController refreshes it every frame it checks
            if (tree == null || _phase != Phase.None || ClimbCount >= 2 || tree == _hintTree) return;
            if (Time.unscaledTime - _hintTime < 45f || DialogueBox.IsOpen || HUD.IsMenuOpen || TitleScreen.Active) return;
            _hintTree = tree;
            _hintTime = Time.unscaledTime;
            HUD.ShowMessage("Press " + GameInput.InteractKey + " to climb the tree (or jump at the trunk)", 3.5f);
        }

        // =====================================================================
        // Starting (called by PlayerController on its normal movement path)
        // =====================================================================

        /// <summary>
        /// True if Asa should grab a trunk now: Interact pressed next to one while on the ground, or pushing
        /// into one in the air. PlayerController then calls its own hold set-up and <see cref="Begin"/>.
        /// </summary>
        public bool WantsToStart(InputFrame raw, Vector3 worldMove)
        {
            TreeInReach = null;
            if (_phase != Phase.None || _pc == null || _pc.IsOnBoat || _pc.InputLocked) return false;
            var st = _pc.Motor.State;
            bool grounded = st == MoveState.Grounded || st == MoveState.Landing || st == MoveState.Skid;
            bool air = st == MoveState.Air;
            if (!grounded && !air) return false;

            Vector3 feet = transform.position;
            var tree = FoliageInteraction.NearestTree(feet, _pc.Controller.radius + grabReach, true);
            if (tree == null) return false;
            // Between the foot of the trunk and the top of the climbable part.
            if (feet.y < tree.TrunkPoint(0f).y - 0.6f || feet.y > ClimbTopFeetY(tree) + 0.2f) return false;
            if (grounded) TreeInReach = tree;
            if (_cooldown > 0f || raw.HelixHeld) return false;

            float tAt = tree.TrunkParamAtHeight(feet.y + 0.9f);
            Vector3 toward = tree.TrunkPoint(tAt) - feet;
            toward.y = 0f;
            if (toward.sqrMagnitude < 1e-4f) return false;
            toward.Normalize();
            Vector3 facing = new Vector3(Mathf.Sin(_pc.Motor.Heading), 0f, Mathf.Cos(_pc.Motor.Heading));

            if (grounded)
            {
                if (!raw.InteractPressed) return false;
                if (OtherInteractTarget()) return false; // talking, boarding, opening and hiding win the button
            }
            else
            {
                // In the air: push into the trunk to catch it (a jump at the tree, or dropping past it).
                if (_pc.Motor.VerticalVelocity > 2.5f) return false; // grab near the top of the jump, not on take-off
                if (worldMove.magnitude < 0.3f || Vector3.Dot(worldMove.normalized, toward) < 0.55f) return false;
                if (Vector3.Dot(facing, toward) < 0.2f) return false;
            }
            _pending = tree;
            _pendingFromAir = air;
            return true;
        }

        /// <summary>Something else wants the Interact button here (the same checks as ContextPrompt).</summary>
        private bool OtherInteractTarget()
        {
            if (DialogueBox.IsOpen || TitleScreen.Active || HUD.IsMenuOpen) return true;
            Vector3 p = transform.position;
            return WorldQuery.FreeBoatInReach(p) != null || Villager.FindTalkable(_pc) != null ||
                   CastPresence.FindTalkable(_pc) != null || TreasureChest.FindOpenable(_pc) != null ||
                   HidingSpot.FindEnterable(_pc) != null;
        }

        /// <summary>Grabs the trunk chosen by <see cref="WantsToStart"/> (PlayerController has already turned
        /// off the character controller, crouch and lock-on).</summary>
        public void Begin()
        {
            var tree = _pending;
            _pending = null;
            if (tree == null)
            {
                // Should not happen; undo the controller hand-over so Asa can't get stuck.
                _pc.Controller.enabled = true;
                return;
            }
            _tree = tree;
            _tMin = tree.TrunkParamAtHeight(tree.TrunkPoint(0f).y + 0.2f);
            _tMax = Mathf.Max(_tMin, tree.TrunkParamAtHeight(ClimbTopFeetY(tree)));

            Vector3 feet = transform.position;
            // From the ground the first pull lifts the feet clear; in the air he catches the trunk where he is.
            _t = Mathf.Clamp(tree.TrunkParamAtHeight(feet.y + (_pendingFromAir ? 0f : 0.25f)), _tMin, _tMax);
            Vector3 axis = tree.TrunkPoint(_t);
            _out = feet - axis;
            _out.y = 0f;
            if (_out.sqrMagnitude < 1e-4f) _out = -new Vector3(Mathf.Sin(_pc.Motor.Heading), 0f, Mathf.Cos(_pc.Motor.Heading));
            _out.Normalize();

            _pc.Motor.BeginHold(HeadingOf(-_out));
            _stroke = 0f;
            _leafMeter = 0f;
            ClimbCount++;
            StartMove(Phase.Mount, ClimbPosition(), _pendingFromAir ? 0.1f : 0.2f);
            GameAudio.Play(GameAudio.Sfx.Climb, feet, 0.6f);
            // Grabbing the trunk (harder when catching it mid-jump) shakes a few leaves loose.
            tree.ShedLeaves(_pendingFromAir ? Random.Range(3, 6) : Random.Range(1, 3), _pendingFromAir ? 0.5f : 0.25f, -_out);

            if (!_climbHintShown)
            {
                _climbHintShown = true;
                HUD.ShowMessage("Stick: climb and circle the trunk   " + GameInput.JumpKey + ": leap off   " +
                                GameInput.HopKey + ": let go", 4f);
            }
        }

        // =====================================================================
        // Per frame (called by PlayerController while IsActive)
        // =====================================================================

        public void Tick(InputFrame raw, float dt)
        {
            var tree = _tree;
            // Safety: the motor left the hold (a hit knocked Asa off, a respawn or a cutscene moved him), or the
            // tree went away: let go where he is, so the hold can never stick and lock out talking or saving.
            if (tree == null || !tree.isActiveAndEnabled || _pc.Motor.State != MoveState.Climbing || _pc.IsOnBoat)
            {
                Abort();
                return;
            }
            if (_phase == Phase.Climb || _phase == Phase.Perch)
            {
                Vector3 expect = _phase == Phase.Perch ? tree.PerchPosition : ClimbPosition();
                if ((transform.position - expect).sqrMagnitude > 2.5f * 2.5f) { Abort(); return; }
            }
            // Something moved Asa since the last frame here (a teleport, respawn or cutscene), in any phase,
            // including the short mount / pull-up / climb-down moves that would otherwise drag him back.
            if (_hasLast && (transform.position - _lastPos).sqrMagnitude > 2.5f * 2.5f) { Abort(); return; }
            // Letting go or leaping off also works during the first moments of a grab.
            if (_phase == Phase.Mount)
            {
                if (raw.JumpPressed) { LeapOffTrunk(); return; }
                if (raw.RollPressed) { Release(_out * 0.8f, 0f); return; }
            }

            switch (_phase)
            {
                case Phase.Mount:
                case Phase.PullUp:
                case Phase.Descend:
                    UpdateMove(dt);
                    break;
                case Phase.Climb:
                    UpdateClimb(raw, dt);
                    break;
                case Phase.Perch:
                    UpdatePerch(raw, dt);
                    break;
            }
            if (_phase == Phase.None) return; // let go this frame: PlayerController's normal path takes over
            UpdatePose(dt);
            _lastPos = transform.position;
            _hasLast = true;
        }

        private void UpdateClimb(InputFrame raw, float dt)
        {
            var tree = _tree;
            // Jump pushes off backwards; roll / hop just lets go.
            if (raw.JumpPressed) { LeapOffTrunk(); return; }
            if (raw.RollPressed) { Release(_out * 0.8f, 0f); return; }

            float v = raw.Move.y; // the stick itself, not camera-relative: up is up on a trunk
            float side = SideInput(raw);
            if (v > 0.35f && _t >= _tMax - 1e-4f) { StartPullUp(); return; }
            if (v < -0.35f && _t <= _tMin + 1e-4f) { StepOffBottom(); return; }
            if (Mathf.Abs(v) < 0.2f && Mathf.Abs(side) < 0.2f) return;

            // Arm over arm: each hand's pull is a surge, easing off while the other hand reaches up
            // (sin^2 peaks twice per cycle, averaging 1 so climbSpeed is the mean speed).
            float s = Mathf.Sin(_stroke * Mathf.PI * 2f);
            float surge = 0.25f + 1.5f * s * s;
            float len = Mathf.Max(0.5f, tree.TrunkLength);
            float moved = 0f;
            if (Mathf.Abs(v) >= 0.2f)
            {
                float speed = climbSpeed * Mathf.Abs(v) * (v < 0f ? descendSpeedScale : 1f);
                float nt = Mathf.Clamp(_t + Mathf.Sign(v) * speed * surge * dt / len, _tMin, _tMax);
                moved += Mathf.Abs(nt - _t) * len;
                _t = nt;
            }
            if (Mathf.Abs(side) >= 0.2f)
            {
                float r = tree.TrunkRadiusAt(_t) + _pc.Controller.radius;
                float arc = side * circleSpeed * surge * dt;
                Vector3 right = Vector3.Cross(Vector3.up, -_out); // Asa faces the trunk
                _out = (_out + right * (arc / Mathf.Max(0.2f, r))).normalized;
                moved += Mathf.Abs(arc);
            }
            if (moved <= 0f) return;

            float before = _stroke;
            _stroke += moved * strokesPerMetre;
            transform.position = ClimbPosition();
            _pc.Motor.SetHeading(HeadingOf(-_out));

            // Each hand-hold (half a cycle): a scrape of bark and a small shiver through the tree.
            if (Mathf.Floor(before * 2f) != Mathf.Floor(_stroke * 2f))
            {
                bool leftHand = (Mathf.FloorToInt(_stroke * 2f) & 1) == 0;
                GameAudio.Play(GameAudio.Sfx.FootstepWood, transform.position + Vector3.up * 1.4f, 0.45f, leftHand ? 0.92f : 1.04f);
                tree.ShedLeaves(0, 0.12f, -_out);
            }
            // A steady trickle of leaves tied to how far he moves.
            _leafMeter += moved * leavesPerMetre;
            if (_leafMeter >= 1f)
            {
                int n = Mathf.Min(3, Mathf.FloorToInt(_leafMeter));
                _leafMeter -= n;
                tree.ShedLeaves(n, 0f, -_out);
            }
        }

        private void UpdatePerch(InputFrame raw, float dt)
        {
            var tree = _tree;
            var cam = ThirdPersonCamera.Instance;
            Vector3 move = cam != null ? cam.CameraRelative(raw.Move) : new Vector3(raw.Move.x, 0f, raw.Move.y);
            move.y = 0f;

            if (raw.JumpPressed)
            {
                // Leap from the treetop: the way the stick points, or the way he faces.
                Vector3 dir = move.sqrMagnitude > 0.09f ? move.normalized
                    : new Vector3(Mathf.Sin(_pc.Motor.Heading), 0f, Mathf.Cos(_pc.Motor.Heading));
                _pc.Motor.SetHeading(HeadingOf(dir));
                tree.Bump(0.55f, -dir, Random.Range(5, 9)); // the crown springs back as he kicks off
                GameAudio.Play(GameAudio.Sfx.Jump, transform.position);
                if (_vis != null) _vis.Stretch();
                Release(dir * perchLeapForward, perchLeapUp);
                return;
            }
            if (raw.RollPressed) { StartDescend(); return; }

            // The crown is too small to walk about on: the stick turns him on the spot, rustling the leaves.
            if (move.sqrMagnitude > 0.09f)
            {
                float cur = _pc.Motor.Heading * Mathf.Rad2Deg;
                float want = HeadingOf(move) * Mathf.Rad2Deg;
                float next = Mathf.MoveTowardsAngle(cur, want, 300f * dt);
                _pc.Motor.SetHeading(next * Mathf.Deg2Rad);
                _leafMeter += Mathf.Abs(Mathf.DeltaAngle(cur, next)) * 0.01f;
                if (_leafMeter >= 1f) { _leafMeter -= 1f; tree.ShedLeaves(1, 0.1f, move.normalized); }
            }
            transform.position = tree.PerchPosition;
        }

        // =====================================================================
        // Transitions
        // =====================================================================

        private void StartMove(Phase phase, Vector3 to, float duration)
        {
            _phase = phase;
            _moveFrom = transform.position;
            _moveTo = to;
            _moveT = 0f;
            _moveDur = Mathf.Max(0.05f, duration);
        }

        private void UpdateMove(float dt)
        {
            _moveT += dt;
            float u = Mathf.Clamp01(_moveT / _moveDur);
            Vector3 a = _moveFrom, b = _moveTo;
            if (_phase == Phase.PullUp)
            {
                // Rise first, then over onto the perch (the same shape as the ledge pull-up).
                float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.7f));
                float fw = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.4f) / 0.6f));
                transform.position = new Vector3(Mathf.Lerp(a.x, b.x, fw), Mathf.Lerp(a.y, b.y, up), Mathf.Lerp(a.z, b.z, fw));
                _stroke += dt * 1.8f; // keep hauling, arm over arm
            }
            else if (_phase == Phase.Descend)
            {
                // Step off the crown first, then lower himself onto the trunk.
                float fw = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.6f));
                float down = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.3f) / 0.7f));
                transform.position = new Vector3(Mathf.Lerp(a.x, b.x, fw), Mathf.Lerp(a.y, b.y, down), Mathf.Lerp(a.z, b.z, fw));
                _stroke += dt * 1.5f;
            }
            else transform.position = Vector3.Lerp(a, b, Mathf.SmoothStep(0f, 1f, u));

            if (u < 1f) return;
            transform.position = b;
            if (_phase == Phase.PullUp)
            {
                _phase = Phase.Perch;
                _leafMeter = 0f;
                GameAudio.Play(GameAudio.Sfx.Land, transform.position, 0.4f, 1.15f);
                if (!_perchHintShown)
                {
                    _perchHintShown = true;
                    HUD.ShowMessage(GameInput.JumpKey + ": leap from the treetop   " + GameInput.HopKey + ": climb back down", 4f);
                }
            }
            else _phase = Phase.Climb;
        }

        private void StartPullUp()
        {
            var tree = _tree;
            Vector3 perch = tree.PerchPosition;
            float h = Mathf.Max(0.3f, perch.y - transform.position.y);
            StartMove(Phase.PullUp, perch, 0.45f + 0.16f * h);
            if (_vis != null) _vis.Climb(_moveDur);
            GameAudio.Play(GameAudio.Sfx.Climb, transform.position + Vector3.up * 1.2f, 0.8f);
            // Pushing up through the canopy: the whole crown shakes and leaves pour down.
            tree.Rustle(0.55f, -_out, Random.Range(6, 10), 0f, true);
        }

        private void StartDescend()
        {
            var tree = _tree;
            // Back down onto the side of the trunk he is facing away from (he turns to face the trunk).
            Vector3 facing = new Vector3(Mathf.Sin(_pc.Motor.Heading), 0f, Mathf.Cos(_pc.Motor.Heading));
            Vector3 axisTop = tree.TrunkPoint(_tMax);
            Vector3 o = transform.position - axisTop;
            o.y = 0f;
            _out = o.sqrMagnitude > 0.04f ? o.normalized : -facing;
            _t = _tMax;
            _pc.Motor.SetHeading(HeadingOf(-_out));
            StartMove(Phase.Descend, ClimbPosition(), 0.6f);
            GameAudio.Play(GameAudio.Sfx.Climb, transform.position, 0.5f, 1.05f);
            tree.Rustle(0.35f, _out, Random.Range(3, 6), 0f, true);
        }

        private void LeapOffTrunk()
        {
            var tree = _tree;
            Vector3 back = _out;
            tree.Bump(0.5f, -_out, Random.Range(4, 8)); // the kick-off shakes the tree
            GameAudio.Play(GameAudio.Sfx.Jump, transform.position);
            if (_vis != null) _vis.Stretch();
            _pc.Motor.SetHeading(HeadingOf(back)); // turn away from the trunk as he springs off
            Release(back * leapBack, leapUp);
        }

        private void StepOffBottom()
        {
            Vector3 p = transform.position + _out * 0.08f;
            if (Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 0.9f, _pc.groundMask, QueryTriggerInteraction.Ignore))
            {
                float heading = HeadingOf(-_out);
                transform.position = hit.point + Vector3.up * 0.03f;
                End();
                _cooldown = 0.5f;
                _pc.Controller.enabled = true;
                _pc.Motor.Teleport(heading);
            }
            else Release(_out * 0.5f, 0f); // no ground right below (a trunk on a slope): just drop
        }

        /// <summary>Lets go into the air with the given velocity.</summary>
        private void Release(Vector3 horizontal, float up)
        {
            End();
            _cooldown = 0.6f;
            _pc.Controller.enabled = true;
            _pc.Motor.ReleaseHold(new Float2(horizontal.x, horizontal.z), up);
        }

        /// <summary>Drops the tree without touching the motor (it was already moved on by something else).</summary>
        private void Abort()
        {
            End();
            _cooldown = 0.5f;
            if (_pc == null || _pc.IsOnBoat) return;
            _pc.Controller.enabled = true;
            // If the motor is still in the hold (he was moved, the tree vanished), hand it back falling: otherwise
            // he would hang in the air "climbing" nothing, unable to act.
            if (_pc.Motor != null && _pc.Motor.State == MoveState.Climbing) _pc.Motor.ReleaseHold(new Float2(0f, 0f), 0f);
        }

        private void End()
        {
            _phase = Phase.None;
            _tree = null;
            _pending = null;
            _hasLast = false;
        }

        // =====================================================================
        // Pose and geometry
        // =====================================================================

        private void UpdatePose(float dt)
        {
            var tree = _tree;
            var visual = _pc.visual;
            bool perched = _phase == Phase.Perch;
            if (visual != null)
            {
                // Hugging the trunk: the body leans along it (a lot on a leaning palm, never lying flat) and
                // presses in closer than the controller's radius allows.
                float hug = 1f;
                if (_phase == Phase.PullUp) hug = 1f - Mathf.Clamp01(_moveT / _moveDur);
                else if (_phase == Phase.Descend) hug = Mathf.Clamp01(_moveT / _moveDur);
                else if (perched) hug = 0f;
                Vector3 tan = Vector3.Slerp(Vector3.up, tree.TrunkTangent(_t), 0.85f * hug);
                Quaternion yaw = Quaternion.Euler(0f, _pc.Motor.Heading * Mathf.Rad2Deg, 0f);
                Quaternion want = Quaternion.FromToRotation(Vector3.up, tan) * yaw;
                visual.rotation = Quaternion.Slerp(visual.rotation, want, 1f - Mathf.Exp(-14f * dt));
                float pressIn = Mathf.Max(0f, _pc.Controller.radius - 0.2f) * hug;
                visual.position = transform.position - _out * pressIn;
            }
            if (_vis != null)
            {
                if (!perched) _vis.SetTreeClimb(_stroke);
                _vis.SetMotion(0f, perched ? MoveState.Grounded : MoveState.Climbing, dt);
            }
        }

        /// <summary>Where Asa's root goes on the trunk at (_t, _out): off the bark by his radius, measured square
        /// to the trunk so he keeps the same distance on a leaning palm.</summary>
        private Vector3 ClimbPosition()
        {
            var tree = _tree;
            Vector3 axis = tree.TrunkPoint(_t);
            Vector3 tan = tree.TrunkTangent(_t);
            Vector3 perp = _out - tan * Vector3.Dot(_out, tan);
            perp = perp.sqrMagnitude > 1e-4f ? perp.normalized : _out;
            return axis + perp * (tree.TrunkRadiusAt(_t) + _pc.Controller.radius + 0.03f);
        }

        /// <summary>Highest the feet go on the trunk: hands just under where the crown starts.</summary>
        private static float ClimbTopFeetY(FoliageInteraction tree)
        {
            float top = tree.TrunkPoint(1f).y, perch = tree.PerchPosition.y;
            return Mathf.Max(tree.TrunkPoint(0f).y + 0.3f, Mathf.Min(top - 1.35f, perch - 1.6f));
        }

        /// <summary>Sideways stick, screen-relative: pushing right moves Asa right on screen whichever side of
        /// the trunk the camera is on (falls back to the raw stick when the camera looks along his side).</summary>
        private float SideInput(InputFrame raw)
        {
            float x = raw.Move.x;
            if (Mathf.Abs(x) < 0.01f) return 0f;
            var cam = ThirdPersonCamera.Instance;
            if (cam == null) return x;
            Vector3 w = cam.CameraRelative(new Vector2(x, 0f));
            w.y = 0f;
            Vector3 right = Vector3.Cross(Vector3.up, -_out);
            float s = Vector3.Dot(w, right);
            return Mathf.Abs(s) < 0.3f * Mathf.Abs(x) ? x : Mathf.Clamp(s, -1f, 1f);
        }

        private static float HeadingOf(Vector3 dir) => Mathf.Atan2(dir.x, dir.z);

        // =====================================================================
        // Bumps: rolling into a trunk, landing hard beside one
        // =====================================================================

        private void OnBonked()
        {
            if (_phase != Phase.None || _pc == null) return;
            Vector3 p = transform.position;
            var tree = FoliageInteraction.NearestTree(p, _pc.Controller.radius + 0.6f, false);
            if (tree == null) return;
            Vector3 dir = tree.TrunkPoint(0f) - p;
            tree.Bump(0.85f, dir, Random.Range(7, 12));
        }

        private void OnLanded(FallOutcome outcome, float height)
        {
            if (height < 1.2f || _pc == null || _pc.IsOnBoat) return;
            Vector3 p = transform.position;
            var tree = FoliageInteraction.NearestTree(p, _pc.Controller.radius + 0.8f, false);
            if (tree == null) return;
            Vector3 dir = tree.TrunkPoint(0f) - p;
            tree.Bump(Mathf.Clamp01(0.35f + height * 0.08f), dir, Mathf.Clamp(Mathf.RoundToInt(3f + height), 4, 10));
        }
    }
}
