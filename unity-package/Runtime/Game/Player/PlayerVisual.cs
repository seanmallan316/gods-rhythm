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

        private Transform _body;
        private Transform _scarfTail;
        private Vector3 _scale = Vector3.one;
        private Vector3 _scaleVel;
        private float _bobPhase;
        private float _rollTimer, _rollDuration;
        private float _flashTimer;
        private Renderer[] _renderers;

        private void Awake()
        {
            if (transform.Find("Body") == null) Build();
            _body = transform.Find("Body");
            _scarfTail = _body != null ? _body.Find("ScarfTail") : null;
            _renderers = GetComponentsInChildren<Renderer>();
        }

        /// <summary>Builds the placeholder character from primitives (also used by the editor scene builder).</summary>
        public void Build()
        {
            var body = new GameObject("Body").transform;
            body.SetParent(transform, false);

            // Proportions: a young boy ~1.25 m tall with a big head (storybook style).
            Part(body, PrimitiveType.Capsule, "Torso", new Vector3(0f, 0.55f, 0f), new Vector3(0.42f, 0.34f, 0.34f), tunicMaterial);
            Part(body, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.02f, 0f), new Vector3(0.52f, 0.5f, 0.5f), skinMaterial);
            Part(body, PrimitiveType.Sphere, "Hair", new Vector3(0f, 1.12f, -0.04f), new Vector3(0.56f, 0.38f, 0.54f), hairMaterial);
            Part(body, PrimitiveType.Sphere, "EyeL", new Vector3(-0.1f, 1.04f, 0.22f), new Vector3(0.09f, 0.13f, 0.05f), eyeMaterial);
            Part(body, PrimitiveType.Sphere, "EyeR", new Vector3(0.1f, 1.04f, 0.22f), new Vector3(0.09f, 0.13f, 0.05f), eyeMaterial);
            Part(body, PrimitiveType.Capsule, "Scarf", new Vector3(0f, 0.8f, 0f), new Vector3(0.46f, 0.07f, 0.4f), scarfMaterial);
            var tail = Part(body, PrimitiveType.Cube, "ScarfTail", new Vector3(0.08f, 0.72f, -0.2f), new Vector3(0.1f, 0.03f, 0.32f), scarfMaterial);
            tail.localRotation = Quaternion.Euler(20f, 10f, 0f);
            Part(body, PrimitiveType.Capsule, "LegL", new Vector3(-0.1f, 0.17f, 0f), new Vector3(0.13f, 0.18f, 0.13f), tunicMaterial);
            Part(body, PrimitiveType.Capsule, "LegR", new Vector3(0.1f, 0.17f, 0f), new Vector3(0.13f, 0.18f, 0.13f), tunicMaterial);
            Part(body, PrimitiveType.Capsule, "ArmL", new Vector3(-0.27f, 0.6f, 0f), new Vector3(0.1f, 0.2f, 0.1f), skinMaterial);
            Part(body, PrimitiveType.Capsule, "ArmR", new Vector3(0.27f, 0.6f, 0f), new Vector3(0.1f, 0.2f, 0.1f), skinMaterial);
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

            // Spring the scale back to normal.
            _scale = Vector3.SmoothDamp(_scale, Vector3.one, ref _scaleVel, 0.08f, Mathf.Infinity, dt);
            _body.localScale = _scale;

            // Running bob and forward lean.
            float bob = 0f;
            float lean = 0f;
            if (state == MoveState.Grounded && speed01 > 0.05f)
            {
                _bobPhase += dt * Mathf.Lerp(6f, 15f, speed01);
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
