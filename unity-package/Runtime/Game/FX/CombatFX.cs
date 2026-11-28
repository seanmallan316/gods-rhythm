using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Combat time and camera effects with one owner for Time.timeScale:
    /// - <see cref="HitStop"/>: a near-freeze for a few frames on impact,
    /// - <see cref="SlowMo"/>: a held slow-down that eases back to normal speed (perfect dodge, finishing blows),
    /// - <see cref="PunchIn"/>: a brief camera push-in (narrower field of view, nudged toward the subject),
    /// - <see cref="Flash"/>: a quick full-screen colour flash.
    /// Requests overlap safely: the slowest active effect wins, and when they all end the clock is put back to what
    /// it was before (unless the pause menu or another system changed it meanwhile; then this backs off).
    /// Created on first use; no scene setup needed.
    /// </summary>
    [DefaultExecutionOrder(500)] // LateUpdate after ThirdPersonCamera has placed the camera
    public sealed class CombatFX : MonoBehaviour
    {
        private static CombatFX _instance;

        private const float FreezeScale = 0.02f;

        private float _freezeUntil;
        private float _slowScale = 1f, _slowHoldUntil, _slowRampUntil, _slowRampTime = 0.01f;
        private bool _owning;
        private float _written = 1f;
        private float _restoreTo = 1f;

        private float _punchUntil, _punchTime = 0.01f, _punchFov;
        private Vector3 _punchFocus;
        private bool _hasFocus;

        private float _flashUntil, _flashTime = 0.01f;
        private Color _flashColor;

        private static CombatFX Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("Combat FX");
                    _instance = go.AddComponent<CombatFX>();
                }
                return _instance;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
        }

        private void OnDestroy()
        {
            if (_instance != this) return;
            if (_owning && !HUD.IsMenuOpen && Mathf.Approximately(Time.timeScale, _written)) Time.timeScale = _restoreTo;
            _instance = null;
        }

        // ------------------------------------------------------------ public API

        /// <summary>Freeze the game (time scale 0.02) for this many real seconds.</summary>
        public static void HitStop(float seconds)
        {
            if (seconds <= 0f) return;
            var fx = Instance;
            fx._freezeUntil = Mathf.Max(fx._freezeUntil, Time.unscaledTime + seconds);
            fx.ApplyTime();
        }

        /// <summary>Slow the game to <paramref name="scale"/> for <paramref name="hold"/> real seconds, then ease back over <paramref name="ramp"/>.</summary>
        public static void SlowMo(float scale, float hold, float ramp)
        {
            var fx = Instance;
            float now = Time.unscaledTime;
            scale = Mathf.Clamp(scale, 0.05f, 1f);
            // Keep whichever is slower right now; extend the hold.
            float current = fx.SlowNow(now);
            fx._slowScale = Mathf.Min(scale, current < 1f ? current : 1f);
            fx._slowHoldUntil = Mathf.Max(fx._slowHoldUntil, now + Mathf.Max(0f, hold));
            fx._slowRampTime = Mathf.Max(0.01f, ramp);
            fx._slowRampUntil = fx._slowHoldUntil + fx._slowRampTime;
            fx.ApplyTime();
        }

        /// <summary>Push the camera in by <paramref name="fovDegrees"/> (eased out over <paramref name="seconds"/>), toward <paramref name="focus"/>.</summary>
        public static void PunchIn(float fovDegrees, float seconds, Vector3 focus)
        {
            var fx = Instance;
            fx._punchFov = Mathf.Max(fx.PunchNow(Time.unscaledTime), fovDegrees);
            fx._punchTime = Mathf.Max(0.05f, seconds);
            fx._punchUntil = Time.unscaledTime + fx._punchTime;
            fx._punchFocus = focus;
            fx._hasFocus = true;
        }

        /// <summary>A full-screen flash of colour (alpha = peak opacity) fading over <paramref name="seconds"/>.</summary>
        public static void Flash(Color color, float seconds)
        {
            var fx = Instance;
            fx._flashColor = color;
            fx._flashTime = Mathf.Max(0.02f, seconds);
            fx._flashUntil = Time.unscaledTime + fx._flashTime;
        }

        /// <summary>
        /// The last blow that frees an enemy: a short freeze, a slow-motion beat that ramps back, a camera
        /// push-in on the enemy, and a soft flash. Bosses get a longer, bigger version.
        /// </summary>
        public static void FinishingBlow(Vector3 at, bool boss = false)
        {
            HitStop(boss ? 0.16f : 0.1f);
            SlowMo(boss ? 0.15f : 0.25f, boss ? 0.55f : 0.32f, boss ? 0.6f : 0.4f);
            PunchIn(boss ? 11f : 7f, boss ? 1.3f : 0.85f, at);
            Flash(new Color(1f, 0.95f, 0.85f, boss ? 0.35f : 0.22f), boss ? 0.45f : 0.3f);
            ThirdPersonCamera.Instance?.Shake(boss ? 0.2f : 0.1f);
        }

        /// <summary>True while any slow-down or freeze is active.</summary>
        public static bool Active => _instance != null && _instance._owning;

        // ------------------------------------------------------------ time

        private float SlowNow(float now)
        {
            if (now < _slowHoldUntil) return _slowScale;
            if (now < _slowRampUntil)
            {
                float u = 1f - (_slowRampUntil - now) / _slowRampTime;
                return Mathf.Lerp(_slowScale, 1f, u * u * (3f - 2f * u));
            }
            return 1f;
        }

        private void Update() => ApplyTime();

        private void ApplyTime()
        {
            // The pause menu (and the map) own the clock while they are open.
            if (HUD.IsMenuOpen) return;
            float now = Time.unscaledTime;

            // Someone else changed the clock while we were driving it (menu closed, game over): back off.
            if (_owning && !Mathf.Approximately(Time.timeScale, _written))
            {
                _owning = false;
                _freezeUntil = 0f;
                _slowHoldUntil = _slowRampUntil = 0f;
                return;
            }

            float want = 1f;
            if (now < _freezeUntil) want = FreezeScale;
            float slow = SlowNow(now);
            if (slow < want) want = slow;
            bool active = want < 0.999f;

            if (active)
            {
                if (!_owning)
                {
                    if (Time.timeScale <= 0f) return; // paused by something else: leave it alone
                    _restoreTo = Time.timeScale > FreezeScale + 0.01f ? Time.timeScale : 1f;
                    _owning = true;
                }
                Time.timeScale = want * _restoreTo;
                _written = Time.timeScale;
            }
            else if (_owning)
            {
                Time.timeScale = _restoreTo;
                _owning = false;
            }
        }

        // ------------------------------------------------------------ camera

        private float PunchNow(float now)
        {
            if (now >= _punchUntil) return 0f;
            float u = 1f - (_punchUntil - now) / _punchTime; // 0 at the start, 1 at the end
            // Snap in quickly, hold, then ease back out.
            float inK = Mathf.Clamp01(u / 0.12f);
            float outK = 1f - Mathf.Clamp01((u - 0.45f) / 0.55f);
            outK = outK * outK * (3f - 2f * outK);
            return _punchFov * Mathf.Min(inK, outK);
        }

        private void LateUpdate()
        {
            float p = PunchNow(Time.unscaledTime);
            if (p <= 0.01f) return;
            var tpc = ThirdPersonCamera.Instance;
            // ThirdPersonCamera rewrites the FOV and position every LateUpdate (we run after it), so this never piles up.
            if (tpc == null || tpc.target == null) return;
            var cam = tpc.GetComponent<Camera>();
            if (cam == null) return;
            cam.fieldOfView = Mathf.Max(20f, cam.fieldOfView - p);
            if (_hasFocus)
            {
                // Nudge toward the subject a little (never more than a metre) for a real push-in.
                Vector3 to = _punchFocus - tpc.transform.position;
                float d = to.magnitude;
                if (d > 2.5f) tpc.transform.position += to / d * Mathf.Min(1f, p * 0.09f);
            }
        }

        // ------------------------------------------------------------ flash

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            float now = Time.unscaledTime;
            if (now >= _flashUntil) return;
            float u = (_flashUntil - now) / _flashTime; // 1 -> 0
            var c = _flashColor;
            c.a *= u * u;
            if (c.a <= 0.003f) return;
            var prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = prev;
        }
    }
}
