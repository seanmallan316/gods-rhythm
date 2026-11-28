using GodsRhythm.Core.Combat;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A clump of tall grass. The staff cuts it: the blades vanish, a short stubble remains, cut pieces
    /// spray out and tumble down, and now and then something is hidden in it (see <see cref="Cut"/>).
    /// It grows back after a while. Walking through it bends the blades away from Asa.
    /// The sword finds it through a trigger collider on this object (or a child).
    /// </summary>
    public sealed class CuttableGrass : MonoBehaviour, IHittable
    {
        /// <summary>Raised when a clump is cut and its hidden-item roll succeeds (position = where to spawn it).
        /// Pickups subscribe to this, so the grass has no compile dependency on them.</summary>
        public static event System.Action<Vector3> Cut;

        [Tooltip("The tall blades (hidden when cut). Its pivot should sit at the base of the clump.")]
        public Transform blades;
        [Tooltip("Short stubble shown while cut.")]
        public GameObject stubble;
        public float regrowSeconds = 40f;
        [Range(0f, 1f)] public float itemChance = 0.15f;

        [Header("Cut pieces")]
        [Tooltip("Toon material for the flying pieces. A tinted copy is used (vertex colour on mesh particles renders black).")]
        public Material pieceMaterial;
        public Mesh pieceMesh;
        public Color pieceColor = new Color(0.42f, 0.72f, 0.28f);
        [Range(1, 30)] public int minPieces = 10;
        [Range(1, 30)] public int maxPieces = 16;

        [Header("Brushing")]
        public float bendRadius = 0.95f;
        public float maxBend = 38f;

        public bool IsCut => _cut;

        private bool _cut;
        private float _cutTimer;
        private float _grow = 1f;           // 0..1 regrow animation
        private Quaternion _bladesRest;
        private Vector3 _bladesScale = Vector3.one;
        private Vector3 _tilt, _tiltVel;    // world-horizontal bend vector, magnitude in degrees
        private bool _wasInside;
        private float _rustleCooldown;

        // Shared, pooled particle systems for every clump: a light and a dark green.
        private static ParticleSystem _light, _dark;

        private void Awake()
        {
            if (blades != null)
            {
                _bladesRest = blades.localRotation;
                _bladesScale = blades.localScale;
            }
            if (stubble != null) stubble.SetActive(false);
        }

        // ------------------------------------------------------------ IHittable

        public bool TakeHit(int damage, Vector3 from, SwingInfo swing, out bool killed)
        {
            killed = false;
            if (_cut) return false;
            DoCut(from);
            return true;
        }

        private void DoCut(Vector3 from)
        {
            _cut = true;
            _cutTimer = 0f;
            _tilt = Vector3.zero; _tiltVel = Vector3.zero;
            if (blades != null)
            {
                blades.localRotation = _bladesRest;
                blades.localScale = _bladesScale;
                blades.gameObject.SetActive(false);
            }
            if (stubble != null) stubble.SetActive(true);

            Vector3 pos = transform.position;
            GameAudio.Play(GameAudio.Sfx.Footstep, pos, 2.2f, 1.35f);
            Burst(pos, from);

            if (Random.value < itemChance)
            {
                var handler = Cut;
                if (handler != null) handler(pos + Vector3.up * 0.3f);
            }
        }

        // ------------------------------------------------------------ update

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_cut)
            {
                _cutTimer += dt;
                if (_cutTimer >= regrowSeconds) Regrow();
                return;
            }

            if (blades == null) return;

            if (_grow < 1f)
            {
                _grow = Mathf.Min(1f, _grow + dt / 0.9f);
                float g = 1f - (1f - _grow) * (1f - _grow);
                blades.localScale = new Vector3(_bladesScale.x, _bladesScale.y * Mathf.Lerp(0.15f, 1f, g), _bladesScale.z);
            }

            // Bend away from Asa while she walks through.
            Vector3 target = Vector3.zero;
            bool inside = false;
            var player = PlayerController.Instance;
            Vector3 pos = transform.position;
            if (player != null && !player.IsOnBoat)
            {
                Vector3 d = pos - player.transform.position;
                float dy = d.y;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist < bendRadius && dy > -1.5f && dy < 1.2f)
                {
                    inside = true;
                    Vector3 away = dist > 0.01f ? d / dist : player.transform.forward;
                    away.y = 0f;
                    target = away.normalized * (maxBend * Mathf.Clamp01(1.15f - dist / bendRadius));
                }
            }

            _rustleCooldown -= dt;
            if (inside && !_wasInside && _rustleCooldown <= 0f && player != null && player.Velocity.sqrMagnitude > 1f)
            {
                GameAudio.Play(GameAudio.Sfx.Footstep, pos, 1.1f, 1.25f);
                _rustleCooldown = 0.7f;
            }
            _wasInside = inside;

            // Resting and nobody near: nothing to do.
            if (!inside && _tilt.sqrMagnitude < 0.01f && _tiltVel.sqrMagnitude < 0.01f)
            {
                if (_tilt != Vector3.zero)
                {
                    _tilt = Vector3.zero; _tiltVel = Vector3.zero;
                    blades.localRotation = _bladesRest;
                }
                return;
            }

            // Springy: snaps aside quickly, wobbles back upright.
            float k = inside ? 180f : 90f;
            float damping = inside ? 18f : 7f;
            _tiltVel += (target - _tilt) * (k * dt);
            _tiltVel *= Mathf.Exp(-damping * dt);
            _tilt += _tiltVel * dt;
            _tilt.y = 0f;

            float angle = _tilt.magnitude;
            if (angle < 0.01f)
            {
                blades.localRotation = _bladesRest;
                return;
            }
            Vector3 axis = Vector3.Cross(Vector3.up, _tilt / angle);
            Quaternion world = Quaternion.AngleAxis(Mathf.Min(angle, 70f), axis);
            Quaternion parent = blades.parent != null ? blades.parent.rotation : Quaternion.identity;
            blades.localRotation = Quaternion.Inverse(parent) * world * parent * _bladesRest;
        }

        private void Regrow()
        {
            _cut = false;
            _grow = 0f;
            if (stubble != null) stubble.SetActive(false);
            if (blades != null)
            {
                blades.localRotation = _bladesRest;
                blades.localScale = new Vector3(_bladesScale.x, _bladesScale.y * 0.15f, _bladesScale.z);
                blades.gameObject.SetActive(true);
            }
        }

        // ------------------------------------------------------------ cut pieces

        private void Burst(Vector3 pos, Vector3 from)
        {
            if (pieceMaterial == null || pieceMesh == null) return;
            if (_light == null) _light = MakeSystem("Cut Grass Pieces (light)", Tint(pieceColor * 1.12f));
            if (_dark == null) _dark = MakeSystem("Cut Grass Pieces (dark)", Tint(pieceColor * 0.78f));
            if (_light == null || _dark == null) return;

            Vector3 away = pos - from; away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
            int count = Random.Range(minPieces, Mathf.Max(minPieces, maxPieces) + 1);
            for (int i = 0; i < count; i++)
            {
                Vector2 disk = Random.insideUnitCircle * 0.3f;
                var p = new ParticleSystem.EmitParams
                {
                    position = pos + new Vector3(disk.x, Random.Range(0.15f, 0.55f), disk.y),
                    velocity = away * Random.Range(0.8f, 2.6f) + Vector3.up * Random.Range(2.2f, 4.2f) + Random.insideUnitSphere * 1.2f,
                    startSize = Random.Range(0.8f, 1.35f),
                    startLifetime = Random.Range(1.3f, 2.1f),
                    startColor = Color.white,
                    rotation3D = new Vector3(Random.value * 360f, Random.value * 360f, Random.value * 360f),
                };
                ((i & 1) == 0 ? _light : _dark).Emit(p, 1);
            }
        }

        private Material Tint(Color c)
        {
            c.a = 1f;
            var m = new Material(pieceMaterial) { name = "Cut Grass Tint " + ColorUtility.ToHtmlStringRGB(c) };
            if (m.HasProperty("_UseVertexColor")) m.SetFloat("_UseVertexColor", 0f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_ShadeColor")) m.SetColor("_ShadeColor", Color.Lerp(c * 0.7f, new Color(0.4f, 0.45f, 0.62f), 0.25f));
            if (m.HasProperty("_WindAmount")) m.SetFloat("_WindAmount", 0f);
            if (m.HasProperty("_OutlineEnabled")) m.SetFloat("_OutlineEnabled", 0f);
            return m;
        }

        private ParticleSystem MakeSystem(string name, Material mat)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.75f;
            main.maxParticles = 300;
            main.startSize3D = false;
            main.startRotation3D = true;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.drag = 1.6f; limit.multiplyDragByParticleSize = false;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)));
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-7f, 7f); rot.y = new ParticleSystem.MinMaxCurve(-4f, 4f); rot.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.8f; noise.frequency = 0.9f;
            // Land on the ground instead of falling through it. Grass clumps sit on the Ignore Raycast layer
            // (2), which is excluded so the pieces don't bounce off their invisible trigger spheres.
            var col = ps.collision; col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.dampen = 0.75f;
            col.bounce = 0.1f;
            col.lifetimeLoss = 0f;
            col.radiusScale = 0.25f;
            col.quality = ParticleSystemCollisionQuality.Medium;
            col.enableDynamicColliders = false;
            col.collidesWith = ~(1 << 2);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = pieceMesh;
            r.alignment = ParticleSystemRenderSpace.World;
            r.enableGPUInstancing = false;
            ps.Play();
            return ps;
        }
    }
}
