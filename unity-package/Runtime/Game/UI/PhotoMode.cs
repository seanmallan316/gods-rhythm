using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
#if GR_URP
using UnityEngine.Rendering.Universal;
#endif
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GodsRhythm.Game
{
    /// <summary>
    /// Photo mode (P, click both sticks, or the pause menu): time freezes, the HUD hides and a free-fly
    /// camera roams up to 25 m from Asa. Adjust field of view, roll and exposure, toggle depth of field
    /// (focused on Asa), pick a filter (storybook warm, moonlit, sepia, high contrast), add a storybook
    /// frame and vignette, and take a screenshot (saved to persistentDataPath/Photos, path shown in a toast).
    ///
    /// Keyboard / mouse: WASD move, E up, Q down, Shift fast, mouse look, Z / C roll, wheel FOV,
    /// [ / ] exposure, F depth of field, G filter, V frame, H hide panel, R reset, Enter / Space photo,
    /// P or Esc leave. Gamepad: sticks move and look, RT up, LT down, LB / RB roll, d-pad up/down FOV,
    /// d-pad left/right exposure, Y depth of field, X filter, View frame, A photo, B leave.
    ///
    /// The look grades come from a runtime URP Volume (priority 1000) that is created on entry and destroyed
    /// on exit, so the scene's post-processing profile is never edited.
    /// </summary>
    [DefaultExecutionOrder(1100)]
    public sealed class PhotoMode : MonoBehaviour
    {
        public static PhotoMode Instance { get; private set; }
        /// <summary>True while photo mode is on (time frozen, HUD hidden).</summary>
        public static bool Active { get; private set; }

        public enum Filter { None, StorybookWarm, Moonlit, Sepia, HighContrast }
        private static readonly string[] FilterNames = { "None", "Storybook warm", "Moonlit", "Sepia", "High contrast" };

        [Tooltip("How far the camera may fly from Asa (metres).")]
        public float maxDistance = 25f;
        public float moveSpeed = 5f;
        public float fastMultiplier = 3f;
        public float minFov = 15f, maxFov = 100f;

        private Camera _cam;
        private ThirdPersonCamera _tpc;
        private bool _tpcWasEnabled;
        private float _prevTimeScale = 1f;
        private float _prevFov = 60f;
        private int _enteredFrame = -1;

        private Vector3 _pos;
        private float _yaw, _pitch, _roll, _fov;
        private float _exposure;
        private bool _dof;
        private Filter _filter;
        private bool _frame;
        private bool _hidePanel;
        private bool _capturing;
        private float _flash;
        private string _toast;
        private float _toastUntil;

        private GUIStyle _style, _head, _toastStyle;
        private Texture2D _vignette;

#if GR_URP
        private GameObject _volGo;
        private VolumeProfile _profile;
        private DepthOfField _dofC;
        private ColorAdjustments _colorC;
        private WhiteBalance _wbC;
        private float _baseExposure, _baseSat, _baseContrast, _baseTemp;
#endif

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            if (Active) Exit();
            if (_vignette != null) Destroy(_vignette);
            Instance = null;
        }

        // ------------------------------------------------------------ entering / leaving

        /// <summary>True when photo mode can open now. <paramref name="ignorePause"/>: the pause menu is allowed (it closes first).</summary>
        public static bool CanEnter(bool ignorePause = false)
        {
            if (Instance == null || Active) return false;
            if (TitleScreen.Active || GameOverScreen.Active || DialogueBox.IsOpen || MapScreen.IsOpen) return false;
            if (!ignorePause && HUD.IsPaused) return false;
            if (IntroCutscene.Playing || DemoEnding.Playing) return false;
            if (Camera.main == null) return false;
            var pc = PlayerController.Instance;
            if (pc == null || (pc.Health != null && pc.Health.IsDead)) return false;
            var tpc = ThirdPersonCamera.Instance;
            if (tpc != null && tpc.InCinematic) return false;
            return true;
        }

        /// <summary>Opens photo mode (no effect if it can't open now).</summary>
        public static void Enter()
        {
            if (!CanEnter(true)) return;
            Instance.DoEnter();
        }

        /// <summary>Leaves photo mode and resumes play.</summary>
        public static void Exit()
        {
            if (Instance != null && Active) Instance.DoExit();
        }

        private void DoEnter()
        {
            _cam = Camera.main;
            _tpc = ThirdPersonCamera.Instance;
            _tpcWasEnabled = _tpc != null && _tpc.enabled;
            if (_tpc != null) _tpc.enabled = false;

            _prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            Rumble.StopAll();

            var t = _cam.transform;
            _pos = t.position;
            Vector3 e = t.eulerAngles;
            _yaw = e.y;
            _pitch = e.x > 180f ? e.x - 360f : e.x;
            _roll = 0f;
            _prevFov = _cam.fieldOfView;
            _fov = _cam.fieldOfView;
            _exposure = 0f;
            _dof = false;
            _filter = Filter.None;
            _frame = false;
            _hidePanel = false;
            _flash = 0f;
            _toast = null;

            CreateVolume();
            GameInput.LockCursor(true);
            _enteredFrame = Time.frameCount;
            Active = true;
            GameAudio.Play(GameAudio.Sfx.Beat, Vector3.zero, 0.4f, 1.6f);
        }

        private void DoExit()
        {
            Active = false;
            StopAllCoroutines();
            _capturing = false;
            DestroyVolume();
            if (_cam != null) _cam.fieldOfView = _prevFov;
            if (_tpc != null && _tpcWasEnabled) _tpc.enabled = true;
            if (!HUD.IsPaused) Time.timeScale = _prevTimeScale;
            GameInput.LockCursor(true);
            GameAudio.Play(GameAudio.Sfx.Beat, Vector3.zero, 0.35f, 1.2f);
        }

        // ------------------------------------------------------------ update

        private struct PhotoInput
        {
            public bool Toggle, Exit, Shot, Dof, NextFilter, Frame, Panel, Reset;
            public Vector3 Move;     // x right, y up, z forward
            public bool Fast;
            public Vector2 Look;     // degrees this frame
            public float Roll;       // -1..1
            public float Fov;        // degrees this frame
            public float Exposure;   // stops this frame
        }

        private void Update()
        {
            if (!Active)
            {
                if (ReadToggleOnly() && CanEnter()) DoEnter();
                return;
            }
            if (_cam == null) { DoExit(); return; }
            if (Time.frameCount == _enteredFrame) return; // the press that opened it
            // Something else took the screen (a death, a cutscene): get out of its way.
            if (TitleScreen.Active || GameOverScreen.Active) { DoExit(); return; }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            var inp = ReadInput(dt);
            if (inp.Toggle || inp.Exit) { DoExit(); return; }
            if (_capturing) return;

            // Look
            _yaw += inp.Look.x;
            _pitch = Mathf.Clamp(_pitch + inp.Look.y, -85f, 85f);
            _roll = Mathf.Clamp(_roll + inp.Roll * 60f * dt, -45f, 45f);
            _fov = Mathf.Clamp(_fov + inp.Fov, minFov, maxFov);
            _exposure = Mathf.Clamp(_exposure + inp.Exposure, -3f, 3f);

            // Fly: horizontal moves follow the view yaw, up/down stays vertical.
            var yawRot = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 fwd = Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.forward;
            Vector3 right = yawRot * Vector3.right;
            Vector3 v = right * inp.Move.x + fwd * inp.Move.z + Vector3.up * inp.Move.y;
            float speed = moveSpeed * (inp.Fast ? fastMultiplier : 1f);
            _pos += v * speed * dt;
            ClampPosition();

            if (inp.Dof) { _dof = !_dof; Click(_dof ? 1.8f : 1.3f); }
            if (inp.NextFilter) { _filter = (Filter)(((int)_filter + 1) % FilterNames.Length); Click(1.6f); }
            if (inp.Frame) { _frame = !_frame; Click(_frame ? 1.8f : 1.3f); }
            if (inp.Panel) _hidePanel = !_hidePanel;
            if (inp.Reset) { _roll = 0f; _fov = _prevFov; _exposure = 0f; Click(1.4f); }
            if (inp.Shot) StartCoroutine(Capture());

            _flash = Mathf.MoveTowards(_flash, 0f, dt * 3f);
        }

        private void LateUpdate()
        {
            if (!Active || _cam == null) return;
            _cam.transform.SetPositionAndRotation(_pos, Quaternion.Euler(_pitch, _yaw, _roll));
            _cam.fieldOfView = _fov;
            ApplyVolume();
        }

        private void ClampPosition()
        {
            var pc = PlayerController.Instance;
            if (pc != null)
            {
                Vector3 anchor = pc.transform.position + Vector3.up * 1.2f;
                Vector3 off = _pos - anchor;
                if (off.sqrMagnitude > maxDistance * maxDistance) _pos = anchor + off.normalized * maxDistance;
            }
            // Stay above the sea and the ground.
            if (OceanSystem.Instance != null)
            {
                float sea = OceanSystem.Instance.HeightAt(_pos) + 0.3f;
                if (_pos.y < sea) _pos.y = sea;
            }
            if (Physics.Raycast(_pos + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 3.4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (pc == null || !hit.transform.IsChildOf(pc.transform))
                    if (_pos.y < hit.point.y + 0.3f) _pos.y = hit.point.y + 0.3f;
            }
        }

        private static void Click(float pitch) => GameAudio.Play(GameAudio.Sfx.Beat, Vector3.zero, 0.3f, pitch);

        // ------------------------------------------------------------ input

        private static bool ReadToggleOnly()
        {
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.pKey.wasPressedThisFrame) return true;
            var pad = Gamepad.current;
            if (pad != null && pad.leftStickButton.isPressed && pad.rightStickButton.isPressed &&
                (pad.leftStickButton.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame)) return true;
            return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.P);
#else
            return false;
#endif
        }

        private PhotoInput ReadInput(float dt)
        {
            var f = new PhotoInput();
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) f.Move.z += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) f.Move.z -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) f.Move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) f.Move.x -= 1f;
                if (kb.eKey.isPressed) f.Move.y += 1f;
                if (kb.qKey.isPressed) f.Move.y -= 1f;
                f.Fast = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                if (kb.zKey.isPressed) f.Roll -= 1f;
                if (kb.cKey.isPressed) f.Roll += 1f;
                if (kb.leftBracketKey.isPressed) f.Exposure -= 1.2f * dt;
                if (kb.rightBracketKey.isPressed) f.Exposure += 1.2f * dt;
                if (kb.minusKey.isPressed || kb.numpadMinusKey.isPressed) f.Fov += 30f * dt;
                if (kb.equalsKey.isPressed || kb.numpadPlusKey.isPressed) f.Fov -= 30f * dt;
                f.Toggle |= kb.pKey.wasPressedThisFrame;
                f.Exit |= kb.escapeKey.wasPressedThisFrame;
                f.Shot |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.f12Key.wasPressedThisFrame;
                f.Dof |= kb.fKey.wasPressedThisFrame;
                f.NextFilter |= kb.gKey.wasPressedThisFrame;
                f.Frame |= kb.vKey.wasPressedThisFrame;
                f.Panel |= kb.hKey.wasPressedThisFrame;
                f.Reset |= kb.rKey.wasPressedThisFrame;
            }
            if (mouse != null)
            {
                if (GameInput.CursorLocked)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    f.Look += new Vector2(d.x, GameInput.InvertY ? d.y : -d.y) * GameInput.MouseSensitivity;
                }
                else if (mouse.leftButton.wasPressedThisFrame) GameInput.LockCursor(true);
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) f.Fov -= Mathf.Sign(wheel) * 3f;
            }
            if (pad != null)
            {
                Vector2 ls = pad.leftStick.ReadValue();
                if (ls.sqrMagnitude > 0.02f) { f.Move.x += ls.x; f.Move.z += ls.y; }
                Vector2 rs = pad.rightStick.ReadValue();
                if (rs.sqrMagnitude > 0.01f) f.Look += new Vector2(rs.x, GameInput.InvertY ? rs.y : -rs.y) * (GameInput.StickLookSpeed * 0.7f * dt);
                f.Move.y += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
                if (pad.leftShoulder.isPressed) f.Roll -= 1f;
                if (pad.rightShoulder.isPressed) f.Roll += 1f;
                if (pad.dpad.up.isPressed) f.Fov -= 30f * dt;
                if (pad.dpad.down.isPressed) f.Fov += 30f * dt;
                if (pad.dpad.left.isPressed) f.Exposure -= 1.2f * dt;
                if (pad.dpad.right.isPressed) f.Exposure += 1.2f * dt;
                f.Fast |= ls.sqrMagnitude > 0.95f && pad.leftStickButton.isPressed && !pad.rightStickButton.isPressed;
                f.Toggle |= pad.leftStickButton.isPressed && pad.rightStickButton.isPressed &&
                            (pad.leftStickButton.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame);
                f.Exit |= pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame;
                f.Shot |= pad.buttonSouth.wasPressedThisFrame;
                f.Dof |= pad.buttonNorth.wasPressedThisFrame;
                f.NextFilter |= pad.buttonWest.wasPressedThisFrame;
                f.Frame |= pad.selectButton.wasPressedThisFrame;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.W)) f.Move.z += 1f;
            if (Input.GetKey(KeyCode.S)) f.Move.z -= 1f;
            if (Input.GetKey(KeyCode.D)) f.Move.x += 1f;
            if (Input.GetKey(KeyCode.A)) f.Move.x -= 1f;
            if (Input.GetKey(KeyCode.E)) f.Move.y += 1f;
            if (Input.GetKey(KeyCode.Q)) f.Move.y -= 1f;
            f.Fast = Input.GetKey(KeyCode.LeftShift);
            if (GameInput.CursorLocked)
                f.Look = new Vector2(Input.GetAxisRaw("Mouse X"), -Input.GetAxisRaw("Mouse Y")) * (GameInput.MouseSensitivity * 20f);
            f.Toggle = Input.GetKeyDown(KeyCode.P);
            f.Exit = Input.GetKeyDown(KeyCode.Escape);
            f.Shot = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space);
            f.Dof = Input.GetKeyDown(KeyCode.F);
            f.NextFilter = Input.GetKeyDown(KeyCode.G);
            f.Frame = Input.GetKeyDown(KeyCode.V);
#endif
            if (f.Move.sqrMagnitude > 1f) f.Move.Normalize();
            return f;
        }

        // ------------------------------------------------------------ screenshot

        private IEnumerator Capture()
        {
            _capturing = true;
            yield return null; // one frame with the panel and toast hidden

            string path = null;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "Photos");
                Directory.CreateDirectory(dir);
                path = Path.Combine(dir, "GodsRhythm_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
                ScreenCapture.CaptureScreenshot(path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[God's Rhythm] Photo failed: " + e.Message);
                path = null;
            }
            yield return new WaitForEndOfFrame();
            yield return null;

            _capturing = false;
            if (path != null)
            {
                _flash = 1f;
                GameAudio.Play(GameAudio.Sfx.Beat, Vector3.zero, 0.55f, 2.4f);
                _toast = "Photo saved\n" + path;
                Debug.Log("[God's Rhythm] Photo saved: " + path);
            }
            else _toast = "Couldn't save the photo";
            _toastUntil = Time.unscaledTime + 4.5f;
        }

        // ------------------------------------------------------------ post-processing

        private void CreateVolume()
        {
#if GR_URP
            // Remember the scene's grade so filters adjust it rather than replace it.
            _baseExposure = 0f; _baseSat = 0f; _baseContrast = 0f; _baseTemp = 0f;
            var stack = VolumeManager.instance != null ? VolumeManager.instance.stack : null;
            if (stack != null)
            {
                var ca = stack.GetComponent<ColorAdjustments>();
                if (ca != null) { _baseExposure = ca.postExposure.value; _baseSat = ca.saturation.value; _baseContrast = ca.contrast.value; }
                var wb = stack.GetComponent<WhiteBalance>();
                if (wb != null) _baseTemp = wb.temperature.value;
            }

            _volGo = new GameObject("Photo Mode Volume") { hideFlags = HideFlags.DontSave };
            var vol = _volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1000f;
            vol.weight = 1f;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.hideFlags = HideFlags.DontSave;
            _dofC = _profile.Add<DepthOfField>(false);
            _colorC = _profile.Add<ColorAdjustments>(false);
            _wbC = _profile.Add<WhiteBalance>(false);
            vol.sharedProfile = _profile;
            ApplyVolume();
#endif
        }

        private void DestroyVolume()
        {
#if GR_URP
            if (_volGo != null) Destroy(_volGo);
            if (_profile != null)
            {
                foreach (var c in _profile.components) if (c != null) Destroy(c);
                Destroy(_profile);
            }
            _volGo = null; _profile = null; _dofC = null; _colorC = null; _wbC = null;
#endif
        }

        private void ApplyVolume()
        {
#if GR_URP
            if (_profile == null) return;

            // Depth of field: physical bokeh focused on Asa.
            if (_dof)
            {
                float focus = 6f;
                var pc = PlayerController.Instance;
                if (pc != null) focus = Mathf.Max(0.5f, Vector3.Distance(_pos, pc.transform.position + Vector3.up * 1f));
                _dofC.mode.Override(DepthOfFieldMode.Bokeh);
                _dofC.focusDistance.Override(focus);
                _dofC.aperture.Override(2.8f);
                _dofC.focalLength.Override(Mathf.Clamp(24f / Mathf.Tan(_fov * 0.5f * Mathf.Deg2Rad), 20f, 200f));
            }
            else _dofC.mode.Override(DepthOfFieldMode.Off);

            float exposure = _baseExposure + _exposure;
            float sat = _baseSat, contrast = _baseContrast, temp = _baseTemp;
            bool tint = false;
            Color filter = Color.white;
            switch (_filter)
            {
                case Filter.StorybookWarm:
                    sat += 12f; contrast += 4f; temp += 22f; tint = true; filter = new Color(1f, 0.95f, 0.86f);
                    exposure += 0.05f;
                    break;
                case Filter.Moonlit:
                    sat -= 45f; contrast += 10f; temp -= 35f; tint = true; filter = new Color(0.72f, 0.82f, 1f);
                    exposure -= 0.5f;
                    break;
                case Filter.Sepia:
                    sat = -100f; contrast += 8f; temp += 10f; tint = true; filter = new Color(1f, 0.86f, 0.66f);
                    break;
                case Filter.HighContrast:
                    sat += 25f; contrast += 45f;
                    break;
            }
            _colorC.postExposure.Override(exposure);
            _colorC.saturation.Override(Mathf.Clamp(sat, -100f, 100f));
            _colorC.contrast.Override(Mathf.Clamp(contrast, -100f, 100f));
            if (tint) _colorC.colorFilter.Override(filter);
            else _colorC.colorFilter.overrideState = false;
            if (_filter != Filter.None) _wbC.temperature.Override(Mathf.Clamp(temp, -100f, 100f));
            else _wbC.temperature.overrideState = false;
#endif
        }

        // ------------------------------------------------------------ drawing

        private void OnGUI()
        {
            if (!Active && (_toast == null || Time.unscaledTime > _toastUntil)) return;
            GUI.depth = -30;
            float s = Screen.height / 1080f;
            EnsureStyles(s);

            if (Active)
            {
                if (_frame) DrawFrame(s);
                if (_flash > 0f) Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(1f, 1f, 1f, _flash * 0.8f));
                if (_capturing) return;
                if (!_hidePanel) DrawPanel(s);
            }
            DrawToast(s);
        }

        private void EnsureStyles(float s)
        {
            if (_style == null)
            {
                _style = CelticStyle.NewStyle(CelticFont.Body, TextAnchor.UpperLeft, rich: true);
                _head = CelticStyle.NewStyle(CelticFont.Title, TextAnchor.MiddleLeft);
                _toastStyle = CelticStyle.NewStyle(CelticFont.BodySemi, TextAnchor.MiddleCenter, wrap: true);
            }
            float ts = GameSettings.TextScale;
            _style.fontSize = CelticStyle.FontPx(CelticFont.Body, 16f * s * ts, 9);
            _head.fontSize = CelticStyle.FontPx(CelticFont.Title, 28f * s * ts, 11);
            _toastStyle.fontSize = CelticStyle.FontPx(CelticFont.BodySemi, 19f * s * ts, 10);
        }

        private void DrawPanel(float s)
        {
            bool pad = GameInput.LastUsedGamepad;
            string values =
                $"Field of view   <b>{Mathf.RoundToInt(_fov)}°</b>\n" +
                $"Roll   <b>{Mathf.RoundToInt(_roll)}°</b>\n" +
                $"Exposure   <b>{(_exposure >= 0f ? "+" : "")}{_exposure:0.0}</b>\n" +
                $"Depth of field   <b>{(_dof ? "On (focus on Asa)" : "Off")}</b>\n" +
                $"Filter   <b>{FilterNames[(int)_filter]}</b>\n" +
                $"Frame   <b>{(_frame ? "On" : "Off")}</b>";
            string help = pad
                ? $"Sticks  move / look     {GameInput.PadRightTrigger} / {GameInput.PadLeftTrigger}  up / down\n" +
                  $"{GameInput.PadLeftBumper} / {GameInput.PadRightBumper}  roll     D-pad  FOV, exposure\n" +
                  $"{GameInput.PadNorth}  depth of field     {GameInput.PadWest}  filter     {GameInput.PadView}  frame\n" +
                  $"{GameInput.PadSouth}  take photo     {GameInput.PadEast}  leave"
                : "WASD  move     E / Q  up / down     Shift  fast\nMouse  look     Z / C  roll     Wheel  FOV\n[ / ]  exposure     F  depth of field     G  filter\nV  frame     H  hide panel     R  reset\nEnter / Space  take photo     P / Esc  leave";

            float ts = GameSettings.TextScale;
            float w = 430f * s * ts;
            float lineH = _style.fontSize * 1.32f;
            float h = 76f * s + lineH * 6f + 14f * s + lineH * (pad ? 4f : 5f) + 40f * s;
            var r = new Rect(Screen.width - w - 28f * s, 28f * s, w, h);
            CelticStyle.Panel(r, s, 0.9f, 1f, 12f * s);

            CelticStyle.ShadowText(new Rect(r.x + 30f * s, r.y + 18f * s, r.width - 60f * s, 40f * s), "Photo mode", _head, CelticStyle.GoldLight, 2f * s);
            CelticStyle.Divider(r.center.x, r.y + 64f * s, r.width - 70f * s, s * 0.75f, 0.9f);

            var vr = new Rect(r.x + 30f * s, r.y + 78f * s, r.width - 60f * s, lineH * 6f);
            _style.normal.textColor = new Color(1f, 0.97f, 0.88f);
            GUI.Label(vr, values, _style);
            var hr = new Rect(r.x + 30f * s, vr.yMax + 14f * s, r.width - 60f * s, lineH * 5f);
            _style.normal.textColor = new Color(0.78f, 0.84f, 1f, 0.9f);
            GUI.Label(hr, help, _style);
        }

        private void DrawToast(float s)
        {
            if (string.IsNullOrEmpty(_toast) || Time.unscaledTime > _toastUntil || _capturing) return;
            float a = Mathf.Clamp01((_toastUntil - Time.unscaledTime) * 2f);
            float w = Mathf.Min(Screen.width - 60f * s, 900f * s);
            float h = _toastStyle.CalcHeight(CelticStyle.Temp(_toast), w - 48f * s) + 28f * s;
            var r = new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height - h - 40f * s, w, h);
            CelticStyle.Plate(r, CelticPlate.Normal, s, 0.94f * a);
            _toastStyle.normal.textColor = new Color(1f, 0.97f, 0.88f, a);
            GUI.Label(new Rect(r.x + 24f * s, r.y + 14f * s, r.width - 48f * s, r.height - 28f * s), _toast, _toastStyle);
        }

        /// <summary>A storybook frame: a soft vignette and a gold knotwork border, each corner knot set with a note-coloured jewel.</summary>
        private void DrawFrame(float s)
        {
            if (_vignette == null) _vignette = MakeVignette(128);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _vignette, ScaleMode.StretchToFill);
            float b = Mathf.Max(10f, 24f * s), inset = 8f * s;
            var fr = new Rect(inset, inset, Screen.width - 2f * inset, Screen.height - 2f * inset);
            CelticStyle.KnotFrame(fr, b, 1f);
            float d = b * 0.55f;
            for (int k = 0; k < 4; k++)
            {
                var col = GameSettings.HelixColor(GodsRhythm.Core.Music.Bases.All[k]);
                float cx = (k == 0 || k == 2) ? fr.x + b * 0.5f : fr.xMax - b * 0.5f;
                float cy = k < 2 ? fr.y + b * 0.5f : fr.yMax - b * 0.5f;
                PromptDraw.Round(new Rect(cx - d * 0.5f, cy - d * 0.5f, d, d), col, d * 0.5f);
                PromptDraw.Round(new Rect(cx - d * 0.3f, cy - d * 0.32f, d * 0.3f, d * 0.3f), new Color(1f, 1f, 1f, 0.6f), d * 0.15f);
            }
        }

        private static void Fill(Rect r, Color c)
        {
            var prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        private static Texture2D MakeVignette(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Photo Vignette", hideFlags = HideFlags.DontSave };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx * 0.8f + dy * dy) - 0.45f);
                    px[y * size + x] = new Color(0.12f, 0.08f, 0.06f, Mathf.SmoothStep(0f, 0.7f, d * 1.3f));
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
