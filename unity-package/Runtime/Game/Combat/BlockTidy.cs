using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Writes an enemy's per-renderer property block, but drops the block altogether when every value the enemy
    /// scripts write (saturation, hit-flash emission, eye colour, base colour) already matches the renderer's own
    /// material. A renderer with a property block falls out of the SRP Batcher, so a resting husk whose material
    /// already holds its grey (the builder sets it) costs no extra state changes; only a struck, glowing or freed
    /// enemy carries a block, and only while it differs.
    /// </summary>
    public static class BlockTidy
    {
        private static readonly int SatId = Shader.PropertyToID("_Saturation");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static void Set(Renderer r, MaterialPropertyBlock b)
        {
            if (r == null) return;
            var m = r.sharedMaterial;
            if (m != null && Matches(m, b))
            {
                if (r.HasPropertyBlock()) r.SetPropertyBlock(null);
            }
            else r.SetPropertyBlock(b);
        }

        private static bool Matches(Material m, MaterialPropertyBlock b)
        {
            if (b.HasFloat(SatId) && m.HasProperty(SatId) && Mathf.Abs(b.GetFloat(SatId) - m.GetFloat(SatId)) > 0.003f) return false;
            if (!SameColour(m, b, EmissionId)) return false;
            if (!SameColour(m, b, ColorId)) return false;
            if (!SameColour(m, b, BaseColorId)) return false;
            return true;
        }

        private static bool SameColour(Material m, MaterialPropertyBlock b, int id)
        {
            if (!b.HasColor(id) || !m.HasProperty(id)) return true;
            Color x = b.GetColor(id), y = m.GetColor(id);
            return Mathf.Abs(x.r - y.r) < 0.004f && Mathf.Abs(x.g - y.g) < 0.004f && Mathf.Abs(x.b - y.b) < 0.004f && Mathf.Abs(x.a - y.a) < 0.004f;
        }
    }
}
