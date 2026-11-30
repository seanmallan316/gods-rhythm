using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// Repaints the five skinned creatures (Darach, Starlight Purr, the Rimewing, Neve, the Moralith) to their single
    /// concept sheets, keeping their geometry, rigs, weights and triangle counts exactly as built.
    ///
    /// Each creature's vertex-coloured Toon meshes get new vertex colours taken from a cleaned-up copy of the sheet:
    /// the sheet is keyed, its glowing marks (the creature keeps its own glow meshes) are painted out, its baked light
    /// is flattened and it is repainted soft (Kuwahara + edge-aware blur, StylisedEnemies' recipe). Then either
    /// - projection (Darach, Neve: their sheets show them in the same standing pose as the rest pose): every bind-pose
    ///   vertex samples the side view along the body length and the front view where it faces forward (face, chest),
    ///   blended by its normal, keeping a little of the built shading detail; or
    /// - palette transfer (Purr, Rimewing, Moralith: their builders already paint the sheet's patterns procedurally,
    ///   stars, rosettes, belly plates and scale rows, but the sheets' poses don't match the rest pose): each vertex
    ///   keeps its place in the pattern (its brightness, stretched over its material's range) and takes the colour the
    ///   sheet has at that brightness, in a region of the sheet showing that material.
    /// Their Toon materials are swapped for copies with the approved settings (soft band, thin soft-brown outline,
    /// gentle rim, no painted noise, banded toon style) and "Tint" in the name so the lighting pass leaves them be.
    /// Glow materials and everything else are untouched. A per-creature switch; any failure leaves the creature as built.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private static readonly bool UseStylisedDarach = true;
        private static readonly bool UseStylisedPurr = true;
        private static readonly bool UseStylisedRimewing = true;
        private static readonly bool UseStylisedNeve = true;
        private static readonly bool UseStylisedMoralith = true;

        /// <summary>A cleaned, repainted view of the sheet: every pixel has a colour (background and glow filled from the figure).</summary>
        private sealed class ScRef
        {
            public int W, H, left, right, top, bottom;
            public Color32[] px;
            public bool[] mask;

            public int[] nearX; // per pixel: the nearest figure column on the same row (-1 = none)

            /// <summary>Colour at a pixel; off the figure (a gap between legs) it takes the nearest figure pixel on the row, up to 80 px away.</summary>
            public Color Sample(float x, float y)
            {
                x = Mathf.Clamp(x, 0f, W - 1.001f); y = Mathf.Clamp(y, 0f, H - 1.001f);
                if (nearX != null)
                {
                    int i = (int)y * W + (int)x;
                    if (!mask[i] && nearX[i] >= 0 && Mathf.Abs(nearX[i] - x) < 80f) x = Mathf.Clamp(nearX[i], 0f, W - 1.001f);
                }
                int xi = (int)x, yi = (int)y;
                float tx = x - xi, ty = y - yi;
                Color32 a = px[yi * W + xi], b = px[yi * W + xi + 1], c = px[(yi + 1) * W + xi], d = px[(yi + 1) * W + xi + 1];
                Color top = Color.Lerp(a, b, tx), bot = Color.Lerp(c, d, tx);
                return Color.Lerp(top, bot, ty);
            }
        }

        private enum ScMode { Project, Palette, StyleOnly }

        private sealed class ScRule
        {
            public string mat;          // matches materials whose name contains this
            public ScMode mode;
            public Color[] pal;         // palette mode: colours sorted dark to light
            public float strength = 0.85f;
        }

        private sealed class ScSpec
        {
            public string key, label, file;
            public RectInt side, front;
            public bool headLeft = true;           // side view faces picture-left
            public int maxY = 100000;
            public Func<float, float, float, float> deGlow;
            public ScRule[] rules;
        }

        // ------------------------------------------------------------------ the five sheets

        private static ScSpec ScGetSpec(string key, Func<RectInt, Func<float, float, float, float>, Color[]> pal, Func<Color[], Color[]> ramp)
        {
            switch (key)
            {
                case "darach":
                    // Left View (head to the left) and Front View of the bottom row; the green sap veins have their own glow mesh.
                    return new ScSpec
                    {
                        key = key, label = "Darach", file = "darach_forest_clydesdale.jpg",
                        side = new RectInt(655, 1165, 760, 450), front = new RectInt(215, 1165, 235, 450), headLeft = true, maxY = 446,
                        deGlow = (r, g, b) => SeS(0.12f, 0.22f, g - r) * SeS(0.08f, 0.18f, g - b), // pure greens (veins, their halo), not the olive moss and leaves
                        rules = new[]
                        {
                            new ScRule { mat = "Darach Bark", mode = ScMode.Project, strength = 0.85f },
                            new ScRule { mat = "Darach Leaves", mode = ScMode.Project, strength = 0.75f },
                        },
                    };
                case "neve":
                    // Left View (head to the left) and Front View; the cyan crack-veins have their own glow submesh.
                    return new ScSpec
                    {
                        key = key, label = "Neve", file = "neve_arctic_axolotl.jpg",
                        side = new RectInt(660, 1180, 789, 445), front = new RectInt(165, 1175, 335, 450), headLeft = true, maxY = 440,
                        deGlow = (r, g, b) => SeS(0.25f, 0.4f, (g + b) * 0.5f - r) * SeS(0.7f, 0.85f, b),
                        rules = new[]
                        {
                            new ScRule { mat = "NeveFrostSkin", mode = ScMode.Project, strength = 0.85f },
                            new ScRule { mat = "NeveGills", mode = ScMode.Project, strength = 0.8f },
                        },
                    };
                case "purr":
                {
                    Func<float, float, float, float> star = (r, g, b) => SeS(0.16f, 0.24f, r - b); // gold stars, sparkle and the warm glow round them
                    return new ScSpec
                    {
                        key = key, label = "Purr", file = "starlight_purr_pet.png",
                        rules = new[]
                        {
                            // the sitting Front View: navy fur, cream face, ruff and paws (the gold stars are separate glow decals)
                            new ScRule { mat = "PurrFur", mode = ScMode.Palette, pal = pal(new RectInt(640, 45, 250, 385), star), strength = 0.85f },
                        },
                    };
                }
                case "rimewing":
                    return new ScSpec
                    {
                        key = key, label = "Rimewing", file = "rimewing_snow_leopard_griffin.png",
                        rules = new[]
                        {
                            // the exploded body (no wings over it): cream fur and black rosettes
                            new ScRule { mat = "RimewingFur", mode = ScMode.Palette, pal = pal(new RectInt(1048, 215, 295, 272), null), strength = 0.85f },
                            // Wing Detail: dark slate-blue primaries to pale coverts
                            new ScRule { mat = "RimewingFeather", mode = ScMode.Palette, pal = pal(new RectInt(1035, 510, 205, 168), null), strength = 0.8f },
                            new ScRule { mat = "RimewingBeakAndClaws", mode = ScMode.StyleOnly },
                        },
                    };
                case "moralith":
                    return new ScSpec
                    {
                        key = key, label = "Moralith", file = "moralith_sheet.png",
                        rules = new[]
                        {
                            // Left Side View: blue-green armoured scales, gold edges and moss, the cream belly plates
                            new ScRule { mat = "MoralithHide", mode = ScMode.Palette, pal = pal(new RectInt(990, 20, 180, 312), null), strength = 0.85f },
                            // Fin Detail: torn teal sails
                            new ScRule { mat = "MoralithFin", mode = ScMode.Palette, pal = pal(new RectInt(600, 797, 260, 165), null), strength = 0.8f },
                            // gold horns and spikes, olive seaweed (the sheet has no clean patch of either: its colours by hand)
                            new ScRule { mat = "MoralithHorn", mode = ScMode.Palette, strength = 0.8f,
                                         pal = ramp(new[] { new Color(0.24f, 0.18f, 0.1f), new Color(0.6f, 0.47f, 0.26f), new Color(0.9f, 0.82f, 0.6f) }) },
                            new ScRule { mat = "MoralithSeaweed", mode = ScMode.Palette, strength = 0.8f,
                                         pal = ramp(new[] { new Color(0.16f, 0.2f, 0.06f), new Color(0.42f, 0.46f, 0.16f), new Color(0.66f, 0.66f, 0.3f) }) },
                        },
                    };
            }
            return null;
        }

        // ------------------------------------------------------------------ hook (called at the end of each creature's build)

        /// <summary>Repaints a built creature under <paramref name="root"/>. False (creature left as built) when switched off or on any failure.</summary>
        private static bool ScRepaint(string key, Transform root)
        {
            bool on = key == "darach" ? UseStylisedDarach : key == "purr" ? UseStylisedPurr : key == "rimewing" ? UseStylisedRimewing
                    : key == "neve" ? UseStylisedNeve : key == "moralith" ? UseStylisedMoralith : false;
            if (!on || root == null) return false;
            try
            {
                ScRepaintInner(key, root);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[God's Rhythm] Stylised creature \"" + key + "\" FAILED; keeping its built colours and materials: " + e);
                return false;
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        private sealed class ScJob
        {
            public Renderer r; public Mesh mesh; public Material[] mats;
            public Vector3[] p, n; public Color[] col;
            public List<KeyValuePair<int, ScRule>> subs = new List<KeyValuePair<int, ScRule>>();
        }

        private static void ScRepaintInner(string key, Transform root)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            string refDir = null, file = null;
            Func<RectInt, Func<float, float, float, float>, Color[]> pal = (rect, exclude) =>
            {
                var v = SeLoad(Path.Combine(refDir, file), rect, false, 100000, null);
                return ScPalette(ScMakeRef(v, null), exclude);
            };
            // the spec needs the file to build its palettes: read the name first, then build for real
            var probe = ScGetSpec(key, (r, e) => null, ScRamp);
            if (probe == null) throw new ArgumentException("no creature spec for " + key);
            file = probe.file;
            EditorUtility.DisplayProgressBar("God's Rhythm: stylised " + probe.label, probe.label + ": read the sheet", 0.1f);
            refDir = SeRefDir(file);
            var sp = ScGetSpec(key, pal, ScRamp);

            // ---- which meshes, which submeshes, which rules
            var jobs = new List<ScJob>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                else if (r is MeshRenderer) { var mf = r.GetComponent<MeshFilter>(); if (mf != null) mesh = mf.sharedMesh; }
                if (mesh == null) continue;
                var mats = r.sharedMaterials;
                ScJob job = null;
                for (int s = 0; s < mats.Length && s < mesh.subMeshCount; s++)
                {
                    var m = mats[s];
                    if (m == null || m.shader == null || m.shader.name != "GodsRhythm/Toon") continue;
                    ScRule rule = null;
                    foreach (var ru in sp.rules) if (m.name.Contains(ru.mat)) { rule = ru; break; }
                    if (rule == null) continue;
                    if (rule.mode != ScMode.StyleOnly && !(m.HasProperty("_UseVertexColor") && m.GetFloat("_UseVertexColor") > 0.5f)) continue;
                    if (job == null) job = new ScJob { r = r, mesh = mesh, mats = mats };
                    job.subs.Add(new KeyValuePair<int, ScRule>(s, rule));
                }
                if (job != null) jobs.Add(job);
            }
            if (jobs.Count == 0) throw new InvalidOperationException("no vertex-coloured Toon meshes matched under " + root.name);

            // ---- bind-pose positions and normals in the creature's own space
            bool anyProj = false;
            Vector3 lo = Vector3.one * 1e9f, hi = -lo;
            foreach (var j in jobs)
            {
                var v = j.mesh.vertices; var nn = j.mesh.normals;
                j.col = j.mesh.colors;
                j.p = new Vector3[v.Length]; j.n = new Vector3[v.Length];
                var t = j.r.transform;
                for (int i = 0; i < v.Length; i++)
                {
                    j.p[i] = root.InverseTransformPoint(t.TransformPoint(v[i]));
                    j.n[i] = nn != null && nn.Length == v.Length ? root.InverseTransformDirection(t.TransformDirection(nn[i])).normalized : Vector3.up;
                }
                foreach (var kv in j.subs)
                {
                    if (kv.Value.mode != ScMode.Project) continue;
                    anyProj = true;
                    foreach (int i in j.mesh.GetTriangles(kv.Key)) { lo = Vector3.Min(lo, j.p[i]); hi = Vector3.Max(hi, j.p[i]); }
                }
            }

            ScRef side = null, front = null;
            if (anyProj)
            {
                EditorUtility.DisplayProgressBar("God's Rhythm: stylised " + sp.label, sp.label + ": repaint the sheet", 0.3f);
                side = ScMakeRef(SeLoad(Path.Combine(refDir, file), sp.side, false, sp.maxY, null), sp.deGlow);
                front = ScMakeRef(SeLoad(Path.Combine(refDir, file), sp.front, false, sp.maxY, null), sp.deGlow);
            }

            // ---- new colours (a mesh shared by several renderers is painted once, from its first renderer)
            EditorUtility.DisplayProgressBar("God's Rhythm: stylised " + sp.label, sp.label + ": paint the meshes", 0.6f);
            int painted = 0;
            var firstOf = new Dictionary<Mesh, ScJob>();
            var rankLists = new Dictionary<ScRule, List<KeyValuePair<Color[], int>>>();
            foreach (var j in jobs)
            {
                if (firstOf.ContainsKey(j.mesh)) continue;
                firstOf[j.mesh] = j;
                if (j.col == null || j.col.Length != j.p.Length) continue; // no vertex colours: style only
                var done = new bool[j.p.Length];
                foreach (var kv in j.subs)
                {
                    var rule = kv.Value;
                    if (rule.mode == ScMode.StyleOnly) continue;
                    var ids = new List<int>();
                    foreach (int i in j.mesh.GetTriangles(kv.Key)) if (!done[i]) { done[i] = true; ids.Add(i); }
                    if (ids.Count == 0) continue;
                    painted += ids.Count;
                    if (rule.mode == ScMode.Project) { ScApplyProjection(j, ids, rule, side, front, sp.headLeft, lo, hi); continue; }
                    // palette: ranked over every mesh of the material together (one creature's fur spans several meshes)
                    if (!rankLists.TryGetValue(rule, out var rl)) { rl = new List<KeyValuePair<Color[], int>>(); rankLists[rule] = rl; }
                    foreach (int i in ids) rl.Add(new KeyValuePair<Color[], int>(j.col, i));
                }
            }
            foreach (var kv in rankLists) ScApplyPalette(kv.Value, kv.Key);

            // ---- swap meshes (copies: the built assets stay as they were) and materials
            string dir = SeRoot + "/Creature" + sp.label;
            SePrepare(dir);
            var tinted = new Dictionary<Material, Material>();
            var copies = new Dictionary<Mesh, Mesh>();
            int tris = 0;
            foreach (var j in jobs)
            {
                var src0 = firstOf[j.mesh];
                if (src0.col != null && src0.col.Length == src0.p.Length)
                {
                    if (!copies.TryGetValue(j.mesh, out var copy))
                    {
                        copy = UnityEngine.Object.Instantiate(j.mesh);
                        copy.name = j.mesh.name + " Painted";
                        copy.colors = src0.col;
                        AssetDatabase.CreateAsset(copy, dir + "/Meshes/" + ScSafe(copy.name) + "_" + copies.Count + ".asset");
                        copies[j.mesh] = copy;
                    }
                    if (j.r is SkinnedMeshRenderer smr) smr.sharedMesh = copy;
                    else j.r.GetComponent<MeshFilter>().sharedMesh = copy;
                    for (int s = 0; s < copy.subMeshCount; s++) tris += (int)(copy.GetIndexCount(s) / 3);
                }
                var mats = (Material[])j.mats.Clone();
                foreach (var kv in j.subs)
                {
                    var src = mats[kv.Key];
                    if (!tinted.TryGetValue(src, out var t)) { t = ScTint(src, dir + "/Materials"); tinted[src] = t; }
                    mats[kv.Key] = t;
                }
                j.r.sharedMaterials = mats;
            }
            AssetDatabase.SaveAssets();
            Debug.Log(string.Format("[God's Rhythm] Stylised {0}: repainted {1} vertices on {2} meshes ({3} triangles, unchanged), {4} materials restyled, {5:0.0}s; assets in {6}",
                sp.label, painted, jobs.Count, tris, tinted.Count, clock.Elapsed.TotalSeconds, dir));
        }

        private static string ScSafe(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Replace("(", "").Replace(")", "").Replace(" ", "");
        }

        // ------------------------------------------------------------------ painting

        private static float ScLum(Color c) { return c.r * 0.299f + c.g * 0.587f + c.b * 0.114f; }

        /// <summary>Each vertex keeps its brightness (stretched onto the palette's range) and takes the palette colour of that brightness.</summary>
        private static void ScApplyPalette(List<KeyValuePair<Color[], int>> verts, ScRule rule)
        {
            if (rule.pal == null || rule.pal.Length == 0 || verts.Count == 0) return;
            var lum = new float[verts.Count];
            var order = new int[verts.Count];
            for (int k = 0; k < verts.Count; k++) { lum[k] = ScLum(verts[k].Key[verts[k].Value]); order[k] = k; }
            Array.Sort(lum, order);
            int n = verts.Count, P = rule.pal.Length;
            // Brightness-value matching (not rank): the mesh's tonal range (2nd..98th percentile) is stretched onto the
            // palette's, and each vertex takes the palette colour of the same brightness, so it doesn't matter that the
            // mesh and the picture show different shares of dark and light fur.
            float vLo = lum[(int)(n * 0.02f)], vHi = lum[Mathf.Min(n - 1, (int)(n * 0.98f))];
            var pl = new float[P];
            for (int k = 0; k < P; k++) pl[k] = ScLum(rule.pal[k]);
            for (int k = 1; k < P; k++) pl[k] = Mathf.Max(pl[k], pl[k - 1] + 1e-5f);
            for (int k = 0; k < n; k++)
            {
                float tt = Mathf.Clamp01((lum[k] - vLo) / Mathf.Max(1e-4f, vHi - vLo));
                float L = Mathf.Lerp(pl[0], pl[P - 1], tt);
                int a = 0;
                while (a < P - 2 && pl[a + 1] < L) a++;
                float w = Mathf.Clamp01((L - pl[a]) / Mathf.Max(1e-5f, pl[a + 1] - pl[a]));
                Color t = Color.Lerp(rule.pal[a], rule.pal[a + 1], w);
                var col = verts[order[k]].Key; int i = verts[order[k]].Value;
                Color o = col[i];
                Color c = Color.Lerp(o, t, rule.strength);
                c.a = o.a; // alpha drives wind sway / fades on some meshes
                col[i] = c;
            }
        }

        /// <summary>Side view along the body length, front view where the surface faces forward; a little of the built shading kept.</summary>
        private static void ScApplyProjection(ScJob j, List<int> ids, ScRule rule, ScRef side, ScRef front, bool headLeft, Vector3 lo, Vector3 hi)
        {
            double sum = 0;
            foreach (int i in ids) sum += ScLum(j.col[i]);
            float mean = Mathf.Max(0.02f, (float)(sum / ids.Count));
            float zl = Mathf.Max(1e-3f, hi.z - lo.z), yl = Mathf.Max(1e-3f, hi.y - lo.y), xl = Mathf.Max(1e-3f, hi.x - lo.x);
            foreach (int i in ids)
            {
                Vector3 p = j.p[i], n = j.n[i];
                float v = (p.y - lo.y) / yl;
                float uz = (p.z - lo.z) / zl;
                float sx = headLeft ? Mathf.Lerp(side.right, side.left, uz) : Mathf.Lerp(side.left, side.right, uz);
                float sy = Mathf.Lerp(side.bottom, side.top, v);
                Color cs = side.Sample(sx, sy);
                float wf = Mathf.Max(0f, n.z); wf *= wf * wf;
                float ws = n.x * n.x + 0.6f * n.y * n.y + 0.8f * Mathf.Max(0f, -n.z) * Mathf.Max(0f, -n.z) + 0.05f;
                Color c = cs;
                if (wf > 0.01f)
                {
                    float ux = (hi.x - p.x) / xl; // the front view shows the creature's left on picture-right
                    Color cf = front.Sample(Mathf.Lerp(front.left, front.right, ux), Mathf.Lerp(front.bottom, front.top, v));
                    c = (cs * ws + cf * wf) / (ws + wf);
                }
                Color o = j.col[i];
                float detail = Mathf.Sqrt(Mathf.Clamp(ScLum(o) / mean, 0.7f, 1.35f));
                Color t = new Color(Mathf.Clamp01(c.r * detail), Mathf.Clamp01(c.g * detail), Mathf.Clamp01(c.b * detail), 1f);
                Color nc = Color.Lerp(o, t, rule.strength);
                nc.a = o.a;
                j.col[i] = nc;
            }
        }

        // ------------------------------------------------------------------ the cleaned sheet

        /// <summary>Glow marks and backdrop filled from the figure's own colours, baked light flattened, repainted soft.</summary>
        private static ScRef ScMakeRef(SeView v, Func<float, float, float, float> deGlow)
        {
            int W = v.W, H = v.H;
            var c = (Color32[])v.px.Clone();
            var valid = new bool[W * H];
            for (int i = 0; i < c.Length; i++)
            {
                if (!v.safe[i]) continue;
                if (deGlow != null)
                {
                    Color32 q = c[i];
                    if (deGlow(q.r / 255f, q.g / 255f, q.b / 255f) > 0.3f) continue;
                }
                valid[i] = true;
            }
            AsaImg.Inpaint(c, valid, W, H, false);
            AsaImg.Delight(c, W, H, 0.35f);
            AsaImg.Painterly(c, W, H, 3, 3, 26f, 8f, 0f, 1.05f, 1.08f, false);
            var nearX = new int[W * H];
            for (int y = 0; y < H; y++)
            {
                int last = -100000;
                for (int x = 0; x < W; x++) { if (v.mask[y * W + x]) last = x; nearX[y * W + x] = last; }
                int next = 100000;
                for (int x = W - 1; x >= 0; x--)
                {
                    if (v.mask[y * W + x]) next = x;
                    int l = nearX[y * W + x];
                    int best = (x - l) <= (next - x) ? l : next;
                    nearX[y * W + x] = best < 0 || best >= W ? -1 : best;
                }
            }
            return new ScRef { W = W, H = H, px = c, mask = v.mask, nearX = nearX, left = v.left, right = v.right, top = v.top, bottom = v.bottom };
        }

        /// <summary>The figure's colours sorted by brightness, averaged into 32 equal-count bins (dark to light).</summary>
        private static Color[] ScPalette(ScRef r, Func<float, float, float, float> exclude)
        {
            var list = new List<Color>();
            for (int i = 0; i < r.px.Length; i += 2)
            {
                if (!r.mask[i]) continue;
                Color c = r.px[i];
                if (exclude != null && exclude(c.r, c.g, c.b) > 0.3f) continue;
                list.Add(c);
            }
            if (list.Count < 64) throw new InvalidOperationException("palette region is empty");
            list.Sort((a, b) => ScLum(a).CompareTo(ScLum(b)));
            const int P = 32;
            var pal = new Color[P];
            for (int k = 0; k < P; k++)
            {
                int a = k * list.Count / P, b = Mathf.Max(a + 1, (k + 1) * list.Count / P);
                Color s = Color.clear;
                for (int i = a; i < b; i++) s += list[i];
                pal[k] = s / (b - a);
                pal[k].a = 1f;
            }
            return pal;
        }

        private static Color[] ScRamp(Color[] keys)
        {
            const int P = 32;
            var pal = new Color[P];
            for (int k = 0; k < P; k++)
            {
                float f = k / (P - 1f) * (keys.Length - 1);
                int a = Mathf.Min((int)f, keys.Length - 2);
                pal[k] = Color.Lerp(keys[a], keys[a + 1], f - a);
            }
            return pal;
        }

        /// <summary>A copy of a creature Toon material with the approved stylised settings ("Tint": the lighting pass leaves it).</summary>
        private static Material ScTint(Material src, string dir)
        {
            var m = new Material(src) { name = src.name + " Tint" };
            SeSetF(m, "_BandThreshold", 0.5f);
            SeSetF(m, "_BandSoftness", 0.32f);
            SeSetF(m, "_RimStrength", 0.12f);
            SeSetF(m, "_SkyRim", 0.2f);
            SeSetF(m, "_AmbientStrength", 0.5f);
            SeSetF(m, "_PaintStrength", 0f);
            SeSetF(m, "_ShadingStyle", 0f);
            if (m.HasProperty("_OutlineEnabled") && m.GetFloat("_OutlineEnabled") > 0.5f)
            {
                SeSetC(m, "_OutlineColor", new Color(0.30f, 0.19f, 0.14f, 1f));
                SeSetF(m, "_OutlineWidth", 0.75f);
            }
            AssetDatabase.CreateAsset(m, dir + "/" + ScSafe(m.name) + ".mat");
            return m;
        }
    }
}
