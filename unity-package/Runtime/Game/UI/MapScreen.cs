using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if GR_URP
using UnityEngine.Rendering.Universal;
#endif

namespace GodsRhythm.Game
{
    /// <summary>
    /// Finds the world's landmarks by component or by name, tolerantly (anything missing is skipped):
    /// the Grey Warden, the boat, the home island and a second island ("Island 2", "Second Island",
    /// "Far Island", or any other <see cref="IslandGenerator"/>). Cached and refreshed every few seconds.
    /// </summary>
    public static class MapLandmarks
    {
        private static float _next = -1f;
        private static int _sceneHandle = -1;
        private static Transform _home, _far, _warden, _boat;
        private static Bounds _farBounds;
        private static bool _hasFarBounds;

        public static Transform HomeIsland { get { Refresh(); return _home; } }
        public static Transform FarIsland { get { Refresh(); return _far; } }
        public static Transform Warden { get { Refresh(); return _warden; } }
        public static Transform Boat { get { Refresh(); return _boat; } }
        /// <summary>World bounds of the second island, if there is one.</summary>
        public static bool TryFarBounds(out Bounds b) { Refresh(); b = _farBounds; return _far != null && _hasFarBounds; }

        public static GreyWarden WardenComponent => Warden != null ? Warden.GetComponent<GreyWarden>() : null;

        /// <summary>Forces a fresh search next time (e.g. after a scene load).</summary>
        public static void Invalidate() { _next = -1f; }

        private static void Refresh()
        {
            int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (scene != _sceneHandle) { _sceneHandle = scene; _next = -1f; }
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 3f;

            var w = Object.FindFirstObjectByType<GreyWarden>(FindObjectsInactive.Exclude);
            _warden = w != null ? w.transform : null;
            var boat = Object.FindFirstObjectByType<BoatController>(FindObjectsInactive.Exclude);
            _boat = boat != null ? boat.transform : null;

            if (_home == null)
            {
                var h = GameObject.Find("Home Island");
                _home = h != null ? h.transform : null;
            }

            // By name first: scan root objects and one level down.
            _far = null;
            var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            foreach (var r in roots)
            {
                if (IsFarIslandName(r.name)) { _far = r.transform; break; }
                for (int i = 0; i < r.transform.childCount && _far == null; i++)
                {
                    var c = r.transform.GetChild(i);
                    if (IsFarIslandName(c.name)) _far = c;
                }
                if (_far != null) break;
            }
            // Otherwise any other island-sized IslandGenerator (sea stacks are much smaller).
            if (_far == null)
                foreach (var gen in Object.FindObjectsByType<IslandGenerator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (gen == null || gen.transform == _home || gen.name == "Home Island") continue;
                    if (gen.radius < 20f) continue;
                    _far = gen.transform;
                    break;
                }
            _hasFarBounds = false;
            if (_far != null) _hasFarBounds = BoundsOf(_far, out _farBounds);
        }

        public static bool IsFarIslandName(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            string s = n.ToLowerInvariant();
            if (s.StartsWith("label")) return false;
            return s.StartsWith("island 2") || s.StartsWith("island2") || s.StartsWith("island two") ||
                   s.StartsWith("second island") || s.StartsWith("far island") || s.StartsWith("island ii") ||
                   s.StartsWith("the far island") || s.StartsWith("second isle");
        }

        /// <summary>World bounds of a root's renderers (or its colliders), capped to keep the search cheap.</summary>
        public static bool BoundsOf(Transform t, out Bounds b)
        {
            b = new Bounds(t.position, Vector3.zero);
            bool any = false;
            var own = t.GetComponent<Renderer>();
            if (own != null) { b = own.bounds; any = true; }
            var rs = t.GetComponentsInChildren<Renderer>(false);
            int n = Mathf.Min(rs.Length, 400);
            for (int i = 0; i < n; i++)
            {
                var r = rs[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                // Skip things far up in the sky or huge (sky domes, water planes).
                if (r.bounds.size.x > 600f) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any;
        }
    }

    /// <summary>
    /// The island map (M / gamepad View button): a parchment sheet painted at startup from a one-off
    /// top-down orthographic render of the world, inked with coastlines and shallows worked out from a
    /// grid of ground raycasts. On top it shows Asa's arrow, the boat, and the points of interest she has
    /// discovered. Covers the second island too when there is one. The game pauses while it is open.
    /// Opening and closing is routed by <see cref="HUD"/>.
    /// </summary>
    public sealed class MapScreen : MonoBehaviour
    {
        public static MapScreen Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance._open;

        private const string DiscoveredKey = "GodsRhythm.Map.Discovered";
        private const string RevealedKey = "GodsRhythm.Map.Revealed";

        // Places marked by map fragments (point-of-interest ids; a trailing * matches an id prefix). Kept even
        // before the place exists or is met, so a marker shows up as soon as it does.
        private static HashSet<string> _revealed;
        private Transform _snowIsle;
        private Vector3 _snowCentre;
        private Transform _wildMarks;
        private static readonly Color[] WildMarkColours =
        {
            new Color(0.25f, 0.55f, 0.25f), new Color(0.80f, 0.65f, 0.30f), new Color(0.45f, 0.55f, 0.70f),
            new Color(0.30f, 0.70f, 0.75f), new Color(0.65f, 0.45f, 0.70f),
        };

        [Tooltip("Pixels per side of the painted map.")]
        public int resolution = 768;
        [Tooltip("Sea margin around the islands, in metres.")]
        public float margin = 22f;
        [Tooltip("A point of interest is discovered when Asa comes this close (metres).")]
        public float discoverRadius = 26f;
        [Tooltip("Layers left out of the map render (UI is always left out).")]
        public LayerMask hiddenLayers = 0;
        public Color parchment = new Color(0.93f, 0.85f, 0.66f, 1f);
        public Color ink = new Color(0.30f, 0.20f, 0.12f, 1f);
        public Color seaInk = new Color(0.45f, 0.62f, 0.70f, 1f);

        private bool _open;
        private float _openT;
        private Texture2D _map;
        private bool _painting;
        private Rect _worldRect; // x,z min and size (square)
        private Texture2D _arrow;
        private GUIStyle _label, _title, _legend;
        private readonly HashSet<string> _discovered = new HashSet<string>();
        private float _nextDiscover;

        private struct Poi
        {
            public string Id, Name;
            public Vector3 Pos;
            public Color Col;
            public Transform Follow;
        }
        private readonly List<Poi> _pois = new List<Poi>();
        private float _nextPoiScan;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            LoadDiscovered();
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            if (_open) Time.timeScale = 1f;
            Instance = null;
            if (_map != null) Destroy(_map);
            if (_arrow != null) Destroy(_arrow);
        }

        private IEnumerator Start()
        {
            // Let the world settle (the save loads two frames in, islands may be generated in Start).
            yield return null;
            yield return null;
            yield return null;
            MapLandmarks.Invalidate();
            yield return Paint();
        }

        // ------------------------------------------------------------ open / close

        public static void Toggle()
        {
            if (Instance == null) return;
            if (Instance._open) Close(); else Open();
        }

        public static void Open()
        {
            var m = Instance;
            if (m == null || m._open) return;
            m._open = true;
            m._openT = 0f;
            m.ScanPois(true);
            Time.timeScale = 0f;
            GameInput.LockCursor(false);
            GameAudio.Play(GameAudio.Sfx.UiSelect, Vector3.zero);
        }

        public static void Close()
        {
            var m = Instance;
            if (m == null || !m._open) return;
            m._open = false;
            Time.timeScale = 1f;
            GameInput.LockCursor(true);
            GameAudio.Play(GameAudio.Sfx.UiMove, Vector3.zero);
        }

        // ------------------------------------------------------------ discovery

        private void Update()
        {
            if (_open) _openT += Time.unscaledDeltaTime;
            if (Time.unscaledTime < _nextDiscover) return;
            _nextDiscover = Time.unscaledTime + 0.5f;
            if (TitleScreen.Active) return;
            var pc = PlayerController.Instance;
            if (pc == null) return;
            ScanPois(false);
            Vector3 p = pc.transform.position;
            bool added = false;
            float r2 = discoverRadius * discoverRadius;
            for (int i = 0; i < _pois.Count; i++)
            {
                var poi = _pois[i];
                if (_discovered.Contains(poi.Id)) continue;
                Vector3 at = poi.Follow != null ? poi.Follow.position : poi.Pos;
                float reach = (poi.Id == "far-island" || poi.Id == "moralith" || poi.Id == "snow-island") ? r2 * 9f : r2; // a whole island is seen from further off
                if (poi.Id.StartsWith("wild-")) reach = r2 * 2.25f; // the wild places are big: found at their edges
                Vector3 d = at - p; d.y = 0f;
                if (d.sqrMagnitude < reach)
                {
                    _discovered.Add(poi.Id);
                    added = true;
                    HUD.ShowMessage("Map: " + poi.Name, 1.8f);
                    if (poi.Id != "snow-island" && OffSheet(at)) RequestRepaint();
                }
            }
            if (added) SaveDiscovered();
        }

        // ------------------------------------------------------------ map fragments

        private static HashSet<string> Revealed
        {
            get
            {
                if (_revealed != null) return _revealed;
                _revealed = new HashSet<string>();
                string s = PlayerPrefs.GetString(RevealedKey, "");
                if (!string.IsNullOrEmpty(s))
                    foreach (var id in s.Split('|')) if (!string.IsNullOrEmpty(id)) _revealed.Add(id);
                return _revealed;
            }
        }

        private static bool Matches(string pattern, string poiId)
        {
            if (string.IsNullOrEmpty(pattern) || string.IsNullOrEmpty(poiId)) return false;
            if (pattern.EndsWith("*")) return poiId.StartsWith(pattern.Substring(0, pattern.Length - 1));
            return pattern == poiId;
        }

        /// <summary>True if a map fragment has marked this point-of-interest id.</summary>
        public static bool IsRevealed(string poiId)
        {
            foreach (var r in Revealed) if (Matches(r, poiId)) return true;
            return false;
        }

        /// <summary>
        /// Marks places on the map (a found map fragment). ids are point-of-interest ids ("moralith",
        /// "drowned-choir", "silent-organ", "far-island", "snow-island", "sea-stack-cove", "sunken-*" for every
        /// sunken treasure...). Places that don't exist yet are remembered and appear when they do. Adds the
        /// names of the markers that newly appeared to namesOut (if given). Silent = restoring from a save.
        /// </summary>
        public static int Reveal(IList<string> ids, bool silent, List<string> namesOut = null)
        {
            if (ids == null) return 0;
            bool changed = false;
            foreach (var id in ids)
                if (!string.IsNullOrEmpty(id) && Revealed.Add(id)) changed = true;
            if (changed)
            {
                PlayerPrefs.SetString(RevealedKey, string.Join("|", Revealed));
                PlayerPrefs.Save();
            }
            var m = Instance;
            if (m == null) return 0;
            m.ScanPois(true); // applies the reveal to the discovered set
            int n = 0;
            bool off = false;
            foreach (var poi in m._pois)
            {
                bool hit = false;
                foreach (var id in ids) if (Matches(id, poi.Id)) { hit = true; break; }
                if (!hit) continue;
                n++;
                if (namesOut != null && !namesOut.Contains(poi.Name)) namesOut.Add(poi.Name);
                if (poi.Id != "snow-island" && m.OffSheet(poi.Follow != null ? poi.Follow.position : poi.Pos)) off = true;
            }
            if (off && !silent) m.RequestRepaint();
            return n;
        }

        // Adds every point of interest a fragment has marked to the discovered set (no messages).
        private void ApplyRevealed()
        {
            if (Revealed.Count == 0) return;
            bool added = false;
            foreach (var poi in _pois)
                if (!_discovered.Contains(poi.Id) && IsRevealed(poi.Id)) { _discovered.Add(poi.Id); added = true; }
            if (added) SaveDiscovered();
        }

        private bool OffSheet(Vector3 world)
        {
            if (_map == null || _worldRect.width <= 0f) return false;
            var r = new Rect(_worldRect.x + 8f, _worldRect.y + 8f, _worldRect.width - 16f, _worldRect.height - 16f);
            return !r.Contains(new Vector2(world.x, world.z));
        }

        private void RequestRepaint()
        {
            if (_painting || !isActiveAndEnabled) return;
            StartCoroutine(Paint());
        }

        // A snow island to the north (built by its own module): found by name, cached.
        private void FindSnowIsle()
        {
            if (_snowIsle != null) return;
            var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            foreach (var r in roots)
            {
                if (IsSnowIsle(r.transform)) { _snowIsle = r.transform; break; }
                for (int i = 0; i < r.transform.childCount && _snowIsle == null; i++)
                {
                    var c = r.transform.GetChild(i);
                    if (IsSnowIsle(c)) _snowIsle = c;
                }
                if (_snowIsle != null) break;
            }
            if (_snowIsle != null)
                _snowCentre = MapLandmarks.BoundsOf(_snowIsle, out var b) ? b.center : _snowIsle.position;
        }

        // "Snow Island", "Frost Isle"... (or any snowy-named object carrying an IslandGenerator).
        private static bool IsSnowIsle(Transform t)
        {
            if (t == null || string.IsNullOrEmpty(t.name)) return false;
            string s = t.name.ToLowerInvariant();
            if (s.StartsWith("label")) return false;
            bool snowy = s.Contains("snow") || s.Contains("frost") || s.Contains("winter") || s.Contains("glacier") || s.StartsWith("ice ");
            if (!snowy) return false;
            return s.Contains("isl") || t.GetComponent<IslandGenerator>() != null;
        }

        private void ScanPois(bool force)
        {
            if (!force && Time.unscaledTime < _nextPoiScan) return;
            _nextPoiScan = Time.unscaledTime + 5f;
            _pois.Clear();

            AddPoi("village", "Village", new Vector3(-1f, 0f, -29f), new Color(0.85f, 0.45f, 0.25f), null);
            int i = 0;
            foreach (var st in FindObjectsByType<SongStone>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
                AddPoi("stone-" + st.name + "-" + (i++), "Singing Stone", st.transform.position, new Color(0.45f, 0.55f, 0.95f), st.transform);
            i = 0;
            foreach (var pl in FindObjectsByType<SongPlant>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
                AddPoi("plant-" + pl.name + "-" + (i++), "Song Plant", pl.transform.position, new Color(0.35f, 0.75f, 0.35f), pl.transform);
            var tree = GameObject.Find("Song Tree (silenced)");
            if (tree == null) tree = GameObject.Find("Song Tree");
            if (tree != null) AddPoi("song-tree", "Song Tree", tree.transform.position, new Color(0.95f, 0.55f, 0.75f), null);
            var dock = GameObject.Find("Dock");
            if (dock != null) AddPoi("dock", "Dock", dock.transform.position, new Color(0.65f, 0.45f, 0.25f), null);
            var w = MapLandmarks.Warden;
            if (w != null) AddPoi("warden", "Grey Warden", w.position, new Color(0.62f, 0.35f, 0.85f), w);
            var far = MapLandmarks.FarIsland;
            if (far != null)
            {
                Vector3 c = MapLandmarks.TryFarBounds(out var fb) ? fb.center : far.position;
                AddPoi("far-island", "The Far Island", c, new Color(0.30f, 0.65f, 0.55f), null);
            }
            foreach (var st in FindObjectsByType<SunkenTreasure>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
                AddPoi("sunken-" + st.TreasureId, "Sunken Treasure", st.transform.position, new Color(0.95f, 0.78f, 0.3f), st.transform);
            var cove = GameObject.Find("Sea Stack Cove");
            var coveLadder = cove != null ? cove.GetComponentInChildren<Ladder>() : null;
            if (coveLadder != null) AddPoi("sea-stack-cove", "Hidden Cove", coveLadder.transform.position, new Color(0.55f, 0.75f, 0.85f), null);
            // (A map fragment can mark these before Asa has met the Moralith or seen the organ.)
            var dragon = Moralith.Instance;
            if (dragon != null && (dragon.Met || IsRevealed("moralith"))) AddPoi("moralith", "The Moralith", dragon.transform.position, new Color(0.35f, 0.85f, 0.95f), null);
            var rime = Rimewing.Instance;
            if (rime != null && (rime.Met || IsRevealed("rimewing"))) AddPoi("rimewing", "The Rimewing", rime.PerchPosition, new Color(0.75f, 0.88f, 1f), null);
            var neve = Neve.Instance;
            if (neve != null && (neve.Met || IsRevealed("neve"))) AddPoi("neve", "Neve's Ice Hole", neve.HolePosition, new Color(0.6f, 0.92f, 1f), null);
            var choir = UnderwaterZone.Instance;
            if (choir != null && ((dragon != null && dragon.Met) || IsRevealed("drowned-choir"))) AddPoi("drowned-choir", "The Drowned Choir", choir.transform.position, new Color(0.45f, 0.95f, 0.85f), null);
            var organ = SilentOrgan.Instance;
            if (organ != null && (organ.HasBeenApproached || IsRevealed("silent-organ"))) AddPoi("silent-organ", "The Silent Organ", organ.transform.position, new Color(0.62f, 0.55f, 0.85f), null);
            FindSnowIsle();
            if (_snowIsle != null)
            {
                string snowName = _snowIsle.name.StartsWith("The ") ? _snowIsle.name : "The " + _snowIsle.name;
                AddPoi("snow-island", snowName, _snowCentre, new Color(0.85f, 0.93f, 1f), null);
            }
            // The home island's wild places (PrototypeSceneBuilder.Wilds): one child of "Wilds/Map Marks" each, named for the map.
            if (_wildMarks == null)
            {
                var wilds = GameObject.Find("Wilds");
                if (wilds != null) _wildMarks = wilds.transform.Find("Map Marks");
            }
            if (_wildMarks != null)
                for (int wi = 0; wi < _wildMarks.childCount; wi++)
                {
                    var mark = _wildMarks.GetChild(wi);
                    string wid = "wild-" + mark.name.ToLowerInvariant().Replace(' ', '-').Replace("'", "");
                    AddPoi(wid, mark.name, mark.position, WildMarkColours[wi % WildMarkColours.Length], null);
                }
            ApplyRevealed();
        }

        private void AddPoi(string id, string name, Vector3 pos, Color col, Transform follow)
        {
            _pois.Add(new Poi { Id = id, Name = name, Pos = pos, Col = col, Follow = follow });
        }

        private void LoadDiscovered()
        {
            _discovered.Clear();
            string s = PlayerPrefs.GetString(DiscoveredKey, "");
            if (string.IsNullOrEmpty(s)) return;
            foreach (var id in s.Split('|')) if (!string.IsNullOrEmpty(id)) _discovered.Add(id);
        }

        private void SaveDiscovered()
        {
            PlayerPrefs.SetString(DiscoveredKey, string.Join("|", _discovered));
            PlayerPrefs.Save();
        }

        /// <summary>Forgets every discovery (New Game).</summary>
        public static void ClearDiscoveries()
        {
            PlayerPrefs.DeleteKey(DiscoveredKey);
            PlayerPrefs.DeleteKey(RevealedKey);
            if (_revealed != null) _revealed.Clear();
            if (Instance != null) Instance._discovered.Clear();
        }

        // ------------------------------------------------------------ painting

        private Rect ComputeWorldRect()
        {
            Bounds b = new Bounds(new Vector3(0f, 0f, 35f), new Vector3(360f, 10f, 360f)); // the home island (~137 m radius)
            var home = MapLandmarks.HomeIsland;
            if (home != null)
            {
                var gen = home.GetComponent<IslandGenerator>();
                var mr = home.GetComponent<Renderer>();
                // The land's own centre and radius (its coast wobbles out to ~1.2 radii); the root renderer is off
                // when the island draws in chunks.
                if (gen != null) b = new Bounds(gen.LandCentreWorld, new Vector3(gen.LandRadius * 2.5f, 10f, gen.LandRadius * 2.5f));
                else if (mr != null) b = mr.bounds;
            }
            if (MapLandmarks.TryFarBounds(out var fb)) b.Encapsulate(fb);
            var boat = MapLandmarks.Boat;
            if (boat != null) b.Encapsulate(boat.position);
            // Discovered (or fragment-marked) places out at sea widen the chart so their markers fit.
            ScanPois(true);
            // (Not the snow isle: it is pinned to the sheet's edge instead.)
            foreach (var poi in _pois)
            {
                if (!_discovered.Contains(poi.Id) || poi.Id == "snow-island") continue;
                Vector3 at = poi.Follow != null ? poi.Follow.position : poi.Pos;
                if (new Vector2(at.x - b.center.x, at.z - b.center.z).magnitude < 4000f) b.Encapsulate(new Vector3(at.x, b.center.y, at.z));
            }

            float size = Mathf.Max(b.size.x, b.size.z) + margin * 2f;
            size = Mathf.Clamp(size, 60f, 3000f);
            return new Rect(b.center.x - size * 0.5f, b.center.z - size * 0.5f, size, size);
        }

        private IEnumerator Paint()
        {
            if (_painting) yield break;
            _painting = true;
            Rect rect = ComputeWorldRect();
            int res = Mathf.Clamp(resolution, 128, 2048);

            // 1) The top-down render.
            Texture2D shot = null;
            var rt = RenderTexture.GetTemporary(res, res, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var camGo = new GameObject("Map Camera") { hideFlags = HideFlags.DontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = rect.height * 0.5f;
            cam.aspect = 1f;
            float top = 160f;
            cam.transform.SetPositionAndRotation(new Vector3(rect.center.x, top, rect.center.y), Quaternion.Euler(90f, 0f, 0f));
            cam.nearClipPlane = 1f;
            cam.farClipPlane = top + 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.32f, 0.55f, 0.68f, 1f);
            int mask = ~hiddenLayers.value;
            int ui = LayerMask.NameToLayer("UI");
            if (ui >= 0) mask &= ~(1 << ui);
            cam.cullingMask = mask;
            cam.depth = -100f;
            cam.targetTexture = rt;
            cam.allowHDR = false;
            cam.allowMSAA = false;
#if GR_URP
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderPostProcessing = false;
                data.renderShadows = false;
                data.requiresDepthTexture = false;
                data.requiresColorTexture = false;
            }
#endif
            _mapCam = cam;
            RenderPipelineManager.beginCameraRendering += OnBeginCam;
            RenderPipelineManager.endCameraRendering += OnEndCam;
            cam.enabled = true;               // renders with this frame's cameras
            yield return new WaitForEndOfFrame();
            cam.enabled = false;
            RenderPipelineManager.beginCameraRendering -= OnBeginCam;
            RenderPipelineManager.endCameraRendering -= OnEndCam;
            OnEndCam(default, cam); // make sure anything hidden is back

            try
            {
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                shot = new Texture2D(res, res, TextureFormat.RGBA32, false);
                shot.ReadPixels(new Rect(0, 0, res, res), 0, 0, false);
                shot.Apply(false);
                RenderTexture.active = prev;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[God's Rhythm] Map render could not be read back: " + e.Message);
                if (shot != null) Destroy(shot);
                shot = null;
            }
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(camGo);
            _mapCam = null;

            // 2) Land mask from ground raycasts (robust whatever the render looked like).
            const int G = 160;
            var land = new float[G * G];
            var height = new float[G * G];
            var hits = new RaycastHit[8];
            var pc = PlayerController.Instance;
            for (int z = 0; z < G; z++)
            {
                for (int x = 0; x < G; x++)
                {
                    float wx = rect.x + (x + 0.5f) / G * rect.width;
                    float wz = rect.y + (z + 0.5f) / G * rect.height;
                    int n = Physics.RaycastNonAlloc(new Vector3(wx, 400f, wz), Vector3.down, hits, 460f, ~0, QueryTriggerInteraction.Ignore);
                    float best = float.NegativeInfinity;
                    for (int k = 0; k < n; k++)
                    {
                        var h = hits[k];
                        if (h.transform == null) continue;
                        if (pc != null && h.transform.IsChildOf(pc.transform)) continue;
                        if (h.point.y <= best) continue;
                        // The sea surface and boats are not land.
                        if (h.transform.GetComponentInParent<OceanSystem>() != null || h.transform.GetComponentInParent<BoatController>() != null) continue;
                        best = h.point.y;
                    }
                    land[z * G + x] = best > -0.25f ? 1f : 0f;
                    height[z * G + x] = float.IsNegativeInfinity(best) ? -10f : best;
                }
                if ((z & 31) == 31) yield return null; // spread the work over a few frames
            }
            var dist = SeaDistance(land, G);

            // 3) Paint the parchment.
            yield return null;
            var old = _map;
            _map = BuildParchment(res, shot, land, height, dist, G);
            _worldRect = rect; // markers switch to the new chart together with its picture
            if (old != null && old != _map) Destroy(old);
            if (shot != null) Destroy(shot);
            _painting = false;
        }

        // Asa (and any other hidden renderers) are switched off just for the map camera.
        private Camera _mapCam;
        private readonly List<Renderer> _hidden = new List<Renderer>();

        private void OnBeginCam(ScriptableRenderContext ctx, Camera c)
        {
            if (c != _mapCam || c == null) return;
            _fogWas = RenderSettings.fog;
            RenderSettings.fog = false;
            _hidden.Clear();
            var pc = PlayerController.Instance;
            if (pc != null)
                foreach (var r in pc.GetComponentsInChildren<Renderer>())
                    if (r != null && r.enabled) { r.enabled = false; _hidden.Add(r); }
            foreach (var p in FindObjectsByType<Pickup>(FindObjectsSortMode.None))
                foreach (var r in p.GetComponentsInChildren<Renderer>())
                    if (r != null && r.enabled) { r.enabled = false; _hidden.Add(r); }
        }

        private bool _fogWas = true;

        private void OnEndCam(ScriptableRenderContext ctx, Camera c)
        {
            if (c != _mapCam || c == null) return;
            if (_hidden.Count == 0 && RenderSettings.fog == _fogWas) return;
            RenderSettings.fog = _fogWas;
            for (int i = 0; i < _hidden.Count; i++) if (_hidden[i] != null) _hidden[i].enabled = true;
            _hidden.Clear();
        }

        /// <summary>Grid steps from each sea cell to the nearest land (0 on land), capped.</summary>
        private static float[] SeaDistance(float[] land, int g)
        {
            var d = new float[g * g];
            var q = new Queue<int>();
            for (int i = 0; i < d.Length; i++)
            {
                if (land[i] > 0.5f) { d[i] = 0f; q.Enqueue(i); }
                else d[i] = 999f;
            }
            while (q.Count > 0)
            {
                int i = q.Dequeue();
                int x = i % g, z = i / g;
                float nd = d[i] + 1f;
                if (nd > 40f) continue;
                if (x > 0 && d[i - 1] > nd) { d[i - 1] = nd; q.Enqueue(i - 1); }
                if (x < g - 1 && d[i + 1] > nd) { d[i + 1] = nd; q.Enqueue(i + 1); }
                if (z > 0 && d[i - g] > nd) { d[i - g] = nd; q.Enqueue(i - g); }
                if (z < g - 1 && d[i + g] > nd) { d[i + g] = nd; q.Enqueue(i + g); }
            }
            return d;
        }

        private static float Sample(float[] f, int g, float u, float v)
        {
            float x = Mathf.Clamp(u * g - 0.5f, 0f, g - 1.001f);
            float z = Mathf.Clamp(v * g - 0.5f, 0f, g - 1.001f);
            int x0 = (int)x, z0 = (int)z;
            float tx = x - x0, tz = z - z0;
            float a = Mathf.Lerp(f[z0 * g + x0], f[z0 * g + x0 + 1], tx);
            float b = Mathf.Lerp(f[(z0 + 1) * g + x0], f[(z0 + 1) * g + x0 + 1], tx);
            return Mathf.Lerp(a, b, tz);
        }

        private Texture2D BuildParchment(int res, Texture2D shot, float[] land, float[] height, float[] dist, int g)
        {
            Color[] src = shot != null ? shot.GetPixels() : null;
            // A render that came back black (unsupported path) is ignored: land is painted from height instead.
            if (src != null)
            {
                float lum = 0f; int cnt = 0;
                for (int i = 0; i < src.Length; i += 97) { lum += src[i].r + src[i].g + src[i].b; cnt++; }
                if (cnt == 0 || lum / cnt < 0.03f) src = null;
            }

            var px = new Color[res * res];
            var rng = new System.Random(77);
            var paper = parchment;
            for (int y = 0; y < res; y++)
            {
                float v = (y + 0.5f) / res;
                for (int x = 0; x < res; x++)
                {
                    float u = (x + 0.5f) / res;
                    // Paper grain: low-frequency blotches plus fine speckle.
                    float blotch = Mathf.PerlinNoise(u * 6f + 3.1f, v * 6f + 7.7f) * 0.6f + Mathf.PerlinNoise(u * 23f, v * 23f) * 0.4f;
                    float speck = (float)rng.NextDouble();
                    Color baseP = paper * (0.9f + 0.12f * blotch) - new Color(0.02f, 0.02f, 0.02f, 0f) * (speck > 0.985f ? 3f : 0f);
                    baseP.a = 1f;

                    float l = Sample(land, g, u, v);
                    Color c;
                    if (l > 0.5f)
                    {
                        // Land: the render, softened and warmed into watercolour on the paper.
                        Color col;
                        if (src != null) col = src[y * res + x];
                        else
                        {
                            float h = Sample(height, g, u, v);
                            col = Color.Lerp(new Color(0.55f, 0.70f, 0.38f), new Color(0.72f, 0.66f, 0.50f), Mathf.InverseLerp(2f, 12f, h));
                        }
                        float gray = col.r * 0.3f + col.g * 0.59f + col.b * 0.11f;
                        col = Color.Lerp(col, new Color(gray, gray, gray), 0.25f);
                        // Posterise lightly so it reads as painted.
                        col.r = Mathf.Round(col.r * 10f) / 10f; col.g = Mathf.Round(col.g * 10f) / 10f; col.b = Mathf.Round(col.b * 10f) / 10f;
                        c = Color.Lerp(baseP, col * new Color(1.02f, 0.97f, 0.86f), 0.72f);
                        // Contour lines on the hills.
                        float hh = Sample(height, g, u, v);
                        float band = Mathf.Repeat(hh / 3f, 1f);
                        if (hh > 1.5f && (band < 0.06f || band > 0.94f)) c = Color.Lerp(c, ink, 0.18f);
                    }
                    else
                    {
                        // Sea: an ink wash that deepens away from the coast, with shallows rings.
                        float d = Sample(dist, g, u, v);
                        float deep = Mathf.Clamp01(d / 22f);
                        c = Color.Lerp(baseP, seaInk, Mathf.Lerp(0.30f, 0.55f, deep));
                        float ring = Mathf.Repeat(d / 3.2f, 1f);
                        if (d > 0.8f && d < 9f && ring < 0.12f) c = Color.Lerp(c, seaInk * 0.75f, 0.35f * (1f - d / 9f));
                    }
                    // Coastline: dark ink where the mask crosses one half.
                    if (l > 0.2f && l < 0.8f) c = Color.Lerp(c, ink, 0.85f);
                    else if (l > 0.08f && l < 0.92f) c = Color.Lerp(c, ink, 0.35f);

                    // Faint grid.
                    float gx = Mathf.Repeat(u * 8f, 1f), gy = Mathf.Repeat(v * 8f, 1f);
                    if (gx < 0.004f * 8f || gy < 0.004f * 8f) c = Color.Lerp(c, ink, 0.08f);

                    // Burnt, darker edges.
                    float ex = Mathf.Min(u, 1f - u), ey = Mathf.Min(v, 1f - v);
                    float edge = Mathf.Clamp01(Mathf.Min(ex, ey) / 0.08f);
                    c = Color.Lerp(c * new Color(0.72f, 0.58f, 0.40f), c, Mathf.SmoothStep(0f, 1f, edge));
                    c.a = 1f;
                    px[y * res + x] = c;
                }
            }
            var tex = new Texture2D(res, res, TextureFormat.RGBA32, false) { name = "Island Map", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        // ------------------------------------------------------------ drawing

        private void EnsureArt()
        {
            if (_label == null)
            {
                _label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
                _title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.BoldAndItalic, wordWrap = false };
                _legend = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            }
            if (_arrow == null) _arrow = MakeArrow(64);
        }

        private static Texture2D MakeArrow(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Map Arrow", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            // An arrowhead pointing up (+y in texture = up on screen), cream body with a dark rim.
            Vector2 a = new Vector2(0.5f, 0.95f), b = new Vector2(0.12f, 0.08f), c = new Vector2(0.5f, 0.3f), d = new Vector2(0.88f, 0.08f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    bool inside = InTri(p, a, b, c) || InTri(p, a, c, d);
                    float edge = Mathf.Min(DistSeg(p, a, b), Mathf.Min(DistSeg(p, b, c), Mathf.Min(DistSeg(p, c, d), DistSeg(p, d, a))));
                    Color col = Color.clear;
                    if (inside) col = edge < 0.07f ? new Color(0.25f, 0.08f, 0.1f, 1f) : new Color(1f, 0.35f, 0.3f, 1f);
                    else if (edge < 0.035f) col = new Color(0.25f, 0.08f, 0.1f, 1f - edge / 0.035f);
                    px[y * size + x] = col;
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        private static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float s1 = Cross(b - a, p - a), s2 = Cross(c - b, p - b), s3 = Cross(a - c, p - c);
            bool neg = s1 < 0 || s2 < 0 || s3 < 0, pos = s1 > 0 || s2 > 0 || s3 > 0;
            return !(neg && pos);
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static float DistSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        private Vector2 ToMap(Rect r, Vector3 world)
        {
            float u = (world.x - _worldRect.x) / _worldRect.width;
            float v = (world.z - _worldRect.y) / _worldRect.height;
            return new Vector2(r.x + u * r.width, r.y + (1f - v) * r.height);
        }

        private void OnGUI()
        {
            if (!_open || TitleScreen.Active) return;
            GUI.depth = -10; // above the HUD
            EnsureArt();
            float s = Screen.height / 1080f;
            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(_openT / 0.22f), 3f);

            var bg = GUI.color;
            GUI.color = new Color(0f, 0f, 0.03f, 0.55f * ease);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = bg;

            float size = Mathf.Min(Screen.height - 190f * s, Screen.width - 140f * s);
            size *= 0.94f + 0.06f * ease;
            var sheet = new Rect(Screen.width * 0.5f - size * 0.5f, Screen.height * 0.5f - size * 0.5f + 20f * s + (1f - ease) * 30f * s, size, size);

            // Frame: a gold knotwork border with triquetra corners around a parchment mat, then the map.
            float rad = 22f * s;
            var frame = CelticStyle.Expand(sheet, 22f * s);
            CelticStyle.SoftShadow(frame, s, ease);
            CelticStyle.Round(frame, new Color(0.03f, 0.05f, 0.11f, 0.95f * ease), 6f * s);
            CelticStyle.Tex(CelticStyle.Expand(sheet, 8f * s), CelticStyle.ParchmentTexture, new Color(1f, 1f, 1f, ease), 3f * s);

            var col = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, ease);
            if (_map != null) GUI.DrawTexture(sheet, _map, ScaleMode.StretchToFill, false);
            else
            {
                PromptDraw.Round(sheet, new Color(parchment.r * 0.95f, parchment.g * 0.9f, parchment.b * 0.8f, ease), rad);
                _legend.fontSize = Mathf.RoundToInt(28f * s);
                _legend.normal.textColor = ink;
                GUI.Label(sheet, "Charting the island...", _legend);
            }
            GUI.color = col;
            CelticStyle.KnotFrame(frame, 16f * s, ease);

            // Title cartouche: the island's name in Uncial on a gold ribbon.
            if (_title.font == null) CelticStyle.ApplyFont(_title, CelticFont.Title);
            _title.fontSize = CelticStyle.FontPx(CelticFont.Title, 38f * s, 14);
            string title = MapLandmarks.FarIsland != null ? "The Sung Isles" : "The Home Island";
            var ts = _title.CalcSize(CelticStyle.Temp(title));
            float rh = 62f * s, tail = CelticStyle.RibbonTail(rh);
            var tr = new Rect(sheet.center.x - ts.x * 0.5f - tail - 22f * s, frame.y - rh * 0.62f, ts.x + 2f * tail + 44f * s, rh);
            CelticStyle.Ribbon(tr, ease);
            CelticStyle.InkText(new Rect(tr.x, tr.y - 2f * s, tr.width, tr.height), title, _title, new Color(CelticStyle.ParchInk.r, CelticStyle.ParchInk.g, CelticStyle.ParchInk.b, ease), Mathf.Max(1f, 1.4f * s));

            if (_map == null) return;

            // Compass rose (north is up).
            DrawRose(new Vector2(sheet.xMax - 62f * s, sheet.y + 66f * s), 42f * s, s, ease);

            // Points of interest.
            _label.fontSize = Mathf.Max(10, Mathf.RoundToInt(20f * s));
            foreach (var poi in _pois)
            {
                if (!_discovered.Contains(poi.Id)) continue;
                Vector3 at = poi.Follow != null ? poi.Follow.position : poi.Pos;
                Vector2 m = ToMap(sheet, at);
                if (!sheet.Contains(m))
                {
                    // The snow isle lies far north, usually off the charted sheet: pin its marker to the edge.
                    if (poi.Id != "snow-island") continue;
                    m.x = Mathf.Clamp(m.x, sheet.x + 16f * s, sheet.xMax - 16f * s);
                    m.y = Mathf.Clamp(m.y, sheet.y + 16f * s, sheet.yMax - 16f * s);
                }
                bool done = IsPoiDone(poi);
                float d = 18f * s;
                PromptDraw.Round(new Rect(m.x - d * 0.5f - 2f * s, m.y - d * 0.5f - 2f * s, d + 4f * s, d + 4f * s), new Color(ink.r, ink.g, ink.b, 0.85f * ease), d);
                PromptDraw.Round(new Rect(m.x - d * 0.5f, m.y - d * 0.5f, d, d), new Color(poi.Col.r, poi.Col.g, poi.Col.b, ease), d);
                if (done) PromptDraw.Round(new Rect(m.x - d * 0.2f, m.y - d * 0.2f, d * 0.4f, d * 0.4f), new Color(1f, 0.97f, 0.85f, ease), d);
                var ls = _label.CalcSize(new GUIContent(poi.Name));
                var lr = new Rect(m.x + d * 0.7f, m.y - ls.y * 0.5f, ls.x + 4f, ls.y);
                if (lr.xMax > sheet.xMax - 6f * s) lr.x = m.x - d * 0.7f - lr.width;
                _label.normal.textColor = new Color(1f, 0.96f, 0.86f, 0.75f * ease);
                GUI.Label(new Rect(lr.x + 1.5f * s, lr.y + 1.5f * s, lr.width, lr.height), poi.Name, _label);
                _label.normal.textColor = new Color(ink.r, ink.g, ink.b, ease);
                GUI.Label(lr, poi.Name, _label);
            }

            // The boat.
            foreach (var boat in FindObjectsByType<BoatController>(FindObjectsSortMode.None))
            {
                Vector2 m = ToMap(sheet, boat.transform.position);
                if (!sheet.Contains(m)) continue;
                float yaw = boat.transform.eulerAngles.y;
                var piv = new Vector2(m.x, m.y);
                var mat = GUI.matrix;
                GUIUtility.RotateAroundPivot(yaw, piv);
                float bw = 12f * s, bl = 30f * s;
                PromptDraw.Round(new Rect(m.x - bw * 0.5f - 2f * s, m.y - bl * 0.5f - 2f * s, bw + 4f * s, bl + 4f * s), new Color(ink.r, ink.g, ink.b, ease), bw * 0.5f + 2f * s);
                PromptDraw.Round(new Rect(m.x - bw * 0.5f, m.y - bl * 0.5f, bw, bl), new Color(0.72f, 0.5f, 0.28f, ease), bw * 0.5f);
                PromptDraw.Round(new Rect(m.x - 1.5f * s, m.y - bl * 0.35f, 3f * s, bl * 0.5f), new Color(1f, 0.97f, 0.88f, ease), 1.5f * s);
                GUI.matrix = mat;
                _label.normal.textColor = new Color(ink.r, ink.g, ink.b, ease);
                GUI.Label(new Rect(m.x + 14f * s, m.y - 12f * s, 120f * s, 24f * s), "Boat", _label);
            }

            // Asa's arrow (blinking gently), pointing where she faces.
            var pc = PlayerController.Instance;
            if (pc != null)
            {
                Vector2 m = ToMap(sheet, pc.transform.position);
                m.x = Mathf.Clamp(m.x, sheet.x + 10f * s, sheet.xMax - 10f * s);
                m.y = Mathf.Clamp(m.y, sheet.y + 10f * s, sheet.yMax - 10f * s);
                float yaw = pc.visual != null ? pc.visual.eulerAngles.y : (ThirdPersonCamera.Instance != null ? ThirdPersonCamera.Instance.Yaw : 0f);
                float pulse = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 6f);
                float a = 40f * s * pulse;
                PromptDraw.Round(new Rect(m.x - a * 0.55f, m.y - a * 0.55f, a * 1.1f, a * 1.1f), new Color(1f, 0.95f, 0.8f, 0.45f * ease), a);
                var mat = GUI.matrix;
                GUIUtility.RotateAroundPivot(yaw, m);
                var c2 = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, ease);
                GUI.DrawTexture(new Rect(m.x - a * 0.5f, m.y - a * 0.5f, a, a), _arrow, ScaleMode.StretchToFill, true);
                GUI.color = c2;
                GUI.matrix = mat;
            }

            // Footer.
            var legendFont = _legend.font;
            var legendStyle = _legend.fontStyle;
            CelticStyle.ApplyFont(_legend, CelticFont.Italic);
            _legend.fontSize = CelticStyle.FontPx(CelticFont.Italic, 22f * s * CelticStyle.SoftScale(0.5f), 10);
            string close = GameInput.LastUsedGamepad ? $"{GameInput.PadView} / {GameInput.MenuBackKey}  close" : "M / Esc  close";
            CelticStyle.ShadowText(new Rect(0, frame.yMax + 6f * s, Screen.width, 30f * s), close + "        Undiscovered places appear as you explore", _legend, new Color(1f, 0.94f, 0.80f, 0.92f * ease), 2f * s);
            _legend.font = legendFont;
            _legend.fontStyle = legendStyle;
        }

        private static bool IsPoiDone(Poi poi)
        {
            if (poi.Follow == null) return false;
            var sk = poi.Follow.GetComponent<SunkenTreasure>();
            if (sk != null) return sk.Opened;
            var st = poi.Follow.GetComponent<SongStone>();
            if (st != null) return st.Restored;
            var pl = poi.Follow.GetComponent<SongPlant>();
            if (pl != null) return pl.Grown;
            var w = poi.Follow.GetComponent<GreyWarden>();
            if (w != null) return w.Current == GreyWarden.State.Freed;
            return false;
        }

        private void DrawRose(Vector2 c, float r, float s, float a)
        {
            PromptDraw.Round(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), new Color(1f, 0.96f, 0.86f, 0.55f * a), r);
            PromptDraw.Round(new Rect(c.x - r * 0.08f, c.y - r * 0.85f, r * 0.16f, r * 1.7f), new Color(ink.r, ink.g, ink.b, 0.8f * a), r * 0.08f);
            PromptDraw.Round(new Rect(c.x - r * 0.85f, c.y - r * 0.08f, r * 1.7f, r * 0.16f), new Color(ink.r, ink.g, ink.b, 0.5f * a), r * 0.08f);
            PromptDraw.Round(new Rect(c.x - r * 0.1f, c.y - r * 0.85f, r * 0.2f, r * 0.5f), new Color(0.8f, 0.2f, 0.2f, a), r * 0.1f);
            _legend.fontSize = Mathf.Max(10, Mathf.RoundToInt(22f * s));
            _legend.normal.textColor = new Color(ink.r, ink.g, ink.b, a);
            _legend.fontStyle = FontStyle.Bold;
            GUI.Label(new Rect(c.x - 20f * s, c.y - r - 26f * s, 40f * s, 24f * s), "N", _legend);
            _legend.fontStyle = FontStyle.Normal;
        }
    }
}
