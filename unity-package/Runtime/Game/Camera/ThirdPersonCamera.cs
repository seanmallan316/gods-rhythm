using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Orbit camera that follows the player (or the boat), recentres behind them while
    /// moving, frames a lock-on target, and pulls in to avoid walls.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        public static ThirdPersonCamera Instance { get; private set; }

        public Transform target;
        [Tooltip("Optional lock-on target to keep in frame.")]
        public Transform lockTarget;

        [Header("Framing")]
        public float distance = 6.5f;
        public float boatDistance = 11f;
        public float height = 1.5f;
        public float minPitch = -25f;
        public float maxPitch = 70f;
        public float defaultPitch = 14f;
        public float fieldOfView = 62f;

        [Header("Feel")]
        public float followSharpness = 12f;
        [Tooltip("Seconds after the last manual look before the camera drifts back behind the player.")]
        public float recenterDelay = 1.4f;
        public float recenterSpeed = 90f;
        public LayerMask collisionMask = ~0;
        public float collisionRadius = 0.3f;

        public bool OnBoat { get; set; }

        private float _yaw;
        private float _pitch;
        private float _lastLookTime = -10f;
        private float _currentDistance;
        private Vector3 _smoothedFocus;
        private float _shake;
        private float _fovKick;
        private Camera _cam;

        public float Yaw => _yaw;

        private void Awake()
        {
            Instance = this;
            _cam = GetComponent<Camera>();
            _pitch = defaultPitch;
            _currentDistance = distance;
            if (target != null)
            {
                _yaw = target.eulerAngles.y;
                _smoothedFocus = target.position + Vector3.up * height;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Small camera shake (for impacts). Amount in metres.</summary>
        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

        /// <summary>Temporary field-of-view widening in degrees (for rolls, boat surges).</summary>
        public void FovKick(float degrees) => _fovKick = Mathf.Max(_fovKick, degrees);

        /// <summary>Converts a stick/WASD vector into a world-space direction relative to the camera.</summary>
        public Vector3 CameraRelative(Vector2 move)
        {
            var yawRot = Quaternion.Euler(0f, _yaw, 0f);
            var v = yawRot * new Vector3(move.x, 0f, move.y);
            return v;
        }

        private void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.unscaledDeltaTime;
            var input = GameInput.Current;

            if (!GameInput.CursorLocked && GameInput.ClickedThisFrame() && !HUD.IsMenuOpen) GameInput.LockCursor(true);

            // Manual look.
            if (input.Look.sqrMagnitude > 0.0001f)
            {
                _yaw += input.Look.x;
                _pitch = Mathf.Clamp(_pitch + input.Look.y, minPitch, maxPitch);
                _lastLookTime = Time.unscaledTime;
            }

            Vector3 focus = target.position + Vector3.up * height;

            if (lockTarget != null)
            {
                // Look past the player toward the target.
                Vector3 to = lockTarget.position - target.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                {
                    float want = Quaternion.LookRotation(to).eulerAngles.y;
                    _yaw = Mathf.MoveTowardsAngle(_yaw, want, 360f * dt);
                    _pitch = Mathf.MoveTowards(_pitch, defaultPitch + 4f, 60f * dt);
                }
                focus = Vector3.Lerp(focus, lockTarget.position + Vector3.up * 1f, 0.3f);
            }
            else if (Time.unscaledTime - _lastLookTime > recenterDelay)
            {
                // Drift behind the player while they move.
                var mover = target.GetComponent<PlayerController>();
                // The player's root never rotates; its visual child faces the run direction.
                Vector3 vel = (!OnBoat && mover != null && mover.visual != null) ? mover.visual.forward : target.forward;
                float speed = mover != null ? mover.HorizontalSpeed : 0f;
                if (OnBoat) speed = 5f;
                if (speed > 1.5f)
                {
                    float want = Quaternion.LookRotation(new Vector3(vel.x, 0f, vel.z).sqrMagnitude > 0.001f ? new Vector3(vel.x, 0f, vel.z) : Vector3.forward).eulerAngles.y;
                    _yaw = Mathf.MoveTowardsAngle(_yaw, want, recenterSpeed * dt * Mathf.Clamp01(speed / 5f));
                    _pitch = Mathf.MoveTowards(_pitch, defaultPitch, 20f * dt);
                }
            }

            _smoothedFocus = Vector3.Lerp(_smoothedFocus, focus, 1f - Mathf.Exp(-followSharpness * dt));

            float wantDist = OnBoat ? boatDistance : distance;
            var rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 dir = rot * Vector3.back;

            // Pull in when something is between the focus and the camera.
            float hitDist = wantDist;
            if (Physics.SphereCast(_smoothedFocus, collisionRadius, dir, out RaycastHit hit, wantDist, collisionMask, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(target)) hitDist = Mathf.Max(0.8f, hit.distance - 0.1f);
            }
            _currentDistance = hitDist < _currentDistance
                ? hitDist
                : Mathf.Lerp(_currentDistance, hitDist, 1f - Mathf.Exp(-4f * dt));

            Vector3 pos = _smoothedFocus + dir * _currentDistance;

            // Never dip under the sea surface.
            if (OceanSystem.Instance != null)
            {
                float sea = OceanSystem.Instance.HeightAt(pos) + 0.4f;
                if (pos.y < sea) pos.y = sea;
            }

            if (_shake > 0f)
            {
                pos += Random.insideUnitSphere * _shake;
                _shake = Mathf.MoveTowards(_shake, 0f, dt * 1.5f);
            }

            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(_smoothedFocus - pos));

            if (_cam != null)
            {
                _fovKick = Mathf.MoveTowards(_fovKick, 0f, dt * 12f);
                _cam.fieldOfView = fieldOfView + _fovKick;
            }
        }
    }
}
