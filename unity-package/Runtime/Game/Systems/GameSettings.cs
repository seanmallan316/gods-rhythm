using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if GR_URP
using UnityEngine.Rendering.Universal;
#endif

namespace GodsRhythm.Game
{
    /// <summary>
    /// Player options kept in PlayerPrefs: volumes, look sensitivity, invert Y, quality preset, V-sync and
    /// the FPS counter. Loads and applies itself once the first scene has loaded; menus change the static
    /// values and call <see cref="Apply"/> and <see cref="Save"/>.
    ///
    /// Audio: master goes to AudioListener.volume. Sound effects and music scale <see cref="GameAudio"/>'s
    /// own levels (its sfx/note/voice levels and its ambient level), keeping the values the scene was
    /// built with as the 100% point. A music player can read <see cref="MusicVolume"/> (0..1) directly.
    /// </summary>
    public static class GameSettings
    {
        private const string Prefix = "GodsRhythm.Settings.";

        public static float MasterVolume = 1f;
        public static float MusicVolume = 0.8f;
        public static float SfxVolume = 1f;
        /// <summary>Look sensitivity multiplier (1 = the default feel).</summary>
        public static float LookSensitivity = 1f;
        public static bool InvertY;
        /// <summary>Gamepad button lettering: 0 = detect automatically, 1 = Nintendo, 2 = Xbox, 3 = PlayStation.</summary>
        public static int PadLayout;
        public static string PadLayoutName => PadLayout == 1 ? "Nintendo (A B X Y as on a Pro Controller)" : PadLayout == 2 ? "Xbox" : PadLayout == 3 ? "PlayStation" : "Auto (" + GameInput.Style + ")";
        /// <summary>Index into QualitySettings.names, or -1 to leave the project's level alone.</summary>
        public static int QualityLevel = -1;
        public static bool VSync = true;
        public static bool ShowFps;
        /// <summary>3D render resolution as a fraction of the window (UI stays sharp). -1 = automatic: 0.75 on
        /// integrated graphics, 1 otherwise.</summary>
        public static float RenderScale = -1f;
        /// <summary>Multisample anti-aliasing. -1 = automatic: off on integrated graphics, on otherwise.</summary>
        public static int AntiAliasing = -1;
        public const float MinRenderScale = 0.5f;

        /// <summary>A guess at "integrated / low-power GPU" from the device name and its memory.</summary>
        public static bool LowPowerGpu
        {
            get
            {
                string n = (SystemInfo.graphicsDeviceName ?? "").ToLowerInvariant();
                return n.Contains("intel") || n.Contains("uhd") || n.Contains("iris") || n.Contains("vega") && !n.Contains("rx ") ||
                       n.Contains("radeon(tm) graphics") || n.Contains("adreno") || n.Contains("mali") || SystemInfo.graphicsMemorySize > 0 && SystemInfo.graphicsMemorySize < 1500;
            }
        }
        /// <summary>Effects quality: -1 = automatic (Medium on integrated graphics, High otherwise), 0 = Low (one 1024 px
        /// shadow cascade to 45 m, no ambient occlusion), 1 = Medium (those shadows, half-resolution ambient occlusion),
        /// 2 = High (the render pipeline's own settings).</summary>
        public static int Effects = -1;
        public static int EffectiveEffects => Effects >= 0 ? Effects : LowPowerGpu ? 1 : 2;
        public static bool EffectsLow => EffectiveEffects < 2;
        private static readonly string[] EffectsNames = { "Low", "Medium", "High" };
        public static string EffectsName => Effects < 0 ? "Auto (" + EffectsNames[EffectiveEffects].ToLowerInvariant() + ")" : EffectsNames[Effects];
        public static float EffectiveRenderScale => RenderScale > 0f ? RenderScale : LowPowerGpu ? 0.75f : 1f;
        public static bool EffectiveAntiAliasing => AntiAliasing >= 0 ? AntiAliasing == 1 : !LowPowerGpu;

        // ---- Accessibility
        /// <summary>Text size for dialogue, HUD messages and captions (1 = default).</summary>
        public static float TextScale = 1f;
        /// <summary>Captions for key sounds ("[the music fades]") and a readable backing behind HUD messages.</summary>
        public static bool Captions = true;
        /// <summary>Colour-blind friendly Helix palette (Okabe-Ito colours) plus a shape symbol on each note key.</summary>
        public static bool ColorblindHelix;
        /// <summary>Camera shake: 0 = full, 1 = reduced, 2 = off.</summary>
        public static int ShakeMode;

        public const float MinSensitivity = 0.25f, MaxSensitivity = 3f;
        public const float MinTextScale = 0.8f, MaxTextScale = 1.6f;

        /// <summary>Multiplier for camera shake amounts (1 full, 0.3 reduced, 0 off).</summary>
        public static float ShakeMultiplier => ShakeMode == 2 ? 0f : ShakeMode == 1 ? 0.3f : 1f;
        public static string ShakeModeName => ShakeMode == 2 ? "Off" : ShakeMode == 1 ? "Reduced" : "Full";

        /// <summary>Rhythm assist: 0 = off, 1 = wide (timing windows x1.3), 2 = widest (x1.6).</summary>
        public static int RhythmAssist;
        public static double RhythmAssistScale => RhythmAssist == 2 ? 1.6 : RhythmAssist == 1 ? 1.3 : 1.0;
        public static string RhythmAssistName => RhythmAssist == 2 ? "Widest" : RhythmAssist == 1 ? "Wide" : "Off";

        /// <summary>The display colour of a Helix note, honouring the colour-blind option.</summary>
        public static Color HelixColor(GodsRhythm.Core.Music.Base b)
        {
            if (ColorblindHelix)
            {
                switch (b)
                {
                    case GodsRhythm.Core.Music.Base.A: return new Color(0.92f, 0.42f, 0.08f); // vermillion / orange
                    case GodsRhythm.Core.Music.Base.T: return new Color(0.96f, 0.90f, 0.30f); // yellow
                    case GodsRhythm.Core.Music.Base.C: return new Color(0.22f, 0.56f, 0.92f); // blue
                    default: return new Color(0.80f, 0.47f, 0.70f);                           // reddish purple
                }
            }
            var (r, g, bl) = GodsRhythm.Core.Music.Bases.Color(b);
            return new Color(r, g, bl);
        }

        /// <summary>Raised after <see cref="Apply"/>.</summary>
        public static event Action Changed;

        public static bool IsLoaded { get; private set; }

        // Defaults captured from the code the first time we apply, so the sliders scale rather than replace.
        private static float _baseMouse = -1f, _baseStick = -1f;
        private static GameAudio _audioCaptured;
        private static float _baseSfx, _baseNote, _baseVoice, _baseAmbient;

#if GR_URP
        private static readonly Dictionary<UniversalRenderPipelineAsset, float> OriginalShadow = new Dictionary<UniversalRenderPipelineAsset, float>();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            Load();
            Apply();
#if UNITY_EDITOR
            // Shadow distance lives on the render pipeline asset: put it back so play mode doesn't edit the project.
            Application.quitting -= RestoreAssets;
            Application.quitting += RestoreAssets;
#endif
        }

        public static void Load()
        {
            MasterVolume = PlayerPrefs.GetFloat(Prefix + "Master", 1f);
            MusicVolume = PlayerPrefs.GetFloat(Prefix + "Music", 0.8f);
            SfxVolume = PlayerPrefs.GetFloat(Prefix + "Sfx", 1f);
            LookSensitivity = PlayerPrefs.GetFloat(Prefix + "Look", 1f);
            InvertY = PlayerPrefs.GetInt(Prefix + "InvertY", 0) != 0;
            PadLayout = PlayerPrefs.GetInt(Prefix + "PadLayout", 0);
            QualityLevel = PlayerPrefs.GetInt(Prefix + "Quality", -1);
            VSync = PlayerPrefs.GetInt(Prefix + "VSync", 1) != 0;
            ShowFps = PlayerPrefs.GetInt(Prefix + "ShowFps", 0) != 0;
            RenderScale = PlayerPrefs.GetFloat(Prefix + "RenderScale", -1f);
            AntiAliasing = PlayerPrefs.GetInt(Prefix + "AA", -1);
            Effects = PlayerPrefs.GetInt(Prefix + "Effects", -1);
            TextScale = PlayerPrefs.GetFloat(Prefix + "TextScale", 1f);
            Captions = PlayerPrefs.GetInt(Prefix + "Captions", 1) != 0;
            ColorblindHelix = PlayerPrefs.GetInt(Prefix + "CvdHelix", 0) != 0;
            ShakeMode = PlayerPrefs.GetInt(Prefix + "Shake", 0);
            RhythmAssist = PlayerPrefs.GetInt(Prefix + "RhythmAssist", 0);
            Clamp();
            IsLoaded = true;
        }

        public static void Save()
        {
            Clamp();
            PlayerPrefs.SetFloat(Prefix + "Master", MasterVolume);
            PlayerPrefs.SetFloat(Prefix + "Music", MusicVolume);
            PlayerPrefs.SetFloat(Prefix + "Sfx", SfxVolume);
            PlayerPrefs.SetFloat(Prefix + "Look", LookSensitivity);
            PlayerPrefs.SetInt(Prefix + "InvertY", InvertY ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "PadLayout", PadLayout);
            PlayerPrefs.SetInt(Prefix + "Quality", QualityLevel);
            PlayerPrefs.SetInt(Prefix + "VSync", VSync ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "ShowFps", ShowFps ? 1 : 0);
            PlayerPrefs.SetFloat(Prefix + "RenderScale", RenderScale);
            PlayerPrefs.SetInt(Prefix + "AA", AntiAliasing);
            PlayerPrefs.SetInt(Prefix + "Effects", Effects);
            PlayerPrefs.SetFloat(Prefix + "TextScale", TextScale);
            PlayerPrefs.SetInt(Prefix + "Captions", Captions ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "CvdHelix", ColorblindHelix ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "Shake", ShakeMode);
            PlayerPrefs.SetInt(Prefix + "RhythmAssist", RhythmAssist);
            PlayerPrefs.Save();
        }

        /// <summary>Back to the defaults (not saved until <see cref="Save"/>).</summary>
        public static void ResetToDefaults()
        {
            MasterVolume = 1f; MusicVolume = 0.8f; SfxVolume = 1f;
            LookSensitivity = 1f; InvertY = false; PadLayout = 0;
            QualityLevel = -1; VSync = true; ShowFps = false;
            RenderScale = -1f; AntiAliasing = -1; Effects = -1;
        }

        /// <summary>Accessibility options back to the defaults (not saved until <see cref="Save"/>).</summary>
        public static void ResetAccessibility()
        {
            TextScale = 1f; Captions = true; ColorblindHelix = false; ShakeMode = 0; RhythmAssist = 0;
        }

        private static void Clamp()
        {
            MasterVolume = Mathf.Clamp01(MasterVolume);
            MusicVolume = Mathf.Clamp01(MusicVolume);
            SfxVolume = Mathf.Clamp01(SfxVolume);
            LookSensitivity = Mathf.Clamp(LookSensitivity, MinSensitivity, MaxSensitivity);
            TextScale = Mathf.Clamp(TextScale, MinTextScale, MaxTextScale);
            ShakeMode = Mathf.Clamp(ShakeMode, 0, 2);
            RhythmAssist = Mathf.Clamp(RhythmAssist, 0, 2);
            PadLayout = Mathf.Clamp(PadLayout, 0, 3);
            if (RenderScale > 0f) RenderScale = Mathf.Clamp(RenderScale, MinRenderScale, 1f);
            AntiAliasing = Mathf.Clamp(AntiAliasing, -1, 1);
            Effects = Mathf.Clamp(Effects, -1, 2);
            int n = QualitySettings.names != null ? QualitySettings.names.Length : 0;
            if (QualityLevel >= n) QualityLevel = n - 1;
            if (QualityLevel < -1) QualityLevel = -1;
        }

        /// <summary>The quality level shown in the menu (the project's current one until the player picks).</summary>
        public static int DisplayedQuality => QualityLevel >= 0 ? QualityLevel : QualitySettings.GetQualityLevel();

        /// <summary>Pushes every setting into the engine and the game's systems.</summary>
        public static void Apply()
        {
            Clamp();

            // Audio
            AudioListener.volume = MasterVolume;
            GameAudio.MusicVolume = MusicVolume; // the MusicDirector's bus (sfx are scaled per channel below)
            var a = GameAudio.Instance;
            if (a != null)
            {
                if (_audioCaptured != a)
                {
                    _audioCaptured = a;
                    _baseSfx = a.sfxVolume; _baseNote = a.noteVolume; _baseVoice = a.voiceVolume; _baseAmbient = a.ambientVolume;
                }
                a.sfxVolume = _baseSfx * SfxVolume;
                a.noteVolume = _baseNote * SfxVolume;
                a.voiceVolume = _baseVoice * SfxVolume;
                a.ambientVolume = _baseAmbient * MusicVolume;
            }

            // Look
            if (_baseMouse < 0f) { _baseMouse = GameInput.MouseSensitivity; _baseStick = GameInput.StickLookSpeed; }
            GameInput.MouseSensitivity = _baseMouse * LookSensitivity;
            GameInput.StickLookSpeed = _baseStick * Mathf.Lerp(1f, LookSensitivity, 0.6f); // sticks stay a bit calmer
            GameInput.InvertY = InvertY;

            // Rhythm
            GodsRhythm.Core.Music.BeatJudge.Assist = RhythmAssistScale;

            // Display
            if (QualityLevel >= 0 && QualityLevel != QualitySettings.GetQualityLevel())
                QualitySettings.SetQualityLevel(QualityLevel, true);
            if (QualityLevel >= 0) ApplyShadowDistance();
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            if (!VSync) Application.targetFrameRate = -1;
            ApplyResolution();

            Changed?.Invoke();
        }

        /// <summary>Shadow reach for the chosen preset: the lowest level 40 m, the highest 160 m.</summary>
        public static float ShadowDistanceFor(int level)
        {
            int n = Mathf.Max(1, QualitySettings.names.Length);
            float t = n <= 1 ? 1f : Mathf.Clamp01(level / (float)(n - 1));
            return Mathf.Lerp(40f, 160f, t);
        }

#if GR_URP
        private struct UrpOriginal { public float Scale, ShadowDist; public int Msaa, Cascades, ShadowRes; }
        private static readonly Dictionary<UniversalRenderPipelineAsset, UrpOriginal> OriginalRes = new Dictionary<UniversalRenderPipelineAsset, UrpOriginal>();
        private static readonly Dictionary<ScriptableRendererFeature, bool> OriginalFeatures = new Dictionary<ScriptableRendererFeature, bool>();
        private static readonly Dictionary<Bloom, (bool hq, BloomDownscaleMode down)> OriginalBloom = new Dictionary<Bloom, (bool, BloomDownscaleMode)>();
#endif

        /// <summary>Render scale, MSAA, shadows and SSAO live on the URP assets; the editor restores them on quit.</summary>
        private static void ApplyResolution()
        {
#if GR_URP
            var urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;
            if (!OriginalRes.ContainsKey(urp))
                OriginalRes[urp] = new UrpOriginal { Scale = urp.renderScale, Msaa = urp.msaaSampleCount, ShadowDist = urp.shadowDistance, Cascades = urp.shadowCascadeCount, ShadowRes = urp.mainLightShadowmapResolution };
            var o = OriginalRes[urp];
            urp.renderScale = EffectiveRenderScale;
            urp.msaaSampleCount = EffectiveAntiAliasing ? Mathf.Max(2, o.Msaa) : 1;

            bool low = EffectsLow;
            urp.shadowCascadeCount = low ? 1 : o.Cascades;
            urp.mainLightShadowmapResolution = low ? Mathf.Min(1024, o.ShadowRes) : o.ShadowRes;
            if (low) urp.shadowDistance = Mathf.Min(45f, urp.shadowDistance);
            else if (QualityLevel < 0) urp.shadowDistance = o.ShadowDist;

            // Screen-space ambient occlusion is a renderer feature: off on Low, cheap (half resolution, fewer samples,
            // lighter blur) on Medium, as authored on High.
            int fx = EffectiveEffects;
            // Bloom: plain filtering at quarter resolution on the lighter levels (high-quality filtering is costly on laptop GPUs).
            foreach (var v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                var prof = v.sharedProfile;
                if (prof == null || !prof.TryGet(out Bloom bloom)) continue;
                if (!OriginalBloom.ContainsKey(bloom)) OriginalBloom[bloom] = (bloom.highQualityFiltering.value, bloom.downscale.value);
                var ob = OriginalBloom[bloom];
                bloom.highQualityFiltering.value = fx < 2 ? false : ob.hq;
                bloom.downscale.value = fx < 2 ? BloomDownscaleMode.Quarter : ob.down;
            }
            // Grass: thinner and with fewer detailed blades on the lighter levels.
            GrassField.QualityDensity = fx == 0 ? 0.5f : fx == 1 ? 0.75f : 1f;
            GrassField.QualityDetail = fx == 2 ? 1f : 0.6f;
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            var list = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", flags)?.GetValue(urp) as ScriptableRendererData[];
            if (list != null)
                foreach (var data in list)
                {
                    if (data == null) continue;
                    foreach (var f in data.rendererFeatures)
                    {
                        if (f == null || f.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                        if (!OriginalFeatures.ContainsKey(f)) OriginalFeatures[f] = f.isActive;
                        f.SetActive(fx == 0 ? false : OriginalFeatures[f]);
                        SetAoCheap(f, fx == 1, flags);
                    }
                }
#endif
        }

#if GR_URP
        // The SSAO settings object is internal: reach its Downsample / Samples / BlurQuality fields by name, keeping the originals.
        private static readonly Dictionary<object, (object down, object samples, object blur)> OriginalAo = new Dictionary<object, (object, object, object)>();

        private static void SetAoCheap(ScriptableRendererFeature f, bool cheap, System.Reflection.BindingFlags flags)
        {
            try
            {
                var settings = f.GetType().GetField("m_Settings", flags)?.GetValue(f);
                if (settings == null) return;
                var t = settings.GetType();
                var down = t.GetField("Downsample", flags);
                var samples = t.GetField("Samples", flags);
                var blur = t.GetField("BlurQuality", flags);
                if (!OriginalAo.ContainsKey(f)) OriginalAo[f] = (down?.GetValue(settings), samples?.GetValue(settings), blur?.GetValue(settings));
                var o = OriginalAo[f];
                if (down != null) down.SetValue(settings, cheap ? (object)true : o.down);
                // Enum order in URP: Samples High, Medium, Low. Medium samples at half resolution, with the authored
                // blur kept: the low sample count speckled the grass and signposts.
                if (samples != null && samples.FieldType.IsEnum) samples.SetValue(settings, cheap ? System.Enum.ToObject(samples.FieldType, 1) : o.samples);
                if (blur != null) blur.SetValue(settings, o.blur);
            }
            catch (Exception e) { Debug.LogWarning("[God's Rhythm] Could not adjust ambient occlusion quality: " + e.Message); }
        }
#endif

        private static void ApplyShadowDistance()
        {
            float d = ShadowDistanceFor(QualityLevel);
            QualitySettings.shadowDistance = d; // built-in pipeline path
#if GR_URP
            var urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                if (!OriginalShadow.ContainsKey(urp)) OriginalShadow[urp] = urp.shadowDistance;
                urp.shadowDistance = d;
            }
#endif
        }

#if UNITY_EDITOR
        private static void RestoreAssets()
        {
#if GR_URP
            foreach (var kv in OriginalShadow)
                if (kv.Key != null) kv.Key.shadowDistance = kv.Value;
            OriginalShadow.Clear();
            foreach (var kv in OriginalRes)
                if (kv.Key != null)
                {
                    kv.Key.renderScale = kv.Value.Scale; kv.Key.msaaSampleCount = kv.Value.Msaa;
                    kv.Key.shadowCascadeCount = kv.Value.Cascades; kv.Key.mainLightShadowmapResolution = kv.Value.ShadowRes;
                    kv.Key.shadowDistance = kv.Value.ShadowDist;
                }
            OriginalRes.Clear();
            foreach (var kv in OriginalFeatures)
                if (kv.Key != null) { kv.Key.SetActive(kv.Value); SetAoCheap(kv.Key, false, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public); }
            OriginalFeatures.Clear();
            OriginalAo.Clear();
            GrassField.QualityDensity = 1f;
            GrassField.QualityDetail = 1f;
            foreach (var kv in OriginalBloom)
                if (kv.Key != null) { kv.Key.highQualityFiltering.value = kv.Value.hq; kv.Key.downscale.value = kv.Value.down; }
            OriginalBloom.Clear();
#endif
            _audioCaptured = null;
        }
#endif

        /// <summary>The name of a quality level, safe for any index.</summary>
        public static string QualityName(int level)
        {
            var names = QualitySettings.names;
            if (names == null || names.Length == 0) return "Default";
            return names[Mathf.Clamp(level, 0, names.Length - 1)];
        }
    }
}
