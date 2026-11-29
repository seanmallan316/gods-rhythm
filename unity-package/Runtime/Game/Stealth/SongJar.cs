using System;
using System.Collections;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The goal of the Hush Fortress: a glass jar of light holding Pip's stolen song, on the keep roof under a
    /// grey beacon that pulses silence across the sea. Asa presses Interact in front of it: the camera frames the
    /// jar, the lid shivers and flies off, the song bursts out in a ring of colour and notes, the beacon warms
    /// and the silent bells swing. Fires <see cref="JarOpened"/> and completes the <see cref="FortressStage"/>.
    /// Opened state is saved through <see cref="WorldFlags"/> ("fortress:song-jar").
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SongJar : MonoBehaviour, IWorldFlag
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>Raised once when the jar is opened in play (not when a save restores it).</summary>
        public static event Action JarOpened;

        [Tooltip("Save id.")]
        public string jarId = "song-jar";
        public float openRange = 1.9f;
        [TextArea] public string openedMessage = "Pip's song is free!\nIt rushes out over the sea, looking for home.";

        [Header("Parts (assigned by the builder)")]
        public Transform lid;
        [Tooltip("The song inside: a ball of light that bobs, then bursts out.")]
        public Transform songLight;
        public Light glowLight;
        [Tooltip("The grey beacon above (it pulses silence until the jar is opened).")]
        public Transform beacon;
        [Tooltip("The beacon's glowing parts (HelixGlow), turned from grey to warm.")]
        public Renderer[] beaconGlows = new Renderer[0];
        public Light beaconLight;
        [Tooltip("Silent bells that finally swing (and ring) when the song is free.")]
        public Transform[] bells = new Transform[0];

        [Header("Jar visuals (assigned by the builder; all optional)")]
        [Tooltip("The padlock hanging from the lid's hasp (pivot at the top of its shackle). It springs open and falls off first.")]
        public Transform padlock;
        [Tooltip("Local height (in the jar's space) of the padlock's pivot once it lies on the plinth.")]
        public float padlockLieY = 0.04f;
        [Tooltip("Local height of the padlock's pivot when its body first touches the plinth.")]
        public float padlockLandY = 0.28f;
        [Tooltip("The swirling ribbons of coloured light inside the glass (they spin round the jar's up axis).")]
        public Transform ribbons;
        [Tooltip("The notes drifting inside the glass (they turn the other way).")]
        public Transform ribbonNotes;
        [Tooltip("Ribbon spin, degrees per second.")]
        public float ribbonSpin = 45f;

        [Header("Look")]
        public Color silenceColour = new Color(0.55f, 0.56f, 0.64f);
        public Color restoredColour = new Color(1f, 0.82f, 0.5f);
        public float silencePulseInterval = 2.6f;

        public bool Opened { get; private set; }
        public bool Busy { get; private set; }

        public string FlagId => "fortress:" + (string.IsNullOrEmpty(jarId) ? name : jarId);
        public bool FlagSet => Opened;

        private Vector3 _lidRest, _songRest, _songScale = Vector3.one, _beaconScale = Vector3.one;
        private Quaternion _lidRestRot;
        private float _nextPulse;
        private bool _hinted;
        private float _bellSwing;
        private Quaternion[] _bellRest = new Quaternion[0];
        private MaterialPropertyBlock _mpb;
        private Color _beaconShown;
        private Vector3 _padRest, _ribbonRest, _ribbonScale = Vector3.one, _notesRest, _notesScale = Vector3.one;
        private Quaternion _padRestRot = Quaternion.identity;
        private bool _padFallen;
        private float _spinBoost = 1f;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (padlock != null) { _padRest = padlock.localPosition; _padRestRot = padlock.localRotation; }
            if (ribbons != null) { _ribbonRest = ribbons.localPosition; _ribbonScale = ribbons.localScale; }
            if (ribbonNotes != null) { _notesRest = ribbonNotes.localPosition; _notesScale = ribbonNotes.localScale; }
            if (lid != null) { _lidRest = lid.localPosition; _lidRestRot = lid.localRotation; }
            if (songLight != null) { _songRest = songLight.localPosition; _songScale = songLight.localScale; }
            if (beacon != null) _beaconScale = beacon.localScale;
            _bellRest = new Quaternion[bells != null ? bells.Length : 0];
            for (int i = 0; i < _bellRest.Length; i++) if (bells[i] != null) _bellRest[i] = bells[i].localRotation;
            _beaconShown = silenceColour;
            ApplyBeaconColour(silenceColour);
            _nextPulse = Time.time + 1f;
        }

        private void OnEnable() { WorldFlags.Register(this); }
        private void OnDisable() { WorldFlags.Unregister(this); }

        public void RestoreFlag()
        {
            if (Opened) return;
            Opened = true;
            if (lid != null) lid.gameObject.SetActive(false);
            if (songLight != null) songLight.gameObject.SetActive(false);
            if (glowLight != null) glowLight.enabled = false;
            if (ribbons != null) ribbons.gameObject.SetActive(false);
            if (ribbonNotes != null) ribbonNotes.gameObject.SetActive(false);
            LayPadlockDown();
            _beaconShown = restoredColour;
            ApplyBeaconColour(restoredColour);
            if (beaconLight != null) beaconLight.color = restoredColour;
            FortressStage.RestoreCompleted();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            AnimateIdle(dt);
            if (Opened || Busy) return;

            var pc = PlayerController.Instance;
            if (pc == null) return;
            bool reachable = InReach(pc);
            if (reachable && !_hinted)
            {
                _hinted = true;
                HUD.ShowMessage($"Pip's song, trapped in a jar of light. Press {GameInput.InteractKey} to open it.", 3f);
            }
            if (!reachable || Time.frameCount == DialogueBox.LastClosedFrame || !GameInput.Current.InteractPressed) return;
            StartCoroutine(OpenRoutine(pc));
        }

        private bool InReach(PlayerController pc)
        {
            if (pc.IsOnBoat || pc.IsClimbing || pc.InputLocked || !pc.IsOnGround) return false;
            if (TitleScreen.Active || HUD.IsMenuOpen || DialogueBox.IsOpen || FortressStage.IsCatching) return false;
            if (HelixController.Instance != null && HelixController.Instance.IsOut) return false;
            if (HidingSpot.Occupied != null) return false;
            Vector3 d = transform.position - pc.transform.position;
            if (d.y > 1.5f || d.y < -1.6f) return false;
            d.y = 0f;
            return d.magnitude <= openRange;
        }

        // ------------------------------------------------------------ idle

        private void AnimateIdle(float dt)
        {
            if (!Opened && !Busy && songLight != null)
            {
                // The trapped song bumps against the glass, like something alive.
                float t = Time.time;
                songLight.localPosition = _songRest + new Vector3(Mathf.Sin(t * 1.7f) * 0.05f, Mathf.Sin(t * 2.3f) * 0.07f, Mathf.Cos(t * 1.3f) * 0.05f);
                songLight.localScale = _songScale * (1f + 0.08f * Mathf.Sin(t * 5.1f));
            }

            // The ribbons of colour swirl round inside the glass, the notes drift the other way.
            if (!Opened)
            {
                float t = Time.time;
                if (ribbons != null && ribbons.gameObject.activeSelf)
                {
                    ribbons.Rotate(0f, ribbonSpin * _spinBoost * dt, 0f, Space.Self);
                    if (!Busy) ribbons.localPosition = _ribbonRest + Vector3.up * (0.025f * Mathf.Sin(t * 1.9f));
                }
                if (ribbonNotes != null && ribbonNotes.gameObject.activeSelf)
                {
                    ribbonNotes.Rotate(0f, -ribbonSpin * 0.6f * _spinBoost * dt, 0f, Space.Self);
                    if (!Busy) ribbonNotes.localPosition = _notesRest + Vector3.up * (0.03f * Mathf.Sin(t * 1.3f + 1f));
                }
                // The padlock sways a little on its hasp.
                if (padlock != null && !_padFallen)
                    padlock.localRotation = _padRestRot * Quaternion.Euler(Mathf.Sin(t * 1.3f) * 3f, 0f, Mathf.Sin(t * 0.9f + 0.5f) * 4f);
            }

            // The beacon breathes silence: a slow swell and a grey ring rolling out over the roof.
            if (beacon != null)
            {
                float s = Opened ? 1f + 0.04f * Mathf.Sin(Time.time * 2f) : 1f + 0.12f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * Mathf.PI * 2f / Mathf.Max(0.5f, silencePulseInterval))), 4f);
                beacon.localScale = _beaconScale * s;
            }
            if (!Opened && Time.time >= _nextPulse)
            {
                _nextPulse = Time.time + silencePulseInterval;
                Vector3 at = beacon != null ? beacon.position : transform.position + Vector3.up * 3f;
                GameFX.Ring(at, silenceColour * 0.6f, 3.5f, 40, 0.5f);
            }

            if (_bellSwing > 0f)
            {
                _bellSwing = Mathf.MoveTowards(_bellSwing, 0f, dt * 0.08f);
                for (int i = 0; i < _bellRest.Length; i++)
                    if (bells[i] != null)
                        bells[i].localRotation = _bellRest[i] * Quaternion.Euler(Mathf.Sin(Time.time * 3.4f + i * 1.7f) * 22f * _bellSwing, 0f, 0f);
            }
        }

        private void ApplyBeaconColour(Color c)
        {
            if (beaconGlows == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            foreach (var r in beaconGlows)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(ColorId, c);
                r.SetPropertyBlock(_mpb);
            }
        }

        // ------------------------------------------------------------ opening

        private IEnumerator OpenRoutine(PlayerController pc)
        {
            Busy = true;
            bool lockedHere = !pc.InputLocked;
            pc.InputLocked = true;

            if (pc.visual != null)
            {
                Vector3 to = transform.position - pc.transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.001f) pc.visual.rotation = Quaternion.LookRotation(to.normalized);
            }
            ThirdPersonCamera.Instance?.PlayCinematic(transform, new Vector3(2.4f, 1.6f, -3.4f), new Vector3(1.3f, 2.6f, -4.6f), 1.2f, 6.5f);
            yield return new WaitForSeconds(0.5f);

            // The padlock clicks open and drops off the hasp...
            if (padlock != null && !_padFallen)
            {
                StartCoroutine(PadlockFall());
                yield return new WaitForSeconds(0.45f);
            }

            // The lid shivers...
            GameAudio.Play(GameAudio.Sfx.ChestOpen, transform.position, 0.8f, 1.2f);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                if (lid != null)
                {
                    float k = t / 0.6f;
                    lid.localPosition = _lidRest + Vector3.up * (0.02f * k);
                    lid.localRotation = _lidRestRot * Quaternion.Euler(Mathf.Sin(t * 60f) * 4f * k, 0f, Mathf.Cos(t * 53f) * 4f * k);
                }
                yield return null;
            }

            // ...and pops off, tumbling away.
            Vector3 lidVel = new Vector3(0.8f, 3.6f, 0.6f);
            Vector3 spin = new Vector3(260f, 90f, 180f);
            GameAudio.Play(GameAudio.Sfx.Restore, transform.position);
            ThirdPersonCamera.Instance?.Shake(0.1f);
            Vector3 burstAt = songLight != null ? songLight.position : transform.position + Vector3.up * 0.6f;
            GameFX.Ring(burstAt, restoredColour, 5.5f, 64, 0.5f);
            GameFX.ColourBurst(burstAt, GameFX.HelixPalette(), 60);
            HUD.Caption("[The song bursts free: a bright, many-voiced chord]", 3f);

            float glowFrom = glowLight != null ? glowLight.intensity : 0f;
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                float dt = Time.deltaTime;
                if (lid != null && lid.gameObject.activeSelf)
                {
                    lidVel += Physics.gravity * dt;
                    lid.position += lidVel * dt;
                    lid.Rotate(spin * dt, Space.Self);
                    if (t > 1.1f) lid.localScale = Vector3.Lerp(lid.localScale, Vector3.zero, 1f - Mathf.Exp(-10f * dt));
                }
                if (songLight != null)
                {
                    // The song rises out of the jar and swells.
                    float u = Mathf.SmoothStep(0f, 1f, t / 1.6f);
                    songLight.localPosition = Vector3.Lerp(_songRest, _songRest + Vector3.up * 1.6f, u);
                    songLight.localScale = _songScale * (1f + u * 1.4f);
                }
                if (glowLight != null) glowLight.intensity = Mathf.Lerp(glowFrom, glowFrom * 3f, t / 1.6f);
                // The ribbons whirl faster, rise after the song and fade away.
                {
                    float k = t / 1.6f;
                    _spinBoost = Mathf.Lerp(1f, 9f, k);
                    float shrink = Mathf.Lerp(1f, 0.02f, k * k) * (1f + 0.35f * Mathf.Sin(k * Mathf.PI));
                    if (ribbons != null)
                    {
                        ribbons.localScale = _ribbonScale * shrink;
                        ribbons.localPosition = _ribbonRest + Vector3.up * (0.6f * k * k);
                    }
                    if (ribbonNotes != null)
                    {
                        ribbonNotes.localScale = _notesScale * shrink;
                        ribbonNotes.localPosition = _notesRest + Vector3.up * (0.8f * k * k);
                    }
                }
                // The beacon warms.
                _beaconShown = Color.Lerp(silenceColour, restoredColour, t / 1.6f);
                ApplyBeaconColour(_beaconShown);
                if (beaconLight != null) beaconLight.color = _beaconShown;
                yield return null;
            }
            if (lid != null) lid.gameObject.SetActive(false);
            if (ribbons != null) ribbons.gameObject.SetActive(false);
            if (ribbonNotes != null) ribbonNotes.gameObject.SetActive(false);
            _spinBoost = 1f;
            Opened = true;

            // The bells that never rang swing at last.
            _bellSwing = 1f;
            for (int i = 0; i < (bells != null ? bells.Length : 0); i++)
                if (bells[i] != null) GameAudio.Play(GameAudio.Sfx.SongLearned, bells[i].position, 0.35f, 0.8f + i * 0.12f);
            if (beacon != null)
            {
                GameFX.Ring(beacon.position, restoredColour, 8f, 72, 0.6f);
                GameFX.Notes(beacon.position, restoredColour, 18);
            }

            // The song streaks off toward home, leaving notes behind.
            if (songLight != null)
            {
                Vector3 start = songLight.position;
                Vector3 home = Vector3.zero; home.y = start.y + 14f;
                Vector3 end = start + (home - start).normalized * 30f;
                var palette = GameFX.HelixPalette();
                for (float t = 0f; t < 1.4f; t += Time.deltaTime)
                {
                    float u = t / 1.4f;
                    songLight.position = Vector3.Lerp(start, end, u * u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 3f;
                    if (palette.Length > 0 && UnityEngine.Random.value < 0.5f)
                        GameFX.Notes(songLight.position, palette[UnityEngine.Random.Range(0, palette.Length)], 2);
                    yield return null;
                }
                songLight.gameObject.SetActive(false);
            }
            if (glowLight != null) glowLight.enabled = false;

            MusicDirector.Victory();
            HUD.ShowMessage(openedMessage, 4.5f);
            FortressStage.NotifyJarOpened();
            JarOpened?.Invoke();

            yield return new WaitForSeconds(1.2f);
            if (lockedHere && pc != null) pc.InputLocked = false;
            Busy = false;
        }

        /// <summary>The padlock's shackle springs, it jolts off the hasp, drops onto the plinth and topples over.</summary>
        private IEnumerator PadlockFall()
        {
            if (padlock == null) yield break;
            _padFallen = true;
            GameAudio.Play(GameAudio.Sfx.ShieldBlock, padlock.position, 0.55f, 1.8f);
            Vector3 gravity = transform.InverseTransformDirection(Physics.gravity);
            Vector3 vel = new Vector3(0.15f, 0.9f, -0.35f);
            Vector3 spin = new Vector3(-140f, 40f, 90f);
            float landY = Mathf.Max(padlockLandY, padlockLieY);
            for (float t = 0f; t < 2f; t += Time.deltaTime)
            {
                float dt = Time.deltaTime;
                vel += gravity * dt;
                padlock.localPosition += vel * dt;
                padlock.localRotation *= Quaternion.Euler(spin * dt);
                if (padlock.localPosition.y <= landY && vel.y < 0f) break;
                yield return null;
            }
            GameAudio.Play(GameAudio.Sfx.Bonk, padlock.position, 0.45f, 1.5f);
            ThirdPersonCamera.Instance?.Shake(0.04f);
            // Topple onto its face beside the jar.
            Vector3 fromPos = padlock.localPosition;
            Quaternion fromRot = padlock.localRotation;
            Vector3 toPos = LiePosition();
            Quaternion toRot = LieRotation();
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.35f);
                padlock.localPosition = Vector3.Lerp(fromPos, toPos, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.05f);
                padlock.localRotation = Quaternion.Slerp(fromRot, toRot, k);
                yield return null;
            }
            padlock.localPosition = toPos;
            padlock.localRotation = toRot;
        }

        private Vector3 LiePosition() => new Vector3(_padRest.x + 0.12f, padlockLieY, _padRest.z + 0.02f);

        // Body (local -Y) lying along the jar's +X, its face (local -Z) turned up.
        private Quaternion LieRotation() => Quaternion.LookRotation(Vector3.down, Vector3.left) * Quaternion.Euler(0f, 0f, 8f);

        private void LayPadlockDown()
        {
            if (padlock == null) return;
            _padFallen = true;
            padlock.localPosition = LiePosition();
            padlock.localRotation = LieRotation();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.5f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, openRange);
        }
    }
}
