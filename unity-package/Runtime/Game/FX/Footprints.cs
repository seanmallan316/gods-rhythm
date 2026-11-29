using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Asa leaves small footprints in the beach sand. Polls the player (no hook in PlayerVisual needed):
    /// every stride travelled on sand drops a print under the stepping foot, alternating left and right,
    /// lying on the ground's slope. All prints live in one pooled world-space quad mesh whose vertex alpha
    /// fades them out over about twelve seconds; a wave washing over a print smooths it away sooner.
    /// </summary>
    public sealed class Footprints : MonoBehaviour
    {
        [Tooltip("Transparent material that multiplies by vertex colour (URP Particles/Unlit, alpha blended). The print shape is generated at runtime.")]
        public Material material;
        public int maxPrints = 80;
        [Tooltip("Seconds before a print has gone.")]
        public float life = 12f;
        [Tooltip("Metres travelled between footfalls.")]
        public float stride = 0.62f;
        [Tooltip("Sideways distance of each foot from the centre line.")]
        public float footSpacing = 0.11f;
        [Tooltip("Print width and length (m).")]
        public Vector2 printSize = new Vector2(0.15f, 0.26f);
        public Color tint = new Color(0.40f, 0.29f, 0.17f, 0.55f);
        [Tooltip("How far above the island's beach height still counts as sand.")]
        public float sandMargin = 0.25f;
        public LayerMask groundMask = ~0;

        private Mesh _mesh;
        private GameObject _meshGo;
        private Material _instance;
        private Vector3[] _v;
        private Color[] _c;
        private Vector2[] _uv;
        private Vector3[] _centre;
        private float[] _born;
        private int _next;
        private float _distance;
        private Vector3 _lastPos;
        private bool _tracking;
        private bool _leftFoot;
        private Collider _lastCollider;
        private IslandGenerator _lastIsland;

        private void Awake()
        {
            maxPrints = Mathf.Clamp(maxPrints, 4, 4000);
            _meshGo = new GameObject("Footprints (FX)");
            _meshGo.transform.position = Vector3.zero;
            var mf = _meshGo.AddComponent<MeshFilter>();
            var mr = _meshGo.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (material != null)
            {
                _instance = new Material(material) { name = "Footprints" };
                var tex = PrintTexture(32, 64);
                if (_instance.HasProperty("_BaseMap")) _instance.SetTexture("_BaseMap", tex);
                _instance.mainTexture = tex;
                mr.sharedMaterial = _instance;
            }
            else mr.enabled = false;

            int n = maxPrints;
            _v = new Vector3[n * 4];
            _c = new Color[n * 4];
            _centre = new Vector3[n];
            _born = new float[n];
            _uv = new Vector2[n * 4];
            var uv = _uv;
            var normals = new Vector3[n * 4];
            var tris = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                _born[i] = -1000f;
                int v = i * 4;
                uv[v] = new Vector2(0f, 0f); uv[v + 1] = new Vector2(1f, 0f); uv[v + 2] = new Vector2(1f, 1f); uv[v + 3] = new Vector2(0f, 1f);
                for (int k = 0; k < 4; k++) normals[v + k] = Vector3.up;
                // Corners go back-left, back-right, front-right, front-left: clockwise seen from above.
                int t = i * 6;
                tris[t] = v; tris[t + 1] = v + 3; tris[t + 2] = v + 2;
                tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 1;
            }
            _mesh = new Mesh { name = "Footprints" };
            _mesh.MarkDynamic();
            _mesh.vertices = _v;
            _mesh.normals = normals;
            _mesh.uv = uv;
            _mesh.colors = _c;
            _mesh.triangles = tris;
            // The prints can be anywhere in the world (the Frostcrown Isles lie over 1 km north): a big fixed
            // bound saves recalculating it.
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(6000f, 800f, 6000f));
            mf.sharedMesh = _mesh;
        }

        private void OnDestroy()
        {
            if (_meshGo != null) Destroy(_meshGo);
            if (_mesh != null) Destroy(_mesh);
            if (_instance != null) Destroy(_instance);
        }

        private void LateUpdate()
        {
            if (_mesh == null) return;
            TrackPlayer();
            Fade();
        }

        private void TrackPlayer()
        {
            var player = PlayerController.Instance;
            bool eligible = player != null && !player.IsOnBoat && !player.IsClimbing && player.IsOnGround;
            if (!eligible) { _tracking = false; return; }
            Vector3 p = player.transform.position;
            if (!_tracking) { _tracking = true; _lastPos = p; _distance = stride * 0.5f; return; }
            Vector3 d = p - _lastPos; d.y = 0f;
            _lastPos = p;
            float step = d.magnitude;
            if (step > 3f) { _distance = 0f; return; } // teleported / respawned
            _distance += step;
            if (_distance < stride || step < 1e-4f) return;
            _distance = 0f;

            Vector3 fwd = new Vector3(player.Velocity.x, 0f, player.Velocity.z);
            if (fwd.sqrMagnitude < 0.01f) fwd = d;
            fwd.Normalize();
            _leftFoot = !_leftFoot;
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 foot = p + right * (_leftFoot ? -footSpacing : footSpacing);
            TryStamp(foot, fwd, _leftFoot);
        }

        private void TryStamp(Vector3 foot, Vector3 fwd, bool left)
        {
            if (!Physics.Raycast(foot + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 1.6f, groundMask, QueryTriggerInteraction.Ignore)) return;
            if (hit.normal.y < 0.75f) return; // too steep: rock, not a beach
            if (!IsSand(hit)) return;
            var ocean = OceanSystem.Instance;
            if (ocean != null && ocean.HeightAt(hit.point) > hit.point.y - 0.01f) return; // under the water's edge
            Stamp(hit.point, hit.normal, fwd, left);
        }

        private bool IsSand(RaycastHit hit)
        {
            if (hit.collider != _lastCollider)
            {
                _lastCollider = hit.collider;
                _lastIsland = hit.collider != null ? hit.collider.GetComponent<IslandGenerator>() : null;
            }
            if (_lastIsland == null) return false;
            Vector3 local = _lastIsland.transform.InverseTransformPoint(hit.point);
            return local.y < _lastIsland.beachHeight + sandMargin;
        }

        /// <summary>Places one print (also usable by other effects, e.g. a creature walking the beach).</summary>
        public void Stamp(Vector3 point, Vector3 normal, Vector3 fwd, bool left)
        {
            int i = _next;
            _next = (_next + 1) % _born.Length;
            normal = normal.sqrMagnitude > 1e-4f ? normal.normalized : Vector3.up;
            Vector3 f = Vector3.ProjectOnPlane(fwd, normal);
            if (f.sqrMagnitude < 1e-4f) f = Vector3.ProjectOnPlane(Vector3.forward, normal);
            f.Normalize();
            Vector3 r = Vector3.Cross(normal, f).normalized;
            // A little random twist and toe-out, so the trail looks walked, not stamped.
            float yaw = (left ? -6f : 6f) + Random.Range(-5f, 5f);
            var twist = Quaternion.AngleAxis(yaw, normal);
            f = twist * f; r = twist * r;
            Vector3 c = point + normal * 0.015f;
            float hw = printSize.x * 0.5f, hl = printSize.y * 0.5f;
            // Corners: back-left, back-right, front-right, front-left.
            int v = i * 4;
            _v[v] = c - f * hl - r * hw;
            _v[v + 1] = c - f * hl + r * hw;
            _v[v + 2] = c + f * hl + r * hw;
            _v[v + 3] = c + f * hl - r * hw;
            // The texture is a right foot; the left one mirrors it through the UVs (the winding stays the same).
            float u0 = left ? 1f : 0f, u1 = 1f - u0;
            _uv[v] = new Vector2(u0, 0f); _uv[v + 1] = new Vector2(u1, 0f);
            _uv[v + 2] = new Vector2(u1, 1f); _uv[v + 3] = new Vector2(u0, 1f);
            _centre[i] = c;
            _born[i] = Time.time;
            _mesh.vertices = _v;
            _mesh.uv = _uv;
        }

        private void Fade()
        {
            float now = Time.time;
            var ocean = OceanSystem.Instance;
            int n = _born.Length;
            // One print per frame checks whether a wave has washed over it (keeps the ocean queries cheap).
            int probe = Time.frameCount % n;
            for (int i = 0; i < n; i++)
            {
                float age = now - _born[i];
                float a = 0f;
                if (age < life)
                {
                    if (i == probe && ocean != null && age > 0.5f && ocean.HeightAt(_centre[i]) > _centre[i].y)
                        _born[i] = Mathf.Min(_born[i], now - life * 0.85f);
                    float t = age / life;
                    a = tint.a * Mathf.Clamp01(age / 0.12f) * (t < 0.55f ? 1f : 1f - Mathf.SmoothStep(0.55f, 1f, t));
                }
                var col = new Color(tint.r, tint.g, tint.b, a);
                int v = i * 4;
                _c[v] = col; _c[v + 1] = col; _c[v + 2] = col; _c[v + 3] = col;
            }
            _mesh.colors = _c;
        }

        /// <summary>A rounded boot sole: a broad ball of the foot, a narrower waist and a heel (a right foot; x = 1 is the outside).</summary>
        private static Texture2D PrintTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "FX Footprint", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                    float ball = Ellipse(u, v, 0.47f, 0.68f, 0.40f, 0.27f);
                    float heel = Ellipse(u, v, 0.53f, 0.20f, 0.31f, 0.17f);
                    float waist = Ellipse(u, v, 0.56f, 0.43f, 0.24f, 0.22f);
                    float d = Mathf.Max(ball, Mathf.Max(heel, waist));
                    // Pressed-in middle, with a darker rim where the sand is pushed up.
                    float a = Mathf.SmoothStep(0f, 0.25f, d) * (0.75f + 0.25f * Mathf.SmoothStep(0.5f, 0.1f, d));
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>1 at the centre of the ellipse, 0 at its edge, negative outside.</summary>
        private static float Ellipse(float u, float v, float cx, float cy, float rx, float ry)
        {
            float dx = (u - cx) / rx, dy = (v - cy) / ry;
            return 1f - Mathf.Sqrt(dx * dx + dy * dy);
        }
    }
}
