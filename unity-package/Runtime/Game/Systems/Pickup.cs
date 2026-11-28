using System;
using System.Collections.Generic;
using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Music;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GodsRhythm.Game
{
    public enum PickupKind { Heart, SongShard }

    /// <summary>
    /// A collectible that pops out of cut grass or a freed creature: a heart (restores one heart) or a
    /// song shard (a counter, kept by <see cref="SaveSystem"/>). It hops out in a little arc, settles and
    /// bobs and spins with a sparkle, flies to Asa when she comes within the magnet radius, and blinks
    /// out if it is left too long. Built at runtime from <see cref="PickupSettings"/> (no prefabs).
    /// </summary>
    public sealed class Pickup : MonoBehaviour
    {
        /// <summary>Song shards collected so far.</summary>
        public static int Shards { get; private set; }
        /// <summary>Raised whenever the shard count changes (new total).</summary>
        public static event Action<int> ShardsChanged;

        public const int MaxLive = 40;
        private static readonly List<Pickup> Live = new List<Pickup>();
        private static readonly RaycastHit[] Hits = new RaycastHit[12];

        public PickupKind Kind { get; private set; }

        private enum Phase { Pop, Rest, Magnet }

        private const float Gravity = 14f;
        private Phase _phase;
        private Vector3 _vel;
        private float _age;
        private float _restY;
        private float _spin;
        private float _bobOffset;
        private float _nextSparkle;
        private float _magnetSpeed;
        private int _bounces;
        private bool _collected;
        private Transform _model, _halo;
        private Vector3 _modelScale, _haloScale;
        private readonly List<Renderer> _renderers = new List<Renderer>();

        // Settings (copied at spawn so a missing PickupSettings still works).
        private float _magnetRadius = 2.5f, _lifetime = 25f, _blinkTime = 5f, _restHeight = 0.45f;
        private Color _sparkle = Color.white;

        // ------------------------------------------------------------ static API

        public static void SetShards(int count)
        {
            Shards = Mathf.Max(0, count);
            ShardsChanged?.Invoke(Shards);
        }

        /// <summary>Pops a pickup out at a world position.</summary>
        public static Pickup Spawn(Vector3 at, PickupKind kind)
        {
            // Keep the world tidy: past the cap, the oldest uncollected pickup goes.
            Live.RemoveAll(x => x == null);
            if (Live.Count >= MaxLive && Live[0] != null) Destroy(Live[0].gameObject);

            var s = PickupSettings.Instance;
            bool heart = kind == PickupKind.Heart;
            var go = new GameObject(heart ? "Pickup Heart" : "Pickup Song Shard");
            go.transform.position = at + Vector3.up * 0.35f;
            var p = go.AddComponent<Pickup>();
            p.Kind = kind;

            var model = new GameObject("Model").transform;
            model.SetParent(go.transform, false);
            Mesh mesh = s != null ? (heart ? s.heartMesh : s.shardMesh) : null;
            Material mat = s != null ? (heart ? s.heartMaterial : s.shardMaterial) : null;
            float scale = s != null ? (heart ? s.heartScale : s.shardScale) : 0.32f;
            if (mesh != null && mat != null)
            {
                model.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = model.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.receiveShadows = false;
                p._renderers.Add(mr);
            }
            else
            {
                // Fallback when the builder hasn't configured PickupSettings: a plain coloured primitive.
                var prim = GameObject.CreatePrimitive(heart ? PrimitiveType.Sphere : PrimitiveType.Cube);
                var col = prim.GetComponent<Collider>();
                if (col != null) Destroy(col);
                prim.transform.SetParent(model, false);
                prim.transform.localScale = Vector3.one * 1.8f; // the built-in primitives are 1 unit; the meshes ~2
                if (!heart) prim.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
                var r = prim.GetComponent<Renderer>();
                r.material.color = heart ? new Color(0.95f, 0.25f, 0.32f) : new Color(0.5f, 0.85f, 1f);
                p._renderers.Add(r);
            }
            model.localScale = Vector3.one * scale;
            p._model = model;
            p._modelScale = model.localScale;

            Material haloMat = s != null ? (heart ? s.heartHaloMaterial : s.shardHaloMaterial) : null;
            if (s != null && s.haloMesh != null && haloMat != null)
            {
                var halo = new GameObject("Halo").transform;
                halo.SetParent(go.transform, false);
                halo.gameObject.AddComponent<MeshFilter>().sharedMesh = s.haloMesh;
                var hr = halo.gameObject.AddComponent<MeshRenderer>();
                hr.sharedMaterial = haloMat;
                hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                hr.receiveShadows = false;
                // Model meshes are about 2 units across; the halo sphere is 1 unit, so this wraps it with room.
                halo.localScale = Vector3.one * scale * 3.2f;
                p._halo = halo;
                p._haloScale = halo.localScale;
                p._renderers.Add(hr);
            }

            if (s != null)
            {
                p._magnetRadius = s.magnetRadius;
                p._lifetime = s.lifetime;
                p._blinkTime = s.blinkTime;
                p._restHeight = s.restHeight;
                p._sparkle = heart ? s.heartSparkle : s.shardSparkle;
            }
            else p._sparkle = heart ? new Color(1f, 0.45f, 0.5f) : new Color(0.55f, 0.9f, 1f);

            // A little hop out in a random direction.
            float a = Random.value * Mathf.PI * 2f;
            p._vel = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(0.8f, 1.8f) + Vector3.up * Random.Range(4.2f, 5.4f);
            p._spin = Random.value * 360f;
            p._bobOffset = Random.value * 10f;
            p._nextSparkle = Random.Range(0.1f, 0.4f);
            Live.Add(p);
            return p;
        }

        /// <summary>Several pickups at once (a freed enemy's reward).</summary>
        public static void SpawnBurst(Vector3 at, PickupKind kind, int count)
        {
            for (int i = 0; i < count; i++) Spawn(at, kind);
        }

        /// <summary>
        /// Reward for a freed creature: a heart when Asa is hurt (chance), otherwise maybe a shard.
        /// </summary>
        public static void DropReward(Vector3 at, float heartChance, float shardChance)
        {
            if (IsPlayerHurt()) { if (Random.value < heartChance) Spawn(at, PickupKind.Heart); }
            else if (Random.value < shardChance) Spawn(at, PickupKind.SongShard);
        }

        /// <summary>Hook for <c>CuttableGrass.Cut</c>: 15% heart when hurt, otherwise 10% song shard.</summary>
        public static void OnGrassCut(Vector3 p) => DropReward(p, 0.15f, 0.10f);

        public static bool IsPlayerHurt()
        {
            var pc = PlayerController.Instance;
            return pc != null && pc.Health != null && pc.Health.Quarters < pc.Health.MaxQuarters;
        }

        // ------------------------------------------------------------ behaviour

        private void OnDestroy() => Live.Remove(this);

        private void Update()
        {
            if (_collected) return;
            float dt = Time.deltaTime;
            _age += dt;
            Vector3 pos = transform.position;
            var pc = PlayerController.Instance;
            bool canCollect = pc != null && pc.Health != null && !pc.Health.IsDead && !GameOverScreen.Active && !pc.IsOnBoat;
            Vector3 target = pc != null ? pc.transform.position + Vector3.up * 0.8f : pos;
            float dist = Vector3.Distance(pos, target);

            if (_phase != Phase.Magnet && canCollect && _age > 0.35f && dist < _magnetRadius)
            {
                _phase = Phase.Magnet;
                _magnetSpeed = Mathf.Max(3f, _vel.magnitude);
            }

            switch (_phase)
            {
                case Phase.Pop:
                {
                    _vel.y -= Gravity * dt;
                    pos += _vel * dt;
                    float ground = GroundAt(pos);
                    float floor = ground + _restHeight * 0.6f;
                    if (pos.y <= floor && _vel.y < 0f)
                    {
                        pos.y = floor;
                        if (_bounces < 1 && _vel.y < -2.5f)
                        {
                            _bounces++;
                            _vel.y = -_vel.y * 0.35f;
                            _vel.x *= 0.5f; _vel.z *= 0.5f;
                        }
                        else
                        {
                            _phase = Phase.Rest;
                            _restY = ground + _restHeight;
                        }
                    }
                    if (pos.y < -40f) { Destroy(gameObject); return; }
                    break;
                }
                case Phase.Rest:
                {
                    float bob = Mathf.Sin((Time.time + _bobOffset) * 2.6f) * 0.08f;
                    pos.y = Mathf.Lerp(pos.y, _restY + bob, 1f - Mathf.Exp(-8f * dt));
                    break;
                }
                case Phase.Magnet:
                {
                    if (!canCollect) { _phase = Phase.Pop; _vel = Vector3.zero; break; }
                    _magnetSpeed += 22f * dt;
                    pos = Vector3.MoveTowards(pos, target, _magnetSpeed * dt);
                    if (Vector3.Distance(pos, target) < 0.45f)
                    {
                        transform.position = pos;
                        Collect(pc);
                        return;
                    }
                    break;
                }
            }
            transform.position = pos;

            // Spin and a gentle tilt; faster while flying to Asa.
            _spin += (_phase == Phase.Magnet ? 540f : 110f) * dt;
            if (_model != null)
            {
                _model.localRotation = Quaternion.Euler(0f, _spin, Kind == PickupKind.Heart ? Mathf.Sin(Time.time * 2f + _bobOffset) * 8f : 0f);
                // A squash on landing that springs back.
                float pulse = 1f + Mathf.Sin((Time.time + _bobOffset) * 5.2f) * 0.04f;
                float shrink = _phase == Phase.Magnet ? Mathf.Clamp01(dist / 1.2f) * 0.4f + 0.6f : 1f;
                _model.localScale = _modelScale * pulse * shrink;
            }
            if (_halo != null)
                _halo.localScale = _haloScale * (1f + Mathf.Sin((Time.time + _bobOffset) * 3.4f) * 0.12f);

            // Sparkle: a glint drifts up now and then.
            _nextSparkle -= dt;
            if (_nextSparkle <= 0f)
            {
                _nextSparkle = Random.Range(0.3f, 0.65f);
                GameFX.Notes(pos + Random.insideUnitSphere * 0.22f, _sparkle, 1);
            }

            // Blink out at the end of its life (never while it is flying to Asa).
            if (_phase != Phase.Magnet && _age > _lifetime - _blinkTime)
            {
                if (_age >= _lifetime)
                {
                    GameFX.Sparks(pos, pos + Vector3.down, _sparkle, 6, 1.5f);
                    Destroy(gameObject);
                    return;
                }
                float u = Mathf.InverseLerp(_lifetime - _blinkTime, _lifetime, _age);
                float freq = Mathf.Lerp(3f, 12f, u);
                SetVisible(Mathf.Repeat(_age * freq, 1f) > 0.35f);
            }
            else SetVisible(true);
        }

        private void SetVisible(bool on)
        {
            for (int i = 0; i < _renderers.Count; i++)
                if (_renderers[i] != null && _renderers[i].enabled != on) _renderers[i].enabled = on;
        }

        private void Collect(PlayerController pc)
        {
            _collected = true;
            Vector3 at = transform.position;
            if (Kind == PickupKind.Heart)
            {
                if (pc != null && pc.Health != null) pc.Health.Heal(Health.QuartersPerHeart);
                GameAudio.PlayNote(Base.C, 0.75f);
                GameAudio.Play(GameAudio.Sfx.PickupHeart, Vector3.zero);
                GameFX.Notes(at, _sparkle, 12);
                GameFX.Ring(at - Vector3.up * 0.6f, _sparkle, 2.5f, 20, 0.3f);
            }
            else
            {
                SetShards(Shards + 1);
                var bases = Bases.All;
                GameAudio.PlayNote(bases[Random.Range(0, bases.Length)], 0.6f);
                GameAudio.Play(GameAudio.Sfx.PickupShard, Vector3.zero);
                GameFX.Notes(at, _sparkle, 14);
                GameFX.Ring(at - Vector3.up * 0.6f, _sparkle, 2.5f, 20, 0.3f);
                HUD.ShowMessage($"Song shard  x{Shards}", 1.6f);
            }
            Destroy(gameObject);
        }

        /// <summary>Top of the ground (or the sea surface) under a point, ignoring Asa and trigger volumes.</summary>
        private static float GroundAt(Vector3 p)
        {
            float best = float.NegativeInfinity;
            var pc = PlayerController.Instance;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.8f, Vector3.down, Hits, 80f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = Hits[i];
                if (pc != null && h.transform != null && h.transform.IsChildOf(pc.transform)) continue;
                if (h.point.y > best) best = h.point.y;
            }
            if (OceanSystem.Instance != null) best = Mathf.Max(best, OceanSystem.Instance.HeightAt(p) - 0.1f);
            return float.IsNegativeInfinity(best) ? p.y - 100f : best;
        }
    }
}
