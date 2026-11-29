using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// The Maestro boss fight at the Silent Organ (runtime: <see cref="MaestroBoss"/>, attacks in MaestroAttacks.cs).
    ///
    /// The arena is the drum-floor terrace in front of the organ's gateway (the gateway recess itself is only
    /// 12 m wide): a circle of radius 12 m centred 13 m in front of the console, from the gateway mouth to the
    /// top of the grand stair. The Maestro waits on the conductor's balcony; he conducts from the gateway mouth
    /// (1.7 m in front of the console anchor). Asa's checkpoint is near the stair top, facing the gate. The
    /// invisible walls are built at runtime by <see cref="MaestroBoss"/>. Two pipe mouths for the Crescendo's
    /// notes float in front of the gate towers.
    ///
    /// The model reuses the Cast module's sculpted Maestro (CastBuildMaestro), scaled up 1.3x, with its
    /// CastPresence kept for the idle, the face, the conducting baton and the fog. Runs after BuildLandmarks
    /// (needs the Silent Organ and the Cast helpers).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>The Maestro boss fight inside the Silent Organ.</summary>
        static partial void BuildMaestroBoss(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        private static readonly string[] MaestroBossMantleParts = { "MaestroOrganPipes", "MaestroPipeMouths", "MaestroPipeBands", "MaestroMantle" };

        static partial void BuildMaestroBoss(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            var organ = Object.FindFirstObjectByType<SilentOrgan>();
            if (organ == null)
            {
                Debug.LogWarning("[God's Rhythm] Maestro boss: no Silent Organ found; the fight was not built.");
                return;
            }

            Transform ot = organ.transform;
            Vector3 fwd = ot.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 console = organ.console != null ? organ.console.position : ot.TransformPoint(new Vector3(0f, 16.05f, 25.5f));

            // Organ-local z: console 25.5, facade 27, gate towers to 30.6, stair top 49.5.
            Vector3 home = console + fwd * 1.7f;          // the gateway mouth
            Vector3 centre = console + fwd * 13f;         // ring z 26.5 .. 50.5, clear of the gate towers
            Vector3 checkpoint = console + fwd * 21f + Vector3.up * 0.05f;
            float checkpointYaw = Quaternion.LookRotation(-fwd, Vector3.up).eulerAngles.y;

            // ---- Materials
            var column = Mats.Make("MaestroSoundColumn", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(0.55f, 0.52f, 0.7f));
            Mats.SetFloat(column, "_Intensity", 1f);
            Mats.SetFloat(column, "_PulseAmount", 0.25f);
            Mats.SetFloat(column, "_PulseSpeed", 14f);
            Mats.SetFloat(column, "_FresnelStrength", 1.4f);
            Mats.SetColor(column, "_FresnelColor", new Color(0.92f, 0.9f, 1f));
            Mats.SetFloat(column, "_Cull", 0f);
            EditorUtility.SetDirty(column);

            var grey = Mats.Toon("MaestroGreyFloor", new Color(0.5f, 0.5f, 0.54f), vertexColor: false, outline: false);
            Mats.SetColor(grey, "_ShadeColor", new Color(0.34f, 0.34f, 0.4f));
            Mats.SetFloat(grey, "_RimStrength", 0.1f);
            EditorUtility.SetDirty(grey);

            var fx = CastAlphaMaterial("CastMist", 3100);

            // ---- The boss root (waits on the conductor's balcony) and the model
            var go = new GameObject("The Maestro (Boss)");
            go.transform.SetPositionAndRotation(organ.ConductorPlatformPosition, Quaternion.LookRotation(fwd, Vector3.up));

            GameObject model;
            var savedRng = _rng;
            _rng = new System.Random(6262); // own stream: doesn't reshuffle later modules
            try { model = CastBuildMaestro(m, fx); }
            finally { _rng = savedRng; }
            model.name = "Maestro Model";
            model.transform.SetParent(go.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * 1.3f; // ~3 m: a final boss

            var cp = model.GetComponent<CastPresence>();
            if (cp != null)
            {
                cp.appearance = CastPresence.Appearance.Always;
                cp.talkable = false;
                cp.lines = new string[0];
                cp.farewellLines = new string[0];
                cp.farewellCameraStart = Vector3.zero;
                cp.farewellCameraEnd = Vector3.zero;
                cp.faceRange = 70f;
                cp.turnSpeed = 3f;
                EditorUtility.SetDirty(cp);
            }

            var bodyRends = new List<Renderer>();
            var mantle = new List<Renderer>();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                if (r.name != "MaestroHelix") bodyRends.Add(r);
                if (System.Array.IndexOf(MaestroBossMantleParts, r.name) >= 0) mantle.Add(r);
            }

            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 1.5f, 0f);
            capsule.height = 3f;
            capsule.radius = 0.6f;
            go.AddComponent<LockOnTarget>().markerHeight = 3.3f;

            // ---- Pipe mouths for the Crescendo (in front of the gate towers, inside the arena ring).
            var anchors = new GameObject("Maestro Arena").transform;
            anchors.SetParent(ot, true);
            anchors.position = centre;
            var muzzles = new List<Transform>();
            for (int sx = -1; sx <= 1; sx += 2)
            {
                var mz = new GameObject(sx < 0 ? "Pipe Mouth L" : "Pipe Mouth R").transform;
                mz.SetParent(anchors, true);
                mz.position = console + fwd * 7f + right * (sx * 8.5f) + Vector3.up * 8.45f;
                muzzles.Add(mz);
            }

            // ---- The fight
            var boss = go.AddComponent<MaestroBoss>();
            boss.presence = cp;
            boss.body = cp != null ? cp.body : model.transform;
            boss.baton = cp != null ? cp.baton : null;
            boss.bodyRenderers = bodyRends.ToArray();
            boss.mantleRenderers = mantle.ToArray();
            boss.organ = organ;
            boss.home = home;
            boss.arenaCentre = centre;
            boss.arenaRadius = 12f;
            boss.checkpoint = checkpoint;
            boss.checkpointYaw = checkpointYaw;
            boss.pipeMuzzles = muzzles.ToArray();
            boss.noteCore = m.OrbCore;
            boss.noteHalo = m.OrbHalo;
            boss.shockMaterial = m.Shock;
            boss.columnMaterial = column;
            boss.greyZoneMaterial = grey;
            boss.ribbonMaterial = m.Glow;
            boss.fxMaterial = fx;
            boss.chestHeight = 2.1f;
            boss.levitateHeight = 4.2f;
            EditorUtility.SetDirty(boss);

            Debug.Log($"[God's Rhythm] The Maestro waits on the Silent Organ's balcony; arena at ({centre.x:0}, {centre.y:0}, {centre.z:0}), r 12 m; " +
                      $"{mantle.Count} mantle parts, {bodyRends.Count} body renderers.");
        }
    }
}
