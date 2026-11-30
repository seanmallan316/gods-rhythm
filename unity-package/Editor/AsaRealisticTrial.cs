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
    public static partial class AsaRealisticTrial
    {
        public const string RootName = "Asa Realistic Trial";
        public const string AssetDir = "Assets/GodsRhythm/Trials/AsaRealistic";
        public const string PlayerAssetDir = "Assets/GodsRhythm/Trials/AsaPlayer"; // the playable body keeps its own assets
        private static string _dir = AssetDir;
        private static string TexDir { get { return _dir + "/Textures"; } }
        private static string MeshDir { get { return _dir + "/Meshes"; } }
        private static string MatDir { get { return _dir + "/Materials"; } }
        public const float PlayerHeight = 1.30f;   // soles to hair top before the head enlargement (about 1.33 m with it)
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
            if (AssetDatabase.IsValidFolder(_dir)) AssetDatabase.DeleteAsset(_dir);
            EnsureFolder("Assets", "GodsRhythm");
            EnsureFolder("Assets/GodsRhythm", "Trials");
            EnsureFolder("Assets/GodsRhythm/Trials", _dir.Substring(_dir.LastIndexOf('/') + 1));
            EnsureFolder(_dir, "Textures");
            EnsureFolder(_dir, "Meshes");
            EnsureFolder(_dir, "Materials");
            Directory.CreateDirectory(AsaImg.ProjectPath(TexDir));
        }

        private static TexJob Png(string name, Color32[] data, int w, int h, TextureWrapMode wu, TextureWrapMode wv, bool hq = false)
        {
            var job = new TexJob { path = TexDir + "/" + name + ".png", wu = wu, wv = wv, hq = hq };
            AsaImg.WritePng(job.path, data, w, h);
            Jobs.Add(job);
            return job;
        }

        private const int Cloth = 0, ArmSkin = 1, Face = 2, HairPaint = 3, SoftCloth = 4;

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
            else if (kind == HairPaint) AsaImg.Painterly(atlas.albedo, w, h, 3, 3, 30f, 8f, 0f, 1f, 1f, true);
            else if (kind == SoftCloth) AsaImg.Painterly(atlas.albedo, w, h, 3, 4, 36f, 8f, 0f, 1.08f, 1.25f, true); // the cowl: big soft folds, no patches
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
            // The playable body is built inside the scene builder, whose lighting pass restyles every character Toon
            // material (half soft shading, GGX sheen). It leaves materials whose name contains "Tint" alone, which
            // keeps the approved hand-set look.
            if (_dir == PlayerAssetDir) name = name.Replace("Asa", "AsaTint");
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

        // ------------------------------------------------------------------ the model (shared by the statue and the playable body)

        private sealed class Model
        {
            public AsaHead head;
            public Vector3 pvCapeB; public Mesh capeB;
            public Vector3 pvHead, pvTorso, pvCowl, pvCape, pvArmL, pvArmR, pvLegL, pvLegR, pvStaff;
            public Mesh torso, cowl, cape, armL, armR, legL, legR, headMesh, capMesh, locks, brows, eyes, staff;
            public Material matHead, matTorso, matCowl, matCape, matArmL, matArmR, matLegL, matLegR, matCap, matLocks, matBrow, matEyes;
            public Material matBark, matStrand, matCrystal, matLeaf;
            public Material matFace, matWhite, matIris, matLid, matLash, matLip, matMouthDark, matTeeth;
            public Color skin;
            public int snapped;
            public string measure;
        }

        private static Vector3 Mirror(Vector3 p) { return new Vector3(2f * AsaRig.CX - p.x, p.y, p.z); }

        /// <summary>
        /// Loads the pictures, fits the parts, builds the meshes, bakes and repaints the textures and creates the
        /// toon materials. <paramref name="player"/> = the playable rig: both arms hang (the right is the left
        /// mirrored), lips painted out for the mouth rig, lighter meshes, cape hinged at its top, staff pivoted near
        /// its foot so it can lie along the sword pivot's +Z.
        /// </summary>
        private static Model BuildModel(bool player)
        {
            var mdl = new Model();
            _tris = 0;
            Jobs.Clear();

            Step("find and load the reference pictures", 0.02f);
            string refDir = FindRefDir();
            AsaRig.Front = AsaImg.Load(Path.Combine(refDir, RefNames[0]), "front");
            AsaRig.Back = AsaImg.Load(Path.Combine(refDir, RefNames[1]), "back");
            AsaRig.SideL = AsaImg.Load(Path.Combine(refDir, RefNames[2]), "side_left");
            AsaRig.SideR = AsaImg.Load(Path.Combine(refDir, RefNames[3]), "side_right");
            var front = AsaRig.Front;
            mdl.measure = string.Format("pictures {0}x{1}; front figure mask (ref px) x{2}-{3} y{4}-{5}", front.w, front.h, front.left, front.right, front.top, front.bottom);
            if (front.bottom - front.top < 900 || front.right - front.left < 200)
                Debug.LogWarning("[God's Rhythm] Asa: the front picture's mask looks wrong (" + mdl.measure + "); continuing with the measured landmarks.");

            Step("prepare the asset folder", 0.05f);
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
            var head = new AsaHead { paintOutMouth = player, cleanSkin = player };
            var cap = new AsaHairCap();
            mdl.head = head;
            mdl.snapped = legL.front.SnapToMask(front, 1000f, 1508f, 12) + legR.front.SnapToMask(front, 1000f, 1508f, 12);
            float[] reach = AsaHairWork.HairReach(front, cap);

            // The playable right arm hangs like the left: the left arm mirrored across the body's centre line.
            Func<float, float, Vector3> armRP = armR.P, armRC = armR.Centre;
            if (player)
            {
                armRP = (u, v) => Mirror(armL.P(u, v));
                armRC = (u, v) => Mirror(armL.Centre(u, v));
            }

            mdl.pvHead = Wp(AsaHead.CXH, AsaHead.NeckY, AsaHead.ZH);
            mdl.pvTorso = Wp(AsaRig.CX, 640f, 0f);
            mdl.pvCowl = player ? mdl.pvTorso : Wp(AsaRig.CX, 300f, -60f);
            mdl.pvCape = player ? Wp(430f, 335f, -105f) : mdl.pvCowl;      // playable: hinged at the top (ScarfTail)
            mdl.pvArmL = Wp(652f, 392f, -4f);
            mdl.pvArmR = player ? Wp(2f * AsaRig.CX - 652f, 392f, -4f) : Wp(356f, 392f, -4f);
            mdl.pvLegL = Wp(567f, 880f, 0f);
            mdl.pvLegR = Wp(446f, 880f, 0f);
            float staffPivotY = player ? PlayerStaffPivotY : AsaStaff.GripY;
            mdl.pvStaff = Wp(AsaStaff.AxisX(staffPivotY), staffPivotY, AsaStaff.ZS);

            Step("build the meshes", 0.12f);
            if (player)
            {
                mdl.torso = AsaRig.SurfaceMesh("AsaTorso", torso.P, torso.Centre, 88, 100, true, mdl.pvTorso);
                mdl.cowl = AsaRig.SurfaceMesh("AsaCowl", cowl.P, cowl.Centre, 80, 32, true, mdl.pvCowl);
                // the cape in two hinged pieces (upper from the shoulders, lower from its middle), overlapping a little
                mdl.pvCapeB = Wp(430f, 690f, -150f);
                mdl.cape = AsaRig.SurfaceMesh("AsaCape", cape.P, cape.Centre, 96, 30, true, mdl.pvCape, 0f, 0.5f);
                mdl.capeB = AsaRig.SurfaceMesh("AsaCapeLower", cape.P, cape.Centre, 96, 32, true, mdl.pvCapeB, 0.44f, 1f);
                mdl.armL = AsaRig.SurfaceMesh("AsaArmL", armL.P, armL.Centre, 40, 72, true, mdl.pvArmL);
                mdl.armR = AsaRig.SurfaceMesh("AsaArmR", armRP, armRC, 40, 72, true, mdl.pvArmR);
                mdl.legL = AsaRig.SurfaceMesh("AsaLegL", legL.P, legL.Centre, 48, 96, true, mdl.pvLegL);
                mdl.legR = AsaRig.SurfaceMesh("AsaLegR", legR.P, legR.Centre, 48, 96, true, mdl.pvLegR);
                mdl.headMesh = AsaRig.SurfaceMesh("AsaHead", head.P, head.Centre, 120, 120, true, mdl.pvHead);
                mdl.capMesh = AsaRig.SurfaceMesh("AsaHairCap", cap.P, cap.Centre, 80, 48, true, mdl.pvHead);
                Step("shape the hair locks", 0.18f);
                mdl.locks = AsaHairWork.BuildLocks(cap, reach, mdl.pvHead, 170, 12, 6);
            }
            else
            {
                mdl.torso = AsaRig.SurfaceMesh("AsaTorso", torso.P, torso.Centre, 104, 128, true, mdl.pvTorso);
                mdl.cowl = AsaRig.SurfaceMesh("AsaCowl", cowl.P, cowl.Centre, 88, 40, true, mdl.pvCowl);
                mdl.cape = AsaRig.SurfaceMesh("AsaCape", cape.P, cape.Centre, 112, 64, true, mdl.pvCape);
                mdl.armL = AsaRig.SurfaceMesh("AsaArmL", armL.P, armL.Centre, 44, 84, true, mdl.pvArmL);
                mdl.armR = AsaRig.SurfaceMesh("AsaArmR", armRP, armRC, 44, 84, true, mdl.pvArmR);
                mdl.legL = AsaRig.SurfaceMesh("AsaLegL", legL.P, legL.Centre, 56, 116, true, mdl.pvLegL);
                mdl.legR = AsaRig.SurfaceMesh("AsaLegR", legR.P, legR.Centre, 56, 116, true, mdl.pvLegR);
                mdl.headMesh = AsaRig.SurfaceMesh("AsaHead", head.P, head.Centre, 140, 140, true, mdl.pvHead);
                mdl.capMesh = AsaRig.SurfaceMesh("AsaHairCap", cap.P, cap.Centre, 96, 60, true, mdl.pvHead);
                Step("shape the hair locks", 0.18f);
                mdl.locks = AsaHairWork.BuildLocks(cap, reach, mdl.pvHead, 210, 14, 8);
                mdl.brows = AsaHairWork.BuildBrows(head, mdl.pvHead);
                mdl.eyes = AsaHairWork.BuildEyes(head, mdl.pvHead);
            }
            Step("build the staff", 0.2f);
            mdl.staff = AsaStaff.Build(mdl.pvStaff);

            // ---------------- photo projection, then repainting
            // Skin target: a fair, soft peach, leaning on the picture's own lit skin (chin / upper lip, clear of scale marks).
            Color skinPic = AsaImg.MeanColor(front, 486f, 197f, 530f, 214f, new Color(0.86f, 0.66f, 0.54f));
            Color skin = new Color(
                Mathf.Clamp01(Mathf.Lerp(skinPic.r * 1.15f, 0.97f, 0.6f)),
                Mathf.Clamp01(Mathf.Lerp(skinPic.g * 1.15f, 0.80f, 0.6f)),
                Mathf.Clamp01(Mathf.Lerp(skinPic.b * 1.15f, 0.70f, 0.6f)), 1f);
            mdl.skin = skin;
            head.skinRef = skinPic;
            // Hair palette: a deep auburn / chestnut (the brighter round-4 palette went orange under the game's grade).
            Color hairMid = new Color(0.50f, 0.27f, 0.15f, 1f), hairLight = new Color(0.70f, 0.45f, 0.26f, 1f), hairShadow = new Color(0.29f, 0.15f, 0.09f, 1f);
            Step("project and repaint: head", 0.24f);
            var tHead = BakePart("AsaHead", 2048, 2048, head.P, head.Centre, head.Shade, Face, skin, hairMid, true, true);
            Step("project and repaint: torso", 0.34f);
            var tTorso = BakePart("AsaTorso", 2048, 2048, torso.P, torso.Centre, torso.Shade, Cloth, skin, hairMid, true, true);
            Step("project and repaint: cowl and cape", 0.44f);
            var tCowl = BakePart("AsaCowl", 1024, 1024, cowl.P, cowl.Centre, cowl.Shade, SoftCloth, skin, hairMid, false, false);
            var tCape = BakePart("AsaCape", 1024, 1024, cape.P, cape.Centre, cape.Shade, Cloth, skin, hairMid, false, false);
            Step("project and repaint: arms", 0.52f);
            var tArmL = BakePart("AsaArmL", 1024, 1024, armL.P, armL.Centre, armL.Shade, ArmSkin, skin, hairMid, false, false);
            PartTex tArmR = player ? null : BakePart("AsaArmR", 1024, 1024, armR.P, armR.Centre, armR.Shade, ArmSkin, skin, hairMid, false, false);
            Step("project and repaint: legs", 0.6f);
            var tLegL = BakePart("AsaLegL", 1024, 1024, legL.P, legL.Centre, legL.Shade, Cloth, skin, hairMid, false, false);
            var tLegR = BakePart("AsaLegR", 1024, 1024, legR.P, legR.Centre, legR.Shade, Cloth, skin, hairMid, false, false);
            Step("project and repaint: hair", 0.68f);
            var tCap = BakePart("AsaHairCap", 1024, 1024, cap.P, cap.Centre, cap.Shade, HairPaint, skin, hairMid, false, false);

            Step("paint the hair, eye, crystal and bark textures", 0.72f);
            var jLock = Png("AsaHairLock_Albedo", AsaHairWork.LockTexture(hairMid, hairShadow, hairLight, 128, 256), 128, 256, TextureWrapMode.Repeat, TextureWrapMode.Clamp);
            Color irisPic = AsaImg.MeanColor(front, AsaHead.EyeR.x - 5f, 130f, AsaHead.EyeR.x + 5f, 137f, new Color(0.25f, 0.5f, 0.8f));
            Color iris = Color.Lerp(irisPic, new Color(0.24f, 0.56f, 0.90f, 1f), 0.65f);
            TexJob jEyes = null, jIris = null;
            if (player) jIris = Png("AsaIris_Albedo", AsaFace.IrisTexture(iris, 128), 128, 128, TextureWrapMode.Clamp, TextureWrapMode.Clamp, true);
            else jEyes = Png("AsaEyes_Albedo", AsaHairWork.EyeTexture(iris, 512, 128), 512, 128, TextureWrapMode.Clamp, TextureWrapMode.Clamp, true);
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
                EditorUtility.DisplayProgressBar("God's Rhythm: stylised Asa", "import " + Path.GetFileName(j.path), 0.78f + 0.12f * i / Jobs.Count);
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
            Color faceGlow = new Color(0.35f, 0.35f, 0.35f, 1f);
            mdl.matHead = Toon("AsaSkinHead", white, Tex(tHead.albedo), skinShade, true, Tex(tHead.emission), faceGlow, 0.36f, 0.08f, 0.5f);
            mdl.matTorso = Toon("AsaTunic", white, Tex(tTorso.albedo), clothShade, true, Tex(tTorso.emission), new Color(1.6f, 1.6f, 1.6f, 1f));
            mdl.matCowl = Toon("AsaCowl", white, Tex(tCowl.albedo), clothShade, true, null, black);
            mdl.matCape = Toon("AsaCape", white, Tex(tCape.albedo), clothShade, true, null, black);
            mdl.matArmL = Toon("AsaArmL", white, Tex(tArmL.albedo), skinShade, true, null, black, 0.32f);
            mdl.matArmR = tArmR != null ? Toon("AsaArmR", white, Tex(tArmR.albedo), skinShade, true, null, black, 0.32f) : mdl.matArmL;
            mdl.matLegL = Toon("AsaLegL", white, Tex(tLegL.albedo), leatherShade, true, null, black);
            mdl.matLegR = Toon("AsaLegR", white, Tex(tLegR.albedo), leatherShade, true, null, black);
            mdl.matCap = Toon("AsaHairCap", white, Tex(tCap.albedo), hairShade, true, null, black, 0.3f, 0.1f, 0.6f);
            // no outline between the curls: the silhouette line comes from the cap and the head behind them
            mdl.matLocks = Toon("AsaHairStrands", white, jLock.tex, hairShade, false, null, black, 0.32f, 0.15f);
            mdl.matBrow = Toon("AsaBrowsLashes", new Color(0.30f, 0.18f, 0.12f, 1f), null, new Color(0.85f, 0.8f, 0.82f), false, null, black);
            if (jEyes != null) mdl.matEyes = Toon("AsaEyes", white, jEyes.tex, new Color(0.9f, 0.9f, 0.95f), false, jEyes.tex, new Color(0.15f, 0.15f, 0.15f, 1f), 0.3f, 0f);
            mdl.matBark = Toon("AsaStaffBark", white, jBark.tex, leatherShade, true, null, black);
            mdl.matStrand = Toon("AsaStaffStrand", new Color(0.55f, 0.88f, 0.95f, 1f), null, clothShade, false, null, new Color(0.10f, 0.35f, 0.40f, 1f));
            mdl.matCrystal = Toon("AsaStaffGlow", white, jGem.tex, new Color(0.8f, 0.88f, 0.96f), true, jGem.tex, new Color(0.55f, 0.9f, 1.0f, 1f), 0.3f, 0.3f, 0.6f);
            mdl.matLeaf = Toon("AsaStaffLeaf", new Color(0.58f, 0.80f, 0.34f, 1f), null, new Color(0.78f, 0.86f, 0.8f), false, null, black);
            if (player)
            {
                // Face rig materials. The mask reuses the head atlas (so it vanishes into the face) but has no outline.
                mdl.matFace = Toon("AsaSkinFace", white, Tex(tHead.albedo), skinShade, false, Tex(tHead.emission), faceGlow, 0.36f, 0.08f);
                mdl.matWhite = Toon("AsaEyeWhite", new Color(0.97f, 0.96f, 0.94f, 1f), null, new Color(0.88f, 0.88f, 0.94f), false, null, new Color(0.12f, 0.12f, 0.12f, 1f), 0.3f, 0f);
                mdl.matIris = Toon("AsaEyeIris", white, jIris.tex, new Color(0.9f, 0.9f, 0.95f), false, jIris.tex, new Color(0.15f, 0.15f, 0.15f, 1f), 0.3f, 0f);
                // lids: flat skin tone, close to the repainted face (lifted target, slightly desaturated)
                float sg = skin.r * 0.299f + skin.g * 0.587f + skin.b * 0.114f;
                Color lidCol = new Color(Mathf.Lerp(skin.r, sg, 0.18f), Mathf.Lerp(skin.g, sg, 0.18f), Mathf.Lerp(skin.b, sg, 0.18f), 1f);
                mdl.matLid = Toon("AsaEyeLid", lidCol, null, skinShade, false, null, black, 0.36f, 0f);
                mdl.matLash = Toon("AsaEyeLash", new Color(0.30f, 0.18f, 0.14f, 1f), null, new Color(0.85f, 0.8f, 0.82f), false, null, black);
                mdl.matLip = Toon("AsaMouthLip", new Color(0.76f, 0.46f, 0.43f, 1f), null, skinShade, false, null, black, 0.36f, 0f);
                mdl.matMouthDark = Toon("AsaMouthInside", new Color(0.30f, 0.13f, 0.13f, 1f), null, new Color(0.85f, 0.8f, 0.82f), false, null, black);
                mdl.matTeeth = Toon("AsaMouthTeeth", new Color(0.97f, 0.96f, 0.92f, 1f), null, new Color(0.88f, 0.88f, 0.94f), false, null, black);
            }

            Step("save the meshes", 0.93f);
            foreach (var m in new[] { mdl.torso, mdl.cowl, mdl.cape, mdl.armL, mdl.armR, mdl.legL, mdl.legR, mdl.headMesh, mdl.capMesh, mdl.locks, mdl.brows, mdl.eyes, mdl.staff, mdl.capeB })
                if (m != null) Save(m);
            return mdl;
        }

        // ------------------------------------------------------------------ the standalone statue (menu item)

        private static void BuildInner()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            _dir = AssetDir;
            AsaRig.Height = 1.45f;
            var scene = SceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
                if (go != null && go.name == RootName) UnityEngine.Object.DestroyImmediate(go);
            var mdl = BuildModel(false);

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

            var goHead = Part("Head", rt, mdl.pvHead, mdl.headMesh, mdl.matHead);
            goHead.transform.localScale = Vector3.one * HeadScale;
            Part("Eyes", goHead.transform, Vector3.zero, mdl.eyes, mdl.matEyes);
            Part("BrowsLashes", goHead.transform, Vector3.zero, mdl.brows, mdl.matBrow);
            var goHair = Part("Hair", rt, mdl.pvHead, mdl.capMesh, mdl.matCap);
            goHair.transform.localScale = Vector3.one * HeadScale;
            Part("Strands", goHair.transform, Vector3.zero, mdl.locks, mdl.matLocks);
            var goTorso = Part("Torso", rt, mdl.pvTorso, mdl.torso, mdl.matTorso);
            Part("ArmL", rt, mdl.pvArmL, mdl.armL, mdl.matArmL);
            Part("ArmR", rt, mdl.pvArmR, mdl.armR, mdl.matArmR);
            Part("LegL", rt, mdl.pvLegL, mdl.legL, mdl.matLegL);
            Part("LegR", rt, mdl.pvLegR, mdl.legR, mdl.matLegR);
            var goCloak = Part("Cloak", rt, mdl.pvCape, mdl.cape, mdl.matCape);
            Part("Cowl", goCloak.transform, mdl.pvCowl - mdl.pvCape, mdl.cowl, mdl.matCowl);
            var goStaff = Part("Staff", rt, mdl.pvStaff, mdl.staff, mdl.matBark, mdl.matStrand, mdl.matCrystal, mdl.matLeaf);

            var crystal = new GameObject("Crystal Light");
            crystal.transform.SetParent(goStaff.transform, false);
            crystal.transform.localPosition = AsaRig.W(AsaStaff.CrystalPx) - mdl.pvStaff + new Vector3(0f, 0f, 0.05f);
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
                _tris, Jobs.Count, clock.Elapsed.TotalSeconds, mdl.matHead.shader != null ? mdl.matHead.shader.name : "none", groundY, mdl.measure, mdl.snapped, mdl.skin.r, mdl.skin.g, mdl.skin.b, _dir));
        }

        // ------------------------------------------------------------------ the playable body (called by the scene builder)

        // Where along the staff (picture row) the sword pivot's origin sits: a hand's width above its foot.
        private const float PlayerStaffPivotY = 1064f;   // fighting grip: the crystal is 0.92 m beyond it once the staff is scaled up to be taller than him
        private const float PlayerStaffRestSlide = 0.32f; // idle: the staff slides down through his hand so its foot is by the ground
        private const float PlayerStaffTipZ = 0.92f; // StaffTip (trail, glow, combat reach) sits here on the sword pivot
        private static Model _player;

        private static GameObject NoShadow(GameObject go)
        {
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>
        /// Builds the stylised Asa as the playable rig under Asa/Visual/Body, in the layout PlayerVisual animates:
        /// ArmL / ArmR and LegL / LegR (rigid limb groups), Torso, Cowl, ScarfTail (the cape, hinged at its top),
        /// Head (with the face rig: FaceMask, EyeWhiteL/R > EyeL/R, LidL/R, BrowL/R, Mouth > Mouth[Shape]) and Hair.
        /// It also fills in PlayerVisual's rig layout (pivots, head threshold, eye sizes). Returns false (and leaves
        /// Body empty) if anything fails, so the caller can fall back to the cartoon body.
        /// </summary>
        public static bool BuildPlayerBody(Transform body, PlayerVisual visual, out Vector3 handPivot)
        {
            handPivot = new Vector3(0.32f, 0.62f, 0.08f);
            float oldHeight = AsaRig.Height;
            string oldDir = _dir;
            _player = null;
            _step = "start";
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                AsaRig.Height = PlayerHeight;
                _dir = PlayerAssetDir;
                // a statue from the standalone trial must not stand around in a scene that has the real thing
                var scene = body.gameObject.scene;
                if (scene.IsValid())
                    foreach (var go in scene.GetRootGameObjects())
                        if (go != null && go.name == RootName) UnityEngine.Object.DestroyImmediate(go);

                var mdl = BuildModel(true);
                var head = mdl.head;
                float s = AsaRig.S;

                Step("assemble the playable rig", 0.96f);
                Part("Torso", body, mdl.pvTorso, mdl.torso, mdl.matTorso);
                Part("Cowl", body, mdl.pvCowl, mdl.cowl, mdl.matCowl);
                var capeTop = Part("ScarfTail", body, mdl.pvCape, mdl.cape, mdl.matCape);
                Part("ScarfTailB", capeTop.transform, mdl.pvCapeB - mdl.pvCape, mdl.capeB, mdl.matCape);
                Part("ArmL", body, mdl.pvArmL, mdl.armL, mdl.matArmL);
                Part("ArmR", body, mdl.pvArmR, mdl.armR, mdl.matArmR);
                Part("LegL", body, mdl.pvLegL, mdl.legL, mdl.matLegL);
                Part("LegR", body, mdl.pvLegR, mdl.legR, mdl.matLegR);

                var goHead = Part("Head", body, mdl.pvHead, mdl.headMesh, mdl.matHead);
                goHead.transform.localScale = Vector3.one * HeadScale;
                var ht = goHead.transform;
                AsaFace.Prepare(head);
                var irisMesh = Save(AsaFace.BuildIris());
                NoShadow(Part("FaceMask", ht, Vector3.zero, Save(AsaFace.BuildMask(head, mdl.pvHead)), mdl.matFace));
                string[] sideName = { "L", "R" }; // index 0 = his left (PlayerVisual's order)
                for (int side = 0; side < 2; side++)
                {
                    Vector2 ec = AsaFace.EyeCentre(side);
                    Vector3 whitePivot = AsaFace.Point(head, ec.x, ec.y, 0f);
                    var white = NoShadow(Part("EyeWhite" + sideName[side], ht, whitePivot - mdl.pvHead, Save(AsaFace.BuildWhite(head, side, whitePivot)), mdl.matWhite));
                    AsaFace.EyeBasis(head, side, out Vector3 et1, out Vector3 et2, out Vector3 en);
                    white.transform.localRotation = Quaternion.LookRotation(en, et2); // the eye frame: the iris slides in the plane of the face
                    NoShadow(Part("Eye" + sideName[side], white.transform, new Vector3(0f, 0f, AsaFace.IrisForward(head, side)), irisMesh, mdl.matIris));
                    Vector3 lidPivot = AsaFace.LidPivot(head, side);
                    NoShadow(Part("Lid" + sideName[side], ht, lidPivot - mdl.pvHead, Save(AsaFace.BuildLid(head, side, lidPivot)), mdl.matLid, mdl.matLash));
                    Vector2 bc = AsaFace.BrowCentre(side);
                    Vector3 browPivot = AsaFace.Point(head, bc.x, bc.y, 0f);
                    NoShadow(Part("Brow" + sideName[side], ht, browPivot - mdl.pvHead, Save(AsaFace.BuildBrow(head, side, browPivot)), mdl.matBrow));
                }
                Vector3 mouthPivot = AsaFace.Point(head, AsaFace.MouthCentre.x, AsaFace.MouthCentre.y, 0f);
                var mouth = Part("Mouth", ht, mouthPivot - mdl.pvHead, null);
                for (int i = 0; i < AsaFace.MouthNames.Length; i++)
                {
                    var shape = NoShadow(Part("Mouth" + AsaFace.MouthNames[i], mouth.transform, Vector3.zero, Save(AsaFace.BuildMouth(head, i, mouthPivot)), mdl.matLip, mdl.matMouthDark, mdl.matTeeth));
                    shape.SetActive(i == 0); // PlayerVisual shows one shape at a time
                }

                var goHair = Part("Hair", body, mdl.pvHead, mdl.capMesh, mdl.matCap);
                goHair.transform.localScale = Vector3.one * HeadScale;
                NoShadow(Part("Strands", goHair.transform, Vector3.zero, mdl.locks, mdl.matLocks));

                // ---- PlayerVisual: face sizes and rig layout for this body
                visual.sculpted = true;
                visual.eyeWhiteSize = new Vector3(AsaFace.EyeHW * s, AsaFace.EyeUp * s, 0.5f * s);
                visual.lidDrop = AsaFace.LidDropPx * s;
                visual.lidForward = 0f; // the lids slide behind the face mask; they must not come forward
                visual.headCentre = mdl.pvHead + new Vector3(0f, (AsaHead.NeckY - 130f) * s * HeadScale, 0.02f);
                visual.shoulderPivotL = mdl.pvArmL;
                visual.shoulderPivotR = mdl.pvArmR;
                visual.hipPivotL = mdl.pvLegL;
                visual.hipPivotR = mdl.pvLegR;
                visual.neckPivot = mdl.pvHead;
                // head parts = Head and Hair only: the line sits between the neck and the highest other part (shoulders / cape hinge)
                visual.headPartMinY = (mdl.pvHead.y + Mathf.Max(mdl.pvArmL.y, mdl.pvCape.y)) * 0.5f;
                visual.swimPivot = new Vector3(0f, 0.48f * (PlayerHeight + 0.03f), 0f);
                visual.scarfSwing = 0.32f; // a heavy cape, not a ribbon (the lower half adds its own bend on top)
                EditorUtility.SetDirty(visual);

                // the staff hand: the hanging right hand (the left hand's place mirrored)
                Vector3 handRest = AsaRig.W(Mirror(new Vector3(701f, 812f, 30f)));
                visual.staffHandRest = handRest; // the right arm keeps this hand on the staff grip
                // He holds it like a walking staff: forearm forward and a little out, the hand raised from his side.
                Vector3 reach = new Vector3(0.07f, -0.25f, 0.26f).normalized * (handRest - mdl.pvArmR).magnitude;
                handPivot = mdl.pvArmR + reach;

                AssetDatabase.SaveAssets();
                _player = mdl;
                Debug.Log(string.Format(
                    "[God's Rhythm] Stylised Asa (playable): {0} triangles, {1} textures, {2:0.0}s; toon shader {3}; height {4:0.00} m; shoulders ({5:0.000}, {6:0.000}), hips ({7:0.000}, {8:0.000}), neck y {9:0.000}, head line y {10:0.000}, hand pivot ({11:0.000}, {12:0.000}, {13:0.000}); assets in {14}",
                    _tris, Jobs.Count, clock.Elapsed.TotalSeconds, mdl.matHead.shader != null ? mdl.matHead.shader.name : "none",
                    mdl.pvHead.y + (AsaHead.NeckY - AsaRig.TOP) * s * HeadScale,
                    mdl.pvArmR.x, mdl.pvArmR.y, mdl.pvLegR.x, mdl.pvLegR.y, mdl.pvHead.y, visual.headPartMinY, handPivot.x, handPivot.y, handPivot.z, _dir));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[God's Rhythm] Stylised Asa (playable) FAILED at step \"" + _step + "\"; using the cartoon body instead: " + e);
                for (int i = body.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(body.GetChild(i).gameObject);
                return false;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AsaRig.Front = AsaRig.Back = AsaRig.SideL = AsaRig.SideR = null;
                Jobs.Clear();
                AsaRig.Height = oldHeight;
                _dir = oldDir;
            }
        }

        /// <summary>
        /// Puts the stylised staff on the sword pivot in the game's convention: grip at the pivot origin, shaft along
        /// +Z, crystal centre at z = 0.92 where StaffTip sits. Call after <see cref="BuildPlayerBody"/> succeeded.
        /// </summary>
        /// <summary>Fits the sling and the walking-staff grip to this body (call once the SwordController exists).</summary>
        public static void ConfigureSword(SwordController sword)
        {
            if (sword == null || _player == null) return;
            // slung diagonally across the upper back, outside the cape
            sword.slingCentre = new Vector3(0f, _player.pvTorso.y + 0.06f, -0.185f);
            sword.slingAxis = new Vector3(0.44f, 0.88f, -0.10f).normalized;
            sword.slingCentreAlong = 0.42f;
            sword.restSlide = PlayerStaffRestSlide;
            sword.staffModel = sword.swordVisual != null ? sword.swordVisual.Find("StaffModel") : null;
            EditorUtility.SetDirty(sword);
        }

        public static bool BuildPlayerStaff(Transform swordPivot)
        {
            var mdl = _player;
            if (mdl == null || mdl.staff == null || swordPivot == null) return false;
            var go = Part("StaffModel", swordPivot, Vector3.zero, mdl.staff, mdl.matBark, mdl.matStrand, mdl.matCrystal, mdl.matLeaf);
            // The mesh stands upright about its pivot (a hand's width above the foot); lay it along +Z and scale it so
            // the crystal lands on the tip point.
            float crystalUp = (PlayerStaffPivotY - AsaStaff.CrystalPx.y) * (PlayerHeight / (AsaRig.SOLE - AsaRig.TOP));
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = Vector3.one * (PlayerStaffTipZ / crystalUp);
            return true;
        }
    }
}
