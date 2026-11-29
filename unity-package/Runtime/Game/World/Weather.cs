using UnityEngine;
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GodsRhythm.Game
{
    /// <summary>
    /// Passing rain squalls. Every few in-game hours a squall rolls in for one to three real minutes:
    /// the sky greys and the clouds thicken (applied by <see cref="DayNightCycle"/> from
    /// <see cref="Storminess"/>), the wind picks up (WindSystem.strength, restored afterwards), rain
    /// streaks fall around the camera, ripples ring out on the ground and the sea, and now and then
    /// lightning flashes (<see cref="Flash"/>, plus a brief light) followed by low thunder.
    /// Never rains while the title screen is up. F8 (dev) starts or stops a squall.
    /// </summary>
    public sealed class Weather : MonoBehaviour
    {
        public static Weather Instance { get; private set; }

        [Header("Squalls")]
        [Tooltip("In-game hours between squalls (random in this range).")]
        public Vector2 hoursBetweenSqualls = new Vector2(3f, 7f);
        [Tooltip("Real seconds a squall lasts (random in this range), not counting the ramps.")]
        public Vector2 squallSeconds = new Vector2(60f, 180f);
        [Tooltip("Real seconds for the sky to darken / clear.")]
        [Min(1f)] public float rampSeconds = 18f;

        [Header("Wind")]
        [Range(0f, 1f)] public float stormWind = 1f;
        [Range(0f, 1f)] public float stormCloudShadow = 0.8f;

        [Header("Rain")]
        [Tooltip("Additive glow material (HelixGlow). Runtime copies with rain textures are made from it.")]
        public Material glowMaterial;
        public Color rainColor = new Color(0.62f, 0.70f, 0.85f, 0.5f);
        [Tooltip("Drops per second at full rain.")]
        public float rainRate = 1500f;
        [Tooltip("Half-width of the rain box around the camera, metres.")]
        public float rainRadius = 20f;
        public float fallSpeed = 18f;
        [Tooltip("Ripples per second at full rain.")]
        public float splashRate = 70f;
        public float splashRadius = 14f;

        [Header("Lightning")]
        public bool lightning = true;
        [Tooltip("Real seconds between strikes (random in this range) while the squall is at full strength.")]
        public Vector2 lightningInterval = new Vector2(7f, 22f);
        public Color lightningColor = new Color(0.78f, 0.84f, 1f);
        public float lightningIntensity = 2.2f;
        [Range(0f, 1f)] public float thunderVolume = 0.4f;

        // ------------------------------------------------------------ public state

        /// <summary>0 clear to 1 full squall (eased).</summary>
        public float Storminess { get; private set; }
        /// <summary>0..1 rain amount (arrives after the sky has darkened).</summary>
        public float RainAmount { get; private set; }
        /// <summary>0..1 lightning flash brightness this frame.</summary>
        public float Flash { get; private set; }
        public bool IsRaining => _raining;

        /// <summary>Starts a squall now (seconds &lt;= 0 picks a random length).</summary>
        public void StartSquall(float seconds = -1f)
        {
            if (seconds <= 0f) seconds = Random.Range(squallSeconds.x, squallSeconds.y);
            _raining = true;
            _squallEnd = Time.time + rampSeconds + seconds;
            _nextStrike = Time.time + rampSeconds + Random.Range(lightningInterval.x, lightningInterval.y) * 0.5f;
        }

        public void StopSquall()
        {
            _raining = false;
            ScheduleNext();
        }

        // ------------------------------------------------------------ internals

        private bool _raining;
        private float _squallEnd, _nextSquall, _nextStrike;
        private float _strikeTime = -100f, _strikeFlash = 1f;
        // Thunder waiting to arrive (a queue, so a strike never loses its thunder to the next one).
        private readonly System.Collections.Generic.List<Vector3> _thunderQueue = new System.Collections.Generic.List<Vector3>(); // x = time, y = distance, z = bearing (deg)
        private float _splashAcc;

        private bool _windHeld;
        private float _baseWind, _baseShadow;

        private ParticleSystem _rain, _splash;
        private ParticleSystemRenderer _rainRenderer;
        private Material _rainMat, _splashMat;
        private Texture2D _dropTex, _ringTex;
        private Light _flashLight;
        private Camera _cam;

        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            Instance = this;
            BuildRain();
            BuildSplashes();
            BuildFlashLight();
        }

        private void Start() => ScheduleNext();

        private void OnDisable()
        {
            ReleaseWind();
            Storminess = 0f;
            RainAmount = 0f;
            Flash = 0f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_rainMat != null) Destroy(_rainMat);
            if (_splashMat != null) Destroy(_splashMat);
            if (_dropTex != null) Destroy(_dropTex);
            if (_ringTex != null) Destroy(_ringTex);
        }

        private float SecondsPerHour
        {
            get
            {
                var dn = DayNightCycle.Instance;
                return dn != null ? dn.SecondsPerHour : 60f;
            }
        }

        private void ScheduleNext()
        {
            _nextSquall = Time.time + Random.Range(hoursBetweenSqualls.x, hoursBetweenSqualls.y) * SecondsPerHour;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool title = TitleScreen.Active;

            if (DevTogglePressed() && !title)
            {
                if (_raining) StopSquall(); else StartSquall();
                HUD.ShowMessage(_raining ? "Squall coming (dev)" : "Squall clearing (dev)", 1.5f);
            }

            if (title)
            {
                // No weather behind the title screen; the next squall waits until play starts.
                if (_raining) StopSquall();
                if (Time.time > _nextSquall - 30f) _nextSquall = Time.time + 30f;
            }
            else if (!_raining && Time.time >= _nextSquall) StartSquall();
            else if (_raining && Time.time >= _squallEnd) StopSquall();

            float target = _raining && !title ? 1f : 0f;
            float rate = title ? 1f / 3f : 1f / Mathf.Max(1f, rampSeconds);
            Storminess = Mathf.MoveTowards(Storminess, target, dt * rate);
            float s = Storminess * Storminess * (3f - 2f * Storminess);
            RainAmount = title ? 0f : Mathf.Clamp01((s - 0.35f) / 0.45f);

            ApplyWind(s);
            UpdateCamera();
            UpdateRain(dt, title);
            UpdateLightning(title);
        }

        // ------------------------------------------------------------ wind

        private void ApplyWind(float s)
        {
            var wind = WindSystem.Instance;
            if (wind == null) { _windHeld = false; return; }
            if (s > 0.0001f)
            {
                if (!_windHeld)
                {
                    _windHeld = true;
                    _baseWind = wind.strength;
                    _baseShadow = wind.cloudShadow;
                }
                wind.strength = Mathf.Lerp(_baseWind, Mathf.Max(_baseWind, stormWind), s);
                wind.cloudShadow = Mathf.Lerp(_baseShadow, Mathf.Max(_baseShadow, stormCloudShadow), s);
            }
            else ReleaseWind();
        }

        private void ReleaseWind()
        {
            if (!_windHeld) return;
            _windHeld = false;
            var wind = WindSystem.Instance;
            if (wind == null) return;
            wind.strength = _baseWind;
            wind.cloudShadow = _baseShadow;
        }

        // ------------------------------------------------------------ rain and ripples

        private void UpdateCamera()
        {
            if (_cam == null || !_cam.isActiveAndEnabled) _cam = Camera.main;
        }

        private void UpdateRain(float dt, bool title)
        {
            if (_rain == null || _cam == null) return;
            Vector3 camPos = _cam.transform.position;
            Vector3 fwd = _cam.transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();

            var wind = WindSystem.Instance;
            Vector3 w = wind != null ? wind.Direction * (wind.strength * 5f) : Vector3.zero;

            // The emitter rides above the camera, a little ahead, and upwind so the slanted rain lands around it.
            float fallTime = 14f / Mathf.Max(1f, fallSpeed);
            _rain.transform.position = camPos + fwd * 5f + Vector3.up * 14f - w * fallTime;

            var vel = _rain.velocityOverLifetime;
            vel.x = new ParticleSystem.MinMaxCurve(w.x * 0.85f, w.x * 1.15f);
            vel.y = new ParticleSystem.MinMaxCurve(-fallSpeed * 0.9f, -fallSpeed * 1.1f);
            vel.z = new ParticleSystem.MinMaxCurve(w.z * 0.85f, w.z * 1.15f);

            var emission = _rain.emission;
            emission.rateOverTime = rainRate * RainAmount;
            if (title && _rain.particleCount > 0) _rain.Clear();

            // Dimmer at night (additive streaks would glow otherwise); a lightning flash lights them up.
            var dn = DayNightCycle.Instance;
            float light = (dn != null ? dn.Daylight : 1f) * Mathf.Lerp(1f, 0.75f, Storminess) + Flash * 1.5f;
            if (_rainMat != null) _rainMat.SetColor(ColorId, rainColor * light);
            if (_splashMat != null) _splashMat.SetColor(ColorId, rainColor * light);

            // Ripples on the ground and the sea, a few raycasts per frame.
            if (_splash == null || RainAmount <= 0.01f) { _splashAcc = 0f; return; }
            _splashAcc += dt * splashRate * RainAmount;
            int budget = 6;
            while (_splashAcc >= 1f && budget-- > 0)
            {
                _splashAcc -= 1f;
                EmitSplash(camPos, fwd);
            }
            if (_splashAcc > 3f) _splashAcc = 3f;
        }

        private void EmitSplash(Vector3 camPos, Vector3 fwd)
        {
            Vector2 r = Random.insideUnitCircle * splashRadius;
            Vector3 p = camPos + fwd * (splashRadius * 0.4f) + new Vector3(r.x, 0f, r.y);
            float y;
            bool found = false;
            float sea = float.NegativeInfinity;
            var ocean = OceanSystem.Instance;
            if (ocean != null) sea = ocean.HeightAt(p);
            if (Physics.Raycast(new Vector3(p.x, camPos.y + 30f, p.z), Vector3.down, out RaycastHit hit, 90f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.point.y > sea)
            {
                // Only on fairly flat ground (not up walls or on the player).
                if (hit.normal.y < 0.6f || hit.collider.GetComponent<CharacterController>() != null) return;
                y = hit.point.y + 0.03f;
                found = true;
            }
            else
            {
                y = sea + 0.05f;
                found = ocean != null;
            }
            if (!found) return;

            var ep = new ParticleSystem.EmitParams
            {
                position = new Vector3(p.x, y, p.z),
                startSize = Random.Range(0.35f, 0.75f),
                startLifetime = Random.Range(0.35f, 0.55f),
                applyShapeToPosition = false,
            };
            _splash.Emit(ep, 1);
        }

        // ------------------------------------------------------------ lightning and thunder

        private void UpdateLightning(bool title)
        {
            float now = Time.time;
            if (lightning && !title && _raining && Storminess > 0.75f && now >= _nextStrike)
            {
                _strikeTime = now;
                _nextStrike = now + Random.Range(lightningInterval.x, lightningInterval.y);
                float bearing = Random.Range(0f, 360f);
                if (_flashLight != null)
                    _flashLight.transform.rotation = Quaternion.Euler(Random.Range(45f, 80f), bearing, 0f);
                // Where did it strike? Mostly far out over the sea, now and then close by.
                float dist = Random.value < 0.15f ? Random.Range(150f, GameAudio.NearThunderDistance) : Random.Range(520f, 1700f);
                _strikeFlash = Mathf.Lerp(1f, 0.6f, Mathf.InverseLerp(150f, 1700f, dist));
                // Light travels faster than sound (343 m/s): distant strikes rumble in a couple of seconds later.
                float delay = ThunderDelay(dist);
                _thunderQueue.Add(new Vector3(now + delay, dist, bearing));
            }

            // Flicker: a main flash, a dimmer one, and sometimes a third.
            float t = now - _strikeTime;
            float f = 0f;
            if (t >= 0f && t < 0.8f)
            {
                f = Mathf.Max(Bump(t, 0.02f, 0.045f), Bump(t, 0.16f, 0.04f) * 0.55f);
                if ((Mathf.FloorToInt(_strikeTime * 10f) & 1) == 0) f = Mathf.Max(f, Bump(t, 0.33f, 0.07f) * 0.8f);
            }
            Flash = title ? 0f : f * _strikeFlash;
            if (_flashLight != null)
            {
                _flashLight.intensity = Flash * lightningIntensity;
                _flashLight.enabled = Flash > 0.002f;
            }

            Vector3 at = _cam != null ? _cam.transform.position : transform.position;
            for (int i = _thunderQueue.Count - 1; i >= 0; i--)
            {
                var q = _thunderQueue[i];
                if (now < q.x) continue;
                _thunderQueue.RemoveAt(i);
                float dist = q.y;
                Vector3 dir = Quaternion.Euler(0f, q.z, 0f) * Vector3.forward;
                // thunderVolume 0.4 (the scene default) is full size; near strikes are louder than far ones.
                float vol = Mathf.Clamp(thunderVolume / 0.4f, 0f, 1.5f) * Mathf.Lerp(1f, 0.7f, Mathf.InverseLerp(150f, 1700f, dist));
                GameAudio.PlayThunder(at + dir * 15f, dist, vol);
                if (dist < GameAudio.NearThunderDistance)
                {
                    var cam = ThirdPersonCamera.Instance;
                    if (cam != null) cam.Shake(Mathf.Lerp(0.12f, 0.05f, Mathf.InverseLerp(150f, GameAudio.NearThunderDistance, dist)));
                }
            }
        }

        /// <summary>
        /// Seconds from flash to thunder for a strike <paramref name="distance"/> metres away (speed of sound,
        /// 343 m/s). Distant strikes land 1.5–5 s later; near ones crack in sooner.
        /// </summary>
        public static float ThunderDelay(float distance)
        {
            float d = distance / 343f;
            return distance < GameAudio.NearThunderDistance ? Mathf.Clamp(d, 0.3f, 1.5f) : Mathf.Clamp(d, 1.5f, 5f);
        }

        private static float Bump(float t, float centre, float width)
        {
            float x = (t - centre) / width;
            return Mathf.Exp(-x * x);
        }

        // ------------------------------------------------------------ construction

        private void BuildRain()
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            _rain = go.AddComponent<ParticleSystem>();
            _rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _rain.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 5f;
            main.startLifetime = 1.6f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.032f);
            main.startColor = Color.white;
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4000;

            var emission = _rain.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = _rain.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(rainRadius * 2f, 0.5f, rainRadius * 2f);

            var vel = _rain.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(-fallSpeed * 0.9f, -fallSpeed * 1.1f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            // Fade in at the top of the box so drops never pop into view.
            var col = _rain.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(1f, 1f) });
            col.color = g;

            _rainRenderer = go.GetComponent<ParticleSystemRenderer>();
            _rainRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            _rainRenderer.lengthScale = 1f;
            _rainRenderer.velocityScale = 0.045f; // ~0.8 m streaks at 18 m/s
            _rainRenderer.cameraVelocityScale = 0f;
            _rainRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _rainRenderer.receiveShadows = false;
            _rainRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            _rainRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            if (glowMaterial != null)
            {
                _dropTex = SoftDotTexture(32);
                _rainMat = MakeGlowCopy("Rain (runtime)", _dropTex);
                _rainRenderer.sharedMaterial = _rainMat;
            }
            else _rainRenderer.enabled = false;

            _rain.Play();
        }

        private void BuildSplashes()
        {
            var go = new GameObject("Rain Ripples");
            go.transform.SetParent(transform, false);
            _splash = go.AddComponent<ParticleSystem>();
            _splash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _splash.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = 0.45f;
            main.startSpeed = 0f;
            main.startSize = 0.5f;
            main.startColor = Color.white;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;

            var emission = _splash.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            var shape = _splash.shape;
            shape.enabled = false;

            var size = _splash.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(1f, 1f, 0.6f, 0.6f)));

            var col = _splash.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            if (glowMaterial != null)
            {
                _ringTex = RingTexture(64);
                _splashMat = MakeGlowCopy("Rain Ripple (runtime)", _ringTex);
                r.sharedMaterial = _splashMat;
            }
            else r.enabled = false;

            _splash.Play();
        }

        private void BuildFlashLight()
        {
            var go = new GameObject("Lightning Light");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(70f, 0f, 0f);
            _flashLight = go.AddComponent<Light>();
            _flashLight.type = LightType.Directional;
            _flashLight.color = lightningColor;
            _flashLight.intensity = 0f;
            _flashLight.shadows = LightShadows.None;
            _flashLight.enabled = false;
        }

        private Material MakeGlowCopy(string name, Texture2D tex)
        {
            var m = new Material(glowMaterial) { name = name };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", 1f);
            if (m.HasProperty("_PulseAmount")) m.SetFloat("_PulseAmount", 0f);
            if (m.HasProperty("_FresnelStrength")) m.SetFloat("_FresnelStrength", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, rainColor);
            return m;
        }

        /// <summary>Soft round dot: stretched along the fall it becomes a streak.</summary>
        private static Texture2D SoftDotTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Rain Drop", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * size + x] = new Color(1f, 1f, 1f, a * a);
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>A thin soft ring with a faint inner ring: a raindrop ripple.</summary>
        private static Texture2D RingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Rain Ripple", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float outer = Mathf.Exp(-Mathf.Pow((d - 0.82f) / 0.07f, 2f));
                    float inner = Mathf.Exp(-Mathf.Pow((d - 0.5f) / 0.06f, 2f)) * 0.45f;
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(outer + inner));
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static bool DevTogglePressed()
        {
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.F8);
#else
            return false;
#endif
        }
    }
}
