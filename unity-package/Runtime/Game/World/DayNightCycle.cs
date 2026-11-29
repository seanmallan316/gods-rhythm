using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if GR_URP
using UnityEngine.Rendering.Universal;
#endif
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GodsRhythm.Game
{
    /// <summary>
    /// Time of day. Moves the sun along a tilted orbit (rises east, high in the south at noon, sets west)
    /// and, at night, turns the same Light into a dim blue moon. Blends a storybook palette through the
    /// day (blue dawn, pink-orange sunrise, golden hours, sunset, purple dusk, blue night) into the sky
    /// material (a runtime copy), ambient trilight, fog, the ocean's sky tints (a runtime copy), and a
    /// colour-grading Volume of its own. Village lanterns and windows glow at night.
    ///
    /// It is the single writer of these values: <see cref="Weather"/> only publishes its storm and
    /// lightning amounts, which are folded in here. F7 (dev) jumps two hours ahead.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class DayNightCycle : MonoBehaviour
    {
        public static DayNightCycle Instance { get; private set; }

        [Header("Clock")]
        [Tooltip("Real minutes for a full 24-hour day.")]
        [Min(0.1f)] public float dayLengthMinutes = 60f;
        [Tooltip("Hour of day when the scene starts (0-24).")]
        [Range(0f, 24f)] public float startHour = 9.5f;
        [Tooltip("Stop the clock (the look still updates, e.g. for weather).")]
        public bool paused;

        [Header("References (found automatically when empty)")]
        [Tooltip("The sun. Defaults to RenderSettings.sun.")]
        public Light sun;
        [Tooltip("The skybox material (GodsRhythm/SkyGradient). Defaults to RenderSettings.skybox. A runtime copy is driven.")]
        public Material skyMaterial;

        [Header("Sun and Moon")]
        [Tooltip("Height of the sun at noon, degrees.")]
        [Range(10f, 90f)] public float noonElevation = 62f;
        [Tooltip("Turns the whole sun path around the vertical axis, degrees.")]
        public float orbitYaw = 0f;
        [Tooltip("The light never comes from lower than this (degrees), so shadows stay readable at dawn and dusk.")]
        [Range(0f, 30f)] public float minLightElevation = 12f;
        public Color moonLightColor = new Color(0.58f, 0.70f, 1f);
        [Tooltip("Moonlight intensity. Kept high on purpose: the night grading (exposure) does the darkening.")]
        [Range(0f, 2f)] public float moonIntensity = 0.95f;
        [Range(0f, 1f)] public float moonShadowStrength = 0.55f;

        [Header("Lamps")]
        [Tooltip("Emission added to windows at night (HDR).")]
        [ColorUsage(false, true)] public Color windowGlow = new Color(1.7f, 1.05f, 0.45f);
        [Tooltip("Lantern glow brightness multiplier at night.")]
        public float lanternBoost = 2.6f;
        [Tooltip("Adds a small point light to each lantern (up to this many).")]
        [Min(0)] public int maxLanternLights = 12;
        public Color lanternLightColor = new Color(1f, 0.74f, 0.42f);
        public float lanternLightIntensity = 2.2f;
        public float lanternLightRange = 8f;

        // ------------------------------------------------------------ public state

        /// <summary>Hour of day, 0-24.</summary>
        public float Hour { get => _hour; set => _hour = Mathf.Repeat(value, 24f); }
        /// <summary>0 by day, 1 at full night (stars out).</summary>
        public float NightAmount { get; private set; }
        public bool IsNight => NightAmount > 0.5f;
        /// <summary>Rough overall brightness of the scene, 0.25 (night) to 1 (day).</summary>
        public float Daylight => Mathf.Lerp(1f, 0.25f, NightAmount);
        /// <summary>Real seconds per in-game hour.</summary>
        public float SecondsPerHour => dayLengthMinutes * 60f / 24f;
        /// <summary>Direction towards the sun / moon (world space, unit length; may be below the horizon).</summary>
        public Vector3 SunDirection { get; private set; }
        public Vector3 MoonDirection { get; private set; }
        /// <summary>"09:30" style clock text.</summary>
        public string ClockText
        {
            get
            {
                int mins = Mathf.FloorToInt(_hour * 60f) % (24 * 60);
                return (mins / 60).ToString("00") + ":" + (mins % 60).ToString("00");
            }
        }

        public void SetHour(float hour)
        {
            Hour = hour;
            Apply(0f);
        }

        // ------------------------------------------------------------ palette

        private struct Palette
        {
            public Color top, horizon, bottom, cloud, cloudShade, sunSky, light;
            public Color ambSky, ambEq, ambGround, fog, filter;
            public float sunset, exposure, saturation;

            public static Palette Lerp(in Palette a, in Palette b, float t)
            {
                return new Palette
                {
                    top = Color.Lerp(a.top, b.top, t),
                    horizon = Color.Lerp(a.horizon, b.horizon, t),
                    bottom = Color.Lerp(a.bottom, b.bottom, t),
                    cloud = Color.Lerp(a.cloud, b.cloud, t),
                    cloudShade = Color.Lerp(a.cloudShade, b.cloudShade, t),
                    sunSky = Color.Lerp(a.sunSky, b.sunSky, t),
                    light = Color.Lerp(a.light, b.light, t),
                    ambSky = Color.Lerp(a.ambSky, b.ambSky, t),
                    ambEq = Color.Lerp(a.ambEq, b.ambEq, t),
                    ambGround = Color.Lerp(a.ambGround, b.ambGround, t),
                    fog = Color.Lerp(a.fog, b.fog, t),
                    filter = Color.Lerp(a.filter, b.filter, t),
                    sunset = Mathf.Lerp(a.sunset, b.sunset, t),
                    exposure = Mathf.Lerp(a.exposure, b.exposure, t),
                    saturation = Mathf.Lerp(a.saturation, b.saturation, t),
                };
            }
        }

        private float[] _keyHours;
        private Palette[] _keys;

        private void BuildPalette()
        {
            // Day: the scene's own look as built (sky material, lights, fog), so builder tweaks carry over.
            var day = new Palette
            {
                top = _sky0.top, horizon = _sky0.horizon, bottom = _sky0.bottom,
                cloud = _sky0.cloud, cloudShade = _sky0.cloudShade, sunSky = _sky0.sunColor,
                light = _sunColor0,
                ambSky = _ambSky0, ambEq = _ambEq0, ambGround = _ambGround0, fog = _fog0,
                filter = Color.white, sunset = 0f, exposure = 0f, saturation = 0f,
            };
            var night = new Palette
            {
                // (The night grading takes about 1.2 stops off all of these.)
                top = new Color(0.05f, 0.09f, 0.25f), horizon = new Color(0.16f, 0.24f, 0.46f), bottom = new Color(0.07f, 0.12f, 0.24f),
                cloud = new Color(0.22f, 0.27f, 0.40f), cloudShade = new Color(0.09f, 0.11f, 0.20f), sunSky = new Color(0.9f, 1.0f, 1.3f),
                light = moonLightColor,
                ambSky = new Color(0.17f, 0.23f, 0.45f), ambEq = new Color(0.12f, 0.15f, 0.27f), ambGround = new Color(0.07f, 0.07f, 0.11f),
                fog = new Color(0.13f, 0.19f, 0.38f),
                filter = new Color(0.76f, 0.85f, 1f), sunset = 0f, exposure = -1.15f, saturation = -14f,
            };
            var dawn = new Palette
            {
                top = new Color(0.16f, 0.22f, 0.46f), horizon = new Color(0.88f, 0.56f, 0.58f), bottom = new Color(0.34f, 0.34f, 0.50f),
                cloud = new Color(0.96f, 0.72f, 0.76f), cloudShade = new Color(0.45f, 0.42f, 0.62f), sunSky = new Color(3.0f, 1.6f, 1.0f),
                light = new Color(1f, 0.62f, 0.46f),
                ambSky = new Color(0.42f, 0.45f, 0.72f), ambEq = new Color(0.62f, 0.52f, 0.56f), ambGround = new Color(0.30f, 0.27f, 0.29f),
                fog = new Color(0.74f, 0.60f, 0.66f),
                filter = new Color(1f, 0.93f, 0.94f), sunset = 0.55f, exposure = -0.4f, saturation = 0f,
            };
            var sunrise = new Palette
            {
                top = new Color(0.25f, 0.42f, 0.80f), horizon = new Color(1f, 0.73f, 0.52f), bottom = new Color(0.55f, 0.60f, 0.72f),
                cloud = new Color(1f, 0.86f, 0.74f), cloudShade = new Color(0.60f, 0.58f, 0.74f), sunSky = new Color(3.4f, 2.2f, 1.4f),
                light = new Color(1f, 0.74f, 0.52f),
                ambSky = new Color(0.50f, 0.60f, 0.86f), ambEq = new Color(0.76f, 0.68f, 0.62f), ambGround = new Color(0.40f, 0.34f, 0.30f),
                fog = new Color(0.92f, 0.79f, 0.70f),
                filter = new Color(1f, 0.95f, 0.90f), sunset = 0.4f, exposure = -0.1f, saturation = 2f,
            };
            var sunset = new Palette
            {
                top = new Color(0.27f, 0.31f, 0.62f), horizon = new Color(1f, 0.56f, 0.36f), bottom = new Color(0.45f, 0.38f, 0.50f),
                cloud = new Color(1f, 0.64f, 0.56f), cloudShade = new Color(0.55f, 0.42f, 0.62f), sunSky = new Color(3.6f, 1.6f, 0.8f),
                light = new Color(1f, 0.58f, 0.34f),
                ambSky = new Color(0.50f, 0.48f, 0.74f), ambEq = new Color(0.80f, 0.58f, 0.52f), ambGround = new Color(0.38f, 0.30f, 0.30f),
                fog = new Color(0.95f, 0.66f, 0.56f),
                filter = new Color(1f, 0.90f, 0.86f), sunset = 0.8f, exposure = -0.15f, saturation = 5f,
            };
            var dusk = new Palette
            {
                top = new Color(0.11f, 0.13f, 0.36f), horizon = new Color(0.78f, 0.42f, 0.54f), bottom = new Color(0.20f, 0.18f, 0.30f),
                cloud = new Color(0.76f, 0.46f, 0.62f), cloudShade = new Color(0.25f, 0.22f, 0.40f), sunSky = new Color(2.0f, 0.9f, 0.95f),
                light = new Color(0.78f, 0.56f, 0.78f),
                ambSky = new Color(0.30f, 0.30f, 0.56f), ambEq = new Color(0.45f, 0.35f, 0.46f), ambGround = new Color(0.18f, 0.16f, 0.21f),
                fog = new Color(0.44f, 0.34f, 0.48f),
                filter = new Color(0.94f, 0.88f, 0.98f), sunset = 0.6f, exposure = -0.6f, saturation = -4f,
            };
            var goldenAM = Palette.Lerp(day, sunrise, 0.35f);
            goldenAM.sunset = 0f;
            var goldenPM = Palette.Lerp(day, sunset, 0.42f);
            goldenPM.sunset = 0.1f;
            goldenPM.light = new Color(1f, 0.80f, 0.56f);

            _keyHours = new[] { 0f, 4.9f, 5.7f, 6.4f, 8.0f, 10.0f, 15.5f, 17.0f, 18.0f, 18.8f, 19.8f, 24f };
            _keys = new[] { night, night, dawn, sunrise, goldenAM, day, day, goldenPM, sunset, dusk, night, night };
        }

        private Palette Sample(float hour)
        {
            for (int i = 0; i < _keyHours.Length - 1; i++)
            {
                if (hour > _keyHours[i + 1]) continue;
                float t = Mathf.InverseLerp(_keyHours[i], _keyHours[i + 1], hour);
                t = t * t * (3f - 2f * t);
                return Palette.Lerp(_keys[i], _keys[i + 1], t);
            }
            return _keys[_keys.Length - 1];
        }

        // ------------------------------------------------------------ captured scene state

        private struct SkyState { public Color top, horizon, bottom, cloud, cloudShade, sunColor; public float coverage; }

        private float _hour;
        private Material _sky, _skyOriginal;
        private SkyState _sky0;
        private Color _sunColor0 = new Color(1f, 0.95f, 0.86f);
        private float _sunIntensity0 = 1.05f, _sunShadow0 = 0.9f;
        private Quaternion _sunRotation0;
        private AmbientMode _ambMode0;
        private Color _ambSky0, _ambEq0, _ambGround0, _fog0;
        private float _fogStart0, _fogEnd0;
        private bool _captured;

        // Ocean sky tints (a runtime copy of its material).
        private MeshRenderer _oceanRenderer;
        private OceanSystem _ocean;
        private Material _oceanMat, _oceanOriginal;
        private Color _oceanHorizon0, _oceanZenith0, _oceanShadow0;
        private float _oceanEnv0;

        // Lamps.
        private sealed class Lamp { public Renderer renderer; public bool glow; public float baseIntensity; public Color baseEmission; }
        private readonly List<Lamp> _lamps = new List<Lamp>();
        private readonly List<Light> _lampLights = new List<Light>();
        private MaterialPropertyBlock _mpb;
        private float _lastLampLevel = -1f;

#if GR_URP
        private Volume _volume;
        private VolumeProfile _profile;
        private ColorAdjustments _grade;
        private float _exposure0 = 0.15f, _saturation0 = 22f;
        private Color _filter0 = Color.white;
#endif

        private static readonly int TopId = Shader.PropertyToID("_TopColor");
        private static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        private static readonly int BottomId = Shader.PropertyToID("_BottomColor");
        private static readonly int CloudId = Shader.PropertyToID("_CloudColor");
        private static readonly int CloudShadeId = Shader.PropertyToID("_CloudShadeColor");
        private static readonly int CoverageId = Shader.PropertyToID("_CloudCoverage");
        private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        private static readonly int UseCustomSunId = Shader.PropertyToID("_UseCustomSunDirection");
        private static readonly int SunDirId = Shader.PropertyToID("_SunDirection");
        private static readonly int SunsetStrengthId = Shader.PropertyToID("_SunsetStrength");
        private static readonly int NightId = Shader.PropertyToID("_NightAmount");
        private static readonly int StarRotId = Shader.PropertyToID("_StarRotation");
        private static readonly int MoonDirId = Shader.PropertyToID("_MoonDirection");
        private static readonly int StormId = Shader.PropertyToID("_StormAmount");
        private static readonly int FlashId = Shader.PropertyToID("_LightningFlash");
        private static readonly int OceanHorizonId = Shader.PropertyToID("_HorizonColor");
        private static readonly int OceanZenithId = Shader.PropertyToID("_SkyZenithColor");
        private static readonly int OceanShadowId = Shader.PropertyToID("_ShadowTint");
        private static readonly int OceanEnvId = Shader.PropertyToID("_EnvReflection");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        // ------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Instance = this;
            MusicDirector.NightProvider = () => Instance != null && Instance.IsNight; // night variant of the explore music
            _hour = Mathf.Repeat(startHour, 24f);
            _mpb = new MaterialPropertyBlock();
            Capture();
            BuildPalette();
        }

        private void Start()
        {
            CaptureOcean();
            FindLamps();
#if GR_URP
            BuildVolume();
#endif
            Apply(0f);
        }

        private void OnDestroy()
        {
            Restore();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (DevSkipPressed())
            {
                Hour = _hour + 2f;
                HUD.ShowMessage("Time " + ClockText + " (dev)", 1.5f);
            }
            if (_ffLeft > 0f)
            {
                // A story fast-forward: sweep the clock to the target hour over a few seconds.
                float step = Mathf.Min(_ffLeft, Time.deltaTime);
                float hoursLeft = Mathf.Repeat(_ffTarget - _hour, 24f);
                _hour = Mathf.Repeat(_hour + hoursLeft * (step / _ffLeft), 24f);
                _ffLeft -= step;
                if (_ffLeft <= 0f) _hour = _ffTarget;
            }
            else if (!paused && !TitleScreen.Active)
                _hour = Mathf.Repeat(_hour + Time.deltaTime * 24f / Mathf.Max(6f, dayLengthMinutes * 60f), 24f);
        }

        private float _ffTarget, _ffLeft;
        /// <summary>True while a <see cref="FastForwardTo"/> sweep is running.</summary>
        public bool FastForwarding => _ffLeft > 0f;

        /// <summary>Sweeps the clock forward to <paramref name="hour"/> over <paramref name="seconds"/> (the sky
        /// visibly turns), unless it is already within <paramref name="skipIfWithinHours"/> after that hour.</summary>
        public void FastForwardTo(float hour, float seconds, float skipIfWithinHours = 0f)
        {
            hour = Mathf.Repeat(hour, 24f);
            if (skipIfWithinHours > 0f && Mathf.Repeat(_hour - hour, 24f) < skipIfWithinHours) return;
            _ffTarget = hour;
            _ffLeft = Mathf.Max(0.01f, seconds);
        }

        private void LateUpdate() => Apply(Time.deltaTime);

        private void Capture()
        {
            if (sun == null) sun = RenderSettings.sun;
            if (skyMaterial == null) skyMaterial = RenderSettings.skybox;

            if (sun != null)
            {
                _sunColor0 = sun.color;
                _sunIntensity0 = sun.intensity;
                _sunShadow0 = sun.shadowStrength;
                _sunRotation0 = sun.transform.rotation;
            }
            _ambMode0 = RenderSettings.ambientMode;
            _ambSky0 = RenderSettings.ambientSkyColor;
            _ambEq0 = RenderSettings.ambientEquatorColor;
            _ambGround0 = RenderSettings.ambientGroundColor;
            _fog0 = RenderSettings.fogColor;
            _fogStart0 = RenderSettings.fogStartDistance;
            _fogEnd0 = RenderSettings.fogEndDistance;

            _skyOriginal = RenderSettings.skybox;
            if (skyMaterial != null)
            {
                _sky = new Material(skyMaterial) { name = skyMaterial.name + " (runtime)" };
                RenderSettings.skybox = _sky;
                _sky0 = new SkyState
                {
                    top = GetColor(_sky, TopId, new Color(0.20f, 0.47f, 0.92f)),
                    horizon = GetColor(_sky, HorizonId, new Color(0.80f, 0.90f, 1f)),
                    bottom = GetColor(_sky, BottomId, new Color(0.60f, 0.76f, 0.92f)),
                    cloud = GetColor(_sky, CloudId, Color.white),
                    cloudShade = GetColor(_sky, CloudShadeId, new Color(0.70f, 0.77f, 0.92f)),
                    sunColor = GetColor(_sky, SunColorId, new Color(3.2f, 2.9f, 2.3f)),
                    coverage = _sky.HasProperty(CoverageId) ? _sky.GetFloat(CoverageId) : 0.44f,
                };
            }
            else
            {
                _sky0 = new SkyState
                {
                    top = new Color(0.20f, 0.47f, 0.92f), horizon = new Color(0.80f, 0.90f, 1f), bottom = new Color(0.60f, 0.76f, 0.92f),
                    cloud = Color.white, cloudShade = new Color(0.70f, 0.77f, 0.92f), sunColor = new Color(3.2f, 2.9f, 2.3f), coverage = 0.44f,
                };
            }
            _captured = true;
        }

        private void CaptureOcean()
        {
            _ocean = OceanSystem.Instance;
            if (_ocean == null) _ocean = FindFirstObjectByType<OceanSystem>();
            if (_ocean == null) return;
            _oceanRenderer = _ocean.GetComponent<MeshRenderer>();
            if (_oceanRenderer == null || _oceanRenderer.sharedMaterial == null) return;
            _oceanOriginal = _oceanRenderer.sharedMaterial;
            _oceanMat = new Material(_oceanOriginal) { name = _oceanOriginal.name + " (runtime)" };
            _oceanRenderer.sharedMaterial = _oceanMat;
            _ocean.oceanMaterial = _oceanMat; // OceanSystem re-applies this on enable
            _oceanHorizon0 = GetColor(_oceanMat, OceanHorizonId, new Color(0.72f, 0.88f, 1f));
            _oceanZenith0 = GetColor(_oceanMat, OceanZenithId, new Color(0.20f, 0.47f, 0.92f));
            _oceanShadow0 = GetColor(_oceanMat, OceanShadowId, new Color(0.55f, 0.62f, 0.85f));
            _oceanEnv0 = _oceanMat.HasProperty(OceanEnvId) ? _oceanMat.GetFloat(OceanEnvId) : 0.5f;
        }

        private void Restore()
        {
            if (!_captured) return;
            _captured = false;
            RenderSettings.skybox = _skyOriginal;
            RenderSettings.ambientMode = _ambMode0;
            RenderSettings.ambientSkyColor = _ambSky0;
            RenderSettings.ambientEquatorColor = _ambEq0;
            RenderSettings.ambientGroundColor = _ambGround0;
            RenderSettings.fogColor = _fog0;
            RenderSettings.fogStartDistance = _fogStart0;
            RenderSettings.fogEndDistance = _fogEnd0;
            if (sun != null)
            {
                sun.color = _sunColor0;
                sun.intensity = _sunIntensity0;
                sun.shadowStrength = _sunShadow0;
                sun.transform.rotation = _sunRotation0;
            }
            if (_sky != null) Destroy(_sky);
            if (_oceanRenderer != null && _oceanOriginal != null) _oceanRenderer.sharedMaterial = _oceanOriginal;
            if (_ocean != null && _oceanOriginal != null) _ocean.oceanMaterial = _oceanOriginal;
            if (_oceanMat != null) Destroy(_oceanMat);
#if GR_URP
            if (_profile != null) Destroy(_profile);
            if (_volume != null) Destroy(_volume.gameObject);
#endif
        }

        // ------------------------------------------------------------ the look

        private void Apply(float dt)
        {
            if (_keys == null) return;

            // ---- Sun and moon directions (towards them)
            float theta = (_hour - 6f) / 24f * Mathf.PI * 2f;
            float e = noonElevation * Mathf.Deg2Rad;
            Vector3 toSun = new Vector3(Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(e), -Mathf.Sin(theta) * Mathf.Cos(e));
            toSun = Quaternion.Euler(0f, orbitYaw, 0f) * toSun;
            Vector3 toMoon = Quaternion.Euler(0f, 22f, 0f) * -toSun;
            SunDirection = toSun.normalized;
            MoonDirection = toMoon.normalized;

            float night = 1f - Smooth(-0.28f, 0f, toSun.y);
            NightAmount = night;
            var p = Sample(_hour);

            // ---- Weather
            var weather = Weather.Instance;
            float storm = weather != null ? weather.Storminess : 0f;
            float flash = weather != null ? weather.Flash : 0f;

            // ---- Main light: the sun by day; in deep twilight the same light glides over to the moon.
            // The toon shader's shade side does not dim with the light, so the light never fades to black
            // (lit sides would turn darker than shaded ones): night darkness comes from the grading instead.
            float sunW = Smooth(-0.12f, -0.02f, toSun.y);
            if (sun != null)
            {
                float minSin = Mathf.Sin(minLightElevation * Mathf.Deg2Rad);
                Vector3 toLight = Vector3.Slerp(ClampElevation(toMoon, minSin), ClampElevation(toSun, minSin), sunW);
                sun.transform.rotation = Quaternion.LookRotation(-toLight.normalized, Vector3.up);
                float sunI = _sunIntensity0 * Mathf.Lerp(0.75f, 1f, Smooth(0f, 0.3f, toSun.y));
                float lightI = Mathf.Lerp(moonIntensity, sunI, sunW) * (1f - 0.45f * storm);
                Color lc = Color.Lerp(moonLightColor, p.light, sunW);
                sun.color = Color.Lerp(lc, Grey(lc) * new Color(0.92f, 0.95f, 1f), storm * 0.6f);
                sun.intensity = lightI;
                sun.shadowStrength = Mathf.Lerp(Mathf.Lerp(moonShadowStrength, _sunShadow0, sunW), 0.35f, storm);
            }

            // ---- Ambient and fog (storms grey and darken them; lightning lights everything up)
            float stormDim = Mathf.Lerp(1f, 0.68f, storm);
            Color flashAdd = new Color(0.55f, 0.6f, 0.75f) * flash;
            RenderSettings.ambientSkyColor = StormGrey(p.ambSky, storm) * stormDim + flashAdd;
            RenderSettings.ambientEquatorColor = StormGrey(p.ambEq, storm) * stormDim + flashAdd;
            RenderSettings.ambientGroundColor = StormGrey(p.ambGround, storm) * stormDim + flashAdd * 0.5f;
            RenderSettings.fogColor = StormGrey(p.fog, storm) * Mathf.Lerp(1f, 0.75f, storm) + flashAdd * 0.4f;
            RenderSettings.fogStartDistance = Mathf.Lerp(_fogStart0, Mathf.Min(_fogStart0, 25f), storm);
            RenderSettings.fogEndDistance = Mathf.Lerp(_fogEnd0, Mathf.Min(_fogEnd0, 260f), storm);

            // ---- Sky
            if (_sky != null)
            {
                Color stormCloud = new Color(0.58f, 0.61f, 0.66f) * Mathf.Lerp(1f, 0.3f, night);
                Color stormShade = new Color(0.30f, 0.32f, 0.37f) * Mathf.Lerp(1f, 0.35f, night);
                _sky.SetColor(TopId, p.top);
                _sky.SetColor(HorizonId, p.horizon);
                _sky.SetColor(BottomId, p.bottom);
                _sky.SetColor(CloudId, Color.Lerp(p.cloud, stormCloud, storm));
                _sky.SetColor(CloudShadeId, Color.Lerp(p.cloudShade, stormShade, storm));
                _sky.SetColor(SunColorId, Color.Lerp(p.sunSky, Grey(p.sunSky) * 0.6f, storm * 0.7f));
                _sky.SetFloat(CoverageId, Mathf.Lerp(_sky0.coverage, Mathf.Max(_sky0.coverage, 0.86f), storm));
                _sky.SetFloat(UseCustomSunId, 1f);
                _sky.SetVector(SunDirId, new Vector4(SunDirection.x, SunDirection.y, SunDirection.z, 0f));
                _sky.SetVector(MoonDirId, new Vector4(MoonDirection.x, MoonDirection.y, MoonDirection.z, 0f));
                _sky.SetFloat(SunsetStrengthId, p.sunset * (1f - storm));
                _sky.SetFloat(NightId, night * (1f - 0.85f * storm));
                _sky.SetFloat(StarRotId, _hour / 24f * Mathf.PI * 2f);
                _sky.SetFloat(StormId, storm);
                _sky.SetFloat(FlashId, flash);
            }

            // ---- Ocean: its reflected sky follows the real one
            if (_oceanMat != null)
            {
                _oceanMat.SetColor(OceanHorizonId, Ratio(_oceanHorizon0, StormGrey(p.horizon, storm) * stormDim, _sky0.horizon));
                _oceanMat.SetColor(OceanZenithId, Ratio(_oceanZenith0, StormGrey(p.top, storm) * stormDim, _sky0.top));
                _oceanMat.SetColor(OceanShadowId, Ratio(_oceanShadow0, StormGrey(p.ambSky, storm) * stormDim, _ambSky0));
                _oceanMat.SetFloat(OceanEnvId, _oceanEnv0 * (1f - 0.85f * night) * (1f - 0.5f * storm));
            }

#if GR_URP
            // ---- Grading: darker, bluer nights; warm golden hours; flat, grey storms; lightning flashes
            if (_grade != null)
            {
                _grade.postExposure.Override(_exposure0 + p.exposure - 0.35f * storm + flash * 1.1f);
                _grade.saturation.Override(Mathf.Clamp(_saturation0 + p.saturation - 18f * storm, -100f, 100f));
                _grade.colorFilter.Override(_filter0 * Color.Lerp(p.filter, new Color(0.92f, 0.95f, 1f), storm * 0.7f));
            }
#endif

            // ---- Lamps: on from late golden hour until after dawn, and in dark squalls
            float lamp = Mathf.Max(1f - Smooth(0.02f, 0.22f, toSun.y), storm * 0.5f);
            ApplyLamps(lamp);
        }

        // ------------------------------------------------------------ lamps

        private void FindLamps()
        {
            _lamps.Clear();
            _lampLights.Clear();
            var lanternRoots = new List<Transform>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                var mat = r.sharedMaterial;
                if (mat == null) continue;
                string n = r.gameObject.name;

                // Windows: the glass panes (not their frames, sills or flower boxes).
                if (Contains(n, "Window") && !Contains(n, "Frame") && !Contains(n, "Flower") && !Contains(n, "Sill") && !Contains(n, "Shutter"))
                {
                    if (mat.HasProperty(EmissionId))
                        _lamps.Add(new Lamp { renderer = r, glow = false, baseEmission = mat.GetColor(EmissionId) });
                    continue;
                }

                // Lanterns and lamps: the glowing part inside a Lantern/Lamp object (or the object itself).
                Transform root = LampRoot(r.transform);
                if (root == null) continue;
                bool glowShader = mat.HasProperty(IntensityId) && !mat.HasProperty(EmissionId);
                bool namedLight = Contains(n, "Light") || Contains(n, "Glow") || Contains(n, "Flame") || Contains(n, "Bulb") || r.transform == root;
                if (glowShader)
                    _lamps.Add(new Lamp { renderer = r, glow = true, baseIntensity = mat.GetFloat(IntensityId) });
                else if (namedLight && mat.HasProperty(EmissionId))
                    _lamps.Add(new Lamp { renderer = r, glow = false, baseEmission = mat.GetColor(EmissionId) });
                else continue;

                if (!lanternRoots.Contains(root) && _lampLights.Count < maxLanternLights)
                {
                    lanternRoots.Add(root);
                    var go = new GameObject("Lantern Light (night)");
                    go.transform.SetParent(root, false);
                    go.transform.position = r.bounds.center;
                    var l = go.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = lanternLightColor;
                    l.range = lanternLightRange;
                    l.intensity = 0f;
                    l.shadows = LightShadows.None;
                    l.enabled = false;
                    _lampLights.Add(l);
                }
            }
        }

        private static Transform LampRoot(Transform t)
        {
            for (int i = 0; i < 4 && t != null; i++, t = t.parent)
                if (Contains(t.name, "Lantern") || Contains(t.name, "Lamp")) return t;
            return null;
        }

        private void ApplyLamps(float level)
        {
            level = Mathf.Clamp01(level);
            if (Mathf.Abs(level - _lastLampLevel) < 0.01f && !(level == 0f && _lastLampLevel != 0f)) return;
            _lastLampLevel = level;
            foreach (var lamp in _lamps)
            {
                if (lamp.renderer == null) continue;
                lamp.renderer.GetPropertyBlock(_mpb);
                if (lamp.glow) _mpb.SetFloat(IntensityId, lamp.baseIntensity * (1f + (lanternBoost - 1f) * level));
                else _mpb.SetColor(EmissionId, lamp.baseEmission + windowGlow * level);
                lamp.renderer.SetPropertyBlock(_mpb);
            }
            foreach (var l in _lampLights)
            {
                if (l == null) continue;
                l.intensity = lanternLightIntensity * level;
                l.enabled = level > 0.01f;
            }
        }

        // ------------------------------------------------------------ helpers

#if GR_URP
        private void BuildVolume()
        {
            // Read the scene's base grading so the day look is unchanged.
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (!v.isGlobal || v.sharedProfile == null) continue;
                if (v.sharedProfile.TryGet(out ColorAdjustments ca))
                {
                    if (ca.postExposure.overrideState) _exposure0 = ca.postExposure.value;
                    if (ca.saturation.overrideState) _saturation0 = ca.saturation.value;
                    if (ca.colorFilter.overrideState) _filter0 = ca.colorFilter.value;
                    break;
                }
            }
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "Atmosphere Grade (runtime)";
            _grade = _profile.Add<ColorAdjustments>(true);
            var go = new GameObject("Atmosphere Grade");
            go.transform.SetParent(transform, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 50f;
            _volume.weight = 1f;
            _volume.sharedProfile = _profile;
        }
#endif

        private static bool DevSkipPressed()
        {
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.f7Key.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.F7);
#else
            return false;
#endif
        }

        private static bool Contains(string s, string part) => s.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0;

        private static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static Vector3 ClampElevation(Vector3 d, float minSin)
        {
            d.Normalize();
            if (d.y >= minSin) return d;
            Vector3 xz = new Vector3(d.x, 0f, d.z);
            if (xz.sqrMagnitude < 1e-6f) xz = Vector3.forward;
            xz = xz.normalized * Mathf.Sqrt(1f - minSin * minSin);
            return new Vector3(xz.x, minSin, xz.z);
        }

        private static Color Grey(Color c)
        {
            float l = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
            return new Color(l, l, l, c.a);
        }

        private static Color StormGrey(Color c, float storm) => Color.Lerp(c, Grey(c) * new Color(0.9f, 0.94f, 1f), storm * 0.6f);

        /// <summary>baseColor scaled per channel by now / reference (how much the sky has changed since day).</summary>
        private static Color Ratio(Color baseColor, Color now, Color reference)
        {
            float r = Mathf.Clamp(now.r / Mathf.Max(reference.r, 0.02f), 0f, 1.6f);
            float g = Mathf.Clamp(now.g / Mathf.Max(reference.g, 0.02f), 0f, 1.6f);
            float b = Mathf.Clamp(now.b / Mathf.Max(reference.b, 0.02f), 0f, 1.6f);
            return new Color(baseColor.r * r, baseColor.g * g, baseColor.b * b, baseColor.a);
        }

        private static Color GetColor(Material m, int id, Color fallback) => m != null && m.HasProperty(id) ? m.GetColor(id) : fallback;
    }
}
