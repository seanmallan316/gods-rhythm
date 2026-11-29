using GodsRhythm.Game;
using UnityEngine;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// World layout: one place for the sizes and distances of the home island and the far landmarks
    /// (the 2.5x island rescale). The home island transform always stays at the world origin (several
    /// modules assume it): the land grows around a centre north of the village instead, and the old
    /// 55 m island survives unchanged as its core.
    /// Bearings are degrees from +x (east) towards +z (north); distances are metres from the origin.
    /// Vectors are properties (not static readonly fields), so other partial files can use them in their own
    /// static initialisers without depending on initialisation order.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>How far the far landmarks moved out (sea stacks, sunken treasure).</summary>
        internal const float LayoutWorldSpread = 2f;

        // ---- Home island
        internal const float LayoutHomeRadius = 137.5f;     // the new land (2.5 x 55 m)
        internal const float LayoutHomeCore = 55f;          // the old island, kept exactly inside its interior
        internal const float LayoutHomeLandCentreX = 0f, LayoutHomeLandCentreZ = 35f; // local XZ of the land's centre
        internal const int LayoutHomeResolution = 400;      // grid cells across the mesh (~1 m)
        internal const int LayoutHomeChunks = 8;            // render chunks per side
        internal const float LayoutHomeCalmRadius = 170f;   // OceanSystem calm radius round the home land centre

        // ---- Far places
        internal const float LayoutShrineBearing = 40f;
        internal const float LayoutShrineDistance = 400f;
        internal const float LayoutShrineRadius = 60f;
        internal const float LayoutShrineCalmRadius = 75f;
        internal const float LayoutFortressDistance = 640f;
        internal const float LayoutOrganDistance = 980f;
        internal const float LayoutMoralithX = -426f, LayoutMoralithZ = -298f;

        internal static Vector2 LayoutHomeLandCentre => new Vector2(LayoutHomeLandCentreX, LayoutHomeLandCentreZ);
        internal static Vector2 LayoutMoralithSpot => new Vector2(LayoutMoralithX, LayoutMoralithZ);

        /// <summary>The village square (home-island local XZ), where the dock path starts.</summary>
        internal static Vector2 LayoutVillageSquare => new Vector2(-1f, -28f);

        /// <summary>The dock is found walking from the village square this way (local), into the south-east bay.</summary>
        internal static Vector3 LayoutDockWalkDir => new Vector3(1f, 0f, -1f).normalized;

        // =====================================================================
        // Helpers shared by the modules
        // =====================================================================

        /// <summary>Radius of the classic island scatter (the old 55 m island on the home island).</summary>
        private static float CoreR(IslandGenerator gen) => gen.coreRadius > 0f ? gen.coreRadius : gen.radius;

        /// <summary>True if the collider is an island's own ground (its root collider or a terrain chunk), on any island.</summary>
        private static bool IsIslandGround(Collider c)
        {
            if (c == null) return false;
            var g = c.GetComponentInParent<IslandGenerator>();
            return g != null && g.IsIslandCollider(c);
        }

        /// <summary>Walks from a local XZ point along a local direction until the ground drops below sea level (world point, y = 0).</summary>
        private static Vector3 FindShoreFrom(IslandGenerator gen, Transform island, Vector2 fromLocal, Vector3 dirLocal)
        {
            dirLocal.y = 0f;
            dirLocal = dirLocal.sqrMagnitude > 1e-6f ? dirLocal.normalized : Vector3.right;
            var from = new Vector3(fromLocal.x, 0f, fromLocal.y);
            float max = gen.LandRadius * 2.5f;
            for (float r = 0f; r < max; r += 0.5f)
            {
                var lp = from + dirLocal * r;
                if (gen.HeightAt(lp.x, lp.z) < -0.4f) return island.TransformPoint(new Vector3(lp.x, 0f, lp.z));
            }
            return island.TransformPoint(from + dirLocal * gen.LandRadius);
        }

        /// <summary>Where the home dock meets the water (world, y = 0): south-east of the village, in the bay.</summary>
        private static Vector3 HomeDockShore(IslandGenerator gen, Transform island) =>
            FindShoreFrom(gen, island, LayoutVillageSquare, LayoutDockWalkDir);

        /// <summary>World direction the home dock runs out to sea.</summary>
        private static Vector3 HomeDockDir(Transform island)
        {
            Vector3 d = island.TransformDirection(LayoutDockWalkDir);
            d.y = 0f;
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.right;
        }

        /// <summary>
        /// A world offset given in the old east-dock frame (x = seaward along the dock, z = to its left, the
        /// old +z), turned to the new dock direction. Content written for the east dock keeps its arrangement.
        /// </summary>
        private static Vector3 HomeDockOffset(Transform island, float seaward, float up, float left)
        {
            Vector3 d = HomeDockDir(island);
            var leftDir = new Vector3(-d.z, 0f, d.x);
            return d * seaward + Vector3.up * up + leftDir * left;
        }
    }
}
