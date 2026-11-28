using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Makes a bush or tree feel alive: it rustles (springy lean plus a quick shiver) when Asa pushes
    /// through it, bumps into it at a run, or strikes it with the staff, shedding a few leaves (and petals,
    /// for flowering bushes) with a rustle sound. Trees also drop the odd leaf when a wind gust rolls over them.
    ///
    /// Staff hits are detected by reading <see cref="SwordController"/>'s public combo state rather than
    /// through <see cref="IHittable"/>: the sword calls Combo.RegisterHit() for anything IHittable it touches,
    /// even when TakeHit returns false, which would end that swing's hit window early and could let a bush
    /// "absorb" a swing meant for an enemy stepping in a frame later.
    ///
    /// The object's pivot must be at the base of the foliage; it needs no collider. Bushes and trees must
    /// not be static-batched (the builder clears that flag), or the rustle can't move them.
    /// </summary>
    public sealed class FoliageInteraction : MonoBehaviour
    {
        public enum Kind { Bush, Tree, Pine, Palm }

        public Kind kind = Kind.Bush;
        [Tooltip("Horizontal reach of the foliage around the pivot (m).")]
        public float radius = 0.7f;
        [Tooltip("Height of the top of the foliage above the pivot (m).")]
        public float height = 1f;
        [Tooltip("Trees: height of the canopy centre, where leaves fall from (m).")]
        public float canopyHeight = 3f;
        [Tooltip("Trees: trunk radius for bumps and staff hits (m).")]
        public float trunkRadius = 0.3f;

        [Header("Leaves")]
        public Color leafColor = new Color(0.36f, 0.62f, 0.24f);
        [Tooltip("Alpha 0 = no petals. Flowering bushes shed some petals with their leaves.")]
        public Color petalColor = new Color(1f, 1f, 1f, 0f);
        [Tooltip("Toon material for the leaves (a tinted copy is used: vertex colour on mesh particles renders black).")]
        public Material leafMaterial;
        public Mesh leafMesh;
        [Range(0f, 1f)] public float gustLeafChance = 0.3f;

        [Header("Feel")]
        [Tooltip("Lean (degrees) when pushed through or struck.")]
        public float maxTilt = 10f;

        private Quaternion _restRot;
        private Vector3 _restScale;
        private Vector3 _tilt, _tiltVel, _push;
        private float _shiver;
        private Vector3 _shiverAxis = Vector3.right;
        private float _phase;
        private bool _animating, _inside;
        private float _soundCooldown, _brushTimer, _gustTimer, _bumpCooldown;
        private int _lastSwingSeen;

        // ---- shared sword state, read once per frame
        private static int _swordFrame = -1;
        private static SwordController _sword;
        private static int _swingId;
        private static bool _wasSwinging, _hitWindow;
        private static float _lastSwingTime;
        private static int _lastComboIndex;
        private static Vector3 _swingCentre, _swingFwd;
        private static float _swingRadius, _swingArc;
        private static float _lastGlobalSound;

        // ---- shared pooled leaf particle systems, one per (quantised) tint
        private static readonly Dictionary<int, ParticleSystem> Systems = new Dictionary<int, ParticleSystem>();
        private const int MaxSystems = 32;

        private void Awake()
        {
            _restRot = transform.rotation;
            _restScale = transform.localScale;
            _phase = Random.value * 10f;
            _gustTimer = Random.value * 0.5f;
            _lastSwingSeen = -1;
        }

        private void OnDisable()
        {
            if (_animating) ResetPose();
        }

        // ------------------------------------------------------------------ update

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _soundCooldown -= dt;
            _bumpCooldown -= dt;

            UpdateSwordState();
            var player = PlayerController.Instance;
            bool near = false;
            if (player != null && !player.IsOnBoat)
            {
                Vector3 pp = player.transform.position;
                Vector3 pos = transform.position;
                float dx = pp.x - pos.x, dz = pp.z - pos.z;
                float reach = Mathf.Max(radius, trunkRadius) + 3f;
                if (dx * dx + dz * dz < reach * reach)
                {
                    near = true;
                    Interact(player, pp, dt);
                }
            }
            if (!near) { _inside = false; _push = Vector3.zero; }
            if (kind != Kind.Bush) GustLeaves(dt);
            if (_animating) Animate(dt);
        }

        private void Interact(PlayerController player, Vector3 pp, float dt)
        {
            Vector3 pos = transform.position;
            Vector3 d = pos - pp; d.y = 0f;
            float dist = d.magnitude;
            Vector3 away = dist > 0.01f ? d / dist : FlatForward(player.transform);
            Vector3 v = player.Velocity; v.y = 0f;
            float speed = v.magnitude;

            if (kind == Kind.Bush)
            {
                float r = radius + 0.3f;
                bool inside = dist < r && pp.y > pos.y - 0.8f && pp.y < pos.y + height + 0.3f;
                _push = inside ? away * (maxTilt * Mathf.Clamp01(1.25f - dist / r) * Mathf.Clamp01(0.35f + speed * 0.3f)) : Vector3.zero;
                if (inside) _animating = true;
                if (inside && !_inside && speed > 1f)
                    Rustle(Mathf.Clamp01(0.45f + speed * 0.06f), away, Random.Range(1, 4), 0.25f, false);
                else if (inside && speed > 2.5f)
                {
                    _brushTimer -= dt;
                    if (_brushTimer <= 0f)
                    {
                        _brushTimer = Random.Range(0.35f, 0.6f);
                        Rustle(0.3f, away, Random.value < 0.6f ? 1 : 0, 0f, false);
                    }
                }
                _inside = inside;
            }
            else
            {
                // Running into the trunk shakes the canopy.
                bool touching = dist < trunkRadius + 0.7f;
                if (touching && !_inside && speed > 3.2f && _bumpCooldown <= 0f)
                {
                    _bumpCooldown = 1.2f;
                    Rustle(0.45f, away, Random.Range(2, 5), 0f, true);
                }
                _inside = touching;
            }

            // Staff strikes.
            if (_hitWindow && _lastSwingSeen != _swingId)
            {
                bool bush = kind == Kind.Bush;
                float r = bush ? radius : trunkRadius + 0.25f;
                Vector3 target = bush ? pos + Vector3.up * (height * 0.5f) : pos;
                Vector3 toC = target - _swingCentre; toC.y = 0f;
                bool vertical = !bush || Mathf.Abs(target.y - _swingCentre.y) < height * 0.5f + 1.1f;
                if (vertical && toC.magnitude < _swingRadius + r)
                {
                    Vector3 toF = pos - pp; toF.y = 0f;
                    if (toF.magnitude < r + 0.7f || Vector3.Angle(_swingFwd, toF) <= _swingArc * 0.5f + 20f)
                    {
                        _lastSwingSeen = _swingId;
                        Vector3 dir = toF.sqrMagnitude > 1e-4f ? toF.normalized : _swingFwd;
                        if (bush) Rustle(1f, dir, Random.Range(5, 9), 0.6f, false);
                        else Rustle(0.6f, dir, Random.Range(3, 6), 0f, true);
                    }
                }
            }
        }

        private static Vector3 FlatForward(Transform t)
        {
            Vector3 f = t.forward; f.y = 0f;
            return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
        }

        // ------------------------------------------------------------------ sword

        private static void UpdateSwordState()
        {
            if (_swordFrame == Time.frameCount) return;
            _swordFrame = Time.frameCount;
            _hitWindow = false;
            var player = PlayerController.Instance;
            if (player == null) { _wasSwinging = false; return; }
            if (_sword == null || _sword.gameObject != player.gameObject) _sword = player.GetComponent<SwordController>();
            var combo = _sword != null ? _sword.Combo : null;
            if (combo == null) { _wasSwinging = false; return; }

            bool swinging = combo.Swinging;
            if (swinging && (!_wasSwinging || combo.SwingTime < _lastSwingTime || combo.ComboIndex != _lastComboIndex)) _swingId++;
            _wasSwinging = swinging;
            _lastSwingTime = combo.SwingTime;
            _lastComboIndex = combo.ComboIndex;
            if (!swinging) return;

            var tuning = combo.Tuning;
            float scale = combo.CurrentDuration / Mathf.Max(tuning.SwingDuration, 1e-3f);
            // A little longer than the sword's own window: foliage is forgiving.
            _hitWindow = combo.SwingTime >= tuning.HitStart * scale && combo.SwingTime <= tuning.HitEnd * scale + 0.06f;
            if (!_hitWindow) return;

            Transform facing = player.visual != null ? player.visual : player.transform;
            _swingFwd = FlatForward(facing);
            _swingRadius = _sword.reach * 0.75f;
            _swingArc = _sword.arcDegrees;
            _swingCentre = player.transform.position + Vector3.up * 0.8f + _swingFwd * (_sword.reach * 0.5f);
        }

        // ------------------------------------------------------------------ rustle

        /// <summary>Shake this plant. strength 0..1, dir = horizontal push direction.</summary>
        public void Rustle(float strength, Vector3 dir, int leaves, float upSpeed, bool fromCanopy)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-4f) dir.Normalize();
            float impulse = kind == Kind.Bush ? 170f : 40f;
            _tiltVel += dir * (impulse * strength);
            _shiver = Mathf.Max(_shiver, strength);
            Vector3 axis = Vector3.Cross(Vector3.up, dir);
            _shiverAxis = axis.sqrMagnitude > 1e-4f ? axis.normalized : Vector3.right;
            _animating = true;

            Vector3 centre = transform.position + Vector3.up * (kind == Kind.Bush ? height * 0.55f : canopyHeight);
            if (_soundCooldown <= 0f && Time.time - _lastGlobalSound > 0.06f)
            {
                _soundCooldown = 0.3f;
                _lastGlobalSound = Time.time;
                float vol = kind == Kind.Bush ? 0.8f + strength * 1.1f : 0.6f + strength * 0.9f;
                GameAudio.Play(GameAudio.Sfx.Footstep, centre, vol, Random.Range(1.28f, 1.55f));
                if (strength > 0.7f) GameAudio.Play(GameAudio.Sfx.Footstep, centre, vol * 0.6f, Random.Range(1.6f, 1.8f));
            }

            if (leaves > 0)
            {
                float spread = kind == Kind.Bush ? radius * 0.8f : Mathf.Max(radius * 0.6f, 0.8f);
                EmitLeaves(leaves, centre, spread, dir * (kind == Kind.Bush ? 1.2f : 0.5f) * strength, upSpeed, fromCanopy);
            }
        }

        private void Animate(float dt)
        {
            bool bush = kind == Kind.Bush;
            float k = bush ? (_inside ? 160f : 110f) : 55f;
            float damping = bush ? (_inside ? 16f : 8f) : 4.5f;
            _tiltVel += (_push - _tilt) * (k * dt);
            _tiltVel *= Mathf.Exp(-damping * dt);
            _tilt += _tiltVel * dt;
            _tilt.y = 0f;
            float limit = bush ? maxTilt * 1.6f : Mathf.Min(maxTilt, 4f);
            if (_tilt.magnitude > limit) _tilt = _tilt.normalized * limit;
            _shiver = Mathf.Max(0f, _shiver - dt * (bush ? 1.8f : 1.1f));

            if (!_inside && _shiver <= 0f && _tilt.sqrMagnitude < 0.0025f && _tiltVel.sqrMagnitude < 0.01f)
            {
                ResetPose();
                return;
            }

            float angle = _tilt.magnitude;
            Quaternion lean = angle > 0.001f ? Quaternion.AngleAxis(angle, Vector3.Cross(Vector3.up, _tilt / angle)) : Quaternion.identity;
            float t = Time.time + _phase;
            float shake = Mathf.Sin(t * (bush ? 31f : 17f)) * _shiver * (bush ? 5f : 1.4f);
            transform.rotation = lean * Quaternion.AngleAxis(shake, _shiverAxis) * _restRot;
            if (bush)
            {
                float wob = Mathf.Sin(t * 23f) * 0.05f * _shiver;
                transform.localScale = new Vector3(_restScale.x * (1f + wob), _restScale.y * (1f - 0.07f * _shiver), _restScale.z * (1f + wob));
            }
        }

        private void ResetPose()
        {
            _animating = false;
            _tilt = Vector3.zero; _tiltVel = Vector3.zero; _shiver = 0f;
            transform.rotation = _restRot;
            transform.localScale = _restScale;
        }

        // ------------------------------------------------------------------ wind gusts

        private void GustLeaves(float dt)
        {
            _gustTimer -= dt;
            if (_gustTimer > 0f) return;
            _gustTimer = Random.Range(0.35f, 0.5f);
            var wind = WindSystem.Instance;
            if (wind == null || wind.strength < 0.25f || leafMesh == null || leafMaterial == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 pos = transform.position;
            if ((cam.transform.position - pos).sqrMagnitude > 45f * 45f) return;
            // The same slow gust wave the foliage shader sways with.
            Vector3 dir = wind.Direction;
            float gust = 0.55f + 0.45f * Mathf.Sin(Time.time * 0.6f - (pos.x * dir.x + pos.z * dir.z) * 0.05f);
            if (gust < 0.9f || Random.value > gustLeafChance * wind.strength) return;
            Vector3 centre = pos + Vector3.up * canopyHeight;
            EmitLeaves(Random.Range(1, 3), centre, Mathf.Max(radius * 0.6f, 0.8f), Vector3.zero, 0f, true);
        }

        // ------------------------------------------------------------------ leaves

        private void EmitLeaves(int count, Vector3 centre, float spread, Vector3 push, float upSpeed, bool fromCanopy)
        {
            if (leafMesh == null || leafMaterial == null || count <= 0) return;
            Vector3 wind = Vector3.zero;
            var ws = WindSystem.Instance;
            if (ws != null) wind = ws.Direction * ws.strength;
            bool petals = petalColor.a > 0.5f;
            for (int i = 0; i < count; i++)
            {
                bool petal = petals && Random.value < 0.3f;
                Color c = petal ? petalColor : leafColor * (Random.value < 0.5f ? 1.12f : 0.84f);
                var ps = SystemFor(c);
                if (ps == null) return;
                Vector3 off = Random.insideUnitSphere * spread;
                off.y *= fromCanopy ? 0.45f : 0.6f;
                var p = new ParticleSystem.EmitParams
                {
                    position = centre + off,
                    velocity = push * Random.Range(0.5f, 1.3f) + wind * Random.Range(0.6f, 1.4f)
                               + Vector3.up * Random.Range(0f, upSpeed) + Random.insideUnitSphere * 0.35f,
                    startSize = Random.Range(0.85f, 1.3f) * (petal ? 0.8f : 1f),
                    startLifetime = fromCanopy ? Random.Range(4.5f, 7f) : Random.Range(2.8f, 4.5f),
                    startColor = Color.white,
                    rotation3D = new Vector3(Random.value * 360f, Random.value * 360f, Random.value * 360f),
                };
                ps.Emit(p, 1);
            }
        }

        private ParticleSystem SystemFor(Color c)
        {
            int key = Quantise(c.r) | (Quantise(c.g) << 4) | (Quantise(c.b) << 8);
            if (Systems.TryGetValue(key, out var ps) && ps != null) return ps;
            if (Systems.Count >= MaxSystems)
            {
                // Reuse the nearest existing tint (forget destroyed ones first, e.g. after a scene reload).
                int best = -1, bestD = int.MaxValue;
                var dead = new List<int>();
                foreach (var kv in Systems)
                {
                    if (kv.Value == null) { dead.Add(kv.Key); continue; }
                    int d = Sq((kv.Key & 15) - (key & 15)) + Sq(((kv.Key >> 4) & 15) - ((key >> 4) & 15)) + Sq(((kv.Key >> 8) & 15) - ((key >> 8) & 15));
                    if (d < bestD) { bestD = d; best = kv.Key; }
                }
                foreach (int k in dead) Systems.Remove(k);
                if (Systems.Count >= MaxSystems && best >= 0) return Systems[best];
            }
            ps = MakeSystem(new Color(((key & 15) + 0.5f) / 16f, (((key >> 4) & 15) + 0.5f) / 16f, (((key >> 8) & 15) + 0.5f) / 16f));
            Systems[key] = ps;
            return ps;
        }

        private static int Quantise(float v) => Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(v) * 16f), 0, 15);
        private static int Sq(int v) => v * v;

        private ParticleSystem MakeSystem(Color tint)
        {
            tint.a = 1f;
            var mat = new Material(leafMaterial) { name = "Leaf Tint " + ColorUtility.ToHtmlStringRGB(tint) };
            if (mat.HasProperty("_UseVertexColor")) mat.SetFloat("_UseVertexColor", 0f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", Color.Lerp(tint * 0.68f, new Color(0.4f, 0.45f, 0.62f), 0.25f));
            if (mat.HasProperty("_WindAmount")) mat.SetFloat("_WindAmount", 0f);
            if (mat.HasProperty("_OutlineEnabled")) mat.SetFloat("_OutlineEnabled", 0f);
            if (mat.HasProperty("_PaintStrength")) mat.SetFloat("_PaintStrength", 0f);

            var go = new GameObject("Falling Leaves " + ColorUtility.ToHtmlStringRGB(tint));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.13f;   // drifts down at about 1 m/s with the drag below
            main.maxParticles = 160;
            main.startSize3D = false;
            main.startRotation3D = true;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.drag = 1.25f; limit.multiplyDragByParticleSize = false;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f)));
            // Tumble while falling, lie still once landed.
            var rbs = ps.rotationBySpeed; rbs.enabled = true; rbs.separateAxes = true;
            rbs.x = new ParticleSystem.MinMaxCurve(-9f, 9f); rbs.y = new ParticleSystem.MinMaxCurve(-4f, 4f); rbs.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
            rbs.range = new Vector2(0f, 1.2f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.45f; noise.frequency = 0.6f; noise.scrollSpeed = 0.3f;
            // Land on the ground (Ignore Raycast, layer 2, is skipped so grass-clump triggers don't catch them).
            var col = ps.collision; col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.dampen = 0.95f;
            col.bounce = 0f;
            col.lifetimeLoss = 0f;
            col.radiusScale = 0.2f;
            col.quality = ParticleSystemCollisionQuality.Medium;
            col.enableDynamicColliders = false;
            col.collidesWith = ~(1 << 2);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = leafMesh;
            r.alignment = ParticleSystemRenderSpace.World;
            r.enableGPUInstancing = false;
            ps.Play();
            return ps;
        }
    }
}
