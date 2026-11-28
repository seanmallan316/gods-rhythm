// Minimal signatures of URP / SRP Core used by God's Rhythm, for compile checks only.
using System.Collections.Generic;
namespace UnityEngine.Rendering
{
    public class VolumeParameter<T> { public T value; public bool overrideState; public virtual void Override(T x) { } }
    public class FloatParameter : VolumeParameter<float> { }
    public class MinFloatParameter : FloatParameter { }
    public class ClampedFloatParameter : FloatParameter { }
    public class VolumeComponent : ScriptableObject { public bool active = true; }
    public class VolumeProfile : ScriptableObject
    {
        public List<VolumeComponent> components = new List<VolumeComponent>();
        public T Add<T>(bool overrides = false) where T : VolumeComponent => null;
    }
    public class Volume : MonoBehaviour { public bool isGlobal; public VolumeProfile sharedProfile; public VolumeProfile profile; public float weight; public float priority; }
}
namespace UnityEngine.Rendering.Universal
{
    public enum TonemappingMode { None, Neutral, ACES }
    public enum AntialiasingMode { None, FastApproximateAntialiasing, SubpixelMorphologicalAntiAliasing, TemporalAntiAliasing }
    public sealed class TonemappingModeParameter : VolumeParameter<TonemappingMode> { }
    public sealed class Bloom : VolumeComponent { public MinFloatParameter threshold, intensity; public ClampedFloatParameter scatter; }
    public sealed class Tonemapping : VolumeComponent { public TonemappingModeParameter mode; }
    public sealed class ColorAdjustments : VolumeComponent { public ClampedFloatParameter saturation, contrast; public FloatParameter postExposure; }
    public sealed class Vignette : VolumeComponent { public ClampedFloatParameter intensity, smoothness; }
    public class UniversalAdditionalCameraData : MonoBehaviour { public bool renderPostProcessing; public bool requiresDepthTexture; public AntialiasingMode antialiasing; }
    public static class CameraExtensions { public static UniversalAdditionalCameraData GetUniversalAdditionalCameraData(this Camera camera) => null; }
}
