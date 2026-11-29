using System.Collections.Generic;
using System.Text.RegularExpressions;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// Draw-call optimisation, run once everything is built (right before BuildLighting).
    ///
    /// 1) Character part merging: under every character root (Asa, villagers, story NPCs / crew, cast,
    ///    husks, wisps, the Warden, sentries, the Maestro, the Moralith) leaf MeshRenderers that share the
    ///    same parent and the same material are combined into one mesh per (parent, material). A part is
    ///    never merged when runtime code can reach it:
    ///      - any serialized field on any component in the scene references it (Transforms, GameObjects,
    ///        Renderers, colliders, lights...), except a short whitelist of Renderer[] / GameObject[] arrays
    ///        that only tint, flash or toggle every element alike (bodyRenderers, eyeGlows, Moralith eyes /
    ///        detail): those are re-pointed at the merged renderer instead;
    ///      - its name is looked up at runtime (Find/FindDeep/name ==), from a hand-written list built from
    ///        reading the runtime scripts plus a scan of the runtime sources for looked-up literals;
    ///      - a legacy Animation clip or an Animator drives it;
    ///      - it carries any component other than MeshFilter/MeshRenderer/Collider/Light.
    ///    Asa's Body is special: PlayerVisual treats every direct child above y = 0.88 as part of the head,
    ///    so Body's children are merged in two partitions (head / not head) with the merged pivot kept on
    ///    the right side of that line.
    /// 2) Foliage (FoliageInteraction objects tilt as a whole) gets the same per-parent merge for any
    ///    sub-renderers.
    /// 3) Shadows off for tiny renderers (&lt; 0.25 m) and thin face decals on characters, plus tiny static
    ///    scenery and foliage.
    /// 4) Logs before/after renderer counts per group.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        static partial void BuildOptimize(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        // ------------------------------------------------------------------ settings

        private const float OptimizeTinySize = 0.25f;     // m: no shadow below this (largest world dimension)
        private const float OptimizeDecalMaxSize = 0.5f;  // m: face decals bigger than this keep their shadow
        private const int OptimizeMaxMergedVerts = 400000;

        private static readonly string[] OptimizeShaders =
        {
            "GodsRhythm/Toon", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit",
            "Universal Render Pipeline/Unlit",
        };

        // Renderer[] / GameObject[] fields whose elements are only tinted / flashed / toggled all alike, so a
        // merged renderer can stand in for several parts (read from the runtime scripts). Any other reference
        // keeps the part as it is (e.g. MaestroBoss.mantleRenderers spawns shards per renderer, and
        // CastPresence.glows pulses each element with its own phase).
        private static readonly HashSet<string> OptimizeReplaceableArrays = new HashSet<string>
        {
            "SilentHusk.bodyRenderers", "MuteWisp.bodyRenderers", "GreyWarden.bodyRenderers",
            "MaestroBoss.bodyRenderers", "HushSentry.eyeGlows", "Moralith.eyes", "Moralith.detail",
        };

        // MonoBehaviours allowed on the PARENT of merged parts (reviewed: none of them enumerates its children
        // or grabs a child renderer by order). A parent carrying any other script is left alone.
        private static readonly HashSet<string> OptimizeParentScripts = new HashSet<string>
        {
            "PlayerController", "PlayerVisual", "SwordController", "HelixController", "Villager", "StoryNpc",
            "CastPresence", "SilentHusk", "MuteWisp", "GreyWarden", "HushSentry", "MaestroBoss", "Moralith",
            "LockOnTarget", "FoliageInteraction",
        };

        // Names runtime code finds (PlayerVisual, BoatController, SilentHusk/GreyWarden "Glint", MuteWisp "Tail",
        // AmbientFlock wings, SongPlant "Leaves", MaestroBoss organ parts...). Exact matches.
        private static readonly HashSet<string> OptimizeExactNames = new HashSet<string>
        {
            "Body", "Head", "ScarfTail", "ScarfTailB", "SwordPivot", "StaffCharms", "Mouth", "Glint", "Tail",
            "WingL", "WingR", "Leaves", "Storm Clouds", "Halo", "Visual", "Helix", "Spinner", "Shield",
        };

        // Prefixes: face rig (Eye*, EyeWhite*, Lid*, Brow*, Mouth* shapes), limbs (Sleeve/Arm/Hand/Leg/Boot + L/R),
        // the scarf, staff and sword, armour plates, wings and tails.
        private static readonly string[] OptimizePrefixNames =
        {
            "Mouth", "Eye", "Lid", "Brow", "Plate", "Glint", "Scarf", "Staff", "Sword", "Helix", "Sleeve", "Arm",
            "Hand", "Leg", "Boot", "Wing", "Tail",
        };

        // DayNightCycle finds lamps and windows by name (Contains, case-insensitive).
        private static readonly string[] OptimizeContainsNames = { "Lantern", "Lamp", "Window", "Light", "Glow", "Flame", "Bulb" };

        // Thin face decals on characters: no shadow (they only add a shadow-map draw each).
        private static readonly string[] OptimizeDecalNames =
        {
            "Eye", "Pupil", "Iris", "Mouth", "Freckle", "Blush", "Glint", "Lash", "Brow", "Lid", "Teeth", "Tooth",
            "Tongue", "Catchlight", "Highlight", "Nostril",
        };

        private sealed class OptimizeRef
        {
            public bool Single;                                     // referenced by a field we must not touch
            public readonly HashSet<string> Arrays = new HashSet<string>(); // whitelisted array memberships
        }

        private sealed class OptimizeArray
        {
            public Component Owner;
            public string Path;
        }

        private sealed class OptimizeRoot
        {
            public Transform T;
            public string Group;
        }

        // ------------------------------------------------------------------ entry

        static partial void BuildOptimize(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            var roots = OptimizeFindRoots();
            var groups = new List<string>();
            foreach (var r in roots) if (!groups.Contains(r.Group)) groups.Add(r.Group);
            var before = OptimizeCountByGroup(roots);

            // What runtime code can reach.
            var refs = new Dictionary<GameObject, OptimizeRef>();
            var arrays = new Dictionary<string, OptimizeArray>();
            OptimizeCollectRefs(refs, arrays);
            var animated = OptimizeCollectAnimated();
            var exact = new HashSet<string>(OptimizeExactNames);
            OptimizeScanRuntimeNames(exact);

            // Asa's Body (head parts are classified by local height).
            var bodies = new HashSet<Transform>();
            foreach (var pv in Object.FindObjectsByType<PlayerVisual>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var b = pv.transform.Find("Body");
                if (b != null) bodies.Add(b);
            }

            // BuildLighting classifies each Toon material as "character" or "world" by counting the renderers
            // that use it; merging changes those counts, so materials used on both sides are left unmerged.
            var mixed = OptimizeMixedMaterials();

            // 1 + 2) Merge.
            int mergedGroups = 0, mergedParts = 0, skippedGroups = 0;
            var seenRenderers = new HashSet<MeshRenderer>();
            var buckets = new Dictionary<string, List<MeshRenderer>>();
            var bucketOrder = new List<string>();
            foreach (var root in roots)
            {
                foreach (var mr in root.T.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null || !seenRenderers.Add(mr) || mr.transform == root.T) continue;
                    if (!OptimizeEligible(mr, refs, animated, exact, out var mat) || mixed.Contains(mat)) continue;
                    var parent = mr.transform.parent;
                    if (!OptimizeParentOk(parent)) continue;
                    string key = OptimizeKey(mr, mat, refs, bodies);
                    if (!buckets.TryGetValue(key, out var list))
                    {
                        list = new List<MeshRenderer>();
                        buckets[key] = list;
                        bucketOrder.Add(key);
                    }
                    list.Add(mr);
                }
            }
            foreach (var key in bucketOrder)
            {
                var list = buckets[key];
                if (list.Count < 2) continue;
                try
                {
                    if (OptimizeMerge(list, refs, arrays, bodies)) { mergedGroups++; mergedParts += list.Count; }
                    else skippedGroups++;
                }
                catch (System.Exception e)
                {
                    skippedGroups++;
                    Debug.LogWarning("[God's Rhythm] Optimize: skipped merging under " + OptimizePath(list[0].transform.parent) + ": " + e.Message);
                }
            }

            // 3) Shadows.
            int shadowsOff = OptimizeShadows(roots);

            // 4) Report.
            var after = OptimizeCountByGroup(roots);
            var sb = new System.Text.StringBuilder();
            sb.Append("[God's Rhythm] Optimize: merged ").Append(mergedParts).Append(" parts into ").Append(mergedGroups)
              .Append(" meshes (").Append(skippedGroups).Append(" groups skipped); shadows off on ").Append(shadowsOff).Append(" renderers.");
            int tb = 0, ta = 0;
            foreach (var g in groups)
            {
                before.TryGetValue(g, out int b0);
                after.TryGetValue(g, out int a0);
                tb += b0; ta += a0;
                sb.Append("\n  ").Append(g).Append(": ").Append(b0).Append(" -> ").Append(a0).Append(" renderers");
            }
            sb.Append("\n  Total: ").Append(tb).Append(" -> ").Append(ta).Append(" renderers");
            Debug.Log(sb.ToString());
        }

        // ------------------------------------------------------------------ roots

        private static List<OptimizeRoot> OptimizeFindRoots()
        {
            var found = new Dictionary<Transform, string>();
            void Add<T>(string group) where T : Component
            {
                foreach (var c in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (c != null && !found.ContainsKey(c.transform)) found[c.transform] = group;
            }
            // Order matters: the first group a root matches names it.
            Add<PlayerController>("Asa");
            foreach (var v in Object.FindObjectsByType<Villager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (v != null && !found.ContainsKey(v.transform))
                    found[v.transform] = v.GetComponent<StoryNpc>() != null ? "Villagers + crew (story NPCs)" : "Villagers";
            Add<StoryNpc>("Story NPCs");
            Add<CastPresence>("Cast");
            Add<SilentHusk>("Silent Husks");
            Add<MuteWisp>("Mute Wisps");
            Add<GreyWarden>("Grey Warden");
            Add<HushSentry>("Hush Sentries");
            Add<MaestroBoss>("Maestro");
            Add<Moralith>("Moralith");
            Add<FoliageInteraction>("Foliage");

            // Drop roots nested under another root (their parts are reached from the outer one).
            var list = new List<OptimizeRoot>();
            foreach (var kv in found)
            {
                bool nested = false;
                for (var p = kv.Key.parent; p != null; p = p.parent)
                    if (found.ContainsKey(p)) { nested = true; break; }
                if (!nested) list.Add(new OptimizeRoot { T = kv.Key, Group = kv.Value });
            }
            return list;
        }

        private static Dictionary<string, int> OptimizeCountByGroup(List<OptimizeRoot> roots)
        {
            var d = new Dictionary<string, int>();
            foreach (var r in roots)
            {
                if (r.T == null) continue;
                int n = 0;
                foreach (var rr in r.T.GetComponentsInChildren<Renderer>(true))
                    if (rr is MeshRenderer || rr is SkinnedMeshRenderer) n++;
                d.TryGetValue(r.Group, out int prev);
                d[r.Group] = prev + n;
            }
            return d;
        }

        // ------------------------------------------------------------------ what runtime code reaches

        private static void OptimizeCollectRefs(Dictionary<GameObject, OptimizeRef> refs, Dictionary<string, OptimizeArray> arrays)
        {
            foreach (var c in Object.FindObjectsByType<Component>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (c == null || c is Transform || c is MeshFilter || c is MeshRenderer || c is ParticleSystemRenderer) continue;
                if (c is SkinnedMeshRenderer smr)
                {
                    if (smr.rootBone != null) OptimizeMarkSingle(refs, smr.rootBone.gameObject);
                    var bones = smr.bones;
                    if (bones != null) foreach (var bone in bones) if (bone != null) OptimizeMarkSingle(refs, bone.gameObject);
                    continue;
                }
                SerializedObject so;
                try { so = new SerializedObject(c); }
                catch { continue; }
                string typeName = c.GetType().Name;
                var it = so.GetIterator();
                bool enter = true;
                while (it.Next(enter))
                {
                    enter = it.propertyType == SerializedPropertyType.Generic || it.propertyType == SerializedPropertyType.ManagedReference;
                    if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                    string path = it.propertyPath;
                    if (path == "m_GameObject" || path == "m_Script" || path == "m_PrefabInstance" || path == "m_PrefabAsset" ||
                        path == "m_CorrespondingSourceObject")
                        continue;
                    var o = it.objectReferenceValue;
                    if (o == null) continue;
                    GameObject go = o as GameObject;
                    if (go == null)
                    {
                        var comp = o as Component;
                        if (comp != null) go = comp.gameObject;
                    }
                    if (go == null || !go.scene.IsValid()) continue; // an asset, not a scene object

                    int arr = path.IndexOf(".Array.data[", System.StringComparison.Ordinal);
                    string arrayPath = arr > 0 ? path.Substring(0, arr) : null;
                    bool replaceable = arrayPath != null && arrayPath.IndexOf('.') < 0 &&
                                       OptimizeReplaceableArrays.Contains(typeName + "." + arrayPath) &&
                                       (o is Renderer || o is GameObject);
                    if (!replaceable) { OptimizeMarkSingle(refs, go); continue; }

                    string akey = c.GetInstanceID() + "|" + arrayPath;
                    if (!arrays.ContainsKey(akey)) arrays[akey] = new OptimizeArray { Owner = c, Path = arrayPath };
                    if (!refs.TryGetValue(go, out var info)) { info = new OptimizeRef(); refs[go] = info; }
                    info.Arrays.Add(akey);
                }
            }
        }

        private static void OptimizeMarkSingle(Dictionary<GameObject, OptimizeRef> refs, GameObject go)
        {
            if (!refs.TryGetValue(go, out var info)) { info = new OptimizeRef(); refs[go] = info; }
            info.Single = true;
        }

        /// <summary>Objects driven by legacy Animation clips (by binding path) or living under an Animator.</summary>
        private static HashSet<GameObject> OptimizeCollectAnimated()
        {
            var set = new HashSet<GameObject>();
            foreach (var anim in Object.FindObjectsByType<Animation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (anim == null) continue;
                AnimationClip[] clips;
                try { clips = AnimationUtility.GetAnimationClips(anim.gameObject); }
                catch { clips = new AnimationClip[0]; }
                bool unknown = clips == null || clips.Length == 0;
                if (clips != null)
                    foreach (var clip in clips)
                    {
                        if (clip == null) continue;
                        var bindings = new List<EditorCurveBinding>(AnimationUtility.GetCurveBindings(clip));
                        bindings.AddRange(AnimationUtility.GetObjectReferenceCurveBindings(clip));
                        foreach (var b in bindings)
                        {
                            var t = string.IsNullOrEmpty(b.path) ? anim.transform : anim.transform.Find(b.path);
                            if (t == null) { unknown = true; continue; }
                            for (var p = t; p != null; p = p.parent)
                            {
                                set.Add(p.gameObject);
                                if (p == anim.transform) break;
                            }
                        }
                    }
                if (unknown) foreach (var t in anim.GetComponentsInChildren<Transform>(true)) set.Add(t.gameObject);
            }
            foreach (var an in Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (an != null)
                    foreach (var t in an.GetComponentsInChildren<Transform>(true)) set.Add(t.gameObject);
            return set;
        }

        private static readonly Regex OptimizeLiteral = new Regex("\"((?:[^\"\\\\]|\\\\.){1,40})\"", RegexOptions.Compiled);

        /// <summary>Safety net: string literals on runtime-script lines that look objects up by name.</summary>
        private static void OptimizeScanRuntimeNames(HashSet<string> exact)
        {
            try
            {
                foreach (var guid in AssetDatabase.FindAssets("t:MonoScript"))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (string.IsNullOrEmpty(path) || !path.Replace('\\', '/').Contains("/Runtime/")) continue;
                    var ms = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                    if (ms == null) continue;
                    string text = ms.text;
                    if (string.IsNullOrEmpty(text) || !text.Contains("namespace GodsRhythm")) continue;
                    foreach (var line in text.Split('\n'))
                    {
                        if (!(line.Contains("Find") || line.Contains(".name") || line.Contains("name =="))) continue;
                        foreach (Match mt in OptimizeLiteral.Matches(line))
                        {
                            string lit = mt.Groups[1].Value;
                            if (lit.Length == 0) continue;
                            exact.Add(lit);
                            exact.Add(lit + "L");
                            exact.Add(lit + "R");
                        }
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[God's Rhythm] Optimize: runtime name scan failed (" + e.Message + "); using the built-in list only.");
            }
        }

        private static bool OptimizeNameProtected(string n, HashSet<string> exact)
        {
            if (string.IsNullOrEmpty(n)) return true;
            if (exact.Contains(n)) return true;
            foreach (var p in OptimizePrefixNames)
                if (n.StartsWith(p, System.StringComparison.Ordinal)) return true;
            foreach (var c in OptimizeContainsNames)
                if (n.IndexOf(c, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        // ------------------------------------------------------------------ lighting classification

        // Mirrors the character-root test BuildLighting uses to count material users (names and script types).
        private static readonly HashSet<string> OptimizeLightingCharTypes = new HashSet<string>
        {
            "PlayerController", "PlayerVisual", "Villager", "SilentHusk", "MuteWisp", "SilenceOrb", "GreyWarden",
            "AmbientFlock", "SeaLife", "HelixVisual", "SwordController",
        };

        private static bool OptimizeLightingCharRoot(Transform t)
        {
            string n = t.name;
            if (n == "Asa" || n.StartsWith("Villager -") || n.StartsWith("Silent Husk") || n.StartsWith("Mute Wisp") ||
                n.Contains("Grey Warden") || n.Contains("Crew") || n.Contains("NPC"))
                return true;
            foreach (var mb in t.GetComponents<MonoBehaviour>())
                if (mb != null && OptimizeLightingCharTypes.Contains(mb.GetType().Name)) return true;
            return false;
        }

        /// <summary>Materials used both by "character" and by "world" renderers (as BuildLighting counts them).</summary>
        private static HashSet<Material> OptimizeMixedMaterials()
        {
            var cache = new Dictionary<Transform, bool>();
            var charUse = new HashSet<Material>();
            var worldUse = new HashSet<Material>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                bool isChar = false;
                var visited = new List<Transform>();
                for (var p = r.transform; p != null; p = p.parent)
                {
                    if (cache.TryGetValue(p, out bool known)) { isChar = known; break; }
                    visited.Add(p);
                    if (OptimizeLightingCharRoot(p)) { isChar = true; break; }
                }
                foreach (var v in visited) cache[v] = isChar;
                foreach (var mat in r.sharedMaterials)
                    if (mat != null) (isChar ? charUse : worldUse).Add(mat);
            }
            var mixed = new HashSet<Material>(charUse);
            mixed.IntersectWith(worldUse);
            return mixed;
        }

        // ------------------------------------------------------------------ eligibility

        private static bool OptimizeEligible(MeshRenderer mr, Dictionary<GameObject, OptimizeRef> refs, HashSet<GameObject> animated,
            HashSet<string> exact, out Material mat)
        {
            mat = null;
            var go = mr.gameObject;
            var t = go.transform;
            if (t.parent == null || !go.activeSelf || !mr.enabled) return false;
            if (mr.GetType() != typeof(MeshRenderer)) return false;
            if (refs.TryGetValue(go, out var info) && info.Single) return false;
            if (animated.Contains(go)) return false;
            if (OptimizeNameProtected(go.name, exact)) return false;

            var mf = go.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null || mesh.vertexCount == 0 || mesh.subMeshCount != 1) return false;
            if (mesh.GetTopology(0) != MeshTopology.Triangles) return false;

            var mats = mr.sharedMaterials;
            if (mats == null || mats.Length != 1 || mats[0] == null || mats[0].shader == null) return false;
            mat = mats[0];
            if (System.Array.IndexOf(OptimizeShaders, mat.shader.name) < 0) return false;
            if (mat.renderQueue > 2450) return false; // transparent: per-object sorting matters
            if (mat.HasProperty("_BumpMap") && mat.GetTexture("_BumpMap") != null) return false; // would need tangents

            foreach (var c in go.GetComponents<Component>())
            {
                if (c == null) return false;
                if (c is Transform || c is MeshFilter || c is MeshRenderer || c is Collider || c is Light) continue;
                return false;
            }
            Vector3 s = t.localScale;
            if (Mathf.Abs(s.x) < 1e-4f || Mathf.Abs(s.y) < 1e-4f || Mathf.Abs(s.z) < 1e-4f) return false;
            return true;
        }

        private static bool OptimizeParentOk(Transform parent)
        {
            if (parent == null) return false;
            foreach (var mb in parent.GetComponents<MonoBehaviour>())
            {
                if (mb == null) return false;
                if (!OptimizeParentScripts.Contains(mb.GetType().Name)) return false;
            }
            return true;
        }

        private static string OptimizeKey(MeshRenderer mr, Material mat, Dictionary<GameObject, OptimizeRef> refs, HashSet<Transform> bodies)
        {
            var go = mr.gameObject;
            var parent = go.transform.parent;
            string membership = "";
            if (refs.TryGetValue(go, out var info) && info.Arrays.Count > 0)
            {
                var l = new List<string>(info.Arrays);
                l.Sort(System.StringComparer.Ordinal);
                membership = string.Join(",", l);
            }
            string part = bodies.Contains(parent) ? (go.transform.localPosition.y > 0.88f ? "head" : "torso") : "";
            return parent.GetInstanceID() + "|" + mat.GetInstanceID() + "|" + (int)mr.shadowCastingMode + "|" + mr.receiveShadows + "|" +
                   go.layer + "|" + go.tag + "|" + (int)GameObjectUtility.GetStaticEditorFlags(go) + "|" + (int)mr.lightProbeUsage + "|" +
                   (int)mr.reflectionProbeUsage + "|" + (int)mr.motionVectorGenerationMode + "|" + mr.renderingLayerMask + "|" +
                   (mr.probeAnchor != null ? mr.probeAnchor.GetInstanceID() : 0) + "|" + mr.sortingLayerID + "|" + mr.sortingOrder + "|" +
                   mr.allowOcclusionWhenDynamic + "|" + part + "|" + membership;
        }

        // ------------------------------------------------------------------ merge

        private static bool OptimizeMerge(List<MeshRenderer> parts, Dictionary<GameObject, OptimizeRef> refs,
            Dictionary<string, OptimizeArray> arrays, HashSet<Transform> bodies)
        {
            var first = parts[0];
            var parent = first.transform.parent;
            var mat = first.sharedMaterial;

            // Pivot of the merged object, in the parent's space. Asa's Body: keep head parts above the 0.88 line
            // (PlayerVisual tilts every Body child above it around the neck) and the rest below it.
            Vector3 pivot = Vector3.zero;
            if (bodies.Contains(parent))
            {
                bool head = first.transform.localPosition.y > 0.88f;
                float best = head ? float.MinValue : float.MaxValue;
                foreach (var p in parts)
                {
                    Vector3 lp = p.transform.localPosition;
                    if (head ? lp.y > best : lp.y < best) { best = lp.y; pivot = lp; }
                }
            }
            var toPivot = Matrix4x4.Translate(-pivot);

            // ---- build the combined mesh (no scene changes until it succeeds)
            int total = 0;
            bool anyColor = false;
            foreach (var p in parts)
            {
                var mesh = p.GetComponent<MeshFilter>().sharedMesh;
                total += mesh.vertexCount;
                if (mesh.HasVertexAttribute(VertexAttribute.Color)) anyColor = true;
            }
            if (total > OptimizeMaxMergedVerts) return false;

            var verts = new List<Vector3>(total);
            var norms = new List<Vector3>(total);
            var cols = new List<Color>(anyColor ? total : 0);
            var uvs = new List<Vector4>(total);
            var tris = new List<int>();
            var tmpUv = new List<Vector4>();
            foreach (var p in parts)
            {
                var t = p.transform;
                var mesh = p.GetComponent<MeshFilter>().sharedMesh;
                var v = mesh.vertices;
                if (v == null || v.Length != mesh.vertexCount) return false; // unreadable mesh
                var n = mesh.normals;
                if (n == null || n.Length != v.Length)
                {
                    var tmp = Object.Instantiate(mesh);
                    tmp.RecalculateNormals();
                    n = tmp.normals;
                    Object.DestroyImmediate(tmp);
                }
                var c = anyColor ? mesh.colors : null;
                tmpUv.Clear();
                mesh.GetUVs(0, tmpUv);
                var idx = mesh.GetTriangles(0);

                Matrix4x4 mtx = toPivot * Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale);
                Matrix4x4 nm = mtx.inverse.transpose;
                bool flip = mtx.determinant < 0f;
                int baseV = verts.Count;
                for (int i = 0; i < v.Length; i++)
                {
                    verts.Add(mtx.MultiplyPoint3x4(v[i]));
                    Vector3 nn = nm.MultiplyVector(n[i]);
                    norms.Add(nn.sqrMagnitude > 1e-12f ? nn.normalized : Vector3.up);
                    if (anyColor) cols.Add(c != null && c.Length == v.Length ? c[i] : Color.white);
                    uvs.Add(i < tmpUv.Count ? tmpUv[i] : Vector4.zero);
                }
                for (int i = 0; i + 2 < idx.Length; i += 3)
                {
                    tris.Add(baseV + idx[i]);
                    if (flip) { tris.Add(baseV + idx[i + 2]); tris.Add(baseV + idx[i + 1]); }
                    else { tris.Add(baseV + idx[i + 1]); tris.Add(baseV + idx[i + 2]); }
                }
            }

            var merged = new Mesh { name = "Merged " + parent.name + " " + mat.name };
            if (verts.Count > 65000) merged.indexFormat = IndexFormat.UInt32;
            merged.SetVertices(verts);
            merged.SetNormals(norms);
            if (anyColor) merged.SetColors(cols);
            merged.SetUVs(0, uvs);
            merged.SetTriangles(tris, 0);
            merged.RecalculateBounds();
            SaveMesh(merged, "Merged");

            // ---- scene changes
            var go = new GameObject(first.gameObject.name + " (merged)");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pivot;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.layer = first.gameObject.layer;
            go.tag = first.gameObject.tag;
            GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(first.gameObject));
            go.AddComponent<MeshFilter>().sharedMesh = merged;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = first.shadowCastingMode;
            mr.receiveShadows = first.receiveShadows;
            mr.lightProbeUsage = first.lightProbeUsage;
            mr.reflectionProbeUsage = first.reflectionProbeUsage;
            mr.probeAnchor = first.probeAnchor;
            mr.motionVectorGenerationMode = first.motionVectorGenerationMode;
            mr.allowOcclusionWhenDynamic = first.allowOcclusionWhenDynamic;
            mr.renderingLayerMask = first.renderingLayerMask;
            mr.sortingLayerID = first.sortingLayerID;
            mr.sortingOrder = first.sortingOrder;

            // Re-point whitelisted arrays (bodyRenderers...) at the merged renderer / object.
            var members = new HashSet<GameObject>();
            foreach (var p in parts) members.Add(p.gameObject);
            if (refs.TryGetValue(first.gameObject, out var info))
                foreach (var akey in info.Arrays)
                {
                    if (!arrays.TryGetValue(akey, out var a) || a.Owner == null) continue;
                    var so = new SerializedObject(a.Owner);
                    var prop = so.FindProperty(a.Path);
                    if (prop == null || !prop.isArray) continue;
                    for (int i = 0; i < prop.arraySize; i++)
                    {
                        var e = prop.GetArrayElementAtIndex(i);
                        if (e.propertyType != SerializedPropertyType.ObjectReference) continue;
                        var o = e.objectReferenceValue;
                        if (o == null) continue;
                        GameObject og = o as GameObject;
                        if (og == null) { var oc = o as Component; if (oc != null) og = oc.gameObject; }
                        if (og == null || !members.Contains(og)) continue;
                        e.objectReferenceValue = o is GameObject ? (Object)go : mr;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

            // Remove the merged parts' renderers; drop the object when nothing else lives on it.
            foreach (var p in parts)
            {
                var pgo = p.gameObject;
                var pmf = pgo.GetComponent<MeshFilter>();
                Object.DestroyImmediate(p);
                if (pmf != null) Object.DestroyImmediate(pmf);
                if (pgo.transform.childCount == 0 && pgo.GetComponents<Component>().Length == 1)
                    Object.DestroyImmediate(pgo);
            }
            return true;
        }

        // ------------------------------------------------------------------ shadows

        private static int OptimizeShadows(List<OptimizeRoot> roots)
        {
            int off = 0;
            var done = new HashSet<Renderer>();
            foreach (var root in roots)
            {
                if (root.T == null) continue;
                bool character = root.Group != "Foliage";
                foreach (var r in root.T.GetComponentsInChildren<Renderer>(true))
                    if (done.Add(r) && OptimizeShadowOff(r, character)) off++;
            }
            // Tiny static scenery (pebbles, nails, lashings...): never moves or scales, so safe.
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r != null && r.gameObject.isStatic && done.Add(r) && OptimizeShadowOff(r, false)) off++;
            return off;
        }

        private static bool OptimizeShadowOff(Renderer r, bool character)
        {
            if (r == null || !(r is MeshRenderer || r is SkinnedMeshRenderer)) return false;
            var mode = r.shadowCastingMode;
            if (mode != ShadowCastingMode.On && mode != ShadowCastingMode.TwoSided) return false; // keep ShadowsOnly proxies
            Bounds lb;
            if (r is SkinnedMeshRenderer smr) lb = smr.localBounds;
            else
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) return false;
                lb = mf.sharedMesh.bounds;
            }
            Vector3 ls = r.transform.lossyScale;
            ls = new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));
            // Something scaled to ~0 at build time is probably grown at runtime: leave it.
            if (ls.x < 0.02f || ls.y < 0.02f || ls.z < 0.02f) return false;
            Vector3 size = Vector3.Scale(lb.size, ls);
            float maxDim = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            bool tiny = maxDim < OptimizeTinySize;
            bool decal = false;
            if (character && maxDim < OptimizeDecalMaxSize)
            {
                string n = r.gameObject.name;
                foreach (var k in OptimizeDecalNames)
                    if (n.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0) { decal = true; break; }
            }
            if (!tiny && !decal) return false;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return true;
        }

        private static string OptimizePath(Transform t)
        {
            if (t == null) return "(none)";
            string s = t.name;
            for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
            return s;
        }
    }
}
