using System.Collections;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A husk camp: a driftwood tent, a cold campfire and a grey totem, guarded by a few husks that idle
    /// around it. When every member is freed the totem bursts into colour, the fire lights, a little
    /// chest pops open with a reward and the HUD says so.
    ///
    /// Saving: the camp's cleared state is derived from its members, which <see cref="SaveSystem"/> already
    /// saves by name (freed enemies). After the save has loaded, a camp whose members are all freed is set
    /// cleared silently (no reward again). <see cref="SetClearedImmediate"/> is public and also answers
    /// SendMessage("SetClearedImmediate"), in case the save ever records camps directly.
    /// </summary>
    public sealed class HuskCamp : MonoBehaviour
    {
        [Tooltip("Unique id (for saves and debugging).")]
        public string campId = "camp";
        public SilentHusk[] members = new SilentHusk[0];

        [Header("Props")]
        [Tooltip("The totem: bursts into colour when the camp is cleared.")]
        public Transform totem;
        [Tooltip("Renderers drawn grey until the camp is cleared (totem, fire logs, tent cloth).")]
        public Renderer[] greyRenderers = new Renderer[0];
        [Tooltip("Where the flames sit (centre of the fire pit).")]
        public Transform fire;
        [Tooltip("Additive glow material (HelixGlow) for the flame particles.")]
        public Material flameMaterial;
        [Tooltip("Chest lid (hinged at its back edge): swings open with the reward.")]
        public Transform chestLid;
        [Tooltip("Where the reward pops out.")]
        public Transform rewardPoint;
        public int rewardShards = 3;
        public int rewardHearts = 2;
        [TextArea] public string clearedMessage = "The camp's song returns! Its fire burns bright again.";

        public bool Cleared { get; private set; }

        private bool _primed;
        private int _framesWaited;
        private float _allFreedAt = -1f;
        private MaterialPropertyBlock _mpb;
        private ParticleSystem _flames;
        private ParticleSystem _embers;
        private Light _light;
        private float _lightBase = 1.6f;
        private Quaternion _lidClosed = Quaternion.identity;
        private static readonly int SatId = Shader.PropertyToID("_Saturation");

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (chestLid != null) _lidClosed = chestLid.localRotation;
            SetSaturation(0.05f);
        }

        private void Update()
        {
            if (Cleared)
            {
                FlickerLight();
                return;
            }
            if (!_primed)
            {
                // Wait for the save to be applied, so husks freed in an earlier session don't replay the reward.
                _framesWaited++;
                bool waiting = SaveSystem.Instance != null && SaveSystem.Instance.isActiveAndEnabled ? !SaveSystem.Loaded && _framesWaited < 300 : _framesWaited < 3;
                if (waiting) return;
                _primed = true;
                if (AllFreed()) { SetClearedImmediate(); return; }
            }
            if (!AllFreed()) { _allFreedAt = -1f; return; }
            // Let the last husk's own colour return finish first.
            if (_allFreedAt < 0f) _allFreedAt = Time.time;
            if (Time.time - _allFreedAt >= 1.6f) StartCoroutine(Celebrate());
        }

        private bool AllFreed()
        {
            int count = 0;
            foreach (var h in members)
            {
                if (h == null) continue;
                count++;
                if (h.Current != SilentHusk.State.Freed) return false;
            }
            return count > 0;
        }

        /// <summary>Cleared state from a save: lit fire, coloured totem, open chest, no rewards or fanfare.</summary>
        public void SetClearedImmediate()
        {
            if (Cleared) return;
            Cleared = true;
            SetSaturation(1.15f);
            if (chestLid != null) chestLid.localRotation = _lidClosed * Quaternion.Euler(-105f, 0f, 0f);
            LightFire();
        }

        private IEnumerator Celebrate()
        {
            Cleared = true;
            Vector3 top = totem != null ? totem.position + Vector3.up * 2f : transform.position + Vector3.up * 2f;
            GameAudio.Play(GameAudio.Sfx.Restore, top, 1f, 0.9f);
            GameAudio.Play(GameAudio.Sfx.SongLearned, transform.position, 0.8f);
            ThirdPersonCamera.Instance?.Shake(0.12f);
            HUD.ShowMessage(clearedMessage, 3f);
            var zone = SongZone.At(transform.position);
            if (zone != null) zone.Place.RestoreBy(0.08f);

            // The totem bursts into colour from the top down.
            Vector3 totemScale = totem != null ? totem.localScale : Vector3.one;
            for (int i = 0; i < 3; i++)
            {
                GameFX.ColourBurst(top - Vector3.up * (i * 0.6f), GameFX.HelixPalette(), 36);
                GameFX.Ring(transform.position, new Color(1f, 0.9f, 0.7f), 5f + i * 2f, 48);
            }
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                float u = t / 1.2f;
                SetSaturation(Mathf.Lerp(0.05f, 1.15f, u));
                if (totem != null) totem.localScale = totemScale * (1f + 0.18f * Mathf.Sin(u * Mathf.PI));
                yield return null;
            }
            SetSaturation(1.15f);
            if (totem != null) totem.localScale = totemScale;

            // The cold fire catches.
            if (fire != null)
            {
                GameFX.Sparks(fire.position + Vector3.up * 0.2f, fire.position - Vector3.up, new Color(1f, 0.6f, 0.2f), 24, 4f);
                GameAudio.Play(GameAudio.Sfx.Bonk, fire.position, 0.4f, 1.6f);
            }
            LightFire();
            yield return new WaitForSeconds(0.5f);

            // The chest pops open with the camp's reward.
            if (chestLid != null)
            {
                Quaternion open = _lidClosed * Quaternion.Euler(-105f, 0f, 0f);
                for (float t = 0f; t < 0.35f; t += Time.deltaTime)
                {
                    chestLid.localRotation = Quaternion.Slerp(_lidClosed, open, Mathf.SmoothStep(0f, 1f, t / 0.35f));
                    yield return null;
                }
                chestLid.localRotation = open;
            }
            Vector3 drop = rewardPoint != null ? rewardPoint.position : transform.position + Vector3.up;
            GameAudio.Play(GameAudio.Sfx.SongLearned, drop, 0.6f, 1.3f);
            GameFX.Notes(drop, new Color(1f, 0.85f, 0.4f), 16);
            Pickup.SpawnBurst(drop, PickupKind.SongShard, Mathf.Max(0, rewardShards));
            Pickup.SpawnBurst(drop, PickupKind.Heart, Mathf.Max(0, rewardHearts));
        }

        private void LightFire()
        {
            if (fire == null || _flames != null) return;
            Material dot = MakeFlameMaterial();
            if (dot != null)
            {
                _flames = MakeFlames("Flames", dot, 26f, 0.45f, 0.85f, 0.7f, 1.4f, 0.35f, 0.65f, 0.22f,
                    new Color(1f, 0.85f, 0.35f), new Color(1f, 0.35f, 0.08f));
                _embers = MakeFlames("Embers", dot, 5f, 1.2f, 2f, 1.2f, 2.2f, 0.05f, 0.1f, 0.3f,
                    new Color(1f, 0.7f, 0.3f), new Color(1f, 0.3f, 0.05f));
            }
            var lgo = new GameObject("Fire Light");
            lgo.transform.SetParent(fire, false);
            lgo.transform.localPosition = Vector3.up * 0.6f;
            _light = lgo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.62f, 0.3f);
            _light.range = 7f;
            _light.intensity = _lightBase;
            _light.shadows = LightShadows.None;
        }

        private void FlickerLight()
        {
            if (_light == null) return;
            float n = Mathf.PerlinNoise(Time.time * 7f, 0.3f);
            _light.intensity = _lightBase * (0.75f + 0.5f * n);
        }

        private Material MakeFlameMaterial()
        {
            if (flameMaterial == null) return null;
            var mat = new Material(flameMaterial) { name = "Camp Flame" };
            var tex = SoftDot(64);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_FresnelStrength")) mat.SetFloat("_FresnelStrength", 0f);
            if (mat.HasProperty("_PulseAmount")) mat.SetFloat("_PulseAmount", 0f);
            return mat;
        }

        private ParticleSystem MakeFlames(string name, Material mat, float rate, float life0, float life1, float speed0, float speed1,
            float size0, float size1, float radius, Color hot, Color cool)
        {
            var go = new GameObject(name);
            go.transform.SetParent(fire, false);
            go.transform.localPosition = Vector3.up * 0.1f;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // the cone shape emits along local +Z: point it up
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life0, life1);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed0, speed1);
            main.startSize = new ParticleSystem.MinMaxCurve(size0, size1);
            main.startColor = new ParticleSystem.MinMaxGradient(hot, cool);
            main.gravityModifier = -0.05f;
            main.maxParticles = 120;
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.radius = radius;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.6f, 0.3f), 0.5f), new GradientColorKey(new Color(0.8f, 0.2f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 1.2f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>A round, soft-edged dot so additive billboards aren't hard squares.</summary>
        private static Texture2D SoftDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Camp Flame Dot", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private void SetSaturation(float s)
        {
            foreach (var r in greyRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(SatId, s);
                r.SetPropertyBlock(_mpb);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.6f);
            foreach (var h in members)
                if (h != null) Gizmos.DrawLine(transform.position + Vector3.up, h.transform.position + Vector3.up);
        }
    }
}
