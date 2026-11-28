using GodsRhythm.Game;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// Sailing module: the curling bow wave and waterline foam on Asa's boat, and a small flock of gulls
    /// that wheels after the boat out at sea. (The ride itself, pitch/roll/slap/heel and Asa's braced pose,
    /// lives in BoatController; the livelier open-sea foam is driven at runtime by BoatWake.)
    /// Runs after BuildLife, which adds the BoatWake whose foam material and droplet mesh are reused here.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>Bow wave, waterline foam and the gulls that follow the boat.</summary>
        static partial void BuildSailing(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        static partial void BuildSailing(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            var boat = Object.FindFirstObjectByType<BoatController>();
            if (boat == null) { Debug.LogWarning("[God's Rhythm] Sailing: no boat found."); return; }

            // Reuse the wake's alpha foam material and droplet mesh when the Life module made them.
            var wake = boat.GetComponent<BoatWake>();
            Material foamMat = wake != null && wake.foamMaterial != null ? wake.foamMaterial : LifeAlphaMaterial("SailingFoam", 3011);
            Mesh dropMesh = wake != null && wake.dropMesh != null
                ? wake.dropMesh
                : SaveMesh(PM.Blob(7f, Color.white, Color.white, 0.2f, 1).ToMesh("SailingSpray"), "SailingSpray");

            var bow = boat.gameObject.AddComponent<BowWave>();
            bow.foamMaterial = foamMat;
            bow.sprayMaterial = m.Spray;
            bow.dropMesh = dropMesh;
            // The lofted hull from BuildBoat: PM.Hull(3.3 m long, 1.55 m beam), stem at about z 2.0, transom at -1.65.
            bow.hullLength = 3.3f;
            bow.hullBeam = 1.55f;
            bow.stemZ = 1.95f;
            bow.sternZ = -1.62f;

            boat.seaGulls = SailingGullFlock(m, boat.transform.position);
        }

        /// <summary>A few gulls in their own flock; BoatController moves its centre after the boat.</summary>
        private static AmbientFlock SailingGullFlock(Mats m, Vector3 near)
        {
            var go = new GameObject("Sea Gulls (following the boat)");
            go.transform.position = Vector3.zero;
            var flock = go.AddComponent<AmbientFlock>();
            flock.kind = AmbientFlock.Kind.Gull;
            flock.center = new Vector3(near.x, 0f, near.z);
            flock.radius = 11f;
            flock.height = 9.5f;
            flock.speed = 8f;
            flock.flapRate = 2.4f;
            flock.flapAngle = 30f;
            flock.perches = new Transform[0];
            flock.perchChance = 0f;

            var body = SaveMesh(PM.Blob(1f, new Color(0.98f, 0.98f, 0.97f), new Color(0.8f, 0.82f, 0.86f), 0.08f, 1).ToMesh("SailingGullBody"), "SailingGullBody");
            var beak = SaveMesh(PM.Spike(0.035f, 0.16f, new Color(0.98f, 0.7f, 0.2f), new Color(0.98f, 0.6f, 0.15f), 4).ToMesh("SailingGullBeak"), "SailingGullBeak");
            var wing = new B();
            wing.Append(PM.Box(new Vector3(0.62f, 0.025f, 0.24f), new Color(0.92f, 0.93f, 0.95f), new Color(0.86f, 0.87f, 0.9f)), Matrix4x4.Translate(new Vector3(0.31f, 0f, 0f)), Color.white);
            wing.Append(PM.Box(new Vector3(0.2f, 0.026f, 0.18f), new Color(0.22f, 0.22f, 0.26f), new Color(0.2f, 0.2f, 0.24f)), Matrix4x4.Translate(new Vector3(0.7f, 0f, -0.02f)), Color.white);
            var wingMesh = SaveMesh(wing.ToMesh("SailingGullWing"), "SailingGullWing");

            const int count = 5;
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f;
                var g = new GameObject("Gull").transform;
                g.SetParent(go.transform, false);
                g.position = new Vector3(near.x + Mathf.Cos(a) * flock.radius, flock.height, near.z + Mathf.Sin(a) * flock.radius);
                g.localScale = Vector3.one * 1.25f; // reads from a distance against the sky
                MeshObj("Body", g, body, m.Creature, Vector3.zero, Quaternion.identity, new Vector3(0.13f, 0.11f, 0.34f), isStatic: false);
                MeshObj("Head", g, body, m.Creature, new Vector3(0f, 0.06f, 0.3f), Quaternion.identity, Vector3.one * 0.09f, isStatic: false);
                MeshObj("Beak", g, beak, m.Creature, new Vector3(0f, 0.05f, 0.38f), Quaternion.Euler(90f, 0f, 0f), Vector3.one, isStatic: false);
                foreach (float sx in new[] { -1f, 1f })
                {
                    var pivot = new GameObject(sx < 0 ? "WingL" : "WingR").transform;
                    pivot.SetParent(g, false);
                    pivot.localPosition = new Vector3(sx * 0.08f, 0.03f, 0.02f);
                    MeshObj("Wing", pivot, wingMesh, m.Creature, Vector3.zero, Quaternion.identity, new Vector3(sx, 1f, 1f), isStatic: false);
                }
            }
            return flock;
        }
    }
}
