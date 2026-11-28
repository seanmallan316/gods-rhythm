using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A rotating searchlight on a fortress tower: a real spot light plus a soft, volumetric-looking cone
    /// (nested additive shells that fade along their length). It sweeps back and forth; if Asa stands in the
    /// beam with a clear line from the lamp (not crouched in tall grass, in a barrel or behind cover), it
    /// locks on, turns amber, then red, and he is caught. Duck out of sight and it gives up and resumes
    /// its sweep. Sentries close by hear the alarm and come to look.
    ///
    /// The component sits on the tower root (its colliders never block its own beam). The head turns
    /// in world space; its +Z is the beam axis and its position is the lens.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Searchlight : MonoBehaviour
    {
        private static readonly List<Searchlight> AllLights = new List<Searchlight>();
        public static IReadOnlyList<Searchlight> All => AllLights;
        private static readonly RaycastHit[] Hits = new RaycastHit[24];
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Header("Parts")]
        [Tooltip("Turns to aim the beam; +Z is the beam axis, the position is the lens.")]
        public Transform head;
        public Light spot;
        [Tooltip("The visible beam (child of the head, apex at the lens, along +Z). A mesh is generated if empty.")]
        public MeshFilter coneFilter;
        public Renderer coneRenderer;
        [Tooltip("The lens glow (tinted with the beam).")]
        public Renderer lensGlow;

        [Header("Beam")]
        public float range = 30f;
        [Tooltip("Half the cone angle (degrees).")]
        public float halfAngle = 11f;
        [Tooltip("How far the beam points down while sweeping (degrees).")]
        public float pitch = 28f;
        public float lightIntensity = 9f;

        [Header("Sweep (relative to this transform)")]
        public float sweepCentreYaw = 0f;
        public float sweepAmplitude = 50f;
        [Tooltip("Seconds for one full back-and-forth.")]
        public float sweepPeriod = 10f;
        public float sweepPhase = 0f;
        [Tooltip("The beam also nods up and down a little (degrees) so it covers near and far ground.")]
        public float pitchWobble = 7f;

        [Header("Detection")]
        [Tooltip("Seconds Asa can stay in the beam before he is caught.")]
        public float catchTime = 1.35f;
        [Tooltip("How fast the beam follows Asa once it has him (degrees/second).")]
        public float trackTurnSpeed = 30f;
        [Tooltip("Seconds the beam waits where it lost Asa before sweeping again.")]
        public float lostHoldTime = 1.6f;
        public float exposureDecay = 0.9f;
        [Tooltip("Sentries this close to where the beam found Asa come running to look.")]
        public float alarmRadius = 16f;

        [Header("Colours")]
        public Color sweepColour = new Color(0.82f, 0.88f, 1f);
        public Color trackColour = new Color(1f, 0.72f, 0.32f);
        public Color alarmColour = new Color(1f, 0.28f, 0.22f);
        public Color calmColour = new Color(1f, 0.86f, 0.6f);

        /// <summary>True while the beam is locked onto (or holding where it lost) Asa.</summary>
        public bool Tracking => _tracking;
        /// <summary>0..1 of the way to catching Asa.</summary>
        public float Exposure01 => catchTime > 0f ? Mathf.Clamp01(_exposure / catchTime) : 0f;

        private bool _tracking, _calm;
        private float _exposure, _lostTimer, _time;
        private Vector3 _trackPoint;
        private Quaternion _restRotation;
        private MaterialPropertyBlock _mpb;
        private Color _coneBase = Color.white, _lensBase = Color.white;
        private Color _shown;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (head == null) head = transform;
            _restRotation = head.rotation;
            if (coneFilter != null && coneFilter.sharedMesh == null)
                coneFilter.sharedMesh = BuildConeMesh(range, halfAngle);
            if (coneRenderer == null && coneFilter != null) coneRenderer = coneFilter.GetComponent<Renderer>();
            if (coneRenderer != null && coneRenderer.sharedMaterial != null && coneRenderer.sharedMaterial.HasProperty(ColorId))
                _coneBase = coneRenderer.sharedMaterial.GetColor(ColorId);
            if (lensGlow != null && lensGlow.sharedMaterial != null && lensGlow.sharedMaterial.HasProperty(ColorId))
                _lensBase = lensGlow.sharedMaterial.GetColor(ColorId);
            if (spot != null)
            {
                spot.type = LightType.Spot;
                spot.spotAngle = Mathf.Clamp(halfAngle * 2.3f, 1f, 179f);
                spot.innerSpotAngle = Mathf.Clamp(halfAngle * 1.2f, 0f, spot.spotAngle);
                spot.range = range * 1.15f;
                spot.intensity = lightIntensity;
            }
            _time = sweepPhase * Mathf.Max(0.1f, sweepPeriod);
            head.rotation = SweepRotation();
            _shown = sweepColour;
            ApplyColour(sweepColour, 1f);
        }

        private void OnEnable() { if (!AllLights.Contains(this)) AllLights.Add(this); }
        private void OnDisable() { AllLights.Remove(this); }

        // ------------------------------------------------------------ static API

        /// <summary>Every light drops its lock and resumes sweeping (after a respawn).</summary>
        public static void ResetAll()
        {
            for (int i = 0; i < AllLights.Count; i++)
            {
                var s = AllLights[i];
                if (s == null) continue;
                s._tracking = false;
                s._exposure = 0f;
                s._lostTimer = 0f;
            }
        }

        /// <summary>The stage is won: the lights turn warm, slow right down and stop looking.</summary>
        public static void CalmAll()
        {
            for (int i = 0; i < AllLights.Count; i++)
            {
                var s = AllLights[i];
                if (s == null) continue;
                s._calm = true;
                s._tracking = false;
                s._exposure = 0f;
            }
        }

        /// <summary>
        /// The visible beam: four nested open cones (apex at the origin, along +Z) whose vertex colours fade
        /// towards the end and outward through the shells, so the additive glow reads as a soft volume.
        /// </summary>
        public static Mesh BuildConeMesh(float length, float halfAngleDeg, int sides = 28, int rings = 10)
        {
            float[] frac = { 0.32f, 0.58f, 0.8f, 1f };
            float[] strength = { 0.34f, 0.24f, 0.16f, 0.1f };
            sides = Mathf.Max(6, sides);
            rings = Mathf.Max(2, rings);
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            for (int layer = 0; layer < frac.Length; layer++)
            {
                float tanA = Mathf.Tan(Mathf.Clamp(halfAngleDeg * frac[layer], 0.5f, 80f) * Mathf.Deg2Rad);
                int start = verts.Count;
                for (int r = 0; r <= rings; r++)
                {
                    float t = r / (float)rings;
                    // Ease the rings toward the lens, where the cone changes fastest.
                    float tz = t * t * 0.35f + t * 0.65f;
                    float z = tz * length;
                    float rad = tanA * z;
                    float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tz / 0.05f)) * Mathf.Pow(1f - tz, 1.6f);
                    float c = strength[layer] * fade;
                    for (int s = 0; s <= sides; s++)
                    {
                        float a = s / (float)sides * Mathf.PI * 2f;
                        float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        verts.Add(new Vector3(ca * rad, sa * rad, z));
                        norms.Add(new Vector3(ca, sa, -tanA).normalized);
                        cols.Add(new Color(c, c, c, 1f));
                    }
                }
                int row = sides + 1;
                for (int r = 0; r < rings; r++)
                    for (int s = 0; s < sides; s++)
                    {
                        int i0 = start + r * row + s, i1 = i0 + 1, i2 = i0 + row, i3 = i2 + 1;
                        tris.Add(i0); tris.Add(i2); tris.Add(i1);
                        tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    }
            }
            var mesh = new Mesh { name = "Searchlight Beam" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------ update

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _time += dt * (_calm ? 0.35f : 1f);

            var pc = PlayerController.Instance;
            bool live = !_calm && (FortressStage.Instance == null || FortressStage.Active) && !FortressStage.InGrace && !FortressStage.IsCatching;
            bool seen = live && pc != null && PlayerInBeam(pc, out _trackPoint);

            if (seen)
            {
                if (!_tracking)
                {
                    _tracking = true;
                    GameAudio.Play(GameAudio.Sfx.HuskAlert, head.position, 0.8f, 1.35f);
                    HUD.Caption("[A searchlight hums and locks on]", 1.5f);
                    FortressStage.ReportNoise(_trackPoint, alarmRadius);
                }
                _lostTimer = 0f;
                _exposure += dt;
                if (_exposure >= catchTime)
                {
                    _exposure = catchTime;
                    FortressStage.Catch("Caught in the searchlight!");
                }
            }
            else if (_tracking)
            {
                _lostTimer += dt;
                _exposure = Mathf.Max(0f, _exposure - exposureDecay * dt);
                if (_lostTimer > lostHoldTime || !live) { _tracking = false; _exposure = 0f; }
            }
            else _exposure = Mathf.Max(0f, _exposure - exposureDecay * dt);

            // Aim: follow Asa while tracking, otherwise the sweep.
            Quaternion want;
            float speed;
            if (_tracking)
            {
                Vector3 to = _trackPoint - head.position;
                want = to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to.normalized, Vector3.up) : head.rotation;
                speed = trackTurnSpeed;
            }
            else
            {
                want = SweepRotation();
                speed = 90f;
            }
            head.rotation = Quaternion.RotateTowards(head.rotation, want, speed * dt);

            // Colour: cool sweep, amber when locked, red just before the catch, warm once the stage is won.
            Color target;
            if (_calm) target = calmColour;
            else
            {
                float e = Exposure01;
                target = _tracking ? Color.Lerp(trackColour, alarmColour, Mathf.SmoothStep(0f, 1f, (e - 0.35f) / 0.65f)) : sweepColour;
            }
            _shown = Color.Lerp(_shown, target, 1f - Mathf.Exp(-8f * dt));
            float flicker = _tracking && Exposure01 > 0.6f ? 0.85f + 0.15f * Mathf.Sin(Time.time * 40f) : 1f;
            ApplyColour(_shown, flicker * (_calm ? 0.7f : 1f));
        }

        private Quaternion SweepRotation()
        {
            float period = Mathf.Max(0.5f, sweepPeriod);
            float w = _time / period * Mathf.PI * 2f;
            float yaw = sweepCentreYaw + sweepAmplitude * Mathf.Sin(w);
            float p = pitch + pitchWobble * Mathf.Sin(w * 0.5f + 1.3f);
            if (_calm) p = pitch + 12f;
            return transform.rotation * Quaternion.Euler(p, yaw, 0f);
        }

        private void ApplyColour(Color c, float intensity)
        {
            if (spot != null)
            {
                spot.color = c;
                spot.intensity = lightIntensity * intensity;
            }
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            if (coneRenderer != null)
            {
                coneRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(ColorId, new Color(c.r * _coneBase.r / Mathf.Max(0.01f, sweepColour.r), c.g * _coneBase.g / Mathf.Max(0.01f, sweepColour.g),
                    c.b * _coneBase.b / Mathf.Max(0.01f, sweepColour.b), 1f) * intensity);
                coneRenderer.SetPropertyBlock(_mpb);
            }
            if (lensGlow != null)
            {
                lensGlow.GetPropertyBlock(_mpb);
                _mpb.SetColor(ColorId, Color.Lerp(_lensBase, c, 0.7f) * intensity);
                lensGlow.SetPropertyBlock(_mpb);
            }
        }

        // ------------------------------------------------------------ detection

        private bool PlayerInBeam(PlayerController pc, out Vector3 point)
        {
            Vector3 feet = pc.transform.position;
            point = feet + Vector3.up * 0.6f;
            if (pc.IsOnBoat || HidingSpot.PlayerHidden) return false;
            if (pc.Health != null && pc.Health.IsDead) return false;
            Vector3 apex = head.position;
            Vector3 axis = head.forward;
            float body = pc.IsCrouching ? 0.45f : 0.95f;
            // The chest, then the feet: either one lit (and in clear view of the lamp) counts.
            Vector3 chest = feet + Vector3.up * body;
            Vector3 low = feet + Vector3.up * 0.2f;
            if (InCone(apex, axis, chest) && ClearLine(apex, chest, pc)) { point = chest; return true; }
            if (!pc.IsCrouching && InCone(apex, axis, low) && ClearLine(apex, low, pc)) { point = chest; return true; }
            return false;
        }

        private bool InCone(Vector3 apex, Vector3 axis, Vector3 p)
        {
            Vector3 to = p - apex;
            float d = to.magnitude;
            if (d > range || d < 0.01f) return false;
            return Vector3.Angle(axis, to) <= halfAngle * 1.05f;
        }

        private bool ClearLine(Vector3 from, Vector3 to, PlayerController pc)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.01f) return true;
            int n = Physics.RaycastNonAlloc(from, d / len, Hits, len - 0.05f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                if (c == null) continue;
                if (c.transform.IsChildOf(transform)) continue;       // the tower itself
                if (c.transform.IsChildOf(pc.transform)) continue;    // Asa
                if (c.GetComponentInParent<HushSentry>() != null) continue; // guards don't shade the light
                return false;
            }
            return true;
        }

        private void OnDrawGizmosSelected()
        {
            var h = head != null ? head : transform;
            Gizmos.color = new Color(1f, 0.95f, 0.7f, 0.6f);
            Vector3 end = h.position + h.forward * range;
            Gizmos.DrawLine(h.position, end);
            float r = Mathf.Tan(halfAngle * Mathf.Deg2Rad) * range;
            Gizmos.DrawLine(h.position, end + h.up * r);
            Gizmos.DrawLine(h.position, end - h.up * r);
            Gizmos.DrawLine(h.position, end + h.right * r);
            Gizmos.DrawLine(h.position, end - h.right * r);
        }
    }
}
