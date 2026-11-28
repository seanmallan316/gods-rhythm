using System;
using System.Collections.Generic;
using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Music;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GodsRhythm.Game
{
    public enum FlotsamKind { Barrel, Crate, Driftwood }

    /// <summary>
    /// Barrels, crates and bundles of driftwood bobbing on the open sea. Each piece rides the waves
    /// (<see cref="OceanSystem.HeightAt"/>), tilts with the surface and drifts in a lazy circle around where
    /// it was set down. Sailing into one (or striking it with the staff) bursts it into pieces with a splash
    /// and gives a reward that flies straight to Asa (song shards, sometimes a heart when she is hurt). A
    /// broken piece comes back somewhere else in the ring a few minutes later, outside the keep-out circles
    /// (islands, sea stacks) and never right in front of Asa.
    /// One component on the root manages every piece. Ramming is detected by distance, so pieces need no
    /// collider (the boat's bow raycast would stop on one, even a trigger). If a piece is given a trigger
    /// collider anyway, the sword finds this <see cref="IHittable"/> through GetComponentInParent.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Flotsam : MonoBehaviour, IHittable
    {
        [Serializable]
        public sealed class Piece
        {
            public Transform root;
            [Tooltip("Everything that disappears when it breaks (child of root).")]
            public Transform visual;
            public FlotsamKind kind = FlotsamKind.Barrel;
            [Tooltip("Rough radius (metres) for the boat collision check.")]
            public float radius = 0.7f;
            [Tooltip("Height of the root relative to the water surface (negative = sits lower).")]
            public float floatOffset = -0.1f;
            [Tooltip("How far it drifts around its anchor (metres).")]
            public float driftRadius = 1.2f;

            [NonSerialized] public bool Broken;
            [NonSerialized] public float RespawnAt;
            [NonSerialized] public Vector3 Anchor;
            [NonSerialized] public float Phase, DriftSpeed, Yaw, YawSpeed, HeaveVel, PopIn = 1f;
            [NonSerialized] public Quaternion Tilt = Quaternion.identity;
            [NonSerialized] public Vector3 VisualScale = Vector3.one;
            [NonSerialized] public Collider[] Colliders;
        }

        [Serializable]
        public struct KeepOut
        {
            public Vector2 centre;
            public float radius;
            public KeepOut(Vector2 c, float r) { centre = c; radius = r; }
        }

        public List<Piece> pieces = new List<Piece>();

        [Header("Where flotsam spawns")]
        [Tooltip("Flotsam spawns in a ring around this point (world XZ).")]
        public Vector2 centre = Vector2.zero;
        public float ringMin = 95f, ringMax = 330f;
        public KeepOut[] keepOut = new KeepOut[0];
        [Tooltip("Pieces keep at least this far apart.")]
        public float minSpacing = 25f;
        [Tooltip("Seconds before a broken piece comes back (random in this range).")]
        public Vector2 respawnDelay = new Vector2(150f, 240f);
        [Tooltip("A piece never comes back closer than this to Asa.")]
        public float respawnAwayFromPlayer = 70f;

        [Header("Reward")]
        [Range(0f, 1f)] public float heartChanceWhenHurt = 0.4f;

        [Header("Debris")]
        public Mesh[] debrisMeshes = new Mesh[0];
        public Material[] debrisMaterials = new Material[0];
        [Range(1, 16)] public int debrisCount = 9;

        public static Flotsam Instance { get; private set; }

        private sealed class Debris
        {
            public Transform T;
            public Vector3 Vel, Spin, Scale;
            public float Age, Life;
            public bool Wet;
        }
        private readonly List<Debris> _debris = new List<Debris>();

        // ------------------------------------------------------------ setup

        private void Awake()
        {
            Instance = this;
            foreach (var p in pieces)
            {
                if (p == null || p.root == null) continue;
                p.Anchor = new Vector3(p.root.position.x, 0f, p.root.position.z);
                p.Colliders = p.root.GetComponentsInChildren<Collider>(true);
                if (p.visual != null) p.VisualScale = p.visual.localScale;
                p.Phase = Random.value * 100f;
                p.DriftSpeed = Random.Range(0.025f, 0.06f) * (Random.value < 0.5f ? -1f : 1f);
                p.Yaw = p.root.eulerAngles.y;
                p.YawSpeed = Random.Range(-6f, 6f);
                p.Tilt = Quaternion.identity;
                p.PopIn = 1f;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------ per frame

        private void Update()
        {
            float dt = Time.deltaTime;
            SeaLoot.Tick();
            if (dt <= 0f) return;

            var pc = PlayerController.Instance;
            var boat = pc != null && pc.IsOnBoat ? WorldQuery.OccupiedBoat() : null;
            var ocean = OceanSystem.Instance;
            var cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
            float t = Time.time;

            for (int i = 0; i < pieces.Count; i++)
            {
                var p = pieces[i];
                if (p == null || p.root == null) continue;
                if (p.Broken)
                {
                    if (t >= p.RespawnAt) Place(p, PickSpot(p, true));
                    continue;
                }
                Animate(p, ocean, camPos, cam != null, t, dt);
                if (boat != null) CheckBoat(p, boat);
            }

            TickDebris(dt, ocean);
        }

        private static Vector3 DriftPoint(Piece p, float t)
        {
            float a = p.Phase + t * p.DriftSpeed;
            return p.Anchor + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * p.driftRadius;
        }

        private static void Animate(Piece p, OceanSystem ocean, Vector3 camPos, bool hasCam, float t, float dt)
        {
            var tr = p.root;
            Vector3 pos = DriftPoint(p, t);
            float water = ocean != null ? ocean.HeightAt(pos) : 0f;
            float want = water + p.floatOffset;
            bool near = !hasCam || (camPos - tr.position).sqrMagnitude < 320f * 320f;
            if (!near)
            {
                // Too far to see the bobbing: just keep it on the surface.
                pos.y = want;
                tr.position = pos;
                if (p.PopIn < 1f && p.visual != null) { p.PopIn = 1f; p.visual.localScale = p.VisualScale; }
                return;
            }

            // A soft spring, so it lags the swell a touch like something with weight.
            float accel = (want - tr.position.y) * 40f - p.HeaveVel * 9f;
            p.HeaveVel += accel * dt;
            pos.y = tr.position.y + p.HeaveVel * dt;
            if (Mathf.Abs(pos.y - want) > 1.5f) { pos.y = want; p.HeaveVel = 0f; }

            // Tilt with the surface (a little exaggerated so it reads from the boat).
            Vector3 n = ocean != null ? ocean.NormalAt(pos) : Vector3.up;
            if (n.sqrMagnitude < 1e-4f) n = Vector3.up;
            n = Vector3.SlerpUnclamped(Vector3.up, n.normalized, 1.6f);
            var tilt = Quaternion.FromToRotation(Vector3.up, n);
            p.Tilt = Quaternion.Slerp(p.Tilt, tilt, 1f - Mathf.Exp(-3.5f * dt));
            p.Yaw += p.YawSpeed * dt;
            tr.SetPositionAndRotation(pos, p.Tilt * Quaternion.Euler(0f, p.Yaw, 0f));

            if (p.PopIn < 1f && p.visual != null)
            {
                p.PopIn = Mathf.MoveTowards(p.PopIn, 1f, dt * 1.5f);
                float e = 1f - (1f - p.PopIn) * (1f - p.PopIn);
                p.visual.localScale = p.VisualScale * e;
            }
        }

        private void CheckBoat(Piece p, BoatController boat)
        {
            Vector3 pos = p.root.position;
            Vector3 bp = boat.transform.position;
            Vector3 fwd = boat.transform.forward; fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            float reach = p.radius + boat.halfWidth + 0.35f;
            if (FlatDist(pos, bp) < reach + 0.4f || FlatDist(pos, bp + fwd * boat.halfLength * 0.85f) < reach ||
                FlatDist(pos, bp - fwd * boat.halfLength * 0.6f) < reach)
            {
                float speed = boat.Model != null ? boat.Model.Speed : 0f;
                Break(p, bp - fwd * 1.5f, Mathf.Clamp01(speed / 10f));
            }
        }

        private static float FlatDist(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // ------------------------------------------------------------ breaking

        /// <summary>The staff struck one of the pieces: break the one nearest the swing.</summary>
        public bool TakeHit(int damage, Vector3 from, SwingInfo swing, out bool killed)
        {
            killed = false;
            Piece best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < pieces.Count; i++)
            {
                var p = pieces[i];
                if (p == null || p.root == null || p.Broken) continue;
                float d = FlatDist(p.root.position, from);
                if (d < p.radius + 2.8f && d < bestD) { bestD = d; best = p; }
            }
            if (best == null) return false;
            Break(best, from, 0.5f);
            return true;
        }

        /// <summary>Bursts a piece: debris, a splash, the reward, and a respawn later.</summary>
        public void Break(Piece p, Vector3 from, float force)
        {
            if (p == null || p.Broken || p.root == null) return;
            p.Broken = true;
            p.RespawnAt = Time.time + Random.Range(respawnDelay.x, Mathf.Max(respawnDelay.x, respawnDelay.y));
            Vector3 at = p.root.position + Vector3.up * 0.25f;
            var ocean = OceanSystem.Instance;
            Vector3 waterAt = new Vector3(at.x, ocean != null ? ocean.HeightAt(at) : 0f, at.z);

            if (p.visual != null) p.visual.gameObject.SetActive(false);
            if (p.Colliders != null) foreach (var c in p.Colliders) if (c != null) c.enabled = false;

            // A crack of wood and a big splash.
            var wood = new Color(0.86f, 0.66f, 0.42f);
            var foam = new Color(0.82f, 0.94f, 1f);
            GameAudio.Play(GameAudio.Sfx.Splash, at, 1f, Random.Range(0.95f, 1.15f));
            GameAudio.Play(GameAudio.Sfx.Bonk, at, 0.7f, p.kind == FlotsamKind.Crate ? 0.85f : 0.7f);
            GameAudio.Play(GameAudio.Sfx.FootstepWood, at, 0.9f, 0.55f);
            GameFX.Sparks(at, from, wood, 14, 5f + 3f * force);
            GameFX.Sparks(waterAt + Vector3.up * 0.2f, waterAt - Vector3.up, foam, 22, 6.5f);
            GameFX.Ring(waterAt, foam, 4.5f, 36, 0.32f);
            GameFX.Notes(waterAt, foam, 8);
            ThirdPersonCamera.Instance?.Shake(0.06f + 0.05f * force);

            SpawnDebris(at, from, p.kind, force);
            GiveReward(at, p.kind);
        }

        /// <summary>Puts a piece (back) on the water at a new spot, with a little pop-in.</summary>
        private void Place(Piece p, Vector3 at)
        {
            p.Anchor = new Vector3(at.x, 0f, at.z);
            p.Broken = false;
            p.HeaveVel = 0f;
            p.PopIn = 0f;
            if (p.visual != null) { p.visual.gameObject.SetActive(true); p.visual.localScale = Vector3.zero; }
            if (p.Colliders != null) foreach (var c in p.Colliders) if (c != null) c.enabled = true;
            Vector3 pos = DriftPoint(p, Time.time);
            var ocean = OceanSystem.Instance;
            pos.y = (ocean != null ? ocean.HeightAt(pos) : 0f) + p.floatOffset;
            p.root.position = pos;
        }

        // ------------------------------------------------------------ placement

        /// <summary>True if a world point is a fair place for flotsam (in the ring, outside every keep-out, spaced out).</summary>
        public bool IsValidSpot(Vector3 at, Piece ignore)
        {
            Vector2 q = new Vector2(at.x, at.z);
            float d = (q - centre).magnitude;
            if (d < ringMin || d > ringMax) return false;
            if (keepOut != null)
                for (int i = 0; i < keepOut.Length; i++)
                    if ((q - keepOut[i].centre).sqrMagnitude < keepOut[i].radius * keepOut[i].radius) return false;
            float s2 = minSpacing * minSpacing;
            for (int i = 0; i < pieces.Count; i++)
            {
                var o = pieces[i];
                if (o == null || o == ignore || o.Broken || o.root == null) continue;
                Vector3 a = o.Anchor;
                if ((new Vector2(a.x, a.z) - q).sqrMagnitude < s2) return false;
            }
            return true;
        }

        private Vector3 PickSpot(Piece p, bool awayFromPlayer)
        {
            var pc = PlayerController.Instance;
            Vector3 player = pc != null ? pc.transform.position : new Vector3(99999f, 0f, 99999f);
            Vector3 fallback = p.Anchor;
            for (int tries = 0; tries < 80; tries++)
            {
                float a = Random.value * Mathf.PI * 2f;
                float r = Mathf.Sqrt(Mathf.Lerp(ringMin * ringMin, ringMax * ringMax, Random.value));
                var at = new Vector3(centre.x + Mathf.Cos(a) * r, 0f, centre.y + Mathf.Sin(a) * r);
                if (!IsValidSpot(at, p)) continue;
                if (awayFromPlayer)
                {
                    float dx = at.x - player.x, dz = at.z - player.z;
                    if (dx * dx + dz * dz < respawnAwayFromPlayer * respawnAwayFromPlayer) continue;
                }
                return at;
            }
            return fallback;
        }

        // ------------------------------------------------------------ reward

        private void GiveReward(Vector3 at, FlotsamKind kind)
        {
            if (Pickup.IsPlayerHurt() && Random.value < heartChanceWhenHurt)
            {
                SeaLoot.Give(at, PickupKind.Heart, 1);
                return;
            }
            int shards;
            switch (kind)
            {
                case FlotsamKind.Barrel: shards = Random.Range(1, 4); break; // 1-3
                case FlotsamKind.Crate: shards = Random.Range(2, 4); break;  // 2-3
                default: shards = Random.Range(1, 3); break;                 // 1-2
            }
            SeaLoot.Give(at, PickupKind.SongShard, shards);
        }

        // ------------------------------------------------------------ debris

        private void SpawnDebris(Vector3 at, Vector3 from, FlotsamKind kind, float force)
        {
            if (debrisMeshes == null || debrisMeshes.Length == 0) return;
            Vector3 away = at - from; away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
            int n = kind == FlotsamKind.Driftwood ? Mathf.Max(4, debrisCount - 3) : debrisCount;
            for (int i = 0; i < n; i++)
            {
                var d = GetDebris(i);
                if (d == null) return;
                d.T.position = at + Random.insideUnitSphere * 0.3f;
                d.T.rotation = Random.rotation;
                float s = Random.Range(0.8f, 1.35f) * (kind == FlotsamKind.Driftwood ? 1.4f : 1f);
                d.Scale = Vector3.one * s;
                d.T.localScale = d.Scale;
                d.Vel = away * (1.5f + 3f * force) + Random.insideUnitSphere * 2.6f + Vector3.up * Random.Range(3.5f, 6.5f);
                d.Spin = Random.insideUnitSphere * 720f;
                d.Age = 0f;
                d.Life = Random.Range(2.2f, 3.4f);
                d.Wet = false;
                d.T.gameObject.SetActive(true);
            }
        }

        private Debris GetDebris(int i)
        {
            foreach (var d in _debris) if (d.T != null && !d.T.gameObject.activeSelf) return d;
            if (_debris.Count >= 48) return null;
            var go = new GameObject("Flotsam Debris");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = debrisMeshes[i % debrisMeshes.Length];
            var mr = go.AddComponent<MeshRenderer>();
            if (debrisMaterials != null && debrisMaterials.Length > 0) mr.sharedMaterial = debrisMaterials[i % debrisMaterials.Length];
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var dd = new Debris { T = go.transform };
            _debris.Add(dd);
            return dd;
        }

        private void TickDebris(float dt, OceanSystem ocean)
        {
            for (int i = 0; i < _debris.Count; i++)
            {
                var d = _debris[i];
                if (d.T == null || !d.T.gameObject.activeSelf) continue;
                d.Age += dt;
                Vector3 p = d.T.position;
                float water = ocean != null ? ocean.HeightAt(p) : 0f;
                if (p.y > water)
                {
                    d.Vel.y -= 14f * dt;
                }
                else
                {
                    // In the water: a plop, a moment afloat, then it sinks away.
                    if (!d.Wet)
                    {
                        d.Wet = true;
                        d.Vel *= 0.25f;
                        GameFX.Notes(new Vector3(p.x, water, p.z), new Color(0.85f, 0.95f, 1f), 1);
                    }
                    float damp = 1f - Mathf.Min(1f, 2f * dt);
                    d.Vel.x *= damp;
                    d.Vel.z *= damp;
                    float wantVy = d.Age > d.Life - 1f ? -0.8f : (water - 0.05f - p.y) * 3f;
                    d.Vel.y = Mathf.Lerp(d.Vel.y, wantVy, 1f - Mathf.Exp(-4f * dt));
                    d.Spin *= 1f - Mathf.Min(1f, 3f * dt);
                }
                d.T.position = p + d.Vel * dt;
                d.T.Rotate(d.Spin * dt, Space.World);
                float fade = Mathf.Clamp01((d.Life - d.Age) / 0.6f);
                d.T.localScale = d.Scale * fade;
                if (d.Age >= d.Life) d.T.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// Rewards found at sea. Normal <see cref="Pickup"/>s can't be collected from the boat, so these fly
    /// straight to Asa in a little arc and are granted when they reach her. Ticked once per frame by
    /// <see cref="Flotsam"/> and <see cref="SunkenTreasure"/> (whichever runs first).
    /// </summary>
    public static class SeaLoot
    {
        private sealed class Flyer
        {
            public GameObject Go;
            public Transform Model;
            public Vector3 ModelScale, Vel;
            public PickupKind Kind;
            public float Age, Delay, Speed, NextSparkle;
            public Color Sparkle;
        }

        private static readonly List<Flyer> Flying = new List<Flyer>();
        private static int _tickedFrame = -1;

        /// <summary>Sends count rewards flying from a point to Asa (each granted on arrival).</summary>
        public static void Give(Vector3 from, PickupKind kind, int count)
        {
            for (int i = 0; i < count; i++) Launch(from, kind, i * 0.14f);
        }

        /// <summary>Grants one reward right now, with the same sounds and sparkles as a picked-up <see cref="Pickup"/>.</summary>
        public static void Grant(PickupKind kind, Vector3 at)
        {
            var pc = PlayerController.Instance;
            var s = PickupSettings.Instance;
            if (kind == PickupKind.Heart)
            {
                if (pc != null && pc.Health != null) pc.Health.Heal(Health.QuartersPerHeart);
                var col = s != null ? s.heartSparkle : new Color(1f, 0.45f, 0.5f);
                GameAudio.PlayNote(Base.C, 0.75f);
                GameAudio.Play(GameAudio.Sfx.Beat, Vector3.zero, 0.5f, 1.6f);
                GameFX.Notes(at, col, 12);
                HUD.ShowMessage("A heart!", 1.4f);
            }
            else
            {
                Pickup.SetShards(Pickup.Shards + 1);
                var col = s != null ? s.shardSparkle : new Color(0.55f, 0.9f, 1f);
                var bases = Bases.All;
                GameAudio.PlayNote(bases[Random.Range(0, bases.Length)], 0.6f);
                GameAudio.PlayNote(Base.G, 0.45f);
                GameFX.Notes(at, col, 12);
                HUD.ShowMessage($"Song shard  x{Pickup.Shards}", 1.6f);
            }
        }

        private static void Launch(Vector3 from, PickupKind kind, float delay)
        {
            var s = PickupSettings.Instance;
            bool heart = kind == PickupKind.Heart;
            var go = new GameObject(heart ? "Sea Loot Heart" : "Sea Loot Shard");
            go.transform.position = from;
            var f = new Flyer { Go = go, Kind = kind, Delay = delay };
            f.Sparkle = s != null ? (heart ? s.heartSparkle : s.shardSparkle) : (heart ? new Color(1f, 0.45f, 0.5f) : new Color(0.55f, 0.9f, 1f));

            var model = new GameObject("Model").transform;
            model.SetParent(go.transform, false);
            Mesh mesh = s != null ? (heart ? s.heartMesh : s.shardMesh) : null;
            Material mat = s != null ? (heart ? s.heartMaterial : s.shardMaterial) : null;
            float scale = s != null ? (heart ? s.heartScale : s.shardScale) : 0.22f;
            if (mesh != null && mat != null)
            {
                model.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = model.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            else
            {
                var prim = GameObject.CreatePrimitive(heart ? PrimitiveType.Sphere : PrimitiveType.Cube);
                var col = prim.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.Destroy(col);
                prim.transform.SetParent(model, false);
                prim.transform.localScale = Vector3.one * 1.8f;
                prim.GetComponent<Renderer>().material.color = heart ? new Color(0.95f, 0.25f, 0.32f) : new Color(0.5f, 0.85f, 1f);
            }
            model.localScale = Vector3.one * scale;
            f.Model = model;
            f.ModelScale = model.localScale;
            if (delay > 0f) model.gameObject.SetActive(false);

            float a = Random.value * Mathf.PI * 2f;
            f.Vel = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(0.6f, 1.6f) + Vector3.up * Random.Range(5f, 6.5f);
            Flying.Add(f);
        }

        /// <summary>Moves every flying reward. Safe to call from several places: runs once per frame.</summary>
        public static void Tick()
        {
            if (_tickedFrame == Time.frameCount) return;
            _tickedFrame = Time.frameCount;
            if (Flying.Count == 0) return;
            float dt = Time.deltaTime;
            var pc = PlayerController.Instance;
            for (int i = Flying.Count - 1; i >= 0; i--)
            {
                var f = Flying[i];
                if (f.Go == null) { Flying.RemoveAt(i); continue; }
                if (f.Delay > 0f)
                {
                    f.Delay -= dt;
                    if (f.Delay <= 0f && f.Model != null) f.Model.gameObject.SetActive(true);
                    continue;
                }
                f.Age += dt;
                Vector3 pos = f.Go.transform.position;
                if (pc == null || f.Age > 6f)
                {
                    // Nobody to fly to (or it got lost): grant anyway so nothing is lost.
                    Grant(f.Kind, pos);
                    Finish(i);
                    continue;
                }
                Vector3 target = pc.transform.position + Vector3.up * 0.9f;
                if (f.Age < 0.45f)
                {
                    // Pop up out of the splash.
                    f.Vel.y -= 12f * dt;
                    pos += f.Vel * dt;
                    f.Speed = Mathf.Max(4f, f.Vel.magnitude);
                }
                else
                {
                    f.Speed += 30f * dt;
                    pos = Vector3.MoveTowards(pos, target, f.Speed * dt);
                    if (Vector3.Distance(pos, target) < 0.4f)
                    {
                        Grant(f.Kind, target);
                        GameFX.Ring(pc.transform.position + Vector3.up * 0.2f, f.Sparkle, 2.5f, 18, 0.3f);
                        Finish(i);
                        continue;
                    }
                }
                f.Go.transform.position = pos;
                if (f.Model != null)
                {
                    f.Model.localRotation = Quaternion.Euler(0f, f.Age * 600f, 0f);
                    f.Model.localScale = f.ModelScale * Mathf.Min(1f, 0.4f + f.Age * 3f);
                }
                f.NextSparkle -= dt;
                if (f.NextSparkle <= 0f)
                {
                    f.NextSparkle = 0.07f;
                    GameFX.Notes(pos, f.Sparkle, 1);
                }
            }
        }

        private static void Finish(int i)
        {
            var f = Flying[i];
            if (f.Go != null) UnityEngine.Object.Destroy(f.Go);
            Flying.RemoveAt(i);
        }
    }
}
