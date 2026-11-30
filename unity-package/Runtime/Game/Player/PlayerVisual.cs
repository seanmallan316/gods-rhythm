using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Locomotion;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Asa's look: procedural squash-and-stretch, running bob, lean, roll spin and hurt flash on a
    /// "Body" child. The body is either the primitive placeholder from <see cref="Build"/> or the sculpted
    /// rig from the V2 scene builder (<see cref="sculpted"/>), which also gets a living face: blinking
    /// lids, moving brows, mouth shapes for each situation and eyes / head that glance at the lock-on
    /// target, nearby villagers or the camera.
    /// </summary>
    public sealed class PlayerVisual : MonoBehaviour
    {
        /// <summary>Mouth shapes of the sculpted face (child objects named "Mouth" + the value).</summary>
        public enum FaceMouth { Neutral, Smile, OpenSmile, Shout, Frown, Wince, Gasp }

        [Header("Sculpted rig (filled in by the V2 scene builder)")]
        [Tooltip("True when Body is the sculpted rig: Head > EyeWhiteL/R (> EyeL/R irises), LidL/R, BrowL/R, Mouth > Mouth<Shape>.")]
        public bool sculpted;
        [Tooltip("Half-width, half-height and half-depth of an eye white (the irises glance inside it).")]
        public Vector3 eyeWhiteSize = new Vector3(0.056f, 0.072f, 0.012f);
        [Tooltip("How far the upper lids slide down / forward when the eyes close.")]
        public float lidDrop = 0.025f;
        public float lidForward = 0.017f;
        [Tooltip("Head centre in this transform's space (look-at angles are measured from here).")]
        public Vector3 headCentre = new Vector3(0f, 1.0f, 0f);

        [Header("Rig layout (Body space; the defaults are the 1.25 m cartoon Asa)")]
        [Tooltip("Arm groups (Sleeve / Arm / Hand + L or R) swing about these.")]
        public Vector3 shoulderPivotL = new Vector3(-0.24f, 0.68f, 0f);
        public Vector3 shoulderPivotR = new Vector3(0.24f, 0.68f, 0f);
        [Tooltip("Leg groups (Leg / Boot + L or R) swing about these.")]
        public Vector3 hipPivotL = new Vector3(-0.1f, 0.34f, 0f);
        public Vector3 hipPivotR = new Vector3(0.1f, 0.34f, 0f);
        [Tooltip("Head parts turn and nod about this point.")]
        public Vector3 neckPivot = new Vector3(0f, 0.84f, 0f);
        [Tooltip("Direct children of Body above this height are head parts.")]
        public float headPartMinY = 0.88f;
        [Tooltip("Swimming turns the body about this point (the waist).")]
        public Vector3 swimPivot = new Vector3(0f, 0.6f, 0f);
        [Tooltip("Scales how far ScarfTail / ScarfTailB swing (1 = light scarf tails, lower for a heavy cape).")]
        public float scarfSwing = 1f;
        [Tooltip("Rest position of the right hand (Body space). When set (non-zero), the right arm aims this hand at the staff grip (SwordPivot) whenever the staff is in his hand, so the staff never leaves his grip.")]
        public Vector3 staffHandRest = Vector3.zero;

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
        // Swim cycle: one full stroke per unit of _swimPhase. _swimMove blends treading water (0) and stroking
        // (1); _under blends the surface strokes (crawl / tread) and the underwater ones (breaststroke / hover).
        private float _swimPhase, _swimMove, _under;
        /// <summary>Where in the current swim stroke Asa is (0..1), for syncing the push of each stroke.</summary>
        public float SwimPhase => Mathf.Repeat(_swimPhase, 1f);
        /// <summary>0 = treading water / hovering, 1 = swimming strokes.</summary>
        public float SwimStroking => _swimMove;

        private void UpdateSwimCycle(float s01, float dt)
        {
            bool under = UnderwaterZone.Submerged;
            _under = Mathf.Lerp(_under, under ? 1f : 0f, Smooth(4f, dt));
            _swimMove = Mathf.Lerp(_swimMove, s01 > 0.15f ? Mathf.Clamp01(0.35f + s01) : 0f, Smooth(4.5f, dt));
            // Strokes per second: crawl ~0.72, breaststroke ~0.85, treading water ~0.6 (a touch quicker when fast).
            float stroke = Mathf.Lerp(0.72f, 0.85f, _under) * Mathf.Lerp(0.85f, 1.1f, s01);
            float tread = Mathf.Lerp(0.6f, 0.45f, _under);
            _swimPhase += dt * Mathf.Lerp(tread, stroke, _swimMove);
            if (_swimPhase > 1000f) _swimPhase -= 1000f;
        }
        // Head parts tilt together around the neck.
        private Transform[] _headParts;
        private Vector3[] _headPos;
        private Quaternion[] _headRot;
        private Quaternion _headQ = Quaternion.identity;
        private static readonly Color WaterSplashColor = new Color(0.32f, 0.42f, 0.48f);

        // ---- Sculpted face rig (index 0 = left, 1 = right) ----
        private readonly Transform[] _whites = new Transform[2], _irises = new Transform[2], _lids = new Transform[2], _brows = new Transform[2];
        private readonly Vector3[] _whiteScale = new Vector3[2], _irisPos = new Vector3[2], _irisScale = new Vector3[2];
        private readonly Vector3[] _lidPos = new Vector3[2], _lidScale = new Vector3[2], _browPos = new Vector3[2];
        private readonly Quaternion[] _lidRot = new Quaternion[2], _browRot = new Quaternion[2];
        private Transform _mouth;
        private Vector3 _mouthScale = Vector3.one;
        private GameObject[] _mouths = new GameObject[0];
        private Transform _scarfTailB;
        private Transform _swordPivot;
        private float _blinkOpen = 1f;

        // ---- Expression state ----
        private FaceMouth _mouthNow = FaceMouth.Neutral;
        private float _browRaise, _browAngry, _eyeOpen = 1f;
        private float _mouthPop = 1f, _mouthPopVel;
        private float _jumpFaceT, _hurtFaceT, _oofT, _airTime, _idleTime;
        private float _overrideT, _overrideRaise, _overrideAngry, _overrideOpen = 1f;
        private FaceMouth _overrideMouth;

        // ---- Look-at ----
        private Transform _lookTarget;
        private Vector3 _lookPoint;
        private bool _lookIsPoint;
        private float _lookT;
        private float _lookYaw, _lookPitch;
        private Vector2 _eyeLook, _saccade;
        private float _nextSaccade, _glanceYaw, _nextGlance;

        /// <summary>The mouth shape showing right now (sculpted rig only).</summary>
        public FaceMouth CurrentMouth => _mouthNow;

        /// <summary>Hold an expression for a while (cutscenes, pickups, dialogue): mouth shape, brow raise (-1..1),
        /// brow anger (-1 worried .. 1 angry) and eye openness (0.3 squeezed .. 1.2 wide).</summary>
        public void Emote(FaceMouth mouth, float seconds, float browRaise = 0f, float browAngry = 0f, float eyeOpen = 1f)
        {
            _overrideMouth = mouth;
            _overrideT = Mathf.Max(0f, seconds);
            _overrideRaise = Mathf.Clamp(browRaise, -1f, 1f);
            _overrideAngry = Mathf.Clamp(browAngry, -1f, 1f);
            _overrideOpen = Mathf.Clamp(eyeOpen, 0.2f, 1.3f);
        }

        /// <summary>Glance at a transform (head and eyes) for a while; it beats the automatic targets.</summary>
        public void LookAt(Transform target, float seconds)
        {
            _lookTarget = target;
            _lookIsPoint = false;
            _lookT = target != null ? seconds : 0f;
        }

        /// <summary>Glance at a world point for a while.</summary>
        public void LookAtPoint(Vector3 worldPoint, float seconds)
        {
            _lookPoint = worldPoint;
            _lookIsPoint = true;
            _lookT = seconds;
        }

        // Squash spring: stiff and a little under-damped so it overshoots once and settles (springy, not floaty).
        private const float SpringStiffness = 320f;
        private const float SpringDamping = 15f;

        private static float Smooth(float rate, float dt) => 1f - Mathf.Exp(-rate * dt);

        private static readonly int SwimmerPosId = Shader.PropertyToID("_GR_SwimmerPos");
        private void OnDisable() { Shader.SetGlobalVector(SwimmerPosId, Vector4.zero); }

        // The feather and ribbons hanging from the staff pommel swing like a pendulum (on top of the wind sway).
        private Transform _staffCharms;
        private Vector3 _charmTip, _charmTipPrev;
        private bool _charmInit;
        private const float CharmLen = 0.1f;

        private void LateUpdate()
        {
            if (_staffCharms == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Transform parent = _staffCharms.parent;
            Vector3 root = _staffCharms.position;
            if (!_charmInit || dt <= 0f || (_charmTip - root).sqrMagnitude > 1f)
            {
                _charmTip = _charmTipPrev = root + Vector3.down * CharmLen;
                _charmInit = true;
            }
            else
            {
                Vector3 vel = (_charmTip - _charmTipPrev) * 0.9f; // damping
                _charmTipPrev = _charmTip;
                _charmTip += vel + Physics.gravity * (dt * dt);
            }
            Vector3 d = _charmTip - root;
            d = d.sqrMagnitude > 1e-8f ? d / d.magnitude : Vector3.down;
            _charmTip = root + d * CharmLen;
            _staffCharms.rotation = Quaternion.FromToRotation(parent.rotation * Vector3.down, d) * parent.rotation;
        }

        private void Awake()
        {
            if (transform.Find("Body") == null) Build();
            _staffCharms = transform.Find("SwordPivot/StaffCharms");
            _body = transform.Find("Body");
            _scarfTail = _body != null ? _body.Find("ScarfTail") : null;
            _scarfTailB = _body != null ? _body.Find("ScarfTailB") : null;
            // A two-piece cape hangs its lower half from the upper one.
            if (_scarfTailB == null && _scarfTail != null) _scarfTailB = _scarfTail.Find("ScarfTailB");
            _swordPivot = transform.Find("SwordPivot");
            // Include inactive parts (the spare mouth shapes) so the hurt flash covers whichever one shows.
            _renderers = GetComponentsInChildren<Renderer>(true);
            _pc = GetComponentInParent<PlayerController>();
            _sword = GetComponentInParent<SwordController>();
            _prevYaw = transform.eulerAngles.y;
            CollectRig();
            CollectFace();
            _nextSaccade = Time.time + Random.Range(0.5f, 2f);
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
            _groupPivot[0] = shoulderPivotL;
            _groupPivot[1] = shoulderPivotR;
            _groupPivot[2] = hipPivotL;
            _groupPivot[3] = hipPivotR;

            // Head: every direct child above the neck (head, face, ears, eyes, brows, hair, fringe, cowlick).
            var head = new System.Collections.Generic.List<Transform>();
            for (int i = 0; i < _body.childCount; i++)
            {
                var c = _body.GetChild(i);
                if (c.localPosition.y > headPartMinY) head.Add(c);
            }
            _headParts = head.ToArray();
            _headPos = new Vector3[_headParts.Length];
            _headRot = new Quaternion[_headParts.Length];
            for (int i = 0; i < _headParts.Length; i++) { _headPos[i] = _headParts[i].localPosition; _headRot[i] = _headParts[i].localRotation; }
        }

        /// <summary>Finds the sculpted face parts (anywhere under Body) and remembers their rest pose.</summary>
        private void CollectFace()
        {
            if (!sculpted || _body == null) return;
            string[] side = { "L", "R" };
            for (int s = 0; s < 2; s++)
            {
                _whites[s] = FindDeep(_body, "EyeWhite" + side[s]);
                _irises[s] = FindDeep(_body, "Eye" + side[s]);
                _lids[s] = FindDeep(_body, "Lid" + side[s]);
                _brows[s] = FindDeep(_body, "Brow" + side[s]);
                if (_whites[s] != null) _whiteScale[s] = _whites[s].localScale;
                if (_irises[s] != null) { _irisPos[s] = _irises[s].localPosition; _irisScale[s] = _irises[s].localScale; }
                if (_lids[s] != null) { _lidPos[s] = _lids[s].localPosition; _lidRot[s] = _lids[s].localRotation; _lidScale[s] = _lids[s].localScale; }
                if (_brows[s] != null) { _browPos[s] = _brows[s].localPosition; _browRot[s] = _brows[s].localRotation; }
            }
            _mouth = FindDeep(_body, "Mouth");
            if (_mouth != null)
            {
                _mouthScale = _mouth.localScale;
                var names = System.Enum.GetNames(typeof(FaceMouth));
                _mouths = new GameObject[names.Length];
                for (int i = 0; i < names.Length; i++)
                {
                    var t = _mouth.Find("Mouth" + names[i]);
                    _mouths[i] = t != null ? t.gameObject : null;
                }
                ShowMouth(FaceMouth.Neutral);
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c.name == name) return c;
                var d = FindDeep(c, name);
                if (d != null) return d;
            }
            return null;
        }

        private void ShowMouth(FaceMouth m)
        {
            int want = (int)m;
            // Fall back to the neutral line if a shape is missing.
            if (want >= _mouths.Length || _mouths[want] == null) want = (int)FaceMouth.Neutral;
            for (int i = 0; i < _mouths.Length; i++)
                if (_mouths[i] != null && _mouths[i].activeSelf != (i == want)) _mouths[i].SetActive(i == want);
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
            // Surprise and pain trigger an extra blink straight away.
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
            _blinkOpen = open;
            if (sculpted) return; // the sculpted lids are driven by UpdateFace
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
            _jumpFaceT = 0.4f; // a little "hup!"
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
            _jumpFaceT = 0f;
            if (a > 0.55f) _oofT = Mathf.Lerp(0.25f, 0.5f, a); // a hard landing jars the face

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

        // ---- Tree-climbing pose (driven by TreeClimbing.cs; blended over the normal limb pose) ----
        private float _treeClimb, _treeClimbPhase;
        private int _treeClimbFrame = -10;

        /// <summary>Hold the tree-climbing pose this frame (call before SetMotion). strokes counts arm-over-arm
        /// cycles: each whole number is one full cycle (left hand up, then right hand up). The pose fades out
        /// by itself a frame after the calls stop.</summary>
        public void SetTreeClimb(float strokes)
        {
            _treeClimbPhase = strokes;
            _treeClimbFrame = Time.frameCount;
        }

        /// <summary>
        /// One limb group's tree-climbing pose (0 arm L, 1 arm R, 2 leg L, 3 leg R). Arm over arm: one hand
        /// reaches high up the trunk while the other pulls down to the chest; the opposite knee draws up to grip
        /// as each hand reaches (left hand up with the right knee up, like a real climber), and the limbs flare
        /// out a little to wrap round the bark.
        /// </summary>
        private Quaternion TreeClimbLimb(int g)
        {
            bool left = g == 0 || g == 2;
            float ph = _treeClimbPhase * Mathf.PI * 2f + (left ? 0f : Mathf.PI);
            float reach = 0.5f + 0.5f * Mathf.Sin(ph); // this side: 1 = hand high, 0 = pulled in
            if (g < 2) return LimbQ(Mathf.Lerp(-72f, -168f, reach), Mathf.Lerp(30f, 14f, reach), left);
            // This leg grips high while this side's hand is pulled in (the other hand is reaching).
            return LimbQ(Mathf.Lerp(-64f, -16f, reach), 24f, left);
        }

        // ---- Learned-move poses (driven by AbilityMoves.cs; blended over the normal body and limb poses) ----
        public enum MovePose { None, Glide, Dash, WallKick, LongJump, SwimDash }
        private MovePose _movePose;
        private float _movePoseUntil, _movePoseW;

        /// <summary>Holds a learned-move pose for <paramref name="seconds"/> (call every frame to keep a held pose,
        /// like the glide). It blends in and out over a few frames.</summary>
        public void ShowMovePose(MovePose pose, float seconds)
        {
            if (pose == MovePose.None) { _movePoseUntil = 0f; return; }
            if (pose != _movePose) _movePoseW = Mathf.Min(_movePoseW, 0.35f);
            _movePose = pose;
            _movePoseUntil = Mathf.Max(_movePoseUntil, Time.time + seconds);
        }

        private void UpdateMovePose(float dt)
        {
            bool on = _movePose != MovePose.None && Time.time < _movePoseUntil;
            _movePoseW = Mathf.MoveTowards(_movePoseW, on ? 1f : 0f, dt * (on ? 14f : 6f));
            if (_movePoseW <= 0f && !on) _movePose = MovePose.None;
        }

        /// <summary>Whole-body tilt of the current move pose (lean into a dash, arch off a wall).</summary>
        private Quaternion MovePoseBody(Quaternion rot)
        {
            switch (_movePose)
            {
                case MovePose.Glide: return Quaternion.Euler(24f, 0f, Mathf.Sin(Time.time * 2.3f) * 5f + _bank * 0.5f);
                case MovePose.Dash: return Quaternion.Euler(40f, 0f, 0f);
                case MovePose.WallKick: return Quaternion.Euler(-24f, 0f, 0f);
                case MovePose.LongJump: return Quaternion.Euler(28f, 0f, 0f);
                default: return rot; // SwimDash keeps the swim lean
            }
        }

        /// <summary>Limb pose of one group (0 arm L, 1 arm R, 2 leg L, 3 leg R) for the current move pose.</summary>
        private Quaternion MovePoseLimb(int g)
        {
            bool left = g == 0 || g == 2;
            bool arm = g < 2;
            switch (_movePose)
            {
                case MovePose.Glide: // arms spread wide holding the cloak out like a sail, legs trailing
                    return arm ? LimbQ(8f + Mathf.Sin(Time.time * 3.1f + (left ? 0f : 1.2f)) * 4f, 84f, left) : LimbQ(left ? 14f : 22f, 6f, left);
                case MovePose.Dash: // arms swept back, legs streaming behind
                    return arm ? LimbQ(72f, 18f, left) : LimbQ(left ? 28f : 44f, 4f, left);
                case MovePose.WallKick: // arms thrown up, one leg pushing off
                    return arm ? LimbQ(-150f, 40f, left) : LimbQ(left ? -55f : 30f, 8f, left);
                case MovePose.LongJump: // reaching forward, front knee up, back leg stretched
                    return arm ? LimbQ(-105f, 26f, left) : LimbQ(left ? -62f : 38f, 5f, left);
                case MovePose.SwimDash: // streamlined: arms straight ahead, legs together
                    return arm ? LimbQ(-180f, 4f, left) : LimbQ(6f, 2f, left);
                default: return Quaternion.identity;
            }
        }
        /// <summary>Hurt: blink the renderers for <paramref name="duration"/>; the face winces and blinks.</summary>
        public void Flash(float duration)
        {
            _flashTimer = duration;
            _hurtFaceT = 0.7f;
            _nextBlink = Time.time;
        }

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
            float swimRoll = 0f;
            if (state == MoveState.Swimming)
            {
                UpdateSwimCycle(s01, dt);
                float tau = Mathf.PI * 2f;
                float ph = _swimPhase * tau;
                float crawl = _swimMove * (1f - _under);
                // Surface: flat on the water for the crawl, upright with shoulders just under to tread water.
                // Under water: flat out for the breaststroke, nearly upright to hover.
                float surfLean = Mathf.Lerp(10f, 74f, _swimMove);
                float underLean = Mathf.Lerp(12f, 84f, _swimMove);
                lean = Mathf.Lerp(surfLean, underLean, _under);
                // Heights are for the waist pivot (the sea sits ~1.05 m above Asa's feet while he floats).
                float surfBob = Mathf.Lerp(0.2f + Mathf.Sin(ph) * 0.035f, 0.4f + Mathf.Sin(ph * 2f) * 0.02f, _swimMove);
                float underBob = Mathf.Sin(ph) * 0.03f * (1f - _swimMove);
                bob = Mathf.Lerp(surfBob, underBob, _under);
                // The crawl rolls the body toward the pulling arm (left shoulder lifts while the left arm recovers).
                swimRoll = -Mathf.Sin(ph) * 22f * crawl;
            }

            // Bank into turns (turning right tips the top of the body to the right).
            float bankTarget = 0f;
            if (onFeet) bankTarget = Mathf.Clamp(-_yawRate * 0.045f * s01, -18f, 18f);
            else if (state == MoveState.Air || state == MoveState.Swimming) bankTarget = Mathf.Clamp(-_yawRate * 0.02f, -10f, 10f);
            _bank = Mathf.Lerp(_bank, bankTarget, Smooth(12f, dt));

            Quaternion rot = Quaternion.Euler(lean, 0f, _bank);
            if (swimRoll != 0f) rot *= Quaternion.AngleAxis(swimRoll, Vector3.up); // roll about his own long axis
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
            // Learned-move pose (AbilityMoves): glide / dash lean, wall-kick arch. A flip (Roll) wins.
            UpdateMovePose(dt);
            if (_movePoseW > 0.001f && _movePose != MovePose.None && _rollTimer <= 0f)
                rot = Quaternion.Slerp(rot, MovePoseBody(rot), _movePoseW);

            _body.localRotation = Quaternion.Slerp(_body.localRotation, rot, _rollTimer > 0f ? 1f : 1f - Mathf.Exp(-14f * dt));
            // Swimming turns him about the waist (not the feet), so he lies in the water instead of swinging out.
            Vector3 waist = swimPivot * _swim;
            _body.localPosition = waist - _body.localRotation * waist + new Vector3(0f, bob, 0f);

            AnimateLimbs(state, s01, vy, dt);
            UpdateLook(state, s01, dt);
            AnimateHead(state, lean, s01, dt);
            UpdateFace(state, s01, vy, airborne, dt);

            if (sculpted)
            {
                // Sculpted tails hang from the knot: swing back with speed, lift in the air, flutter.
                float stream = Mathf.Clamp01(speed01) * 70f + (airborne ? 25f + Mathf.Clamp(-vy * 3f, 0f, 30f) : 0f);
                float flutter = Mathf.Sin(Time.time * 9f) * 6f * (0.3f + speed01);
                float sway = Mathf.Clamp(-_bank * 1.2f, -20f, 20f);
                if (_scarfTail != null)
                    _scarfTail.localRotation = Quaternion.Euler((8f + stream + flutter) * scarfSwing, 0f, (sway + Mathf.Sin(Time.time * 6.3f) * 3f) * scarfSwing);
                if (_scarfTailB != null)
                    _scarfTailB.localRotation = Quaternion.Euler((4f + stream * 0.85f + Mathf.Sin(Time.time * 10.7f + 1.3f) * 6f * (0.3f + speed01)) * scarfSwing, 0f, (sway * 0.8f - 6f) * scarfSwing);
            }
            else if (_scarfTail != null)
                _scarfTail.localRotation = Quaternion.Euler(20f - 35f * speed01 + Mathf.Sin(Time.time * 9f) * 6f * (0.3f + speed01), 10f, 0f);

            // Tell the ocean where a swimmer is, so it does not paint shoreline foam over his submerged body.
            Shader.SetGlobalVector(SwimmerPosId, _swim > 0.02f
                ? new Vector4(transform.position.x, transform.position.y, transform.position.z, 1.7f * Mathf.Clamp01(_swim * 2f))
                : Vector4.zero);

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
            float falling = Mathf.Clamp01(-vy / 8f);

            // Swing angles: positive X rotation sends the hand / foot backwards.
            float legL = -c * 38f * _stride - 30f * _air - 55f * _tuck;
            float legR = c * 38f * _stride + 22f * _air - 55f * _tuck;
            float armL = c * 48f * _stride - 25f * _air - 40f * _tuck;
            float armR = -c * 48f * _stride - 15f * _air - 40f * _tuck;
            // Outward flare (degrees, mirrored per side): arms lift out in the air, more when dropping.
            float armFlare = 8f * _stride + (50f + 25f * falling) * _air + 10f * _tuck;
            float legFlare = 8f * _air;

            // The staff arm reaches forward while swinging.
            armR = Mathf.Lerp(armR, -80f, _swordArm);
            float armFlareR = Mathf.Lerp(armFlare, 20f, _swordArm);

            _groupRot[0] = Quaternion.Euler(armL, 0f, -armFlare);
            _groupRot[1] = Quaternion.Euler(armR, 0f, armFlareR);
            _groupRot[2] = Quaternion.Euler(legL, 0f, -legFlare);
            _groupRot[3] = Quaternion.Euler(legR, 0f, legFlare);

            if (_swim > 0.001f)
                for (int g = 0; g < 4; g++)
                    _groupRot[g] = Quaternion.Slerp(_groupRot[g], SwimLimb(g), _swim);

            // Tree climbing (TreeClimbing calls SetTreeClimb every frame it holds a trunk): arm over arm.
            bool treeOn = Time.frameCount - _treeClimbFrame <= 1;
            _treeClimb = Mathf.Lerp(_treeClimb, treeOn ? 1f : 0f, Smooth(14f, dt));
            if (_treeClimb > 0.001f)
                for (int g = 0; g < 4; g++)
                    _groupRot[g] = Quaternion.Slerp(_groupRot[g], TreeClimbLimb(g), _treeClimb);

            // Learned-move limb pose (AbilityMoves), blended over everything above (not during a flip / roll tuck).
            if (_movePoseW > 0.001f && _movePose != MovePose.None && _tuck < 0.5f)
                for (int g = 0; g < 4; g++)
                    _groupRot[g] = Quaternion.Slerp(_groupRot[g], MovePoseLimb(g), _movePoseW);

            // The staff hand: aim the right arm so its hand sits on the staff grip (whatever the swing, run or lean does).
            if (staffHandRest.sqrMagnitude > 1e-6f && _swordPivot != null && _body != null)
            {
                float held = (_sword != null ? 1f - Mathf.Clamp01(_sword.StowAmount) : 1f) * (1f - _swim) * (1f - _treeClimb) * (1f - _tuck);
                if (held > 0.001f)
                {
                    Vector3 rest = staffHandRest - _groupPivot[1];
                    Vector3 want = _body.InverseTransformPoint(_swordPivot.position) - _groupPivot[1];
                    if (rest.sqrMagnitude > 1e-6f && want.sqrMagnitude > 1e-6f)
                        _groupRot[1] = Quaternion.Slerp(_groupRot[1], Quaternion.FromToRotation(rest, want), held);
                }
            }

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

        // Breaststroke keys (phase, swing X, outward flare), one full stroke: glide with arms out front, sweep
        // the hands out wide, scoop them in under the chest, shoot them forward again; the legs draw up and out,
        // whip round and snap together (the push), then the long glide.
        private static readonly Vector3[] BreastArm =
        {
            new Vector3(0.00f, -180f, 6f), new Vector3(0.20f, -180f, 6f), new Vector3(0.42f, -180f, 92f),
            new Vector3(0.58f, -100f, 26f), new Vector3(0.76f, -180f, 6f), new Vector3(1.00f, -180f, 6f),
        };
        private static readonly Vector3[] BreastLeg =
        {
            new Vector3(0.00f, 4f, 3f), new Vector3(0.48f, 4f, 3f), new Vector3(0.64f, -58f, 30f),
            new Vector3(0.80f, 10f, 40f), new Vector3(0.92f, 4f, 3f), new Vector3(1.00f, 4f, 3f),
        };

        private static Vector2 Keyed(Vector3[] keys, float p)
        {
            for (int i = 1; i < keys.Length; i++)
            {
                if (p > keys[i].x) continue;
                var a = keys[i - 1];
                var b = keys[i];
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.x, b.x, p));
                return new Vector2(Mathf.Lerp(a.y, b.y, t), Mathf.Lerp(a.z, b.z, t));
            }
            var last = keys[keys.Length - 1];
            return new Vector2(last.y, last.z);
        }

        private static Quaternion LimbQ(float swing, float flare, bool left) => Quaternion.Euler(swing, 0f, left ? -flare : flare);

        /// <summary>The swim pose of one limb group (0 arm L, 1 arm R, 2 leg L, 3 leg R): a front crawl or
        /// treading water at the surface, a breaststroke or a gentle hover under water.</summary>
        private Quaternion SwimLimb(int g)
        {
            bool left = g == 0 || g == 2;
            bool arm = g < 2;
            float p = Mathf.Repeat(_swimPhase, 1f);
            float ph = p * Mathf.PI * 2f;
            float side = left ? 1f : -1f; // alternating limbs
            Quaternion surf, under;
            if (arm)
            {
                // Crawl: each arm windmills (out of the water behind, reaching ahead, pulling under), half a turn apart.
                float a = p * 360f + (left ? 0f : 180f);
                float lift = Mathf.Max(0f, Mathf.Sin(a * Mathf.Deg2Rad)); // recovering above the water
                Quaternion crawl = LimbQ(a, 8f + 24f * lift, left);
                // Treading: forearms out in front, sculling in and out just under the surface.
                Quaternion tread = LimbQ(-55f + Mathf.Sin(ph + (left ? 0f : 0.6f)) * 8f, 36f + Mathf.Sin(ph) * 16f, left);
                surf = Quaternion.Slerp(tread, crawl, _swimMove);
                Vector2 k = Keyed(BreastArm, p);
                Quaternion breast = LimbQ(k.x, k.y, left);
                Quaternion hover = LimbQ(-40f + Mathf.Sin(ph + (left ? 0f : 0.8f)) * 10f, 32f + Mathf.Sin(ph) * 14f, left);
                under = Quaternion.Slerp(hover, breast, _swimMove);
            }
            else
            {
                // Crawl: a quick flutter kick, six beats a stroke. Treading: slow alternate (eggbeater) kicks.
                Quaternion crawl = LimbQ(Mathf.Sin(ph * 3f) * 24f * side, 4f, left);
                Quaternion tread = LimbQ(-28f + Mathf.Sin(ph) * 26f * side, 14f, left);
                surf = Quaternion.Slerp(tread, crawl, _swimMove);
                Vector2 k = Keyed(BreastLeg, p);
                Quaternion frog = LimbQ(k.x, k.y, left);
                Quaternion hover = LimbQ(-12f + Mathf.Sin(ph) * 18f * side, 8f, left);
                under = Quaternion.Slerp(hover, frog, _swimMove);
            }
            return Quaternion.Slerp(surf, under, _under);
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
            // Crawl: turn the head to the side for a breath as the right arm comes over.
            float breathe = 0f;
            if (state == MoveState.Swimming)
            {
                float s = -Mathf.Sin(Mathf.Repeat(_swimPhase, 1f) * Mathf.PI * 2f);
                breathe = _swimMove * (1f - _under) * Mathf.Pow(Mathf.Max(0f, s), 2f) * 50f;
            }
            // The look-at turn (already zero while spinning) rides on top.
            Quaternion target = Quaternion.Euler(pitch + _lookPitch, _lookYaw + breathe, roll);
            _headQ = Quaternion.Slerp(_headQ, target, Smooth(16f, dt));
            for (int i = 0; i < _headParts.Length; i++)
            {
                var t = _headParts[i];
                if (t == null) continue;
                t.localPosition = neckPivot + _headQ * (_headPos[i] - neckPivot);
                t.localRotation = _headQ * _headRot[i];
            }
        }

        // ------------------------------------------------------------------ look-at

        /// <summary>Picks something to look at (a glance override, the lock-on target, a villager close by,
        /// or the camera after standing still a while) and splits the turn between head and eyes.</summary>
        private void UpdateLook(MoveState state, float s01, float dt)
        {
            bool spinning = _rollTimer > 0f || state == MoveState.Backflip || state == MoveState.Roll || state == MoveState.Swimming;
            bool idle = state == MoveState.Grounded && s01 < 0.05f;
            _idleTime = idle ? _idleTime + dt : 0f;

            bool has = false;
            float yaw = 0f, pitch = 0f;
            if (_lookT > 0f)
            {
                _lookT -= dt;
                if (_lookIsPoint) has = AnglesTo(_lookPoint, 150f, out yaw, out pitch);
                else if (_lookTarget != null) has = AnglesTo(_lookTarget.position, 150f, out yaw, out pitch);
            }
            if (!has && _pc != null && _pc.CurrentLockTarget != null)
            {
                var lt = _pc.CurrentLockTarget;
                has = AnglesTo(lt.transform.position + Vector3.up * lt.markerHeight * 0.55f, 130f, out yaw, out pitch);
            }
            if (!has && TryVillagerHead(out Vector3 vh)) has = AnglesTo(vh, 110f, out yaw, out pitch);
            if (!has && _idleTime > 2.5f)
            {
                // Glance back at the camera when it's not straight behind; otherwise look around a bit.
                var cam = Camera.main;
                if (cam != null) has = AnglesTo(cam.transform.position, 120f, out yaw, out pitch);
                if (!has)
                {
                    if (Time.time >= _nextGlance)
                    {
                        _glanceYaw = Random.value < 0.35f ? 0f : Random.Range(-45f, 45f);
                        _nextGlance = Time.time + Random.Range(2.5f, 5.5f);
                    }
                    yaw = _glanceYaw;
                    pitch = -4f;
                    has = true;
                }
            }
            if (spinning || _body == null) has = false;

            float headYaw = has ? Mathf.Clamp(yaw * 0.6f, -48f, 48f) : 0f;
            float headPitch = has ? Mathf.Clamp(pitch * 0.5f, -16f, 14f) : 0f;
            float k = Smooth(has ? 6f : 4f, dt);
            _lookYaw = Mathf.Lerp(_lookYaw, headYaw, k);
            _lookPitch = Mathf.Lerp(_lookPitch, headPitch, k);

            // The eyes take the rest of the turn (they lead the head), plus small darting saccades.
            Vector2 eye = Vector2.zero;
            if (has) eye = new Vector2(Mathf.Clamp((yaw - _lookYaw) / 30f, -1f, 1f), Mathf.Clamp(-(pitch - _lookPitch) / 25f, -1f, 1f));
            if (Time.time >= _nextSaccade)
            {
                _saccade = Random.insideUnitCircle * (has ? 0.12f : 0.3f);
                _nextSaccade = Time.time + Random.Range(0.6f, 2.6f);
            }
            _eyeLook = Vector2.Lerp(_eyeLook, eye + _saccade, Smooth(22f, dt));
        }

        /// <summary>Yaw (right +) and pitch (down +) from the head to a world point; false if it's out of view.</summary>
        private bool AnglesTo(Vector3 world, float maxYaw, out float yaw, out float pitch)
        {
            Vector3 d = transform.InverseTransformPoint(world) - headCentre;
            float flat = Mathf.Sqrt(d.x * d.x + d.z * d.z);
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            pitch = Mathf.Atan2(-d.y, Mathf.Max(flat, 0.01f)) * Mathf.Rad2Deg;
            if (flat < 0.2f || Mathf.Abs(yaw) > maxYaw) return false;
            yaw = Mathf.Clamp(yaw, -80f, 80f);
            pitch = Mathf.Clamp(pitch, -35f, 35f);
            return true;
        }

        /// <summary>The head of the nearest villager in front of Asa and within a few metres.</summary>
        private bool TryVillagerHead(out Vector3 head)
        {
            head = Vector3.zero;
            float best = 4.5f * 4.5f;
            bool found = false;
            Vector3 p = transform.position;
            var all = Villager.All;
            for (int i = 0; i < all.Count; i++)
            {
                var v = all[i];
                if (v == null || !v.isActiveAndEnabled) continue;
                Vector3 d = v.transform.position - p;
                if (Mathf.Abs(d.y) > 2f) continue;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq >= best || Vector3.Angle(transform.forward, d) > 100f) continue;
                best = sq;
                var col = v.GetComponent<Collider>();
                float top = col != null ? col.bounds.max.y - 0.22f : v.transform.position.y + 1.1f;
                head = new Vector3(v.transform.position.x, top, v.transform.position.z);
                found = true;
            }
            return found;
        }

        // ------------------------------------------------------------------ expressions

        /// <summary>Chooses the face for the moment (hurt, swinging, falling, jumping, straining, locked on,
        /// playing, running, idle) and drives the lids, irises, brows and mouth of the sculpted rig.</summary>
        private void UpdateFace(MoveState state, float s01, float vy, bool airborne, float dt)
        {
            if (!sculpted) return;
            if (_jumpFaceT > 0f) _jumpFaceT -= dt;
            if (_hurtFaceT > 0f) _hurtFaceT -= dt;
            if (_oofT > 0f) _oofT -= dt;
            if (_overrideT > 0f) _overrideT -= dt;
            _airTime = airborne ? _airTime + dt : 0f;

            var combo = _sword != null ? _sword.Combo : null;
            bool swinging = combo != null && combo.Swinging;
            bool finisher = swinging && combo.Current.Kind == SwingKind.Finisher;
            bool falling = state == MoveState.Air && vy < -6.5f && _airTime > 0.35f;
            bool effort = (_pc != null && (_pc.IsHanging || _pc.IsOnLadder)) || _treeClimb > 0.5f;
            bool locked = _pc != null && _pc.CurrentLockTarget != null;
            bool playing = HelixController.Instance != null && HelixController.Instance.IsOut;

            FaceMouth m = FaceMouth.Neutral;
            float raise = 0f, angry = 0f, open = 1f, amp = 1f;
            if (_overrideT > 0f) { m = _overrideMouth; raise = _overrideRaise; angry = _overrideAngry; open = _overrideOpen; }
            else if (_hurtFaceT > 0f || state == MoveState.Stunned) { m = FaceMouth.Wince; raise = 0.25f; angry = -0.9f; open = 0.32f; }
            else if (swinging)
            {
                m = FaceMouth.Shout; angry = 1f; raise = -0.35f; open = 0.62f;
                // The yell is biggest on the fast part of the swing.
                float u = Mathf.Clamp01(combo.SwingTime / Mathf.Max(combo.CurrentDuration, 0.01f));
                amp = (finisher ? 1.2f : 1f) * (0.85f + 0.25f * Mathf.Sin(Mathf.Clamp01(u * 1.6f) * Mathf.PI));
            }
            else if (falling) { m = FaceMouth.Gasp; raise = 1f; angry = -0.5f; open = 1.2f; }
            else if (_jumpFaceT > 0f) { m = FaceMouth.OpenSmile; raise = 0.55f; open = 1.1f; }
            else if (_oofT > 0f) { m = FaceMouth.Wince; angry = -0.4f; open = 0.5f; }
            else if (effort) { m = FaceMouth.Frown; angry = 0.55f; open = 0.62f; }
            else if (locked) { m = FaceMouth.Frown; angry = 0.85f; raise = -0.2f; open = 0.85f; }
            else if (playing) { m = FaceMouth.Smile; raise = 0.25f; open = 0.78f; }
            else if (state == MoveState.Swimming) { m = FaceMouth.Neutral; raise = 0.2f; open = 0.95f; }
            else if (state == MoveState.Grounded && s01 > 0.75f) { m = FaceMouth.Neutral; angry = 0.3f; open = 0.92f; }
            else if (_idleTime > 1.2f) m = FaceMouth.Smile;

            if (m != _mouthNow)
            {
                _mouthNow = m;
                ShowMouth(m);
                _mouthPop = 0.72f; // the new shape pops in and springs out
                _mouthPopVel = 0f;
            }
            float k = Smooth(16f, dt);
            _browRaise = Mathf.Lerp(_browRaise, raise, k);
            _browAngry = Mathf.Lerp(_browAngry, angry, k);
            _eyeOpen = Mathf.Lerp(_eyeOpen, open, Smooth(20f, dt));
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 12);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                _mouthPopVel += ((1f - _mouthPop) * 500f - _mouthPopVel * 22f) * h;
                _mouthPop += _mouthPopVel * h;
            }

            // Eyes: whites squash for blinks and squints, stretch when wide; the upper lids follow.
            float y = Mathf.Max(_eyeOpen * _blinkOpen, 0.08f);
            float wide = Mathf.Max(0f, _eyeOpen - 1f);
            float closed = Mathf.Clamp01((1f - y) / 0.92f);
            float upLid = Mathf.Max(0f, y - 1f);
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                if (_whites[s] != null)
                    _whites[s].localScale = Vector3.Scale(_whiteScale[s], new Vector3(1f + wide * 0.5f, y, 1f));
                if (_irises[s] != null)
                {
                    float dx = _eyeLook.x * eyeWhiteSize.x * 0.32f, dy = _eyeLook.y * eyeWhiteSize.y * 0.22f;
                    float rho2 = Mathf.Clamp01(dx * dx / (eyeWhiteSize.x * eyeWhiteSize.x) + dy * dy / (eyeWhiteSize.y * eyeWhiteSize.y));
                    // Slide over the curved white (sink a little toward its edge).
                    float sink = eyeWhiteSize.z * (1f - Mathf.Sqrt(1f - rho2));
                    _irises[s].localPosition = _irisPos[s] + new Vector3(dx, dy, -sink);
                    _irises[s].localScale = _irisScale[s] * (1f - wide * 0.6f); // pupils shrink in a fright
                }
                if (_lids[s] != null)
                {
                    _lids[s].localPosition = _lidPos[s] + _lidRot[s] * new Vector3(0f, -closed * lidDrop + upLid * eyeWhiteSize.y, closed * lidForward);
                    _lids[s].localScale = new Vector3(_lidScale[s].x * (1f + wide * 0.5f), _lidScale[s].y * (1f - 0.65f * closed), _lidScale[s].z);
                }
                if (_brows[s] != null)
                {
                    float squint = Mathf.Clamp01(1f - _eyeOpen) * 0.006f;
                    _brows[s].localPosition = _browPos[s] + new Vector3(0f, _browRaise * 0.016f - squint, 0f);
                    _brows[s].localRotation = _browRot[s] * Quaternion.Euler(0f, 0f, side * _browAngry * 14f);
                }
            }

            if (_mouth != null)
            {
                float pop = _mouthPop;
                _mouth.localScale = new Vector3(_mouthScale.x * pop * Mathf.Lerp(1f, amp, 0.4f), _mouthScale.y * pop * amp, _mouthScale.z);
            }
        }
    }
}
