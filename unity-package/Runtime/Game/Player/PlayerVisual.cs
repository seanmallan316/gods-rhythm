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

        private void Awake()
        {
            if (transform.Find("Body") == null) Build();
            _body = transform.Find("Body");
            _scarfTail = _body != null ? _body.Find("ScarfTail") : null;
            _renderers = GetComponentsInChildren<Renderer>();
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

        /// <summary>Footstep sound for the surface underfoot: wood on the dock and boards, grass elsewhere.</summary>
        private void Footstep(float speed01)
        {
            Vector3 p = transform.position;
            bool wood = Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 1f, ~0, QueryTriggerInteraction.Ignore) &&
                        (hit.collider.name.Contains("Dock") || hit.collider.name.Contains("Plank") || hit.collider.name.Contains("Step"));
            GameAudio.Play(wood ? GameAudio.Sfx.FootstepWood : GameAudio.Sfx.Footstep, p, Mathf.Lerp(0.55f, 1f, speed01));
            // Sprinting kicks up a little dust now and then (not on the boards).
            if (!wood && speed01 > 0.75f && Random.value < 0.45f) GameFX.Dust(p, 1, 0.2f, 0.5f);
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

        public void Stretch() => _scale = new Vector3(0.82f, 1.25f, 0.82f);
        public void Squash(float amount) => _scale = Vector3.Lerp(Vector3.one, new Vector3(1.3f, 0.65f, 1.3f), 0.35f + 0.65f * amount);
        public void Roll(float duration) { _rollTimer = duration; _rollDuration = duration; }
        public void Climb(float duration) => _scale = new Vector3(0.9f, 1.15f, 0.9f);
        public void Flash(float duration) => _flashTimer = duration;

        public void SetMotion(float speed01, MoveState state, float dt)
        {
            if (_body == null) return;

            // Spring the scale back to normal, with a slow breath when standing still.
            _scale = Vector3.SmoothDamp(_scale, Vector3.one, ref _scaleVel, 0.08f, Mathf.Infinity, dt);
            _breathPhase += dt * 2.1f;
            float breath = (state == MoveState.Grounded && speed01 < 0.05f) ? Mathf.Sin(_breathPhase) * 0.018f : 0f;
            _body.localScale = Vector3.Scale(_scale, new Vector3(1f - breath * 0.4f, 1f + breath, 1f - breath * 0.4f));
            UpdateBlink();

            // Running bob and forward lean.
            float bob = 0f;
            float lean = 0f;
            if (state == MoveState.Grounded && speed01 > 0.05f)
            {
                float before = _bobPhase;
                _bobPhase += dt * Mathf.Lerp(6f, 15f, speed01);
                // A footstep each time the running bob touches down (every half cycle).
                if (Mathf.Floor(_bobPhase / Mathf.PI) != Mathf.Floor(before / Mathf.PI)) Footstep(speed01);
                bob = Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.06f * speed01;
                lean = 10f * speed01;
            }
            if (state == MoveState.Swimming)
            {
                _bobPhase += dt * 4f;
                bob = Mathf.Sin(_bobPhase) * 0.05f - 0.35f;
                lean = 55f;
            }

            Quaternion rot = Quaternion.Euler(lean, 0f, 0f);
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
    }
}
