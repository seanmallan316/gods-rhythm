using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The signature "wind trail": thin white ribbons drifting downwind through the air around the camera,
    /// now and then curling into a small loop, fading in and out. A fixed pool of LineRenderers whose points
    /// are recomputed each frame from an analytic path (no per-frame allocation). Reads WindSystem for
    /// direction and strength; shown on the title screen too.
    /// </summary>
    public sealed class WindStreaks : MonoBehaviour
    {
        [Tooltip("Additive glow material (HelixGlow). A copy with a soft-edged ribbon texture is made at runtime.")]
        public Material streakMaterial;
        [Min(1)] public int minAlive = 8;
        [Min(1)] public int maxAlive = 14;
        public float minDistance = 6f;
        public float maxDistance = 25f;
        [Tooltip("Height above the ground or sea, metres.")]
        public float minHeight = 1f;
        public float maxHeight = 8f;
        public float minWidth = 0.06f;
        public float maxWidth = 0.12f;
        [Range(0f, 1f)] public float loopChance = 0.4f;
        [Tooltip("Speed along the wind at strength 0 and 1 (m/s).")]
        public Vector2 speedRange = new Vector2(3.5f, 9f);

        private const int Points = 36;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private sealed class Streak
        {
            public LineRenderer line;
            public bool alive;
            public float age, life, trail, speed, baseWidth;
            public Vector3 origin, wind, side, loopAxis;
            public float waveAmp, waveFreq, wavePhase, bobAmp, bobFreq;
            public bool loops;
            public float loopStart, loopDur, loopRadius;
        }

        private Streak[] _pool;
        private Vector3[] _pts;
        private MaterialPropertyBlock _mpb;
        private Material _mat;
        private Color _baseColor = new Color(0.9f, 0.95f, 1f, 1f);
        private bool _hasColor;
        private float _spawnCooldown;
        private Camera _cam;

        private void Awake()
        {
            _pts = new Vector3[Points];
            _mpb = new MaterialPropertyBlock();
            if (streakMaterial != null)
            {
                _mat = new Material(streakMaterial) { name = "Wind Streak (runtime)" };
                var tex = RibbonTexture();
                if (_mat.HasProperty("_BaseMap")) _mat.SetTexture("_BaseMap", tex);
                _mat.mainTexture = tex;
                _hasColor = _mat.HasProperty(ColorId);
                if (_hasColor) _baseColor = _mat.GetColor(ColorId);
            }

            int n = Mathf.Max(maxAlive, minAlive);
            _pool = new Streak[n];
            var widthCurve = new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.25f, 0.75f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0.15f));
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.3f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0.4f, 1f) });
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("Wind Streak " + i);
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = Points;
                lr.alignment = LineAlignment.View;
                lr.textureMode = LineTextureMode.Stretch;
                lr.numCornerVertices = 2;
                lr.numCapVertices = 0;
                lr.widthCurve = widthCurve;
                lr.widthMultiplier = 0.1f;
                lr.colorGradient = grad;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                lr.sharedMaterial = _mat;
                lr.enabled = false;
                _pool[i] = new Streak { line = lr };
            }
        }

        private void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }

        private void Update()
        {
            if (_mat == null) return;
            if (_cam == null || !_cam.isActiveAndEnabled) _cam = Camera.main;
            if (_cam == null) return;

            float dt = Time.deltaTime;
            Vector3 camPos = _cam.transform.position;
            var wind = WindSystem.Instance;
            float strength = wind != null ? wind.strength : 0.6f;

            int alive = 0;
            for (int i = 0; i < _pool.Length; i++)
            {
                var s = _pool[i];
                if (!s.alive) continue;
                s.age += dt;
                Vector3 head = PathPoint(s, s.age);
                Vector3 d = head - camPos; d.y = 0f;
                if (s.age >= s.life + s.trail || d.sqrMagnitude > (maxDistance + 20f) * (maxDistance + 20f))
                {
                    s.alive = false;
                    s.line.enabled = false;
                    continue;
                }
                alive++;
                Draw(s);
            }

            // Calm air: no new streaks (live ones finish their drift).
            int target = strength < 0.05f ? 0 : Mathf.RoundToInt(Mathf.Lerp(minAlive, maxAlive, Mathf.Clamp01(strength)));
            target = Mathf.Min(target, _pool.Length);
            _spawnCooldown -= dt;
            if (alive < target && _spawnCooldown <= 0f)
            {
                for (int i = 0; i < _pool.Length; i++)
                {
                    if (_pool[i].alive) continue;
                    Spawn(_pool[i], camPos, wind, strength);
                    break;
                }
                // Stagger spawns so the streaks never pop in as a group.
                _spawnCooldown = Random.Range(0.12f, 0.45f);
            }
        }

        private void Spawn(Streak s, Vector3 camPos, WindSystem wind, float strength)
        {
            Vector3 w = wind != null ? wind.Direction : new Vector3(0.7071f, 0f, 0.7071f);
            w.y = 0f;
            if (w.sqrMagnitude < 1e-4f) w = Vector3.forward;
            w.Normalize();
            // A little spread around the wind heading so they aren't all parallel.
            w = Quaternion.Euler(0f, Random.Range(-12f, 12f), 0f) * w;

            s.wind = w;
            s.side = new Vector3(-w.z, 0f, w.x);
            s.speed = Mathf.Lerp(speedRange.x, speedRange.y, Mathf.Clamp01(strength)) * Random.Range(0.8f, 1.2f);
            s.life = Random.Range(2.6f, 5f);
            s.trail = Random.Range(0.6f, 1.1f);
            s.age = 0f;
            s.baseWidth = Random.Range(minWidth, maxWidth);
            s.waveAmp = Random.Range(0.15f, 0.5f);
            s.waveFreq = Random.Range(0.8f, 1.8f);
            s.wavePhase = Random.value * 6.2832f;
            s.bobAmp = Random.Range(0.08f, 0.3f);
            s.bobFreq = Random.Range(0.6f, 1.4f);

            s.loops = Random.value < loopChance;
            s.loopDur = Random.Range(0.6f, 0.9f);
            s.loopStart = Random.Range(0.25f, Mathf.Max(0.3f, s.life - s.loopDur - 0.3f));
            // A loop only closes if it swings back faster than the streak drifts forward: R * 3pi / D > v.
            float minR = s.speed * s.loopDur / (3f * Mathf.PI) * 1.5f;
            s.loopRadius = Mathf.Max(Random.Range(0.35f, 0.8f), minR);
            // Loop plane: mostly vertical (a curl over the top), tilted a little sideways.
            s.loopAxis = (Vector3.up + s.side * Random.Range(-0.5f, 0.5f)).normalized;

            // The streak's midpoint lands in front of the camera, 6-25 m away; it starts half a drift upwind.
            Vector3 fwd = _cam.transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-75f, 75f), 0f) * fwd;
            Vector3 mid = camPos + dir * Random.Range(minDistance, maxDistance);
            float travel = s.speed * s.life;
            Vector3 start = mid - w * (travel * 0.5f);
            Vector3 end = mid + w * (travel * 0.5f);
            float ground = Mathf.Max(GroundY(start), Mathf.Max(GroundY(mid), GroundY(end)));
            start.y = ground + Random.Range(minHeight, maxHeight);
            s.origin = start;

            s.alive = true;
            s.line.enabled = true;
            Draw(s);
        }

        private static float GroundY(Vector3 p)
        {
            // Sea level is ~0; the island (and anything solid) can be higher.
            if (Physics.Raycast(new Vector3(p.x, 200f, p.z), Vector3.down, out RaycastHit hit, 400f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return Mathf.Max(hit.point.y, 0f);
            return 0f;
        }

        /// <summary>Position along the streak's path at time t (seconds since spawn).</summary>
        private static Vector3 PathPoint(Streak s, float t)
        {
            Vector3 p = s.origin + s.wind * (s.speed * t)
                        + s.side * (s.waveAmp * Mathf.Sin(t * s.waveFreq + s.wavePhase))
                        + Vector3.up * (s.bobAmp * Mathf.Sin(t * s.bobFreq + s.wavePhase * 0.7f));
            if (s.loops && t > s.loopStart && t < s.loopStart + s.loopDur)
            {
                // Smoothstepped angle: the loop eases in and out, so the path stays smooth where it joins.
                float u = (t - s.loopStart) / s.loopDur;
                float th = 6.2832f * (u * u * (3f - 2f * u));
                p += s.wind * (s.loopRadius * Mathf.Sin(th)) + s.loopAxis * (s.loopRadius * (1f - Mathf.Cos(th)));
            }
            return p;
        }

        private void Draw(Streak s)
        {
            float head = Mathf.Min(s.age, s.life);
            float tail = Mathf.Max(0f, s.age - s.trail);
            if (tail > head) tail = head;
            for (int i = 0; i < Points; i++)
            {
                float t = Mathf.Lerp(tail, head, i / (float)(Points - 1));
                _pts[i] = PathPoint(s, t);
            }
            s.line.SetPositions(_pts);

            // Fade in at birth, out as the tail catches up with the stopped head.
            float fadeIn = Mathf.Clamp01(s.age / 0.6f);
            float fadeOut = Mathf.Clamp01((s.life + s.trail - s.age) / (s.trail + 0.4f));
            float fade = fadeIn * fadeOut;
            fade = fade * fade * (3f - 2f * fade);
            s.line.widthMultiplier = s.baseWidth * Mathf.Lerp(0.5f, 1f, fade);
            if (_hasColor)
            {
                var c = _baseColor;
                c.a = _baseColor.a * fade;
                _mpb.SetColor(ColorId, c);
                s.line.SetPropertyBlock(_mpb);
            }
        }

        /// <summary>Soft across the ribbon's width (v), so the additive line has no hard edges.</summary>
        private static Texture2D RibbonTexture()
        {
            const int h = 32;
            var tex = new Texture2D(4, h, TextureFormat.RGBA32, false) { name = "Wind Streak Ribbon", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[4 * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float a = Mathf.Sin(v * Mathf.PI);
                a = Mathf.Pow(a, 1.6f);
                for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
