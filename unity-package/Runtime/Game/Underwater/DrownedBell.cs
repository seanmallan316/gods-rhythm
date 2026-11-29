using System;
using System.Collections;
using System.Collections.Generic;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// One of the three drowned bells of the Drowned Choir (the sunken temple under the Moralith's waters).
    /// Each lies half sunk in the sand under a stone frame, grey and silent: the silence took its voice. Play
    /// any Helix song within <see cref="ringRadius"/> and it wakes: it rings (a deep tolling note), its bronze
    /// and verdigris colour flood back, and it lifts out of the sand to hang in its frame, swaying and glowing.
    /// When all bells are rung, <see cref="UnderwaterZone"/> rolls the sanctum door open.
    ///
    /// Parts (assigned by the builder): <see cref="bell"/> (the swinging, rising model; its rest pose is the
    /// sunken pose), <see cref="tinted"/> renderers (runtime material copies: toon _Saturation 0 → 1 and an
    /// _EmissionColor glow), an optional <see cref="halo"/> (additive glow shown once rung) and
    /// <see cref="bellLight"/>. The ring state is saved through <see cref="WorldFlags"/> ("drownedbell:&lt;id&gt;").
    /// </summary>
    public sealed class DrownedBell : MonoBehaviour, IWorldFlag
    {
        private static readonly List<DrownedBell> AllBells = new List<DrownedBell>();
        private static readonly int SaturationId = Shader.PropertyToID("_Saturation");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        /// <summary>Every enabled bell in the scene.</summary>
        public static IReadOnlyList<DrownedBell> All => AllBells;

        /// <summary>Raised when a bell rings: (bell, fromSave). fromSave is true when a save restored it (no effects).</summary>
        public static event Action<DrownedBell, bool> Rang;

        /// <summary>How many bells have been rung.</summary>
        public static int RungCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < AllBells.Count; i++) if (AllBells[i] != null && AllBells[i].Rung) n++;
                return n;
            }
        }

        [Tooltip("Save id (unique). Empty = the GameObject name.")]
        public string bellId = "";
        [Tooltip("A Helix song played within this distance (m, from Asa) rings the bell.")]
        public float ringRadius = 6f;
        [Tooltip("Fundamental of the bell's tolling note (Hz).")]
        public float pitchHz = 196f;
        public Color glowColour = new Color(0.45f, 0.95f, 0.9f);

        [Header("Parts (assigned by the builder)")]
        [Tooltip("The bell model: its rest pose is the sunken, tilted pose; it lifts by riseOffset and straightens.")]
        public Transform bell;
        [Tooltip("Local offset the bell rises by when it wakes.")]
        public Vector3 riseOffset = new Vector3(0f, 2.2f, 0f);
        [Tooltip("Renderers whose colour returns (toon _Saturation) and glow when rung.")]
        public Renderer[] tinted = new Renderer[0];
        [Tooltip("Additive glow shown once the bell has rung (optional).")]
        public Transform halo;
        public Light bellLight;
        public float lightIntensity = 2.2f;

        public bool Rung { get; private set; }
        public bool Busy { get; private set; }

        public string FlagId => "drownedbell:" + (string.IsNullOrEmpty(bellId) ? name : bellId);
        public bool FlagSet => Rung;

        private Material[] _mats;
        private Vector3 _restPos;
        private Quaternion _restRot;
        private Vector3 _haloScale = Vector3.one;
        private float _colour;        // 0 grey .. 1 full colour
        private float _lift;          // 0 sunk .. 1 hanging
        private float _swing;         // swing amplitude (deg), decays
        private float _glow;          // emission pulse
        private float _nextToll;
        private bool _hinted;
        private AudioSource _audio;
        private AudioClip _clip;

        // ------------------------------------------------------------ setup

        private void Awake()
        {
            if (bell != null) { _restPos = bell.localPosition; _restRot = bell.localRotation; }
            if (halo != null) { _haloScale = halo.localScale; halo.gameObject.SetActive(false); }
            if (bellLight != null) { bellLight.intensity = 0f; bellLight.enabled = false; }

            // Runtime copies, so each bell colours in on its own.
            var list = new List<Material>();
            if (tinted != null)
                foreach (var r in tinted)
                {
                    if (r == null) continue;
                    var shared = r.sharedMaterials;
                    for (int i = 0; i < shared.Length; i++)
                    {
                        if (shared[i] == null) continue;
                        var copy = new Material(shared[i]) { name = shared[i].name + " (bell runtime)" };
                        shared[i] = copy;
                        list.Add(copy);
                    }
                    r.sharedMaterials = shared;
                }
            _mats = list.ToArray();

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 1f;
            _audio.rolloffMode = AudioRolloffMode.Linear;
            _audio.minDistance = 8f;
            _audio.maxDistance = 90f;
            _audio.dopplerLevel = 0f;
            _clip = GameAudio.MakeBell(Mathf.Max(40f, pitchHz), 6f, "Drowned Bell " + name);

            ApplyLook(0f);
        }

        private void OnEnable()
        {
            if (!AllBells.Contains(this)) AllBells.Add(this);
            WorldFlags.Register(this);
            GameSession.SongPlayed += OnSongPlayed;
        }

        private void OnDisable()
        {
            AllBells.Remove(this);
            WorldFlags.Unregister(this);
            GameSession.SongPlayed -= OnSongPlayed;
        }

        private void OnDestroy()
        {
            if (_mats != null) foreach (var m in _mats) if (m != null) Destroy(m);
            if (_clip != null) Destroy(_clip);
        }

        // ------------------------------------------------------------ save

        public void RestoreFlag()
        {
            if (Rung) return;
            StopAllCoroutines();
            Busy = false;
            Rung = true;
            _colour = 1f;
            _lift = 1f;
            _swing = 0f;
            ShowRungParts(1f);
            Rang?.Invoke(this, true);
        }

        // ------------------------------------------------------------ behaviour

        private void OnSongPlayed(Song song, Vector3 where, Vector3 facing)
        {
            if (Rung || Busy || !isActiveAndEnabled) return;
            if ((where - BellCentre).sqrMagnitude > ringRadius * ringRadius) return;
            StartCoroutine(RingRoutine());
        }

        private Vector3 BellCentre => bell != null ? bell.position : transform.position;

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            // A one-time hint when Asa first swims up to a silent bell.
            if (!Rung && !_hinted)
            {
                var pc = PlayerController.Instance;
                if (pc != null && (pc.transform.position - BellCentre).sqrMagnitude < 9f * 9f && UnderwaterZone.DiverActive)
                {
                    _hinted = true;
                    HUD.ShowMessage("A drowned bell, grey and silent. Perhaps a song could wake it.", 3f);
                }
            }

            if (bell != null)
            {
                // Sunk: a slow, heavy rock in the current. Rung: it hangs and swings, settling to a gentle sway.
                _swing = Mathf.MoveTowards(_swing, Rung ? 3f : 0f, dt * 2.2f);
                float sway = Rung ? Mathf.Sin(t * 1.7f) * _swing : Mathf.Sin(t * 0.6f) * 0.8f;
                Quaternion hang = Quaternion.Slerp(_restRot, Quaternion.identity, Mathf.SmoothStep(0f, 1f, _lift));
                bell.localRotation = hang * Quaternion.Euler(sway, 0f, sway * 0.4f);
                bell.localPosition = _restPos + riseOffset * Mathf.SmoothStep(0f, 1f, _lift);
            }

            if (Rung && !Busy)
            {
                _glow = Mathf.MoveTowards(_glow, 0.35f + 0.15f * Mathf.Sin(t * 1.3f), dt);
                ApplyLook(_colour);
                if (halo != null) halo.localScale = _haloScale * (1f + 0.06f * Mathf.Sin(t * 2f));
                if (bellLight != null) bellLight.intensity = lightIntensity * (0.55f + 0.15f * Mathf.Sin(t * 1.3f));

                // Now and then it tolls softly by itself while Asa is near.
                if (t >= _nextToll)
                {
                    _nextToll = t + UnityEngine.Random.Range(9f, 15f);
                    var pc = PlayerController.Instance;
                    if (pc != null && (pc.transform.position - BellCentre).sqrMagnitude < 45f * 45f) Toll(0.35f);
                }
            }
        }

        private IEnumerator RingRoutine()
        {
            Busy = true;
            Rung = true; // set at once: a save mid-animation keeps the bell rung
            Vector3 at = BellCentre;

            // The first stroke: the bell shudders in the sand and its voice comes back.
            Toll(1f);
            _swing = 14f;
            _glow = 1.4f;
            GameFX.Ring(at, glowColour, 7f, 64, 0.35f);
            GameFX.Sparks(at, at - Vector3.up, glowColour, 24, 4f);
            ThirdPersonCamera.Instance?.Shake(0.12f);
            Rumble.Play(0.25f, 0.5f, 0.35f);
            ShowRungParts(0f);

            // It rises out of the sand into its frame while its colour floods back.
            const float duration = 3.2f;
            for (float u = 0f; u < duration; u += Time.deltaTime)
            {
                float k = u / duration;
                _lift = k;
                _colour = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.3f));
                _glow = Mathf.Lerp(1.4f, 0.5f, k);
                ApplyLook(_colour);
                ShowRungParts(k);
                yield return null;
            }
            _lift = 1f;
            _colour = 1f;
            ShowRungParts(1f);

            // The second stroke, with a burst of colour.
            Toll(0.85f);
            _swing = 9f;
            GameFX.ColourBurst(BellCentre, GameFX.HelixPalette(), 30);
            GameFX.Notes(BellCentre, glowColour, 12);

            int n = RungCount, total = Mathf.Max(AllBells.Count, 1);
            HUD.ShowMessage(n >= total
                ? "The last drowned bell sings again! Far below, something great begins to move..."
                : $"A drowned bell rings again! ({n} / {total})", 3.5f);
            Busy = false;
            Rang?.Invoke(this, false);
        }

        /// <summary>One stroke of the bell's note (volume 0..1).</summary>
        public void Toll(float volume)
        {
            if (_audio == null || _clip == null) return;
            _audio.pitch = UnityEngine.Random.Range(0.985f, 1.015f);
            _audio.PlayOneShot(_clip, Mathf.Clamp01(volume) * GameAudio.SfxVolume);
            _glow = Mathf.Max(_glow, 0.9f * volume);
        }

        private void ShowRungParts(float k)
        {
            if (halo != null)
            {
                if (!halo.gameObject.activeSelf) halo.gameObject.SetActive(true);
                halo.localScale = _haloScale * Mathf.SmoothStep(0f, 1f, k);
            }
            if (bellLight != null)
            {
                bellLight.enabled = true;
                bellLight.color = glowColour;
                bellLight.intensity = lightIntensity * Mathf.Lerp(1.4f, 0.6f, k);
            }
        }

        private void ApplyLook(float colour)
        {
            if (_mats == null) return;
            Color e = glowColour * (_glow * 0.6f);
            for (int i = 0; i < _mats.Length; i++)
            {
                var m = _mats[i];
                if (m == null) continue;
                if (m.HasProperty(SaturationId)) m.SetFloat(SaturationId, Mathf.Lerp(0.04f, 1f, colour));
                if (m.HasProperty(EmissionId)) m.SetColor(EmissionId, e);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.45f, 0.95f, 0.9f, 0.5f);
            Gizmos.DrawWireSphere(bell != null ? bell.position : transform.position, ringRadius);
        }
    }
}
