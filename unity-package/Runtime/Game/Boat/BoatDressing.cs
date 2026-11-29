using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Moving parts of the Norse-style dressing on Asa's boat (built by PrototypeSceneBuilder.BoatV2):
    /// the steering oar turns with the sailing model's Tiller, the yard and boom keep their
    /// thickness while BoatController squashes the sail pivot to lower the sail (the yard drops with
    /// the sail head and tilts flatter), the masthead pennant streams down the apparent wind with a
    /// travelling wave, and the running rigging (halyard, sheet) stays stretched between its anchors.
    /// Purely visual: it never changes the boat's motion.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BoatDressing : MonoBehaviour
    {
        public BoatController boat;

        [Header("Steering oar")]
        [Tooltip("Pivot of the steering oar (rotates about its local Y).")]
        public Transform steeringOar;
        [Tooltip("Degrees the oar turns at full tiller.")]
        public float oarMaxAngle = 28f;
        public float oarResponse = 6f;

        [Header("Sail spars")]
        [Tooltip("The sail pivot BoatController trims and raises (its local Y scale is the hoist).")]
        public Transform sailPivot;
        [Tooltip("Spar mounts under the sail pivot whose Y scale is undone, so spars stay round.")]
        public Transform[] counterScaled = new Transform[0];
        [Tooltip("The yard, under its counter-scaled mount; tilted to follow the squashed sail head.")]
        public Transform yardSpar;
        [Tooltip("Yard rise (dy) and run (dz) in the sail pivot at full hoist.")]
        public Vector2 yardSlope = new Vector2(0.51f, -2.26f);

        [Header("Pennant")]
        public Transform pennant;
        public Transform[] pennantSegments = new Transform[0];

        [Header("Running rigging")]
        [Tooltip("Unit-length rope meshes along +Z, stretched each frame from ropeFrom[i] to ropeTo[i].")]
        public Transform[] ropes = new Transform[0];
        public Transform[] ropeFrom = new Transform[0];
        public Transform[] ropeTo = new Transform[0];

        private Quaternion _oarRest = Quaternion.identity;
        private float _oarAngle;

        private void Awake()
        {
            if (boat == null) boat = GetComponent<BoatController>();
            if (steeringOar != null) _oarRest = steeringOar.localRotation;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            UpdateOar(dt);
            UpdateSpars();
            UpdatePennant(dt);
            SnapRopes();
        }

        private void UpdateOar(float dt)
        {
            if (steeringOar == null) return;
            float tiller = boat != null && boat.Model != null ? boat.Model.Tiller : 0f;
            // Turning to starboard swings the blade's trailing edge to starboard (negative yaw here).
            float target = -tiller * oarMaxAngle;
            _oarAngle = Mathf.Lerp(_oarAngle, target, 1f - Mathf.Exp(-oarResponse * Mathf.Max(0f, dt)));
            steeringOar.localRotation = _oarRest * Quaternion.Euler(0f, _oarAngle, 0f);
        }

        /// <summary>Keeps the spars round while the sail pivot is squashed. Safe to call in the editor.</summary>
        public void UpdateSpars()
        {
            if (sailPivot == null) return;
            float sy = Mathf.Max(0.02f, sailPivot.localScale.y);
            var inv = new Vector3(1f, 1f / sy, 1f);
            if (counterScaled != null)
                foreach (var t in counterScaled)
                    if (t != null) t.localScale = inv;
            if (yardSpar != null)
            {
                var d = new Vector3(0f, yardSlope.x * sy, yardSlope.y);
                if (d.sqrMagnitude > 1e-6f) yardSpar.localRotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
        }

        private void UpdatePennant(float dt)
        {
            if (pennant == null) return;
            Vector3 apparent = Vector3.zero;
            var ws = WindSystem.Instance;
            if (ws != null) apparent = ws.Direction * (ws.strength * 9f);
            if (boat != null && boat.Model != null)
            {
                var v = boat.Model.Velocity;
                apparent -= new Vector3(v.X, 0f, v.Y);
            }
            apparent.y = 0f;
            float strength = Mathf.Clamp01(apparent.magnitude / 9f);
            Vector3 dir = apparent.sqrMagnitude > 1e-4f ? apparent.normalized : -transform.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            var want = Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(Mathf.Lerp(70f, 6f, strength), 0f, 0f);
            pennant.rotation = Quaternion.Slerp(pennant.rotation, want, 1f - Mathf.Exp(-5f * Mathf.Max(0f, dt)));

            if (pennantSegments == null) return;
            int n = pennantSegments.Length;
            float time = Time.time;
            float freq = 5f + 9f * strength;
            for (int k = 0; k < n; k++)
            {
                var s = pennantSegments[k];
                if (s == null) continue;
                float ph = time * freq - k * 1.15f;
                float amp = (6f + 16f * strength) * (0.5f + 0.5f * (n > 1 ? k / (float)(n - 1) : 1f));
                s.localRotation = Quaternion.Euler(0f, Mathf.Sin(ph) * amp, Mathf.Sin(ph * 0.7f + 0.4f) * amp * 0.2f);
            }
        }

        /// <summary>Stretches each running-rigging rope between its anchors. Safe to call in the editor.</summary>
        public void SnapRopes()
        {
            if (ropes == null || ropeFrom == null || ropeTo == null) return;
            int n = Mathf.Min(ropes.Length, Mathf.Min(ropeFrom.Length, ropeTo.Length));
            for (int i = 0; i < n; i++)
            {
                var r = ropes[i];
                var a = ropeFrom[i];
                var b = ropeTo[i];
                if (r == null || a == null || b == null) continue;
                Vector3 d = b.position - a.position;
                float len = d.magnitude;
                r.position = a.position;
                if (len > 1e-4f)
                {
                    Vector3 f = d / len;
                    Vector3 up = Mathf.Abs(Vector3.Dot(f, transform.up)) > 0.98f ? transform.forward : transform.up;
                    r.rotation = Quaternion.LookRotation(f, up);
                }
                float parentScale = r.parent != null ? Mathf.Max(1e-4f, r.parent.lossyScale.z) : 1f;
                r.localScale = new Vector3(1f, 1f, Mathf.Max(0.001f, len / parentScale));
            }
        }
    }
}
