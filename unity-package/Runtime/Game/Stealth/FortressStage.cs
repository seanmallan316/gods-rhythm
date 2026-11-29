using System;
using System.Collections;
using GodsRhythm.Core.Locomotion;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The Hush Fortress stealth stage: a grey fortress on a sea-stack islet where the silence is made.
    /// Asa sneaks up three tiers past sweeping <see cref="Searchlight"/>s and patrolling <see cref="HushSentry"/>s,
    /// hiding in tall grass and barrels (<see cref="HidingSpot"/>), to the <see cref="SongJar"/> on the keep roof.
    ///
    /// The stage begins when Asa sets foot on the islet (or when <see cref="Begin"/> is called). Being caught
    /// costs no health: the screen fades out and Asa is put back at the last checkpoint reached. Opening the jar
    /// completes the stage (saved through the jar's <see cref="WorldFlags"/> entry).
    ///
    /// Everything other code needs is static, so a story director can hook in without a reference:
    /// <see cref="Begin"/>, <see cref="Leave"/>, <see cref="Active"/>, <see cref="IsCompleted"/> and the events
    /// <see cref="StageBegun"/>, <see cref="CheckpointReached"/>, <see cref="PlayerCaught"/>,
    /// <see cref="StageCompleted"/>, <see cref="StageLeft"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FortressStage : MonoBehaviour
    {
        public static FortressStage Instance { get; private set; }

        /// <summary>True while the stage is running (guards and lights can catch Asa).</summary>
        public static bool Active => Instance != null && Instance._active;
        /// <summary>True once Pip's song has been freed from the jar.</summary>
        public static bool IsCompleted => Instance != null && Instance._completed;
        /// <summary>True during the caught fade-out / respawn.</summary>
        public static bool IsCatching => Instance != null && Instance._catching;
        /// <summary>True for a moment after a respawn or the intro (nobody can spot Asa).</summary>
        public static bool InGrace => Instance != null && Time.time < Instance._graceUntil;
        /// <summary>Index of the last checkpoint reached (0 = the dock).</summary>
        public static int CurrentCheckpoint => Instance != null ? Instance._checkpoint : 0;
        /// <summary>Centre of the fortress islet (world).</summary>
        public static Vector3 Centre => Instance != null ? Instance.transform.position : Vector3.zero;
        /// <summary>Where Asa lands (the first checkpoint), for quest markers. Zero if there is no fortress.</summary>
        public static Vector3 DockPosition =>
            Instance != null && Instance.checkpoints != null && Instance.checkpoints.Length > 0 && Instance.checkpoints[0] != null
                ? Instance.checkpoints[0].position : Vector3.zero;

        /// <summary>The stage started (Asa landed, or Begin was called).</summary>
        public static event Action StageBegun;
        /// <summary>Asa reached a new checkpoint (its index: 1 = the rampart terrace, 2 = the keep roof).</summary>
        public static event Action<int> CheckpointReached;
        /// <summary>Asa was caught and put back at the given checkpoint.</summary>
        public static event Action<int> PlayerCaught;
        /// <summary>The jar was opened: Pip's song is free. Fired once (not on load).</summary>
        public static event Action StageCompleted;
        /// <summary>Asa sailed away (or Leave was called) before finishing.</summary>
        public static event Action StageLeft;

        [Header("Stage")]
        [Tooltip("Radius (metres, from this transform) that counts as being at the fortress.")]
        public float stageRadius = 48f;
        [Tooltip("Begin automatically when Asa sets foot on the islet.")]
        public bool autoBeginOnLanding = true;
        [TextArea] public string introMessage = "The Hush Fortress. Stay out of the light and keep low.\nHold C (or click the right stick) to crouch.";
        [Tooltip("The intro camera frames this (the beacon) the first time the stage begins. Optional.")]
        public Transform introSubject;
        public Vector3 introStartOffset = new Vector3(-14f, 4f, -46f);
        public Vector3 introEndOffset = new Vector3(-6f, 1f, -30f);
        public float introDuration = 4f;

        [Header("Checkpoints (0 = the dock)")]
        [Tooltip("Respawn points; Asa faces each one's forward when put back there.")]
        public Transform[] checkpoints = new Transform[0];
        [Tooltip("How close (metres, horizontally) counts as reaching each checkpoint.")]
        public float[] checkpointRadius = new float[0];
        [Tooltip("Optional areas (in this transform's local space) that count as reaching each checkpoint; used instead of the radius when set.")]
        public Bounds[] checkpointAreas = new Bounds[0];
        [Tooltip("Lamps lit when each checkpoint is reached (optional, start inactive).")]
        public GameObject[] checkpointLamps = new GameObject[0];

        [Header("Noise")]
        [Tooltip("Running faster than this (not crouched) makes footsteps the sentries can hear.")]
        public float runNoiseSpeed = 3.6f;
        public float runNoiseRadius = 4.5f;
        public float rollNoiseRadius = 6f;
        public float landNoiseRadius = 7f;
        [Tooltip("Playing a song inside the fortress is loud: every sentry this close comes to look.")]
        public float songNoiseRadius = 18f;

        [Header("Caught")]
        public float fadeTime = 0.55f;
        [Tooltip("Seconds after a respawn during which nothing can spot Asa.")]
        public float graceTime = 2.5f;

        private static bool _pendingBegin;

        private bool _active, _completed, _catching, _introPlayed, _playerWasInside;
        private float _graceUntil;
        private int _checkpoint;
        private float _fade;
        private string _fadeText;
        private float _nextStepNoise;
        private PlayerController _hooked;
        private GUIStyle _fadeStyle;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            foreach (var lamp in checkpointLamps) if (lamp != null) lamp.SetActive(false);
        }

        private void Start()
        {
            if (_pendingBegin) { _pendingBegin = false; Begin(); }
        }

        private void OnEnable() { GameSession.SongPlayed += OnSongPlayed; }

        private void OnDisable()
        {
            GameSession.SongPlayed -= OnSongPlayed;
            Unhook();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------ static API

        /// <summary>Starts the stage (no effect once completed, or while it is already running).</summary>
        public static void Begin()
        {
            var s = Instance;
            if (s == null) { _pendingBegin = true; return; }
            if (s._completed || s._active) return;
            s._active = true;
            s._playerWasInside = s.PlayerInside(PlayerController.Instance);
            HushSentry.ResetAll();
            Searchlight.ResetAll();
            s._graceUntil = Time.time + 1.5f;
            if (s.checkpointLamps != null && s._checkpoint < s.checkpointLamps.Length && s.checkpointLamps[s._checkpoint] != null)
                s.checkpointLamps[s._checkpoint].SetActive(true);
            if (!s._introPlayed)
            {
                s._introPlayed = true;
                s.StartCoroutine(s.IntroRoutine());
            }
            StageBegun?.Invoke();
        }

        /// <summary>Stops the stage without finishing it (guards and lights go back to their posts).</summary>
        public static void Leave()
        {
            var s = Instance;
            if (s == null || !s._active) return;
            s._active = false;
            HidingSpot.ForceExit();
            HushSentry.ResetAll();
            Searchlight.ResetAll();
            StageLeft?.Invoke();
        }

        /// <summary>A guard or a light caught Asa: fade out and put him back at the last checkpoint.</summary>
        public static void Catch(string reason)
        {
            var s = Instance;
            if (s == null || !s._active || s._catching || InGrace) return;
            var pc = PlayerController.Instance;
            if (pc == null || pc.IsOnBoat || (pc.Health != null && pc.Health.IsDead)) return;
            s.StartCoroutine(s.CatchRoutine(pc, string.IsNullOrEmpty(reason) ? "The hush found you..." : reason));
        }

        /// <summary>A noise at a point: sentries within the radius come to investigate (stage running only).</summary>
        public static void ReportNoise(Vector3 at, float radius)
        {
            if (!Active || IsCatching) return;
            HushSentry.HearNoise(at, radius);
        }

        /// <summary>Puts Asa at the current checkpoint now (no fade). Used by the director or debugging.</summary>
        public static void RespawnAtCheckpoint()
        {
            var s = Instance;
            var pc = PlayerController.Instance;
            if (s == null || pc == null || pc.IsOnBoat) return;
            HidingSpot.ForceExit();
            pc.Respawn(); // drops any ladder or ledge hold
            var cp = s.CheckpointTransform(s._checkpoint);
            if (cp != null) TeleportPlayer(pc, cp.position + Vector3.up * 0.05f, cp.eulerAngles.y);
        }

        /// <summary>Called by the jar when it is opened.</summary>
        internal static void NotifyJarOpened()
        {
            var s = Instance;
            if (s == null || s._completed) return;
            s._completed = true;
            s._active = false;
            HidingSpot.ForceExit();
            HushSentry.CalmAll(true);
            Searchlight.CalmAll();
            StageCompleted?.Invoke();
        }

        /// <summary>Called by the jar when a save says it was already opened (no effects, no event).</summary>
        internal static void RestoreCompleted()
        {
            var s = Instance;
            if (s == null) return;
            s._completed = true;
            s._active = false;
            HushSentry.CalmAll(false);
            Searchlight.CalmAll();
        }

        /// <summary>Moves Asa (not on the boat) to a point through the same public path the save system uses.</summary>
        internal static void TeleportPlayer(PlayerController pc, Vector3 pos, float yawDegrees)
        {
            if (pc == null || pc.IsOnBoat) return;
            if (pc.Controller != null) pc.Controller.enabled = false;
            pc.ExitBoat(pos, yawDegrees); // re-enables the controller and resets the motor
            if (pc.visual != null) pc.visual.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
        }

        // ------------------------------------------------------------ update

        private void Update()
        {
            var pc = PlayerController.Instance;
            if (pc == null) return;
            Hook(pc);
            if (TitleScreen.Active) return;

            bool inside = PlayerInside(pc);
            if (!_active)
            {
                if (!_completed && autoBeginOnLanding && inside && !pc.IsOnBoat && !_catching) Begin();
                return;
            }

            if (inside && !pc.IsOnBoat) _playerWasInside = true;
            // Sailed away (or swam off far): the stage pauses until Asa comes back.
            float d = HorizontalDistance(pc.transform.position);
            if (_playerWasInside && !_catching && ((pc.IsOnBoat && d > stageRadius) || d > stageRadius + 25f))
            {
                Leave();
                return;
            }
            if (_catching || pc.IsOnBoat) return;

            UpdateCheckpoints(pc);

            // Footsteps: running (not crouched) is heard by sentries close by.
            if (pc.IsOnGround && !pc.IsCrouching && pc.HorizontalSpeed > runNoiseSpeed && Time.time >= _nextStepNoise)
            {
                _nextStepNoise = Time.time + 0.4f;
                float r = runNoiseRadius * (HidingSpot.PlayerInGrass ? 1.3f : 1f); // rustling through the grass
                ReportNoise(pc.transform.position, r);
            }
        }

        private bool PlayerInside(PlayerController pc)
        {
            if (pc == null) return false;
            return HorizontalDistance(pc.transform.position) < stageRadius && pc.transform.position.y > transform.position.y - 3f;
        }

        private float HorizontalDistance(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private Transform CheckpointTransform(int i)
        {
            if (checkpoints == null || checkpoints.Length == 0) return null;
            i = Mathf.Clamp(i, 0, checkpoints.Length - 1);
            for (int k = i; k >= 0; k--) if (checkpoints[k] != null) return checkpoints[k];
            return null;
        }

        private void UpdateCheckpoints(PlayerController pc)
        {
            if (checkpoints == null || !pc.IsOnGround) return;
            Vector3 p = pc.transform.position;
            for (int i = checkpoints.Length - 1; i > _checkpoint; i--)
            {
                var cp = checkpoints[i];
                if (cp == null) continue;
                // An area box (fortress-local) wins over the radius when one is given.
                if (checkpointAreas != null && i < checkpointAreas.Length && checkpointAreas[i].size.sqrMagnitude > 0.01f)
                {
                    if (checkpointAreas[i].Contains(transform.InverseTransformPoint(p))) { ReachCheckpoint(i); break; }
                    continue;
                }
                float r = checkpointRadius != null && i < checkpointRadius.Length ? checkpointRadius[i] : 3f;
                Vector3 d = p - cp.position;
                if (Mathf.Abs(d.y) > 2.2f) continue;
                d.y = 0f;
                if (d.magnitude > r) continue;
                ReachCheckpoint(i);
                break;
            }
        }

        private void ReachCheckpoint(int i)
        {
            _checkpoint = i;
            var cp = checkpoints[i];
            if (checkpointLamps != null && i < checkpointLamps.Length && checkpointLamps[i] != null)
            {
                checkpointLamps[i].SetActive(true);
                GameFX.Notes(checkpointLamps[i].transform.position, new Color(1f, 0.85f, 0.55f), 10);
            }
            GameAudio.Play(GameAudio.Sfx.Beat, cp.position, 0.6f, 1.2f);
            HUD.ShowMessage(i == 1 ? "Checkpoint: the rampart terrace." : i == 2 ? "Checkpoint: the keep roof. The jar is close..." : "Checkpoint.", 2.4f);
            CheckpointReached?.Invoke(i);
        }

        // ------------------------------------------------------------ noises

        private void Hook(PlayerController pc)
        {
            if (_hooked == pc || pc.Motor == null) return;
            Unhook();
            _hooked = pc;
            pc.Motor.Landed += OnLanded;
            pc.Motor.Rolled += OnRolled;
        }

        private void Unhook()
        {
            if (_hooked != null && _hooked.Motor != null)
            {
                _hooked.Motor.Landed -= OnLanded;
                _hooked.Motor.Rolled -= OnRolled;
            }
            _hooked = null;
        }

        private void OnLanded(FallOutcome outcome, float height)
        {
            if (!_active || _hooked == null || height < 1.4f) return;
            ReportNoise(_hooked.transform.position, landNoiseRadius);
        }

        private void OnRolled()
        {
            if (!_active || _hooked == null) return;
            ReportNoise(_hooked.transform.position, rollNoiseRadius);
        }

        private void OnSongPlayed(Song song, Vector3 where, Vector3 facing)
        {
            if (!_active) return;
            ReportNoise(where, songNoiseRadius);
        }

        // ------------------------------------------------------------ sequences

        private IEnumerator IntroRoutine()
        {
            var pc = PlayerController.Instance;
            bool locked = pc != null && !pc.InputLocked;
            if (locked) pc.InputLocked = true;
            _graceUntil = Time.time + introDuration + 1f;
            if (introSubject != null && ThirdPersonCamera.Instance != null)
                ThirdPersonCamera.Instance.PlayCinematic(introSubject, introStartOffset, introEndOffset, 2f, introDuration);
            HUD.Caption("[A heavy, ringing silence]", 3f);
            yield return new WaitForSeconds(Mathf.Min(1.2f, introDuration * 0.3f));
            HUD.ShowMessage(introMessage, 5f);
            yield return new WaitForSeconds(Mathf.Max(0.5f, introDuration - 1.2f));
            if (locked && pc != null) pc.InputLocked = false;
        }

        private IEnumerator CatchRoutine(PlayerController pc, string reason)
        {
            _catching = true;
            bool lockedHere = !pc.InputLocked;
            pc.InputLocked = true;
            _fadeText = reason;
            GameAudio.Play(GameAudio.Sfx.HuskAlert, pc.transform.position, 0.9f, 0.8f);
            ThirdPersonCamera.Instance?.Shake(0.12f);
            Rumble.Hurt();
            HUD.Caption("[A sharp hush]", 2f);

            // Fade to black.
            for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
            {
                _fade = Mathf.Clamp01(t / fadeTime);
                yield return null;
            }
            _fade = 1f;

            // Let a ledge vault finish (it moves Asa itself), then drop any hold and move him.
            for (float w = 0f; w < 1.5f && pc != null && pc.IsClimbing && !pc.IsOnLadder && !pc.IsHanging; w += Time.unscaledDeltaTime)
                yield return null;
            if (pc != null)
            {
                bool wasHidden = HidingSpot.Occupied != null;
                HidingSpot.ForceExit();
                if (wasHidden) pc.InputLocked = true; // leaving the barrel unlocked input; keep it locked under the fade
                pc.Respawn();
                var cp = CheckpointTransform(_checkpoint);
                if (cp != null) TeleportPlayer(pc, cp.position + Vector3.up * 0.05f, cp.eulerAngles.y);
            }
            HushSentry.ResetAll();
            Searchlight.ResetAll();
            _graceUntil = Time.time + graceTime + fadeTime + 0.6f;

            yield return new WaitForSeconds(0.6f);
            for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
            {
                _fade = 1f - Mathf.Clamp01(t / fadeTime);
                yield return null;
            }
            _fade = 0f;
            _fadeText = null;
            if (pc != null && (lockedHere || HidingSpot.Occupied == null)) pc.InputLocked = false;
            _catching = false;
            HUD.ShowMessage("Back at the checkpoint. Keep to the shadows.", 2.2f);
            PlayerCaught?.Invoke(_checkpoint);
        }

        private void OnGUI()
        {
            if (_fade <= 0.001f) return;
            GUI.depth = -2000;
            var prev = GUI.color;
            GUI.color = new Color(0.02f, 0.02f, 0.03f, _fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            if (!string.IsNullOrEmpty(_fadeText))
            {
                if (_fadeStyle == null)
                {
                    _fadeStyle = CelticStyle.NewStyle(CelticFont.Italic, TextAnchor.MiddleCenter, wrap: true);
                }
                _fadeStyle.fontSize = CelticStyle.FontPx(CelticFont.Italic, Screen.height * 0.034f * GameSettings.TextScale, 12);
                GUI.color = new Color(0.85f, 0.86f, 0.92f, _fade);
                GUI.Label(new Rect(0f, Screen.height * 0.42f, Screen.width, Screen.height * 0.16f), _fadeText, _fadeStyle);
            }
            GUI.color = prev;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.6f, 0.6f, 0.7f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, stageRadius);
            if (checkpoints == null) return;
            Gizmos.color = new Color(1f, 0.85f, 0.4f, 0.8f);
            for (int i = 0; i < checkpoints.Length; i++)
                if (checkpoints[i] != null)
                    Gizmos.DrawWireSphere(checkpoints[i].position, checkpointRadius != null && i < checkpointRadius.Length ? checkpointRadius[i] : 3f);
        }
    }
}
