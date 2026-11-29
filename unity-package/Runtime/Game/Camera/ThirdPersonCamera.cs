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

        [Header("Indoors (house interiors)")]
        [Tooltip("Distance behind Asa inside a house. The camera may sit outside the room's walls: the walls are\n" +
                 "one-sided, so it looks in like a doll's house (colliders marked CameraPassThrough are ignored).")]
        public float indoorDistance = 5.2f;
        public float indoorHeight = 1.0f;
        public float indoorPitch = 36f;
        public float indoorMinPitch = 12f;
        public float indoorMaxPitch = 68f;

        public bool OnBoat { get; set; }

        [Tooltip("Distance behind Asa while he rides Darach (blends in and out).")]
        public float rideDistance = 8.2f;
        /// <summary>Asa is riding Darach (set by DarachHorse): the camera pulls back.</summary>
        public bool Riding { get; set; }
        /// <summary>Darach's speed while ridden (drives the recentring).</summary>
        public float RideSpeed { get; set; }
        private float _rideBlend;

        /// <summary>Inside a house interior (set by <see cref="InteriorDirector"/>).</summary>
        public bool Indoors { get; private set; }

        private float _indoorBlend;
        private static readonly RaycastHit[] IndoorHits = new RaycastHit[16];

        /// <summary>Switches the indoor framing on or off (blends over a moment).</summary>
        public void SetIndoors(bool on) => Indoors = on;

        /// <summary>
        /// Jumps straight to the resting framing behind the target (after a teleport, e.g. through a door),
        /// facing yawDegrees, with no glide across the gap.
        /// </summary>
        public void SnapBehind(float yawDegrees)
        {
            _yaw = yawDegrees;
            _indoorBlend = Indoors ? 1f : 0f;
            _pitch = Indoors ? indoorPitch : defaultPitch;
            _lastLookTime = -10f;
            _extraDist = 0f;
            if (target != null) _smoothedFocus = target.position + Vector3.up * Mathf.Lerp(height, indoorHeight, _indoorBlend);
            _currentDistance = Indoors ? indoorDistance : (OnBoat ? boatDistance : distance);
        }

        private float _yaw;
        private float _pitch;
        private float _lastLookTime = -10f;
        private float _currentDistance;
        private Vector3 _smoothedFocus;
        private float _shake;
        private float _fovKick;
        private float _extraDist;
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
        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount * GameSettings.ShakeMultiplier);

        /// <summary>Temporary field-of-view widening in degrees (for rolls, boat surges).</summary>
        public void FovKick(float degrees) => _fovKick = Mathf.Max(_fovKick, degrees);

        // ---- Cinematic shots (boss intros): the camera leaves the player for a framed shot, then blends back.
        private Transform _cineSubject;
        private Vector3 _cineOffset, _cineEndOffset;
        private float _cineLookHeight, _cineStart, _cineDuration;
        private Vector3 _cinePos;
        private Quaternion _cineRot;
        private float _cineBlend; // 0 = gameplay camera, 1 = cinematic
        public bool InCinematic => _cineSubject != null && Time.unscaledTime < _cineStart + _cineDuration;

        /// <summary>
        /// Frame a subject for a moment: the camera glides from startOffset to endOffset (in the subject's
        /// local space) while looking at lookHeight above it, then eases back to the player.
        /// </summary>
        public void PlayCinematic(Transform subject, Vector3 startOffset, Vector3 endOffset, float lookHeight, float duration)
        {
            _cineSubject = subject;
            _cineOffset = startOffset;
            _cineEndOffset = endOffset;
            _cineLookHeight = lookHeight;
            _cineStart = Time.unscaledTime;
            _cineDuration = duration;
        }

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

            // Indoor framing blends in and out (higher, looking down into the room).
            _indoorBlend = Mathf.MoveTowards(_indoorBlend, Indoors ? 1f : 0f, dt * 2.5f);
            float ib = Mathf.SmoothStep(0f, 1f, _indoorBlend);
            float pitchMin = Mathf.Lerp(minPitch, indoorMinPitch, ib);
            float pitchMax = Mathf.Lerp(maxPitch, indoorMaxPitch, ib);
            float restPitch = Mathf.Lerp(defaultPitch, indoorPitch, ib);
            if (_indoorBlend > 0f) _pitch = Mathf.Clamp(_pitch, pitchMin, pitchMax);

            // Manual look.
            if (input.Look.sqrMagnitude > 0.0001f)
            {
                _yaw += input.Look.x;
                _pitch = Mathf.Clamp(_pitch + input.Look.y, pitchMin, pitchMax);
                _lastLookTime = Time.unscaledTime;
            }

            Vector3 focus = target.position + Vector3.up * Mathf.Lerp(height, indoorHeight, ib);
            float extraDist = 0f;

            if (lockTarget != null)
            {
                // Look past the player toward the target. Big targets (a boss) pull the camera back and up
                // so both Asa and the whole enemy stay in frame.
                var lt = lockTarget.GetComponent<LockOnTarget>();
                float size = lt != null ? Mathf.Max(1f, lt.markerHeight) : 2f;
                float big = Mathf.Clamp01((size - 2.2f) / 2f);
                Vector3 to = lockTarget.position - target.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                {
                    float want = Quaternion.LookRotation(to).eulerAngles.y;
                    _yaw = Mathf.MoveTowardsAngle(_yaw, want, 360f * dt);
                    _pitch = Mathf.MoveTowards(_pitch, defaultPitch + 4f + 8f * big, 60f * dt);
                }
                focus = Vector3.Lerp(focus, lockTarget.position + Vector3.up * Mathf.Lerp(1f, size * 0.5f, big), Mathf.Lerp(0.3f, 0.42f, big));
                extraDist = big * (3.5f + Mathf.Clamp(to.magnitude - 4f, 0f, 6f) * 0.3f);
            }
            else if (Time.unscaledTime - _lastLookTime > recenterDelay)
            {
                // Drift behind the player while they move.
                var mover = target.GetComponent<PlayerController>();
                // The player's root never rotates; its visual child faces the run direction.
                Vector3 vel = (!OnBoat && mover != null && mover.visual != null) ? mover.visual.forward : target.forward;
                float speed = mover != null ? mover.HorizontalSpeed : 0f;
                if (OnBoat) speed = 5f;
                if (Riding) speed = RideSpeed;
                if (speed > 1.5f)
                {
                    float want = Quaternion.LookRotation(new Vector3(vel.x, 0f, vel.z).sqrMagnitude > 0.001f ? new Vector3(vel.x, 0f, vel.z) : Vector3.forward).eulerAngles.y;
                    _yaw = Mathf.MoveTowardsAngle(_yaw, want, recenterSpeed * dt * Mathf.Clamp01(speed / 5f));
                    _pitch = Mathf.MoveTowards(_pitch, restPitch, 20f * dt);
                }
            }

            _smoothedFocus = Vector3.Lerp(_smoothedFocus, focus, 1f - Mathf.Exp(-followSharpness * dt));

            _extraDist = Mathf.Lerp(_extraDist, extraDist, 1f - Mathf.Exp(-3f * dt));
            _rideBlend = Mathf.MoveTowards(_rideBlend, Riding ? 1f : 0f, dt * 1.2f);
            float baseDist = Mathf.Lerp(OnBoat ? boatDistance : distance, rideDistance, Mathf.SmoothStep(0f, 1f, _rideBlend));
            float wantDist = Mathf.Lerp(baseDist, indoorDistance, ib) + _extraDist;
            var rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 dir = rot * Vector3.back;

            // Pull in when something is between the focus and the camera.
            float hitDist = wantDist;
            if (Indoors)
            {
                // Indoors the room's walls let the camera through (they are one-sided, so it sees in from
                // outside like a doll's house); furniture still pulls it in.
                int n = Physics.SphereCastNonAlloc(_smoothedFocus, collisionRadius, dir, IndoorHits, wantDist, collisionMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var h = IndoorHits[i];
                    if (h.collider == null || h.transform.IsChildOf(target)) continue;
                    if (h.collider.GetComponent<CameraPassThrough>() != null) continue;
                    if (h.distance <= 0f) continue; // started inside it
                    hitDist = Mathf.Min(hitDist, Mathf.Max(0.8f, h.distance - 0.1f));
                }
            }
            else if (Physics.SphereCast(_smoothedFocus, collisionRadius, dir, out RaycastHit hit, wantDist, collisionMask, QueryTriggerInteraction.Ignore))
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

            Quaternion look = Quaternion.LookRotation(_smoothedFocus - pos);

            // Cinematic shot, blended in and out over ~0.6 s.
            bool cine = InCinematic && _cineSubject != null;
            _cineBlend = Mathf.MoveTowards(_cineBlend, cine ? 1f : 0f, dt / 0.6f);
            if (cine)
            {
                float u = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - _cineStart) / Mathf.Max(0.01f, _cineDuration));
                Vector3 off = Vector3.Lerp(_cineOffset, _cineEndOffset, u);
                _cinePos = _cineSubject.TransformPoint(off);
                _cineRot = Quaternion.LookRotation(_cineSubject.position + Vector3.up * _cineLookHeight - _cinePos);
            }
            if (_cineBlend > 0f)
            {
                float w = Mathf.SmoothStep(0f, 1f, _cineBlend);
                pos = Vector3.Lerp(pos, _cinePos, w);
                look = Quaternion.Slerp(look, _cineRot, w);
            }

            transform.SetPositionAndRotation(pos, look);

            if (_cam != null)
            {
                _fovKick = Mathf.MoveTowards(_fovKick, 0f, dt * 12f);
                _cam.fieldOfView = fieldOfView + _fovKick;
            }
        }
    }
}
