using UnityEngine;
using UnityEngine.Rendering;
#if GR_URP
using UnityEngine.Rendering.Universal;
#endif

namespace GodsRhythm.Game
{
    /// <summary>
    /// The Frostcrown Isles' cold air: everything that makes the snow world feel cold while Asa is there,
    /// faded in by distance from the island centre (a weight of 0 far away, 1 on the island).
    ///  - falling snow from one pooled, world-space particle system emitted around the camera (none under
    ///    shelter such as the ice shrine, none underwater);
    ///  - breath puffs from Asa, snow kicked up and footprints pressed into the snow as she walks
    ///    (reuses <see cref="Footprints"/>.Stamp on a snow-tinted instance), a puff when she lands;
    ///  - tiny glints twinkling on the snow and ice around her;
    ///  - a colder fog / ambient tint and a cool white-balance grade, blended on top of whatever the
    ///    day-night cycle set this frame (runs after it) and restored exactly when she leaves;
    ///  - a looping wind bed;
    ///  - level of detail: forests, village and small props stop drawing far away.
    /// Visiting is saved as a world flag (the map marker appears once visited).
    /// </summary>
    [DefaultExecutionOrder(150)] // after DayNightCycle (100), which writes fog and ambient in LateUpdate
    public sealed class SnowRegion : MonoBehaviour, IWorldFlag
    {
        public static SnowRegion Instance { get; private set; }

        [Header("Region (horizontal metres from this transform)")]
        public float innerRadius = 240f;
        public float outerRadius = 400f;
        public float visitRadius = 260f;
        [TextArea] public string visitMessage = "The Frostcrown Isles.\nSnow squeaks underfoot, and Asa's breath hangs in the air.";

        [Header("Level of detail")]
        public Renderer[] detail = new Renderer[0];
        public Light[] detailLights = new Light[0];
        public float lodDistance = 520f;
        public float lightDistance = 160f;

        [Header("Ground")]
        public Collider[] snowGround = new Collider[0];
        public Collider[] iceGround = new Collider[0];
        [Tooltip("A Footprints instance used only through Stamp (its own sand tracking is switched off by a huge stride).")]
        public Footprints snowPrints;
        public float stride = 0.62f;
        public float footSpacing = 0.12f;

        [Header("Shelter (no snowfall near these)")]
        public Transform[] shelters = new Transform[0];
        public float shelterRadius = 11f;

        [Header("Effects")]
        [Tooltip("Alpha-blended particle material (URP Particles/Unlit); textures are made at runtime.")]
        public Material fxMaterial;
        [Tooltip("Additive glow material (GodsRhythm/HelixGlow) for glints.")]
        public Material glintMaterial;
        public float flakesPerSecond = 420f;
        public int maxFlakes = 2600;
        public Vector3 wind = new Vector3(0.7f, 0f, 0.25f);
        public float glintsPerSecond = 28f;
        public float breathInterval = 2.6f;

        [Header("Cold air")]
        public Color fogColour = new Color(0.80f, 0.86f, 0.95f);
        public float fogStart = 14f;
        public float fogEnd = 380f;
        public Color ambientSky = new Color(0.62f, 0.72f, 0.92f);
        public Color ambientEquator = new Color(0.74f, 0.80f, 0.91f);
        public Color ambientGround = new Color(0.62f, 0.66f, 0.76f);
        [Range(0f, 1f)] public float ambientBlend = 0.6f;
        [Range(0f, 1f)] public float fogBlend = 0.85f;
        public float whiteBalance = -16f;
        [Range(0f, 1f)] public float windVolume = 0.35f;

        /// <summary>True once Asa has come to the isles (saved).</summary>
        public bool HasBeenVisited { get; private set; }
        /// <summary>0 (far away) .. 1 (on the isles).</summary>
        public float Weight { get; private set; }
        /// <summary>Horizontal distance from Asa (or the camera) to the centre.</summary>
        public float PlayerDistance { get; private set; } = float.PositiveInfinity;

        // IWorldFlag
        public string FlagId => "place:frostcrown-isles";
        public bool FlagSet => HasBeenVisited;
        public void RestoreFlag() { HasBeenVisited = true; }

        private ParticleSystem _flakes, _puffs, _glints;
        private Material _flakeMat, _puffMat, _glintMat;
        private Texture2D _flakeTex, _puffTex, _glintTex;
        private AudioSource _wind;
        private float _windRetry;
        private float _flakeAcc, _glintAcc, _breathT = 1f;
        private Vector3 _lastCam, _camVel;
        private bool _haveCam;
        private bool _detailOn = true, _lightsOn = true, _lodApplied;
        private float _camDist = float.PositiveInfinity;

        // Footsteps
        private bool _tracking, _wasGrounded, _left;
        private Vector3 _lastPos;
        private float _dist, _airTime;

        // Atmosphere blend (what we read as the base, and what we wrote)
        private bool _applied;
        private Color _bFog, _wFog, _bSky, _wSky, _bEq, _wEq, _bGround, _wGround;
        private float _bStart, _wStart, _bEnd, _wEnd;

#if GR_URP
        private Volume _volume;
        private VolumeProfile _profile;
        private WhiteBalance _wb;
#endif

        // ------------------------------------------------------------ setup

        private void Awake()
        {
            Instance = this;
            if (fxMaterial != null)
            {
                _flakeTex = DotTexture(16, 0.9f);
                _puffTex = PuffTexture(48);
                _flakeMat = new Material(fxMaterial) { name = "Frostcrown Snowflakes" };
                SetTex(_flakeMat, _flakeTex);
                _puffMat = new Material(fxMaterial) { name = "Frostcrown Puffs" };
                SetTex(_puffMat, _puffTex);
                _flakes = NewSystem("Falling Snow", _flakeMat, Mathf.Max(64, maxFlakes), ParticleSystemSortMode.None);
                var noise = _flakes.noise;
                noise.enabled = true;
                noise.strength = 0.45f;
                noise.frequency = 0.35f;
                noise.scrollSpeed = 0.3f;
                FadeInOut(_flakes, 0.1f, 0.85f);

                _puffs = NewSystem("Snow Puffs", _puffMat, 260, ParticleSystemSortMode.Distance);
                FadeInOut(_puffs, 0.12f, 0.45f);
                var sol = _puffs.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.7f)));
                var lim = _puffs.limitVelocityOverLifetime;
                lim.enabled = true;
                lim.limit = 0.5f;
                lim.dampen = 0.08f;
            }
            if (glintMaterial != null)
            {
                _glintTex = StarTexture(32);
                _glintMat = new Material(glintMaterial) { name = "Frostcrown Glints" };
                SetTex(_glintMat, _glintTex);
                _glints = NewSystem("Snow Glints", _glintMat, 160, ParticleSystemSortMode.None);
                var sol = _glints.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f)));
            }
#if GR_URP
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "Frostcrown Cold Grade (runtime)";
            _wb = _profile.Add<WhiteBalance>(true);
            _wb.temperature.Override(whiteBalance);
            _wb.tint.Override(3f);
            var vgo = new GameObject("Frostcrown Cold Grade");
            vgo.transform.SetParent(transform, false);
            _volume = vgo.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 60f;
            _volume.weight = 0f;
            _volume.sharedProfile = _profile;
            _volume.enabled = false;
#endif
        }

        private void OnEnable()
        {
            if (Instance == null) Instance = this;
            WorldFlags.Register(this);
        }

        private void OnDisable()
        {
            WorldFlags.Unregister(this);
            RestoreAtmosphere();
#if GR_URP
            if (_volume != null) _volume.enabled = false;
#endif
            if (_wind != null) _wind.volume = 0f;
        }

        private void Start()
        {
            TryStartWind();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_flakeMat != null) Destroy(_flakeMat);
            if (_puffMat != null) Destroy(_puffMat);
            if (_glintMat != null) Destroy(_glintMat);
            if (_flakeTex != null) Destroy(_flakeTex);
            if (_puffTex != null) Destroy(_puffTex);
            if (_glintTex != null) Destroy(_glintTex);
#if GR_URP
            if (_profile != null) Destroy(_profile);
#endif
        }

        private ParticleSystem NewSystem(string n, Material mat, int max, ParticleSystemSortMode sort)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startLifetime = 5f;
            main.startSpeed = 0f;
            main.startSize = 0.1f;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = sort;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.minParticleSize = 0f;
            r.maxParticleSize = 0.5f;
            ps.Play();
            return ps;
        }

        private static void FadeInOut(ParticleSystem ps, float inT, float outT)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inT), new GradientAlphaKey(1f, outT), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        private static void SetTex(Material m, Texture2D t)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            else if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t);
        }

        private void TryStartWind()
        {
            if (_wind != null) return;
            AudioClip clip = GameAudio.GetClip("amb_wind");
            if (clip == null) return;
            var go = new GameObject("Frostcrown Wind");
            go.transform.SetParent(transform, false);
            _wind = go.AddComponent<AudioSource>();
            _wind.clip = clip;
            _wind.loop = true;
            _wind.playOnAwake = false;
            _wind.spatialBlend = 0f;
            _wind.pitch = 0.82f;
            _wind.volume = 0f;
            _wind.priority = 60;
            _wind.Play();
        }

        // ------------------------------------------------------------ per frame

        private void Update()
        {
            float dt = Time.deltaTime;
            var cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : transform.position + Vector3.forward * 5000f;
            Vector3 toCam = camPos - transform.position;
            toCam.y = 0f;
            _camDist = toCam.magnitude;
            UpdateLod();

            var pc = PlayerController.Instance;
            Vector3 focus = pc != null ? pc.transform.position : camPos;
            Vector3 d = focus - transform.position;
            d.y = 0f;
            PlayerDistance = d.magnitude;

            float target = 1f - Smooth(innerRadius, outerRadius, PlayerDistance);
            if (TitleScreen.Active) target = 0f;
            Weight = Mathf.MoveTowards(Weight, target, dt * 0.6f);

            if (!HasBeenVisited && pc != null && PlayerDistance < visitRadius && !TitleScreen.Active)
            {
                HasBeenVisited = true;
                if (!string.IsNullOrEmpty(visitMessage)) HUD.ShowMessage(visitMessage, 5f);
            }

            // Camera velocity (snow is spawned ahead of a moving camera).
            if (_haveCam && dt > 1e-4f)
            {
                Vector3 v = (camPos - _lastCam) / dt;
                if (v.sqrMagnitude > 900f) v = Vector3.zero; // a teleport or a cut
                _camVel = Vector3.Lerp(_camVel, v, 1f - Mathf.Exp(-dt * 3f));
            }
            _lastCam = camPos;
            _haveCam = true;

            UpdateWind(dt);
#if GR_URP
            if (_volume != null)
            {
                bool on = Weight > 0.001f;
                if (_volume.enabled != on) _volume.enabled = on;
                if (on) _volume.weight = Weight * 0.85f;
            }
#endif
            if (Weight <= 0.001f) { _tracking = false; return; }

            UpdateFlakes(dt, camPos);
            if (pc != null)
            {
                UpdateFootsteps(pc, dt);
                UpdateBreath(pc, dt);
                UpdateGlints(dt, pc.transform.position);
            }
        }

        private void LateUpdate()
        {
            if (Weight > 0.001f) ApplyAtmosphere(Weight);
            else if (_applied) RestoreAtmosphere();
        }

        private void UpdateLod()
        {
            bool want = _detailOn ? _camDist < lodDistance + 20f : _camDist < lodDistance - 20f;
            if (want != _detailOn || !_lodApplied)
            {
                _detailOn = want;
                foreach (var r in detail) if (r != null) r.enabled = want;
            }
            bool lights = _lightsOn ? _camDist < lightDistance + 15f : _camDist < lightDistance - 15f;
            if (lights != _lightsOn || !_lodApplied)
            {
                _lightsOn = lights;
                foreach (var l in detailLights) if (l != null) l.enabled = lights;
            }
            _lodApplied = true;
        }

        private void UpdateWind(float dt)
        {
            if (_wind == null)
            {
                _windRetry -= dt;
                if (_windRetry <= 0f) { _windRetry = 3f; TryStartWind(); }
                return;
            }
            float vol = windVolume * Weight * GameAudio.SfxVolume * (HUD.IsMenuOpen ? 0.5f : 1f);
            _wind.volume = Mathf.MoveTowards(_wind.volume, vol, dt * 0.5f);
        }

        private bool Sheltered(Vector3 p)
        {
            float r2 = shelterRadius * shelterRadius;
            for (int i = 0; i < shelters.Length; i++)
            {
                var s = shelters[i];
                if (s == null) continue;
                Vector3 d = p - s.position;
                d.y = 0f;
                if (d.sqrMagnitude < r2) return true;
            }
            return false;
        }

        private void UpdateFlakes(float dt, Vector3 camPos)
        {
            if (_flakes == null) return;
            float sea = OceanSystem.Instance != null ? OceanSystem.Instance.seaLevel : 0f;
            if (camPos.y < sea - 0.3f || Sheltered(camPos)) { _flakeAcc = 0f; return; }
            _flakeAcc += flakesPerSecond * Weight * dt;
            int n = Mathf.Min((int)_flakeAcc, 80);
            _flakeAcc -= (int)_flakeAcc;
            if (n <= 0) return;
            Vector3 ahead = new Vector3(_camVel.x, 0f, _camVel.z) * 2.5f;
            Vector3 c = camPos + ahead;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                ep.position = c + new Vector3(Random.Range(-24f, 24f), Random.Range(2f, 16f), Random.Range(-24f, 24f));
                ep.velocity = wind + new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(-1.7f, -0.9f), Random.Range(-0.25f, 0.25f));
                ep.startSize = Random.Range(0.045f, 0.12f);
                ep.startLifetime = Random.Range(5f, 7f);
                ep.startColor = new Color(1f, 1f, 1f, Random.Range(0.7f, 1f));
                ep.rotation = Random.Range(0f, 360f);
                _flakes.Emit(ep, 1);
            }
        }

        private void UpdateGlints(float dt, Vector3 around)
        {
            if (_glints == null) return;
            _glintAcc = Mathf.Min(_glintAcc + glintsPerSecond * Weight * dt, 3f);
            var ep = new ParticleSystem.EmitParams();
            while (_glintAcc >= 1f)
            {
                _glintAcc -= 1f;
                Vector2 r = Random.insideUnitCircle * 14f;
                if (r.sqrMagnitude < 4f) continue;
                Vector3 o = around + new Vector3(r.x, 20f, r.y);
                if (!Physics.Raycast(o, Vector3.down, out RaycastHit hit, 45f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!IsIn(snowGround, hit.collider) && !IsIn(iceGround, hit.collider)) continue;
                ep.position = hit.point + hit.normal * 0.04f;
                ep.velocity = Vector3.zero;
                ep.startSize = Random.Range(0.05f, 0.11f);
                ep.startLifetime = Random.Range(0.35f, 0.8f);
                ep.startColor = Color.white;
                ep.rotation = Random.Range(0f, 90f);
                _glints.Emit(ep, 1);
            }
        }

        private void UpdateBreath(PlayerController pc, float dt)
        {
            _breathT -= dt;
            if (_breathT > 0f) return;
            bool running = pc.HorizontalSpeed > 4f;
            _breathT = breathInterval * Random.Range(0.8f, 1.2f) * (running ? 0.6f : 1f);
            if (_puffs == null || Weight < 0.35f) return;
            Vector3 fwd = pc.visual != null ? pc.visual.forward : pc.transform.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            Vector3 head = pc.transform.position + Vector3.up * 1.0f + fwd * 0.2f;
            float sea = OceanSystem.Instance != null ? OceanSystem.Instance.HeightAt(head) : 0f;
            if (head.y < sea + 0.1f) return;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < 4; i++)
            {
                ep.position = head + Random.insideUnitSphere * 0.03f;
                ep.velocity = fwd * Random.Range(0.35f, 0.75f) + Vector3.up * Random.Range(0.05f, 0.22f) + pc.Velocity * 0.6f;
                ep.startSize = Random.Range(0.1f, 0.18f);
                ep.startLifetime = Random.Range(1.0f, 1.5f);
                ep.startColor = new Color(1f, 1f, 1f, 0.42f * Weight);
                ep.rotation = Random.Range(0f, 360f);
                _puffs.Emit(ep, 1);
            }
        }

        private void UpdateFootsteps(PlayerController pc, float dt)
        {
            bool grounded = pc.IsOnGround && !pc.IsOnBoat && !pc.IsClimbing;
            Vector3 p = pc.transform.position;
            if (grounded && !_wasGrounded && _airTime > 0.35f) Landed(p);
            _airTime = grounded ? 0f : _airTime + dt;
            _wasGrounded = grounded;
            if (!grounded) { _tracking = false; return; }
            if (!_tracking) { _tracking = true; _lastPos = p; _dist = stride * 0.5f; return; }
            Vector3 d = p - _lastPos;
            d.y = 0f;
            _lastPos = p;
            float step = d.magnitude;
            if (step > 3f) { _dist = 0f; return; } // teleported / respawned
            _dist += step;
            if (_dist < stride || step < 1e-4f) return;
            _dist = 0f;

            Vector3 fwd = new Vector3(pc.Velocity.x, 0f, pc.Velocity.z);
            if (fwd.sqrMagnitude < 0.01f) fwd = d;
            fwd.Normalize();
            _left = !_left;
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 foot = p + right * (_left ? -footSpacing : footSpacing);
            if (!Physics.Raycast(foot + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 1.6f, ~0, QueryTriggerInteraction.Ignore)) return;
            var ocean = OceanSystem.Instance;
            if (ocean != null && ocean.HeightAt(hit.point) > hit.point.y - 0.01f) return;
            if (IsIn(snowGround, hit.collider))
            {
                if (snowPrints != null && hit.normal.y > 0.6f) snowPrints.Stamp(hit.point, hit.normal, fwd, _left);
                Kick(hit.point, fwd, pc.HorizontalSpeed > 5f ? 4 : 2, 0.5f);
            }
            else if (IsIn(iceGround, hit.collider) && _glints != null)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = hit.point + Vector3.up * 0.05f,
                    velocity = Vector3.zero,
                    startSize = 0.12f,
                    startLifetime = 0.4f,
                    startColor = Color.white,
                };
                _glints.Emit(ep, 1);
            }
        }

        private void Landed(Vector3 p)
        {
            if (!Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 1.5f, ~0, QueryTriggerInteraction.Ignore)) return;
            if (!IsIn(snowGround, hit.collider)) return;
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                Kick(hit.point, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), 1, 0.9f);
            }
        }

        /// <summary>A few puffs of powder thrown up from a footfall.</summary>
        private void Kick(Vector3 at, Vector3 fwd, int count, float spread)
        {
            if (_puffs == null) return;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 side = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * spread;
                ep.position = at + Vector3.up * 0.06f + side * 0.15f;
                ep.velocity = (fwd * 0.6f + side) * Random.Range(0.4f, 0.9f) + Vector3.up * Random.Range(0.3f, 0.7f);
                ep.startSize = Random.Range(0.12f, 0.22f);
                ep.startLifetime = Random.Range(0.5f, 0.9f);
                ep.startColor = new Color(1f, 1f, 1f, 0.6f * Weight);
                ep.rotation = Random.Range(0f, 360f);
                _puffs.Emit(ep, 1);
            }
        }

        private static bool IsIn(Collider[] set, Collider c)
        {
            if (c == null || set == null) return false;
            for (int i = 0; i < set.Length; i++) if (set[i] == c) return true;
            return false;
        }

        // ------------------------------------------------------------ cold air

        private void ApplyAtmosphere(float w)
        {
            // The base is what the day-night cycle wrote this frame; if nothing rewrote a value since our own
            // write (no cycle in the scene), keep the base we already had instead of compounding the tint.
            Color fog = RenderSettings.fogColor, sky = RenderSettings.ambientSkyColor;
            Color eq = RenderSettings.ambientEquatorColor, gr = RenderSettings.ambientGroundColor;
            float fs = RenderSettings.fogStartDistance, fe = RenderSettings.fogEndDistance;
            if (!_applied || fog != _wFog) _bFog = fog;
            if (!_applied || sky != _wSky) _bSky = sky;
            if (!_applied || eq != _wEq) _bEq = eq;
            if (!_applied || gr != _wGround) _bGround = gr;
            if (!_applied || fs != _wStart) _bStart = fs;
            if (!_applied || fe != _wEnd) _bEnd = fe;

            float f = w * fogBlend, a = w * ambientBlend;
            _wFog = Color.Lerp(_bFog, fogColour, f);
            _wSky = Color.Lerp(_bSky, ambientSky, a);
            _wEq = Color.Lerp(_bEq, ambientEquator, a);
            _wGround = Color.Lerp(_bGround, ambientGround, a);
            _wStart = Mathf.Lerp(_bStart, Mathf.Min(_bStart, fogStart), f);
            _wEnd = Mathf.Lerp(_bEnd, Mathf.Min(_bEnd, fogEnd), f);
            RenderSettings.fogColor = _wFog;
            RenderSettings.ambientSkyColor = _wSky;
            RenderSettings.ambientEquatorColor = _wEq;
            RenderSettings.ambientGroundColor = _wGround;
            RenderSettings.fogStartDistance = _wStart;
            RenderSettings.fogEndDistance = _wEnd;
            _applied = true;
        }

        private void RestoreAtmosphere()
        {
            if (!_applied) return;
            _applied = false;
            // Only put back values nobody else has changed since we wrote them.
            if (RenderSettings.fogColor == _wFog) RenderSettings.fogColor = _bFog;
            if (RenderSettings.ambientSkyColor == _wSky) RenderSettings.ambientSkyColor = _bSky;
            if (RenderSettings.ambientEquatorColor == _wEq) RenderSettings.ambientEquatorColor = _bEq;
            if (RenderSettings.ambientGroundColor == _wGround) RenderSettings.ambientGroundColor = _bGround;
            if (RenderSettings.fogStartDistance == _wStart) RenderSettings.fogStartDistance = _bStart;
            if (RenderSettings.fogEndDistance == _wEnd) RenderSettings.fogEndDistance = _bEnd;
        }

        // ------------------------------------------------------------ helpers

        private static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / Mathf.Max(1e-4f, b - a));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D DotTexture(int size, float hardness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Frostcrown Flake", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half, dy = (y - half) / half;
                    float a = Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) / (1f - hardness * 0.6f));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D PuffTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Frostcrown Puff", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half, dy = (y - half) / half;
                    float fall = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    fall = fall * fall * (3f - 2f * fall);
                    float n = Mathf.PerlinNoise(x * 0.15f + 3.7f, y * 0.15f + 9.1f);
                    float a = Mathf.Clamp01(fall * (0.6f + n * 0.8f));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>A four-pointed twinkle (bright core, thin rays).</summary>
        private static Texture2D StarTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Frostcrown Glint", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - half) / half, dy = Mathf.Abs(y - half) / half;
                    float core = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 3f);
                    float rays = Mathf.Clamp01(1f - dx * 9f) * Mathf.Clamp01(1f - dy) + Mathf.Clamp01(1f - dy * 9f) * Mathf.Clamp01(1f - dx);
                    float v = Mathf.Clamp01(core + rays * 0.8f);
                    byte b = (byte)(v * 255f);
                    px[y * size + x] = new Color32(b, b, b, b);
                }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }
    }
}
