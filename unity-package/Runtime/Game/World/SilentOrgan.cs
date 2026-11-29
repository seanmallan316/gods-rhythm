using System.Collections;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The Silent Organ, the Maestro's lair (docs/concept-art/locations/silent_organ_*.png): a colossal gothic
    /// pipe-organ fortress on a rocky islet at the edge of the sea. Built by PrototypeSceneBuilder.SilentOrgan.
    ///
    /// Ambience only for now: a localized storm (dark cloud billboards, lightning bolts with a flash light and
    /// delayed thunder), the pipes exhaling grey mist on the beat, song-jar glows pulsing in the Helix colours,
    /// flickering braziers and lanterns, swaying banners, surf spray round the islet and a deep organ drone
    /// (an existing ambience clip pitched far down). Detail parts are hidden beyond <see cref="lodDistance"/>.
    ///
    /// Boss-fight hooks: <see cref="Instance"/>, <see cref="EntrancePosition"/> (the sea landing at the foot of
    /// the grand stair), <see cref="ConsolePosition"/> (in front of the organ console inside the gateway),
    /// <see cref="ConductorPlatformPosition"/> (the conductor's balcony under the gold treble-clef ring),
    /// <see cref="Approached"/> / <see cref="ReachedGate"/> events, and a saved "seen it" flag.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SilentOrgan : MonoBehaviour, IWorldFlag
    {
        [System.Serializable]
        public sealed class Jar
        {
            public Renderer glow;
            public Base note;
            public Light light;
            public float phase;
        }

        [System.Serializable]
        public sealed class Flame
        {
            public Transform flame;
            public Renderer glow;
            public Light light;
            public Color color = new Color(1f, 0.55f, 0.2f);
            public float strength = 2.4f;
            public float phase;
        }

        [System.Serializable]
        public sealed class Banner
        {
            public Transform pivot;
            [Tooltip("Side-to-side sway in degrees.")] public float sway = 4f;
            public float phase;
        }

        public static SilentOrgan Instance { get; private set; }

        /// <summary>Raised once per save, the first time Asa comes within <see cref="approachRadius"/>.</summary>
        public static event System.Action Approached;

        /// <summary>Raised each time Asa steps into the gateway (within <see cref="gateRadius"/> of the console).</summary>
        public static event System.Action ReachedGate;

        [Header("Anchors (boss fight)")]
        public Transform entrance;
        public Transform console;
        public Transform conductorPlatform;
        public Transform stormCentre;

        [Header("Parts")]
        public Transform[] pipeTops = new Transform[0];
        public Jar[] jars = new Jar[0];
        public Flame[] flames = new Flame[0];
        public Banner[] banners = new Banner[0];
        public Renderer clefGlow;
        [ColorUsage(false, true)] public Color clefColour = new Color(1f, 0.78f, 0.35f);
        public Light consoleLight;
        public Light lightningLight;
        [Tooltip("Small parts (chains, railings, jars, banners, braziers) hidden beyond lodDistance.")]
        public Renderer[] detail = new Renderer[0];

        [Header("Materials")]
        [Tooltip("Alpha-blended particle material (mist, clouds, spray); copied at runtime.")]
        public Material fxMaterial;
        [Tooltip("Glow material for the lightning bolts.")]
        public Material boltMaterial;

        [Header("Approach")]
        public float approachRadius = 200f;
        [TextArea] public string approachMessage = "The Silent Organ... the Maestro's lair. Its pipes breathe out the stolen songs as grey silence.";
        public float gateRadius = 9f;

        [Header("Distance")]
        public float lodDistance = 400f;
        public float lightDistance = 260f;

        [Header("Storm")]
        public float cloudRadius = 150f;
        public float cloudHeight = 135f;
        public int cloudCount = 44;
        public Color cloudColour = new Color(0.12f, 0.125f, 0.15f, 0.9f);
        public Vector2 lightningInterval = new Vector2(4f, 11f);
        [Tooltip("Peak intensity of the lightning light (URP point light; inverse-square falloff, so it is large).")]
        public float lightningIntensity = 4000f;
        public Color flashColour = new Color(0.75f, 0.82f, 1f);

        [Header("Mist and spray")]
        public Color mistColour = new Color(0.55f, 0.56f, 0.6f, 0.5f);
        public float surfRadius = 84f;
        public float surfRate = 7f;

        [Header("Drone")]
        public string droneClip = "amb_silence";
        public float dronePitch = 0.32f;
        [Range(0f, 1f)] public float droneVolume = 0.6f;
        public float droneMinDistance = 90f;
        public float droneMaxDistance = 700f;

        public Vector3 EntrancePosition => entrance != null ? entrance.position : transform.position;
        public Vector3 ConsolePosition => console != null ? console.position : transform.position;
        public Vector3 ConductorPlatformPosition => conductorPlatform != null ? conductorPlatform.position : transform.position;
        public Vector3 StormPosition => stormCentre != null ? stormCentre.position : transform.position + Vector3.up * cloudHeight;

        /// <summary>True once Asa has come near (saved as a world flag).</summary>
        public bool HasBeenApproached { get; private set; }
        /// <summary>Horizontal distance from Asa to the islet centre (infinity without a player).</summary>
        public float PlayerDistance { get; private set; } = float.PositiveInfinity;
        /// <summary>Asa is standing in the gateway in front of the console.</summary>
        public bool PlayerAtGate { get; private set; }
        /// <summary>0..1 brightness of the current lightning flash.</summary>
        public float Flash { get; private set; }

        // IWorldFlag
        public string FlagId => "place:silent-organ";
        public bool FlagSet => HasBeenApproached;
        public void RestoreFlag() { HasBeenApproached = true; }

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private MaterialPropertyBlock _mpb;
        private ParticleSystem _mist, _clouds, _surf;
        private Material _mistMat, _cloudMat;
        private Texture2D _puffTex;
        private LineRenderer _bolt, _branch;
        private AudioSource _drone;
        private Vector3[] _flameScale;
        private float[] _flameLight, _jarLight;
        private Quaternion[] _bannerRest;
        private float _consoleLight;
        private int _lastBeat = int.MinValue;
        private float _fallbackBeat;
        private int _fallbackIndex;
        private float _jarKick, _clefKick;
        private float _nextStrike;
        private bool _detailOn = true, _lightsOn = true, _lodApplied;
        private float _droneRetry;
        private int _mistCursor;
        private float _surfAcc;
        private float _camDist = float.PositiveInfinity;

        // ------------------------------------------------------------ setup

        private void Awake()
        {
            Instance = this;
            _mpb = new MaterialPropertyBlock();

            _flameScale = new Vector3[flames.Length];
            _flameLight = new float[flames.Length];
            for (int i = 0; i < flames.Length; i++)
            {
                var f = flames[i];
                _flameScale[i] = f != null && f.flame != null ? f.flame.localScale : Vector3.one;
                _flameLight[i] = f != null && f.light != null ? f.light.intensity : 0f;
            }
            _jarLight = new float[jars.Length];
            for (int i = 0; i < jars.Length; i++)
                _jarLight[i] = jars[i] != null && jars[i].light != null ? jars[i].light.intensity : 0f;
            _bannerRest = new Quaternion[banners.Length];
            for (int i = 0; i < banners.Length; i++)
                _bannerRest[i] = banners[i] != null && banners[i].pivot != null ? banners[i].pivot.localRotation : Quaternion.identity;
            _consoleLight = consoleLight != null ? consoleLight.intensity : 0f;

            if (fxMaterial != null)
            {
                _puffTex = PuffTexture(64);
                _mistMat = new Material(fxMaterial) { name = "Silent Organ Mist" };
                SetTex(_mistMat, _puffTex);
                _cloudMat = new Material(fxMaterial) { name = "Silent Organ Clouds" };
                SetTex(_cloudMat, _puffTex);
                _mist = NewSystem("Pipe Mist", _mistMat, 700, true);
                ConfigureMist(_mist, 0.4f, 2.2f, 1.2f);
                _surf = NewSystem("Surf Spray", _mistMat, 300, true);
                ConfigureMist(_surf, 0.6f, 1.8f, 0.6f);
                _clouds = NewSystem("Storm Clouds", _cloudMat, Mathf.Max(8, cloudCount + 16), false);
                var rot = _clouds.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-0.015f, 0.015f);
            }
            if (boltMaterial != null)
            {
                _bolt = NewBolt("Lightning Bolt", 2.2f);
                _branch = NewBolt("Lightning Branch", 1.1f);
            }
            if (lightningLight != null)
            {
                lightningLight.intensity = 0f;
                lightningLight.enabled = false;
            }
            _nextStrike = Time.time + Random.Range(2f, 5f);
        }

        private void OnEnable()
        {
            if (Instance == null) Instance = this;
            WorldFlags.Register(this);
        }

        private void OnDisable()
        {
            WorldFlags.Unregister(this);
        }

        private void Start()
        {
            SeedClouds();
            TryStartDrone();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_mistMat != null) Destroy(_mistMat);
            if (_cloudMat != null) Destroy(_cloudMat);
            if (_puffTex != null) Destroy(_puffTex);
        }

        private static void SetTex(Material m, Texture2D t)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            m.mainTexture = t;
        }

        private ParticleSystem NewSystem(string name, Material mat, int max, bool world)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = max;
            main.startLifetime = 6f;
            main.startSpeed = 0f;
            main.startSize = 4f;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.minParticleSize = 0f;
            r.maxParticleSize = 4f;
            ps.Play();
            return ps;
        }

        private static void ConfigureMist(ParticleSystem ps, float size0, float size1, float noiseStrength)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, size0), new Keyframe(1f, size1)));
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = noiseStrength;
            noise.frequency = 0.06f;
            noise.scrollSpeed = 0.2f;
            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = 1.4f;
            lim.dampen = 0.04f;
        }

        private LineRenderer NewBolt(string name, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = boltMaterial;
            lr.useWorldSpace = true;
            lr.positionCount = 0;
            lr.widthMultiplier = width;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.35f));
            lr.numCapVertices = 2;
            lr.numCornerVertices = 1;
            lr.alignment = LineAlignment.View;
            lr.startColor = Color.white;
            lr.endColor = Color.white;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        /// <summary>A soft, lumpy puff (alpha) for clouds, mist and spray.</summary>
        private static Texture2D PuffTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Silent Organ Puff", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half, dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float fall = Mathf.Clamp01(1f - d);
                    fall = fall * fall * (3f - 2f * fall);
                    float n = Mathf.PerlinNoise(x * 0.11f + 3.7f, y * 0.11f + 9.1f) * 0.6f + Mathf.PerlinNoise(x * 0.27f + 1.3f, y * 0.27f + 5.2f) * 0.4f;
                    float a = Mathf.Clamp01(fall * (0.55f + n * 0.9f));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private void SeedClouds()
        {
            if (_clouds == null) return;
            var rng = new System.Random(7341);
            System.Func<float, float, float> R = (a, b) => a + (b - a) * (float)rng.NextDouble();
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            int main = Mathf.Max(1, cloudCount);
            for (int i = 0; i < main + 14; i++)
            {
                bool ragged = i >= main; // a lower, lighter ring of ragged scud
                float ang = R(0f, Mathf.PI * 2f);
                float rad = ragged ? cloudRadius * R(0.85f, 1.2f) : cloudRadius * Mathf.Sqrt(R(0f, 1f));
                float dome = 1f - rad / Mathf.Max(1f, cloudRadius);
                float y = ragged ? cloudHeight - R(20f, 32f) : cloudHeight + R(-16f, 20f) + dome * 16f;
                ep.position = new Vector3(Mathf.Sin(ang) * rad, y, Mathf.Cos(ang) * rad);
                ep.velocity = Vector3.zero;
                ep.startLifetime = 1e6f;
                ep.startSize = ragged ? R(40f, 70f) : R(60f, 130f) * (0.75f + 0.4f * dome);
                ep.rotation = R(0f, 360f);
                Color c = cloudColour * (ragged ? R(1.3f, 1.7f) : R(0.8f, 1.15f));
                c.a = cloudColour.a * (ragged ? 0.7f : 1f);
                ep.startColor = c;
                _clouds.Emit(ep, 1);
            }
        }

        private void TryStartDrone()
        {
            if (_drone != null) return;
            AudioClip clip = GameAudio.GetClip(droneClip);
            if (clip == null && !string.IsNullOrEmpty(droneClip)) clip = Resources.Load<AudioClip>("GRAudio/" + droneClip);
            if (clip == null) clip = GameAudio.GetClip("amb_wind");
            if (clip == null) return;
            var go = new GameObject("Organ Drone");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 40f, 0f);
            _drone = go.AddComponent<AudioSource>();
            _drone.clip = clip;
            _drone.loop = true;
            _drone.playOnAwake = false;
            _drone.spatialBlend = 1f;
            _drone.rolloffMode = AudioRolloffMode.Linear;
            _drone.minDistance = droneMinDistance;
            _drone.maxDistance = droneMaxDistance;
            _drone.dopplerLevel = 0f;
            _drone.spread = 120f;
            _drone.priority = 40;
            _drone.pitch = dronePitch;
            _drone.volume = 0f;
            _drone.Play();
        }

        // ------------------------------------------------------------ per frame

        private void Update()
        {
            float t = Time.time, dt = Time.deltaTime;
            var cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : transform.position + Vector3.forward * 1000f;
            Vector3 toCam = camPos - transform.position;
            toCam.y = 0f;
            _camDist = toCam.magnitude;

            UpdateLod();
            UpdateBeat(dt);
            UpdatePlayer();

            _jarKick *= Mathf.Exp(-dt * 3.5f);
            _clefKick *= Mathf.Exp(-dt * 2.2f);

            if (_detailOn)
            {
                AnimateJars(t);
                AnimateFlames(t);
                AnimateBanners(t);
            }
            if (clefGlow != null)
            {
                _mpb.Clear();
                _mpb.SetColor(ColorId, clefColour * (1.8f + 0.25f * Mathf.Sin(t * 1.3f) + 1.6f * _clefKick + Flash * 1.5f));
                clefGlow.SetPropertyBlock(_mpb);
            }
            if (consoleLight != null && consoleLight.enabled)
                consoleLight.intensity = _consoleLight * (0.9f + 0.08f * Mathf.Sin(t * 7.3f) + 0.05f * Mathf.Sin(t * 13.1f) + 0.3f * _jarKick);

            if (_clouds != null) _clouds.transform.Rotate(0f, 0.8f * dt, 0f, Space.Self);
            if (_cloudMat != null && _cloudMat.HasProperty(BaseColorId))
                _cloudMat.SetColor(BaseColorId, Color.Lerp(Color.white, flashColour * 3.4f, Flash));

            if (t >= _nextStrike)
            {
                _nextStrike = t + Random.Range(Mathf.Min(lightningInterval.x, lightningInterval.y), Mathf.Max(lightningInterval.x, lightningInterval.y));
                if (_camDist < 1400f) StartCoroutine(Strike(camPos));
            }

            UpdateSurf(dt);
            UpdateDrone(dt, t);
        }

        private void UpdateLod()
        {
            bool want = _detailOn ? _camDist < lodDistance + 20f : _camDist < lodDistance - 20f;
            if (want != _detailOn || !_lodApplied)
            {
                _detailOn = want;
                foreach (var r in detail) if (r != null) r.enabled = want;
            }
            bool lightsWant = _lightsOn ? _camDist < lightDistance + 15f : _camDist < lightDistance - 15f;
            if (lightsWant != _lightsOn || !_lodApplied)
            {
                _lightsOn = lightsWant;
                foreach (var j in jars) if (j != null && j.light != null) j.light.enabled = lightsWant;
                foreach (var f in flames) if (f != null && f.light != null) f.light.enabled = lightsWant;
                if (consoleLight != null) consoleLight.enabled = lightsWant;
            }
            _lodApplied = true;
        }

        private void UpdateBeat(float dt)
        {
            var gs = GameSession.Instance;
            if (gs != null && gs.Beat != null)
            {
                int bi = gs.Beat.BeatIndex;
                if (bi != _lastBeat)
                {
                    if (_lastBeat != int.MinValue) OnBeat(bi);
                    _lastBeat = bi;
                }
                return;
            }
            _fallbackBeat += dt;
            if (_fallbackBeat >= 0.625f)
            {
                _fallbackBeat -= 0.625f;
                OnBeat(_fallbackIndex++);
            }
        }

        private void OnBeat(int beat)
        {
            bool down = (beat & 3) == 0;
            _jarKick = 1f;
            if (down) _clefKick = 1f;
            if (_camDist < 1100f) Exhale(down);
        }

        private void UpdatePlayer()
        {
            var pc = PlayerController.Instance;
            if (pc == null) { PlayerDistance = float.PositiveInfinity; PlayerAtGate = false; return; }
            Vector3 p = pc.transform.position;
            Vector3 d = p - transform.position;
            d.y = 0f;
            PlayerDistance = d.magnitude;

            bool atGate = console != null && (p - console.position).sqrMagnitude < gateRadius * gateRadius;
            if (atGate && !PlayerAtGate) ReachedGate?.Invoke();
            PlayerAtGate = atGate;

            if (!HasBeenApproached && PlayerDistance < approachRadius && !TitleScreen.Active)
            {
                HasBeenApproached = true;
                if (!string.IsNullOrEmpty(approachMessage))
                {
                    HUD.ShowMessage(approachMessage, 6f);
                    if (!DialogueBox.IsOpen) VoiceLines.Narrate(approachMessage);
                }
                GameAudio.Play(GameAudio.Sfx.ThunderFar, p + Vector3.up * 3f, 0.7f, 0.7f);
                Approached?.Invoke();
            }
        }

        // ------------------------------------------------------------ animation

        private void AnimateJars(float t)
        {
            for (int i = 0; i < jars.Length; i++)
            {
                var j = jars[i];
                if (j == null || j.glow == null) continue;
                Color c = GameSettings.HelixColor(j.note);
                float k = 1.5f + 0.35f * Mathf.Sin(t * 1.7f + j.phase) + 1.3f * _jarKick * (0.6f + 0.4f * Mathf.Sin(j.phase * 3f)) + Flash * 0.6f;
                _mpb.Clear();
                _mpb.SetColor(ColorId, c * k);
                j.glow.SetPropertyBlock(_mpb);
                if (j.light != null && j.light.enabled)
                {
                    j.light.color = c;
                    j.light.intensity = _jarLight[i] * (k / 1.5f);
                }
            }
        }

        private void AnimateFlames(float t)
        {
            for (int i = 0; i < flames.Length; i++)
            {
                var f = flames[i];
                if (f == null || f.flame == null) continue;
                float ph = f.phase;
                float s = 1f + 0.14f * Mathf.Sin(t * 10.3f + ph) + 0.09f * Mathf.Sin(t * 17.9f + ph * 1.7f)
                          + 0.16f * (Mathf.PerlinNoise(t * 3.1f + ph, ph * 2.3f) - 0.5f);
                Vector3 b = _flameScale[i];
                float w = 1f + (s - 1f) * 0.4f;
                f.flame.localScale = new Vector3(b.x * w, b.y * s, b.z * w);
                if (f.glow != null)
                {
                    _mpb.Clear();
                    _mpb.SetColor(ColorId, f.color * (f.strength * s));
                    f.glow.SetPropertyBlock(_mpb);
                }
                if (f.light != null && f.light.enabled) f.light.intensity = _flameLight[i] * s;
            }
        }

        private void AnimateBanners(float t)
        {
            for (int i = 0; i < banners.Length; i++)
            {
                var b = banners[i];
                if (b == null || b.pivot == null) continue;
                float ph = b.phase;
                float side = b.sway * (Mathf.Sin(t * 0.9f + ph) + 0.35f * Mathf.Sin(t * 2.3f + ph * 1.3f));
                float outward = -(1.2f + 0.8f * Mathf.Sin(t * 0.7f + ph * 0.5f)); // negative x tilts the hem away from the wall
                b.pivot.localRotation = _bannerRest[i] * Quaternion.Euler(outward, 0f, side);
            }
        }

        // ------------------------------------------------------------ mist and spray

        private void Exhale(bool big)
        {
            if (_mist == null || pipeTops == null || pipeTops.Length == 0) return;
            int count = big ? Mathf.Min(pipeTops.Length, 10) : 2;
            for (int k = 0; k < count; k++)
            {
                var top = pipeTops[(_mistCursor++) % pipeTops.Length];
                if (top != null) Puff(top.position, big);
            }
        }

        private void Puff(Vector3 p, bool big)
        {
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            Vector3 drift = transform.right * 0.9f + transform.forward * 0.3f;
            int n = big ? 3 : 2;
            for (int j = 0; j < n; j++)
            {
                ep.position = p + Random.insideUnitSphere * 1.2f;
                ep.velocity = Vector3.up * Random.Range(3f, 6f) * (big ? 1.3f : 1f) + drift + Random.insideUnitSphere * 0.8f;
                ep.startSize = Random.Range(4f, 8f) * (big ? 1.4f : 1f);
                ep.startLifetime = Random.Range(5f, 8f);
                ep.rotation = Random.Range(0f, 360f);
                ep.startColor = mistColour;
                _mist.Emit(ep, 1);
            }
        }

        private void UpdateSurf(float dt)
        {
            if (_surf == null || _camDist > 650f) return;
            _surfAcc += dt * surfRate;
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            float sea = OceanSystem.Instance != null ? OceanSystem.Instance.seaLevel : 0f;
            while (_surfAcc >= 1f)
            {
                _surfAcc -= 1f;
                float a = Random.Range(0f, Mathf.PI * 2f);
                float r = surfRadius + Random.Range(-10f, 12f);
                Vector3 local = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                Vector3 p = transform.TransformPoint(local);
                p.y = sea + 0.4f;
                Vector3 outDir = transform.TransformDirection(local / Mathf.Max(1f, r));
                ep.position = p;
                ep.velocity = Vector3.up * Random.Range(2f, 4.5f) + outDir * Random.Range(0.5f, 1.5f);
                ep.startSize = Random.Range(3f, 6f);
                ep.startLifetime = Random.Range(2f, 3.5f);
                ep.rotation = Random.Range(0f, 360f);
                ep.startColor = new Color(0.92f, 0.95f, 0.97f, 0.5f);
                _surf.Emit(ep, 1);
            }
        }

        // ------------------------------------------------------------ lightning

        private IEnumerator Strike(Vector3 listener)
        {
            Vector3 target;
            if (pipeTops != null && pipeTops.Length > 0 && Random.value < 0.6f && pipeTops[0] != null)
            {
                var pt = pipeTops[Random.Range(0, pipeTops.Length)];
                target = (pt != null ? pt.position : transform.position) + Vector3.up * 0.5f;
            }
            else
            {
                float a = Random.Range(0f, Mathf.PI * 2f), r = Random.Range(60f, Mathf.Max(70f, cloudRadius));
                target = transform.position + new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                target.y = OceanSystem.Instance != null ? OceanSystem.Instance.seaLevel : 0f;
            }
            Vector3 top = StormPosition + new Vector3(Random.Range(-60f, 60f), Random.Range(-10f, 10f), Random.Range(-60f, 60f));
            top.y = Mathf.Max(top.y, target.y + 40f);

            if (_bolt != null) BuildBolt(_bolt, top, target, 16, 9f);
            if (_branch != null)
            {
                Vector3 from = Vector3.Lerp(top, target, Random.Range(0.25f, 0.55f));
                Vector3 to = from + new Vector3(Random.Range(-30f, 30f), -Random.Range(15f, 35f), Random.Range(-30f, 30f));
                BuildBolt(_branch, from, to, 8, 4f);
            }

            // Every strike gets its thunder (speed of sound: distant strikes rumble in 1.5–5 s later).
            float dist = Vector3.Distance(listener, target);
            float vol = Mathf.Lerp(1.1f, 0.45f, Mathf.InverseLerp(100f, 1400f, dist));
            StartCoroutine(Thunder(Weather.ThunderDelay(dist), dist, vol, target, listener));

            float[] level = { 1f, 0f, 0.7f, 0f, 1f };
            float[] hold = { 0.06f, 0.05f, 0.05f, 0.04f, 0.12f };
            for (int i = 0; i < level.Length; i++)
            {
                SetFlash(level[i], level[i] > 0f);
                yield return new WaitForSeconds(hold[i]);
            }
            for (float f = 0f; f < 0.35f; f += Time.deltaTime)
            {
                SetFlash(Mathf.Lerp(0.8f, 0f, f / 0.35f), false);
                yield return null;
            }
            SetFlash(0f, false);
        }

        private void SetFlash(float f, bool boltOn)
        {
            Flash = f;
            if (_bolt != null) _bolt.enabled = boltOn;
            if (_branch != null) _branch.enabled = boltOn;
            if (lightningLight != null)
            {
                lightningLight.enabled = f > 0.01f;
                lightningLight.intensity = f * lightningIntensity;
            }
        }

        private static void BuildBolt(LineRenderer lr, Vector3 a, Vector3 b, int segs, float jitter)
        {
            var pts = new Vector3[segs + 1];
            Vector3 axis = b - a;
            Vector3 dir = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.down;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();
            Vector3 side2 = Vector3.Cross(dir, side).normalized;
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float env = Mathf.Sin(u * Mathf.PI);
                pts[i] = Vector3.Lerp(a, b, u) + (side * Random.Range(-1f, 1f) + side2 * Random.Range(-1f, 1f)) * jitter * env;
            }
            lr.positionCount = pts.Length;
            lr.SetPositions(pts);
        }

        private IEnumerator Thunder(float delay, float dist, float vol, Vector3 strikeAt, Vector3 listenerAtStrike)
        {
            yield return new WaitForSeconds(delay);
            var cam = Camera.main;
            Vector3 lp = cam != null ? cam.transform.position : listenerAtStrike;
            Vector3 dir = strikeAt - lp;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            GameAudio.PlayThunder(lp + dir * 12f, dist, vol);
            if (dist < 200f && ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.Shake(0.12f);
        }

        // ------------------------------------------------------------ drone

        private void UpdateDrone(float dt, float t)
        {
            if (_drone == null)
            {
                _droneRetry -= dt;
                if (_droneRetry <= 0f) { _droneRetry = 2f; TryStartDrone(); }
                return;
            }
            float target = droneVolume * GameAudio.SfxVolume * (HUD.IsMenuOpen ? 0.5f : 1f) * (1f + Flash * 0.3f);
            _drone.volume = Mathf.MoveTowards(_drone.volume, target, dt * 0.3f);
            _drone.pitch = dronePitch * (1f + 0.012f * Mathf.Sin(t * 0.31f));
        }
    }
}
