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
                case "captain": return StylisedSpec.Captain();
                case "tamsin": return StylisedSpec.Tamsin();
                case "wick": return StylisedSpec.Wick();
                case "oyo": return StylisedSpec.Oyo();
                case "elder": return StylisedSpec.SeaElder();
                case "spirit": return StylisedSpec.SongSpirit();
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
                if (sp.sole <= 0f) { sp.top = front.top; sp.sole = front.bottom - 3f; } // read off the silhouette

                // ---- body: inflated silhouette
                Step(sp.label + ": inflate the body silhouette", 0.1f);
                var mask = StylisedBody.BodyMask(sp, front);
                StylisedBody.Shape(sp, mask, front, side, out float[] depth, out float[] depthBack, out float[] rowB, out float[] rowF);
                Mesh mBody = StylisedBody.BuildMesh(sp, mask, depth, StylisedBody.GridStep(mask), depthBack, rowB, rowF);
                Step(sp.label + ": paint the body", 0.25f);
                const int AW = 2048, AH = 2048;
                var atlas = StylisedBody.BuildAtlas(sp, front, back, AW, AH);
                AsaImg.Delight(atlas, AW, AH, 0.3f);
                if (sp.liftSkin) AsaImg.LiftSkin(atlas, sp.skin, 0.18f, false);
                AsaImg.Painterly(atlas, AW, AH, 3, 2, 22f, 8f, 0f, 1.05f, sp.paintBrightness, false);
                var jBody = Png(sp.label + "Body_Albedo", atlas, AW, AH, TextureWrapMode.Clamp, TextureWrapMode.Clamp, true);
                var sideAtlas = StylisedBody.BuildSideAtlas(sp, front, back, side, LoadSideB(sp, refDir), 1024, 2048, rowB, rowF);
                AsaImg.Delight(sideAtlas, 1024, 2048, 0.3f);
                AsaImg.Painterly(sideAtlas, 1024, 2048, 3, 2, 22f, 8f, 0f, 1.05f, sp.paintBrightness, false);
                var jSide = Png(sp.label + "Flank_Albedo", sideAtlas, 1024, 2048, TextureWrapMode.Clamp, TextureWrapMode.Clamp);

                if (sp.hair == 5)
                {
                    // No human head to rebuild (Oyo the fish-folk): the whole painted figure is the body. No blink or mouth flap.
                    AssetDatabase.Refresh();
                    jBody.tex = AsaImg.Import(jBody.path, false, false, false, jBody.wu, jBody.wv, 2048, jBody.hq);
                    jSide.tex = AsaImg.Import(jSide.path, false, false, false, jSide.wu, jSide.wv, 2048, jSide.hq);
                    var matWhole = Toon(sp.label + "TintBody", Color.white, jBody.tex, new Color(0.78f, 0.78f, 0.88f), true, null, Color.black);
                    var matFlank5 = Toon(sp.label + "TintFlank", Color.white, jSide.tex, new Color(0.78f, 0.78f, 0.88f), true, null, Color.black);
                    Save(mBody);
                    for (int i = body.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(body.GetChild(i).gameObject);
                    Part("Torso", body, Vector3.zero, mBody, matWhole, matFlank5);
                    v.head = null; v.eyes = new Transform[0]; v.lids = new Transform[0]; v.brows = new Transform[0];
                    v.mouthClosed = null; v.mouthOpen = null; v.spinner = null;
                    WirePaintedFace(sp, depth, body, out Transform[] paintedLids, out GameObject paintedMouth, out float lidPop);
                    v.lids = paintedLids; v.lidDrop = 0f; v.lidForward = lidPop; v.mouthOpen = paintedMouth;
                    EditorUtility.SetDirty(v);
                    AssetDatabase.SaveAssets();
                    Debug.Log(string.Format("[God's Rhythm] Stylised {0}: {1} triangles, 1 texture, {2:0.0}s (painted figure only, no face rig); assets in {3}", sp.label, _tris, clock.Elapsed.TotalSeconds, _dir));
                    return true;
                }
                // ---- head: Asa's rig in Asa's pixel space, scaled to this face
                Step(sp.label + ": build the head", 0.45f);
                float cs = sp.MetresPerPx;
                float headS = cs * sp.HeadK * sp.headEnlarge;                  // metres per Asa-head pixel
                AsaRig.Height = headS * (AsaRig.SOLE - AsaRig.TOP);
                AsaHead head = new StylisedFaceHead(sp);
                var cap = new AsaHairCap();
                Vector3 pvHead = Wp(AsaHead.CXH, AsaHead.NeckY, AsaHead.ZH);
                bool faceOnly = sp.hair >= 3; // the hat and hair stay painted on the body shell: only the face, from the brow down
                Mesh mHead = AsaRig.SurfaceMesh(sp.label + "Head", head.P, head.Centre, 90, faceOnly ? 70 : 90, true, pvHead, faceOnly ? head.VAt(100f) : 0f, 1f);
                var hoodShape = new StylisedHood();
                Mesh mCap = faceOnly ? null : sp.hair == 2
                    ? AsaRig.SurfaceMesh(sp.label + "Hood", hoodShape.Folded, hoodShape.Centre, 108, 56, true, pvHead)
                    : AsaRig.SurfaceMesh(sp.label + "HairCap", cap.P, cap.Centre, 64, 40, true, pvHead);
                Mesh mLocks = null, mExtra = null;
                if (sp.hair < 2 && sp.locks > 0)
                {
                    var reach = new float[260];
                    for (int i = 0; i < reach.Length; i++) reach[i] = sp.hairReach;
                    mLocks = AsaHairWork.BuildLocks(cap, reach, pvHead, sp.locks, 8, 5, sp.hairCurl, sp.hairLength, sp.hairRadius, sp.hairSpiky);
                    mLocks.name = sp.label + "HairLocks";
                }
                if (sp.hair == 1) mExtra = StylisedHead.BuildBun(pvHead);
                if (sp.hair == 2 || sp.hair == 3) mExtra = StylisedHead.BuildBeard(head, pvHead);
                if (mExtra != null) mExtra.name = sp.label + mExtra.name;

                var headAtlas = AsaImg.Bake(512, 512, head.P, head.Centre, true, StylisedHead.FacePaint(sp));
                var jHead = Png(sp.label + "Head_Albedo", headAtlas.albedo, 512, 512, TextureWrapMode.Repeat, TextureWrapMode.Clamp, true);
                var jLock = Png(sp.label + "Hair_Albedo", AsaHairWork.LockTexture(sp.hairMid, sp.hairShadow, sp.hairLight, 128, 256), 128, 256, TextureWrapMode.Repeat, TextureWrapMode.Clamp);
                var jIris = Png(sp.label + "Iris_Albedo", AsaFace.IrisTexture(sp.iris, 128), 128, 128, TextureWrapMode.Clamp, TextureWrapMode.Clamp, true);
                TexJob jHood = null;
                if (sp.hair == 2)
                {
                    Color shawl = AsaImg.MeanColor(front, sp.cx - 150f, sp.CutY + 50f, sp.cx - 60f, sp.CutY + 110f, sp.hoodColor);
                    jHood = Png(sp.label + "Hood_Albedo", StylisedHead.ClothTexture(Color.Lerp(shawl, sp.hoodColor, 0.75f), 256), 256, 256, TextureWrapMode.Repeat, TextureWrapMode.Repeat);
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
                var matFlank = Toon(n + "Flank", white, jSide.tex, clothShade, true, null, black);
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
                Part("Torso", tt, Vector3.zero, Save(mBody), matBody, matFlank);
                // with the hull the neck is where the profile picture has it; the old shell is centred on z = 0
                int neckRow = Mathf.Clamp((int)(sp.CutY + 12f), 0, StylisedBody.H - 1);
                float neckZ = rowB != null ? (rowB[neckRow] + rowF[neckRow]) * 0.5f : sp.headZ;
                Vector3 headAt = new Vector3(0f, (sp.sole - sp.NeckY) * cs, neckZ * cs);
                var goHead = Part("Head", tt, headAt, Save(mHead), matHead);
                var ht = goHead.transform;
                var goHair = Part("Hair", ht, Vector3.zero, mCap != null ? Save(mCap) : null, matCap);
                if (mLocks != null) NoShadow(Part("Strands", goHair.transform, Vector3.zero, Save(mLocks), matLocks));
                if (mExtra != null) Part(sp.hair == 1 ? "Bun" : "Beard", ht, Vector3.zero, Save(mExtra), sp.hair == 1 ? matCap : matLocks);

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

        /// <summary>
        /// A cast member (CastPresence: the Sea Elder, the Song Spirit) as a painted figure. The sculpted model's
        /// renderers are removed but every transform, light and effect anchor stays, so everything the runtime
        /// animates still exists; blink lids and a talking mouth patch are wired like the crew's, and the brightest
        /// painted markings emit so they glow. On failure the sculpted model is left untouched.
        /// </summary>
        public static bool BuildCastBody(string key, Transform body, CastPresence cp)
        {
            var sp = VillagerSpec(key);
            if (sp == null || body == null || cp == null) return false;
            string oldDir = _dir;
            _step = "start";
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                _dir = "Assets/GodsRhythm/Trials/Cast" + sp.label;
                _tris = 0;
                Jobs.Clear();
                Step(sp.label + ": load the pictures", 0.05f);
                string refDir = FindVillagerRefDir(sp);
                var front = AsaImg.Load(Path.Combine(refDir, sp.front), "front", sp.lumThr);
                var back = AsaImg.Load(Path.Combine(refDir, sp.back), "back", sp.lumThr);
                var side = AsaImg.Load(Path.Combine(refDir, sp.side), "side", sp.lumThr);
                PrepareFolders();
                if (sp.sole <= 0f) { sp.top = front.top; sp.sole = front.bottom - 3f; }

                Step(sp.label + ": inflate the silhouette", 0.2f);
                var mask = StylisedBody.BodyMask(sp, front);
                StylisedBody.Shape(sp, mask, front, side, out float[] depth, out float[] depthBack, out float[] rowB, out float[] rowF);
                Mesh mBody = StylisedBody.BuildMesh(sp, mask, depth, StylisedBody.GridStep(mask), depthBack, rowB, rowF);
                Step(sp.label + ": paint", 0.4f);
                const int AW = 2048, AH = 2048;
                var atlas = StylisedBody.BuildAtlas(sp, front, back, AW, AH);
                AsaImg.Delight(atlas, AW, AH, 0.3f);
                AsaImg.Painterly(atlas, AW, AH, 3, 2, 22f, 8f, 0f, 1.05f, sp.paintBrightness, false);
                var jBody = Png(sp.label + "Body_Albedo", atlas, AW, AH, TextureWrapMode.Clamp, TextureWrapMode.Clamp, true);
                var sideAtlas = StylisedBody.BuildSideAtlas(sp, front, back, side, LoadSideB(sp, refDir), 1024, 2048, rowB, rowF);
                AsaImg.Delight(sideAtlas, 1024, 2048, 0.3f);
                AsaImg.Painterly(sideAtlas, 1024, 2048, 3, 2, 22f, 8f, 0f, 1.05f, sp.paintBrightness, false);
                var jSide = Png(sp.label + "Flank_Albedo", sideAtlas, 1024, 2048, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
                TexJob jGlow = null;
                if (sp.glow > 0f)
                {
                    var em = new Color32[atlas.Length];
                    for (int i = 0; i < em.Length; i++)
                    {
                        Color32 s = atlas[i];
                        int mx = Mathf.Max(s.r, Mathf.Max(s.g, s.b)), mn = Mathf.Min(s.r, Mathf.Min(s.g, s.b));
                        float e = AsaImg.Smooth(195f, 250f, mx) * AsaImg.Smooth(20f, 70f, mx - mn); // bright and coloured
                        em[i] = new Color32((byte)(s.r * e), (byte)(s.g * e), (byte)(s.b * e), 255);
                    }
                    jGlow = Png(sp.label + "Body_Emission", em, AW, AH, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
                }
                Step(sp.label + ": import", 0.7f);
                AssetDatabase.Refresh();
                foreach (var j in Jobs) { _step = "import texture " + j.path; j.tex = AsaImg.Import(j.path, false, false, false, j.wu, j.wv, 2048, j.hq); }
                var mat = Toon(sp.label + "TintBody", Color.white, jBody.tex, new Color(0.78f, 0.78f, 0.88f), true, jGlow != null ? jGlow.tex : null,
                    jGlow != null ? new Color(1.4f * sp.glow, 1.4f * sp.glow, 1.4f * sp.glow, 1f) : Color.black);
                var matCastFlank = Toon(sp.label + "TintFlank", Color.white, jSide.tex, new Color(0.78f, 0.78f, 0.88f), true, null, Color.black);
                Save(mBody);

                // Take the sculpted model's visuals away (components only: transforms, lights and anchors stay).
                Step(sp.label + ": assemble", 0.9f);
                foreach (var mr in body.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null) continue;
                    var mf = mr.GetComponent<MeshFilter>();
                    UnityEngine.Object.DestroyImmediate(mr);
                    if (mf != null) UnityEngine.Object.DestroyImmediate(mf);
                }
                Part("Torso", body, Vector3.zero, mBody, mat, matCastFlank);
                WirePaintedFace(sp, depth, body, out Transform[] lids, out GameObject mouth, out float lidPop);
                cp.eyes = new Transform[0];
                cp.lids = lids; cp.lidDrop = 0f; cp.lidForward = lidPop;
                cp.mouthClosed = null; cp.mouthOpen = mouth;
                cp.glows = new Renderer[0]; // the painted glow is steady (emission map)
                EditorUtility.SetDirty(cp);
                AssetDatabase.SaveAssets();
                Debug.Log(string.Format("[God's Rhythm] Stylised {0}: {1} triangles, {2} textures, {3:0.0}s; height {4:0.00} m; assets in {5}", sp.label, _tris, Jobs.Count, clock.Elapsed.TotalSeconds, sp.height, _dir));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[God's Rhythm] Stylised " + sp.label + " FAILED at step \"" + _step + "\"; keeping the sculpted model: " + e);
                return false;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                Jobs.Clear();
                _dir = oldDir;
            }
        }

        /// <summary>
        /// Life for a painted face: a skin-coloured lid hidden just inside the shell behind each eye (the runtime's
        /// blink pushes it forward and squashes it to 35 %, so it is built tall) and a dark mouth patch shown while talking.
        /// </summary>
        private static void WirePaintedFace(StylisedSpec sp, float[] depth, Transform body, out Transform[] lids, out GameObject mouth, out float lidPop)
        {
            const float hide = 5f, show = 4f; // pixels behind / in front of the shell
            lidPop = (hide + show) * sp.MetresPerPx;
            mouth = null;
            var list = new List<Transform>();
            if (sp.eyes != null)
            {
                var matLid = Toon(sp.label + "TintLid", sp.lidColor, null, new Color(0.9f, 0.8f, 0.8f), false, null, Color.black, 0.36f, 0f);
                for (int e = 0; e + 3 < sp.eyes.Length; e += 4)
                {
                    var mesh = StylisedBody.Patch(sp, depth, sp.label + "Lid" + (e / 4), sp.eyes[e], sp.eyes[e + 1], sp.eyes[e + 2] * 1.25f, sp.eyes[e + 3] * 1.25f / 0.35f, -hide, out Vector3 pivot);
                    list.Add(NoShadow(Part(e == 0 ? "LidR" : "LidL", body, pivot, Save(mesh), matLid)).transform);
                }
            }
            if (sp.mouth != null)
            {
                var matMouth = Toon(sp.label + "TintMouthInside", new Color(0.24f, 0.08f, 0.09f, 1f), null, new Color(0.85f, 0.8f, 0.82f), false, null, Color.black);
                var mesh = StylisedBody.Patch(sp, depth, sp.label + "MouthOpen", sp.mouth[0], sp.mouth[1], sp.mouth[2], sp.mouth[3], 3f, out Vector3 pivot);
                mouth = NoShadow(Part("MouthOpen", body, pivot, Save(mesh), matMouth));
                mouth.SetActive(false);
            }
            lids = list.ToArray();
        }

        /// <summary>The sheet's second profile picture (side_b), if it is there.</summary>
        private static AsaRefView LoadSideB(StylisedSpec sp, string refDir)
        {
            string file = Path.Combine(refDir, sp.side.Replace("side_a", "side_b"));
            if (file.EndsWith(sp.side) || !File.Exists(file)) return null;
            try { return AsaImg.Load(file, "side_b", sp.lumThr); } catch (Exception) { return null; }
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
