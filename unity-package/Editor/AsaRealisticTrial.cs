using System;
using System.Collections.Generic;
using System.IO;
using GodsRhythm.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// Likeness trial: one realistic Asa built entirely by editor code from the four concept pictures.
    /// Shape comes from the pictures' silhouettes (per-part fitted cross-sections), colour from projecting the
    /// pictures onto the parts (baked atlases + derived normal / smoothness / emission maps), hair from a
    /// photo-textured scalp cap plus curled strand cards. Menu: God's Rhythm > Trials > Build Realistic Asa.
    /// It only adds its own root object and its own asset folder; the prototype builder's output is untouched.
    /// </summary>
    public static class AsaRealisticTrial
    {
        public const string RootName = "Asa Realistic Trial";
        public const string AssetDir = "Assets/GodsRhythm/Trials/AsaRealistic";
        private const string TexDir = AssetDir + "/Textures";
        private const string MeshDir = AssetDir + "/Meshes";
        private const string MatDir = AssetDir + "/Materials";
        private const float PlinthTop = 0.13f;
        private const float Fill = 0.62f;     // share of the albedo that is emitted (self-lit)
        private const float BaseDim = 0.62f;  // how much of the albedo still reacts to scene light
        private const float Bump = 0.35f;     // normal-map strength (the maps are derived from picture brightness: keep them gentle)
        private static readonly Vector3 TrialPosition = new Vector3(2.5f, 0f, -24.5f);

        private sealed class TexJob
        {
            public string path; public bool normal, linear, alphaClip, hq; public TextureWrapMode wu, wv; public Texture2D tex;
        }

        private sealed class PartTex { public TexJob albedo, normal, mask, emission; }

        private static readonly List<TexJob> Jobs = new List<TexJob>();
        private static string _step = "start";

        [MenuItem("God's Rhythm/Trials/Build Realistic Asa", priority = 40)]
        public static void Build()
        {
            _step = "start";
            try { BuildInner(); }
            catch (Exception e)
            {
                Debug.LogError("[God's Rhythm] Asa realistic trial FAILED at step \"" + _step + "\": " + e);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AsaRig.Front = AsaRig.Back = AsaRig.SideL = AsaRig.SideR = null; // free the decoded pictures
                Jobs.Clear();
            }
        }

        private static void Step(string what, float progress)
        {
            _step = what;
            EditorUtility.DisplayProgressBar("God's Rhythm: realistic Asa trial", what, progress);
        }

        // ------------------------------------------------------------------ reference pictures

        private static readonly string[] RefNames = { "asa_front.png", "asa_back.png", "asa_side_left.png", "asa_side_right.png" };

        private static bool HasRefs(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;
            foreach (var n in RefNames) if (!File.Exists(Path.Combine(dir, n))) return false;
            return true;
        }

        /// <summary>The folder holding the four Asa pictures: the copy inside the package first, then the repo's concept-art folder.</summary>
        private static string FindRefDir()
        {
            var tried = new List<string>();
            try
            {
                var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(AsaRealisticTrial).Assembly);
                if (pkg != null && !string.IsNullOrEmpty(pkg.resolvedPath))
                {
                    tried.Add(Path.Combine(pkg.resolvedPath, "Editor", "TrialRefs"));
                    tried.Add(Path.Combine(pkg.resolvedPath, "..", "docs", "concept-art", "characters"));
                }
            }
            catch (Exception) { /* fall through to the other guesses */ }
            foreach (var guid in AssetDatabase.FindAssets("AsaRealisticTrial t:MonoScript"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(p) || !p.EndsWith("AsaRealisticTrial.cs")) continue;
                string full = Path.GetFullPath(p);
                string dir = Path.GetDirectoryName(full);
                if (string.IsNullOrEmpty(dir)) continue;
                tried.Add(Path.Combine(dir, "TrialRefs"));
                tried.Add(Path.Combine(dir, "..", "..", "docs", "concept-art", "characters"));
            }
            string project = Directory.GetParent(Application.dataPath).FullName;
            tried.Add(Path.Combine(project, "docs", "concept-art", "characters"));
            tried.Add(Path.Combine(project, "..", "docs", "concept-art", "characters"));
            tried.Add(Path.Combine(project, "..", "gods-rhythm", "docs", "concept-art", "characters"));
            foreach (var t in tried)
                if (HasRefs(t)) return Path.GetFullPath(t);
            throw new FileNotFoundException("the four Asa pictures (asa_front/back/side_left/side_right.png) were not found. Looked in:\n  " + string.Join("\n  ", tried));
        }

        // ------------------------------------------------------------------ assets

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        private static void PrepareFolders()
        {
            if (AssetDatabase.IsValidFolder(AssetDir)) AssetDatabase.DeleteAsset(AssetDir);
            EnsureFolder("Assets", "GodsRhythm");
            EnsureFolder("Assets/GodsRhythm", "Trials");
            EnsureFolder("Assets/GodsRhythm/Trials", "AsaRealistic");
            EnsureFolder(AssetDir, "Textures");
            EnsureFolder(AssetDir, "Meshes");
            EnsureFolder(AssetDir, "Materials");
            Directory.CreateDirectory(AsaImg.ProjectPath(TexDir));
        }

        private static TexJob Png(string name, Color32[] data, int w, int h, bool normal, bool linear, bool alphaClip,
            TextureWrapMode wu, TextureWrapMode wv, bool hq = false)
        {
            var job = new TexJob { path = TexDir + "/" + name + ".png", normal = normal, linear = linear, alphaClip = alphaClip, wu = wu, wv = wv, hq = hq };
            AsaImg.WritePng(job.path, data, w, h);
            Jobs.Add(job);
            return job;
        }

        /// <summary>Bakes one part's photo atlas and derives its normal / smoothness-metal / emission maps.</summary>
        private static PartTex BakePart(string name, int w, int h, Func<float, float, Vector3> p, Func<float, float, Vector3> centre, AsaTexelShader shade,
            float delight, float normalStrength, bool mask, bool allowMetal, bool hasSkin, bool emission, float emitGain, Color emitTint, bool alphaClip, bool hq)
        {
            var atlas = AsaImg.Bake(w, h, p, centre, true, shade);
            if (delight > 0f) AsaImg.Delight(atlas.albedo, w, h, delight);
            var t = new PartTex();
            t.albedo = Png(name + "_Albedo", atlas.albedo, w, h, false, false, alphaClip, TextureWrapMode.Repeat, TextureWrapMode.Clamp, hq);
            t.normal = Png(name + "_Normal", AsaImg.NormalFromAlbedo(atlas.albedo, w, h, normalStrength, true), w, h, true, true, false, TextureWrapMode.Repeat, TextureWrapMode.Clamp);
            if (mask) t.mask = Png(name + "_Mask", AsaImg.MaskFromAlbedo(atlas.albedo, w, h, allowMetal, hasSkin), w, h, false, true, false, TextureWrapMode.Repeat, TextureWrapMode.Clamp);
            if (emission) t.emission = Png(name + "_Emission", AsaImg.EmissionFromAtlas(atlas, emitGain, emitTint), w, h, false, false, false, TextureWrapMode.Repeat, TextureWrapMode.Clamp);
            return t;
        }

        private static Texture2D Tex(TexJob j) { return j != null ? j.tex : null; }
        private static void SetF(Material m, string prop, float v) { if (m.HasProperty(prop)) m.SetFloat(prop, v); }
        private static void SetC(Material m, string prop, Color v) { if (m.HasProperty(prop)) m.SetColor(prop, v); }
        private static void SetT(Material m, string prop, Texture v) { if (m.HasProperty(prop)) m.SetTexture(prop, v); }

        private static Material Lit(string name, Color baseColor, Texture2D albedo, Texture2D normal, float bump, Texture2D mask, float smoothness,
            Texture2D emission, Color emissionColor, bool doubleSided, bool alphaClip, bool specular = false, float fill = Fill)
        {
            // "Self-lit" fill: the pictures already carry soft studio shading, and the game's hard sun + bloom +
            // high exposure bleach a plain Lit surface. So the base colour is turned down and part of the albedo
            // is emitted instead: he reads like the picture from any sun angle and the shadow side never goes black.
            Color lit = baseColor;
            if (fill > 0f)
            {
                baseColor = new Color(baseColor.r * BaseDim, baseColor.g * BaseDim, baseColor.b * BaseDim, baseColor.a);
                if (emission == null && albedo != null) { emission = albedo; emissionColor = new Color(lit.r * fill, lit.g * fill, lit.b * fill, 1f); }
                else if (emission == null) emissionColor = new Color(emissionColor.r + lit.r * fill, emissionColor.g + lit.g * fill, emissionColor.b + lit.b * fill, 1f);
            }
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null)
            {
                Debug.LogError("[God's Rhythm] Asa realistic trial: shader \"Universal Render Pipeline/Lit\" not found; using Standard (is URP installed?).");
                sh = Shader.Find("Standard");
            }
            var m = new Material(sh) { name = name };
            SetC(m, "_BaseColor", baseColor);
            SetC(m, "_Color", baseColor);
            if (albedo != null) { SetT(m, "_BaseMap", albedo); SetT(m, "_MainTex", albedo); }
            if (normal != null)
            {
                SetT(m, "_BumpMap", normal);
                SetF(m, "_BumpScale", bump);
                m.EnableKeyword("_NORMALMAP");
            }
            if (mask != null)
            {
                SetT(m, "_MetallicGlossMap", mask);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                SetF(m, "_Metallic", 1f);
                SetF(m, "_Smoothness", 1f);
                SetF(m, "_SmoothnessTextureChannel", 0f);
            }
            else
            {
                SetF(m, "_Metallic", 0f);
                SetF(m, "_Smoothness", smoothness);
                SetF(m, "_Glossiness", smoothness);
            }
            if (emission != null || emissionColor.maxColorComponent > 0.0001f)
            {
                if (emission != null) SetT(m, "_EmissionMap", emission);
                SetC(m, "_EmissionColor", emissionColor);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            // no environment reflections anywhere (they tint him sky/grass colour); highlights only where asked
            SetF(m, "_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            SetF(m, "_SpecularHighlights", specular ? 1f : 0f);
            if (specular) m.DisableKeyword("_SPECULARHIGHLIGHTS_OFF"); else m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            if (doubleSided)
            {
                SetF(m, "_Cull", (float)CullMode.Off);
                m.doubleSidedGI = true;
            }
            if (alphaClip)
            {
                SetF(m, "_AlphaClip", 1f);
                SetF(m, "_Cutoff", 0.4f);
                SetF(m, "_AlphaToMask", 1f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetOverrideTag("RenderType", "TransparentCutout");
                m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            AssetDatabase.CreateAsset(m, MatDir + "/" + name + ".mat");
            return m;
        }

        private static int _tris;

        private static Mesh Save(Mesh mesh)
        {
            for (int i = 0; i < mesh.subMeshCount; i++) _tris += (int)(mesh.GetIndexCount(i) / 3);
            AssetDatabase.CreateAsset(mesh, MeshDir + "/" + mesh.name + ".asset");
            return mesh;
        }

        private static GameObject Part(string name, Transform parent, Vector3 localPos, Mesh mesh, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            if (mesh != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats;
            }
            return go;
        }

        private static Vector3 Wp(float x, float y, float z) { return AsaRig.W(new Vector3(x, y, z)); }

        // ------------------------------------------------------------------ the build

        private static void BuildInner()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            _tris = 0;
            Jobs.Clear();

            Step("find and load the reference pictures", 0.02f);
            string refDir = FindRefDir();
            AsaRig.Front = AsaImg.Load(Path.Combine(refDir, RefNames[0]), "front");
            AsaRig.Back = AsaImg.Load(Path.Combine(refDir, RefNames[1]), "back");
            AsaRig.SideL = AsaImg.Load(Path.Combine(refDir, RefNames[2]), "side_left");
            AsaRig.SideR = AsaImg.Load(Path.Combine(refDir, RefNames[3]), "side_right");
            var front = AsaRig.Front;
            float headPx = AsaHead.ChinY - front.top;
            float heads = headPx > 1f ? (AsaRig.SOLE - front.top) / headPx : 0f;
            string measure = string.Format(
                "pictures {0}x{1}; figure masks (ref px) front x{2}-{3} y{4}-{5}, back x{6}-{7} y{8}-{9}, left x{10}-{11} y{12}-{13}, right x{14}-{15} y{16}-{17}; {18:0.0} heads tall",
                front.w, front.h, front.left, front.right, front.top, front.bottom,
                AsaRig.Back.left, AsaRig.Back.right, AsaRig.Back.top, AsaRig.Back.bottom,
                AsaRig.SideL.left, AsaRig.SideL.right, AsaRig.SideL.top, AsaRig.SideL.bottom,
                AsaRig.SideR.left, AsaRig.SideR.right, AsaRig.SideR.top, AsaRig.SideR.bottom, heads);
            if (front.bottom - front.top < 900 || front.right - front.left < 200)
                Debug.LogWarning("[God's Rhythm] Asa realistic trial: the front picture's mask looks wrong (" + measure + "); continuing with the measured landmarks.");

            Step("remove the previous trial", 0.05f);
            var scene = SceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
                if (go != null && go.name == RootName) UnityEngine.Object.DestroyImmediate(go);
            PrepareFolders();

            // ---------------- shape from the silhouettes
            Step("fit the body parts to the silhouettes", 0.08f);
            var torso = AsaBody.Torso();
            var cowl = AsaBody.Cowl();
            var legL = AsaBody.LegL();
            var legR = AsaBody.LegR();
            var armL = AsaBody.ArmL();
            var armR = AsaBody.ArmR();
            var cape = new AsaCape();
            var head = new AsaHead();
            var cap = new AsaHairCap();
            int snapped = legL.front.SnapToMask(front, 1000f, 1508f, 12) + legR.front.SnapToMask(front, 1000f, 1508f, 12);
            float[] reach = AsaHairWork.HairReach(front, cap);

            Vector3 up = new Vector3(0f, PlinthTop, 0f);
            Vector3 pvHead = Wp(AsaHead.CXH, AsaHead.NeckY, AsaHead.ZH);
            Vector3 pvTorso = Wp(AsaRig.CX, 640f, 0f);
            Vector3 pvCloak = Wp(AsaRig.CX, 300f, -60f);
            Vector3 pvArmL = Wp(652f, 392f, -4f);
            Vector3 pvArmR = Wp(356f, 392f, -4f);
            Vector3 pvLegL = Wp(567f, 880f, 0f);
            Vector3 pvLegR = Wp(446f, 880f, 0f);
            Vector3 pvStaff = Wp(AsaStaff.AxisX(AsaStaff.GripY), AsaStaff.GripY, AsaStaff.ZS);

            Step("build the meshes", 0.12f);
            Mesh mTorso = AsaRig.SurfaceMesh("AsaTorso", torso.P, torso.Centre, 96, 140, true, pvTorso);
            Mesh mCowl = AsaRig.SurfaceMesh("AsaCowl", cowl.P, cowl.Centre, 96, 40, true, pvCloak);
            Mesh mCape = AsaRig.SurfaceMesh("AsaCape", cape.P, cape.Centre, 160, 90, true, pvCloak);
            Mesh mArmL = AsaRig.SurfaceMesh("AsaArmL", armL.P, armL.Centre, 48, 90, true, pvArmL);
            Mesh mArmR = AsaRig.SurfaceMesh("AsaArmR", armR.P, armR.Centre, 48, 90, true, pvArmR);
            Mesh mLegL = AsaRig.SurfaceMesh("AsaLegL", legL.P, legL.Centre, 56, 120, true, pvLegL);
            Mesh mLegR = AsaRig.SurfaceMesh("AsaLegR", legR.P, legR.Centre, 56, 120, true, pvLegR);
            Mesh mHead = AsaRig.SurfaceMesh("AsaHead", head.P, head.Centre, 200, 190, true, pvHead);
            Mesh mCap = AsaRig.SurfaceMesh("AsaHairCap", cap.P, cap.Centre, 96, 80, true, pvHead);
            Step("grow the hair strands", 0.18f);
            Mesh mStrands = AsaHairWork.BuildStrands(cap, reach, pvHead, 1500, 14);
            Mesh mBrows = AsaHairWork.BuildBrowsAndLashes(head, pvHead);
            Mesh mEyes = AsaHairWork.BuildEyes(head, pvHead);
            Step("build the staff", 0.2f);
            Mesh mStaff = AsaStaff.Build(pvStaff);
            Mesh mPlinth = AsaStaff.BuildPlinth(PlinthTop);

            // ---------------- photo projection
            Color black = Color.black;
            Color fillTint = new Color(Fill, Fill, Fill, 1f);
            Step("project the pictures: head", 0.24f);
            var tHead = BakePart("AsaHead", 2048, 2048, head.P, head.Centre, head.Shade, 0.22f, 0.8f, false, false, true, true, 0.35f, new Color(Fill + 0.03f, Fill, Fill, 1f), false, true);
            Step("project the pictures: torso", 0.34f);
            var tTorso = BakePart("AsaTorso", 2048, 2048, torso.P, torso.Centre, torso.Shade, 0.3f, 2f, true, true, false, true, 1.2f, fillTint, true, true);
            Step("project the pictures: cowl and cape", 0.44f);
            var tCowl = BakePart("AsaCowl", 1024, 1024, cowl.P, cowl.Centre, cowl.Shade, 0.3f, 2f, true, true, false, false, 0f, black, false, false);
            var tCape = BakePart("AsaCape", 1024, 1024, cape.P, cape.Centre, cape.Shade, 0.3f, 2f, false, false, false, false, 0f, black, true, false);
            Step("project the pictures: arms", 0.52f);
            var tArmL = BakePart("AsaArmL", 1024, 1024, armL.P, armL.Centre, armL.Shade, 0.3f, 1.6f, true, false, true, false, 0f, black, false, false);
            var tArmR = BakePart("AsaArmR", 1024, 1024, armR.P, armR.Centre, armR.Shade, 0.3f, 1.6f, true, false, true, false, 0f, black, false, false);
            Step("project the pictures: legs", 0.6f);
            var tLegL = BakePart("AsaLegL", 1024, 1024, legL.P, legL.Centre, legL.Shade, 0.3f, 2f, true, false, false, false, 0f, black, false, false);
            var tLegR = BakePart("AsaLegR", 1024, 1024, legR.P, legR.Centre, legR.Shade, 0.3f, 2f, true, false, false, false, 0f, black, false, false);
            Step("project the pictures: hair", 0.68f);
            var tCap = BakePart("AsaHairCap", 1024, 1024, cap.P, cap.Centre, cap.Shade, 0.15f, 1.5f, false, false, false, false, 0f, black, true, false);
            Step("make the hair, eye and bark textures", 0.72f);
            Color hairCol = AsaImg.MeanColor(front, 440f, 28f, 580f, 70f, new Color(0.50f, 0.26f, 0.13f));
            hairCol = new Color(Mathf.Clamp01(hairCol.r * 1.15f), Mathf.Clamp01(hairCol.g * 0.95f), Mathf.Clamp01(hairCol.b * 0.75f), 1f);
            AsaHairWork.StrandTexture(hairCol, 512, out Color32[] strandAlbedo, out Color32[] strandNormal);
            var jStrandA = Png("AsaHairStrand_Albedo", strandAlbedo, 512, 512, false, false, true, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
            var jStrandN = Png("AsaHairStrand_Normal", strandNormal, 512, 512, true, true, false, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
            var jEyes = Png("AsaEyes_Albedo", AsaHairWork.EyeTexture(front, 512, 128), 512, 128, false, false, true, TextureWrapMode.Clamp, TextureWrapMode.Clamp, true);
            var bark = AsaStaff.BarkTexture(front, 64, 512);
            var jBarkA = Png("AsaStaffBark_Albedo", bark, 64, 512, false, false, false, TextureWrapMode.Mirror, TextureWrapMode.Mirror);
            var jBarkN = Png("AsaStaffBark_Normal", AsaImg.NormalFromAlbedo(bark, 64, 512, 5f, false), 64, 512, true, true, false, TextureWrapMode.Mirror, TextureWrapMode.Mirror);

            Step("import the textures", 0.78f);
            AssetDatabase.Refresh();
            for (int i = 0; i < Jobs.Count; i++)
            {
                var j = Jobs[i];
                EditorUtility.DisplayProgressBar("God's Rhythm: realistic Asa trial", "import " + Path.GetFileName(j.path), 0.78f + 0.12f * i / Jobs.Count);
                _step = "import texture " + j.path;
                j.tex = AsaImg.Import(j.path, j.normal, j.linear, j.alphaClip, j.wu, j.wv, 2048, j.hq);
            }

            // ---------------- materials
            Step("create the materials", 0.9f);
            Color white = Color.white;
            // Skin, cloth and hair: matte, no highlights. Leather / bronze parts: mild highlights through their masks.
            var matHead = Lit("AsaSkinHead", white, Tex(tHead.albedo), Tex(tHead.normal), Bump, null, 0.1f, Tex(tHead.emission), white, false, false);
            var matTorso = Lit("AsaTunic", white, Tex(tTorso.albedo), Tex(tTorso.normal), Bump, Tex(tTorso.mask), 0.06f, Tex(tTorso.emission), white, true, true, true);
            var matCowl = Lit("AsaCowl", white, Tex(tCowl.albedo), Tex(tCowl.normal), Bump, Tex(tCowl.mask), 0.06f, null, black, true, false, true);
            var matCape = Lit("AsaCape", white, Tex(tCape.albedo), Tex(tCape.normal), Bump, null, 0.05f, null, black, true, true);
            var matArmL = Lit("AsaArmL", white, Tex(tArmL.albedo), Tex(tArmL.normal), Bump, Tex(tArmL.mask), 0.1f, null, black, false, false, true);
            var matArmR = Lit("AsaArmR", white, Tex(tArmR.albedo), Tex(tArmR.normal), Bump, Tex(tArmR.mask), 0.1f, null, black, false, false, true);
            var matLegL = Lit("AsaLegL", white, Tex(tLegL.albedo), Tex(tLegL.normal), Bump, Tex(tLegL.mask), 0.1f, null, black, false, false, true);
            var matLegR = Lit("AsaLegR", white, Tex(tLegR.albedo), Tex(tLegR.normal), Bump, Tex(tLegR.mask), 0.1f, null, black, false, false, true);
            var matCap = Lit("AsaHairCap", white, Tex(tCap.albedo), Tex(tCap.normal), Bump * 0.6f, null, 0.08f, null, black, true, true);
            var matStrand = Lit("AsaHairStrands", white, jStrandA.tex, jStrandN.tex, Bump * 0.6f, null, 0.08f, null, black, true, true);
            var matBrow = Lit("AsaBrowsLashes", new Color(0.30f, 0.20f, 0.15f, 1f), jStrandA.tex, null, 1f, null, 0.05f, null, black, true, true);
            var matEyes = Lit("AsaEyes", white, jEyes.tex, null, 1f, null, 0.8f, null, black, false, true, true, 0.5f);
            var matBark = Lit("AsaStaffBark", white, jBarkA.tex, jBarkN.tex, Bump, null, 0.08f, null, black, false, false);
            var matGlow = Lit("AsaStaffGlow", new Color(0.55f, 0.9f, 1f, 1f), null, null, 1f, null, 0.3f, null, new Color(0.25f, 1.1f, 1.3f, 1f), false, false, false, 0.3f);
            var matLeaf = Lit("AsaStaffLeaf", new Color(0.55f, 0.72f, 0.28f, 1f), null, null, 1f, null, 0.05f, null, black, true, false);
            var matStone = Lit("AsaPlinthStone", new Color(0.50f, 0.50f, 0.48f, 1f), null, null, 1f, null, 0.1f, null, black, false, false, false, 0f);
            Step("save the meshes", 0.93f);
            foreach (var m in new[] { mTorso, mCowl, mCape, mArmL, mArmR, mLegL, mLegR, mHead, mCap, mStrands, mBrows, mEyes, mStaff, mPlinth }) Save(m);

            // ---------------- the scene object
            Step("place the trial in the scene", 0.96f);
            Physics.SyncTransforms();
            float groundY = TrialPosition.y;
            if (Physics.Raycast(new Vector3(TrialPosition.x, 400f, TrialPosition.z), Vector3.down, out RaycastHit hit, 1200f, ~0, QueryTriggerInteraction.Ignore))
                groundY = hit.point.y;
            else
                Debug.LogWarning("[God's Rhythm] Asa realistic trial: no ground found under the trial spot; placing it at y = 0.");

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = new Vector3(TrialPosition.x, groundY, TrialPosition.z);
            root.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // the model is authored facing +Z; turn it to face -Z
            var rt = root.transform;

            Part("Plinth", rt, Vector3.zero, mPlinth, matStone);
            var goHead = Part("Head", rt, pvHead + up, mHead, matHead);
            Part("Eyes", goHead.transform, Vector3.zero, mEyes, matEyes);
            Part("BrowsLashes", goHead.transform, Vector3.zero, mBrows, matBrow);
            var goHair = Part("Hair", rt, pvHead + up, mCap, matCap);
            Part("Strands", goHair.transform, Vector3.zero, mStrands, matStrand);
            var goTorso = Part("Torso", rt, pvTorso + up, mTorso, matTorso);
            Part("ArmL", rt, pvArmL + up, mArmL, matArmL);
            Part("ArmR", rt, pvArmR + up, mArmR, matArmR);
            Part("LegL", rt, pvLegL + up, mLegL, matLegL);
            Part("LegR", rt, pvLegR + up, mLegR, matLegR);
            var goCloak = Part("Cloak", rt, pvCloak + up, mCape, matCape);
            Part("Cowl", goCloak.transform, Vector3.zero, mCowl, matCowl);
            var goStaff = Part("Staff", rt, pvStaff + up, mStaff, matBark, matGlow, matLeaf);

            var crystal = new GameObject("Crystal Light");
            crystal.transform.SetParent(goStaff.transform, false);
            crystal.transform.localPosition = AsaRig.W(AsaStaff.CrystalPx) - pvStaff + new Vector3(0f, 0f, 0.05f);
            var cl = crystal.AddComponent<Light>();
            cl.type = LightType.Point; cl.color = new Color(0.45f, 0.95f, 1f); cl.intensity = 0.5f; cl.range = 0.9f; cl.shadows = LightShadows.None;

            // No key / rim lights: with the self-lit materials they only added to the blow-out in the game's sun and bloom.

            var idle = root.AddComponent<TrialIdle>();
            idle.torso = goTorso.transform;
            idle.head = goHead.transform;
            idle.headFollowers = new[] { goHair.transform };
            idle.breathFollowers = new Transform[0];

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;

            Debug.Log(string.Format(
                "[God's Rhythm] Asa realistic trial: {0} triangles, {1} textures, {2:0.0}s; ground y {3:0.00}; {4}; leg outline rows snapped to the silhouette: {5}; hair reach {6:0}-{7:0} px; assets in {8}",
                _tris, Jobs.Count, clock.Elapsed.TotalSeconds, groundY, measure, snapped, Min(reach), Max(reach), AssetDir));
        }

        private static float Min(float[] a) { float m = float.MaxValue; foreach (var v in a) if (v < m) m = v; return m; }
        private static float Max(float[] a) { float m = float.MinValue; foreach (var v in a) if (v > m) m = v; return m; }
    }
}
