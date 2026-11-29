using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Chapter One, "The Quiet Morning": the story director. A saved state machine that starts once the New
    /// Game intro (or a loaded save) has handed Asa over to the player.
    ///
    /// 0 Morning   - three small errands, in any order: sea-salt pots for Marigold (dock crates), Teodor's net
    ///               (lost in tall grass), and climbing the lookout tower with Pip.
    /// 1 Training  - Teodor's training ground: a combo on the straw dummies, parrying the swinging log on the
    ///               beat, a charged spin on the totem; then he gives Asa his old staff, properly.
    /// 2 Lookout   - Pip calls from the tower. The silence rolls in and a flock of Mute Wisps carries him north
    ///               (cutscene).
    /// 3 RescuePip - Pip hangs in a cage of silence beside the Grey Warden. Freeing the Warden breaks the cage;
    ///               a reunion follows.
    /// 4 Sailors   - the Tidecallers' ship sails in to the east dock, singing. Meeting the captain tells of the
    ///               Hush Fortress, where Pip's song was taken.
    /// 5 SetSail   - talk to the captain to cast off: hands over to the fortress stage (FortressStage.Begin(),
    ///               found by reflection) or a "to be continued" sail-off.
    /// 6 Complete.
    ///
    /// Progress is saved as <see cref="IWorldFlag"/>s ("ch1:..."), so the regular <see cref="SaveSystem"/> autosave
    /// keeps it. Villagers are driven through <see cref="StoryNpc"/> (their Villager's public API). Runs late so
    /// its colour override (the silence draining the world) wins over <see cref="SongZone"/>.
    /// </summary>
    [DefaultExecutionOrder(1003)]
    public sealed class ChapterOne : MonoBehaviour
    {
        public enum Stage { Morning = 0, Training = 1, Lookout = 2, RescuePip = 3, Sailors = 4, SetSail = 5, Complete = 6 }

        public static ChapterOne Instance { get; private set; }

        /// <summary>The chapter exists in this scene and isn't finished (its objective owns the quest line).</summary>
        public static bool InProgress => Instance != null && Instance.isActiveAndEnabled && Instance._stage < Stage.Complete;
        /// <summary>The chapter has started (after the intro / load) and isn't finished.</summary>
        public static bool Active => InProgress && Instance._started;
        /// <summary>The demo ending should wait: the chapter is still being played.</summary>
        public static bool BlocksDemoEnding => InProgress;
        /// <summary>Current objective line ("" before the chapter starts or after it ends).</summary>
        public static string Objective => Active ? Instance._objective : "";
        /// <summary>Increasing number for the current objective (-1 before the chapter starts).</summary>
        public static int ObjectiveIndex => Active ? Instance._objectiveIndex : -1;
        public static Stage CurrentStage => Instance != null ? Instance._stage : Stage.Morning;
        /// <summary>True while one of the chapter's cutscenes holds the camera.</summary>
        public static bool CutscenePlaying { get; private set; }

        /// <summary>
        /// Raised when Asa sets sail with the Tidecallers. A fortress stage can subscribe to take over;
        /// if nothing does, a static FortressStage.Begin() is looked up by reflection.
        /// </summary>
        public static event Action SetSailRequested;

        private static readonly int SilenceId = Shader.PropertyToID("_GR_Silence");

        [Header("Places (assigned by the builder; looked up by name if empty)")]
        public Transform lookoutTower;
        [Tooltip("Height of the tower's platform floor above the tower root.")]
        public float towerTopHeight = 6f;
        public Transform trainingGround;
        public Transform teodorTrainingSpot;
        public Transform[] saltPots = new Transform[0];
        public Transform net;
        public SilenceCage cage;
        public Transform wispFlock;
        public Vector3 villageCenter = new Vector3(-1f, 0f, -29f);

        [Header("The Tidecallers")]
        public Transform ship;
        public Transform shipMoor;
        public Transform shipStart;
        public float shipArriveSeconds = 26f;

        [Header("Training")]
        public int dummyHitsNeeded = 5;
        public int parriesNeeded = 3;
        public float trainingRadius = 9f;

        // ------------------------------------------------------------ saved state
        private Stage _stage = Stage.Morning;
        private bool _saltAsked, _saltDone, _netAsked, _netFound, _netDone, _towerAsked, _towerDone, _train1, _train2;
        private readonly bool[] _pots = new bool[3];
        private bool _restoredAny;
        private readonly List<IWorldFlag> _flags = new List<IWorldFlag>();

        // ------------------------------------------------------------ runtime
        private bool _started;
        private string _objective = "";
        private int _objectiveIndex;
        private StoryNpc _marigold, _teodor, _pip, _captain;
        private readonly List<StoryNpc> _crew = new List<StoryNpc>();
        private GreyWarden _warden;
        private Transform _anchorA, _anchorB;
        private float _greetAt = -1f;
        private string _netDir = "west";

        private int _trainStep, _stepAnnounced, _hits, _finishers, _parries;
        private bool _spun;
        private float _logQuipAt;

        private float _cageHintAt = -1f;
        private float _wardenFreedFor = -1f;
        private bool _pipNeedsHome;

        private float _shipT = -1f;     // 0..1 while sailing in; -1 = not sailing
        private bool _shipMoored;
        private int _songBeat = -1, _songStep;
        private bool _departing;

        private Transform _shotSubject;
        private Vector3 _shotEnd;
        private float _shotLook;

        private float _silenceWeight, _silenceWeightTarget, _silenceRate = 0.5f;
        private const float SilenceValue = 0.9f;
        private float _bars;

        private string _promptText;
        private Vector3 _promptAt;
        private GUIStyle _promptStyle;

        private static readonly int[] Shanty = { 3, 2, 0, 2, 3, -1, 3, 1, 2, 0, -1, 2, 3, 2, 0, -1 };

        // ============================================================ lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            BuildFlags();
        }

        private void OnEnable()
        {
            foreach (var f in _flags) WorldFlags.Register(f);
            TrainingDummy.Struck += OnTrainingStruck;
            TrainingDummy.LogParried += OnLogParried;
            TrainingDummy.LogHitPlayer += OnLogHitPlayer;
        }

        private void OnDisable()
        {
            foreach (var f in _flags) WorldFlags.Unregister(f);
            TrainingDummy.Struck -= OnTrainingStruck;
            TrainingDummy.LogParried -= OnLogParried;
            TrainingDummy.LogHitPlayer -= OnLogHitPlayer;
            if (CutscenePlaying) EndCutscene();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var n in AllNpcs()) if (n != null) n.Talked -= OnNpcTalked;
        }

        private void Start()
        {
            if (lookoutTower == null) lookoutTower = FindNamed("Lookout Tower");
            if (trainingGround == null) trainingGround = FindNamed("Training Ground");
            if (cage == null) cage = FindFirstObjectByType<SilenceCage>(FindObjectsInactive.Include);
            _warden = FindFirstObjectByType<GreyWarden>(FindObjectsInactive.Include);

            _marigold = EnsureNpc("marigold", "Marigold");
            _teodor = EnsureNpc("teodor", "Teodor");
            _pip = EnsureNpc("pip", "Pip");
            _captain = StoryNpc.Find("captain");
            foreach (var id in new[] { "tamsin", "wick", "oyo" })
            {
                var c = StoryNpc.Find(id);
                if (c != null) _crew.Add(c);
            }
            if (_captain != null) _crew.Add(_captain);
            foreach (var n in AllNpcs()) if (n != null) n.Talked += OnNpcTalked;

            _anchorA = new GameObject("Chapter One Shot A").transform;
            _anchorB = new GameObject("Chapter One Shot B").transform;
            _anchorA.SetParent(transform, false);
            _anchorB.SetParent(transform, false);

            if (net != null) _netDir = Dir8(net.position - villageCenter);
            if (wispFlock != null) wispFlock.gameObject.SetActive(false);
        }

        private static Transform FindNamed(string n)
        {
            var go = GameObject.Find(n);
            return go != null ? go.transform : null;
        }

        private static StoryNpc EnsureNpc(string id, string nameContains)
        {
            var n = StoryNpc.Find(id);
            if (n != null) return n;
            foreach (var v in FindObjectsByType<Villager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (v == null || v.displayName == null || v.displayName.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) < 0) continue;
                n = v.GetComponent<StoryNpc>();
                if (n == null) n = v.gameObject.AddComponent<StoryNpc>();
                n.storyId = id;
                return n;
            }
            return null;
        }

        private IEnumerable<StoryNpc> AllNpcs()
        {
            yield return _marigold;
            yield return _teodor;
            yield return _pip;
            foreach (var c in _crew) yield return c;
        }

        // ============================================================ saving

        private sealed class Flag : IWorldFlag
        {
            private readonly Func<bool> _get;
            private readonly Action _restore;
            public Flag(string id, Func<bool> get, Action restore) { FlagId = id; _get = get; _restore = restore; }
            public string FlagId { get; }
            public bool FlagSet => _get();
            public void RestoreFlag() => _restore();
        }

        private void BuildFlags()
        {
            void Add(string id, Func<bool> get, Action restore) => _flags.Add(new Flag("ch1:" + id, get, () => { _restoredAny = true; restore(); }));
            Add("salt-asked", () => _saltAsked, () => _saltAsked = true);
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                Add("salt-pot-" + k, () => _pots[k], () => _pots[k] = true);
            }
            Add("salt-done", () => _saltDone, () => _saltDone = true);
            Add("net-asked", () => _netAsked, () => _netAsked = true);
            Add("net-found", () => _netFound, () => _netFound = true);
            Add("net-done", () => _netDone, () => _netDone = true);
            Add("tower-asked", () => _towerAsked, () => _towerAsked = true);
            Add("tower-done", () => _towerDone, () => _towerDone = true);
            Add("train-dummies", () => _train1, () => _train1 = true);
            Add("train-log", () => _train2, () => _train2 = true);
            for (int s = 1; s <= (int)Stage.Complete; s++)
            {
                var st = (Stage)s;
                Add("stage-" + s, () => _stage >= st, () => { if (_stage < st) _stage = st; });
            }
        }

        // ============================================================ start

        private void StartChapter()
        {
            _started = true;
            // A save from before this chapter existed, with the Warden already freed: pick up at the sailors.
            if (!_restoredAny && SaveSystem.HasSave && _warden != null && _warden.Current == GreyWarden.State.Freed && _stage < Stage.Sailors)
            {
                _stage = Stage.Sailors;
                _saltAsked = _saltDone = _netAsked = _netFound = _netDone = _towerAsked = _towerDone = _train1 = _train2 = true;
                for (int i = 0; i < 3; i++) _pots[i] = true;
            }
            _trainStep = _train2 ? 3 : _train1 ? 2 : 1;
            ApplyLayout();
            RefreshLines();
            if (_stage == Stage.Morning && !_saltAsked && !_netAsked && !_towerAsked) _greetAt = Time.unscaledTime + 3.5f;
        }

        /// <summary>Puts every story piece where the current stage needs it (after a load, or the start).</summary>
        private void ApplyLayout()
        {
            for (int i = 0; i < saltPots.Length && i < 3; i++)
                if (saltPots[i] != null) saltPots[i].gameObject.SetActive(!_pots[i]);
            if (net != null) net.gameObject.SetActive(!_netFound);

            bool wardenFreed = _warden != null && _warden.Current == GreyWarden.State.Freed;
            if (_warden != null) _warden.enabled = _stage >= Stage.RescuePip || wardenFreed;

            if (cage != null)
            {
                if (_stage == Stage.RescuePip && !wardenFreed) cage.Show(true);
                else cage.Show(false);
            }

            if (_pip != null)
            {
                _pip.Freeze(false);
                if (_stage == Stage.RescuePip && cage != null && !wardenFreed)
                {
                    _pip.Freeze(true);
                    cage.Hold(_pip.transform);
                }
                else if ((_stage == Stage.Morning && _towerAsked) || _stage == Stage.Training || _stage == Stage.Lookout) PlacePipOnTower();
                else _pip.GoHome();
            }
            if (_teodor != null)
            {
                if ((_stage == Stage.Training || _stage == Stage.Lookout) && teodorTrainingSpot != null)
                    _teodor.PlaceAt(GroundPoint(teodorTrainingSpot.position), teodorTrainingSpot.eulerAngles.y);
                else _teodor.GoHome();
            }

            bool crewHere = _stage >= Stage.Sailors;
            if (ship != null)
            {
                ship.gameObject.SetActive(crewHere);
                if (crewHere) MoorShip();
            }
            foreach (var c in _crew) if (c != null) { c.gameObject.SetActive(crewHere); if (crewHere) c.HoldStill(true); }
            _shipMoored = crewHere;
        }

        // ============================================================ update

        private void Update()
        {
            if (!_started)
            {
                if (TitleScreen.Active || IntroCutscene.Playing) return;
                if (SaveSystem.Instance != null && !SaveSystem.Loaded) return;
                if (PlayerController.Instance == null) return;
                StartChapter();
            }

            UpdateObjective();
            UpdateNews();
            UpdateShip();
            UpdateSinging();
            _promptText = null;
            if (_stage >= Stage.Complete || CutscenePlaying) return;

            if (_greetAt > 0f && Time.unscaledTime >= _greetAt && !DialogueBox.IsOpen)
            {
                _greetAt = -1f;
                HUD.ShowMessage("Marigold is waving at you from the village.", 3.5f);
            }

            switch (_stage)
            {
                case Stage.Morning: UpdateMorning(); break;
                case Stage.Training: UpdateTraining(); break;
                case Stage.Lookout: UpdateLookout(); break;
                case Stage.RescuePip: UpdateRescue(); break;
                case Stage.Sailors: UpdateSailors(); break;
            }

            if (_pipNeedsHome && _pip != null && PlayerFar(_pip.transform.position, 22f))
            {
                _pipNeedsHome = false;
                _pip.GoHome();
            }
        }

        // ------------------------------------------------------------ morning

        private int PotsTaken()
        {
            int n = 0;
            foreach (var p in _pots) if (p) n++;
            return n;
        }

        private void UpdateMorning()
        {
            var pc = PlayerController.Instance;
            bool canUse = CanInteract(pc);
            bool pressed = canUse && GameInput.Current.InteractPressed;

            // Sea-salt pots on the dock crates.
            if (_saltAsked && !_saltDone)
                for (int i = 0; i < saltPots.Length && i < 3; i++)
                {
                    var pot = saltPots[i];
                    if (_pots[i] || pot == null || !pot.gameObject.activeInHierarchy) continue;
                    if (!InReach(pc, pot.position, 2.2f)) continue; // pots sit on crates: reach a bit further
                    if (canUse) SetPrompt("Take the sea-salt", pot.position + Vector3.up * 0.5f);
                    if (!pressed) continue;
                    _pots[i] = true;
                    pressed = false;
                    pot.gameObject.SetActive(false);
                    GameFX.Sparks(pot.position + Vector3.up * 0.3f, pot.position, new Color(1f, 0.97f, 0.9f), 12, 3f);
                    GameAudio.Play(GameAudio.Sfx.PickupShard, pot.position, 0.8f, 0.9f);
                    int n = PotsTaken();
                    HUD.ShowMessage(n < 3 ? $"Sea-salt pot ({n}/3)" : "That's all three pots! Back to Marigold.", 2.2f);
                    RefreshLines();
                }

            // Teodor's net in the tall grass (it glints now and then so it can be found).
            if (_netAsked && !_netFound && net != null && net.gameObject.activeInHierarchy)
            {
                if (UnityEngine.Random.value < Time.deltaTime * 0.6f)
                    GameFX.Sparks(net.position + Vector3.up * 0.4f, net.position, new Color(1f, 0.95f, 0.7f), 3, 1.2f);
                if (InReach(pc, net.position, 1.9f))
                {
                    if (canUse) SetPrompt("Pick up the net", net.position + Vector3.up * 0.6f);
                    if (pressed)
                    {
                        pressed = false;
                        _netFound = true;
                        net.gameObject.SetActive(false);
                        GameFX.Dust(net.position, 6, 0.3f, 1f);
                        GameAudio.Play(GameAudio.Sfx.GrassCut, net.position, 0.8f, 0.9f);
                        GameAudio.Play(GameAudio.Sfx.PickupShard, net.position, 0.7f, 0.75f);
                        HUD.ShowMessage("You found Teodor's net!", 2.5f);
                        RefreshLines();
                    }
                }
            }

            // Pip waiting on the lookout platform.
            if (_towerAsked && !_towerDone && _pip != null && !_pip.IsWalking && PlayerOnTowerTop() && !DialogueBox.IsOpen)
            {
                _pip.Say(new[]
                {
                    "You made it! Took you long enough. Look - you can see the WHOLE island from up here!",
                    "That's Grandpa's training ground, where he smacks straw men with a stick. And way up north, the dark woods. Mum says never go there.",
                    "The sea looks funny today, though. All flat and quiet. Like it's holding its breath.",
                    "Here. This gull feather's for you. ...No, wait, I'm keeping it. You can look at it.",
                }, () => { _towerDone = true; CheckMorningDone(); RefreshLines(); });
            }
        }

        private void CheckMorningDone()
        {
            if (_stage != Stage.Morning || !_saltDone || !_netDone || !_towerDone) return;
            _stage = Stage.Training;
            _trainStep = 1;
            _stepAnnounced = 0;
            HUD.ShowMessage("All done! Teodor is waiting for you at his training ground.", 4f);
            if (_teodor != null && teodorTrainingSpot != null)
            {
                Vector3 spot = GroundPoint(teodorTrainingSpot.position);
                if (Vector3.Distance(_teodor.transform.position, spot) > 60f) _teodor.PlaceAt(spot, teodorTrainingSpot.eulerAngles.y);
                else _teodor.WalkTo(spot, 3.2f, () => _teodor.PlaceAt(spot, teodorTrainingSpot.eulerAngles.y));
            }
            RefreshLines();
        }

        // ------------------------------------------------------------ training

        private static readonly string[] TrainIntro =
        {
            "There you are. Welcome to my old training ground. Built it with my own two hands, back when they were younger hands.",
            "That staff you've carried since you were knee-high? It was mine, once. Carved from driftwood the year the Singing Stone first hummed.",
            "A staff's not for hurting, Asa. It's for keeping time. Let's see if you can keep it.",
        };

        private static string[] StepLines(int step)
        {
            switch (step)
            {
                case 1:
                    return new[]
                    {
                        "First, the dummies. Press {attack} to swing, and keep pressing: three quick strikes, and a fourth to finish.",
                        "Swing on the beat and the staff bites deeper. Listen for the drum in your chest.",
                    };
                case 2:
                    return new[]
                    {
                        "Good! Now the log. When it swings at you, meet it with {attack} right as it arrives - on the beat - and knock it back.",
                        "Stand in its path, by the frame. Don't flinch. A parry's just a swing with good timing.",
                    };
                default:
                    return new[]
                    {
                        "Last one. Hold {attack} until the staff glows, then let go for a spin.",
                        "Let it go on the beat and it'll sing. Give that totem a proper whirl.",
                    };
            }
        }

        private void UpdateTraining()
        {
            if (trainingGround == null) { FinishTrainingNow(); return; }
            bool near = !PlayerFar(trainingGround.position, trainingRadius);

            // Teodor must be at his spot to teach. If his walk there was interrupted (a talk, a load), send him
            // again; if he's somehow stuck, put him there.
            if (_teodor != null && teodorTrainingSpot != null && !_teodor.IsWalking && !DialogueBox.IsOpen)
            {
                Vector3 spot = GroundPoint(teodorTrainingSpot.position);
                Vector3 off = _teodor.transform.position - spot; off.y = 0f;
                if (off.magnitude > 1.5f)
                {
                    if (off.magnitude > 40f || near) _teodor.PlaceAt(spot, teodorTrainingSpot.eulerAngles.y);
                    else _teodor.WalkTo(spot, 3.2f, () => _teodor.PlaceAt(spot, teodorTrainingSpot.eulerAngles.y));
                }
            }

            if (_trainStep > _stepAnnounced && near && !DialogueBox.IsOpen && _teodor != null && !_teodor.IsWalking)
            {
                var lines = new List<string>();
                if (_stepAnnounced == 0) lines.AddRange(TrainIntro);
                lines.AddRange(StepLines(_trainStep));
                int step = _trainStep;
                if (_teodor.Say(lines)) _stepAnnounced = step;
            }
            if (_stepAnnounced < _trainStep) return;

            if (_trainStep == 1 && _hits >= dummyHitsNeeded && _finishers >= 1)
            {
                _train1 = true;
                _trainStep = 2;
                Praise("Ha! That's the rhythm.");
            }
            else if (_trainStep == 2 && _parries >= parriesNeeded)
            {
                _train2 = true;
                _trainStep = 3;
                Praise("Now THAT'S a parry.");
            }
            else if (_trainStep == 3 && _spun)
            {
                _trainStep = 4;
                StartCoroutine(StaffCeremony());
            }
        }

        private void Praise(string text)
        {
            GameAudio.Play(GameAudio.Sfx.Restore, Vector3.zero, 0.4f, 1.4f);
            HUD.ShowMessage("Teodor: \"" + text + "\"", 2f);
            VoiceLines.Speak(_teodor != null ? _teodor.DisplayName : "Old Teodor", text);
            RefreshLines();
        }

        private void OnTrainingStruck(TrainingDummy d, SwingInfo s)
        {
            if (_stage != Stage.Training || _stepAnnounced < _trainStep || d == null) return;
            if (_trainStep == 1 && d.kind == TrainingDummy.Kind.Dummy)
            {
                _hits++;
                if (s.Kind == SwingKind.Finisher) _finishers++;
            }
            else if (_trainStep == 3 && d.kind == TrainingDummy.Kind.SpinTarget && s.Kind == SwingKind.Spin) _spun = true;
        }

        private void OnLogParried(TrainingDummy d, bool onBeat)
        {
            if (_stage != Stage.Training || _trainStep != 2 || _stepAnnounced < 2) return;
            _parries++;
        }

        private void OnLogHitPlayer(TrainingDummy d)
        {
            if (_stage != Stage.Training || Time.unscaledTime < _logQuipAt) return;
            _logQuipAt = Time.unscaledTime + 8f;
            HUD.ShowMessage($"Teodor: \"Don't flinch! Press {GameInput.AttackKey} as it reaches you - on the beat!\"", 2.8f);
        }

        private void FinishTrainingNow()
        {
            _train1 = _train2 = true;
            _stage = Stage.Lookout;
            RefreshLines();
        }

        private IEnumerator StaffCeremony()
        {
            while (DialogueBox.IsOpen) yield return null;
            BeginCutscene();
            var pc = PlayerController.Instance;
            if (pc != null)
            {
                Vector3 face = _teodor != null ? _teodor.transform.position - pc.transform.position : Vector3.forward;
                SetAnchor(_anchorA, pc.transform.position, face);
                Shot(_anchorA, new Vector3(1.3f, 1.2f, 2.6f), new Vector3(1.9f, 1.4f, 3.4f), 1.1f, 40f);
                GameAudio.Play(GameAudio.Sfx.SongLearned, pc.transform.position, 0.9f, 1f);
                GameFX.Ring(pc.transform.position + Vector3.up * 0.1f, new Color(1f, 0.85f, 0.45f), 5f, 48, 0.35f);
                GameFX.Notes(pc.transform.position + Vector3.up * 1.6f, new Color(1f, 0.85f, 0.45f), 10);
            }
            yield return Wait(0.8f);
            bool done = false;
            if (_teodor == null || !_teodor.Say(new[]
                {
                    "Ha! Now that's how my old staff used to sound.",
                    "It's yours, Asa. Properly yours, from today. Teodor's staff, keeper of the island's time.",
                    "Now go and tell Pip, before he bursts. He's been up that tower all morning, watching the sea.",
                }, () => done = true)) done = true;
            while (!done) yield return null;
            HUD.ShowMessage("Received: Teodor's Staff\nA driftwood staff that keeps the island's time.", 4f);
            GameFX.ColourBurst(pc != null ? pc.transform.position + Vector3.up * 1.4f : Vector3.zero, GameFX.HelixPalette(), 30);
            yield return Wait(0.6f);
            EndCutscene();
            _stage = Stage.Lookout;
            RefreshLines();
        }

        // ------------------------------------------------------------ the lookout: the silence takes Pip

        private void UpdateLookout()
        {
            if (lookoutTower == null) return;
            if (PlayerFar(lookoutTower.position, 13f) || DialogueBox.IsOpen) return;
            var pc = PlayerController.Instance;
            if (pc == null || pc.IsOnBoat || pc.Health == null || pc.Health.IsDead) return;
            StartCoroutine(Abduction());
        }

        private IEnumerator Abduction()
        {
            BeginCutscene();
            DialogueBox.CloseNow();
            var pc = PlayerController.Instance;
            if (_pip != null && !PipOnTowerNow()) PlacePipOnTower();
            Vector3 pipPos = _pip != null ? _pip.transform.position : lookoutTower.position + Vector3.up * towerTopHeight;
            Vector3 cagePos = cage != null ? cage.transform.position + Vector3.up * 1.1f
                : (_warden != null ? _warden.transform.position + Vector3.up * 2f : pipPos + new Vector3(0f, 0f, 50f));
            Vector3 seaDir = pipPos - villageCenter; seaDir.y = 0f;
            if (seaDir.sqrMagnitude < 0.01f) seaDir = Vector3.back;

            // The others come running to the foot of the tower.
            Vector3 toSquare = villageCenter - lookoutTower.position; toSquare.y = 0f;
            toSquare = toSquare.sqrMagnitude > 0.01f ? toSquare.normalized : Vector3.back;
            Vector3 side = Vector3.Cross(Vector3.up, toSquare);
            if (_marigold != null) _marigold.PlaceAt(GroundPoint(lookoutTower.position + toSquare * 5f - side * 1.6f), Yaw(-toSquare));
            if (_teodor != null) _teodor.PlaceAt(GroundPoint(lookoutTower.position + toSquare * 5.2f + side * 1.6f), Yaw(-toSquare));

            // Shot 1: behind Pip on the platform, looking out to sea.
            SetAnchor(_anchorA, pipPos, seaDir);
            Shot(_anchorA, new Vector3(-2.2f, 1.6f, -4.4f), new Vector3(-1.3f, 1.0f, -3.1f), 0.7f, 10f);
            if (_pip != null) _pip.SayTimed(new[]
            {
                "Asa! Up here, quick! Look at the sea - it's gone all flat and grey...",
                "And it's getting quieter. Can you hear it? It's like everything's holding its breath.",
            }, 3.2f);

            yield return Wait(1.6f);
            // The silence rolls in: grey rings sweep in from the sea and the colour drains.
            HUD.Caption("[The wind drops. Every sound fades away]", 4f);
            _silenceWeightTarget = 1f;
            _silenceRate = 0.32f;
            for (int i = 0; i < 6; i++)
            {
                Vector3 at = pipPos + seaDir.normalized * Mathf.Lerp(40f, 4f, i / 5f);
                at.y = SeaY(at) + 0.4f;
                GameFX.Ring(at, new Color(0.6f, 0.61f, 0.66f), 9f, 64, 0.6f);
                GameAudio.Play(GameAudio.Sfx.Splash, at, 0.15f, 0.5f);
                yield return Wait(0.5f);
            }

            // The wisps gather round the platform, spiralling in.
            ShowFlock(true);
            GameAudio.Play(GameAudio.Sfx.WispOrb, pipPos, 1f, 0.8f);
            GameAudio.Play(GameAudio.Sfx.HuskAlert, pipPos, 0.8f, 1.3f);
            float t = 0f;
            while (t < 2.2f)
            {
                float u = t / 2.2f;
                UpdateFlock(pipPos + Vector3.up * 0.9f, Mathf.Lerp(8f, 1.1f, u * u * (3f - 2f * u)), t, 1f);
                t += Dt();
                yield return null;
            }

            // Pip's cry.
            DialogueBox.CloseNow();
            if (_pip != null)
            {
                _pip.Freeze(true);
                _pip.SayTimed(new[] { "ASAAA! HELP! Let go of me! LET GO!" }, 2.4f);
            }
            GameAudio.Play(GameAudio.Sfx.HuskAlert, pipPos, 1f, 1.7f);
            ThirdPersonCamera.Instance?.Shake(0.15f);
            t = 0f;
            while (t < 1.2f)
            {
                UpdateFlock(pipPos + Vector3.up * 0.9f, 1.1f, 2.2f + t, 1f);
                if (_pip != null) _pip.transform.position = pipPos + Vector3.up * (t * 0.8f);
                t += Dt();
                yield return null;
            }

            // Carried off north over the trees.
            Vector3 from = pipPos + Vector3.up * 0.96f;
            Vector3 mid = (from + cagePos) * 0.5f + Vector3.up * 16f;
            Vector3 travel = cagePos - from; travel.y = 0f;
            SetAnchor(_anchorB, from, travel);
            Shot(_anchorB, new Vector3(0f, 3.2f, -8f), new Vector3(0f, 5.5f, -13f), 0f, 5.4f);
            t = 0f;
            const float fly = 4.6f;
            while (t < fly)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / fly);
                Vector3 c = Bezier(from, mid, cagePos, u);
                _anchorB.position = c;
                UpdateFlock(c + Vector3.up * 0.6f, 1.2f, 3.4f + t, 1f);
                if (_pip != null) _pip.transform.position = c - Vector3.up * 0.4f;
                if (Mathf.Abs(t % 0.7f) < Dt()) GameFX.Sparks(c, c + Vector3.up, new Color(0.55f, 0.55f, 0.62f), 4, 2f);
                t += Dt();
                yield return null;
            }

            // Into the cage of silence.
            if (cage != null)
            {
                cage.Show(true);
                if (_pip != null) cage.Hold(_pip.transform);
                GameFX.Ring(cage.transform.position + Vector3.up * 0.2f, new Color(0.55f, 0.55f, 0.62f), 6f, 48, 0.4f);
            }
            else if (_pip != null) _pip.gameObject.SetActive(false);
            ShowFlock(false);

            // Shot 3: back at the tower, everyone staring north.
            if (pc != null)
            {
                Vector3 north = cagePos - pc.transform.position; north.y = 0f;
                SetAnchor(_anchorA, pc.transform.position, north);
                Shot(_anchorA, new Vector3(1.5f, 1.5f, 2.8f), new Vector3(2f, 1.7f, 3.6f), 1.2f, 20f);
            }
            HUD.Caption("[The villagers gasp]", 3f);
            foreach (var v in new[] { _marigold, _teodor })
                if (v != null) GameFX.Ring(v.transform.position + Vector3.up * 0.2f, new Color(1f, 0.95f, 0.85f), 3f, 30, 0.25f);
            yield return Wait(0.6f);
            bool done = false;
            if (_marigold == null || !_marigold.SayTimed(new[] { "Pip! Oh, mercy, mercy - they've carried him off north!" }, 3f, () => done = true)) done = true;
            while (!done) yield return null;
            done = false;
            if (_teodor == null || !_teodor.SayTimed(new[]
                {
                    "The north woods... where the grey thing kneels.",
                    "My old legs won't get me there in time. Asa - you've the staff. Bring my grandson home.",
                }, 3.3f, () => done = true)) done = true;
            while (!done) yield return null;

            _silenceWeightTarget = 0f;
            _silenceRate = 0.25f;
            EndCutscene();
            _stage = Stage.RescuePip;
            // The Hush brings the night with it: Grey Wardens only walk after dark.
            DayNightCycle.Instance?.FastForwardTo(20.5f, 6f, 7.5f);
            if (_warden != null) _warden.enabled = true;
            if (_marigold != null) _marigold.GoHome();
            if (_teodor != null) _teodor.GoHome();
            HUD.ShowMessage("Rescue Pip from the north woods!", 3.5f);
            RefreshLines();
        }

        private void ShowFlock(bool show)
        {
            if (wispFlock == null) return;
            wispFlock.gameObject.SetActive(show);
        }

        /// <summary>Wisps swirl round a centre: a ring that bobs, each one facing along its path.</summary>
        private void UpdateFlock(Vector3 centre, float radius, float t, float speed)
        {
            if (wispFlock == null) return;
            int n = wispFlock.childCount;
            for (int i = 0; i < n; i++)
            {
                var w = wispFlock.GetChild(i);
                float a = t * 2.4f * speed + i * Mathf.PI * 2f / Mathf.Max(1, n);
                float r = radius * (0.85f + 0.15f * Mathf.Sin(t * 3f + i));
                Vector3 p = centre + new Vector3(Mathf.Cos(a) * r, 0.5f * Mathf.Sin(t * 2.7f + i * 1.7f), Mathf.Sin(a) * r);
                Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                w.position = p;
                w.rotation = Quaternion.LookRotation(tangent, Vector3.up);
            }
        }

        // ------------------------------------------------------------ rescue

        private void UpdateRescue()
        {
            if (_warden != null && !_warden.enabled) _warden.enabled = true;
            // Loaded into this stage in daylight: bring the night back (the Warden only rises after dark).
            var cycle = DayNightCycle.Instance;
            if (cycle != null && !GreyWarden.DarkEnough && !cycle.FastForwarding && _warden != null && _warden.Current != GreyWarden.State.Freed)
                cycle.FastForwardTo(20.5f, 6f, 7.5f);
            if (cage != null && cage.IsShown && _cageHintAt < 0f && !PlayerFar(cage.transform.position, 16f))
            {
                _cageHintAt = Time.unscaledTime;
                HUD.Caption("[Pip's voice, muffled: \"Asa...? Is that you?\"]", 3.5f);
                VoiceLines.Speak(_pip != null ? _pip.DisplayName : "Pip", "Asa...? Is that you?");
                HUD.ShowMessage("Pip is trapped in a cage of silence. Restore the Grey Warden's song to break it!", 4f);
            }

            bool freed = _warden == null ? (cage == null || !PlayerFar(cage.transform.position, 4f)) : _warden.Current == GreyWarden.State.Freed;
            if (!freed) { _wardenFreedFor = -1f; return; }
            if (_wardenFreedFor < 0f) _wardenFreedFor = 0f;
            _wardenFreedFor += Time.unscaledDeltaTime;
            var pc = PlayerController.Instance;
            if (_wardenFreedFor < 3f || DialogueBox.IsOpen || pc == null || pc.Health == null || pc.Health.IsDead) return;
            StartCoroutine(Reunion());
        }

        private IEnumerator Reunion()
        {
            BeginCutscene();
            _stage = Stage.Sailors; // saved now: the reunion plays once
            var pc = PlayerController.Instance;
            Vector3 playerPos = pc != null ? pc.transform.position : Vector3.zero;
            Vector3 at = cage != null ? cage.transform.position : (_warden != null ? _warden.transform.position + _warden.transform.right * 3f : playerPos + Vector3.forward * 3f);
            if (cage != null) cage.Open();
            MusicDirector.Victory();
            StartShipArrival();
            yield return Wait(0.7f);

            if (cage != null) cage.Release();
            if (_pip != null)
            {
                _pip.gameObject.SetActive(true);
                _pip.Freeze(false);
                Vector3 toPlayer = playerPos - at; toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude < 0.01f) toPlayer = Vector3.back;
                Vector3 stand = GroundPoint(at + toPlayer.normalized * 1.3f);
                _pip.PlaceAt(stand, Yaw(toPlayer));
                GameFX.Dust(stand, 6, 0.3f, 1f);
                GameFX.Notes(stand + Vector3.up * 1.2f, new Color(1f, 0.85f, 0.45f), 6);
                SetAnchor(_anchorA, stand, toPlayer);
                Shot(_anchorA, new Vector3(1.1f, 0.9f, 2.4f), new Vector3(0.7f, 0.8f, 1.8f), 0.7f, 45f);
            }
            yield return Wait(0.5f);
            bool done = false;
            if (_pip == null || !_pip.Say(new[]
                {
                    "Asa! You came! I knew you'd come. I mean, I hoped. I mostly knew.",
                    "It was so quiet in there. Like being inside a held breath, forever.",
                    "The wisps kept whispering about a fortress... a Hush Fortress, out past the sea stacks. They said they were taking the songs there.",
                    "And they took mine, Asa. I tried to hum just now and... nothing. Not one note.",
                    "...Wait. Do you hear that? Singing! Real singing! It's coming from the east dock!",
                }, () => done = true)) done = true;
            while (!done) yield return null;

            HUD.Caption("[A sea shanty drifts up from the east shore]", 4f);
            EndCutscene();
            _pipNeedsHome = true;
            HUD.ShowMessage("Singing at the east dock! Go and see.", 3.5f);
            RefreshLines();
        }

        // ------------------------------------------------------------ the Tidecallers

        private void StartShipArrival()
        {
            if (ship == null) { _shipMoored = true; ActivateCrew(); return; }
            ship.gameObject.SetActive(true);
            _shipT = 0f;
            _shipMoored = false;
            foreach (var c in _crew) if (c != null) c.gameObject.SetActive(false);
            UpdateShip();
        }

        private void MoorShip()
        {
            if (ship == null) return;
            Vector3 p = shipMoor != null ? shipMoor.position : ship.position;
            Quaternion r = shipMoor != null ? shipMoor.rotation : ship.rotation;
            p.y = SeaY(p);
            ship.SetPositionAndRotation(p, r);
            _shipT = -1f;
            _shipMoored = true;
        }

        private void ActivateCrew()
        {
            foreach (var c in _crew)
            {
                if (c == null) continue;
                c.gameObject.SetActive(true);
                c.HoldStill(true);
                GameFX.Dust(c.transform.position, 5, 0.3f, 0.8f);
            }
        }

        private void UpdateShip()
        {
            if (ship == null || !ship.gameObject.activeInHierarchy) return;
            float time = Time.time;
            if (_shipT >= 0f && !_departing)
            {
                _shipT += Time.deltaTime / Mathf.Max(1f, shipArriveSeconds);
                Vector3 p3 = shipMoor != null ? shipMoor.position : ship.position;
                Vector3 fwd = shipMoor != null ? shipMoor.forward : Vector3.forward;
                Vector3 p0 = shipStart != null ? shipStart.position : p3 - fwd * 90f + Vector3.right * 60f;
                Vector3 p2 = p3 - fwd * 24f;
                Vector3 p1 = Vector3.Lerp(p0, p2, 0.45f);
                float u = 1f - (1f - Mathf.Clamp01(_shipT)) * (1f - Mathf.Clamp01(_shipT)); // ease out: slows into the mooring
                Vector3 pos = Cubic(p0, p1, p2, p3, u);
                Vector3 tan = Cubic(p0, p1, p2, p3, Mathf.Min(1f, u + 0.01f)) - Cubic(p0, p1, p2, p3, Mathf.Max(0f, u - 0.01f));
                tan.y = 0f;
                Quaternion rot = tan.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(tan.normalized, Vector3.up) : ship.rotation;
                pos.y = SeaY(pos);
                ship.SetPositionAndRotation(pos, rot * Quaternion.Euler(Mathf.Sin(time * 0.7f) * 1.5f, 0f, Mathf.Sin(time * 0.9f) * 2.5f));
                if (_shipT >= 1f)
                {
                    MoorShip();
                    ActivateCrew();
                    GameAudio.Play(GameAudio.Sfx.Splash, ship.position, 0.8f, 0.6f);
                }
                return;
            }
            if (_shipMoored && !_departing)
            {
                Vector3 p = shipMoor != null ? shipMoor.position : ship.position;
                Quaternion r = shipMoor != null ? shipMoor.rotation : Quaternion.Euler(0f, ship.eulerAngles.y, 0f);
                p.y = SeaY(p);
                ship.SetPositionAndRotation(p, r * Quaternion.Euler(Mathf.Sin(time * 0.6f) * 1.2f, 0f, Mathf.Sin(time * 0.8f) * 2f));
            }
        }

        /// <summary>The crew sing while Asa is near: notes rise over them and a shanty plays softly on the beat.</summary>
        private void UpdateSinging()
        {
            if (_stage < Stage.Sailors || _captain == null || !_captain.gameObject.activeInHierarchy) return;
            if (DialogueBox.IsOpen && !CutscenePlaying) return;
            var pc = PlayerController.Instance;
            if (pc == null) return;
            float d = Vector3.Distance(pc.transform.position, _captain.transform.position);
            if (d > 30f) return;
            var s = GameSession.Instance;
            int beat = s != null && s.Beat != null ? s.Beat.BeatIndex : Mathf.FloorToInt(Time.time / 0.625f);
            if (beat == _songBeat) return;
            _songBeat = beat;
            int n = Shanty[_songStep % Shanty.Length];
            _songStep++;
            float vol = 0.24f * (1f - d / 30f) * (CutscenePlaying ? 1.4f : 1f);
            if (n >= 0) GameAudio.PlayNote(Bases.All[n], vol);
            if (beat % 2 == 0)
            {
                var pal = GameFX.HelixPalette();
                for (int i = 0; i < _crew.Count; i++)
                {
                    var c = _crew[i];
                    if (c == null || !c.gameObject.activeInHierarchy) continue;
                    GameFX.Notes(c.transform.position + Vector3.up * (c.markerHeight - 0.2f), pal[(i + beat / 2) % pal.Length], 1);
                }
            }
        }

        private void UpdateSailors()
        {
            if (!_shipMoored || _captain == null || !_captain.gameObject.activeInHierarchy) return;
            if (PlayerFar(_captain.transform.position, 11f) || DialogueBox.IsOpen) return;
            var pc = PlayerController.Instance;
            if (pc == null || pc.IsOnBoat) return;
            StartCoroutine(MeetCrew());
        }

        private IEnumerator MeetCrew()
        {
            BeginCutscene();
            var pc = PlayerController.Instance;
            Vector3 playerPos = pc != null ? pc.transform.position : (_captain != null ? _captain.transform.position : Vector3.zero);
            if (ship != null)
            {
                Vector3 toShore = playerPos - ship.position; toShore.y = 0f;
                if (toShore.sqrMagnitude < 0.01f) toShore = Vector3.left;
                SetAnchor(_anchorA, ship.position, Vector3.Cross(Vector3.up, toShore).sqrMagnitude > 0.01f ? Vector3.Cross(toShore, Vector3.up) : Vector3.forward);
                // Looking at the ship from the shore side, gliding along her length.
                Vector3 shoreLocal = _anchorA.InverseTransformDirection(toShore.normalized);
                Shot(_anchorA, shoreLocal * 13f + new Vector3(0f, 4f, -6f), shoreLocal * 11f + new Vector3(0f, 3.4f, 5f), 3f, 5f);
            }
            HUD.Caption("[The Tidecallers sing a rolling sea shanty]", 4f);
            yield return Wait(4.6f);
            if (_captain != null)
            {
                Vector3 toCap = _captain.transform.position - playerPos; toCap.y = 0f;
                SetAnchor(_anchorB, _captain.transform.position, -toCap);
                Shot(_anchorB, new Vector3(0.9f, 1.3f, 2.6f), new Vector3(0.6f, 1.2f, 2f), 1.4f, 60f);
            }
            bool done = false;
            if (_captain == null || !_captain.Say(new[]
                {
                    "Ahoy, the island! Well now. A youngster with a staff, and an island that's lost its voice. We heard your Warden sing clear across the water.",
                    "Captain Isolde Brine, of the good ship Merry Refrain. We're the Tidecallers. We sail where the songs have gone quiet, and we sing them back, one shanty at a time.",
                    "This silence of yours isn't weather, friend. It rolls out of the Hush Fortress - a grey keep far out at sea, where no gull dares fly.",
                    "Those wisps were carrying songs there. Your Pip's song was torn clean out of him and taken to that keep. He'll not hum a note till it's brought home.",
                    "The Refrain sails on the evening tide. Come with us, Asa, and bring that staff. Talk to me when you're ready to cast off.",
                }, () => done = true)) done = true;
            while (!done) yield return null;
            EndCutscene();
            _stage = Stage.SetSail;
            HUD.ShowMessage("Talk to Captain Brine when you're ready to set sail.", 4f);
            RefreshLines();
        }

        private void Depart()
        {
            if (_departing || _stage != Stage.SetSail) return;
            _stage = Stage.Complete;
            RefreshLines();
            if (SetSailRequested != null)
            {
                SetSailRequested.Invoke();
                return;
            }
            if (TryBeginFortress()) return;
            StartCoroutine(SailOffFallback());
        }

        /// <summary>Calls a static FortressStage.Begin() if another module provides one (no compile-time link).</summary>
        private static bool TryBeginFortress()
        {
            try
            {
                Type type = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    type = asm.GetType("GodsRhythm.Game.FortressStage", false);
                    if (type != null) break;
                }
                if (type == null)
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        Type[] types;
                        try { types = asm.GetTypes(); }
                        catch (ReflectionTypeLoadException e) { types = e.Types; }
                        if (types == null) continue;
                        foreach (var t in types)
                            if (t != null && t.Name == "FortressStage") { type = t; break; }
                        if (type != null) break;
                    }
                if (type == null) return false;
                var m = type.GetMethod("Begin", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                if (m == null) return false;
                object result = m.Invoke(null, null);
                return !(result is bool ok) || ok;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[God's Rhythm] Chapter One: could not start the fortress stage: " + e.Message);
                return false;
            }
        }

        private IEnumerator SailOffFallback()
        {
            _departing = true;
            BeginCutscene();
            if (ship != null)
            {
                SetAnchor(_anchorA, ship.position, ship.forward);
                Shot(_anchorA, new Vector3(-16f, 6f, -10f), new Vector3(-22f, 9f, 6f), 2f, 9f);
            }
            HUD.ShowMessage("The Merry Refrain sets sail for the Hush Fortress...", 5f);
            VoiceLines.Narrate("The Merry Refrain sets sail for the Hush Fortress...");
            Vector3 from = ship != null ? ship.position : Vector3.zero;
            Vector3 to = ship != null ? from + ship.forward * 50f + Vector3.right * 70f : Vector3.zero;
            float t = 0f;
            while (t < 9f)
            {
                if (ship != null)
                {
                    float u = Mathf.SmoothStep(0f, 1f, t / 9f);
                    Vector3 p = Vector3.Lerp(from, to, u);
                    p.y = SeaY(p);
                    Vector3 dir = to - from; dir.y = 0f;
                    ship.SetPositionAndRotation(p, Quaternion.Slerp(ship.rotation, Quaternion.LookRotation(dir.normalized), Dt() * 0.8f));
                }
                t += Dt();
                yield return null;
            }
            EndCutscene();
            HUD.ShowMessage("To be continued: the Hush Fortress.", 5f);
            VoiceLines.Narrate("To be continued: the Hush Fortress.");
        }

        // ============================================================ talking

        private void OnNpcTalked(StoryNpc n)
        {
            if (n == null || !_started) return;
            switch (n.storyId)
            {
                case "marigold":
                    if (_stage != Stage.Morning) break;
                    if (!_saltAsked) { _saltAsked = true; HUD.ShowMessage("Errand: fetch 3 sea-salt pots from the crates by the east dock.", 3.5f); }
                    else if (!_saltDone && PotsTaken() >= 3)
                    {
                        _saltDone = true;
                        var pc = PlayerController.Instance;
                        if (pc != null) Pickup.Spawn(pc.transform.position + (n.transform.position - pc.transform.position) * 0.5f + Vector3.up * 0.5f, PickupKind.Heart);
                        GameAudio.Play(GameAudio.Sfx.Restore, Vector3.zero, 0.4f, 1.3f);
                        HUD.ShowMessage("Errand done: sea-salt for Marigold.", 2.5f);
                        CheckMorningDone();
                    }
                    break;
                case "teodor":
                    if (_stage != Stage.Morning) break;
                    if (!_netAsked) { _netAsked = true; HUD.ShowMessage($"Errand: find Teodor's net in the tall grass {_netDir} of the village.", 3.5f); }
                    else if (_netFound && !_netDone)
                    {
                        _netDone = true;
                        GameAudio.Play(GameAudio.Sfx.Restore, Vector3.zero, 0.4f, 1.3f);
                        HUD.ShowMessage("Errand done: Teodor's net.", 2.5f);
                        CheckMorningDone();
                    }
                    break;
                case "pip":
                    if (_stage == Stage.Morning && !_towerAsked)
                    {
                        _towerAsked = true;
                        HUD.ShowMessage("Errand: climb the lookout tower with Pip.", 3.5f);
                        SendPipToTower();
                    }
                    break;
                case "captain":
                    if (_stage == Stage.SetSail) Depart();
                    break;
            }
            RefreshLines();
        }

        private void SendPipToTower()
        {
            if (_pip == null || lookoutTower == null) return;
            Vector3 foot = LadderFoot();
            if (Vector3.Distance(_pip.transform.position, foot) > 70f) { PlacePipOnTower(); return; }
            _pip.WalkTo(foot, 4.2f, () =>
            {
                GameFX.Dust(_pip.transform.position, 4, 0.25f, 0.6f);
                PlacePipOnTower();
            });
        }

        private Vector3 LadderFoot()
        {
            Vector3 toSquare = villageCenter - lookoutTower.position; toSquare.y = 0f;
            toSquare = toSquare.sqrMagnitude > 0.01f ? toSquare.normalized : -lookoutTower.forward;
            return GroundPoint(lookoutTower.position + toSquare * 2.8f);
        }

        private Vector3 PipTopPosition()
        {
            if (lookoutTower == null) return _pip != null ? _pip.transform.position : Vector3.zero;
            return lookoutTower.TransformPoint(new Vector3(0.6f, towerTopHeight + 0.02f, 0.7f));
        }

        private void PlacePipOnTower()
        {
            if (_pip == null || lookoutTower == null) return;
            Vector3 out_ = lookoutTower.position - villageCenter; out_.y = 0f;
            _pip.PlaceAt(PipTopPosition(), Yaw(out_.sqrMagnitude > 0.01f ? out_ : Vector3.forward));
        }

        private bool PipOnTowerNow() => _pip != null && lookoutTower != null && (_pip.transform.position - PipTopPosition()).sqrMagnitude < 1f;

        private bool PlayerOnTowerTop()
        {
            var pc = PlayerController.Instance;
            if (pc == null || lookoutTower == null) return false;
            Vector3 top = lookoutTower.position + Vector3.up * towerTopHeight;
            Vector3 d = pc.transform.position - top;
            if (d.y < -0.7f || d.y > 2f) return false;
            d.y = 0f;
            return d.magnitude < 2.4f;
        }

        // ------------------------------------------------------------ lines and markers

        private void RefreshLines()
        {
            if (_marigold != null) _marigold.SetLines(MarigoldLines());
            if (_teodor != null) _teodor.SetLines(TeodorLines());
            if (_pip != null) _pip.SetLines(PipLines());
            if (_captain != null) _captain.SetLines(CaptainLines());
        }

        private string[] MarigoldLines()
        {
            switch (_stage)
            {
                case Stage.Morning:
                    if (!_saltAsked) return new[]
                    {
                        "Asa! There you are, sleepyhead. Did you hear it last night? Not a whisper. Even the gulls held their tongues.",
                        "And now my dough won't rise. It needs a pinch of sea-salt and a song, and I'm out of both.",
                        "Be a dear and fetch me three pots of sea-salt from the crates by the east dock? Three, mind. I'll have something warm for you.",
                    };
                    if (!_saltDone && PotsTaken() < 3) return new[] { $"Three pots of sea-salt, dear - you've {PotsTaken()}. They're stacked on the crates by the east dock." };
                    if (!_saltDone) return new[]
                    {
                        "Oh, you angel! Three pots, and not a grain spilled.",
                        "Here - a warm roll for the road. Heroes run on bread, you know.",
                    };
                    return new[] { "Off you go, dear. And see if old Teodor's found that net of his - he's been grumbling all morning." };
                case Stage.Training: return new[] { "Teodor's out at his training ground. Mind he doesn't make you do push-ups." };
                case Stage.Lookout: return new[] { "Pip's been up that tower since sunrise. Tell him to come down for a roll, would you?" };
                case Stage.RescuePip: return new[] { "Please, Asa... bring our Pip home. I'll keep the oven warm." };
                default: return new[]
                {
                    "Sailors! Singing ones! I've not heard a shanty since I was a girl.",
                    "Bring them up for bread before you go, dear. Singers are always hungry.",
                };
            }
        }

        private string[] TeodorLines()
        {
            switch (_stage)
            {
                case Stage.Morning:
                    if (!_netAsked) return new[]
                    {
                        "Morning, Asa. You've a look on you like you slept on a pinecone.",
                        $"I've lost my good net. Left it drying in the tall grass {_netDir} of the village, and with this silence I couldn't even hear it flap.",
                        "Find it for an old man? Look for the cork floats. Stand right on it and press {interact}.",
                    };
                    if (!_netFound) return new[] { $"Tall grass, {_netDir} of the village. Look for the cork floats - red and white, like my nose." };
                    if (!_netDone) return new[]
                    {
                        "My net! Not a knot out of place. You've sharp eyes, Asa.",
                        "Tell you what. When you've helped the others, come and find me. Time you learned to swing that staff properly.",
                    };
                    return new[] { "See to the others first, then come and find me. We've training to do." };
                case Stage.Training:
                    if (_stepAnnounced == 0) return new[] { "There you are! Come into the ring, Asa." };
                    return StepLines(Mathf.Clamp(_trainStep, 1, 3));
                case Stage.Lookout: return new[] { "Go on, Pip's waiting for you up the tower. That boy's got more bounce than a herring in a bucket." };
                case Stage.RescuePip: return new[] { "Bring him home, Asa. The north woods, past the meadow." };
                default: return new[]
                {
                    "Sailors at my dock, singing like the old days. A singing ship's a lucky ship, Asa.",
                    "If they're heading where I think they're heading... you take that staff with you.",
                };
            }
        }

        private string[] PipLines()
        {
            switch (_stage)
            {
                case Stage.Morning:
                    if (!_towerAsked) return new[]
                    {
                        "Asa! Asa! You're awake! I've been awake for HOURS.",
                        "Come up the lookout tower with me! You can see the whole sea from the top, and I found a gull feather up there. It's mine now.",
                        "Race you! Climb the ladder - I'll be at the top!",
                    };
                    if (!_towerDone) return new[] { "Come on, slowpoke! Climb the ladder!" };
                    return new[] { "I'm keeping watch. Nothing gets past Lookout Pip!" };
                case Stage.Training: return new[] { "Grandpa's waiting at the training ground! Whack a dummy for me!" };
                case Stage.Lookout: return new[] { "Asa! Come up here, quick! Something's wrong with the sea!" };
                case Stage.RescuePip: return new[] { "..." };
                default: return new[]
                {
                    "I can't hum anymore, Asa. I try, and nothing comes out. Like my song fell out of my pocket.",
                    "The sailors know where songs go. Go and talk to them! I'll keep watch. From the ground. Mostly.",
                };
            }
        }

        private string[] CaptainLines()
        {
            switch (_stage)
            {
                case Stage.SetSail: return new[]
                {
                    "The Merry Refrain is ready when you are. Say the word and we cast off for the Hush Fortress.",
                    "All aboard, then! Hold fast to that staff, Asa - and sing if you're scared. Works for us.",
                };
                case Stage.Complete: return new[] { "Steady as she goes, Asa." };
                default: return new[] { "Ahoy! Give us a moment, friend - it's rude to stop a shanty halfway." };
            }
        }

        private void UpdateNews()
        {
            bool morning = _stage == Stage.Morning;
            if (_marigold != null) _marigold.HasNews = morning && (!_saltAsked || (!_saltDone && PotsTaken() >= 3));
            if (_teodor != null) _teodor.HasNews = (morning && (!_netAsked || (_netFound && !_netDone))) || (_stage == Stage.Training && _stepAnnounced == 0);
            if (_pip != null) _pip.HasNews = (morning && !_towerAsked) || _stage == Stage.Lookout;
            if (_captain != null) _captain.HasNews = _stage == Stage.SetSail || (_stage == Stage.Sailors && _shipMoored);
        }

        private void UpdateObjective()
        {
            string text;
            int index;
            switch (_stage)
            {
                case Stage.Morning:
                {
                    int done = (_saltDone ? 1 : 0) + (_netDone ? 1 : 0) + (_towerDone ? 1 : 0);
                    index = done * 10;
                    int pots = PotsTaken();
                    if (_saltAsked && !_saltDone)
                    {
                        text = pots < 3 ? $"Fetch sea-salt pots from the dock crates ({pots}/3)" : "Bring the sea-salt to Marigold";
                        index += pots < 3 ? 1 : 2;
                    }
                    else if (_netAsked && !_netDone)
                    {
                        text = !_netFound ? $"Find Teodor's net in the tall grass {_netDir} of the village" : "Return the net to Teodor";
                        index += !_netFound ? 3 : 4;
                    }
                    else if (_towerAsked && !_towerDone) { text = "Climb the lookout tower to meet Pip"; index += 5; }
                    else text = $"Morning errands: help Marigold, Teodor and Pip ({done}/3)";
                    break;
                }
                case Stage.Training:
                    index = 100 + (_stepAnnounced == 0 ? 0 : _trainStep);
                    if (_stepAnnounced == 0) text = "Meet Teodor at the training ground";
                    else if (_trainStep == 1) text = _hits < dummyHitsNeeded
                        ? $"Strike the practice dummies ({_hits}/{dummyHitsNeeded})"
                        : "Finish a full combo on a dummy";
                    else if (_trainStep == 2) text = $"Parry the swinging log on the beat ({_parries}/{parriesNeeded})";
                    else text = "Hit the totem with a charged spin";
                    break;
                case Stage.Lookout: index = 200; text = "Find Pip at the lookout tower"; break;
                case Stage.RescuePip: index = 300; text = "Rescue Pip from the north woods"; break;
                case Stage.Sailors: index = 400; text = "Meet the singing sailors at the east dock"; break;
                case Stage.SetSail: index = 500; text = "Talk to Captain Brine to set sail"; break;
                default: index = 600; text = ""; break;
            }
            _objective = text;
            _objectiveIndex = index;
        }

        // ============================================================ cutscene helpers

        private void BeginCutscene()
        {
            CutscenePlaying = true;
            var pc = PlayerController.Instance;
            if (pc != null) pc.InputLocked = true;
        }

        private void EndCutscene()
        {
            CutscenePlaying = false;
            // Cut any shot still running short: the gameplay camera eases back in by itself.
            var tpc = ThirdPersonCamera.Instance;
            if (tpc != null && tpc.InCinematic && _shotSubject != null)
                tpc.PlayCinematic(_shotSubject, _shotEnd, _shotEnd, _shotLook, 0.01f);
            _shotSubject = null;
            var pc = PlayerController.Instance;
            if (pc != null && !DialogueBox.IsOpen && !TitleScreen.Active) pc.InputLocked = false;
        }

        private void Shot(Transform subject, Vector3 from, Vector3 to, float lookHeight, float seconds)
        {
            var tpc = ThirdPersonCamera.Instance;
            if (tpc == null || subject == null) return;
            tpc.PlayCinematic(subject, from, to, lookHeight, seconds);
            _shotSubject = subject;
            _shotEnd = to;
            _shotLook = lookHeight;
        }

        private static void SetAnchor(Transform a, Vector3 pos, Vector3 facing)
        {
            if (a == null) return;
            facing.y = 0f;
            a.SetPositionAndRotation(pos, Quaternion.LookRotation(facing.sqrMagnitude > 0.0001f ? facing.normalized : Vector3.forward, Vector3.up));
        }

        private static float Dt() => HUD.IsMenuOpen ? 0f : Time.unscaledDeltaTime;

        private static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { t += Dt(); yield return null; }
        }

        // ============================================================ colour, bars and prompts

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            _silenceWeight = Mathf.MoveTowards(_silenceWeight, _silenceWeightTarget, dt * _silenceRate);
            if (_silenceWeight > 0.0001f)
            {
                float zone = Shader.GetGlobalFloat(SilenceId);
                Shader.SetGlobalFloat(SilenceId, Mathf.Lerp(zone, SilenceValue, Mathf.SmoothStep(0f, 1f, _silenceWeight)));
            }
            _bars = Mathf.MoveTowards(_bars, CutscenePlaying ? 1f : 0f, dt * 1.6f);
        }

        private void SetPrompt(string text, Vector3 at)
        {
            _promptText = text;
            _promptAt = at;
        }

        private void OnGUI()
        {
            float s = Screen.height / 1080f;
            if (_bars > 0.001f)
            {
                GUI.depth = 10;
                float bh = Screen.height * 0.1f * Mathf.SmoothStep(0f, 1f, _bars);
                var prev = GUI.color;
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0, 0, Screen.width, bh), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0, Screen.height - bh, Screen.width, bh), Texture2D.whiteTexture);
                GUI.color = prev;
            }

            if (string.IsNullOrEmpty(_promptText) || CutscenePlaying || DialogueBox.IsOpen || HUD.Hidden || HUD.IsMenuOpen || TitleScreen.Active) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(_promptAt);
            if (sp.z <= 0.1f) return;
            if (_promptStyle == null)
                _promptStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            _promptStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(22f * s * GameSettings.TextScale));
            string key = GameInput.InteractKey;
            Vector2 ts = _promptStyle.CalcSize(new GUIContent(_promptText));
            float h = 40f * s, kw = 34f * s;
            var r = new Rect(sp.x - (ts.x + kw + 30f * s) * 0.5f, Screen.height - sp.y - h, ts.x + kw + 30f * s, h);
            PromptDraw.Round(r, new Color(0.08f, 0.1f, 0.2f, 0.82f), h * 0.5f);
            var kr = new Rect(r.x + 6f * s, r.y + 5f * s, kw, h - 10f * s);
            PromptDraw.Round(kr, new Color(1f, 0.86f, 0.45f, 1f), (h - 10f * s) * 0.5f);
            _promptStyle.alignment = TextAnchor.MiddleCenter;
            _promptStyle.normal.textColor = new Color(0.2f, 0.12f, 0.05f);
            GUI.Label(kr, key, _promptStyle);
            _promptStyle.alignment = TextAnchor.MiddleLeft;
            _promptStyle.normal.textColor = new Color(1f, 0.98f, 0.92f);
            GUI.Label(new Rect(kr.xMax + 10f * s, r.y, ts.x + 8f * s, h), _promptText, _promptStyle);
        }

        // ============================================================ small helpers

        private static bool CanInteract(PlayerController pc)
        {
            if (pc == null || pc.InputLocked || pc.IsOnBoat || pc.IsClimbing) return false;
            if (DialogueBox.IsOpen || HUD.IsMenuOpen || TitleScreen.Active || CutscenePlaying) return false;
            if (Time.frameCount == DialogueBox.LastClosedFrame) return false;
            if (HelixController.Instance != null && HelixController.Instance.IsOut) return false;
            return Villager.FindTalkable(pc) == null;
        }

        private static bool InReach(PlayerController pc, Vector3 p, float range)
        {
            if (pc == null) return false;
            Vector3 d = pc.transform.position - p;
            if (Mathf.Abs(d.y) > 2f) return false;
            d.y = 0f;
            return d.magnitude <= range;
        }

        private static bool PlayerFar(Vector3 p, float range)
        {
            var pc = PlayerController.Instance;
            if (pc == null) return true;
            Vector3 d = pc.transform.position - p;
            d.y = 0f;
            return d.magnitude > range;
        }

        private static float Yaw(Vector3 dir)
        {
            dir.y = 0f;
            return dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir).eulerAngles.y : 0f;
        }

        private static Vector3 GroundPoint(Vector3 p)
        {
            var hits = Physics.RaycastAll(new Vector3(p.x, p.y + 30f, p.z), Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 result = p;
            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                if (h.collider.GetComponentInParent<PlayerController>() != null || h.collider.GetComponentInParent<Villager>() != null) continue;
                // The highest surface at or below a little above the requested point (so tower floors win only when asked for).
                if (h.point.y > p.y + 1.5f) continue;
                float d = Mathf.Abs(h.point.y - p.y);
                if (d < best) { best = d; result = h.point; }
            }
            return result;
        }

        private static float SeaY(Vector3 p) => OceanSystem.Instance != null ? OceanSystem.Instance.HeightAt(p) : 0f;

        private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        private static Vector3 Cubic(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }

        private static string Dir8(Vector3 d)
        {
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return "near the middle";
            float a = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; // 0 = north (+Z), 90 = east
            string[] names = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            int i = Mathf.RoundToInt(Mathf.Repeat(a, 360f) / 45f) % 8;
            return names[i];
        }
    }
}
