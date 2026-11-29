using GodsRhythm.Game;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Time of day and weather: a day/night cycle driving the sun (moon at night), sky, ambient, fog,
    // ocean tints and grading; and passing rain squalls with wind, ripples and lightning.
    public static partial class PrototypeSceneBuilder
    {
        static partial void BuildAtmosphere(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            var day = systems.AddComponent<DayNightCycle>();
            day.sun = RenderSettings.sun;
            day.skyMaterial = RenderSettings.skybox != null ? RenderSettings.skybox : m.Sky;
            day.dayLengthMinutes = 60f; // a full day is an hour of play: long mornings, long nights
            day.startHour = 9.5f;   // mid-morning: close to the builder's original sun angle
            day.noonElevation = 62f;
            day.orbitYaw = 0f;      // rises east, high in the south (over the village) at noon, sets west
            day.minLightElevation = 12f;
            day.moonLightColor = new Color(0.58f, 0.70f, 1f);
            day.moonIntensity = 0.95f;
            day.moonShadowStrength = 0.55f;
            day.windowGlow = new Color(1.7f, 1.05f, 0.45f);
            day.lanternBoost = 2.6f;
            day.maxLanternLights = 12;
            day.lanternLightIntensity = 2.2f;
            day.lanternLightRange = 8f;

            var weather = systems.AddComponent<Weather>();
            weather.glowMaterial = m.Glow;
            weather.hoursBetweenSqualls = new Vector2(3f, 7f);
            weather.squallSeconds = new Vector2(60f, 180f);
            weather.rampSeconds = 18f;
            weather.stormWind = 1f;
            weather.stormCloudShadow = 0.8f;
            weather.rainRate = 1500f;
            weather.rainRadius = 20f;
            weather.fallSpeed = 18f;
            weather.splashRate = 70f;
            weather.splashRadius = 14f;
            weather.lightning = true;
            weather.lightningInterval = new Vector2(7f, 22f);
            weather.thunderVolume = 0.4f;
        }
    }
}
