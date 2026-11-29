using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The Maestro, the final boss, fought on the drum-floor terrace in front of the Silent Organ's gateway.
    /// A rhythm fight: every attack is scheduled on the world's beat (<see cref="MaestroBeat"/>), so a swing on
    /// the beat always meets it.
    ///
    /// Before the fight he stands on the conductor's balcony high on the organ, conducting the silence. When Asa
    /// steps into the gateway (<see cref="SilentOrgan.ReachedGate"/>) invisible walls of silence close round the
    /// terrace, he descends on a column of grey mist to the console, speaks (three lines), raises his baton and:
    ///  1. Overture: from the console he sends a wave of four silence-notes at Asa each bar, one per beat, each
    ///     arriving on a beat. Swing on the beat to bat one back (Perfect: straight into him; Great: weaker); a
    ///     struck note staggers him and only then can the staff hurt him. Every fourth bar he slams the baton: a
    ///     ring shockwave rolls across the floor (jump it). Standing on top of him earns a flick of the baton.
    ///  2. Crescendo (below 60%): he levitates out of reach. The organ answers with descending columns of grey
    ///     sound (a ring telegraphs each one a beat ahead) and notes fired from the pipes. Playing any known song
    ///     on the Helix inside the arena restores the music round him: he drops, stunned, and the staff can reach.
    ///  3. Finale (below 25%): he crashes back down; patches of floor grey out (hazards), notes come faster
    ///     (launched on the off-beat, landing on the beat) alternating with double shockwaves. The last blow
    ///     must land on a Perfect beat.
    /// Beaten: slow motion, his mantle's pipes shatter, he kneels, colour floods the Silent Organ (storm clears,
    /// lanterns warm), the song jars burst and stream colour home, he says one last line and fades into fog;
    /// the victory sting plays, "maestro:defeated" is saved, and the demo ending runs.
    /// If Asa falls during the fight she wakes at the gate checkpoint and the current phase starts over.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MaestroBoss : MonoBehaviour, IHittable, IEnemyStatus, IWorldFlag
    {
        public enum State { Dormant, Intro, Fight, Stagger, Transition, Reset, Defeated }

        public static MaestroBoss Instance { get; private set; }

        /// <summary>True from the intro until he is beaten (MusicDirector picks the Boss music from this).</summary>
        public static bool FightActive => Instance != null && Instance.isActiveAndEnabled && Instance.InFight;
        /// <summary>Music intensity for the Boss state (rises with the phases).</summary>
        public static float MusicIntensity => Instance == null ? 0.8f : Instance._phase >= 3 ? 1f : Instance._phase == 2 ? 0.92f : 0.8f;
        /// <summary>Raised once when he is beaten (not when restored from a save).</summary>
        public static event System.Action MaestroDefeated;

        [Header("Parts (assigned by the builder)")]
        [Tooltip("The Maestro model's presence (idle, face, baton conducting, fog). Its body is posed on top.")]
        public CastPresence presence;
        public Transform body;
        public Transform baton;
        public Renderer[] bodyRenderers = new Renderer[0];
        [Tooltip("The organ pipes and gothic rail of his shoulder mantle: they shatter when he is beaten.")]
        public Renderer[] mantleRenderers = new Renderer[0];
        public SilentOrgan organ;

        [Header("Arena (world space)")]
        [Tooltip("Where he stands to conduct: the gateway mouth in front of the console.")]
        public Vector3 home;
        public Vector3 arenaCentre;
        public float arenaRadius = 12f;
        [Tooltip("Where Asa wakes if she falls during the fight (at the gate, facing him).")]
        public Vector3 checkpoint;
        public float checkpointYaw;
        [Tooltip("Pipe mouths the Crescendo fires notes from.")]
        public Transform[] pipeMuzzles = new Transform[0];

        [Header("Materials")]
        public Material noteCore;
        public Material noteHalo;
        [Tooltip("Additive line material (shockwaves, telegraph rings, the arena wall).")]
        public Material shockMaterial;
        public Material columnMaterial;
        public Material greyZoneMaterial;
        [Tooltip("Additive trail material for the colour ribbons.")]
        public Material ribbonMaterial;
        [Tooltip("Alpha-blended particle material for the mist (URP Particles/Unlit).")]
        public Material fxMaterial;

        [Header("Stats")]
        public int hitPoints = 40;
        [Range(0.1f, 0.95f)] public float phase2At = 0.6f;
        [Range(0.05f, 0.9f)] public float phase3At = 0.25f;
        public int noteDamage = 2;      // quarter hearts
        public int shockDamage = 2;
        public int columnDamage = 2;
        public int repelDamage = 2;
        public int greyFloorDamage = 1;
        public float levitateHeight = 4.2f;
        public float chestHeight = 2.1f;
        public float noteStagger = 2.6f;
        public float songStun = 3.5f;

        [Header("Words")]
        public Color nameColor = new Color(0.62f, 0.4f, 0.86f);
        [TextArea(2, 4)]
        public string[] introLines =
        {
            "So the little Helix-bearer climbs my stair. Listen... do you hear it? Nothing. I gave the world that.",
            "Every song fades. Every voice cracks, every melody ends. Only silence lasts forever, so I gave the world forever.",
            "Your song is the last one left out there. Very well: I will conduct it to its end and make it my final note.",
        };
        [TextArea] public string defeatLine = "...so that is what it sounded like.";

        // ------------------------------------------------------------ IEnemyStatus
        public string DisplayName => "The Maestro";
        public float Health01 => Mathf.Clamp01(_hp / (float)Mathf.Max(1, hitPoints));
        public bool IsBoss => true;
        public bool ShowBar => _state == State.Fight || _state == State.Stagger || _state == State.Transition || _state == State.Reset;
        public Vector3 BarPosition => transform.position + Vector3.up * 3.6f;

        // ------------------------------------------------------------ IWorldFlag
        public string FlagId => "maestro:defeated";
        public bool FlagSet => _defeated;
        public void RestoreFlag() => SetDefeatedImmediate();

        // ------------------------------------------------------------ public state
        public State Current => _state;
        public int Phase => _phase;
        public bool Defeated => _defeated;
        public bool InFight => _state == State.Intro || _state == State.Fight || _state == State.Stagger || _state == State.Transition || _state == State.Reset;
        /// <summary>He has faded away (notes in flight pop).</summary>
        public bool IsGone => _gone || !isActiveAndEnabled;
        public bool CanBeStruckByNotes => !_defeated && (_state == State.Fight || _state == State.Stagger);
        /// <summary>Where batted notes fly to (his chest).</summary>
        public Vector3 NoteTarget => transform.position + Vector3.up * chestHeight;

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SatId = Shader.PropertyToID("_Saturation");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color Violet = new Color(0.72f, 0.5f, 1f);
        private static readonly Color MistGrey = new Color(0.62f, 0.62f, 0.68f, 0.55f);
        private const int WallLayer = 2; // Ignore Raycast

        private State _state = State.Dormant;
        private int _phase = 1;
        private int _hp;
        private bool _defeated, _gone;
        private float _floorY;
        private float _height, _heightTarget, _heightRate = 2.5f;
        private float _staggerUntil, _songImmuneUntil;
        private int _lastBeat = int.MinValue;
        private int _phaseStartBeat;
        private int _windFrom, _slamBeat = int.MinValue;
        private bool _paused;
        private double _pauseBeat;
        private bool _lockedPlayer;
        private Coroutine _routine;
        private LockOnTarget _lock;
        private Collider _collider;
        private HitReaction _react;
        private MaterialPropertyBlock _mpb;
        private float _flash;
        private Quaternion _batonRest = Quaternion.identity;
        private ParticleSystem _mist;
        private GameObject _walls;
        private LineRenderer[] _wallLines = new LineRenderer[0];
        private bool _camMaskChanged;
        private LayerMask _camMaskBefore;
        private float _hintClang, _hintOffBeat, _hintSong, _hintRepel;

        // Pose (applied in LateUpdate on top of CastPresence's idle)
        private float _poseY, _poseX, _poseZ, _batonCur;
        private float _slamPose, _batonRaise, _kneel, _fade;

        private readonly List<MaestroNote> _notes = new List<MaestroNote>();
        private readonly List<MaestroColumn> _columns = new List<MaestroColumn>();
        private readonly List<MaestroShockwave> _waves = new List<MaestroShockwave>();
        private readonly List<MaestroGreyZone> _zones = new List<MaestroGreyZone>();

        // ------------------------------------------------------------ setup

        private void Awake()
        {
            Instance = this;
            _hp = hitPoints;
            _mpb = new MaterialPropertyBlock();
            _lock = GetComponent<LockOnTarget>();
            if (_lock != null) _lock.enabled = false;
            _collider = GetComponent<Collider>();
            if (bodyRenderers == null) bodyRenderers = new Renderer[0];
            if (mantleRenderers == null) mantleRenderers = new Renderer[0];
            if (pipeMuzzles == null) pipeMuzzles = new Transform[0];
            if (presence != null)
            {
                if (body == null) body = presence.body;
                if (baton == null) baton = presence.baton;
            }
            if (baton != null) _batonRest = baton.localRotation;
            _floorY = home.y;
            // Heavy and grounded: barely shoved, no hop; no saturation writes (his violet stays as it is).
            _react = new HitReaction(transform, new Renderer[0], 0.2f, false);
            if (fxMaterial != null)
            {
                _mist = CastPresence.CreateMist(transform, fxMaterial, "Maestro Boss Mist", Vector3.zero, 500);
                var em = _mist.emission; em.enabled = false;
                var shape = _mist.shape; shape.enabled = false;
                CastPresence.FadeInOut(_mist, 0.2f, 2.2f);
                var rot = _mist.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
                var noise = _mist.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.3f;
                _mist.Play();
            }
            BuildWalls();
        }

        private void OnEnable()
        {
            if (Instance == null) Instance = this;
            EnemyRegistry.Register(this);
            WorldFlags.Register(this);
            SilentOrgan.ReachedGate += OnReachedGate;
            GameSession.SongPlayed += OnSongPlayed;
        }

        private void OnDisable()
        {
            EnemyRegistry.Unregister(this);
            WorldFlags.Unregister(this);
            SilentOrgan.ReachedGate -= OnReachedGate;
            GameSession.SongPlayed -= OnSongPlayed;
            AttackTokens.Forget(this);
            ClearAttacks(true);
            RestoreCameraMask();
            LockPlayer(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_walls != null) Destroy(_walls);
        }

        private void BuildWalls()
        {
            _walls = new GameObject("Maestro Arena Walls");
            _walls.layer = WallLayer;
            const int n = 28;
            float r = Mathf.Max(3f, arenaRadius);
            float chord = 2f * Mathf.PI * (r + 0.5f) / n * 1.2f;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var seg = new GameObject("Wall " + i);
                seg.layer = WallLayer;
                seg.transform.SetParent(_walls.transform, false);
                seg.transform.SetPositionAndRotation(arenaCentre + d * (r + 0.5f) + Vector3.up * 3.5f, Quaternion.LookRotation(d, Vector3.up));
                seg.AddComponent<BoxCollider>().size = new Vector3(chord, 7f, 1f);
            }
            // The wall shows as two faint pulsing rings of silence.
            _wallLines = new LineRenderer[2];
            for (int k = 0; k < 2; k++)
            {
                var go = new GameObject("Wall Ring " + k);
                go.layer = WallLayer;
                go.transform.SetParent(_walls.transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.loop = true;
                lr.positionCount = 96;
                lr.useWorldSpace = true;
                lr.widthMultiplier = k == 0 ? 0.14f : 0.06f;
                lr.numCapVertices = 0;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                if (shockMaterial != null) lr.sharedMaterial = shockMaterial;
                float y = arenaCentre.y + (k == 0 ? 0.08f : 2.4f);
                for (int i = 0; i < lr.positionCount; i++)
                {
                    float a = i / (float)lr.positionCount * Mathf.PI * 2f;
                    lr.SetPosition(i, new Vector3(arenaCentre.x + Mathf.Sin(a) * r, y, arenaCentre.z + Mathf.Cos(a) * r));
                }
                _wallLines[k] = lr;
            }
            _walls.SetActive(false);
        }

        // ------------------------------------------------------------ update

        private void Update()
        {
            float dt = Time.deltaTime;
            _react.Tick(dt);

            bool paused = HUD.IsMenuOpen || Time.timeScale <= 0.0001f;
            if (paused)
            {
                if (!_paused) { _paused = true; _pauseBeat = MaestroBeat.Now; }
                return;
            }
            double now = MaestroBeat.Now;
            if (_paused)
            {
                _paused = false;
                int shift = (int)System.Math.Ceiling(now - _pauseBeat);
                if (shift > 0) ShiftAll(shift);
                _lastBeat = (int)System.Math.Floor(now);
            }

            int beat = (int)System.Math.Floor(now);
            if (_lastBeat == int.MinValue || beat < _lastBeat || beat - _lastBeat > 3) _lastBeat = beat - 1;
            while (_lastBeat < beat)
            {
                _lastBeat++;
                OnBeat(_lastBeat);
            }

            var pc = PlayerController.Instance;
            switch (_state)
            {
                case State.Dormant:
                    if (organ != null && organ.PlayerAtGate && CanBegin(pc)) BeginIntro();
                    break;
                case State.Fight:
                case State.Stagger:
                case State.Transition:
                    if (pc != null && pc.Health != null && pc.Health.IsDead) { BeginReset(); break; }
                    if (_state == State.Stagger && Time.time >= _staggerUntil) Recover();
                    break;
            }

            if (InFight && _state != State.Intro) DriftHome(dt);
            UpdateHeight(dt);
            UpdateWallLook();
            UpdateFlash(dt);
            PruneLists();
        }

        private void OnBeat(int b)
        {
            if (_slamBeat == b) DoSlam();
            if (_state != State.Fight) return;
            int rel = b - _phaseStartBeat;
            if (rel < 0) return;
            int bar = rel / 4, bib = rel % 4;

            if (_phase != 2 && (bib == 0 || bib == 2)) TryRepel();

            switch (_phase)
            {
                case 1:
                    if (bib != 0) break;
                    if (bar % 4 == 3) StartWindup(b, b + 2);
                    else NoteWave(b, 4, 0.0, 2.0);
                    break;
                case 2:
                    if (bib != 0) break;
                    AttackTokens.TryTake(this);
                    switch (bar % 3)
                    {
                        case 0: // the columns chase her, one per beat
                            for (int k = 0; k < 4; k++) Column(PlayerPos(), b + k, b + k + 1, true);
                            break;
                        case 1: // a ring round her, then one right on her
                        {
                            Vector3 p = PlayerPos();
                            for (int k = 0; k < 4; k++)
                            {
                                float a = k * Mathf.PI * 0.5f + Random.Range(-0.3f, 0.3f);
                                Column(p + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 3.3f, b, b + 1, false);
                            }
                            Column(p, b + 2, b + 3, true);
                            break;
                        }
                        default: // the pipes sing out notes; one column to keep her moving
                            Column(PlayerPos(), b, b + 1, false);
                            PipeNote(0, b, 2.0);
                            PipeNote(1, b + 2, 2.0);
                            break;
                    }
                    break;
                case 3:
                    if (bar % 2 == 0)
                    {
                        if (bib == 0) NoteWave(b, 4, 0.5, 1.5); // launched on the off-beat, landing on the beat
                        if (bib == 0 && bar % 4 == 0 && bar > 0) ShuffleZones();
                    }
                    else if (bib == 0 || bib == 2) StartWindup(b, b + 1);
                    break;
            }
        }

        // ------------------------------------------------------------ attacks

        private Vector3 PlayerPos()
        {
            var pc = PlayerController.Instance;
            Vector3 p = pc != null ? pc.transform.position : arenaCentre;
            return ClampToArena(p, 1.2f);
        }

        private Vector3 ClampToArena(Vector3 p, float margin)
        {
            Vector3 d = p - arenaCentre;
            d.y = 0f;
            float max = Mathf.Max(0.5f, arenaRadius - margin);
            if (d.magnitude > max) d = d.normalized * max;
            return new Vector3(arenaCentre.x + d.x, _floorY, arenaCentre.z + d.z);
        }

        private Vector3 Facing()
        {
            Vector3 f = presence != null ? presence.transform.forward : transform.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.01f ? f.normalized : transform.forward;
        }

        /// <summary>A wave of notes gathering in an arc in front of him, launched one per beat.</summary>
        private void NoteWave(int b, int count, double offset, double flight)
        {
            AttackTokens.TryTake(this);
            Vector3 fwd = Facing();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 origin = transform.position + Vector3.up * 1.5f;
            for (int i = 0; i < count; i++)
            {
                float s = i - (count - 1) * 0.5f;
                Vector3 at = origin + fwd * (1.5f + 0.15f * Mathf.Abs(s)) + right * s * 0.95f + Vector3.up * (0.25f * Mathf.Cos(s));
                var n = MaestroNote.Create(this, at, noteCore, noteHalo, 0.42f);
                n.Schedule(b + offset + i, flight, noteDamage);
                _notes.Add(n);
            }
            GameAudio.Play(GameAudio.Sfx.ChargeUp, origin, 0.55f, 0.7f);
            if (_mist != null) EmitPuffs(origin + fwd, 4, 0.6f, 1.2f);
        }

        private void PipeNote(int muzzle, double launchBeat, double flight)
        {
            if (pipeMuzzles.Length == 0) return;
            var m = pipeMuzzles[muzzle % pipeMuzzles.Length];
            if (m == null) return;
            var n = MaestroNote.Create(this, m.position, noteCore, noteHalo, 0.5f);
            n.Schedule(launchBeat, flight, noteDamage);
            _notes.Add(n);
            if (_mist != null) EmitPuffs(m.position, 5, 1f, 1.6f);
        }

        private void Column(Vector3 at, double teleBeat, double impactBeat, bool track)
        {
            at = ClampToArena(at, 1f);
            _columns.Add(MaestroColumn.Create(at, _floorY, 1.7f, teleBeat, impactBeat, track, columnDamage, shockMaterial, columnMaterial));
        }

        private void StartWindup(int from, int at)
        {
            AttackTokens.TryTake(this);
            _windFrom = from;
            _slamBeat = at;
            Vector3 feet = new Vector3(transform.position.x, _floorY, transform.position.z);
            GameAudio.Play(GameAudio.Sfx.HuskWindup, feet + Vector3.up * 2f, 0.9f, 0.55f);
            GameFX.Ring(feet + Vector3.up * 0.1f, Violet, 2.5f, 32, 0.3f);
            if (_mist != null) EmitPuffs(feet + Vector3.up * 2.5f, 4, 0.5f, 1f);
        }

        private void DoSlam()
        {
            _slamBeat = int.MinValue;
            if (_state != State.Fight) return;
            _slamPose = 1f;
            Vector3 at = new Vector3(transform.position.x, _floorY, transform.position.z) + Facing() * 1.2f;
            GameAudio.Play(GameAudio.Sfx.Bonk, at, 1f, 0.42f);
            GameAudio.Play(GameAudio.Sfx.Land, at, 1f, 0.45f);
            ThirdPersonCamera.Instance?.Shake(0.3f);
            GameFX.Dust(at, 20, 1f, 2.4f);
            GameFX.Sparks(at + Vector3.up * 0.3f, at + Vector3.up * 2f, new Color(0.85f, 0.8f, 1f), 16, 5f);
            var pc = PlayerController.Instance;
            if (pc != null)
            {
                Vector3 d = pc.transform.position - at; d.y = 0f;
                if (d.magnitude < 14f) Rumble.Heavy();
                if (d.magnitude < 2.2f) pc.TakeDamage(shockDamage, at);
            }
            _waves.Add(MaestroShockwave.Create(at, 9f, arenaRadius * 2f + 2f, shockDamage, shockMaterial, new Color(1.3f, 1.15f, 2.1f, 1f)));
            if (Time.time > _hintRepel && _phase == 1)
            {
                _hintRepel = Time.time + 30f;
                HUD.ShowMessage("Jump the shockwave!", 1.6f);
            }
        }

        /// <summary>Asa crowding him while he conducts: a sharp flick of the baton throws her back.</summary>
        private void TryRepel()
        {
            var pc = PlayerController.Instance;
            if (pc == null) return;
            Vector3 d = pc.transform.position - transform.position;
            float dy = d.y;
            d.y = 0f;
            if (d.magnitude > 2.4f || Mathf.Abs(dy) > 2f) return;
            Vector3 feet = new Vector3(transform.position.x, _floorY, transform.position.z);
            GameFX.Ring(feet + Vector3.up * 0.2f, Violet, 6f, 40, 0.3f);
            GameAudio.Play(GameAudio.Sfx.WispOrb, feet + Vector3.up * 1.5f, 0.8f, 0.6f);
            pc.TakeDamage(repelDamage, feet);
            _slamPose = Mathf.Max(_slamPose, 0.6f);
            if (Time.time > _hintClang)
            {
                _hintClang = Time.time + 8f;
                HUD.ShowMessage("He keeps you at baton's length. Send his notes back to him!", 2.2f);
            }
        }

        private void ShuffleZones()
        {
            foreach (var z in _zones) if (z != null) z.Dismiss();
            _zones.Clear();
            var picked = new List<Vector3>();
            for (int tries = 0; tries < 40 && picked.Count < 3; tries++)
            {
                float a = Random.value * Mathf.PI * 2f;
                float r = Random.Range(2.5f, arenaRadius - 3f);
                Vector3 p = arenaCentre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r;
                p.y = _floorY;
                if ((p - new Vector3(home.x, _floorY, home.z)).sqrMagnitude < 4f * 4f) continue;
                bool clash = false;
                foreach (var q in picked) if ((p - q).sqrMagnitude < 5.5f * 5.5f) { clash = true; break; }
                if (clash) continue;
                picked.Add(p);
            }
            foreach (var p in picked) _zones.Add(MaestroGreyZone.Create(p, 2.3f, greyFloorDamage, greyZoneMaterial, shockMaterial));
            GameAudio.Play(GameAudio.Sfx.WispOrb, arenaCentre + Vector3.up, 0.6f, 0.45f);
        }

        // ------------------------------------------------------------ hits

        public bool TakeHit(int damage, Vector3 from, SwingInfo swing, out bool killed)
        {
            killed = false;
            if (_defeated || _state == State.Dormant || _state == State.Intro) return false;
            if (_state == State.Transition || _state == State.Reset) return false;
            if (_state != State.Stagger)
            {
                // Conducting: the baton turns the staff aside.
                GameAudio.Play(GameAudio.Sfx.Parry, transform.position + Vector3.up * 1.6f, 0.6f, 0.65f);
                GameFX.Sparks(transform.position + Vector3.up * 1.6f, from, new Color(0.8f, 0.75f, 0.95f), 10, 5f);
                _react.Jolt(from, 0.6f);
                _flash = Mathf.Max(_flash, 0.3f);
                if (Time.time > _hintClang)
                {
                    _hintClang = Time.time + 6f;
                    HUD.ShowMessage(_phase == 2 ? "He floats out of reach. Play a song on the Helix!" : "His baton turns your staff aside. Bat his notes back ON THE BEAT!", 2.2f);
                }
                return true;
            }

            int dmg = Mathf.Max(1, damage) * 2; // reeling: every blow lands heavy
            bool perfect = swing.Grade == BeatGrade.Perfect;
            if (_phase >= 3 && _hp - dmg <= 0 && !perfect)
            {
                dmg = _hp - 1;
                HUD.ShowMessage("Strike ON THE BEAT to end it!", 1.6f);
                if (dmg <= 0)
                {
                    GameAudio.Play(GameAudio.Sfx.Parry, transform.position + Vector3.up * 1.6f, 0.6f, 0.75f);
                    _react.Jolt(from, 0.8f);
                    return true;
                }
            }
            _flash = 1f;
            GameAudio.Play(GameAudio.Sfx.HuskHurt, transform.position + Vector3.up * 2f, 1f, 0.55f);
            killed = Damage(dmg);
            _react.Hit(from, swing, Health01);
            return true;
        }

        /// <summary>A batted note reached him (kind: 1 = Great, 2 = Perfect).</summary>
        public void StruckByNote(int kind)
        {
            if (!CanBeStruckByNotes) return;
            Vector3 at = NoteTarget;
            GameAudio.Play(GameAudio.Sfx.HuskHurt, at, 1f, 0.7f);
            GameAudio.Play(GameAudio.Sfx.Parry, at, 0.8f, 0.8f);
            GameFX.Sparks(at, at + Facing(), new Color(1f, 0.88f, 0.55f), 26, 6f);
            GameFX.Notes(at, new Color(1f, 0.9f, 0.6f), 6);
            ThirdPersonCamera.Instance?.Shake(0.1f);
            _flash = 1f;
            var pc = PlayerController.Instance;
            Vector3 from = pc != null ? pc.transform.position : transform.position + Facing() * 3f;
            _react.Strike(from, 2f, true, Health01);

            if (_phase == 2 && _state != State.Stagger)
            {
                // Levitating, the note only chips him; the song is what brings him down.
                Damage(1);
                if (Time.time > _hintSong)
                {
                    _hintSong = Time.time + 10f;
                    HUD.ShowMessage("It only stings him up there. Play a song: every heart holds a song!", 2.4f);
                }
                return;
            }

            int dmg = kind >= 2 ? 2 : 1;
            if (_phase >= 3 && _hp - dmg <= 0 && kind < 2) dmg = _hp - 1;
            bool killed = dmg > 0 && Damage(dmg);
            if (killed)
            {
                CombatFX.FinishingBlow(at, true);
                return;
            }
            if (_state == State.Fight) Stagger(kind >= 2 ? noteStagger : noteStagger * 0.7f, false);
        }

        /// <summary>A note was knocked aside off the beat.</summary>
        public void HintOffBeat()
        {
            if (Time.time < _hintOffBeat) return;
            _hintOffBeat = Time.time + 8f;
            HUD.ShowMessage("Swing right ON the beat to send it back to him!", 1.8f);
        }

        /// <summary>Dev/test hook: deal damage as if a hit landed (used by editor tooling to reach later phases).</summary>
        public void DebugDamage(int amount) { if (_state == State.Fight || _state == State.Stagger) Damage(amount); }

        private bool Damage(int amount)
        {
            if (_defeated) return true;
            if (amount <= 0) return false;
            int p2 = Mathf.CeilToInt(hitPoints * phase2At), p3 = Mathf.CeilToInt(hitPoints * phase3At);
            int floor = _phase == 1 ? p3 + 1 : _phase == 2 ? 1 : 0; // a phase can't be skipped
            _hp = Mathf.Max(floor, _hp - amount);
            if (_hp <= 0)
            {
                _hp = 0;
                if (_routine != null) StopCoroutine(_routine);
                _routine = StartCoroutine(DefeatRoutine());
                return true;
            }
            if (_phase == 1 && _hp <= p2) StartPhase(2);
            else if (_phase == 2 && _hp <= p3) StartPhase(3);
            return false;
        }

        private void Stagger(float seconds, bool bySong)
        {
            if (_defeated || _state == State.Transition || _state == State.Reset) return;
            _state = State.Stagger;
            _staggerUntil = Time.time + seconds;
            _slamBeat = int.MinValue;
            _heightTarget = 0f;
            _heightRate = 7f;
            AttackTokens.Release(this);
            Vector3 at = transform.position + Vector3.up * 1.5f;
            GameAudio.Play(GameAudio.Sfx.HuskHurt, at, 1f, 0.45f);
            GameFX.Ring(new Vector3(transform.position.x, _floorY + 0.1f, transform.position.z), new Color(1f, 0.85f, 0.45f), 7f, 48);
            if (bySong)
            {
                GameFX.ColourBurst(at, GameFX.HelixPalette(), 36);
                GameAudio.Play(GameAudio.Sfx.Restore, at, 0.8f, 0.9f);
                HUD.ShowMessage("The music floods back round him. He falters! Strike!", 2f);
            }
            else HUD.ShowMessage("He reels! Strike now!", 1.4f);
        }

        private void Recover()
        {
            _state = State.Fight;
            _songImmuneUntil = Time.time + 1f;
            _heightTarget = _phase == 2 ? levitateHeight : 0f;
            _heightRate = 2.5f;
            Vector3 feet = new Vector3(transform.position.x, _floorY, transform.position.z);
            GameFX.Ring(feet + Vector3.up * 0.1f, Violet, 5f, 40, 0.3f);
            GameAudio.Play(GameAudio.Sfx.HuskWindup, feet + Vector3.up * 2f, 0.7f, 0.5f);
            if (_mist != null) EmitPuffs(feet + Vector3.up, 8, 1f, 1.8f);
        }

        private void OnSongPlayed(Song song, Vector3 where, Vector3 facing)
        {
            if (song == null || !InFight || _defeated) return;
            Vector3 d = where - arenaCentre; d.y = 0f;
            if (d.magnitude > arenaRadius + 4f) return;
            if (_phase < 2)
            {
                if (_state == State.Fight && Time.time > _hintSong)
                {
                    _hintSong = Time.time + 12f;
                    HUD.ShowMessage("He conducts right over your song... for now.", 2f);
                }
                return;
            }
            if (_state != State.Fight || Time.time < _songImmuneUntil) return;
            Stagger(_phase == 2 ? songStun : songStun * 0.7f, true);
        }

        // ------------------------------------------------------------ flow

        private bool CanBegin(PlayerController pc)
        {
            if (_defeated || _state != State.Dormant || pc == null) return false;
            if (pc.IsOnBoat || pc.Health == null || pc.Health.IsDead || pc.InputLocked) return false;
            if (DialogueBox.IsOpen || TitleScreen.Active || HUD.IsMenuOpen || DemoEnding.Playing || ChapterOne.CutscenePlaying || GameOverScreen.Active) return false;
            return true;
        }

        private void OnReachedGate()
        {
            if (CanBegin(PlayerController.Instance)) BeginIntro();
        }

        private void BeginIntro()
        {
            if (_state != State.Dormant) return;
            _state = State.Intro;
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(IntroRoutine());
        }

        private IEnumerator IntroRoutine()
        {
            var pc = PlayerController.Instance;
            LockPlayer(true);
            SetWalls(true);
            if (pc != null)
            {
                Vector3 d = pc.transform.position - arenaCentre; d.y = 0f;
                if (d.magnitude > arenaRadius - 1.2f) pc.ExitBoat(checkpoint, checkpointYaw);
            }
            Vector3 fwd = OrganForward();
            var cam = ThirdPersonCamera.Instance;
            GameAudio.Play(GameAudio.Sfx.ThunderFar, transform.position, 0.8f, 0.7f);
            HUD.Caption("[The organ's drone falls silent]", 3f);

            // 1. Up on the balcony, he stops conducting and looks down.
            cam?.PlayCinematic(transform, new Vector3(4f, 3f, 34f), new Vector3(2.5f, 1.5f, 26f), 1.8f, 2.6f);
            yield return new WaitForSeconds(2.4f);

            // 2. He steps off and sinks on a column of grey mist to the console.
            Vector3 a = transform.position;
            Vector3 b = new Vector3(home.x, a.y + 2f, home.z) + fwd * 3.5f;
            Vector3 c = home + fwd * 3.5f + Vector3.up * 0.4f;
            cam?.PlayCinematic(transform, new Vector3(3.5f, -1f, 15f), new Vector3(2.2f, 0.8f, 8f), 1.8f, 5.4f);
            GameAudio.Play(GameAudio.Sfx.HuskWindup, a, 1f, 0.4f);
            yield return Glide(a, b, 1.3f, false);
            yield return Glide(b, c, 3.2f, true);
            yield return Glide(c, home, 0.6f, false);
            transform.position = home;
            _height = 0f;
            _heightTarget = 0f;
            Vector3 feet = home;
            GameFX.Dust(feet, 18, 0.9f, 2.2f);
            GameFX.Ring(feet + Vector3.up * 0.1f, Violet, 6f, 56, 0.35f);
            GameAudio.Play(GameAudio.Sfx.Land, feet, 1f, 0.5f);
            ThirdPersonCamera.Instance?.Shake(0.15f);
            if (_mist != null) EmitPuffs(feet + Vector3.up * 0.5f, 14, 1.2f, 2.4f);

            // 3. The monologue.
            cam?.PlayCinematic(transform, new Vector3(1.9f, 1.5f, 5.4f), new Vector3(1.1f, 1.9f, 4.2f), 2.3f, 120f);
            yield return new WaitForSeconds(0.5f);
            bool closed = false;
            bool opened = false;
            for (float w = 0f; w < 3f && !opened; w += Time.deltaTime)
            {
                opened = DialogueBox.Open(DisplayName, introLines, nameColor, presence != null ? (object)presence : this, 0.75f, () => closed = true);
                if (!opened) yield return null;
            }
            if (opened)
            {
                for (float w = 0f; w < 120f && !closed; w += Time.unscaledDeltaTime) yield return null;
            }
            else
            {
                foreach (var line in introLines)
                {
                    float spoken = VoiceLines.Speak(DisplayName, line);
                    HUD.Caption("[The Maestro: " + line + "]", Mathf.Max(3.5f, spoken + 0.3f));
                    yield return new WaitForSeconds(Mathf.Max(3.5f, spoken + 0.3f));
                }
            }
            if (pc != null) pc.InputLocked = true; // the box may have released it

            // 4. He raises his baton.
            cam?.PlayCinematic(transform, new Vector3(-2.4f, 1.1f, 6.2f), new Vector3(-1.4f, 2.4f, 7.8f), 2.4f, 1.9f);
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                _batonRaise = Mathf.SmoothStep(0f, 1f, t / 0.8f);
                yield return null;
            }
            _batonRaise = 1f;
            Vector3 tip = transform.position + Vector3.up * 3.4f + Facing() * 0.4f;
            GameFX.Sparks(tip, transform.position, Violet, 24, 4f);
            GameFX.Ring(feet + Vector3.up * 0.1f, Violet, 9f, 64, 0.32f);
            GameAudio.Play(GameAudio.Sfx.WardenRoar, transform.position + Vector3.up * 2f, 0.8f, 0.75f);
            ThirdPersonCamera.Instance?.Shake(0.12f);
            HUD.ShowMessage("The Maestro", 2.4f);
            yield return new WaitForSeconds(1.3f);
            _batonRaise = 0f;

            BeginFight();
            LockPlayer(false);
            if (pc != null) pc.InputLocked = false;
            HUD.ShowMessage("Swing ON THE BEAT to bat his notes back at him!", 3f);
            _routine = null;
        }

        private IEnumerator Glide(Vector3 from, Vector3 to, float seconds, bool column)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / seconds);
                transform.position = Vector3.Lerp(from, to, u);
                if (_mist != null)
                {
                    // A column of grey mist round and above him as he sinks.
                    int n = column ? 5 : 2;
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 rc = Random.insideUnitCircle * (column ? 1.2f : 0.7f);
                        Vector3 p = transform.position + new Vector3(rc.x, Random.Range(-0.5f, column ? 26f : 3f), rc.y);
                        EmitPuff(p, Vector3.down * Random.Range(0.2f, 1.2f) + Random.insideUnitSphere * 0.3f, Random.Range(1.4f, 3f), Random.Range(1.6f, 2.8f), MistGrey);
                    }
                }
                yield return null;
            }
            transform.position = to;
        }

        private void BeginFight()
        {
            _state = State.Fight;
            _phase = 1;
            _hp = Mathf.Max(1, hitPoints);
            _heightTarget = 0f;
            _phaseStartBeat = NextDownbeat();
            _lastBeat = (int)System.Math.Floor(MaestroBeat.Now);
            if (_lock != null) { _lock.enabled = true; _lock.priority = 8f; }
            AttackTokens.TryTake(this);
        }

        private int NextDownbeat()
        {
            double now = MaestroBeat.Now;
            return (int)System.Math.Ceiling((now + 0.1) / 4.0) * 4;
        }

        private void StartPhase(int phase)
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(TransitionRoutine(phase));
        }

        private IEnumerator TransitionRoutine(int phase)
        {
            _state = State.Transition;
            _phase = phase;
            _slamBeat = int.MinValue;
            AttackTokens.Release(this);
            Vector3 feet = new Vector3(transform.position.x, _floorY, transform.position.z);
            if (phase == 2)
            {
                _heightTarget = levitateHeight;
                _heightRate = 1.6f;
                GameAudio.Play(GameAudio.Sfx.WardenRoar, feet + Vector3.up * 2f, 1f, 0.6f);
                ThirdPersonCamera.Instance?.Shake(0.25f);
                GameFX.Ring(feet + Vector3.up * 0.1f, Violet, 10f, 72, 0.4f);
                if (_mist != null) EmitPuffs(feet + Vector3.up, 20, 1.6f, 2.6f);
                HUD.ShowMessage("Crescendo! The organ itself plays against you.", 2.6f);
                yield return new WaitForSeconds(2.6f);
                HUD.ShowMessage("Every heart holds a song. Play one on the Helix to bring him down!", 3.2f);
            }
            else
            {
                _heightTarget = 0f;
                _heightRate = 9f;
                yield return new WaitForSeconds(0.35f);
                GameAudio.Play(GameAudio.Sfx.Bonk, feet, 1f, 0.35f);
                GameAudio.Play(GameAudio.Sfx.WardenRoar, feet + Vector3.up * 2f, 1f, 0.75f);
                ThirdPersonCamera.Instance?.Shake(0.4f);
                Rumble.Heavy();
                GameFX.Dust(feet, 28, 1.2f, 3f);
                GameFX.Ring(feet + Vector3.up * 0.1f, Violet, 12f, 72, 0.4f);
                HUD.ShowMessage("Finale! The silence eats the floor. The tempo rises!", 2.6f);
                ShuffleZones();
                yield return new WaitForSeconds(2.2f);
                HUD.ShowMessage("The last blow must land ON THE BEAT.", 2.6f);
            }
            _heightRate = 2.5f;
            _state = State.Fight;
            _phaseStartBeat = NextDownbeat();
            _routine = null;
        }

        private void BeginReset()
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(ResetRoutine());
        }

        private IEnumerator ResetRoutine()
        {
            _state = State.Reset;
            _slamBeat = int.MinValue;
            AttackTokens.Release(this);
            ClearAttacks(false);
            var pc = PlayerController.Instance;
            for (float w = 0f; w < 20f && pc != null && pc.Health != null && pc.Health.IsDead; w += Time.unscaledDeltaTime)
            {
                yield return null;
                pc = PlayerController.Instance;
            }
            // Wake at the gate, facing him (twice: PlayerController's own respawn may land in between).
            for (int i = 0; i < 3; i++)
            {
                pc = PlayerController.Instance;
                if (pc != null && (pc.transform.position - checkpoint).sqrMagnitude > 1.5f * 1.5f) pc.ExitBoat(checkpoint, checkpointYaw);
                yield return null;
            }
            for (float w = 0f; w < 20f && GameOverScreen.Active; w += Time.unscaledDeltaTime) yield return null;

            int phaseHp = _phase == 1 ? hitPoints : _phase == 2 ? Mathf.CeilToInt(hitPoints * phase2At) : Mathf.CeilToInt(hitPoints * phase3At);
            _hp = Mathf.Max(_hp, phaseHp);
            transform.position = new Vector3(home.x, transform.position.y, home.z);
            _heightTarget = _phase == 2 ? levitateHeight : 0f;
            if (_phase == 3) ShuffleZones();
            HUD.ShowMessage("The Maestro raises his baton once more...", 2.2f);
            yield return new WaitForSeconds(1.6f);
            _state = State.Fight;
            _phaseStartBeat = NextDownbeat();
            _routine = null;
        }

        private IEnumerator DefeatRoutine()
        {
            _state = State.Defeated;
            _defeated = true;
            _slamBeat = int.MinValue;
            _heightTarget = 0f;
            _heightRate = 6f;
            ClearAttacks(false);
            foreach (var z in _zones) if (z != null) z.Dismiss();
            _zones.Clear();
            if (_lock != null) _lock.enabled = false;
            AttackTokens.Release(this);
            _react.Release();
            CombatFX.SlowMo(0.3f, 1.4f, 1.2f);
            LockPlayer(true);
            var cam = ThirdPersonCamera.Instance;
            cam?.PlayCinematic(transform, new Vector3(2.6f, 1.2f, 6.2f), new Vector3(1.5f, 1.7f, 4.2f), 1.6f, 120f);
            Vector3 at = transform.position + Vector3.up * 2f;
            GameAudio.Play(GameAudio.Sfx.HuskFreed, at, 1f, 0.5f);
            GameAudio.Play(GameAudio.Sfx.Restore, at, 1f, 0.7f);
            yield return new WaitForSecondsRealtime(0.7f);

            // His mantle's pipes shatter.
            ShatterMantle();
            for (float t = 0f; t < 1.4f; t += Time.deltaTime)
            {
                _kneel = Mathf.SmoothStep(0f, 1f, t / 1.4f);
                yield return null;
            }
            _kneel = 1f;

            // Colour floods the Silent Organ; the jars burst and their songs stream home.
            StartCoroutine(FloodOrgan(5f));
            StartCoroutine(BurstJars());
            if (organ != null)
                cam?.PlayCinematic(organ.transform, new Vector3(18f, 26f, 95f), new Vector3(8f, 34f, 120f), 40f, 6f);
            yield return new WaitForSeconds(5.5f);

            // One last line.
            cam?.PlayCinematic(transform, new Vector3(1.5f, 0.9f, 3.8f), new Vector3(0.9f, 1.1f, 3.0f), 1.2f, 120f);
            yield return new WaitForSeconds(0.6f);
            bool closed = false, opened = false;
            var words = new[] { defeatLine };
            for (float w = 0f; w < 3f && !opened; w += Time.deltaTime)
            {
                opened = DialogueBox.Open(DisplayName, words, nameColor, presence != null ? (object)presence : this, 0.7f, () => closed = true);
                if (!opened) yield return null;
            }
            if (opened) for (float w = 0f; w < 60f && !closed; w += Time.unscaledDeltaTime) yield return null;
            else
            {
                float spoken = VoiceLines.Speak(DisplayName, defeatLine);
                HUD.Caption("[The Maestro: " + defeatLine + "]", Mathf.Max(4f, spoken + 0.5f));
                yield return new WaitForSeconds(Mathf.Max(3.5f, spoken + 0.3f));
            }
            var pc = PlayerController.Instance;
            if (pc != null) pc.InputLocked = true;

            // He fades into the fog.
            GameAudio.Play(GameAudio.Sfx.WispOrb, transform.position, 0.7f, 0.55f);
            GameFX.Ring(home + Vector3.up * 0.2f, new Color(0.7f, 0.66f, 0.8f), 3.5f, 56, 0.6f);
            for (float t = 0f; t < 2.2f; t += Time.deltaTime)
            {
                _fade = Mathf.SmoothStep(0f, 1f, t / 2.2f);
                if (_mist != null && Random.value < 0.8f) EmitPuffs(transform.position + Vector3.up * Random.Range(0.3f, 2.2f), 2, 1f, 2f);
                yield return null;
            }
            _fade = 1f;
            _gone = true;
            if (presence != null) presence.gameObject.SetActive(false);
            if (_collider != null) _collider.enabled = false;
            GameFX.Notes(home + Vector3.up * 1.2f, new Color(1f, 0.9f, 0.62f), 14);

            MusicDirector.Victory();
            HUD.ShowMessage("The Silent Organ sings again.", 4f);
            SetWalls(false);
            if (SaveSystem.Instance != null) SaveSystem.Instance.Save();
            MaestroDefeated?.Invoke();
            yield return new WaitForSeconds(1.2f);
            LockPlayer(false);
            if (pc != null) pc.InputLocked = false;
            _routine = null;

            yield return new WaitForSeconds(3f);
            TriggerEnding();
        }

        /// <summary>From a save: already beaten. No effects, no ending.</summary>
        public void SetDefeatedImmediate()
        {
            if (_defeated && _gone) return;
            if (_routine != null) { StopCoroutine(_routine); _routine = null; }
            _defeated = true;
            _gone = true;
            _state = State.Defeated;
            _hp = 0;
            ClearAttacks(true);
            if (_lock != null) _lock.enabled = false;
            if (_collider != null) _collider.enabled = false;
            if (presence != null) presence.gameObject.SetActive(false);
            SetWalls(false);
            LockPlayer(false);
            AttackTokens.Release(this);
            if (isActiveAndEnabled) StartCoroutine(FloodLater());
        }

        private IEnumerator FloodLater()
        {
            // Let the organ's own Start (clouds, drone) run first.
            yield return null;
            yield return null;
            yield return null;
            yield return FloodOrgan(0f);
            if (organ != null && organ.jars != null)
                foreach (var j in organ.jars)
                {
                    if (j == null) continue;
                    if (j.glow != null) j.glow.transform.localScale = Vector3.zero;
                    if (j.light != null) j.light.range = 0.01f;
                }
        }

        // ------------------------------------------------------------ the defeat's effects

        private void ShatterMantle()
        {
            GameAudio.Play(GameAudio.Sfx.Parry, transform.position + Vector3.up * 2.2f, 1f, 0.5f);
            GameAudio.Play(GameAudio.Sfx.CrateBreak, transform.position + Vector3.up * 2.2f, 0.9f, 0.7f);
            ThirdPersonCamera.Instance?.Shake(0.2f);
            foreach (var r in mantleRenderers)
            {
                if (r == null || !r.enabled) continue;
                Bounds bb = r.bounds;
                GameFX.Sparks(bb.center, transform.position + Vector3.up, new Color(0.85f, 0.85f, 0.92f), 18, 5f);
                for (int i = 0; i < 4; i++)
                {
                    var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    shard.name = "Pipe Shard";
                    shard.layer = WallLayer;
                    shard.transform.position = bb.center + Vector3.Scale(Random.insideUnitSphere, bb.extents);
                    shard.transform.rotation = Random.rotation;
                    shard.transform.localScale = new Vector3(0.06f, Random.Range(0.18f, 0.4f), 0.06f);
                    var mr = shard.GetComponent<MeshRenderer>();
                    if (r.sharedMaterial != null) mr.sharedMaterial = r.sharedMaterial;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var rb = shard.AddComponent<Rigidbody>();
                    rb.mass = 0.2f;
                    Vector3 out_ = (shard.transform.position - (transform.position + Vector3.up * 1.6f));
                    out_.y = 0f;
                    out_ = out_.sqrMagnitude > 0.001f ? out_.normalized : Random.onUnitSphere;
                    rb.AddForce((out_ + Vector3.up * 1.1f) * Random.Range(3f, 6f), ForceMode.VelocityChange);
                    rb.AddTorque(Random.insideUnitSphere * 10f, ForceMode.VelocityChange);
                    Destroy(shard, Random.Range(2.5f, 3.5f));
                }
                r.enabled = false;
            }
            if (_mist != null) EmitPuffs(transform.position + Vector3.up * 2.2f, 10, 0.8f, 1.6f);
        }

        private IEnumerator BurstJars()
        {
            if (organ == null || organ.jars == null) yield break;
            Transform ot = organ.transform;
            Vector3 homeward = ot.position + ot.forward * 470f;
            homeward.y = 30f;
            int n = 0;
            foreach (var j in organ.jars)
            {
                if (j == null || j.glow == null) continue;
                Vector3 p = j.glow.transform.position;
                Color c = GameSettings.HelixColor(j.note);
                GameFX.ColourBurst(p, GameFX.HelixPalette(), 16);
                GameFX.Notes(p, c, 6);
                if (n % 3 == 0) GameAudio.Play(GameAudio.Sfx.Restore, p, 0.45f, Random.Range(1.1f, 1.6f));
                if (n < 48) MaestroRibbon.Create(p, homeward + Random.insideUnitSphere * 40f, c, ribbonMaterial, Random.Range(5f, 7f));
                j.glow.transform.localScale = Vector3.zero;
                if (j.light != null) j.light.range = 0.01f;
                n++;
                yield return new WaitForSeconds(0.1f);
            }
        }

        /// <summary>Colour floods back into the Silent Organ over <paramref name="seconds"/> (0 = at once).</summary>
        private IEnumerator FloodOrgan(float seconds)
        {
            if (organ == null) yield break;
            // Calm the storm and the drone; the pipes breathe warm air instead of grey.
            organ.droneVolume = 0f;
            organ.lightningIntensity = 0f;
            organ.lightningInterval = new Vector2(1e5f, 1e5f);
            organ.mistColour = new Color(1f, 0.86f, 0.62f, 0.4f);
            foreach (var boltName in new[] { "Lightning Bolt", "Lightning Branch" })
            {
                var bolt = organ.transform.Find(boltName);
                if (bolt != null) bolt.gameObject.SetActive(false);
            }
            if (organ.lightningLight != null) organ.lightningLight.enabled = false;

            // Renderers to warm (not glows, particles or lines).
            var rends = new List<Renderer>();
            var baseCols = new List<Color>();
            foreach (var r in organ.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mat = r.sharedMaterial;
                if (mat == null || mat.shader == null || mat.shader.name.Contains("Glow") || !mat.HasProperty(BaseColorId)) continue;
                rends.Add(r);
                baseCols.Add(mat.GetColor(BaseColorId));
            }
            var flames = organ.flames ?? new SilentOrgan.Flame[0];
            var flameStr = new float[flames.Length];
            var flameCol = new Color[flames.Length];
            for (int i = 0; i < flames.Length; i++)
            {
                flameStr[i] = flames[i] != null ? flames[i].strength : 0f;
                flameCol[i] = flames[i] != null ? flames[i].color : Color.white;
            }
            var cloudsT = organ.transform.Find("Storm Clouds");
            var clouds = cloudsT != null ? cloudsT.GetComponent<ParticleSystem>() : null;
            ParticleSystem.Particle[] parts = null;
            byte[] alpha0 = null;
            if (clouds != null)
            {
                parts = new ParticleSystem.Particle[clouds.main.maxParticles];
                int cnt = clouds.GetParticles(parts);
                alpha0 = new byte[cnt];
                for (int i = 0; i < cnt; i++) alpha0[i] = parts[i].startColor.a;
            }
            var warmGo = new GameObject("Restored Light");
            warmGo.transform.SetParent(organ.transform, false);
            warmGo.transform.position = arenaCentre + Vector3.up * 9f;
            var warm = warmGo.AddComponent<Light>();
            warm.type = LightType.Point;
            warm.color = new Color(1f, 0.8f, 0.55f);
            warm.range = 70f;
            warm.intensity = 0f;
            warm.shadows = LightShadows.None;
            if (organ.consoleLight != null) organ.consoleLight.color = new Color(1f, 0.78f, 0.5f);

            Color tint = new Color(1.12f, 1.03f, 0.9f, 1f);
            var mpb = new MaterialPropertyBlock();
            float dur = Mathf.Max(0f, seconds);
            for (float t = 0f; ; t += Time.deltaTime)
            {
                float u = dur <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                for (int i = 0; i < rends.Count; i++)
                {
                    var r = rends[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(mpb);
                    mpb.SetFloat(SatId, Mathf.Lerp(1f, 1.35f, u));
                    Color bc = baseCols[i];
                    Color want = new Color(bc.r * tint.r, bc.g * tint.g, bc.b * tint.b, bc.a);
                    mpb.SetColor(BaseColorId, Color.Lerp(bc, want, u));
                    r.SetPropertyBlock(mpb);
                }
                for (int i = 0; i < flames.Length; i++)
                {
                    if (flames[i] == null) continue;
                    flames[i].strength = Mathf.Lerp(flameStr[i], flameStr[i] * 1.7f, u);
                    flames[i].color = Color.Lerp(flameCol[i], new Color(1f, 0.72f, 0.32f), u);
                }
                if (clouds != null && alpha0 != null)
                {
                    int cnt = clouds.GetParticles(parts);
                    for (int i = 0; i < cnt && i < alpha0.Length; i++)
                    {
                        Color32 c = parts[i].startColor;
                        c.a = (byte)Mathf.RoundToInt(alpha0[i] * (1f - u));
                        parts[i].startColor = c;
                    }
                    clouds.SetParticles(parts, cnt);
                }
                warm.intensity = Mathf.Lerp(0f, 30f, u);
                if (u >= 1f) break;
                yield return null;
            }
            if (clouds != null)
            {
                clouds.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                clouds.Clear(true);
            }
        }

        private static void TriggerEnding()
        {
            // Prefer a public DemoEnding.PlayNow(...) if one has been added; otherwise start its sequence directly.
            var t = typeof(DemoEnding);
            try
            {
                var playNow = t.GetMethod("PlayNow", BindingFlags.Public | BindingFlags.Static);
                if (playNow != null)
                {
                    var ps = playNow.GetParameters();
                    var args = new object[ps.Length];
                    for (int i = 0; i < ps.Length; i++) args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : null;
                    playNow.Invoke(null, args);
                    return;
                }
                var inst = DemoEnding.Instance;
                if (inst == null || DemoEnding.Playing) return;
                inst.title = "The world sings again";
                inst.subtitle = "Thank you for playing the God's Rhythm demo";
                var begin = t.GetMethod("Begin", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (begin != null) begin.Invoke(inst, null);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[God's Rhythm] Maestro: could not start the ending: " + e.Message);
            }
        }

        // ------------------------------------------------------------ helpers

        private Vector3 OrganForward()
        {
            Vector3 f = organ != null ? organ.transform.forward : transform.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
        }

        private void DriftHome(float dt)
        {
            if (_react.Knocked) return;
            Vector3 p = transform.position;
            Vector3 want = new Vector3(home.x, p.y, home.z);
            transform.position = Vector3.Lerp(p, want, 1f - Mathf.Exp(-1.5f * dt));
        }

        private void UpdateHeight(float dt)
        {
            if (_state == State.Dormant || _state == State.Intro) return;
            _height = Mathf.Lerp(_height, _heightTarget, 1f - Mathf.Exp(-_heightRate * dt));
            float bob = _heightTarget > 0.5f && _state != State.Stagger ? Mathf.Sin(Time.time * 1.6f) * 0.22f : 0f;
            Vector3 p = transform.position;
            transform.position = new Vector3(p.x, _floorY + _height + bob * Mathf.Clamp01(_height), p.z);
            if (_heightTarget > 0.5f && _mist != null && Random.value < dt * 10f)
                EmitPuff(transform.position + Random.insideUnitSphere * 0.6f, Vector3.down * Random.Range(0.5f, 1.4f), Random.Range(0.8f, 1.6f), Random.Range(1.2f, 2f), MistGrey);
        }

        private void UpdateWallLook()
        {
            if (_walls == null || !_walls.activeSelf) return;
            float pulse = 0.55f + 0.25f * Mathf.Sin(Time.time * 2.4f);
            for (int k = 0; k < _wallLines.Length; k++)
            {
                if (_wallLines[k] == null) continue;
                Color c = new Color(0.7f, 0.62f, 1.1f, 1f) * (k == 0 ? pulse : pulse * 0.45f);
                _wallLines[k].startColor = _wallLines[k].endColor = c;
            }
            if (_mist != null && Random.value < Time.deltaTime * 6f)
            {
                float a = Random.value * Mathf.PI * 2f;
                Vector3 p = arenaCentre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * arenaRadius + Vector3.up * Random.Range(0.2f, 1.5f);
                EmitPuff(p, Vector3.up * Random.Range(0.3f, 0.8f), Random.Range(1.2f, 2.4f), Random.Range(2f, 3f), new Color(0.6f, 0.58f, 0.7f, 0.35f));
            }
        }

        private void UpdateFlash(float dt)
        {
            if (_flash <= 0f) return;
            _flash = Mathf.Max(0f, _flash - dt * 6f);
            foreach (var r in bodyRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionId, Color.white * (_flash * _flash * 0.6f));
                r.SetPropertyBlock(_mpb);
            }
        }

        private void PruneLists()
        {
            _notes.RemoveAll(n => n == null);
            _columns.RemoveAll(c => c == null);
            _waves.RemoveAll(w => w == null);
            _zones.RemoveAll(z => z == null);
        }

        private void ShiftAll(int beats)
        {
            foreach (var n in _notes) if (n != null) n.ShiftBeats(beats);
            foreach (var c in _columns) if (c != null) c.ShiftBeats(beats);
            if (_slamBeat != int.MinValue) { _slamBeat += beats; _windFrom += beats; }
            _phaseStartBeat += ((beats + 3) / 4) * 4;
        }

        private void ClearAttacks(bool includeZones)
        {
            foreach (var n in _notes) if (n != null) n.Pop();
            _notes.Clear();
            foreach (var c in _columns) if (c != null) c.Dismiss();
            _columns.Clear();
            foreach (var w in _waves) if (w != null) w.Dismiss();
            _waves.Clear();
            if (includeZones)
            {
                foreach (var z in _zones) if (z != null) Destroy(z.gameObject);
                _zones.Clear();
            }
        }

        private void SetWalls(bool on)
        {
            if (_walls != null && _walls.activeSelf != on) _walls.SetActive(on);
            var tpc = ThirdPersonCamera.Instance;
            if (on)
            {
                // Keep the camera from bumping into the invisible walls.
                if (tpc != null && !_camMaskChanged)
                {
                    _camMaskBefore = tpc.collisionMask;
                    tpc.collisionMask = tpc.collisionMask.value & ~(1 << WallLayer);
                    _camMaskChanged = true;
                }
                if (_mist != null)
                    for (int i = 0; i < 24; i++)
                    {
                        float a = i / 24f * Mathf.PI * 2f;
                        EmitPuff(arenaCentre + new Vector3(Mathf.Sin(a), 0.4f, Mathf.Cos(a)) * arenaRadius, Vector3.up * 0.8f, 2.2f, 2.6f, new Color(0.6f, 0.58f, 0.7f, 0.45f));
                    }
                GameAudio.Play(GameAudio.Sfx.WispOrb, arenaCentre + Vector3.up, 0.7f, 0.4f);
            }
            else RestoreCameraMask();
        }

        private void RestoreCameraMask()
        {
            if (!_camMaskChanged) return;
            var tpc = ThirdPersonCamera.Instance;
            if (tpc != null) tpc.collisionMask = _camMaskBefore;
            _camMaskChanged = false;
        }

        private void LockPlayer(bool locked)
        {
            var pc = PlayerController.Instance;
            if (locked)
            {
                if (pc != null && !pc.InputLocked) { pc.InputLocked = true; _lockedPlayer = true; }
            }
            else if (_lockedPlayer)
            {
                if (pc != null) pc.InputLocked = false;
                _lockedPlayer = false;
            }
        }

        private void EmitPuffs(Vector3 at, int count, float spread, float size)
        {
            for (int i = 0; i < count; i++)
                EmitPuff(at + Random.insideUnitSphere * spread, Random.insideUnitSphere * 0.6f + Vector3.up * 0.4f, size * Random.Range(0.7f, 1.3f), Random.Range(1.6f, 2.6f), MistGrey);
        }

        private void EmitPuff(Vector3 at, Vector3 vel, float size, float life, Color colour)
        {
            if (_mist == null) return;
            var ep = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = vel,
                startSize = size,
                startLifetime = life,
                startColor = colour,
                rotation = Random.Range(0f, 360f),
            };
            _mist.Emit(ep, 1);
        }

        // ------------------------------------------------------------ pose

        private void LateUpdate()
        {
            if (body == null || !body.gameObject.activeInHierarchy) return;
            float dt = Time.deltaTime;
            float t = Time.time;
            _slamPose = Mathf.Max(0f, _slamPose - dt * 3f);

            float y = 0f, x = 0f, z = 0f, bat = 0f;
            if (_slamBeat != int.MinValue && _state == State.Fight)
            {
                float span = Mathf.Max(0.5f, _slamBeat - _windFrom);
                float w = Mathf.Clamp01((float)((MaestroBeat.Now - _windFrom) / span));
                w = w * w * (3f - 2f * w);
                bat = -100f * w;
                x = -10f * w;
                y = 0.08f * w;
            }
            bat += 45f * _slamPose;
            x += 14f * _slamPose;
            y -= 0.15f * _slamPose;
            if (_batonRaise > 0f) { bat = -110f * _batonRaise; x -= 6f * _batonRaise; }

            switch (_state)
            {
                case State.Stagger:
                    y = -0.42f;
                    x = 20f + Mathf.Sin(t * 7f) * 5f;
                    z = Mathf.Sin(t * 5f) * 6f;
                    bat = 35f;
                    break;
                case State.Transition:
                    if (_phase == 2) { bat = -80f; x = -10f; }
                    else { bat = 40f; x = 16f; y = -0.2f; }
                    break;
                case State.Reset:
                    bat = -30f;
                    break;
                case State.Defeated:
                    y = -0.75f * _kneel;
                    x = 26f * _kneel;
                    z = 0f;
                    bat = 55f * _kneel;
                    break;
                default:
                    if (_heightTarget > 0.5f) x += -4f; // floating, he leans back to conduct the pipes
                    break;
            }

            float k = 1f - Mathf.Exp(-12f * dt);
            _poseY = Mathf.Lerp(_poseY, y, k);
            _poseX = Mathf.Lerp(_poseX, x, k);
            _poseZ = Mathf.Lerp(_poseZ, z, k);
            _batonCur = Mathf.Lerp(_batonCur, bat, 1f - Mathf.Exp(-18f * dt));

            // CastPresence rewrites the body every Update, so these offsets never accumulate.
            body.localPosition += new Vector3(0f, _poseY, 0f);
            body.localRotation = Quaternion.Euler(_poseX, 0f, _poseZ) * body.localRotation;
            if (baton != null && Mathf.Abs(_batonCur) > 0.5f) baton.localRotation = _batonRest * Quaternion.Euler(_batonCur, 0f, 0f);
            _react.ApplyPose(body);
            if (_fade > 0f)
            {
                float s = Mathf.Max(0.001f, 1f - _fade);
                Vector3 ls = body.localScale;
                body.localScale = new Vector3(ls.x * Mathf.Lerp(1f, 1.4f, _fade), ls.y * s, ls.z * Mathf.Lerp(1f, 1.4f, _fade));
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.7f, 0.5f, 1f, 0.7f);
            Gizmos.DrawWireSphere(arenaCentre, arenaRadius);
            Gizmos.color = new Color(1f, 0.85f, 0.4f, 0.8f);
            Gizmos.DrawWireSphere(home, 0.6f);
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(checkpoint, 0.5f);
        }
    }
}
