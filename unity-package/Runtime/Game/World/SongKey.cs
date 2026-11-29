using System;
using System.Collections;
using System.Collections.Generic;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// One of the four Song Keys (docs/concept-art/props/song_keys_*): an ornate bronze key with a glowing
    /// crystal shaft in its note's colour. It floats, bobs, spins and glows until Asa touches it, then flies
    /// to him with a fanfare. A key can stay hidden until its place is restored: a solved shrine puzzle,
    /// the Grey Warden freed, or the Hush Fortress song jar opened (any reference left empty is ignored).
    /// Collected state is saved through <see cref="WorldFlags"/> ("songkey:&lt;id&gt;").
    ///
    /// Renderer layout (built by the editor from <see cref="HelixMesh.SongKey"/>): material 0 bronze,
    /// material 1 crystal glow (tinted with the note colour), material 2 clef glow (warm gold).
    /// </summary>
    public sealed class SongKey : MonoBehaviour, IWorldFlag
    {
        public const int Total = 4;
        private static readonly List<SongKey> AllKeys = new List<SongKey>();
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>Raised when a key is collected in play (not when a save restores it).</summary>
        public static event Action<Base> KeyCollected;

        [Tooltip("Save id (unique). Empty = the GameObject name.")]
        public string keyId = "";
        public Base note = Base.A;
        [Tooltip("How close Asa must come to take it (m, from his chest).")]
        public float collectRadius = 1.3f;

        [Header("Parts (assigned by the builder)")]
        [Tooltip("The floating model (bobbed and spun; hidden until revealed).")]
        public Transform model;
        public Renderer keyRenderer;
        public Light glowLight;
        public float lightIntensity = 1.6f;

        [Header("Hidden until (all that are set)")]
        public IslandPuzzle revealWhenSolved;
        public GreyWarden revealWhenFreed;
        public SongJar revealWhenOpened;

        public bool Collected { get; private set; }
        public bool Busy { get; private set; }

        public string FlagId => "songkey:" + (string.IsNullOrEmpty(keyId) ? name : keyId);
        public bool FlagSet => Collected;

        // ------------------------------------------------------------ static queries (HUD)

        /// <summary>True if a key of this note has been collected.</summary>
        public static bool Has(Base b)
        {
            for (int i = 0; i < AllKeys.Count; i++)
                if (AllKeys[i] != null && AllKeys[i].note == b && AllKeys[i].Collected) return true;
            return false;
        }

        /// <summary>How many of the four keys (distinct notes) have been collected.</summary>
        public static int Count
        {
            get
            {
                int n = 0;
                foreach (var b in Bases.All) if (Has(b)) n++;
                return n;
            }
        }

        /// <summary>True if the scene has any Song Keys (the HUD hides its row otherwise).</summary>
        public static bool AnyInScene => AllKeys.Count > 0;

        /// <summary>Display name, e.g. "Red Song Key".</summary>
        public static string NameOf(Base b)
        {
            switch (b)
            {
                case Base.A: return "Red Song Key";
                case Base.T: return "Gold Song Key";
                case Base.C: return "Blue Song Key";
                default: return "Green Song Key";
            }
        }

        // ------------------------------------------------------------ state

        private MaterialPropertyBlock _mpb;
        private Vector3 _modelRest = Vector3.zero, _modelScale = Vector3.one;
        private bool _shown;
        private float _reveal = 1f;    // 0..1 grow-in after being revealed
        private float _nextGlint;
        private float _phase;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _phase = UnityEngine.Random.Range(0f, 10f);
            if (model != null) { _modelRest = model.localPosition; _modelScale = model.localScale; }
            if (keyRenderer == null && model != null) keyRenderer = model.GetComponentInChildren<Renderer>();
            _shown = Revealed;
            SetShown(_shown);
        }

        private void OnEnable()
        {
            if (!AllKeys.Contains(this)) AllKeys.Add(this);
            WorldFlags.Register(this);
        }

        private void OnDisable()
        {
            AllKeys.Remove(this);
            WorldFlags.Unregister(this);
        }

        public void RestoreFlag()
        {
            if (Collected) return;
            Collected = true;
            StopAllCoroutines();
            Busy = false;
            SetShown(false);
        }

        private bool Revealed =>
            (revealWhenSolved == null || revealWhenSolved.Solved) &&
            (revealWhenFreed == null || revealWhenFreed.Current == GreyWarden.State.Freed) &&
            (revealWhenOpened == null || revealWhenOpened.Opened);

        private void SetShown(bool on)
        {
            if (model != null && model.gameObject.activeSelf != on) model.gameObject.SetActive(on);
            if (glowLight != null) glowLight.enabled = on;
        }

        // ------------------------------------------------------------ behaviour

        private void Update()
        {
            if (Collected || Busy) return;

            bool revealed = Revealed;
            if (revealed != _shown)
            {
                _shown = revealed;
                SetShown(revealed);
                // A key that appears in play (not just after loading) arrives with a flourish.
                if (revealed && Time.timeSinceLevelLoad > 3f && !TitleScreen.Active && PlayerNear(35f)) StartCoroutine(Appear());
            }
            if (!_shown) return;

            Animate(Time.deltaTime);

            var pc = PlayerController.Instance;
            if (pc == null || TitleScreen.Active) return;
            Vector3 chest = pc.transform.position + Vector3.up * 0.9f;
            Vector3 at = transform.position; // the key's centre (the model's pivot is at its tip)
            float d2 = (at - chest).sqrMagnitude;

            // Now and then a few notes drift off it, so it catches the eye from a distance.
            if (Time.time >= _nextGlint && d2 < 30f * 30f)
            {
                _nextGlint = Time.time + UnityEngine.Random.Range(2f, 3.5f);
                GameFX.Notes(at, GameSettings.HelixColor(note), 2);
            }

            if (_reveal >= 1f && d2 <= collectRadius * collectRadius && !pc.IsOnBoat)
                StartCoroutine(CollectRoutine(pc));
        }

        private bool PlayerNear(float range)
        {
            var pc = PlayerController.Instance;
            return pc != null && (pc.transform.position - transform.position).sqrMagnitude < range * range;
        }

        private void Animate(float dt)
        {
            float t = Time.time + _phase;
            float grow = Mathf.SmoothStep(0f, 1f, _reveal);
            if (model != null)
            {
                model.localPosition = _modelRest + Vector3.up * (Mathf.Sin(t * 1.8f) * 0.08f);
                model.localRotation = Quaternion.Euler(0f, t * 55f, Mathf.Sin(t * 1.1f) * 6f);
                model.localScale = _modelScale * grow;
            }
            float glow = 1.5f + 0.35f * Mathf.Sin(t * 3.1f);
            ApplyColours(glow);
            if (glowLight != null)
            {
                glowLight.color = GameSettings.HelixColor(note);
                glowLight.intensity = lightIntensity * grow * (0.85f + 0.15f * Mathf.Sin(t * 3.1f));
            }
        }

        private void ApplyColours(float glow)
        {
            if (keyRenderer == null) return;
            Color c = GameSettings.HelixColor(note);
            _mpb.Clear();
            _mpb.SetColor(ColorId, c * glow);
            keyRenderer.SetPropertyBlock(_mpb, 1);
            _mpb.Clear();
            _mpb.SetColor(ColorId, new Color(1f, 0.8f, 0.45f) * (glow * 0.8f));
            keyRenderer.SetPropertyBlock(_mpb, 2);
        }

        private IEnumerator Appear()
        {
            _reveal = 0f;
            Vector3 at = transform.position;
            Color c = GameSettings.HelixColor(note);
            GameAudio.Play(GameAudio.Sfx.Restore, at, 0.8f, 1.25f);
            GameFX.Ring(at, c, 4f, 48, 0.3f);
            GameFX.Sparks(at, at - Vector3.up, c, 20, 4f);
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                _reveal = t / 1.2f;
                yield return null;
            }
            _reveal = 1f;
            GameFX.Notes(at, c, 10);
        }

        private IEnumerator CollectRoutine(PlayerController pc)
        {
            Busy = true;
            Collected = true; // set at once: saving mid-flight keeps the key
            Color c = GameSettings.HelixColor(note);
            Vector3 start = model != null ? model.position : transform.position;

            GameAudio.Play(GameAudio.Sfx.Restore, start, 0.7f, 1.4f);
            GameFX.Sparks(start, start - Vector3.up, c, 18, 3.5f);

            // The key spins faster and flies into Asa's hands.
            const float fly = 0.55f;
            for (float t = 0f; t < fly; t += Time.deltaTime)
            {
                float u = t / fly;
                Vector3 target = pc != null ? pc.transform.position + Vector3.up * 1.1f : start;
                if (model != null)
                {
                    model.position = Vector3.Lerp(start, target, u * u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.6f);
                    model.rotation = Quaternion.Euler(0f, Time.time * 720f, 0f);
                    model.localScale = _modelScale * Mathf.Lerp(1f, 0.35f, u);
                }
                ApplyColours(1.8f + u * 2f);
                yield return null;
            }
            SetShown(false);

            // Fanfare.
            Vector3 at = pc != null ? pc.transform.position + Vector3.up * 1.1f : start;
            GameAudio.Play(GameAudio.Sfx.SongLearned, Vector3.zero);
            GameAudio.PlayNote(note, 0.7f);
            GameFX.Ring(pc != null ? pc.transform.position : start, c, 6f, 64, 0.3f);
            GameFX.ColourBurst(at, GameFX.HelixPalette(), 40);
            GameFX.Notes(at, c, 16);
            ThirdPersonCamera.Instance?.Shake(0.06f);
            Rumble.Play(0.25f, 0.5f, 0.25f);

            int n = Count;
            string line = n >= Total
                ? $"You found the {NameOf(note)}!\nAll four Song Keys are yours."
                : $"You found the {NameOf(note)}!\nSong Keys: {n} / {Total}";
            HUD.ShowMessage(line, 4f);
            KeyCollected?.Invoke(note);
            Busy = false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.5f, 0.6f);
            Gizmos.DrawWireSphere(model != null ? model.position : transform.position, collectRadius);
        }
    }
}
