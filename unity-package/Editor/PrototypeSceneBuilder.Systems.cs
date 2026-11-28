using GodsRhythm.Game;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Game systems module: pickups (hearts, song shards), the game-over screen and the save system.
    public static partial class PrototypeSceneBuilder
    {
        static partial void BuildGameSystems(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            // ---------------- Pickups: a plump candy heart and a small song crystal, each in a soft glow.
            var heartMat = Mats.Toon("PickupHeart", Color.white, vertexColor: true);
            Mats.SetColor(heartMat, "_ShadeColor", new Color(0.72f, 0.5f, 0.66f));
            Mats.SetColor(heartMat, "_OutlineColor", new Color(0.3f, 0.04f, 0.08f));
            Mats.SetColor(heartMat, "_SpecColor", new Color(1f, 0.95f, 0.95f));
            Mats.SetFloat(heartMat, "_SpecSize", 0.07f);
            Mats.SetFloat(heartMat, "_RimStrength", 0.35f);

            var shardMat = Mats.Toon("PickupShard", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(shardMat, "_ShadeColor", new Color(0.55f, 0.62f, 0.95f));
            Mats.SetColor(shardMat, "_SpecColor", Color.white);
            Mats.SetFloat(shardMat, "_SpecSize", 0.1f);
            Mats.SetFloat(shardMat, "_RimStrength", 0.6f);

            var heartHalo = Mats.Make("PickupHeartHalo", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(0.55f, 0.12f, 0.18f));
            Mats.SetFloat(heartHalo, "_PulseAmount", 0.3f);
            Mats.SetFloat(heartHalo, "_PulseSpeed", 4f);
            Mats.SetFloat(heartHalo, "_Intensity", 0.8f);
            var shardHalo = Mats.Make("PickupShardHalo", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(0.2f, 0.45f, 0.7f));
            Mats.SetFloat(shardHalo, "_PulseAmount", 0.35f);
            Mats.SetFloat(shardHalo, "_PulseSpeed", 5f);
            Mats.SetFloat(shardHalo, "_Intensity", 0.8f);

            var ps = systems.AddComponent<PickupSettings>();
            ps.heartMesh = SaveMesh(BuildHeartMesh(), "PickupHeart");
            ps.heartMaterial = heartMat;
            ps.heartScale = 0.22f;
            ps.shardMesh = SaveMesh(BuildShardMesh(), "PickupShard");
            ps.shardMaterial = shardMat;
            ps.shardScale = 0.22f;
            // The built-in unit-diameter sphere (borrowed from a throwaway primitive).
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ps.haloMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);
            ps.heartHaloMaterial = heartHalo;
            ps.shardHaloMaterial = shardHalo;

            // ---------------- Death and saving
            systems.AddComponent<GameOverScreen>();
            systems.AddComponent<SaveSystem>();
        }

        /// <summary>
        /// A plump, slightly flattened heart: an icosphere pushed into two round lobes with a cleft on top
        /// and a soft point below. Smooth normals so the toon band and outline wrap it like a candy.
        /// </summary>
        private static Mesh BuildHeartMesh()
        {
            // Blob with no lumpiness is an icosphere; its normals (N) are still the original unit directions.
            var src = PM.Blob(5f, Color.white, Color.white, 0f, 3);
            var b = new B();
            var top = new Color(1f, 0.52f, 0.58f);
            var bottom = new Color(0.8f, 0.1f, 0.2f);
            for (int i = 0; i < src.N.Count; i++)
            {
                Vector3 v = src.N[i].normalized;
                float x = v.x, y = v.y, z = v.z;
                if (y >= 0f)
                {
                    x *= 1.15f + 0.15f * y;                                   // wide, round lobes
                    y -= 0.45f * Mathf.Exp(-(x * x) / (0.28f * 0.28f)) * y * y; // cleft between them
                }
                else
                {
                    float taper = 1f + y * 0.82f;                             // narrows to a point
                    x *= 1.15f * taper;
                    z *= 1f + y * 0.45f;
                    y *= 1.3f;
                }
                z *= 0.62f;
                var p = new Vector3(x, y + 0.2f, z); // roughly centred on the origin
                float h = Mathf.InverseLerp(-1.1f, 1.1f, p.y);
                b.Add(p, v, Color.Lerp(bottom, top, h * h * (3f - 2f * h)));
            }
            for (int i = 0; i < src.T.Count; i += 3) b.Tri(src.T[i], src.T[i + 1], src.T[i + 2]);
            var mesh = b.ToMesh("PickupHeart");
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A small six-sided song crystal: a tall point above a short band and a shorter point below.</summary>
        private static Mesh BuildShardMesh()
        {
            var b = new B();
            const int sides = 6;
            const float r = 0.42f, band = 0.16f, hTop = 1.0f, hBot = 0.7f;
            var tipTop = new Vector3(0f, hTop, 0f);
            var tipBot = new Vector3(0f, -hBot, 0f);
            var light = new Color(0.9f, 0.98f, 1f);
            var mid = new Color(0.5f, 0.82f, 1f);
            var dark = new Color(0.36f, 0.5f, 0.95f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                // Alternate facets slightly brighter so the crystal glints as it spins.
                Color face = (i & 1) == 0 ? mid : Color.Lerp(mid, light, 0.35f);
                var u0 = new Vector3(Mathf.Cos(a0) * r, band, Mathf.Sin(a0) * r);
                var u1 = new Vector3(Mathf.Cos(a1) * r, band, Mathf.Sin(a1) * r);
                var d0 = new Vector3(u0.x, -band, u0.z);
                var d1 = new Vector3(u1.x, -band, u1.z);
                b.FlatTri(u0, tipTop, u1, face, light, face);       // upper point
                b.FlatTri(d0, u0, u1, face, face, face);            // band
                b.FlatTri(d0, u1, d1, face, face, face);
                b.FlatTri(d1, tipBot, d0, face, dark, face);        // lower point
            }
            return b.ToMesh("PickupShard");
        }
    }
}
