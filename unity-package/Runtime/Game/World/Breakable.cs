using System.Collections.Generic;
using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Locomotion;
using UnityEngine;

namespace GodsRhythm.Game
{
    public enum BreakableKind { Pot, Barrel, Crate }

    /// <summary>
    /// A clay pot, barrel or crate that shatters when Asa strikes it with her staff or rolls into it.
    /// The pieces fly from a shared pool of mesh debris (tinted toon materials, no physics bodies), a
    /// heart may pop out if she is hurt (otherwise sometimes a song shard), and after a while the
    /// object quietly comes back, but only while it is off-screen and Asa is not standing next to it.
    /// The scene builder assigns the visual root, the debris meshes and materials.
    /// </summary>
    public sealed class Breakable : MonoBehaviour, IHittable
    {
        public BreakableKind kind = BreakableKind.Pot;
        [Tooltip("Everything that disappears when it breaks (child of this object).")]
        public Transform visual;
        [Tooltip("Debris shapes; piece i uses debrisMeshes[i % n] and debrisMaterials[i % m].")]
        public Mesh[] debrisMeshes = new Mesh[0];
        public Material[] debrisMaterials = new Material[0];
        [Range(1, 24)] public int debrisCount = 10;
        public float debrisScale = 1f;
        [Tooltip("Height of the object's middle above its base (where the pieces burst from).")]
        public float centreHeight = 0.35f;
        [Tooltip("Rough radius of the object, for the roll check.")]
        public float radius = 0.32f;

        [Header("Rewards")]
        [Range(0f, 1f)] public float heartChance = 0.4f;
        [Range(0f, 1f)] public float shardChance = 0.2f;

        [Header("Respawn")]
        [Tooltip("Seconds before a broken object can come back (0 = never).")]
        public float respawnSeconds = 90f;
        [Tooltip("It only comes back when Asa is at least this far away (and it is off-screen).")]
        public float respawnMinDistance = 10f;

        public bool Broken { get; private set; }

        private Collider[] _colliders = new Collider[0];
        private Bounds _bounds;
        private float _brokenAt;
        private float _nextRespawnCheck;
        private float _popIn = 1f;
        private Vector3 _visualScale = Vector3.one;
        private static readonly Plane[] Planes = new Plane[6];

        private void Awake()
        {
            _colliders = GetComponentsInChildren<Collider>(true);
            if (visual != null) _visualScale = visual.localScale;
            _bounds = new Bounds(transform.position + Vector3.up * centreHeight, Vector3.one * (radius * 2f + 0.4f));
            foreach (var c in _colliders)
                if (c != null && c.enabled) _bounds.Encapsulate(c.bounds);
            _bounds.Expand(0.5f);
        }

        // ------------------------------------------------------------ hits

        public bool TakeHit(int damage, Vector3 from, SwingInfo swing, out bool killed)
        {
            killed = false;
            if (Broken) return false;
            Shatter(from);
            return true;
        }

        private void Update()
        {
            TickDebris();
            if (Broken)
            {
                TryRespawn();
                return;
            }

            if (_popIn < 1f && visual != null)
            {
                _popIn = Mathf.MoveTowards(_popIn, 1f, Time.deltaTime * 4f);
                float s = 1f + Mathf.Sin(_popIn * Mathf.PI) * 0.12f;
                visual.localScale = _visualScale * Mathf.Lerp(0.6f, 1f, _popIn) * s;
            }

            // Rolling into it smashes it too.
            var pc = PlayerController.Instance;
            if (pc == null || pc.IsOnBoat || pc.Motor == null || pc.Motor.State != MoveState.Roll) return;
            Vector3 d = pc.transform.position - transform.position;
            if (d.y < -1.2f || d.y > 1.4f) return;
            d.y = 0f;
            float reach = radius + 0.95f;
            if (d.sqrMagnitude < reach * reach)
            {
                Shatter(pc.transform.position);
                ThirdPersonCamera.Instance?.Shake(0.06f);
            }
        }

        /// <summary>Breaks it now: pieces, dust, sound and maybe a reward.</summary>
        public void Shatter(Vector3 from)
        {
            if (Broken) return;
            Broken = true;
            _brokenAt = Time.time;
            _nextRespawnCheck = Time.time + respawnSeconds;
            Vector3 centre = transform.position + Vector3.up * centreHeight;

            if (visual != null) visual.gameObject.SetActive(false);
            foreach (var c in _colliders) if (c != null) c.enabled = false;

            EmitDebris(centre, from, transform.position.y);
            GameFX.Dust(transform.position + Vector3.up * 0.05f, kind == BreakableKind.Pot ? 6 : 8, 0.34f, 1.3f);

            switch (kind)
            {
                case BreakableKind.Pot:
                    GameAudio.Play(GameAudio.Sfx.Bonk, centre, 0.85f, Random.Range(1.6f, 1.9f));
                    GameAudio.Play(GameAudio.Sfx.Land, centre, 0.6f, 1.7f);
                    break;
                default:
                    GameAudio.Play(GameAudio.Sfx.FootstepWood, centre, 1f, Random.Range(0.55f, 0.65f));
                    GameAudio.Play(GameAudio.Sfx.Bonk, centre, 0.55f, Random.Range(0.85f, 0.95f));
                    break;
            }

            Pickup.DropReward(centre, heartChance, shardChance);
        }

        // ------------------------------------------------------------ respawn

        private void TryRespawn()
        {
            if (respawnSeconds <= 0f || Time.time < _nextRespawnCheck) return;
            _nextRespawnCheck = Time.time + 1f;

            var pc = PlayerController.Instance;
            if (pc != null)
            {
                Vector3 d = pc.transform.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude < respawnMinDistance * respawnMinDistance) return;
            }
            var cam = Camera.main;
            if (cam != null)
            {
                GeometryUtility.CalculateFrustumPlanes(cam, Planes);
                if (GeometryUtility.TestPlanesAABB(Planes, _bounds)) return;
            }
            Restore();
        }

        /// <summary>Puts it back (whole) immediately.</summary>
        public void Restore()
        {
            Broken = false;
            if (visual != null)
            {
                visual.gameObject.SetActive(true);
                visual.localScale = _visualScale * 0.6f;
            }
            _popIn = 0f;
            foreach (var c in _colliders) if (c != null) c.enabled = true;
        }

        // ------------------------------------------------------------ debris (shared pool)

        private sealed class Piece
        {
            public Transform T;
            public MeshFilter F;
            public MeshRenderer R;
            public Vector3 Vel, Axis;
            public float Spin, Age, Life, Floor, Scale;
            public bool Live;
        }

        private const int MaxPieces = 96;
        private static readonly List<Piece> Pool = new List<Piece>();
        private static Transform _poolRoot;
        private static int _tickFrame = -1;

        private void EmitDebris(Vector3 centre, Vector3 from, float groundY)
        {
            if (debrisMeshes == null || debrisMeshes.Length == 0 || debrisMaterials == null || debrisMaterials.Length == 0) return;
            Vector3 away = centre - from;
            away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.zero;
            for (int i = 0; i < debrisCount; i++)
            {
                var mesh = debrisMeshes[i % debrisMeshes.Length];
                var mat = debrisMaterials[i % debrisMaterials.Length];
                if (mesh == null || mat == null) continue;
                var p = TakePiece();
                if (p == null) return;
                float a = (i + Random.value * 0.6f) / debrisCount * Mathf.PI * 2f;
                var outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                p.F.sharedMesh = mesh;
                p.R.sharedMaterial = mat;
                p.T.position = centre + outDir * radius * 0.5f + Vector3.up * Random.Range(-0.2f, 0.25f);
                p.T.rotation = Random.rotationUniform;
                p.Vel = outDir * Random.Range(1.4f, 3.4f) + away * Random.Range(1f, 2.4f) + Vector3.up * Random.Range(2.4f, 5f);
                p.Axis = Random.onUnitSphere;
                p.Spin = Random.Range(360f, 900f);
                p.Age = 0f;
                p.Life = Random.Range(1.5f, 2.3f);
                p.Floor = groundY + 0.03f;
                p.Scale = debrisScale * Random.Range(0.75f, 1.25f);
                p.T.localScale = Vector3.one * p.Scale;
                p.Live = true;
                p.T.gameObject.SetActive(true);
            }
        }

        private static Piece TakePiece()
        {
            if (_poolRoot == null)
            {
                // First use, or the scene was reloaded and the old pool went with it.
                Pool.Clear();
                _poolRoot = new GameObject("Breakable Debris").transform;
            }
            Piece oldest = null;
            float oldestU = -1f;
            for (int i = 0; i < Pool.Count; i++)
            {
                var p = Pool[i];
                if (p.T == null) continue;
                if (!p.Live) return p;
                float u = p.Age / Mathf.Max(0.01f, p.Life);
                if (u > oldestU) { oldestU = u; oldest = p; }
            }
            if (Pool.Count < MaxPieces)
            {
                var go = new GameObject("Debris");
                go.transform.SetParent(_poolRoot, false);
                var piece = new Piece
                {
                    T = go.transform,
                    F = go.AddComponent<MeshFilter>(),
                    R = go.AddComponent<MeshRenderer>(),
                };
                piece.R.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                piece.R.receiveShadows = false;
                go.SetActive(false);
                Pool.Add(piece);
                return piece;
            }
            return oldest;
        }

        /// <summary>Moves every live piece once per frame (whichever breakable updates first does it).</summary>
        private static void TickDebris()
        {
            if (_tickFrame == Time.frameCount) return;
            _tickFrame = Time.frameCount;
            if (_poolRoot == null) return;
            float dt = Time.deltaTime;
            for (int i = 0; i < Pool.Count; i++)
            {
                var p = Pool[i];
                if (!p.Live || p.T == null) continue;
                p.Age += dt;
                if (p.Age >= p.Life)
                {
                    p.Live = false;
                    p.T.gameObject.SetActive(false);
                    continue;
                }
                p.Vel.y -= 16f * dt;
                Vector3 pos = p.T.position + p.Vel * dt;
                if (pos.y < p.Floor && p.Vel.y < 0f)
                {
                    pos.y = p.Floor;
                    p.Vel.y = -p.Vel.y * 0.3f;
                    if (p.Vel.y < 0.7f) p.Vel.y = 0f;
                    p.Vel.x *= 0.55f;
                    p.Vel.z *= 0.55f;
                    p.Spin *= 0.55f;
                }
                p.T.position = pos;
                p.T.rotation = Quaternion.AngleAxis(p.Spin * dt, p.Axis) * p.T.rotation;
                float fade = Mathf.Clamp01((p.Life - p.Age) / 0.35f);
                p.T.localScale = Vector3.one * (p.Scale * fade);
            }
        }
    }
}
