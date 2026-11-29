using System.Collections;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The Moralith: an ancient sea dragon, guardian of deep truths, who lives in a deep spot out at sea.
    /// Normally it lies submerged, given away only by slow ripples and now and then a coil breaking the
    /// surface. When Asa sails close it rises: the sea trembles, it heaves up through a storm of spray,
    /// its eyes flare cyan, it looks down at the boat and speaks (a camera shot the first time). While it is
    /// up, Interact on the boat talks to it again; after a while it slowly sinks back. Having met it is saved
    /// through <see cref="WorldFlags"/>.
    ///
    /// The rig is built by the scene builder: a rising Body (neck spine, head and jaw, coils and tail), a
    /// separate breach coil for surfacing while submerged, ripple rings on the water, eye glow renderers and
    /// sway pivots for fins and seaweed. Nothing on it has a collider (the boat and map raycasts ignore it).
    /// Runs before the boat so that the Interact press that opens a talk can't also try to go ashore.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class Moralith : MonoBehaviour, IWorldFlag
    {
        public static Moralith Instance { get; private set; }

        [Header("Rig (assigned by the builder)")]
        [Tooltip("Everything that rises and sinks (neck, head, coils, tail). Local y 0 = risen.")]
        public Transform body;
        [Tooltip("Yaw pivot at the base of the neck (under water).")]
        public Transform neckRoot;
        [Tooltip("The neck spine, base to head (a skinned neck follows these).")]
        public Transform[] spine;
        public Transform head;
        [Tooltip("Lower jaw pivot (opens around its local X).")]
        public Transform jaw;
        public Transform[] coils;
        public Transform tail;
        public Transform tailFin;
        [Tooltip("A lone coil (outside the Body) that breaks the surface now and then while submerged.")]
        public Transform breachCoil;
        public Transform[] fins;
        public Transform[] seaweed;
        public Renderer[] eyes;
        public Transform[] eyeHalos;
        public Light eyeLight;
        [Tooltip("Camera framing anchor at sea level (turned to face the boat for each shot).")]
        public Transform cineAnchor;
        [Tooltip("Flat foam rings on the water (scaled and faded at runtime).")]
        public Transform[] ripples;
        [Tooltip("Where the body meets the sea when risen (spray points, children of the Body).")]
        public Transform[] waterline;
        [Tooltip("Small detail (scales, spikes, barnacles, seaweed, teeth) switched off beyond lodDistance.")]
        public GameObject[] detail;

        [Header("Behaviour")]
        public float riseRadius = 90f;
        public float talkRadius = 80f;
        [Tooltip("Asa has to sail this far away before it will rise again.")]
        public float rearmRadius = 150f;
        public float submergedDepth = 38f;
        public float riseTime = 6.5f;
        public float sinkTime = 9f;
        [Tooltip("Seconds it stays up after a talk before sinking back.")]
        public float lingerTime = 25f;
        public float lodDistance = 300f;
        public float jawRest = 16f;
        public float jawRoar = 38f;
        public float maxNeckYaw = 70f;
        [Tooltip("Degrees the upper neck bends forward over the boat while it looks down.")]
        public float neckLean = 22f;
        public string flagId = "moralith:met";
        public Color nameColour = new Color(0.45f, 0.95f, 1f);
        public Color eyeColour = new Color(0.35f, 0.95f, 1f);

        public enum State { Submerged, Rising, Risen, Sinking }
        public State Current => _state;
        public bool Met { get; private set; }

        // IWorldFlag
        public string FlagId => flagId;
        public bool FlagSet => Met;
        public void RestoreFlag() { Met = true; }

        private State _state = State.Submerged;
        private bool _busy, _armed = true, _lockedPlayer;
        private float _rise;               // 0 = submerged, 1 = risen
        private float _lingerUntil;
        private float _look, _lookTarget;  // head tracking weight
        private float _yaw;                // neck yaw (deg)
        private float _eye, _eyeTarget = 0.15f;
        private float _roar, _roarTarget;
        private float _jaw;
        private float _shown = -1f;        // body active state cache
        private int _talks;

        private Quaternion[] _spineRest, _finRest, _weedRest, _coilRestRot;
        private Vector3[] _coilRest;
        private Quaternion _headRest = Quaternion.identity, _jawRest = Quaternion.identity, _tailRest = Quaternion.identity, _tailFinRest = Quaternion.identity;
        private Quaternion _neckRootRest = Quaternion.identity;
        private Vector3 _bodyRest;
        private Material[] _eyeMats;
        private float _eyeBase = 3f;
        private Vector3[] _haloScale;

        // Ripples.
        private Material[] _rippleMats;
        private float[] _rippleAge, _rippleLife, _rippleR0, _rippleR1, _rippleAlpha;
        private int _nextRipple;
        private float _nextAmbientRipple;
        private float _nextSpray;

        // Breaching.
        private float _nextBreach = 8f, _breachT = -1f;
        private const float BreachTime = 7.5f;
        private Vector3 _breachFrom, _breachDir;
        private bool _breachSplashed;

        private float _nextLod;
        private bool _detailOn = true;

        private static readonly string[] FirstLines =
        {
            "Be still, small singer. Do not fear the deep. I am the Moralith, and I have kept these waters since the first tide learned its song.",
            "Beneath your boat the sea is never silent. Whales hum the low notes, the currents carry the high ones, and the coral keeps the time. These are the songs of the deep, and they remember everything.",
            "But the Maestro has hushed the world above. His silence spreads like ink in water, and even down here I feel the old harmonies thinning.",
            "So hear the oldest truth I guard: silence can cover a song, but it can never unmake one. Every heart holds a song. Even his.",
            "Carry the Helix and listen before you strike. Free what the silence has taken, one heart at a time.",
            "And when your courage runs low, sail out to the deep water and remember: the sea is still singing for you.",
        };

        private static readonly string[][] AgainLines =
        {
            new[]
            {
                "You return, little singer. The deep has been humming of you.",
                "Remember: every heart holds a song. The silence only teaches us to listen harder.",
            },
            new[]
            {
                "The Maestro conducts a silence, not a song. But no orchestra can play with every instrument shut away.",
                "Find the hearts he has hushed and give them back their voices. That is how the silence ends.",
            },
            new[]
            {
                "Listen... can you hear it under the waves? The songs of the deep are older than the Maestro, and they will outlast him.",
                "Go on, singer. The tide is with you.",
            },
        };

        // ------------------------------------------------------------ setup

        private void Awake()
        {
            Instance = this;
            if (body != null) _bodyRest = body.localPosition;
            if (neckRoot != null) _neckRootRest = neckRoot.localRotation;
            _spineRest = RestRotations(spine);
            _finRest = RestRotations(fins);
            _weedRest = RestRotations(seaweed);
            _coilRestRot = RestRotations(coils);
            _coilRest = new Vector3[coils != null ? coils.Length : 0];
            for (int i = 0; i < _coilRest.Length; i++) if (coils[i] != null) _coilRest[i] = coils[i].localPosition;
            if (head != null) _headRest = head.localRotation;
            if (jaw != null) _jawRest = jaw.localRotation;
            if (tail != null) _tailRest = tail.localRotation;
            if (tailFin != null) _tailFinRest = tailFin.localRotation;

            // Eye glow: one runtime copy shared by both eyes, so the flare can brighten it.
            if (eyes != null && eyes.Length > 0 && eyes[0] != null && eyes[0].sharedMaterial != null)
            {
                var src = eyes[0].sharedMaterial;
                if (src.HasProperty("_Intensity")) _eyeBase = src.GetFloat("_Intensity");
                var mat = new Material(src) { name = src.name + " (Moralith runtime)" };
                _eyeMats = new[] { mat };
                foreach (var r in eyes) if (r != null) r.sharedMaterial = mat;
            }
            _haloScale = new Vector3[eyeHalos != null ? eyeHalos.Length : 0];
            for (int i = 0; i < _haloScale.Length; i++) if (eyeHalos[i] != null) _haloScale[i] = eyeHalos[i].localScale;
            if (eyeLight != null) { eyeLight.intensity = 0f; eyeLight.enabled = false; }

            int n = ripples != null ? ripples.Length : 0;
            _rippleMats = new Material[n];
            _rippleAge = new float[n]; _rippleLife = new float[n]; _rippleR0 = new float[n]; _rippleR1 = new float[n]; _rippleAlpha = new float[n];
            for (int i = 0; i < n; i++)
            {
                _rippleAge[i] = -1f;
                if (ripples[i] == null) continue;
                var r = ripples[i].GetComponent<Renderer>();
                if (r != null && r.sharedMaterial != null)
                {
                    _rippleMats[i] = new Material(r.sharedMaterial) { name = "Moralith Ripple (runtime)" };
                    r.sharedMaterial = _rippleMats[i];
                }
                ripples[i].gameObject.SetActive(false);
            }

            if (breachCoil != null) breachCoil.gameObject.SetActive(false);
            _rise = 0f;
            ApplyBodyHeight(0f);
            _nextBreach = Time.time + Random.Range(6f, 12f);
        }

        private static Quaternion[] RestRotations(Transform[] ts)
        {
            var r = new Quaternion[ts != null ? ts.Length : 0];
            for (int i = 0; i < r.Length; i++) r[i] = ts[i] != null ? ts[i].localRotation : Quaternion.identity;
            return r;
        }

        private void OnEnable() { WorldFlags.Register(this); }

        private void OnDisable()
        {
            WorldFlags.Unregister(this);
            if (_lockedPlayer && PlayerController.Instance != null) PlayerController.Instance.InputLocked = false;
            _lockedPlayer = false;
            _busy = false;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_eyeMats != null) foreach (var m in _eyeMats) if (m != null) Destroy(m);
            if (_rippleMats != null) foreach (var m in _rippleMats) if (m != null) Destroy(m);
        }

        // ------------------------------------------------------------ queries

        /// <summary>The Moralith if pressing Interact now would talk to it (Asa on the boat, close, it is up).</summary>
        public static Moralith FindTalkable(PlayerController player)
        {
            var m = Instance;
            return m != null && m.CanTalk(player) ? m : null;
        }

        public bool CanTalk(PlayerController pc)
        {
            if (pc == null || !pc.IsOnBoat || pc.InputLocked) return false;
            if (_state != State.Risen || _busy || !isActiveAndEnabled) return false;
            if (TitleScreen.Active || HUD.IsMenuOpen || DialogueBox.IsOpen || SunkenTreasure.HaulInProgress) return false;
            return FlatDistance(pc.transform.position) < talkRadius;
        }

        private float FlatDistance(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private Vector3 TargetPoint()
        {
            var boat = WorldQuery.OccupiedBoat();
            if (boat != null) return boat.transform.position + Vector3.up * 1.2f;
            var pc = PlayerController.Instance;
            return pc != null ? pc.transform.position + Vector3.up * 1f : transform.position + transform.forward * 40f;
        }

        // ------------------------------------------------------------ behaviour

        private void Update()
        {
            float dt = Time.deltaTime;
            var pc = PlayerController.Instance;
            float dist = pc != null ? FlatDistance(pc.transform.position) : float.MaxValue;

            if (!_armed && _state == State.Submerged && dist > rearmRadius) _armed = true;

            switch (_state)
            {
                case State.Submerged:
                    if (_armed && pc != null && pc.IsOnBoat && dist < riseRadius && !pc.InputLocked && !TitleScreen.Active &&
                        !HUD.IsMenuOpen && !DialogueBox.IsOpen && !SunkenTreasure.HaulInProgress &&
                        !(ThirdPersonCamera.Instance != null && ThirdPersonCamera.Instance.InCinematic))
                    {
                        StartCoroutine(RiseRoutine(!Met));
                        break;
                    }
                    UpdateBreach(dt);
                    if (Time.time >= _nextAmbientRipple)
                    {
                        _nextAmbientRipple = Time.time + Random.Range(2.6f, 4.2f);
                        if (NearCamera(500f)) SpawnRipple(transform.position + new Vector3(Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f)), 2f, Random.Range(11f, 16f), 4.5f, 0.32f);
                    }
                    break;

                case State.Risen:
                    if (!_busy)
                    {
                        if (CanTalk(pc) && Time.frameCount != DialogueBox.LastClosedFrame && GameInput.Current.InteractPressed)
                        {
                            StartCoroutine(TalkRoutine(false));
                            break;
                        }
                        if (dist > rearmRadius) _lingerUntil = Mathf.Min(_lingerUntil, Time.time + 2f);
                        if (Time.time >= _lingerUntil && !DialogueBox.IsOpen) StartCoroutine(SinkRoutine());
                    }
                    WaterlineSpray(0.35f, 0.7f, 1.4f);
                    break;
            }

            UpdateRipples(dt);
            UpdateLod();
        }

        private bool NearCamera(float range)
        {
            var cam = Camera.main;
            return cam == null || (cam.transform.position - transform.position).sqrMagnitude < range * range;
        }

        private IEnumerator RiseRoutine(bool firstMeeting)
        {
            _busy = true;
            _armed = false;
            _state = State.Rising;
            var pc = PlayerController.Instance;
            var boat = WorldQuery.OccupiedBoat();
            if (breachCoil != null) breachCoil.gameObject.SetActive(false);
            _breachT = -1f;

            // Still hidden in the deep: turn to face the boat (head tracking does the rest).
            Vector3 to = TargetPoint() - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 1f) transform.rotation = Quaternion.LookRotation(to.normalized) * Quaternion.Euler(0f, Random.Range(-18f, 18f), 0f);
            _yaw = 0f;

            if (firstMeeting && pc != null && !pc.InputLocked) { pc.InputLocked = true; _lockedPlayer = true; }
            if (firstMeeting && boat != null && boat.Model != null) boat.Model.LowerSail();

            // The sea trembles.
            if (firstMeeting) HUD.ShowMessage("The sea begins to tremble...", 2.2f);
            GameAudio.Play(GameAudio.Sfx.ThunderFar, Vector3.zero, 0.85f, 0.5f);
            Vector3 c = WaterAt(transform.position);
            SpawnRipple(c, 3f, 26f, 3.2f, 0.7f);
            GameFX.Ring(c + Vector3.up * 0.3f, new Color(0.75f, 0.95f, 1f), 9f, 64, 1.1f);
            float lead = firstMeeting ? 1.8f : 1.0f;
            if (firstMeeting) AimShot(new Vector3(-20f, 3.5f, 0.62f), new Vector3(15f, 2.5f, 0.5f), 13f, lead + riseTime + 2.6f);
            for (float t = 0f; t < lead; t += Time.deltaTime)
            {
                ThirdPersonCamera.Instance?.Shake(0.05f + 0.06f * t / lead);
                if (Time.time >= _nextSpray) { _nextSpray = Time.time + 0.35f; SurfSpray.Instance?.Burst(c + Random.insideUnitSphere * 5f, Random.onUnitSphere, 3f, 0.5f); }
                yield return null;
            }

            // It rises through a storm of spray.
            GameAudio.Play(GameAudio.Sfx.Splash, Vector3.zero, 1f, 0.45f);
            GameAudio.Play(GameAudio.Sfx.WardenRoar, Vector3.zero, 0.6f, 0.38f);
            float rt = firstMeeting ? riseTime : riseTime * 0.75f;
            bool bigRing = false;
            float nextBoatSplash = 0f;
            for (float t = 0f; t < rt; t += Time.deltaTime)
            {
                float u = t / rt;
                _rise = 1f - Mathf.Pow(1f - u, 2.4f); // fast out of the water, slowing as it towers up
                _lookTarget = u > 0.55f ? 1f : 0f;
                ThirdPersonCamera.Instance?.Shake(Mathf.Lerp(0.42f, 0.08f, u));
                WaterlineSpray(1f, 0.08f, 0.16f);
                if (!bigRing && u > 0.3f)
                {
                    bigRing = true;
                    SpawnRipple(c, 6f, 42f, 4f, 0.85f);
                    GameFX.Ring(c + Vector3.up * 0.4f, new Color(0.9f, 1f, 1f), 14f, 72, 1.4f);
                    GameAudio.Play(GameAudio.Sfx.DolphinSplash, Vector3.zero, 1f, 0.5f);
                }
                // The swell reaches the boat: spray over the bow and a jolt.
                if (boat != null && t >= nextBoatSplash && u > 0.25f && u < 0.85f)
                {
                    nextBoatSplash = t + 0.55f;
                    Vector3 bp = boat.transform.position;
                    Vector3 outward = bp - transform.position; outward.y = 0f;
                    SurfSpray.Instance?.Burst(WaterAt(bp) - outward.normalized * 1.2f, -outward, 2.5f, 0.9f);
                    ThirdPersonCamera.Instance?.Shake(0.22f);
                }
                yield return null;
            }
            _rise = 1f;
            _state = State.Risen;
            _lookTarget = 1f;

            // Its eyes flare and it roars.
            _eyeTarget = 1f;
            _roarTarget = 1f;
            if (eyes != null)
                foreach (var e in eyes)
                    if (e != null) GameFX.Sparks(e.transform.position, e.transform.position - (head != null ? head.forward : Vector3.forward), eyeColour, 24, 5f);
            GameAudio.Play(GameAudio.Sfx.WardenRoar, Vector3.zero, 1f, 0.42f);
            GameAudio.Play(GameAudio.Sfx.Thunder, Vector3.zero, 0.35f, 0.45f);
            ThirdPersonCamera.Instance?.Shake(0.35f);
            for (float t = 0f; t < 1.7f; t += Time.deltaTime) yield return null;
            _roarTarget = 0f;
            _eyeTarget = 0.6f;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime) yield return null;

            if (firstMeeting)
            {
                yield return TalkBody(true);
                if (_lockedPlayer && pc != null && !DialogueBox.IsOpen) pc.InputLocked = false;
                _lockedPlayer = false;
                HUD.ShowMessage($"Press {GameInput.InteractKey} to speak with the Moralith again.", 3f);
            }
            else HUD.ShowMessage($"The Moralith rises from the deep. Press {GameInput.InteractKey} to speak with it.", 3f);

            _eyeTarget = 0.4f;
            _lingerUntil = Time.time + lingerTime;
            _busy = false;
        }

        private IEnumerator TalkRoutine(bool first)
        {
            _busy = true;
            yield return TalkBody(first);
            _lingerUntil = Time.time + lingerTime;
            _busy = false;
        }

        private IEnumerator TalkBody(bool first)
        {
            string[] lines = first ? FirstLines : AgainLines[_talks++ % AgainLines.Length];
            _eyeTarget = 0.85f;
            _lookTarget = 1f;
            // Placeholder voice: a deep, slowed rumble under the first words.
            GameAudio.Play(GameAudio.Sfx.WardenRoar, Vector3.zero, 0.5f, 0.5f);

            // Hold a shot over the boat, looking up at it.
            float d = 60f;
            var boat = WorldQuery.OccupiedBoat();
            if (boat != null) d = FlatDistance(boat.transform.position);
            Vector3 shot = new Vector3(-6.5f, 4.5f, Mathf.Max(18f, d - 11f));
            AimShot(shot, shot + new Vector3(1.5f, 0.6f, -2f), 15f, 60f, relativeZ: false);

            bool done = false;
            if (DialogueBox.Open("The Moralith", lines, nameColour, this, 0.5f, () => done = true))
            {
                while (!done) yield return null;
            }
            else
            {
                HUD.ShowMessage(lines[0], 4f);
                for (float t = 0f; t < 4f; t += Time.deltaTime) yield return null;
            }
            if (first) Met = true;
            ReleaseShot();
            _eyeTarget = 0.4f;
        }

        private IEnumerator SinkRoutine()
        {
            _busy = true;
            _state = State.Sinking;
            _eyeTarget = 0.15f;
            _lookTarget = 0.4f;
            GameAudio.Play(GameAudio.Sfx.ThunderFar, Vector3.zero, 0.5f, 0.45f);
            Vector3 c = WaterAt(transform.position);
            SpawnRipple(c, 4f, 30f, 5f, 0.5f);
            for (float t = 0f; t < sinkTime; t += Time.deltaTime)
            {
                float u = t / sinkTime;
                _rise = 1f - Mathf.SmoothStep(0f, 1f, u);
                if (u > 0.5f) _lookTarget = 0f;
                WaterlineSpray(0.5f, 0.3f, 0.6f);
                yield return null;
            }
            _rise = 0f;
            _state = State.Submerged;
            SpawnRipple(c, 2f, 20f, 4f, 0.45f);
            _nextBreach = Time.time + Random.Range(10f, 16f);
            _busy = false;
        }

        // ------------------------------------------------------------ camera

        /// <summary>A camera shot from the boat's side of the dragon. With relativeZ, z offsets are a fraction of the boat distance.</summary>
        private void AimShot(Vector3 start, Vector3 end, float lookHeight, float duration, bool relativeZ = true)
        {
            var cam = ThirdPersonCamera.Instance;
            if (cam == null || cineAnchor == null) return;
            Vector3 to = TargetPoint() - transform.position;
            to.y = 0f;
            float d = Mathf.Max(20f, to.magnitude);
            cineAnchor.position = new Vector3(transform.position.x, WaterAt(transform.position).y, transform.position.z);
            if (to.sqrMagnitude > 0.01f) cineAnchor.rotation = Quaternion.LookRotation(to.normalized);
            if (relativeZ) { start.z *= d; end.z *= d; }
            cam.PlayCinematic(cineAnchor, start, end, lookHeight, duration);
        }

        /// <summary>Ends a held shot (a zero-length cinematic hands the camera straight back).</summary>
        private void ReleaseShot()
        {
            var cam = ThirdPersonCamera.Instance;
            if (cam == null || cineAnchor == null || !cam.InCinematic) return;
            Vector3 off = cineAnchor.InverseTransformPoint(cam.transform.position);
            cam.PlayCinematic(cineAnchor, off, off, 15f, 0.01f);
        }

        // ------------------------------------------------------------ water

        private static Vector3 WaterAt(Vector3 p)
        {
            float h = OceanSystem.Instance != null ? OceanSystem.Instance.HeightAt(p) : 0f;
            return new Vector3(p.x, h, p.z);
        }

        private void WaterlineSpray(float power, float minGap, float maxGap)
        {
            if (waterline == null || waterline.Length == 0 || Time.time < _nextSpray) return;
            _nextSpray = Time.time + Random.Range(minGap, maxGap);
            if (SurfSpray.Instance == null || !NearCamera(400f)) return;
            var w = waterline[Random.Range(0, waterline.Length)];
            if (w == null) return;
            Vector3 p = WaterAt(w.position);
            Vector3 outward = w.position - transform.position; outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f) outward = Random.onUnitSphere;
            SurfSpray.Instance.Burst(p + Random.insideUnitSphere * 1.5f, outward, Mathf.Lerp(3f, 10f, power), power);
        }

        private void SpawnRipple(Vector3 at, float r0, float r1, float life, float alpha)
        {
            if (ripples == null || ripples.Length == 0) return;
            int i = _nextRipple;
            _nextRipple = (_nextRipple + 1) % ripples.Length;
            if (ripples[i] == null) return;
            ripples[i].position = WaterAt(at) + Vector3.up * 0.35f;
            ripples[i].rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            _rippleAge[i] = 0f;
            _rippleLife[i] = Mathf.Max(0.5f, life);
            _rippleR0[i] = r0;
            _rippleR1[i] = r1;
            _rippleAlpha[i] = alpha;
            ripples[i].gameObject.SetActive(true);
        }

        private void UpdateRipples(float dt)
        {
            if (ripples == null) return;
            for (int i = 0; i < ripples.Length; i++)
            {
                if (ripples[i] == null || _rippleAge[i] < 0f) continue;
                _rippleAge[i] += dt;
                float u = _rippleAge[i] / _rippleLife[i];
                if (u >= 1f) { _rippleAge[i] = -1f; ripples[i].gameObject.SetActive(false); continue; }
                float r = Mathf.Lerp(_rippleR0[i], _rippleR1[i], 1f - (1f - u) * (1f - u));
                ripples[i].localScale = new Vector3(r, 1f, r);
                Vector3 p = ripples[i].position;
                p.y = WaterAt(p).y + 0.35f;
                ripples[i].position = p;
                var m = _rippleMats[i];
                if (m != null)
                {
                    float a = _rippleAlpha[i] * Mathf.SmoothStep(0f, 1f, Mathf.Min(u / 0.12f, 1f)) * (1f - u);
                    var col = new Color(1f, 1f, 1f, a);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", col);
                }
            }
        }

        // ------------------------------------------------------------ breaching coil

        private void UpdateBreach(float dt)
        {
            if (breachCoil == null) return;
            if (_breachT < 0f)
            {
                if (Time.time < _nextBreach) return;
                _nextBreach = Time.time + Random.Range(11f, 19f);
                if (!NearCamera(450f)) return;
                _breachT = 0f;
                _breachSplashed = false;
                float a = Random.Range(0f, Mathf.PI * 2f);
                _breachFrom = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(4f, 18f);
                float yaw = Random.Range(0f, 360f);
                _breachDir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                breachCoil.rotation = Quaternion.Euler(0f, yaw, 0f);
                breachCoil.gameObject.SetActive(true);
            }
            _breachT += dt;
            float u = _breachT / BreachTime;
            if (u >= 1f) { _breachT = -1f; breachCoil.gameObject.SetActive(false); return; }
            // Up and over, like a loop of a great serpent rolling through the surface, then gone.
            float lift = Mathf.Sin(u * Mathf.PI);
            Vector3 p = transform.position + _breachFrom + _breachDir * Mathf.Lerp(-6f, 6f, u);
            p.y = WaterAt(p).y + Mathf.Lerp(-9f, 0.2f, lift);
            breachCoil.position = p;
            if (!_breachSplashed && lift > 0.55f)
            {
                _breachSplashed = true;
                SpawnRipple(p, 3f, 18f, 4f, 0.6f);
                SurfSpray.Instance?.Burst(WaterAt(p), _breachDir, 6f, 0.6f);
                if (NearCamera(120f)) GameAudio.Play(GameAudio.Sfx.DolphinSplash, p, 0.9f, 0.55f);
            }
        }

        // ------------------------------------------------------------ LOD

        private void UpdateLod()
        {
            if (Time.unscaledTime < _nextLod) return;
            _nextLod = Time.unscaledTime + 0.3f;
            var cam = Camera.main;
            bool on = cam == null || (cam.transform.position - transform.position).sqrMagnitude < lodDistance * lodDistance;
            if (on == _detailOn || detail == null) return;
            _detailOn = on;
            foreach (var g in detail) if (g != null) g.SetActive(on);
        }

        // ------------------------------------------------------------ animation

        private void ApplyBodyHeight(float rise)
        {
            if (body == null) return;
            float y = Mathf.Lerp(-submergedDepth, 0f, rise);
            body.localPosition = _bodyRest + Vector3.up * y;
            float vis = rise > 0.0005f || _state != State.Submerged ? 1f : 0f;
            if (vis != _shown)
            {
                _shown = vis;
                body.gameObject.SetActive(vis > 0.5f);
            }
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            float t = Time.time;
            float k = 1f - Mathf.Exp(-3f * dt);

            // Breathing: a slow heave while it is up.
            float breathe = Mathf.Sin(t * 0.42f) * 0.35f * _rise;
            ApplyBodyHeight(_rise);
            if (body != null && _shown > 0.5f) body.localPosition += Vector3.up * breathe;
            if (_shown < 0.5f) return;

            _look = Mathf.MoveTowards(_look, _lookTarget, dt * 0.6f);
            _roar = Mathf.MoveTowards(_roar, _roarTarget, dt * (_roarTarget > _roar ? 3f : 1.2f));
            _eye = Mathf.MoveTowards(_eye, _eyeTarget, dt * (_eyeTarget > _eye ? 2.5f : 0.8f));

            Vector3 target = TargetPoint();

            // The neck turns at its base towards the boat.
            if (neckRoot != null && body != null)
            {
                Vector3 local = body.InverseTransformDirection(target - neckRoot.position);
                float want = Mathf.Abs(local.x) + Mathf.Abs(local.z) > 0.01f ? Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg : 0f;
                want = Mathf.Clamp(want, -maxNeckYaw, maxNeckYaw) * _look + Mathf.Sin(t * 0.21f) * 6f * (1f - _look);
                _yaw = Mathf.LerpAngle(_yaw, want, 1f - Mathf.Exp(-1.2f * dt));
                neckRoot.localRotation = Quaternion.Euler(0f, _yaw, 0f) * _neckRootRest;
            }

            // The spine sways like something floating in a current, and the upper neck bends over the boat.
            if (spine != null)
            {
                int n = spine.Length;
                float flat = Vector3.ProjectOnPlane(target - transform.position, Vector3.up).magnitude;
                float leanK = Mathf.Clamp01(1.4f - flat / 90f); // lean further over a close boat
                for (int i = 0; i < n; i++)
                {
                    if (spine[i] == null) continue;
                    float f = n > 1 ? i / (float)(n - 1) : 0f;
                    float sway = 0.6f + 0.4f * _rise;
                    float pitch = Mathf.Sin(t * 0.55f - i * 0.33f) * 1.3f * sway;
                    float side = Mathf.Sin(t * 0.37f - i * 0.29f + 1.1f) * 1.8f * sway;
                    if (f > 0.4f) pitch += neckLean * _look * leanK * (f - 0.4f) / 0.6f / Mathf.Max(1f, n * 0.6f) * 2f;
                    pitch -= _roar * 2.2f * f; // rears back to roar
                    spine[i].localRotation = _spineRest[i] * Quaternion.Euler(pitch, side, 0f);
                }
            }

            // The head looks down at Asa (after the spine has been posed).
            if (head != null)
            {
                head.localRotation = _headRest;
                Quaternion posed = head.rotation;
                Vector3 to = target - head.position;
                if (to.sqrMagnitude > 1f)
                {
                    Quaternion want = Quaternion.LookRotation(to.normalized, Vector3.up);
                    want = Quaternion.RotateTowards(posed, want, 55f);
                    Quaternion roarTilt = Quaternion.AngleAxis(-18f * _roar, head.right);
                    head.rotation = roarTilt * Quaternion.Slerp(posed, want, _look * 0.85f);
                }
                // A slow nod while it speaks.
                if (DialogueBox.IsOpen && ReferenceEquals(DialogueBox.Owner, this))
                    head.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 1.6f) * 2.5f, head.right) * head.rotation;
            }

            // Jaw: open in a resting snarl, wide for the roar, working while it speaks.
            if (jaw != null)
            {
                float talk = 0f;
                if (DialogueBox.IsOpen && ReferenceEquals(DialogueBox.Owner, this) && DialogueBox.IsTyping)
                    talk = (Mathf.Sin(t * 8.5f) * 0.5f + 0.5f) * 12f;
                float want = Mathf.Lerp(jawRest, jawRoar, _roar) + talk - 6f * (1f - _rise);
                _jaw = Mathf.Lerp(_jaw, want, 1f - Mathf.Exp(-10f * dt));
                jaw.localRotation = _jawRest * Quaternion.Euler(_jaw, 0f, 0f);
            }

            // Coils roll gently in the swell.
            if (coils != null)
                for (int i = 0; i < coils.Length; i++)
                {
                    if (coils[i] == null) continue;
                    float ph = i * 1.7f;
                    coils[i].localPosition = _coilRest[i] + Vector3.up * (Mathf.Sin(t * 0.45f + ph) * 0.55f);
                    coils[i].localRotation = _coilRestRot[i] * Quaternion.Euler(0f, Mathf.Sin(t * 0.3f + ph) * 2f, Mathf.Sin(t * 0.38f + ph) * 2.5f);
                }

            if (tail != null) tail.localRotation = _tailRest * Quaternion.Euler(Mathf.Sin(t * 0.4f) * 4f, Mathf.Sin(t * 0.52f) * 11f, 0f);
            if (tailFin != null) tailFin.localRotation = _tailFinRest * Quaternion.Euler(Mathf.Sin(t * 0.9f + 0.6f) * 8f, 0f, Mathf.Sin(t * 0.7f) * 5f);

            // Fins ripple; seaweed sways with the wind.
            float wind = WindSystem.Instance != null ? WindSystem.Instance.strength : 0.6f;
            if (fins != null)
                for (int i = 0; i < fins.Length; i++)
                    if (fins[i] != null)
                        fins[i].localRotation = _finRest[i] * Quaternion.Euler(Mathf.Sin(t * 1.6f + i * 0.9f) * 4f, 0f, Mathf.Sin(t * 1.2f + i * 0.7f) * 6f * (0.5f + wind));
            if (seaweed != null)
                for (int i = 0; i < seaweed.Length; i++)
                    if (seaweed[i] != null)
                        seaweed[i].localRotation = _weedRest[i] * Quaternion.Euler(Mathf.Sin(t * 1.4f + i * 1.3f) * (5f + 6f * wind), 0f, Mathf.Sin(t * 1.1f + i * 0.8f) * (6f + 8f * wind));

            // Eyes: a steady glow that flares when it rises and speaks.
            if (_eyeMats != null)
                foreach (var m in _eyeMats)
                    if (m != null && m.HasProperty("_Intensity")) m.SetFloat("_Intensity", _eyeBase * (0.6f + 2.4f * _eye));
            if (eyeHalos != null)
                for (int i = 0; i < eyeHalos.Length; i++)
                {
                    if (eyeHalos[i] == null) continue;
                    bool on = _eye > 0.05f;
                    if (eyeHalos[i].gameObject.activeSelf != on) eyeHalos[i].gameObject.SetActive(on);
                    eyeHalos[i].localScale = _haloScale[i] * (0.4f + 1.4f * _eye + Mathf.Sin(t * 3f) * 0.05f);
                }
            if (eyeLight != null)
            {
                eyeLight.intensity = 6f * _eye * _rise;
                bool on = eyeLight.intensity > 0.05f;
                if (eyeLight.enabled != on) eyeLight.enabled = on;
            }
        }
    }
}
