using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A silence jelly: a dusky, colourless jellyfish that drifts through the Drowned Choir, pulsing slowly.
    /// Touching one stings Asa a little (a quarter heart) and pushes her back. A Helix song played close by
    /// wakes its colour: it blooms into the Helix hues, stops stinging, and drifts gently up and away.
    ///
    /// Parts (assigned by the builder): <see cref="body"/> (the bell and tentacles, squashed for the pulse;
    /// the tentacles sway through the toon wind by vertex alpha), <see cref="tinted"/> renderers (runtime
    /// copies: toon _Saturation and _EmissionColor) and an optional additive <see cref="halo"/>.
    /// Purely a hazard: no collider, not saved.
    /// </summary>
    public sealed class SilenceJelly : MonoBehaviour
    {
        private static readonly int SaturationId = Shader.PropertyToID("_Saturation");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int GlowColorId = Shader.PropertyToID("_Color");

        [Header("Parts (assigned by the builder)")]
        public Transform body;
        public Renderer[] tinted = new Renderer[0];
        public Renderer halo;

        [Header("Drift")]
        public float driftRadius = 4f;
        public float driftHeight = 2f;
        public float driftSpeed = 0.22f;
        public float pulseRate = 1.6f;

        [Header("Sting")]
        [Tooltip("Distance (m, from Asa's chest to the jelly centre) that counts as a touch.")]
        public float touchRadius = 1.4f;
        [Range(1, 8)] public int damageQuarters = 1;
        public float pushSpeed = 7f;
        public float stingCooldown = 1.4f;

        [Header("Song")]
        [Tooltip("A Helix song within this distance calms the jelly for good.")]
        public float calmRadius = 7f;
        public Color silenceColour = new Color(0.36f, 0.3f, 0.55f);

        public bool Calmed { get; private set; }

        private Vector3 _home;
        private float _ph1, _ph2, _ph3;
        private float _nextSting;
        private float _colour;          // 0 silent .. 1 bloomed
        private float _rise;            // metres risen after calming
        private Color _bloom;
        private Material[] _mats;
        private Material _haloMat;
        private Vector3 _bodyScale = Vector3.one;

        private void Awake()
        {
            _home = transform.position;
            _ph1 = Random.Range(0f, 10f); _ph2 = Random.Range(0f, 10f); _ph3 = Random.Range(0f, 10f);
            if (body != null) _bodyScale = body.localScale;

            var list = new System.Collections.Generic.List<Material>();
            if (tinted != null)
                foreach (var r in tinted)
                {
                    if (r == null) continue;
                    var shared = r.sharedMaterials;
                    for (int i = 0; i < shared.Length; i++)
                    {
                        if (shared[i] == null) continue;
                        shared[i] = new Material(shared[i]) { name = shared[i].name + " (jelly runtime)" };
                        list.Add(shared[i]);
                    }
                    r.sharedMaterials = shared;
                }
            _mats = list.ToArray();
            if (halo != null && halo.sharedMaterial != null)
            {
                _haloMat = new Material(halo.sharedMaterial) { name = "Silence Jelly Halo (runtime)" };
                halo.sharedMaterial = _haloMat;
            }
            var pal = GameFX.HelixPalette();
            _bloom = pal != null && pal.Length > 0 ? pal[Random.Range(0, pal.Length)] : new Color(0.5f, 0.9f, 1f);
            ApplyLook();
        }

        private void OnEnable() { GameSession.SongPlayed += OnSongPlayed; }
        private void OnDisable() { GameSession.SongPlayed -= OnSongPlayed; }

        private void OnDestroy()
        {
            if (_mats != null) foreach (var m in _mats) if (m != null) Destroy(m);
            if (_haloMat != null) Destroy(_haloMat);
        }

        private void OnSongPlayed(Song song, Vector3 where, Vector3 facing)
        {
            if (Calmed || !isActiveAndEnabled) return;
            if ((where - transform.position).sqrMagnitude > calmRadius * calmRadius) return;
            Calmed = true;
            GameAudio.Play(GameAudio.Sfx.HuskFreed, transform.position, 0.6f, 1.4f);
            GameFX.ColourBurst(transform.position, GameFX.HelixPalette(), 20);
            GameFX.Notes(transform.position, _bloom, 10);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            // Drift on a slow, wandering loop; the pulse pushes it along in little surges.
            float pulse = Mathf.Sin(t * pulseRate * Mathf.PI * 2f * 0.5f + _ph3);
            float surge = 1f + 0.35f * Mathf.Max(0f, pulse);
            float s = driftSpeed * surge;
            Vector3 p = _home + new Vector3(
                Mathf.Sin(t * s + _ph1) * driftRadius,
                Mathf.Sin(t * s * 0.7f + _ph2) * driftHeight,
                Mathf.Cos(t * s * 0.83f + _ph1 * 1.3f) * driftRadius);
            if (Calmed)
            {
                _colour = Mathf.MoveTowards(_colour, 1f, dt * 0.6f);
                _rise = Mathf.MoveTowards(_rise, 6f, dt * 0.35f);
                p += Vector3.up * _rise;
            }
            // Never break the surface.
            float sea = OceanSystem.Instance != null ? OceanSystem.Instance.seaLevel : 0f;
            if (p.y > sea - 2.5f) p.y = sea - 2.5f;
            transform.position = p;
            transform.rotation = Quaternion.Euler(Mathf.Sin(t * 0.4f + _ph2) * 8f, t * 6f + _ph1 * 30f, Mathf.Cos(t * 0.33f + _ph1) * 8f);

            // The bell squeezes and relaxes.
            if (body != null)
            {
                float sq = 0.5f + 0.5f * pulse;
                body.localScale = new Vector3(_bodyScale.x * (1f - 0.12f * sq), _bodyScale.y * (1f + 0.14f * sq), _bodyScale.z * (1f - 0.12f * sq));
            }
            ApplyLook();

            if (Calmed) return;
            var pc = PlayerController.Instance;
            if (pc == null || pc.IsOnBoat || !UnderwaterZone.DiverActive || t < _nextSting) return;
            Vector3 chest = pc.transform.position + Vector3.up * 0.9f;
            Vector3 d = chest - transform.position;
            if (d.sqrMagnitude > touchRadius * touchRadius) return;

            _nextSting = t + stingCooldown;
            Vector3 away = d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.up;
            pc.TakeDamage(damageQuarters, transform.position);
            if (UnderwaterZone.Instance != null) UnderwaterZone.Instance.Push(away * pushSpeed);
            GameFX.Sparks(transform.position + away * 0.6f, transform.position, silenceColour, 14, 3f);
            GameAudio.Play(GameAudio.Sfx.WispOrb, transform.position, 0.7f, 0.7f);
        }

        private void ApplyLook()
        {
            float k = Mathf.SmoothStep(0f, 1f, _colour);
            if (_mats != null)
                for (int i = 0; i < _mats.Length; i++)
                {
                    var m = _mats[i];
                    if (m == null) continue;
                    if (m.HasProperty(SaturationId)) m.SetFloat(SaturationId, Mathf.Lerp(0.15f, 1.2f, k));
                    if (m.HasProperty(EmissionId)) m.SetColor(EmissionId, Color.Lerp(silenceColour * 0.25f, _bloom * 0.9f, k));
                }
            if (_haloMat != null && _haloMat.HasProperty(GlowColorId))
                _haloMat.SetColor(GlowColorId, Color.Lerp(silenceColour, _bloom, k));
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.6f, 0.5f, 0.9f, 0.5f);
            Vector3 c = Application.isPlaying ? _home : transform.position;
            Gizmos.DrawWireSphere(c, driftRadius);
            Gizmos.color = new Color(1f, 0.3f, 0.4f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, touchRadius);
        }
    }
}
