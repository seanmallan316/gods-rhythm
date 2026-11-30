using System;
using System.Collections.Generic;
using System.IO;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// Stylised villagers (Pip, Marigold, Old Teodor) built from their concept sheets with the Asa pipeline:
    /// the body is the front silhouette inflated into a rounded shell and painted from the front and back
    /// pictures (villagers are not limb-animated); the head is Asa's head rig scaled to the character's face,
    /// with a fully painted face, the same blink / brow / mouth rig, and hair as curl locks, a bun, or a hood and
    /// beard. Everything is toon-lit by GodsRhythm/Toon and wired into the existing <see cref="Villager"/> fields.
    /// </summary>
    public static partial class AsaRealisticTrial
    {
        private static StylisedSpec VillagerSpec(string key)
        {
            switch (key)
            {
                case "pip": return StylisedSpec.Pip();
                case "marigold": return StylisedSpec.Marigold();
                case "teodor": return StylisedSpec.Teodor();
                default: return null;
            }
        }

        /// <summary>
        /// Replaces the children of a villager's Body with the stylised model and re-wires the Villager's face and
        /// head fields. Builds into a temporary parent first: if anything fails the cartoon body is left untouched.
        /// </summary>
        public static bool BuildVillagerBody(string key, Transform body, Villager v)
        {
            var sp = VillagerSpec(key);
            if (sp == null || body == null || v == null) return false;
            float oldHeight = AsaRig.Height;
            string oldDir = _dir;
            GameObject tmp = null;
            _step = "start";
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                _dir = "Assets/GodsRhythm/Trials/Villager" + sp.label;
                _tris = 0;
                Jobs.Clear();
                string title = "God's Rhythm: stylised " + sp.label;

                Step(sp.label + ": load the pictures", 0.03f);
                string refDir = FindVillagerRefDir(sp);
                var front = AsaImg.Load(Path.Combine(refDir, sp.front), "front", sp.lumThr);
                var back = AsaImg.Load(Path.Combine(refDir, sp.back), "back", sp.lumThr);
                var side = AsaImg.Load(Path.Combine(refDir, sp.side), "side", sp.lumThr);
                PrepareFolders();

                // ---- body: inflated silhouette
                Step(sp.label + ": inflate the body silhouette", 0.1f);
                var mask = StylisedBody.BodyMask(sp, front);
                var depth = StylisedBody.Inflate(sp, mask, front, side);
                Mesh mBody = StylisedBody.BuildMesh(sp, mask, depth, StylisedBody.GridStep(mask));
                Step(sp.label + ": paint the body", 0.25f);
                const int AW = 2048, AH = 2048;
                var atlas = StylisedBody.BuildAtlas(sp, front, back, AW, AH);
                AsaImg.Delight(atlas, AW, AH, 0.3f);
                if (sp.liftSkin) AsaImg.LiftSkin(atlas, sp.skin, 0.18f, false);
                AsaImg.Painterly(atlas, AW, AH, 3, 2, 22f, 8f, 0f, 1.05f, sp.paintBrightness, false);
                var jBody = Png(sp.label + "Body_Albedo", atlas, AW, AH, TextureWrapMode.Clamp, TextureWrapMode.Clamp, true);

                // ---- head: Asa's rig in Asa's pixel space, scaled to this face
                Step(sp.label + ": build the head", 0.45f);
                float cs = sp.MetresPerPx;
                float headS = cs * sp.HeadK * sp.headEnlarge;                  // metres per Asa-head pixel
                AsaRig.Height = headS * (AsaRig.SOLE - AsaRig.TOP);
                var head = new AsaHead();
                var cap = new AsaHairCap();
                Vector3 pvHead = Wp(AsaHead.CXH, AsaHead.NeckY, AsaHead.ZH);
                Mesh mHead = AsaRig.SurfaceMesh(sp.label + "Head", head.P, head.Centre, 90, 90, true, pvHead);
                Mesh mCap = AsaRig.SurfaceMesh(sp.label + "HairCap", cap.P, cap.Centre, 64, 40, true, pvHead);
                Mesh mLocks = null, mExtra = null;
                if (sp.hair != 2 && sp.locks > 0)
                {
                    var reach = new float[260];
                    for (int i = 0; i < reach.Length; i++) reach[i] = sp.hair == 0 ? 34f : 28f;
                    mLocks = AsaHairWork.BuildLocks(cap, reach, pvHead, sp.locks, 10, 6);
                    mLocks.name = sp.label + "HairLocks";
                }
                if (sp.hair == 1) mExtra = StylisedHead.BuildBun(pvHead);
                if (sp.hair == 2) mExtra = StylisedHead.BuildBeard(head, pvHead);
                if (mExtra != null) mExtra.name = sp.label + mExtra.name;

                var headAtlas = AsaImg.Bake(512, 512, head.P, head.Centre, true, StylisedHead.FacePaint(sp));
                var jHead = Png(sp.label + "Head_Albedo", headAtlas.albedo, 512, 512, TextureWrapMode.Repeat, TextureWrapMode.Clamp, true);
                var jLock = Png(sp.label + "Hair_Albedo", AsaHairWork.LockTexture(sp.hairMid, sp.hairShadow, sp.hairLight, 128, 256), 128, 256, TextureWrapMode.Repeat, TextureWrapMode.Clamp);
                var jIris = Png(sp.label + "Iris_Albedo", AsaFace.IrisTexture(sp.iris, 128), 128, 128, TextureWrapMode.Clamp, TextureWrapMode.Clamp, true);
                TexJob jHood = null;
                if (sp.hair == 2)
                {
                    jHood = Png(sp.label + "Hood_Albedo", StylisedHead.ClothTexture(sp.hoodColor, 256), 256, 256, TextureWrapMode.Repeat, TextureWrapMode.Repeat);
                }

                Step(sp.label + ": import the textures", 0.6f);
                AssetDatabase.Refresh();
                for (int i = 0; i < Jobs.Count; i++)
                {
                    var j = Jobs[i];
                    EditorUtility.DisplayProgressBar(title, "import " + Path.GetFileName(j.path), 0.6f + 0.2f * i / Jobs.Count);
                    _step = "import texture " + j.path;
                    j.tex = AsaImg.Import(j.path, false, false, false, j.wu, j.wv, 2048, j.hq);
                }

                // ---- materials ("Tint" in the name keeps the scene builder's lighting pass from restyling them)
                Step(sp.label + ": create the materials", 0.85f);
                string n = sp.label + "Tint";
                Color white = Color.white, black = Color.black;
                Color skinShade = new Color(0.90f, 0.78f, 0.78f), clothShade = new Color(0.78f, 0.78f, 0.88f), hairShade = new Color(0.80f, 0.70f, 0.70f);
                var matBody = Toon(n + "Body", white, jBody.tex, clothShade, true, null, black);
                var matHead = Toon(n + "Skin", white, jHead.tex, skinShade, true, null, black, 0.36f, 0.08f, 0.5f);
                var matFace = Toon(n + "Face", white, jHead.tex, skinShade, false, null, black, 0.36f, 0.08f);
                var matCap = sp.hair == 2
                    ? Toon(n + "Hood", white, jHood.tex, clothShade, true, null, black)
                    : Toon(n + "HairCap", white, jLock.tex, hairShade, true, null, black, 0.3f, 0.1f, 0.6f);
                var matLocks = Toon(n + "Hair", white, jLock.tex, hairShade, false, null, black, 0.32f, 0.15f);
                var matBrow = Toon(n + "Brow", sp.brow, null, new Color(0.85f, 0.8f, 0.82f), false, null, black);
                var matWhite = Toon(n + "EyeWhite", new Color(0.97f, 0.96f, 0.94f, 1f), null, new Color(0.88f, 0.88f, 0.94f), false, null, new Color(0.12f, 0.12f, 0.12f, 1f), 0.3f, 0f);
                var matIris = Toon(n + "Iris", white, jIris.tex, new Color(0.9f, 0.9f, 0.95f), false, jIris.tex, new Color(0.15f, 0.15f, 0.15f, 1f), 0.3f, 0f);
                var matLid = Toon(n + "Lid", sp.skin, null, skinShade, false, null, black, 0.36f, 0f);
                var matLash = Toon(n + "Lash", new Color(0.30f, 0.18f, 0.14f, 1f), null, new Color(0.85f, 0.8f, 0.82f), false, null, black);
                var matLip = Toon(n + "Lip", new Color(Mathf.Lerp(sp.skin.r, 0.72f, 0.7f), Mathf.Lerp(sp.skin.g, 0.38f, 0.7f), Mathf.Lerp(sp.skin.b, 0.36f, 0.7f), 1f), null, skinShade, false, null, black, 0.36f, 0f);
                var matMouthDark = Toon(n + "MouthInside", new Color(0.30f, 0.13f, 0.13f, 1f), null, new Color(0.85f, 0.8f, 0.82f), false, null, black);
                var matTeeth = Toon(n + "Teeth", new Color(0.97f, 0.96f, 0.92f, 1f), null, new Color(0.88f, 0.88f, 0.94f), false, null, black);

                // ---- assemble under a temporary parent
                Step(sp.label + ": assemble", 0.92f);
                tmp = new GameObject("StylisedTemp");
                tmp.transform.SetParent(body, false);
                var tt = tmp.transform;
                Part("Torso", tt, Vector3.zero, Save(mBody), matBody);
                Vector3 headAt = new Vector3(0f, (sp.sole - sp.NeckY) * cs, sp.headZ * cs);
                var goHead = Part("Head", tt, headAt, Save(mHead), matHead);
                var ht = goHead.transform;
                var goHair = Part("Hair", ht, Vector3.zero, Save(mCap), matCap);
                if (sp.hair == 2) goHair.transform.localScale = Vector3.one * 1.14f; // a hood sits outside the hair
                if (mLocks != null) NoShadow(Part("Strands", goHair.transform, Vector3.zero, Save(mLocks), matLocks));
                if (mExtra != null) Part(sp.hair == 2 ? "Beard" : "Bun", ht, Vector3.zero, Save(mExtra), sp.hair == 2 ? matLocks : matCap);

                AsaFace.Prepare(head);
                NoShadow(Part("FaceMask", ht, Vector3.zero, Save(AsaFace.BuildMask(head, pvHead)), matFace));
                var irisMesh = Save(AsaFace.BuildIris());
                string[] sideName = { "L", "R" };
                var whites = new Transform[2]; var lids = new Transform[2]; var brows = new Transform[2];
                for (int s = 0; s < 2; s++)
                {
                    Vector2 ec = AsaFace.EyeCentre(s);
                    Vector3 whitePivot = AsaFace.Point(head, ec.x, ec.y, 0f);
                    var eyeWhite = NoShadow(Part("EyeWhite" + sideName[s], ht, whitePivot - pvHead, Save(AsaFace.BuildWhite(head, s, whitePivot)), matWhite));
                    AsaFace.EyeBasis(head, s, out Vector3 et1, out Vector3 et2, out Vector3 en);
                    eyeWhite.transform.localRotation = Quaternion.LookRotation(en, et2);
                    NoShadow(Part("Eye" + sideName[s], eyeWhite.transform, new Vector3(0f, 0f, AsaFace.IrisForward(head, s)), irisMesh, matIris));
                    Vector3 lidPivot = AsaFace.LidPivot(head, s);
                    var lid = NoShadow(Part("Lid" + sideName[s], ht, lidPivot - pvHead, Save(AsaFace.BuildLid(head, s, lidPivot)), matLid, matLash));
                    Vector2 bc = AsaFace.BrowCentre(s);
                    Vector3 browPivot = AsaFace.Point(head, bc.x, bc.y, 0f);
                    var brow = NoShadow(Part("Brow" + sideName[s], ht, browPivot - pvHead, Save(AsaFace.BuildBrow(head, s, browPivot)), matBrow));
                    whites[s] = eyeWhite.transform; lids[s] = lid.transform; brows[s] = brow.transform;
                }
                Vector3 mouthPivot = AsaFace.Point(head, AsaFace.MouthCentre.x, AsaFace.MouthCentre.y, 0f);
                var mouth = Part("Mouth", ht, mouthPivot - pvHead, null);
                var closed = NoShadow(Part("MouthClosed", mouth.transform, Vector3.zero, Save(AsaFace.BuildMouth(head, sp.mouthClosed, mouthPivot)), matLip, matMouthDark, matTeeth));
                var open = NoShadow(Part("MouthOpen", mouth.transform, Vector3.zero, Save(AsaFace.BuildMouth(head, sp.mouthOpen, mouthPivot)), matLip, matMouthDark, matTeeth));
                open.SetActive(false);

                // ---- success: swap the cartoon body out and wire the villager
                for (int i = body.childCount - 1; i >= 0; i--)
                {
                    var c = body.GetChild(i);
                    if (c != tt) UnityEngine.Object.DestroyImmediate(c.gameObject);
                }
                while (tt.childCount > 0) tt.GetChild(0).SetParent(body, false);
                UnityEngine.Object.DestroyImmediate(tmp);
                tmp = null;

                v.head = ht;
                v.eyes = whites;
                v.lids = lids;
                v.brows = brows;
                v.lidDrop = AsaFace.LidDropPx * headS;
                v.lidForward = 0f;
                v.mouthClosed = closed;
                v.mouthOpen = open;
                v.spinner = null;
                EditorUtility.SetDirty(v);
                AssetDatabase.SaveAssets();

                Debug.Log(string.Format(
                    "[God's Rhythm] Stylised {0}: {1} triangles, {2} textures, {3:0.0}s; toon shader {4}; height {5:0.00} m, head pivot y {6:0.00}; front mask x{7}-{8} y{9}-{10}; assets in {11}",
                    sp.label, _tris, Jobs.Count, clock.Elapsed.TotalSeconds, matBody.shader != null ? matBody.shader.name : "none",
                    sp.height, headAt.y, front.left, front.right, front.top, front.bottom, _dir));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[God's Rhythm] Stylised " + sp.label + " FAILED at step \"" + _step + "\"; keeping the cartoon villager: " + e);
                if (tmp != null) UnityEngine.Object.DestroyImmediate(tmp);
                return false;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                Jobs.Clear();
                AsaRig.Height = oldHeight;
                _dir = oldDir;
            }
        }

        /// <summary>The concept-art folder holding this villager's pictures (the repo's docs folder, found from the package).</summary>
        private static string FindVillagerRefDir(StylisedSpec sp)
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
            catch (Exception) { /* fall through */ }
            string project = Directory.GetParent(Application.dataPath).FullName;
            tried.Add(Path.Combine(project, "docs", "concept-art", "characters"));
            tried.Add(Path.Combine(project, "..", "docs", "concept-art", "characters"));
            tried.Add(Path.Combine(project, "..", "gods-rhythm", "docs", "concept-art", "characters"));
            foreach (var t in tried)
                if (Directory.Exists(t) && File.Exists(Path.Combine(t, sp.front)) && File.Exists(Path.Combine(t, sp.back)) && File.Exists(Path.Combine(t, sp.side)))
                    return Path.GetFullPath(t);
            throw new FileNotFoundException("the pictures for " + sp.label + " (" + sp.front + ", " + sp.back + ", " + sp.side + ") were not found. Looked in:\n  " + string.Join("\n  ", tried));
        }
    }
}
