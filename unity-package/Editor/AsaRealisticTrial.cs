using System;
using System.Collections.Generic;
using System.IO;
using GodsRhythm.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// Likeness trial: one stylised-realistic Asa built entirely by editor code from the four concept pictures.
    /// Shape comes from the pictures' silhouettes (per-part fitted cross-sections, head slightly enlarged), colour
    /// from projecting the pictures onto the parts and then repainting the atlases into clean flat tones, hair from
    /// a painted scalp cap plus chunky solid curl locks. Everything is lit and outlined by the game's own
    /// "GodsRhythm/Toon" shader so he belongs in the cel-shaded world.
    /// Menu: God's Rhythm > Trials > Build Realistic Asa. It only adds its own root object and its own asset
    /// folder; the prototype builder's output is untouched.
    /// </summary>
    public static class AsaRealisticTrial
    {
        public const string RootName = "Asa Realistic Trial";
        public const string AssetDir = "Assets/GodsRhythm/Trials/AsaRealistic";
        private const string TexDir = AssetDir + "/Textures";
        private const string MeshDir = AssetDir + "/Meshes";
        private const string MatDir = AssetDir + "/Materials";
        private const float HeadScale = 1.13f;     // stylisation: about 6 heads tall instead of 6.9
        private const float OutlineWidth = 0.75f;  // thin and soft (the builder caps character outlines at 1.15)
        private static readonly Color OutlineColor = new Color(0.30f, 0.19f, 0.14f, 1f); // a soft brown
        private static readonly Vector3 TrialPosition = new Vector3(2.5f, 0f, -24.5f);

        private sealed class TexJob
        {
            public string path; public bool hq; public TextureWrapMode wu, wv; public Texture2D tex;
        }

        private sealed class PartTex { public TexJob albedo, emission; }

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

        private static TexJob Png(string name, Color32[] data, int w, int h, TextureWrapMode wu, TextureWrapMode wv, bool hq = false)
        {
            var job = new TexJob { path = TexDir + "/" + name + ".png", wu = wu, wv = wv, hq = hq };
            AsaImg.WritePng(job.path, data, w, h);
            Jobs.Add(job);
            return job;
        }

        private const int Cloth = 0, ArmSkin = 1, Face = 2, HairPaint = 3;

        /// <summary>
        /// Bakes one part's photo atlas and repaints it soft: baked shading flattened, skin lifted to a fair peach
        /// (where the part has skin), hair brought up to the painted auburn, then the painterly pass (grain removed,
        /// tones melted into smooth gradients, design lines kept crisp, a brightness lift for the game's grade).
        /// </summary>
        private static PartTex BakePart(string name, int w, int h, Func<float, float, Vector3> p, Func<float, float, Vector3> centre, AsaTexelShader shade,
            int kind, Color skinTarget, Color hairMid, bool emission, bool hq)
        {
            var atlas = AsaImg.Bake(w, h, p, centre, true, shade);
            AsaImg.Delight(atlas.albedo, w, h, 0.6f);
            if (kind == ArmSkin || kind == Face) AsaImg.LiftSkin(atlas.albedo, skinTarget, 0.18f, kind == Face);
            if (kind == HairPaint) AsaImg.MatchMean(atlas.albedo, hairMid, 0.85f);
            int big = w >= 2048 ? 1 : 0;
            if (kind == Face) AsaImg.Painterly(atlas.albedo, w, h, 1 + big, 3, 30f, 8f, 0f, 0.95f, 1.1f, true);
            else if (kind == ArmSkin) AsaImg.Painterly(atlas.albedo, w, h, 2 + big, 3, 26f, 8f, 0f, 1f, 1.15f, true);
            else if (kind == HairPaint) AsaImg.Painterly(atlas.albedo, w, h, 3, 3, 30f, 8f, 0f, 1.05f, 1f, true);
            else AsaImg.Painterly(atlas.albedo, w, h, 2 + big, 2, 22f, 8f, 0.1f, 1.08f, 1.25f, true);
            var t = new PartTex();
            t.albedo = Png(name + "_Albedo", atlas.albedo, w, h, TextureWrapMode.Repeat, TextureWrapMode.Clamp, hq);
            if (emission) t.emission = Png(name + "_Emission", AsaImg.EmissionFromAtlas(atlas, 1f, Color.black), w, h, TextureWrapMode.Repeat, TextureWrapMode.Clamp);
            return t;
        }
        private static Texture2D Tex(TexJob j) { return j != null ? j.tex : null; }
        private static void SetF(Material m, string prop, float v) { if (m.HasProperty(prop)) m.SetFloat(prop, v); }
        private static void SetC(Material m, string prop, Color v) { if (m.HasProperty(prop)) m.SetColor(prop, v); }
        private static void SetT(Material m, string prop, Texture v) { if (m.HasProperty(prop)) m.SetTexture(prop, v); }

        /// <summary>
        /// A material on the game's own cel shader ("GodsRhythm/Toon": base map, lit / shade band, rim, emission,
        /// inverted-hull outline), so the trial is lit and outlined exactly like the rest of the world.
        /// </summary>
        private static Material Toon(string name, Color baseColor, Texture2D albedo, Color shade, bool outline,
            Texture2D emission, Color emissionColor, float bandSoftness = 0.28f, float rim = 0.12f, float outlineWidth = OutlineWidth)
        {
            var sh = Shader.Find("GodsRhythm/Toon");
            if (sh == null || ShaderUtil.ShaderHasError(sh))
            {
                Debug.LogWarning("[God's Rhythm] Asa realistic trial: shader \"GodsRhythm/Toon\" missing or has errors; using URP Lit for " + name + ".");
                sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            }
            var m = new Material(sh) { name = name };
            SetC(m, "_BaseColor", baseColor);
            SetC(m, "_Color", baseColor);
            if (albedo != null) { SetT(m, "_BaseMap", albedo); SetT(m, "_MainTex", albedo); }
            SetC(m, "_ShadeColor", new Color(baseColor.r * shade.r, baseColor.g * shade.g, baseColor.b * shade.b, 1f));
            SetF(m, "_UseVertexColor", 0f);
            SetF(m, "_BandThreshold", 0.5f);
            SetF(m, "_BandSoftness", bandSoftness);
            SetF(m, "_OutlineEnabled", outline ? 1f : 0f);
            SetC(m, "_OutlineColor", OutlineColor);
            SetF(m, "_OutlineWidth", outlineWidth);
            SetF(m, "_RimStrength", rim);
            SetF(m, "_SkyRim", 0.2f);
            SetF(m, "_AmbientStrength", 0.5f);
            SetC(m, "_SpecColor", Color.black);
            SetF(m, "_PaintStrength", 0f);
            SetF(m, "_ShadingStyle", 0f);
            if (emission != null) SetT(m, "_EmissionMap", emission);
            SetC(m, "_EmissionColor", emissionColor);
            // only matter on the URP Lit fallback
            SetF(m, "_Smoothness", 0.05f);
            SetF(m, "_Metallic", 0f);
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
            string measure = string.Format("pictures {0}x{1}; front figure mask (ref px) x{2}-{3} y{4}-{5}", front.w, front.h, front.left, front.right, front.top, front.bottom);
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

            Vector3 pvHead = Wp(AsaHead.CXH, AsaHead.NeckY, AsaHead.ZH);
            Vector3 pvTorso = Wp(AsaRig.CX, 640f, 0f);
            Vector3 pvCloak = Wp(AsaRig.CX, 300f, -60f);
            Vector3 pvArmL = Wp(652f, 392f, -4f);
            Vector3 pvArmR = Wp(356f, 392f, -4f);
            Vector3 pvLegL = Wp(567f, 880f, 0f);
            Vector3 pvLegR = Wp(446f, 880f, 0f);
            Vector3 pvStaff = Wp(AsaStaff.AxisX(AsaStaff.GripY), AsaStaff.GripY, AsaStaff.ZS);

            Step("build the meshes", 0.12f);
            Mesh mTorso = AsaRig.SurfaceMesh("AsaTorso", torso.P, torso.Centre, 104, 128, true, pvTorso);
            Mesh mCowl = AsaRig.SurfaceMesh("AsaCowl", cowl.P, cowl.Centre, 88, 40, true, pvCloak);
            Mesh mCape = AsaRig.SurfaceMesh("AsaCape", cape.P, cape.Centre, 112, 64, true, pvCloak);
            Mesh mArmL = AsaRig.SurfaceMesh("AsaArmL", armL.P, armL.Centre, 44, 84, true, pvArmL);
            Mesh mArmR = AsaRig.SurfaceMesh("AsaArmR", armR.P, armR.Centre, 44, 84, true, pvArmR);
            Mesh mLegL = AsaRig.SurfaceMesh("AsaLegL", legL.P, legL.Centre, 56, 116, true, pvLegL);
            Mesh mLegR = AsaRig.SurfaceMesh("AsaLegR", legR.P, legR.Centre, 56, 116, true, pvLegR);
            Mesh mHead = AsaRig.SurfaceMesh("AsaHead", head.P, head.Centre, 140, 140, true, pvHead);
            Mesh mCap = AsaRig.SurfaceMesh("AsaHairCap", cap.P, cap.Centre, 96, 60, true, pvHead);
            Step("shape the hair locks", 0.18f);
            Mesh mLocks = AsaHairWork.BuildLocks(cap, reach, pvHead, 210, 14, 8);
            Mesh mBrows = AsaHairWork.BuildBrows(head, pvHead);
            Mesh mEyes = AsaHairWork.BuildEyes(head, pvHead);
            Step("build the staff", 0.2f);
            Mesh mStaff = AsaStaff.Build(pvStaff);

            // ---------------- photo projection, then repainting
            // Skin target: a fair, soft peach, leaning on the picture's own lit skin (chin / upper lip, clear of scale marks).
            Color skinPic = AsaImg.MeanColor(front, 486f, 197f, 530f, 214f, new Color(0.86f, 0.66f, 0.54f));
            Color skin = new Color(
                Mathf.Clamp01(Mathf.Lerp(skinPic.r * 1.15f, 0.97f, 0.6f)),
                Mathf.Clamp01(Mathf.Lerp(skinPic.g * 1.15f, 0.80f, 0.6f)),
                Mathf.Clamp01(Mathf.Lerp(skinPic.b * 1.15f, 0.70f, 0.6f)), 1f);
            // Hair palette: warm auburn / chestnut, as in the picture.
            Color hairMid = new Color(0.55f, 0.30f, 0.16f, 1f), hairLight = new Color(0.78f, 0.50f, 0.28f, 1f), hairShadow = new Color(0.32f, 0.16f, 0.09f, 1f);
            Step("project and repaint: head", 0.24f);
            var tHead = BakePart("AsaHead", 2048, 2048, head.P, head.Centre, head.Shade, Face, skin, hairMid, true, true);
            Step("project and repaint: torso", 0.34f);
            var tTorso = BakePart("AsaTorso", 2048, 2048, torso.P, torso.Centre, torso.Shade, Cloth, skin, hairMid, true, true);
            Step("project and repaint: cowl and cape", 0.44f);
            var tCowl = BakePart("AsaCowl", 1024, 1024, cowl.P, cowl.Centre, cowl.Shade, Cloth, skin, hairMid, false, false);
            var tCape = BakePart("AsaCape", 1024, 1024, cape.P, cape.Centre, cape.Shade, Cloth, skin, hairMid, false, false);
            Step("project and repaint: arms", 0.52f);
            var tArmL = BakePart("AsaArmL", 1024, 1024, armL.P, armL.Centre, armL.Shade, ArmSkin, skin, hairMid, false, false);
            var tArmR = BakePart("AsaArmR", 1024, 1024, armR.P, armR.Centre, armR.Shade, ArmSkin, skin, hairMid, false, false);
            Step("project and repaint: legs", 0.6f);
            var tLegL = BakePart("AsaLegL", 1024, 1024, legL.P, legL.Centre, legL.Shade, Cloth, skin, hairMid, false, false);
            var tLegR = BakePart("AsaLegR", 1024, 1024, legR.P, legR.Centre, legR.Shade, Cloth, skin, hairMid, false, false);
            Step("project and repaint: hair", 0.68f);
            var tCap = BakePart("AsaHairCap", 1024, 1024, cap.P, cap.Centre, cap.Shade, HairPaint, skin, hairMid, false, false);

            Step("paint the hair, eye, crystal and bark textures", 0.72f);
            var jLock = Png("AsaHairLock_Albedo", AsaHairWork.LockTexture(hairMid, hairShadow, hairLight, 128, 256), 128, 256, TextureWrapMode.Repeat, TextureWrapMode.Clamp);
            Color irisPic = AsaImg.MeanColor(front, AsaHead.EyeR.x - 5f, 130f, AsaHead.EyeR.x + 5f, 137f, new Color(0.25f, 0.5f, 0.8f));
            Color iris = Color.Lerp(irisPic, new Color(0.24f, 0.56f, 0.90f, 1f), 0.65f);
            var jEyes = Png("AsaEyes_Albedo", AsaHairWork.EyeTexture(iris, 512, 128), 512, 128, TextureWrapMode.Clamp, TextureWrapMode.Clamp, true);
            var bark = AsaStaff.BarkTexture(front, 64, 512);
            AsaImg.Painterly(bark, 64, 512, 2, 2, 26f, 6f, 0f, 1.05f, 1.5f, false);
            var jBark = Png("AsaStaffBark_Albedo", bark, 64, 512, TextureWrapMode.Mirror, TextureWrapMode.Mirror);
            var gem = new Color32[4 * 64];
            for (int gy = 0; gy < 64; gy++)
            {
                Color gc = Color.Lerp(new Color(0.30f, 0.80f, 0.95f, 1f), new Color(0.96f, 1f, 1f, 1f), AsaImg.Smooth(0.1f, 0.95f, gy / 63f));
                for (int gx = 0; gx < 4; gx++) gem[gy * 4 + gx] = new Color32((byte)(gc.r * 255f), (byte)(gc.g * 255f), (byte)(gc.b * 255f), 255);
            }
            var jGem = Png("AsaStaffCrystal_Albedo", gem, 4, 64, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
            Step("import the textures", 0.78f);
            AssetDatabase.Refresh();
            for (int i = 0; i < Jobs.Count; i++)
            {
                var j = Jobs[i];
                EditorUtility.DisplayProgressBar("God's Rhythm: realistic Asa trial", "import " + Path.GetFileName(j.path), 0.78f + 0.12f * i / Jobs.Count);
                _step = "import texture " + j.path;
                j.tex = AsaImg.Import(j.path, false, false, false, j.wu, j.wv, 2048, j.hq);
            }

            // ---------------- toon materials (the game's own cel shader)
            Step("create the materials", 0.9f);
            Color white = Color.white, black = Color.black;
            // Gentle shade colours close to the lit colour and a wide, soft terminator: a painted-film look.
            Color skinShade = new Color(0.90f, 0.78f, 0.78f);    // gentle rosy
            Color clothShade = new Color(0.74f, 0.77f, 0.90f);   // soft cool
            Color leatherShade = new Color(0.78f, 0.72f, 0.76f);
            Color hairShade = new Color(0.80f, 0.68f, 0.68f);
            var matHead = Toon("AsaSkinHead", white, Tex(tHead.albedo), skinShade, true, Tex(tHead.emission), new Color(0.35f, 0.35f, 0.35f, 1f), 0.36f, 0.08f, 0.5f);
            var matTorso = Toon("AsaTunic", white, Tex(tTorso.albedo), clothShade, true, Tex(tTorso.emission), new Color(1.6f, 1.6f, 1.6f, 1f));
            var matCowl = Toon("AsaCowl", white, Tex(tCowl.albedo), clothShade, true, null, black);
            var matCape = Toon("AsaCape", white, Tex(tCape.albedo), clothShade, true, null, black);
            var matArmL = Toon("AsaArmL", white, Tex(tArmL.albedo), skinShade, true, null, black, 0.32f);
            var matArmR = Toon("AsaArmR", white, Tex(tArmR.albedo), skinShade, true, null, black, 0.32f);
            var matLegL = Toon("AsaLegL", white, Tex(tLegL.albedo), leatherShade, true, null, black);
            var matLegR = Toon("AsaLegR", white, Tex(tLegR.albedo), leatherShade, true, null, black);
            var matCap = Toon("AsaHairCap", white, Tex(tCap.albedo), hairShade, true, null, black, 0.3f, 0.1f, 0.6f);
            // no outline between the curls: the silhouette line comes from the cap and the head behind them
            var matLocks = Toon("AsaHairStrands", white, jLock.tex, hairShade, false, null, black, 0.32f, 0.15f);
            var matBrow = Toon("AsaBrowsLashes", new Color(0.36f, 0.21f, 0.13f, 1f), null, new Color(0.85f, 0.8f, 0.82f), false, null, black);
            var matEyes = Toon("AsaEyes", white, jEyes.tex, new Color(0.9f, 0.9f, 0.95f), false, jEyes.tex, new Color(0.15f, 0.15f, 0.15f, 1f), 0.3f, 0f);
            var matBark = Toon("AsaStaffBark", white, jBark.tex, leatherShade, true, null, black);
            var matStrand = Toon("AsaStaffStrand", new Color(0.55f, 0.88f, 0.95f, 1f), null, clothShade, false, null, new Color(0.10f, 0.35f, 0.40f, 1f));
            var matCrystal = Toon("AsaStaffGlow", white, jGem.tex, new Color(0.8f, 0.88f, 0.96f), true, jGem.tex, new Color(0.55f, 0.9f, 1.0f, 1f), 0.3f, 0.3f, 0.6f);
            var matLeaf = Toon("AsaStaffLeaf", new Color(0.58f, 0.80f, 0.34f, 1f), null, new Color(0.78f, 0.86f, 0.8f), false, null, black);
            Step("save the meshes", 0.93f);
            foreach (var m in new[] { mTorso, mCowl, mCape, mArmL, mArmR, mLegL, mLegR, mHead, mCap, mLocks, mBrows, mEyes, mStaff }) Save(m);

            // ---------------- the scene object: standing straight on the ground, no plinth
            Step("place the trial in the scene", 0.96f);
            Physics.SyncTransforms();
            float groundY = TrialPosition.y;
            if (Physics.Raycast(new Vector3(TrialPosition.x, 400f, TrialPosition.z), Vector3.down, out RaycastHit hit, 1200f, ~0, QueryTriggerInteraction.Ignore))
                groundY = hit.point.y;
            else
                Debug.LogWarning("[God's Rhythm] Asa realistic trial: no ground found under the trial spot; placing it at y = 0.");

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = new Vector3(TrialPosition.x, groundY, TrialPosition.z); // soles are at local y = 0
            root.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // the model is authored facing +Z; turn it to face -Z
            var rt = root.transform;

            var goHead = Part("Head", rt, pvHead, mHead, matHead);
            goHead.transform.localScale = Vector3.one * HeadScale;
            Part("Eyes", goHead.transform, Vector3.zero, mEyes, matEyes);
            Part("BrowsLashes", goHead.transform, Vector3.zero, mBrows, matBrow);
            var goHair = Part("Hair", rt, pvHead, mCap, matCap);
            goHair.transform.localScale = Vector3.one * HeadScale;
            Part("Strands", goHair.transform, Vector3.zero, mLocks, matLocks);
            var goTorso = Part("Torso", rt, pvTorso, mTorso, matTorso);
            Part("ArmL", rt, pvArmL, mArmL, matArmL);
            Part("ArmR", rt, pvArmR, mArmR, matArmR);
            Part("LegL", rt, pvLegL, mLegL, matLegL);
            Part("LegR", rt, pvLegR, mLegR, matLegR);
            var goCloak = Part("Cloak", rt, pvCloak, mCape, matCape);
            Part("Cowl", goCloak.transform, Vector3.zero, mCowl, matCowl);
            var goStaff = Part("Staff", rt, pvStaff, mStaff, matBark, matStrand, matCrystal, matLeaf);

            var crystal = new GameObject("Crystal Light");
            crystal.transform.SetParent(goStaff.transform, false);
            crystal.transform.localPosition = AsaRig.W(AsaStaff.CrystalPx) - pvStaff + new Vector3(0f, 0f, 0.05f);
            var cl = crystal.AddComponent<Light>();
            cl.type = LightType.Point; cl.color = new Color(0.45f, 0.95f, 1f); cl.intensity = 0.5f; cl.range = 0.9f; cl.shadows = LightShadows.None;

            var idle = root.AddComponent<TrialIdle>();
            idle.torso = goTorso.transform;
            idle.head = goHead.transform;
            idle.headFollowers = new[] { goHair.transform };
            idle.breathFollowers = new Transform[0];

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;

            Debug.Log(string.Format(
                "[God's Rhythm] Asa realistic trial: {0} triangles, {1} textures, {2:0.0}s; toon shader {3}; ground y {4:0.00}; {5}; leg rows snapped {6}; skin target ({7:0.00}, {8:0.00}, {9:0.00}); assets in {10}",
                _tris, Jobs.Count, clock.Elapsed.TotalSeconds, matHead.shader != null ? matHead.shader.name : "none", groundY, measure, snapped, skin.r, skin.g, skin.b, AssetDir));
        }
    }
}
