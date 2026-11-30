using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using GodsRhythm.Core.Music;
using UnityEngine;
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GodsRhythm.Game
{
    /// <summary>
    /// Saves progress as JSON in PlayerPrefs: songs known, restored singing stones, grown song plants,
    /// freed enemies (by GameObject name), song zone levels, song shards and Asa's position.
    /// Loads once the scene has initialised, autosaves whenever any of that changes (checked once a
    /// second, plus a periodic position save) and on quit. F9 deletes the save (dev).
    ///
    /// World objects are restored through their public APIs. Where an object has no silent "set state"
    /// method yet, it is sent a message (SendMessage, no receiver required) naming the method it should
    /// add: RestoreSilently (SongStone), GrowInstant (SongPlant), SetFreedImmediate (enemies).
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class SaveSystem : MonoBehaviour
    {
        public const string Key = "GodsRhythm.Save.v1";
        /// <summary>Save format version. 2: added <see cref="SaveData.layout"/>. Older saves still load.</summary>
        public const int Version = 2;
        /// <summary>
        /// The world layout the saved position belongs to. When the world is re-laid (the 2.5x island rescale), a
        /// save from another layout keeps all its progress but not Asa's position (it could be in the sea now).
        /// </summary>
        public const string LayoutId = "home-2.5x";

        public static SaveSystem Instance { get; private set; }
        /// <summary>True once the saved game (if any) has been applied to the scene.</summary>
        public static bool Loaded { get; private set; }

        [Tooltip("Load the saved game when the scene starts.")]
        public bool loadOnStart = true;
        [Tooltip("Seconds between checks for changed progress.")]
        public float pollInterval = 1f;
        [Tooltip("Also save Asa's position this often (seconds), even if nothing else changed. 0 = off.")]
        public float positionSaveInterval = 30f;

        [Serializable]
        public sealed class SaveData
        {
            public int version = Version;
            public string layout = ""; // set on capture (an old save has none)
            public List<string> songs = new List<string>();
            public List<string> stones = new List<string>();
            public List<string> plants = new List<string>();
            public List<string> freed = new List<string>();
            public List<string> flags = new List<string>(); // opened chests, solved puzzles (WorldFlags)
            public List<string> zoneIds = new List<string>();
            public List<float> zoneLevels = new List<float>();
            public int shards;
            public bool hasPosition;
            public float px, py, pz, yaw;
            public bool hasHour;
            public float hour;
        }

        private string _lastProgress;
        private float _nextPoll;
        private float _nextPositionSave;
        private bool _suppressed;
        private bool _hasGoodPosition;
        private Vector3 _goodPosition;
        private float _goodYaw;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            Loaded = false;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private IEnumerator Start()
        {
            // Let every Awake/Start run and one full frame pass, so the world is in its starting state.
            yield return null;
            yield return null;
            if (loadOnStart) Load();
            Loaded = true;
            _lastProgress = ProgressSignature(Capture(false));
            _nextPoll = Time.unscaledTime + pollInterval;
            _nextPositionSave = Time.unscaledTime + positionSaveInterval;
        }

        private void Update()
        {
            if (DeletePressed()) DeleteSave();
            if (!Loaded || _suppressed) return;

            TrackPosition();
            if (Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + pollInterval;

            var data = Capture(true);
            string sig = ProgressSignature(data);
            bool positionDue = positionSaveInterval > 0f && Time.unscaledTime >= _nextPositionSave;
            if (sig != _lastProgress || positionDue) Write(data, sig);
        }

        private void OnApplicationQuit()
        {
            if (Loaded && !_suppressed) Save();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && Loaded && !_suppressed) Save();
        }

        // ------------------------------------------------------------ public API

        public static bool HasSave => PlayerPrefs.HasKey(Key);

        /// <summary>Saves now.</summary>
        public void Save()
        {
            var data = Capture(true);
            Write(data, ProgressSignature(data));
        }

        /// <summary>Turns autosave (and the save on quit) off for the rest of this session, e.g. for the benchmark run.</summary>
        public void SuppressSaves() => _suppressed = true;

        /// <summary>Removes the save. Nothing is saved again this session (restart to begin fresh).</summary>
        public void DeleteSave()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.DeleteKey("GodsRhythm.Map.Discovered");
            PlayerPrefs.DeleteKey("GodsRhythm.Quest.ReachedFarIsland");
            PlayerPrefs.Save();
            _suppressed = true;
            HUD.ShowMessage("Save deleted (dev). Restart to begin fresh.\nAutosave is off until then.", 3f);
            Debug.Log("[God's Rhythm] Save deleted.");
        }

        // ------------------------------------------------------------ capture

        private void TrackPosition()
        {
            var pc = PlayerController.Instance;
            if (pc == null || pc.Health == null) return;
            // Only remember solid ground: not on the boat, mid-air, climbing, swimming or dying.
            if (pc.IsOnBoat || pc.IsClimbing || pc.Health.IsDead || GameOverScreen.Active || TitleScreen.Active) return;
            if (pc.Motor == null || !pc.IsOnGround) return;
            _goodPosition = pc.transform.position;
            _goodYaw = pc.visual != null ? pc.visual.eulerAngles.y : pc.transform.eulerAngles.y;
            _hasGoodPosition = true;
        }

        private SaveData Capture(bool withPosition)
        {
            var d = new SaveData();
            d.layout = LayoutId;
            var session = GameSession.Instance;
            if (session != null)
                foreach (var s in session.Songs.Known) d.songs.Add(s.Id);

            foreach (var st in FindObjectsByType<SongStone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (st.Restored) d.stones.Add(st.name);
            foreach (var pl in FindObjectsByType<SongPlant>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (pl.Grown) d.plants.Add(pl.name);
            foreach (var h in FindObjectsByType<SilentHusk>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (h.Current == SilentHusk.State.Freed) d.freed.Add(h.name);
            foreach (var w in FindObjectsByType<MuteWisp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (w.Current == MuteWisp.State.Freed) d.freed.Add(w.name);
            foreach (var g in FindObjectsByType<GreyWarden>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (g.Current == GreyWarden.State.Freed) d.freed.Add(g.name);
            foreach (var z in FindObjectsByType<SongZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (z.Place == null) continue;
                d.zoneIds.Add(z.zoneId);
                d.zoneLevels.Add(z.Place.Target);
            }
            d.songs.Sort(StringComparer.Ordinal);
            d.stones.Sort(StringComparer.Ordinal);
            d.plants.Sort(StringComparer.Ordinal);
            d.freed.Sort(StringComparer.Ordinal);
            WorldFlags.Capture(d.flags);
            d.flags.Sort(StringComparer.Ordinal);
            d.shards = Pickup.Shards;

            if (withPosition && _hasGoodPosition)
            {
                d.hasPosition = true;
                d.px = _goodPosition.x; d.py = _goodPosition.y; d.pz = _goodPosition.z;
                d.yaw = _goodYaw;
            }
            // Time of day (kept out of the progress signature, so it saves with the periodic/quit save).
            if (withPosition && DayNightCycle.Instance != null) { d.hasHour = true; d.hour = DayNightCycle.Instance.Hour; }
            return d;
        }

        /// <summary>Everything except the position: a change here triggers an autosave.</summary>
        private static string ProgressSignature(SaveData d)
        {
            var sb = new StringBuilder();
            sb.Append(string.Join(",", d.songs)).Append('|');
            sb.Append(string.Join(",", d.stones)).Append('|');
            sb.Append(string.Join(",", d.plants)).Append('|');
            sb.Append(string.Join(",", d.freed)).Append('|');
            for (int i = 0; i < d.zoneIds.Count; i++)
                sb.Append(d.zoneIds[i]).Append('=').Append(Mathf.RoundToInt(d.zoneLevels[i] * 100f)).Append(',');
            sb.Append('|').Append(d.shards);
            sb.Append('|').Append(string.Join(",", d.flags));
            return sb.ToString();
        }

        private void Write(SaveData data, string signature)
        {
            if (_suppressed) return;
            // Keep the last good position from the previous save if Asa hasn't stood on solid ground yet.
            if (!data.hasPosition && PlayerPrefs.HasKey(Key))
            {
                var old = ReadSave();
                if (old != null && old.hasPosition)
                {
                    data.hasPosition = true;
                    data.px = old.px; data.py = old.py; data.pz = old.pz; data.yaw = old.yaw;
                }
            }
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
            _lastProgress = signature;
            _nextPositionSave = Time.unscaledTime + positionSaveInterval;
        }

        private static SaveData ReadSave()
        {
            if (!PlayerPrefs.HasKey(Key)) return null;
            try
            {
                var d = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Key));
                if (d == null || d.version < 1 || d.version > Version) return null;
                if (d.version < Version || d.layout != LayoutId)
                {
                    // An older save or another world layout: keep the progress, forget where Asa stood (she starts
                    // at the spawn instead of wherever those coordinates land now).
                    d.hasPosition = false;
                    d.version = Version;
                    d.layout = LayoutId;
                }
                return d;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[God's Rhythm] Could not read the save: " + e.Message);
                return null;
            }
        }

        // ------------------------------------------------------------ load

        /// <summary>Applies the saved game to the scene. Returns false if there is no (valid) save.</summary>
        public bool Load()
        {
            var d = ReadSave();
            if (d == null) return false;

            // Songs first, so restoring a stone that teaches a song finds it already known (no fanfare).
            var session = GameSession.Instance;
            if (session != null && d.songs != null)
                foreach (var id in d.songs)
                {
                    var song = FindSong(id);
                    if (song != null) session.Songs.Learn(song);
                }

            if (d.stones != null)
                foreach (var st in FindObjectsByType<SongStone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (st.Restored || !d.stones.Contains(st.name)) continue;
                    st.SendMessage("RestoreSilently", SendMessageOptions.DontRequireReceiver);
                    if (!st.Restored) st.Restore(); // until RestoreSilently exists: the normal restore (with its effects)
                }

            if (d.plants != null)
                foreach (var pl in FindObjectsByType<SongPlant>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (pl.Grown || !d.plants.Contains(pl.name)) continue;
                    pl.SendMessage("GrowInstant", SendMessageOptions.DontRequireReceiver);
                    // Until GrowInstant exists: play the Song of Roots at the plant (it grows, with its effects).
                    if (!pl.Grown) GameSession.RaiseSongPlayed(StarterSongs.SongOfRoots, pl.transform.position, pl.transform.forward);
                }

            if (d.freed != null)
            {
                foreach (var h in FindObjectsByType<SilentHusk>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (h.Current != SilentHusk.State.Freed && d.freed.Contains(h.name))
                        h.SendMessage("SetFreedImmediate", SendMessageOptions.DontRequireReceiver);
                foreach (var w in FindObjectsByType<MuteWisp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (w.Current != MuteWisp.State.Freed && d.freed.Contains(w.name))
                        w.SendMessage("SetFreedImmediate", SendMessageOptions.DontRequireReceiver);
                foreach (var g in FindObjectsByType<GreyWarden>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (g.Current != GreyWarden.State.Freed && d.freed.Contains(g.name))
                        g.SendMessage("SetFreedImmediate", SendMessageOptions.DontRequireReceiver);
            }

            // Zone levels last: they overwrite whatever the restores above added.
            if (d.zoneIds != null && d.zoneLevels != null)
                foreach (var z in FindObjectsByType<SongZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (z.Place == null) continue;
                    int i = d.zoneIds.IndexOf(z.zoneId);
                    if (i >= 0 && i < d.zoneLevels.Count) z.Place.SetTarget(d.zoneLevels[i], instant: true);
                }

            if (d.flags != null) WorldFlags.Restore(d.flags);
            Pickup.SetShards(d.shards);

            var pc = PlayerController.Instance;
            if (d.hasPosition && pc != null && !pc.IsOnBoat)
            {
                Vector3 pos = new Vector3(d.px, d.py, d.pz);
                // Teleport through the public boat-exit path (it re-enables the controller and resets the motor).
                if (pc.Controller != null) pc.Controller.enabled = false;
                pc.ExitBoat(pos + Vector3.up * 0.05f, d.yaw);
                if (pc.visual != null) pc.visual.rotation = Quaternion.Euler(0f, d.yaw, 0f);
                _goodPosition = pos;
                _goodYaw = d.yaw;
                _hasGoodPosition = true;
            }
            if (d.hasHour && DayNightCycle.Instance != null) DayNightCycle.Instance.SetHour(d.hour);
            Debug.Log($"[God's Rhythm] Save loaded: {Count(d.songs)} songs, {Count(d.stones)} stones, {Count(d.plants)} plants, {Count(d.freed)} freed, {d.shards} shards.");
            return true;
        }

        private static int Count(List<string> list) => list != null ? list.Count : 0;

        private static Song FindSong(string id)
        {
            foreach (var s in StarterSongs.All())
                if (s.Id == id) return s;
            return null;
        }

        private static bool DeletePressed()
        {
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.F9);
#else
            return false;
#endif
        }
    }
}
