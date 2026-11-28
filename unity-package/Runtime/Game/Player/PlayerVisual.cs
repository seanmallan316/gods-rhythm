using GodsRhythm.Core.Locomotion;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Placeholder Asa built from simple shapes until a real model exists, with
    /// procedural squash-and-stretch, running bob, lean, roll spin and hurt flash.
    /// Swap in a rigged model later by replacing the "Body" child.
    /// </summary>
    public sealed class PlayerVisual : MonoBehaviour
    {
        public Material skinMaterial;
        public Material tunicMaterial;
        public Material hairMaterial;
        public Material scarfMaterial;
        public Material eyeMaterial;
        [Tooltip("Optional: eye whites (falls back to the skin material).")]
        public Material eyeWhiteMaterial;
        [Tooltip("Optional: boots and belt (falls back to the hair material).")]
        public Material leatherMaterial;

        private Transform _body;
        private Transform _scarfTail;
        private Vector3 _scale = Vector3.one;
        private Vector3 _scaleVel;
        private float _bobPhase;
        private float _rollTimer, _rollDuration;
        private float _flashTimer;
        private Renderer[] _renderers;
        private Transform[] _eyes;
        private Vector3[] _eyeScale;
        private float _nextBlink, _blinkT = -1f;
        private float _breathPhase;

        // ---- Procedural "feel" layer (lean, bank, head counter-tilt, limb swing, springy squash) ----
        private PlayerController _pc;
        private SwordController _sword;
        private Vector3 _scaleTarget = Vector3.one;
        private float _prevYaw, _yawRate, _bank;
        private float _prevSpeed01, _accel;
        private float _lastAirVy;
        private bool _footSide;
        // Limb parts swing around a shoulder / hip pivot (groups: 0 arm L, 1 arm R, 2 leg L, 3 leg R).
        private Transform[] _limbs;
        private Vector3[] _limbPos;
        private Quaternion[] _limbRot;
        private int[] _limbGroup;
        private readonly Vector3[] _groupPivot = new Vector3[4];
        private readonly Quaternion[] _groupRot = new Quaternion[4];
        private float _stride, _air, _swim, _tuck, _swordArm;
        // Head parts tilt together around the neck.
        private Transform[] _headParts;
        private Vector3[] _headPos;
        private Quaternion[] _headRot;
        private Quaternion _headQ = Quaternion.identity;
        private static readonly Vector3 NeckPivot = new Vector3(0f, 0.84f, 0f);
        private static readonly Color WaterSplashColor = new Color(0.32f, 0.42f, 0.48f);

        // Squash spring: stiff and a little under-damped so it overshoots once and settles (springy, not floaty).
        private const float SpringStiffness = 320f;
        private const float SpringDamping = 15f;

        private static float Smooth(float rate, float dt) => 1f - Mathf.Exp(-rate * dt);

        private void Awake()
        {
            if (transform.Find("Body") == null) Build();
            _body = transform.Find("Body");
            _scarfTail = _body != null ? _body.Find("ScarfTail") : null;
            _renderers = GetComponentsInChildren<Renderer>();
            _pc = GetComponentInParent<PlayerController>();
            _sword = GetComponentInParent<SwordController>();
            _prevYaw = transform.eulerAngles.y;
            CollectRig();
            // Eye parts close together when Asa blinks.
            var names = new[] { "EyeL", "EyeR", "EyeWhiteL", "EyeWhiteR" };
            _eyes = new Transform[names.Length];
            _eyeScale = new Vector3[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                _eyes[i] = _body != null ? _body.Find(names[i]) : null;
                if (_eyes[i] != null) _eyeScale[i] = _eyes[i].localScale;
            }
            _nextBlink = Time.time + Random.Range(1.5f, 4f);
        }

        /// <summary>Finds the limb and head parts made by <see cref="Build"/> and remembers their rest pose.</summary>
        private void CollectRig()
        {
            _limbs = new Transform[0];
            _headParts = new Transform[0];
            if (_body == null) return;

            // Limbs: sleeve + arm + hand swing from the shoulder; leg + boot from the hip.
            var limbNames = new[] { "Sleeve", "Arm", "Hand", "Leg", "Boot" };
            var limbs = new System.Collections.Generic.List<Transform>();
            var groups = new System.Collections.Generic.List<int>();
            for (int s = 0; s < 2; s++)
            {
                string side = s == 0 ? "L" : "R";
                for (int n = 0; n < limbNames.Length; n++)
                {
                    var t = _body.Find(limbNames[n] + side);
                    if (t == null) continue;
                    limbs.Add(t);
                    groups.Add(n < 3 ? s : 2 + s);
                }
            }
            _limbs = limbs.ToArray();
            _limbGroup = groups.ToArray();
            _limbPos = new Vector3[_limbs.Length];
            _limbRot = new Quaternion[_limbs.Length];
            for (int i = 0; i < _limbs.Length; i++) { _limbPos[i] = _limbs[i].localPosition; _limbRot[i] = _limbs[i].localRotation; }
            _groupPivot[0] = new Vector3(-0.24f, 0.68f, 0f);
            _groupPivot[1] = new Vector3(0.24f, 0.68f, 0f);
            _groupPivot[2] = new Vector3(-0.1f, 0.34f, 0f);
            _groupPivot[3] = new Vector3(0.1f, 0.34f, 0f);

            // Head: every direct child above the neck (head, face, ears, eyes, brows, hair, fringe, cowlick).
            var head = new System.Collections.Generic.List<Transform>();
            for (int i = 0; i < _body.childCount; i++)
            {
                var c = _body.GetChild(i);
                if (c.localPosition.y > 0.88f) head.Add(c);
            }
            _headParts = head.ToArray();
            _headPos = new Vector3[_headParts.Length];
            _headRot = new Quaternion[_headParts.Length];
            for (int i = 0; i < _headParts.Length; i++) { _headPos[i] = _headParts[i].localPosition; _headRot[i] = _headParts[i].localRotation; }
        }

        /// <summary>Footstep sound for the surface underfoot: wood on the dock and boards, grass elsewhere, splashes in shallow water.</summary>
        private void Footstep(float speed01)
        {
            Vector3 p = transform.position;
            _footSide = !_footSide;
            var ocean = OceanSystem.Instance;
            if (ocean != null)
            {
                float depth = ocean.HeightAt(p) - p.y;
                if (depth > 0.02f && depth < 0.95f) { WaterStep(p, depth, Mathf.Clamp01(speed01)); return; }
            }
            bool wood = Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 1f, ~0, QueryTriggerInteraction.Ignore) &&
                        (hit.collider.name.Contains("Dock") || hit.collider.name.Contains("Plank") || hit.collider.name.Contains("Step"));
            GameAudio.Play(wood ? GameAudio.Sfx.FootstepWood : GameAudio.Sfx.Footstep, p, Mathf.Lerp(0.55f, 1f, speed01));
            // Sprinting kicks up a little dust now and then (not on the boards).
            if (!wood && speed01 > 0.75f && Random.value < 0.45f) GameFX.Dust(p, 1, 0.2f, 0.5f);
        }

        /// <summary>A footfall in shallow water: a little pale splash kicked back off the stepping foot and a quiet, bright splash.</summary>
        private void WaterStep(Vector3 p, float depth, float speed01)
        {
            Vector3 fwd = transform.forward;
            Vector3 foot = p + transform.right * (_footSide ? 0.1f : -0.1f) + fwd * 0.12f;
            foot.y = p.y + depth; // at the water surface
            float deep = Mathf.InverseLerp(0.02f, 0.6f, depth);
            int count = Mathf.RoundToInt(Mathf.Lerp(3f, 6f, speed01) + deep * 3f);
            // Sparks fling away from the second point, so this kicks the droplets backwards.
            GameFX.Sparks(foot, foot + fwd * 0.5f, WaterSplashColor, count, Mathf.Lerp(1.8f, 3.2f, speed01));
            GameAudio.Play(GameAudio.Sfx.Splash, foot, Mathf.Lerp(0.14f, 0.28f, speed01) * (0.8f + deep * 0.5f), Random.Range(1.3f, 1.55f));
        }

        /// <summary>Water depth over the feet right now (0 when dry or there is no ocean).</summary>
        private float WaterDepth()
        {
            var ocean = OceanSystem.Instance;
            if (ocean == null) return 0f;
            Vector3 p = transform.position;
            return Mathf.Max(0f, ocean.HeightAt(p) - p.y);
        }

        /// <summary>Blinks every few seconds (occasionally a double blink).</summary>
        private void UpdateBlink()
        {
            if (_eyes == null) return;
            if (_blinkT < 0f && Time.time >= _nextBlink) _blinkT = 0f;
            float open = 1f;
            if (_blinkT >= 0f)
            {
                _blinkT += Time.deltaTime;
                const float dur = 0.14f;
                open = Mathf.Abs(_blinkT / dur * 2f - 1f); // 1 -> 0 -> 1
                if (_blinkT >= dur)
                {
                    _blinkT = -1f;
                    open = 1f;
                    _nextBlink = Time.time + (Random.value < 0.15f ? 0.18f : Random.Range(2f, 5.5f));
                }
            }
            for (int i = 0; i < _eyes.Length; i++)
                if (_eyes[i] != null) _eyes[i].localScale = new Vector3(_eyeScale[i].x, _eyeScale[i].y * Mathf.Max(open, 0.08f), _eyeScale[i].z);
        }

        /// <summary>Builds the placeholder character from primitives (also used by the editor scene builder).</summary>
        public void Build()
        {
            var body = new GameObject("Body").transform;
            body.SetParent(transform, false);

            var white = eyeWhiteMaterial != null ? eyeWhiteMaterial : skinMaterial;
            var leather = leatherMaterial != null ? leatherMaterial : hairMaterial;

            // Proportions: a young boy ~1.25 m tall with a big head (storybook style).
            // Body: tunic with a flared hem, a belt, sleeves and hands.
            Part(body, PrimitiveType.Capsule, "Torso", new Vector3(0f, 0.56f, 0f), new Vector3(0.40f, 0.32f, 0.32f), tunicMaterial);
            Part(body, PrimitiveType.Cylinder, "Hem", new Vector3(0f, 0.36f, 0f), new Vector3(0.46f, 0.07f, 0.38f), tunicMaterial);
            Part(body, PrimitiveType.Cylinder, "Belt", new Vector3(0f, 0.45f, 0f), new Vector3(0.42f, 0.03f, 0.35f), leather);
            Part(body, PrimitiveType.Cube, "Buckle", new Vector3(0f, 0.45f, 0.175f), new Vector3(0.07f, 0.06f, 0.02f), scarfMaterial);
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0 ? "L" : "R";
                var sleeve = Part(body, PrimitiveType.Capsule, "Sleeve" + side, new Vector3(sx * 0.25f, 0.62f, 0f), new Vector3(0.12f, 0.14f, 0.12f), tunicMaterial);
                sleeve.localRotation = Quaternion.Euler(0f, 0f, sx * 12f);
                var arm = Part(body, PrimitiveType.Capsule, "Arm" + side, new Vector3(sx * 0.28f, 0.5f, 0.01f), new Vector3(0.085f, 0.14f, 0.085f), skinMaterial);
                arm.localRotation = Quaternion.Euler(0f, 0f, sx * 8f);
                Part(body, PrimitiveType.Sphere, "Hand" + side, new Vector3(sx * 0.3f, 0.38f, 0.02f), Vector3.one * 0.1f, skinMaterial);
                // Legs (trousers) and chunky boots.
                Part(body, PrimitiveType.Capsule, "Leg" + side, new Vector3(sx * 0.1f, 0.2f, 0f), new Vector3(0.13f, 0.16f, 0.13f), hairMaterial);
                Part(body, PrimitiveType.Capsule, "Boot" + side, new Vector3(sx * 0.1f, 0.06f, 0.03f), new Vector3(0.15f, 0.08f, 0.2f), leather)
                    .localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            // Head: round face with ears and a button nose.
            Part(body, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.0f, 0f), new Vector3(0.52f, 0.5f, 0.48f), skinMaterial);
            Part(body, PrimitiveType.Sphere, "Nose", new Vector3(0f, 0.97f, 0.24f), new Vector3(0.07f, 0.06f, 0.06f), skinMaterial);
            Part(body, PrimitiveType.Sphere, "EarL", new Vector3(-0.255f, 1.0f, 0f), new Vector3(0.07f, 0.11f, 0.06f), skinMaterial);
            Part(body, PrimitiveType.Sphere, "EarR", new Vector3(0.255f, 1.0f, 0f), new Vector3(0.07f, 0.11f, 0.06f), skinMaterial);
            // Big storybook eyes: whites with dark pupils looking slightly up.
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0 ? "L" : "R";
                Part(body, PrimitiveType.Sphere, "EyeWhite" + side, new Vector3(sx * 0.1f, 1.04f, 0.2f), new Vector3(0.11f, 0.15f, 0.06f), white);
                Part(body, PrimitiveType.Sphere, "Eye" + side, new Vector3(sx * 0.098f, 1.05f, 0.225f), new Vector3(0.07f, 0.1f, 0.04f), eyeMaterial);
                Part(body, PrimitiveType.Cube, "Brow" + side, new Vector3(sx * 0.1f, 1.15f, 0.215f), new Vector3(0.09f, 0.02f, 0.02f), hairMaterial)
                    .localRotation = Quaternion.Euler(0f, 0f, -sx * 8f);
            }
            // Hair: a cap, a fringe of tufts and a cowlick at the crown.
            Part(body, PrimitiveType.Sphere, "Hair", new Vector3(0f, 1.11f, -0.05f), new Vector3(0.56f, 0.4f, 0.53f), hairMaterial);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.15f + i * 0.1f;
                Part(body, PrimitiveType.Sphere, "Fringe", new Vector3(x, 1.2f - Mathf.Abs(x) * 0.25f, 0.17f), new Vector3(0.14f, 0.1f, 0.12f), hairMaterial)
                    .localRotation = Quaternion.Euler(-25f, 0f, x * -60f);
            }
            Part(body, PrimitiveType.Capsule, "Cowlick", new Vector3(0.03f, 1.33f, -0.06f), new Vector3(0.06f, 0.08f, 0.06f), hairMaterial)
                .localRotation = Quaternion.Euler(-30f, 0f, -20f);

            // Scarf (the hero's red scarf streams behind him when he runs).
            Part(body, PrimitiveType.Capsule, "Scarf", new Vector3(0f, 0.79f, 0f), new Vector3(0.44f, 0.07f, 0.38f), scarfMaterial);
            var tail = Part(body, PrimitiveType.Cube, "ScarfTail", new Vector3(0.08f, 0.72f, -0.2f), new Vector3(0.1f, 0.03f, 0.32f), scarfMaterial);
            tail.localRotation = Quaternion.Euler(20f, 10f, 0f);
        }

        private static Transform Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        /// <summary>Jump take-off: snap tall and thin, then the spring wobbles back.</summary>
        public void Stretch()
        {
            _scale = new Vector3(0.82f, 1.25f, 0.82f);
            _scaleVel = new Vector3(0f, 2f, 0f); // keep stretching for a moment as he leaves the ground
        }

        /// <summary>Landing squash. <paramref name="amount"/> (0..1) comes from the fall height; the impact speed
        /// tracked while airborne also counts, so fast short drops still land hard.</summary>
        public void Squash(float amount)
        {
            float impact = Mathf.Clamp01((-_lastAirVy - 2f) / 14f);
            float a = Mathf.Clamp01(Mathf.Max(amount, impact));
            _scale = Vector3.Lerp(Vector3.one, new Vector3(1.3f, 0.65f, 1.3f), 0.2f + 0.8f * a);
            _scaleVel = Vector3.zero;
            _lastAirVy = 0f;

            // Landing in shallow water throws up a ring of spray instead of just dust.
            float depth = WaterDepth();
            if (depth > 0.02f && depth < 0.95f)
            {
                Vector3 p = transform.position;
                Vector3 at = new Vector3(p.x, p.y + depth, p.z);
                int n = Mathf.RoundToInt(Mathf.Lerp(6f, 16f, a));
                // Two bursts, one flung backwards and one forwards (Sparks flings away from the second point).
                GameFX.Sparks(at, at + transform.forward * 0.05f, WaterSplashColor, n, Mathf.Lerp(2.4f, 4.2f, a));
                GameFX.Sparks(at, at - transform.forward * 0.05f, WaterSplashColor, n, Mathf.Lerp(2.4f, 4.2f, a));
                GameAudio.Play(GameAudio.Sfx.Splash, at, Mathf.Lerp(0.3f, 0.6f, a), Random.Range(1.05f, 1.25f));
            }
        }

        public void Roll(float duration) { _rollTimer = duration; _rollDuration = duration; }
        public void Climb(float duration) { _scale = new Vector3(0.9f, 1.15f, 0.9f); _scaleVel = Vector3.zero; }
        public void Flash(float duration) => _flashTimer = duration;

        public void SetMotion(float speed01, MoveState state, float dt)
        {
            if (_body == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            float invDt = dt > 1e-5f ? 1f / dt : 0f;
            float s01 = Mathf.Clamp01(speed01);
            bool airborne = state == MoveState.Air || state == MoveState.SideHop || state == MoveState.Backflip;
            float vy = _pc != null ? _pc.Velocity.y : 0f;
            if (airborne) _lastAirVy = vy;

            // Turn rate (from the visual's own yaw, which the controller turns toward the heading) and acceleration.
            float yaw = transform.eulerAngles.y;
            float rawRate = Mathf.Clamp(Mathf.DeltaAngle(_prevYaw, yaw) * invDt, -720f, 720f);
            _prevYaw = yaw;
            _yawRate = Mathf.Lerp(_yawRate, rawRate, Smooth(10f, dt));
            float rawAccel = (s01 - _prevSpeed01) * invDt;
            _prevSpeed01 = s01;
            _accel = Mathf.Lerp(_accel, rawAccel, Smooth(8f, dt));

            // Squash & stretch on an under-damped spring; stretch while rising (and a touch when falling fast).
            _scaleTarget = Vector3.one;
            if (state == MoveState.Air)
            {
                if (vy > 0.5f)
                {
                    float r = Mathf.Clamp01(vy / 9f);
                    _scaleTarget = new Vector3(1f - 0.09f * r, 1f + 0.15f * r, 1f - 0.09f * r);
                }
                else if (vy < -7f)
                {
                    float r = Mathf.Clamp01((-vy - 7f) / 12f);
                    _scaleTarget = new Vector3(1f - 0.05f * r, 1f + 0.09f * r, 1f - 0.05f * r);
                }
            }
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 12);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                Vector3 acc = (_scaleTarget - _scale) * SpringStiffness - _scaleVel * SpringDamping;
                _scaleVel += acc * h;
                _scale += _scaleVel * h;
            }
            _scale = new Vector3(Mathf.Clamp(_scale.x, 0.5f, 1.6f), Mathf.Clamp(_scale.y, 0.5f, 1.6f), Mathf.Clamp(_scale.z, 0.5f, 1.6f));

            // A slow breath when standing still.
            _breathPhase += dt * 2.1f;
            float breath = (state == MoveState.Grounded && speed01 < 0.05f) ? Mathf.Sin(_breathPhase) * 0.018f : 0f;
            _body.localScale = Vector3.Scale(_scale, new Vector3(1f - breath * 0.4f, 1f + breath, 1f - breath * 0.4f));
            UpdateBlink();

            // Running bob and forward lean.
            float bob = 0f;
            float lean = 0f;
            bool onFeet = state == MoveState.Grounded || state == MoveState.Landing;
            if (state == MoveState.Grounded && speed01 > 0.05f)
            {
                float before = _bobPhase;
                _bobPhase += dt * Mathf.Lerp(6f, 15f, speed01);
                // A footstep each time the running bob touches down (every half cycle).
                if (Mathf.Floor(_bobPhase / Mathf.PI) != Mathf.Floor(before / Mathf.PI)) Footstep(speed01);
                bob = Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.06f * speed01;
            }
            if (onFeet)
            {
                // Snappy lean: with speed, plus extra while speeding up (and a little rock back when stopping).
                lean = 12f * s01 + Mathf.Clamp(_accel * 3f, -7f, 9f);
            }
            else if (state == MoveState.Air) lean = 6f * s01;
            if (state == MoveState.Swimming)
            {
                _bobPhase += dt * 4f;
                bob = Mathf.Sin(_bobPhase) * 0.05f - 0.35f;
                lean = 55f;
            }

            // Bank into turns (turning right tips the top of the body to the right).
            float bankTarget = 0f;
            if (onFeet) bankTarget = Mathf.Clamp(-_yawRate * 0.045f * s01, -18f, 18f);
            else if (state == MoveState.Air || state == MoveState.Swimming) bankTarget = Mathf.Clamp(-_yawRate * 0.02f, -10f, 10f);
            _bank = Mathf.Lerp(_bank, bankTarget, Smooth(12f, dt));

            Quaternion rot = Quaternion.Euler(lean, 0f, _bank);
            if (_rollTimer > 0f)
            {
                _rollTimer -= dt;
                float u = 1f - Mathf.Clamp01(_rollTimer / Mathf.Max(_rollDuration, 0.01f));
                rot = Quaternion.Euler(u * 360f, 0f, 0f);
                bob = 0.35f - Mathf.Abs(u - 0.5f) * 0.5f;
                _body.localScale = new Vector3(1f, 0.75f, 1f);
            }
            if (state == MoveState.Skid) rot = Quaternion.Euler(-18f, 0f, 0f);
            if (state == MoveState.Backflip) rot = Quaternion.Euler(-360f * Mathf.Clamp01(Time.time % 0.4f / 0.4f), 0f, 0f);
            if (state == MoveState.Stunned) rot = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 18f) * 8f);

            _body.localRotation = Quaternion.Slerp(_body.localRotation, rot, _rollTimer > 0f ? 1f : 1f - Mathf.Exp(-14f * dt));
            _body.localPosition = new Vector3(0f, bob, 0f);

            AnimateLimbs(state, s01, vy, dt);
            AnimateHead(state, lean, s01, dt);

            if (_scarfTail != null)
                _scarfTail.localRotation = Quaternion.Euler(20f - 35f * speed01 + Mathf.Sin(Time.time * 9f) * 6f * (0.3f + speed01), 10f, 0f);

            // Hurt flash: blink the renderers during invincibility.
            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                bool on = _flashTimer <= 0f || Mathf.Repeat(_flashTimer, 0.12f) > 0.06f;
                foreach (var r in _renderers) if (r != null) r.enabled = on;
            }
        }

        /// <summary>Arms and legs pump with the stride (amplitude grows with speed), spread in the air,
        /// stroke when swimming and tuck during rolls. Poses blend smoothly between states.</summary>
        private void AnimateLimbs(MoveState state, float s01, float vy, float dt)
        {
            if (_limbs == null || _limbs.Length == 0) return;
            bool running = state == MoveState.Grounded && s01 > 0.05f;
            bool inAir = state == MoveState.Air || state == MoveState.SideHop;
            bool tucked = _rollTimer > 0f || state == MoveState.Roll || state == MoveState.Backflip;
            bool swordSwing = _sword != null && _sword.Combo != null && _sword.Combo.Swinging;

            float k = Smooth(12f, dt);
            _stride = Mathf.Lerp(_stride, running ? s01 : 0f, k);
            _air = Mathf.Lerp(_air, inAir && !tucked ? 1f : 0f, k);
            _swim = Mathf.Lerp(_swim, state == MoveState.Swimming ? 1f : 0f, k);
            _tuck = Mathf.Lerp(_tuck, tucked ? 1f : 0f, Smooth(20f, dt));
            _swordArm = Mathf.Lerp(_swordArm, swordSwing ? 1f : 0f, Smooth(25f, dt));

            float c = Mathf.Cos(_bobPhase);        // +1 / -1 at each footfall (legs at full spread)
            float kick = Mathf.Sin(_bobPhase * 2f); // fast flutter for swimming legs
            float falling = Mathf.Clamp01(-vy / 8f);

            // Swing angles: positive X rotation sends the hand / foot backwards.
            float legL = -c * 38f * _stride - 30f * _air + kick * 20f * _swim - 55f * _tuck;
            float legR = c * 38f * _stride + 22f * _air - kick * 20f * _swim - 55f * _tuck;
            float armL = c * 48f * _stride - 25f * _air + c * 80f * _swim - 40f * _tuck;
            float armR = -c * 48f * _stride - 15f * _air - c * 80f * _swim - 40f * _tuck;
            // Outward flare (degrees, mirrored per side): arms lift out in the air, more when dropping.
            float armFlare = 8f * _stride + (50f + 25f * falling) * _air + 30f * _swim + 10f * _tuck;
            float legFlare = 8f * _air + 6f * _swim;

            // The staff arm reaches forward while swinging.
            armR = Mathf.Lerp(armR, -80f, _swordArm);
            float armFlareR = Mathf.Lerp(armFlare, 20f, _swordArm);

            _groupRot[0] = Quaternion.Euler(armL, 0f, -armFlare);
            _groupRot[1] = Quaternion.Euler(armR, 0f, armFlareR);
            _groupRot[2] = Quaternion.Euler(legL, 0f, -legFlare);
            _groupRot[3] = Quaternion.Euler(legR, 0f, legFlare);

            for (int i = 0; i < _limbs.Length; i++)
            {
                var t = _limbs[i];
                if (t == null) continue;
                int g = _limbGroup[i];
                Vector3 pivot = _groupPivot[g];
                Quaternion q = _groupRot[g];
                t.localPosition = pivot + q * (_limbPos[i] - pivot);
                t.localRotation = q * _limbRot[i];
            }
        }

        /// <summary>The head counters the body: it tilts against the bank and lifts against the lean so the
        /// face keeps looking where he's going, with a little nod in the run.</summary>
        private void AnimateHead(MoveState state, float lean, float s01, float dt)
        {
            if (_headParts == null || _headParts.Length == 0) return;
            bool spinning = _rollTimer > 0f || state == MoveState.Backflip;
            float pitch = spinning ? 0f : -lean * 0.35f + Mathf.Sin(_bobPhase * 2f) * 3f * _stride;
            float roll = spinning ? 0f : -_bank * 0.6f;
            if (state == MoveState.Stunned) roll += Mathf.Sin(Time.time * 11f) * 10f;
            Quaternion target = Quaternion.Euler(pitch, 0f, roll);
            _headQ = Quaternion.Slerp(_headQ, target, Smooth(16f, dt));
            for (int i = 0; i < _headParts.Length; i++)
            {
                var t = _headParts[i];
                if (t == null) continue;
                t.localPosition = NeckPivot + _headQ * (_headPos[i] - NeckPivot);
                t.localRotation = _headQ * _headRot[i];
            }
        }
    }
}
