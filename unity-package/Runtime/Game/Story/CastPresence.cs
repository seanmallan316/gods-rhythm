using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A story character who simply *is* somewhere: the Sea Elder in the shallows, the Song Spirit by the
    /// Singing Stone, the Maestro on the fortress keep. Idles (a float or a breath, cloth sway, pulsing glows,
    /// blinking, turning to face Asa when she comes near), optionally talks on Interact through the
    /// <see cref="DialogueBox"/>, and can appear or vanish with the story:
    ///  - <see cref="Appearance.AfterStoneRestored"/>: hidden until its <see cref="stone"/> is restored, then
    ///    fades in with light (and speaks once, if <see cref="speakOnAppear"/>).
    ///  - <see cref="Appearance.UntilJarOpened"/>: present until the Hush Fortress song jar is opened, then says
    ///    its <see cref="farewellLines"/> and vanishes in fog.
    /// A conductor (<see cref="baton"/>) beats time on the music clock and breathes mist from its
    /// <see cref="mistPoints"/> on the beat.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CastPresence : MonoBehaviour
    {
        public enum Appearance { Always, AfterStoneRestored, UntilJarOpened }

        /// <summary>Every active cast member (the talk check and the context prompt read this).</summary>
        public static readonly List<CastPresence> All = new List<CastPresence>();

        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Header("Who")]
        public string displayName = "Stranger";
        public Color nameColor = new Color(0.6f, 0.9f, 1f);
        [TextArea(2, 4)] public string[] lines = new string[0];
        [Tooltip("Pitch of the voice blips (lower = deeper).")]
        public float voicePitch = 1.2f;
        public bool talkable = true;
        [Tooltip("Horizontal talk distance (metres).")]
        public float talkRange = 3f;
        [Tooltip("Largest height difference Asa can talk across (metres).")]
        public float talkHeight = 2.5f;

        [Header("When")]
        public Appearance appearance = Appearance.Always;
        [Tooltip("AfterStoneRestored: the stone to wait for.")]
        public SongStone stone;
        [Tooltip("AfterStoneRestored: open the lines by itself once it has appeared.")]
        public bool speakOnAppear = true;
        public float appearSeconds = 1.8f;
        [Tooltip("UntilJarOpened: said once the jar is opened, before vanishing.")]
        [TextArea(2, 4)] public string[] farewellLines = new string[0];
        [Tooltip("UntilJarOpened: seconds after the jar opens before the farewell.")]
        public float farewellDelay = 1.4f;
        [Tooltip("Camera framing for the farewell (subject-local offsets; zero = no camera move).")]
        public Vector3 farewellCameraStart = new Vector3(2.4f, 1.6f, 6.5f);
        public Vector3 farewellCameraEnd = new Vector3(1.2f, 1.9f, 4.4f);

        [Header("Idle motion")]
        [Tooltip("The model (floats, breathes and sways; the root turns).")]
        public Transform body;
        public float bobHeight = 0.03f;
        public float bobSpeed = 1.2f;
        public float swayDegrees = 1.2f;
        public float breathAmount = 0.012f;
        [Tooltip("Turn to face Asa within this distance (0 = never).")]
        public float faceRange = 8f;
        public float turnSpeed = 2.5f;
        [Tooltip("Head that nods while talking (optional).")]
        public Transform head;
        [Tooltip("Cloth or hair pieces that sway on their own pivots (optional).")]
        public Transform[] swayParts = new Transform[0];
        public float swayPartDegrees = 4f;
        public float swayPartSpeed = 1.3f;
        [Tooltip("Spins slowly (a halo), around its local spinAxis.")]
        public Transform spinner;
        public Vector3 spinAxis = Vector3.forward;
        public float spinSpeed = 8f;

        [Header("Glow")]
        [Tooltip("HelixGlow renderers that pulse (and fade with the appearance).")]
        public Renderer[] glows = new Renderer[0];
        public float glowPulse = 0.25f;
        public float glowSpeed = 1.6f;
        [Tooltip("Lights that pulse with the glows (and fade with the appearance).")]
        public Light[] lights = new Light[0];

        [Header("Face (optional)")]
        [Tooltip("Eye pivots that squash shut to blink.")]
        public Transform[] eyes = new Transform[0];
        [Tooltip("Upper lids that slide down while blinking (same order as the eyes).")]
        public Transform[] lids = new Transform[0];
        public float lidDrop = 0.02f;
        public float lidForward = 0.014f;
        public GameObject mouthClosed;
        public GameObject mouthOpen;

        [Header("Conductor (optional)")]
        [Tooltip("Pivot of the baton arm: it beats a four-beat pattern on the music clock.")]
        public Transform baton;
        public float batonSwing = 16f;
        [Tooltip("Where grey mist puffs out on the beat (organ pipe mouths).")]
        public Transform[] mistPoints = new Transform[0];
        public Color mistColour = new Color(0.72f, 0.72f, 0.78f, 0.5f);

        [Header("Fog (optional)")]
        [Tooltip("Alpha-blended particle material (URP Particles/Unlit); a soft puff texture is added at runtime.")]
        public Material fxMaterial;
        [Tooltip("Radius of creeping fog round the feet (0 = none).")]
        public float fogRadius = 0f;
        public Color fogColour = new Color(0.6f, 0.6f, 0.68f, 0.35f);
        public float fogRate = 6f;
        public Vector2 fogSize = new Vector2(1.2f, 2.4f);

        /// <summary>True while the dialogue box shows this character's lines.</summary>
        public bool IsTalking => DialogueBox.IsOpen && ReferenceEquals(DialogueBox.Owner, this);
        /// <summary>True when fully present (not hidden, appearing or gone).</summary>
        public bool IsPresent => _vis > 0.95f && !_gone;

        private float _vis = 1f;
        private bool _shown, _gone, _farewell, _busy;
        private float _seed, _yaw, _restYaw;
        private Vector3 _bodyPos, _bodyScale = Vector3.one;
        private Quaternion _bodyRot = Quaternion.identity, _headRot = Quaternion.identity, _batonRot = Quaternion.identity, _spinRest = Quaternion.identity;
        private Quaternion[] _swayRest = new Quaternion[0];
        private Color[] _glowBase = new Color[0];
        private float[] _lightBase = new float[0];
        private Vector3[] _eyeScale = new Vector3[0], _lidPos = new Vector3[0];
        private Quaternion[] _lidRot = new Quaternion[0];
        private Vector3 _mouthOpenScale = Vector3.one;
        private float _blinkAt, _blinkT = -1f;
        private float _mouthAmount, _nextSyllable, _syllable, _talkBlend;
        private float _spin;
        private int _lastBeat = int.MinValue;
        private MaterialPropertyBlock _mpb;
        private ParticleSystem _fog, _mist;

        // ------------------------------------------------------------ setup

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _seed = Random.value * 50f;
            _yaw = _restYaw = transform.eulerAngles.y;
            if (body != null) { _bodyPos = body.localPosition; _bodyScale = body.localScale; _bodyRot = body.localRotation; }
            if (head != null) _headRot = head.localRotation;
            if (baton != null) _batonRot = baton.localRotation;
            if (spinner != null) _spinRest = spinner.localRotation;
            if (swayParts == null) swayParts = new Transform[0];
            _swayRest = new Quaternion[swayParts.Length];
            for (int i = 0; i < swayParts.Length; i++) if (swayParts[i] != null) _swayRest[i] = swayParts[i].localRotation;

            if (glows == null) glows = new Renderer[0];
            _glowBase = new Color[glows.Length];
            for (int i = 0; i < glows.Length; i++)
            {
                var r = glows[i];
                _glowBase[i] = r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(ColorId) ? r.sharedMaterial.GetColor(ColorId) : Color.white;
            }
            if (lights == null) lights = new Light[0];
            _lightBase = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) _lightBase[i] = lights[i] != null ? lights[i].intensity : 0f;

            if (eyes == null) eyes = new Transform[0];
            if (lids == null) lids = new Transform[0];
            _eyeScale = new Vector3[eyes.Length];
            for (int i = 0; i < eyes.Length; i++) if (eyes[i] != null) _eyeScale[i] = eyes[i].localScale;
            _lidPos = new Vector3[lids.Length];
            _lidRot = new Quaternion[lids.Length];
            for (int i = 0; i < lids.Length; i++) if (lids[i] != null) { _lidPos[i] = lids[i].localPosition; _lidRot[i] = lids[i].localRotation; }
            if (mouthOpen != null) { _mouthOpenScale = mouthOpen.transform.localScale; mouthOpen.SetActive(false); }
            if (mouthClosed != null) mouthClosed.SetActive(true);
            _blinkAt = Time.time + Random.Range(1f, 4f);

            if (fxMaterial != null && fogRadius > 0f) _fog = BuildFog();
            if (fxMaterial != null && mistPoints != null && mistPoints.Length > 0) _mist = BuildMist();

            if (appearance == Appearance.AfterStoneRestored) _vis = 0f;
            ApplyVisibility();
        }

        private void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
            SongJar.JarOpened += OnJarOpened;
        }

        private void OnDisable()
        {
            All.Remove(this);
            SongJar.JarOpened -= OnJarOpened;
        }

        // ------------------------------------------------------------ talk

        /// <summary>The cast member Asa would talk to if she pressed Interact now, or null.</summary>
        public static CastPresence FindTalkable(PlayerController player)
        {
            if (player == null || player.IsOnBoat || player.IsClimbing || player.InputLocked) return null;
            if (TitleScreen.Active || HUD.IsMenuOpen || DialogueBox.IsOpen) return null;
            if (HelixController.Instance != null && HelixController.Instance.IsOut) return null;
            Vector3 p = player.transform.position;
            if (WorldQuery.FreeBoatInReach(p) != null) return null;
            CastPresence best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < All.Count; i++)
            {
                var c = All[i];
                if (c == null || !c.isActiveAndEnabled || !c.talkable || !c.IsPresent || c._busy) continue;
                if (c.lines == null || c.lines.Length == 0) continue;
                Vector3 d = c.transform.position - p;
                if (Mathf.Abs(d.y) > c.talkHeight) continue;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist <= c.talkRange && dist < bestD) { best = c; bestD = dist; }
            }
            return best;
        }

        public void Talk()
        {
            DialogueBox.Open(displayName, lines, nameColor, this, voicePitch);
        }

        // ------------------------------------------------------------ update

        private void Update()
        {
            float dt = Time.deltaTime;
            var player = PlayerController.Instance;

            UpdateAppearance();

            bool talking = IsTalking;
            if (!talking && talkable && IsPresent && player != null && Time.frameCount != DialogueBox.LastClosedFrame &&
                GameInput.Current.InteractPressed && FindTalkable(player) == this)
            {
                Talk();
                talking = IsTalking;
            }

            // Turn to face Asa when she is close (or while talking); otherwise drift back to the rest pose.
            float want = _restYaw;
            if (player != null && faceRange > 0f && _vis > 0.2f && !_gone)
            {
                Vector3 d = player.transform.position - transform.position;
                d.y = 0f;
                if ((talking || d.magnitude < faceRange) && d.sqrMagnitude > 0.01f) want = Quaternion.LookRotation(d).eulerAngles.y;
            }
            _yaw = Mathf.LerpAngle(_yaw, want, 1f - Mathf.Exp(-turnSpeed * dt));
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            Animate(dt, talking);
            Conduct();
        }

        private void UpdateAppearance()
        {
            switch (appearance)
            {
                case Appearance.AfterStoneRestored:
                    if (!_shown && stone != null && stone.Restored)
                    {
                        _shown = true;
                        // Restored by a save at load: just be there, quietly.
                        if (Time.timeSinceLevelLoad < 3f) { _vis = 1f; ApplyVisibility(); }
                        else StartCoroutine(AppearRoutine());
                    }
                    break;
                case Appearance.UntilJarOpened:
                    // Opened in an earlier session (the save restored it): already gone.
                    if (!_gone && !_farewell && FortressStage.IsCompleted)
                    {
                        _gone = true;
                        _vis = 0f;
                        ApplyVisibility();
                    }
                    break;
            }
        }

        private void OnJarOpened()
        {
            if (appearance != Appearance.UntilJarOpened || _gone || _farewell || !isActiveAndEnabled) return;
            _farewell = true;
            StartCoroutine(FarewellRoutine());
        }

        private IEnumerator AppearRoutine()
        {
            _busy = true;
            // Let the stone's own restore (colour, notes, the new song) play first.
            yield return new WaitForSeconds(2.2f);
            Vector3 at = transform.position + Vector3.up * 1.2f;
            GameAudio.Play(GameAudio.Sfx.Restore, at, 0.7f, 1.25f);
            GameFX.Ring(transform.position + Vector3.up * 0.1f, new Color(1f, 0.9f, 0.6f), 4f, 64, 0.4f);
            GameFX.ColourBurst(at, GameFX.HelixPalette(), 30);
            float dur = Mathf.Max(0.3f, appearSeconds);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                _vis = Mathf.Clamp01(t / dur);
                if (Random.value < 0.25f) GameFX.Notes(at + Random.insideUnitSphere * 0.6f, new Color(1f, 0.88f, 0.6f), 2);
                ApplyVisibility();
                yield return null;
            }
            _vis = 1f;
            ApplyVisibility();
            GameFX.Notes(at + Vector3.up * 0.6f, new Color(1f, 0.9f, 0.62f), 12);
            _busy = false;

            if (!speakOnAppear || lines == null || lines.Length == 0) yield break;
            // Speak once Asa is free to listen (no cutscene, menu, Helix or other talk on screen).
            for (float w = 0f; w < 20f; w += Time.deltaTime)
            {
                var pc = PlayerController.Instance;
                bool free = !DialogueBox.IsOpen && !HUD.IsMenuOpen && !HUD.Hidden && !TitleScreen.Active &&
                            (HelixController.Instance == null || !HelixController.Instance.IsOut) && (pc == null || !pc.IsOnBoat);
                if (free && pc != null && Vector3.Distance(pc.transform.position, transform.position) < 25f)
                {
                    if (DialogueBox.Open(displayName, lines, nameColor, this, voicePitch)) yield break;
                }
                yield return null;
            }
        }

        private IEnumerator FarewellRoutine()
        {
            _busy = true;
            yield return new WaitForSeconds(Mathf.Max(0f, farewellDelay));
            // Wait out the jar's own little cutscene (it locks Asa's input for a moment).
            for (float w = 0f; w < 6f && (DialogueBox.IsOpen || HUD.Hidden); w += Time.deltaTime) yield return null;

            if (farewellCameraStart != Vector3.zero || farewellCameraEnd != Vector3.zero)
                ThirdPersonCamera.Instance?.PlayCinematic(transform, farewellCameraStart, farewellCameraEnd, 1.9f, 5.5f);
            GameAudio.Play(GameAudio.Sfx.HuskWindup, transform.position, 0.8f, 0.5f);
            if (_mist != null) for (int i = 0; i < mistPoints.Length; i++) EmitMist(mistPoints[i], 2, 1.6f);

            bool closed = false;
            bool opened = false;
            if (farewellLines != null && farewellLines.Length > 0)
            {
                for (float w = 0f; w < 4f && !opened; w += Time.deltaTime)
                {
                    opened = DialogueBox.Open(displayName, farewellLines, nameColor, this, voicePitch, () => closed = true);
                    if (!opened) yield return null;
                }
                if (!opened)
                {
                    HUD.Caption("[" + displayName + ": " + farewellLines[0] + "]", 4f);
                    VoiceLines.Speak(displayName, farewellLines[0]);
                }
            }
            if (opened)
                for (float w = 0f; w < 40f && !closed; w += Time.unscaledDeltaTime) yield return null;
            else
                yield return new WaitForSeconds(2.5f);

            // Vanish: the fog swells and swallows him.
            GameAudio.Play(GameAudio.Sfx.WispOrb, transform.position, 0.7f, 0.6f);
            ThirdPersonCamera.Instance?.Shake(0.06f);
            GameFX.Ring(transform.position + Vector3.up * 0.4f, new Color(0.55f, 0.52f, 0.62f), 3.5f, 56, 0.7f);
            if (_fog != null)
            {
                var em = _fog.emission;
                em.rateOverTime = fogRate * 5f;
                _fog.Emit(40);
            }
            if (_mist != null) for (int i = 0; i < mistPoints.Length; i++) EmitMist(mistPoints[i], 3, 2f);
            for (float t = 0f; t < 1.4f; t += Time.deltaTime)
            {
                _vis = 1f - Mathf.SmoothStep(0f, 1f, t / 1.4f);
                ApplyVisibility();
                yield return null;
            }
            _vis = 0f;
            _gone = true;
            ApplyVisibility();
            if (_fog != null)
            {
                var em = _fog.emission;
                em.rateOverTime = 0f;
            }
            _busy = false;
        }

        // ------------------------------------------------------------ look

        private void ApplyVisibility()
        {
            float e = _vis * _vis * (3f - 2f * _vis);
            if (body != null)
            {
                bool on = e > 0.002f;
                if (body.gameObject.activeSelf != on) body.gameObject.SetActive(on);
            }
            if (_fog != null)
            {
                var em = _fog.emission;
                if (!_farewell) em.enabled = e > 0.5f;
            }
        }

        private void Animate(float dt, bool talking)
        {
            float t = Time.time + _seed;
            float e = _vis * _vis * (3f - 2f * _vis);

            if (body != null && body.gameObject.activeSelf)
            {
                float bob = Mathf.Sin(t * bobSpeed * Mathf.PI * 2f * 0.5f) * bobHeight;
                float breath = Mathf.Sin(t * 0.32f * Mathf.PI * 2f) * breathAmount;
                float sway = Mathf.Sin(t * 0.55f) * swayDegrees;
                float sway2 = Mathf.Sin(t * 0.37f + 1.3f) * swayDegrees * 0.6f;
                // Appearing rises from a little below; vanishing sinks and thins into the fog.
                Vector3 pos = _bodyPos + new Vector3(0f, bob - (1f - e) * 0.45f, 0f);
                float wide = Mathf.Lerp(0.7f, 1f, e);
                body.localPosition = pos;
                body.localScale = Vector3.Scale(_bodyScale, new Vector3(wide * (1f + breath * 0.5f), Mathf.Max(0.001f, e) * (1f + breath), wide * (1f + breath * 0.5f)));
                body.localRotation = _bodyRot * Quaternion.Euler(sway2, 0f, sway);
            }

            for (int i = 0; i < swayParts.Length; i++)
            {
                if (swayParts[i] == null) continue;
                float ph = t * swayPartSpeed + i * 1.37f;
                swayParts[i].localRotation = _swayRest[i] * Quaternion.Euler(Mathf.Sin(ph) * swayPartDegrees, 0f, Mathf.Cos(ph * 0.8f) * swayPartDegrees * 0.6f);
            }

            if (spinner != null)
            {
                _spin += spinSpeed * dt;
                spinner.localRotation = _spinRest * Quaternion.AngleAxis(_spin, spinAxis.sqrMagnitude > 1e-6f ? spinAxis.normalized : Vector3.forward);
            }

            // Glows breathe; everything fades with the appearance.
            for (int i = 0; i < glows.Length; i++)
            {
                var r = glows[i];
                if (r == null) continue;
                float k = 1f + glowPulse * Mathf.Sin(t * glowSpeed + i * 0.7f);
                Color c = _glowBase[i] * k;
                c.a = _glowBase[i].a * e;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(ColorId, c);
                r.SetPropertyBlock(_mpb);
            }
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                lights[i].intensity = _lightBase[i] * e * (1f + glowPulse * 0.6f * Mathf.Sin(t * glowSpeed + 0.4f));
            }

            Blink(dt);
            AnimateTalk(dt, talking);
        }

        private void Blink(float dt)
        {
            if (eyes.Length == 0 && lids.Length == 0) return;
            if (_blinkT < 0f && Time.time >= _blinkAt) _blinkT = 0f;
            float open = 1f;
            if (_blinkT >= 0f)
            {
                _blinkT += dt;
                open = Mathf.Abs(_blinkT / 0.08f - 1f);
                if (_blinkT >= 0.16f)
                {
                    open = 1f;
                    _blinkT = -1f;
                    _blinkAt = Time.time + (Random.value < 0.15f ? 0.25f : Random.Range(2.5f, 6f));
                }
            }
            for (int i = 0; i < eyes.Length; i++)
            {
                if (eyes[i] == null) continue;
                var s = _eyeScale[i];
                eyes[i].localScale = new Vector3(s.x, s.y * Mathf.Max(open, 0.1f), s.z);
            }
            float shut = Mathf.Clamp01((1f - Mathf.Max(open, 0.1f)) / 0.9f);
            for (int i = 0; i < lids.Length; i++)
                if (lids[i] != null) lids[i].localPosition = _lidPos[i] + _lidRot[i] * new Vector3(0f, -shut * lidDrop, shut * lidForward);
        }

        private void AnimateTalk(float dt, bool talking)
        {
            bool typing = talking && DialogueBox.IsSpeaking;
            float now = Time.unscaledTime;
            // A recorded voice drives the mouth by its loudness; otherwise syllables flap while the text types.
            if (typing && DialogueBox.IsVoiced) _syllable = DialogueBox.VoiceLevel;
            else if (typing && now >= _nextSyllable)
            {
                float r = Random.value;
                _syllable = r < 0.2f ? 0f : r < 0.5f ? Random.Range(0.35f, 0.6f) : Random.Range(0.7f, 1f);
                _nextSyllable = now + Random.Range(0.08f, 0.17f);
            }
            _mouthAmount = Mathf.Lerp(_mouthAmount, typing ? _syllable : 0f, 1f - Mathf.Exp(-28f * dt));
            _talkBlend = Mathf.MoveTowards(_talkBlend, talking ? 1f : 0f, dt * 3f);

            bool showOpen = mouthOpen != null && _mouthAmount > 0.2f;
            if (mouthOpen != null)
            {
                if (mouthOpen.activeSelf != showOpen) mouthOpen.SetActive(showOpen);
                if (showOpen)
                    mouthOpen.transform.localScale = new Vector3(_mouthOpenScale.x * (0.85f + 0.15f * _mouthAmount), _mouthOpenScale.y * (0.35f + 0.65f * _mouthAmount), _mouthOpenScale.z);
            }
            if (mouthClosed != null && mouthClosed.activeSelf == showOpen) mouthClosed.SetActive(!showOpen);

            if (head != null)
            {
                float t = now + _seed;
                float nod = Mathf.Sin(t * 6.1f) * 2.5f * _mouthAmount + _talkBlend * 2f;
                float tilt = Mathf.Sin(t * 0.9f) * 3f * _talkBlend + Mathf.Sin(t * 0.31f) * 1.5f;
                head.localRotation = _headRot * Quaternion.Euler(nod, 0f, tilt);
            }
        }

        // ------------------------------------------------------------ conductor

        private static readonly Vector2[] BeatPattern =
        {
            new Vector2(1f, 0f),     // 1: down
            new Vector2(0.2f, -1f),  // 2: across the body
            new Vector2(0.35f, 1f),  // 3: out to the side
            new Vector2(-0.8f, 0.1f) // 4: up
        };

        private void Conduct()
        {
            if (_gone || _vis < 0.05f) return;
            float phase;
            int beat;
            var gs = GameSession.Instance;
            if (gs != null && gs.Beat != null)
            {
                phase = gs.Beat.BeatPhase;
                beat = gs.Beat.BeatIndex;
            }
            else
            {
                float b = Time.time * 1.5f;
                beat = Mathf.FloorToInt(b);
                phase = b - beat;
            }

            if (baton != null)
            {
                int i = ((beat % 4) + 4) % 4;
                Vector2 from = BeatPattern[(i + 3) % 4], to = BeatPattern[i];
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(phase / 0.4f));
                Vector2 p = Vector2.Lerp(from, to, u);
                float snap = Mathf.Exp(-phase * 7f) * 0.35f; // a little flick on the beat
                baton.localRotation = _batonRot * Quaternion.Euler(p.x * batonSwing * (1f + snap), p.y * batonSwing * 0.8f, 0f);
            }

            if (beat != _lastBeat)
            {
                bool first = _lastBeat == int.MinValue;
                _lastBeat = beat;
                if (!first && _mist != null && mistPoints.Length > 0 && (beat & 1) == 0)
                {
                    int n = Mathf.Min(3, mistPoints.Length);
                    for (int k = 0; k < n; k++) EmitMist(mistPoints[Random.Range(0, mistPoints.Length)], 1, 1f);
                }
            }
        }

        private void EmitMist(Transform at, int count, float sizeMul)
        {
            if (_mist == null || at == null) return;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = at.position + Random.insideUnitSphere * 0.03f;
                ep.velocity = at.up * Random.Range(0.35f, 0.7f) + Random.insideUnitSphere * 0.12f;
                ep.startSize = Random.Range(0.25f, 0.45f) * sizeMul;
                ep.startLifetime = Random.Range(1.6f, 2.6f);
                ep.startColor = mistColour;
                ep.rotation = Random.Range(0f, 360f);
                _mist.Emit(ep, 1);
            }
        }

        // ------------------------------------------------------------ particles

        private ParticleSystem BuildFog()
        {
            var ps = CreateMist(transform, fxMaterial, "Creeping Fog", new Vector3(0f, 0.1f, 0f), 120);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(fogSize.x, fogSize.y);
            main.startColor = fogColour;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.005f;
            var em = ps.emission; em.enabled = true; em.rateOverTime = fogRate;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = fogRadius;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            FadeInOut(ps, 0.25f, 1.6f);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.18f; noise.frequency = 0.3f;
            ps.Play();
            return ps;
        }

        private ParticleSystem BuildMist()
        {
            var ps = CreateMist(transform, fxMaterial, "Pipe Mist", Vector3.zero, 80);
            var em = ps.emission; em.enabled = false;   // emitted by hand on the beat
            var shape = ps.shape; shape.enabled = false;
            FadeInOut(ps, 0.2f, 2.2f);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.12f; noise.frequency = 0.6f;
            ps.Play();
            return ps;
        }

        /// <summary>Fades particles in, then out, and grows them by <paramref name="grow"/> over their life.</summary>
        public static void FadeInOut(ParticleSystem ps, float fadeIn, float grow)
        {
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, Mathf.Clamp(fadeIn, 0.05f, 0.9f)), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, Mathf.Max(0.6f, grow))));
        }

        private static readonly Dictionary<Material, Material> MistMats = new Dictionary<Material, Material>();
        private static Texture2D _puff;

        /// <summary>
        /// A stopped, looping, world-space billboard particle system with a soft wispy puff on the given
        /// alpha-blended material (Hush Sentry smoke, the Maestro's fog). Configure it, then Play.
        /// </summary>
        public static ParticleSystem CreateMist(Transform parent, Material baseMaterial, string name, Vector3 localPos, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(8, maxParticles);
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = MistMaterial(baseMaterial);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = 2f;
            return ps;
        }

        private static Material MistMaterial(Material baseMaterial)
        {
            if (baseMaterial == null) return null;
            if (MistMats.TryGetValue(baseMaterial, out var m) && m != null) return m;
            if (_puff == null) _puff = PuffTexture(64);
            m = new Material(baseMaterial) { name = baseMaterial.name + " (puff)" };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", _puff);
            m.mainTexture = _puff;
            MistMats[baseMaterial] = m;
            return m;
        }

        /// <summary>A soft round puff with a little wispy noise in it.</summary>
        private static Texture2D PuffTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Cast Mist Puff", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float n = Mathf.PerlinNoise(x * 0.11f + 3.1f, y * 0.11f + 7.3f) * 0.6f + Mathf.PerlinNoise(x * 0.27f, y * 0.27f + 1.9f) * 0.4f;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a) * Mathf.Lerp(0.55f, 1f, n);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.5f, 1f, 0.9f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, talkRange);
        }
    }
}
