using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEngine;
using UnityEngine.Rendering;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Interiors module: every village hut gets a walk-in room. Pressing Interact at the front door (on the
    // porch) fades through to the room, which is built out of sight high above its hut (so the map arrow
    // still points at the right house) inside a dark void box, and back out again through the inside door.
    //
    // The room is a one-sided shell (floor, panelled and plastered walls, the underside of the roof): the
    // indoor camera may sit outside it and look in like a doll's house. A shadow-only outer box keeps the sun
    // out; one warm point light (the hearth, no shadows) lights it. Furniture is merged by material into a
    // handful of meshes with shadows off: a bed, table and stools, shelves of jars and books, a chest of
    // drawers, a stone hearth, a rug, barrels and crates. Each house hides things to find (InteriorLoot):
    // song shards, hearts, Pieces of Heart and map fragments in pots, drawers and under the bed, and the
    // red-shutter cottage keeps a Heart Container in a treasure chest. Found things are WorldFlags.
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>Walk-in house interiors with hidden finds. Runs after the village is dressed.</summary>
        static partial void BuildInteriors(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        // Room size (a little roomier than the hut outside, so the camera has space), wall height to the
        // eaves and the roof pitch (rise per metre).
        private const float IntW = 5.0f, IntD = 4.4f, IntH = 2.6f, IntPitch = 0.72f;
        // Rooms float this high above their huts (out of sight: past the camera's far plane from the ground),
        // each house another IntSpacing up so the dark void boxes never overlap.
        // (2000 m: the camera's far plane is 1600 m since the world rescale, so 1400 m would show from the ground.)
        private const float IntAltitude = 2000f, IntSpacing = 90f;
        private const float IntVoidHalf = 18f;

        private static Material _intShell, _intCloth, _intStone, _intVoid, _intParchment;

        static partial void BuildInteriors(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            var village = GameObject.Find("Village");
            var huts = new List<Transform>();
            if (village != null)
                foreach (Transform c in village.transform) if (c.name == "Hut") huts.Add(c);
            if (huts.Count == 0)
            {
                Debug.LogWarning("[God's Rhythm] Interiors: no village huts found, no interiors built.");
                return;
            }

            // Own random streams (restored afterwards), so the modules after this one lay out as before.
            var savedRng = _rng;
            var savedArch = _archRng;
            _rng = new System.Random(6161);
            _archRng = new System.Random(6262);
            int tris = 0, finds = 0;
            var summary = new List<string>();
            try
            {
                if (_archWood == null) ArchMaterials();
                IntMaterials();
                var kit = InteractablesMakeKit(m, systems);
                var root = new GameObject("House Interiors").transform;
                for (int i = 0; i < huts.Count; i++)
                    tris += IntHouse(huts[i], i, root, m, kit, ref finds, summary);
                if (systems != null && systems.GetComponent<InteriorDirector>() == null) systems.AddComponent<InteriorDirector>();
            }
            finally
            {
                _rng = savedRng;
                _archRng = savedArch;
            }
            Debug.Log("[God's Rhythm] Interiors: " + huts.Count + " walk-in houses (" + tris + " triangles), " + finds +
                      " hidden finds. " + string.Join(" | ", summary));
        }

        // =====================================================================
        // Materials
        // =====================================================================

        private static void IntMaterials()
        {
            // The room shell: one-sided, so no outline (an inverted hull would draw over the cut-away walls).
            _intShell = Mats.Toon("InteriorWoodShell", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(_intShell, "_ShadeColor", new Color(0.66f, 0.58f, 0.68f));
            Mats.SetFloat(_intShell, "_BandSoftness", 0.25f);
            Mats.SetFloat(_intShell, "_AmbientStrength", 0.32f);
            Mats.SetFloat(_intShell, "_RimStrength", 0f);
            Mats.SetFloat(_intShell, "_SkyRim", 0f);
            Mats.Paint(_intShell, 0.22f, 2.4f);

            _intCloth = Mats.Toon("InteriorCloth", Color.white, vertexColor: true);
            Mats.SetColor(_intCloth, "_ShadeColor", new Color(0.68f, 0.60f, 0.72f));
            Mats.SetColor(_intCloth, "_OutlineColor", new Color(0.16f, 0.10f, 0.10f));
            Mats.SetFloat(_intCloth, "_OutlineWidth", 0.8f);
            Mats.SetFloat(_intCloth, "_BandSoftness", 0.3f);
            Mats.Paint(_intCloth, 0.14f, 3f);

            _intStone = Mats.Toon("InteriorHearthStone", Color.white, vertexColor: true);
            Mats.SetColor(_intStone, "_ShadeColor", new Color(0.60f, 0.58f, 0.68f));
            Mats.SetFloat(_intStone, "_BandSoftness", 0.2f);
            Mats.Paint(_intStone, 0.18f, 1.3f);

            _intParchment = Mats.Toon("MapParchment", new Color(0.95f, 0.87f, 0.68f));

            // The dark around the doll's-house room (seen past the cut-away walls).
            _intVoid = Mats.Make("InteriorVoid", "Universal Render Pipeline/Unlit", "Unlit/Color", new Color(0.035f, 0.026f, 0.03f));
        }

        // =====================================================================
        // One house
        // =====================================================================

        private static int IntHouse(Transform hut, int index, Transform root, Mats m, InteractablesKit kit, ref int finds, List<string> summary)
        {
            Color[] paints = { new Color(0.34f, 0.52f, 0.60f), new Color(0.56f, 0.30f, 0.26f), new Color(0.42f, 0.54f, 0.36f) };
            string[] names = { "Blue-shutter Cottage", "Red-shutter Cottage", "Green-shutter Cottage" };
            Color paint = paints[index % paints.Length];
            string houseName = names[index % names.Length] + (index >= names.Length ? " " + (index + 1) : "");
            float mx = index % 2 == 1 ? -1f : 1f; // mirror the layout in every other house
            const float hw = IntW * 0.5f, hd = IntD * 0.5f;
            float ridgeY = IntH + IntPitch * hd;
            Vector3 P(float x, float y, float z) => new Vector3(x * mx, y, z);

            var room = new GameObject("Interior - " + houseName).transform;
            room.SetParent(root, false);
            room.SetPositionAndRotation(new Vector3(hut.position.x, IntAltitude + index * IntSpacing, hut.position.z), Quaternion.Euler(0f, hut.eulerAngles.y, 0f));

            Color wallTone = Color.Lerp(new Color(0.60f, 0.47f, 0.35f), new Color(0.70f, 0.55f, 0.38f), ArchR01());
            Color floorTone = new Color(0.52f, 0.39f, 0.28f);
            Color plaster = Color.Lerp(new Color(0.94f, 0.87f, 0.72f), paint, 0.08f);
            Color timber = new Color(0.45f, 0.33f, 0.24f);
            Color furniture = Color.Lerp(timber, wallTone, 0.45f);
            int tris = 0;

            // ---------------- Shell (with its flat trim, door and window), shadow box and void
            var shell = new ArchMesh();
            IntShell(shell, mx, wallTone, floorTone, plaster, ridgeY);
            IntShellTrim(shell, mx, timber, furniture, paint);
            tris += IntMesh("Interior Shell", room, shell.B, _intShell, ShadowCastingMode.Off, true, "IntShell" + index);

            var shadowBox = new ArchMesh();
            IntShadowBox(shadowBox, ridgeY);
            IntMesh("Interior Shadow Box", room, shadowBox.B, _intShell, ShadowCastingMode.ShadowsOnly, true, "IntShadowBox" + index, receive: false);

            var voidBox = new ArchMesh();
            Color dark = new Color(0.035f, 0.026f, 0.03f);
            IntBoxFaces(voidBox, new Vector3(0f, 2f, 0f), Vector3.one * IntVoidHalf, true, dark);
            IntMesh("Interior Void", room, voidBox.B, _intVoid, ShadowCastingMode.Off, true, "IntVoid" + index, receive: false);

            // ---------------- Timber: beams and furniture (one mesh, wood material). Wall trim, the door and the
            // window are flat one-sided strips in the shell (IntShellTrim), so they vanish like the walls when the
            // camera looks in from outside instead of blocking the view.
            var wood = new ArchMesh();
            var cloth = new B();
            var stone = new B();
            var clay = new B();

            // Tie beams, the ridge beam and rafters (just under the roof boards).
            foreach (float z in new[] { -hd * 0.5f, hd * 0.5f })
                ArchLog(wood, new Vector3(-hw + 0.05f, IntH - 0.02f, z), new Vector3(hw - 0.05f, IntH - 0.02f, z), 0.085f, 0.08f, ArchWoodCol(timber), 700 + index * 11 + (int)(z * 10f), 8);
            ArchLog(wood, new Vector3(-hw + 0.05f, ridgeY - 0.12f, 0f), new Vector3(hw - 0.05f, ridgeY - 0.12f, 0f), 0.09f, 0.085f, ArchWoodCol(timber), 760 + index, 8);
            float slopeDrop = 0.07f / Mathf.Cos(Mathf.Atan(IntPitch));
            foreach (float x in new[] { -1.9f, -0.65f, 0.65f, 1.9f })
                foreach (float sz in new[] { -1f, 1f })
                    ArchLog(wood, new Vector3(x, IntH + 0.02f - slopeDrop, sz * (hd - 0.08f)), new Vector3(x, ridgeY - 0.1f - slopeDrop, 0f), 0.055f, 0.05f,
                        ArchWoodCol(timber), 800 + index * 17 + (int)(x * 10f) + (int)(sz * 3f), 6);

            // ---------------- Bed (bed-side wall, at the back)
            const float bedX = -1.95f;
            {
                foreach (float dx in new[] { -0.47f, 0.47f })
                {
                    IntBlock(wood, P(bedX + dx, 0.475f, 2.0f), new Vector3(0.09f, 0.95f, 0.09f), ArchWoodCol(furniture));
                    IntBlock(wood, P(bedX + dx, 0.3f, 0.1f), new Vector3(0.09f, 0.6f, 0.09f), ArchWoodCol(furniture));
                    IntBlock(wood, P(bedX + dx, 0.32f, 1.05f), new Vector3(0.06f, 0.16f, 1.82f), ArchWoodCol(furniture), 2);
                }
                foreach (float z in new[] { 0.1f, 2.0f })
                    IntBlock(wood, P(bedX, 0.32f, z), new Vector3(0.86f, 0.16f, 0.06f), ArchWoodCol(furniture));
                foreach (var (xc, w) in ArchSplit(-0.43f, 0.43f, 0.21f, 0.01f))
                    IntBlock(wood, P(bedX + xc, 0.66f, 2.0f), new Vector3(w, 0.5f, 0.04f), ArchWoodCol(furniture));
                IntBlock(wood, P(bedX, 0.52f, 0.1f), new Vector3(0.86f, 0.12f, 0.04f), ArchWoodCol(furniture));

                Color blanket = Color.Lerp(paint, new Color(0.9f, 0.85f, 0.75f), 0.15f);
                cloth.Append(PM.Box(new Vector3(0.9f, 0.18f, 1.84f), new Color(0.93f, 0.9f, 0.82f), new Color(0.78f, 0.74f, 0.68f)),
                    Matrix4x4.TRS(P(bedX, 0.48f, 1.06f), Quaternion.identity, Vector3.one), Color.white);
                cloth.Append(PM.Box(new Vector3(0.98f, 0.06f, 1.25f), ArchC(blanket, 1.1f), ArchC(blanket, 0.9f)),
                    Matrix4x4.TRS(P(bedX, 0.6f, 0.72f), Quaternion.identity, Vector3.one), Color.white);
                foreach (float dx in new[] { -0.5f, 0.5f })
                    cloth.Append(PM.Box(new Vector3(0.03f, 0.26f, 1.25f), ArchC(blanket, 0.95f), ArchC(blanket, 0.75f)),
                        Matrix4x4.TRS(P(bedX + dx, 0.48f, 0.72f), Quaternion.identity, Vector3.one), Color.white);
                cloth.Append(PM.Box(new Vector3(0.98f, 0.08f, 0.16f), new Color(0.95f, 0.92f, 0.85f), new Color(0.85f, 0.82f, 0.76f)),
                    Matrix4x4.TRS(P(bedX, 0.62f, 1.36f), Quaternion.identity, Vector3.one), Color.white);
                cloth.Append(PM.Blob(index * 3.1f + 1f, new Color(0.98f, 0.96f, 0.9f), new Color(0.82f, 0.8f, 0.76f), 0.12f, 1),
                    Matrix4x4.TRS(P(bedX, 0.66f, 1.76f), Quaternion.identity, new Vector3(0.34f, 0.12f, 0.2f)), Color.white);
                IntCollider(room, "Bed", P(bedX, 0.33f, 1.05f), new Vector3(1.06f, 0.66f, 2.04f), false);
            }

            // ---------------- Rug
            {
                Color rugBase = Color.Lerp(paint, new Color(0.82f, 0.66f, 0.46f), 0.35f);
                Color border = ArchC(paint, 0.7f);
                Color cream = new Color(0.94f, 0.88f, 0.74f);
                Vector3 c = P(0.15f, 0f, -0.15f);
                cloth.Append(PM.Box(new Vector3(2.4f, 0.014f, 1.7f), rugBase, rugBase), Matrix4x4.TRS(c + Vector3.up * 0.007f, Quaternion.identity, Vector3.one), Color.white);
                foreach (float sz in new[] { -1f, 1f })
                    cloth.Append(PM.Box(new Vector3(2.2f, 0.016f, 0.08f), border, border), Matrix4x4.TRS(c + new Vector3(0f, 0.008f, sz * 0.72f), Quaternion.identity, Vector3.one), Color.white);
                foreach (float sx in new[] { -1f, 1f })
                    cloth.Append(PM.Box(new Vector3(0.08f, 0.016f, 1.52f), border, border), Matrix4x4.TRS(c + new Vector3(sx * 1.1f, 0.008f, 0f), Quaternion.identity, Vector3.one), Color.white);
                foreach (float x in new[] { -0.55f, 0f, 0.55f })
                    cloth.Append(PM.Box(new Vector3(0.07f, 0.016f, 1.2f), cream, cream), Matrix4x4.TRS(c + new Vector3(x, 0.009f, 0f), Quaternion.identity, Vector3.one), Color.white);
            }

            // ---------------- Table, two stools, bread and apples
            {
                Vector3 t = P(0.35f, 0f, 0.3f);
                foreach (var (zc, w) in ArchSplit(-0.38f, 0.38f, 0.26f, 0.008f))
                    IntBlock(wood, t + new Vector3(0f, 0.765f, zc), new Vector3(1.2f, 0.05f, w), ArchWoodCol(furniture), 2);
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                        ArchLog(wood, t + new Vector3(sx * 0.52f, 0f, sz * 0.29f), t + new Vector3(sx * 0.52f, 0.74f, sz * 0.29f), 0.045f, 0.04f, ArchWoodCol(furniture), 950 + index * 7 + (int)(sx * 2f + sz), 6);
                IntBlock(wood, t + new Vector3(0f, 0.2f, 0f), new Vector3(1.0f, 0.05f, 0.05f), ArchWoodCol(furniture));
                IntCollider(room, "Table", t + new Vector3(0f, 0.39f, 0f), new Vector3(1.24f, 0.78f, 0.8f), false);

                foreach (float sz in new[] { -0.66f, 0.68f })
                {
                    Vector3 s = t + new Vector3(0f, 0f, sz);
                    IntBlock(wood, s + new Vector3(0f, 0.44f, 0f), new Vector3(0.36f, 0.05f, 0.36f), ArchWoodCol(furniture));
                    for (int k = 0; k < 3; k++)
                    {
                        float a = (k / 3f + 0.08f) * Mathf.PI * 2f;
                        Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        ArchLog(wood, s + dir * 0.17f, s + dir * 0.11f + Vector3.up * 0.42f, 0.025f, 0.022f, ArchWoodCol(furniture), 980 + index * 5 + k, 5);
                    }
                    IntCollider(room, "Stool", s + new Vector3(0f, 0.23f, 0f), new Vector3(0.36f, 0.46f, 0.36f), false);
                }

                cloth.Append(PM.Blob(index + 7f, new Color(0.86f, 0.62f, 0.34f), new Color(0.62f, 0.4f, 0.22f), 0.18f, 1),
                    Matrix4x4.TRS(t + new Vector3(-0.2f * mx, 0.84f, -0.05f), Quaternion.Euler(0f, 20f, 0f), new Vector3(0.17f, 0.08f, 0.1f)), Color.white);
                foreach (var ap in new[] { new Vector3(0.2f, 0.82f, 0.12f), new Vector3(0.29f, 0.82f, 0.02f) })
                    cloth.Append(PM.Blob(index + ap.x * 10f, new Color(0.9f, 0.25f, 0.2f), new Color(0.6f, 0.12f, 0.12f), 0.1f, 1),
                        Matrix4x4.TRS(t + new Vector3(ap.x * mx, ap.y, ap.z), Quaternion.identity, Vector3.one * 0.045f), Color.white);
                IntAppendMesh(clay, kit.PotRound, Matrix4x4.TRS(t + new Vector3(0.38f * mx, 0.79f, -0.15f), Quaternion.identity, new Vector3(0.42f, 0.22f, 0.42f)));
            }

            // ---------------- Shelves on the back wall (hearth side), with jars and books
            {
                Vector3 s = P(1.1f, 0f, hd - 0.17f);
                foreach (float dx in new[] { -0.74f, 0.74f })
                    IntBlock(wood, s + new Vector3(dx, 0.96f, 0f), new Vector3(0.05f, 1.92f, 0.32f), ArchWoodCol(furniture));
                float[] boards = { 0.1f, 0.58f, 1.06f, 1.54f, 1.9f };
                foreach (float y in boards)
                    IntBlock(wood, s + new Vector3(0f, y, 0f), new Vector3(1.53f, 0.035f, 0.32f), ArchWoodCol(furniture), 2);
                Color[] spines = { new Color(0.62f, 0.2f, 0.18f), new Color(0.2f, 0.32f, 0.55f), new Color(0.28f, 0.46f, 0.26f), new Color(0.72f, 0.58f, 0.3f), new Color(0.45f, 0.26f, 0.4f) };
                for (int b = 1; b <= 3; b++)
                {
                    float top = boards[b] + 0.0175f;
                    float x = -0.66f;
                    while (x < 0.62f)
                    {
                        if (ArchR01() < 0.45f)
                        {
                            float sc = ArchRange(0.3f, 0.42f);
                            IntAppendMesh(clay, ArchR01() < 0.5f ? kit.PotTall : kit.PotRound,
                                Matrix4x4.TRS(s + new Vector3(x + 0.1f, top, 0f), Quaternion.Euler(0f, ArchRange(0f, 360f), 0f), Vector3.one * sc));
                            x += 0.26f;
                        }
                        else
                        {
                            int nb = 2 + (int)(ArchR01() * 4f);
                            for (int k = 0; k < nb && x < 0.66f; k++)
                            {
                                float bw = ArchRange(0.045f, 0.07f), bh = ArchRange(0.2f, 0.27f);
                                float lean = k == nb - 1 && ArchR01() < 0.4f ? 12f : 0f;
                                var frame = Matrix4x4.TRS(s + new Vector3(x + bw * 0.5f, top + bh * 0.5f, 0.02f), Quaternion.Euler(0f, 0f, -lean), Vector3.one);
                                Color bc = ArchVary(spines[(int)(ArchR01() * spines.Length) % spines.Length], 0.1f);
                                cloth.Append(PM.Box(new Vector3(bw, bh, 0.18f), bc, ArchC(bc, 0.75f)), frame, Color.white);
                                x += bw + 0.006f;
                            }
                            x += 0.08f;
                        }
                    }
                }
                IntCollider(room, "Shelves", s + new Vector3(0f, 0.97f, 0f), new Vector3(1.55f, 1.94f, 0.34f), false);
            }

            // ---------------- Hearth (hearth-side wall) with a chimney breast, mantel, firewood
            Transform fireT;
            Light hearthLight;
            {
                Color sl = new Color(0.76f, 0.72f, 0.67f), sd = new Color(0.42f, 0.40f, 0.43f);
                void Stone(Vector3 at, Vector3 scale) =>
                    stone.Append(PM.Rock(ArchRange(0f, 100f), sl, sd, 0.28f), Matrix4x4.TRS(at, Quaternion.Euler(0f, ArchRange(0f, 360f), 0f), scale), Color.white);
                foreach (float x in new[] { 2.05f, 2.32f })
                    foreach (float z in new[] { 0.0f, 0.5f, 1.0f })
                        Stone(P(x, 0.05f, z), new Vector3(0.17f, 0.1f, 0.27f));
                foreach (float z in new[] { -0.14f, 1.14f })
                    for (int k = 0; k < 4; k++)
                        Stone(P(2.22f + ArchRange(-0.03f, 0.03f), 0.16f + k * 0.24f, z), new Vector3(0.24f, 0.15f, 0.15f));
                foreach (float z in new[] { 0.2f, 0.5f, 0.8f })
                    foreach (float y in new[] { 0.22f, 0.52f, 0.82f })
                        Stone(P(2.42f, y, z), new Vector3(0.09f, 0.17f, 0.17f));
                for (float y = 1.3f; y < 3.6f; y += 0.42f)
                    foreach (float z in new[] { 0.15f, 0.5f, 0.85f })
                        Stone(P(2.36f, y + ArchRange(-0.04f, 0.04f), z + ArchRange(-0.03f, 0.03f)), new Vector3(0.14f, 0.24f, 0.2f));
                IntBlock(wood, P(2.24f, 1.1f, 0.5f), new Vector3(0.26f, 0.12f, 1.56f), ArchWoodCol(timber), 2);
                Color charred = new Color(0.24f, 0.17f, 0.13f);
                ArchLog(wood, P(2.0f, 0.15f, 0.22f), P(2.32f, 0.2f, 0.78f), 0.06f, 0.055f, charred, 1010 + index, 6);
                ArchLog(wood, P(2.0f, 0.17f, 0.78f), P(2.32f, 0.22f, 0.24f), 0.06f, 0.055f, charred, 1020 + index, 6);
                foreach (float z in new[] { -0.4f, -0.58f })
                    ArchLog(wood, P(1.98f, 0.07f, z), P(2.44f, 0.07f, z), 0.07f, 0.065f, ArchWoodCol(new Color(0.55f, 0.42f, 0.3f)), 1030 + index + (int)(z * 10f), 7);
                ArchLog(wood, P(1.98f, 0.19f, -0.49f), P(2.44f, 0.19f, -0.49f), 0.065f, 0.06f, ArchWoodCol(new Color(0.55f, 0.42f, 0.3f)), 1040 + index, 7);

                // Flames: a few stretched glow blobs (their own renderer: the director flickers its scale).
                var fire = new B();
                fire.Append(PM.Blob(index + 3f, Color.white, Color.white, 0.3f, 1), Matrix4x4.TRS(new Vector3(0f, 0.2f, 0f), Quaternion.identity, new Vector3(0.16f, 0.26f, 0.16f)), Color.white);
                fire.Append(PM.Blob(index + 5f, Color.white, Color.white, 0.3f, 1), Matrix4x4.TRS(new Vector3(0.02f, 0.14f, 0.13f), Quaternion.identity, new Vector3(0.1f, 0.17f, 0.1f)), Color.white);
                fire.Append(PM.Blob(index + 9f, Color.white, Color.white, 0.3f, 1), Matrix4x4.TRS(new Vector3(-0.02f, 0.13f, -0.13f), Quaternion.identity, new Vector3(0.1f, 0.16f, 0.1f)), Color.white);
                var fireMesh = SaveMesh(fire.ToMesh("IntHearthFire" + index), "IntHearthFire" + index);
                fireT = MeshObj("Hearth Fire", room, fireMesh, kit.Glow, P(2.16f, 0.12f, 0.5f), Quaternion.identity, Vector3.one, outline: false, isStatic: false);
                var fr = fireT.GetComponent<MeshRenderer>();
                fr.shadowCastingMode = ShadowCastingMode.Off;
                fr.receiveShadows = false;
                tris += fire.T.Count / 3;

                var lightGo = new GameObject("Hearth Light");
                lightGo.transform.SetParent(room, false);
                lightGo.transform.localPosition = P(1.5f, 1.2f, 0.5f);
                hearthLight = lightGo.AddComponent<Light>();
                hearthLight.type = LightType.Point;
                hearthLight.range = 7.5f;
                hearthLight.intensity = 1.7f;
                hearthLight.color = new Color(1f, 0.74f, 0.46f);
                hearthLight.shadows = LightShadows.None;
                hearthLight.enabled = false; // the director lights only the room Asa is in

                IntCollider(room, "Hearth", P(2.2f, 0.6f, 0.5f), new Vector3(0.6f, 1.2f, 1.5f), false);
                // The chimney breast stops the camera too (so it never ends up looking through the stones).
                IntCollider(room, "Chimney Breast", P(2.34f, 2.4f, 0.5f), new Vector3(0.34f, 2.4f, 1.1f), false);
                IntCollider(room, "Firewood", P(2.21f, 0.13f, -0.49f), new Vector3(0.5f, 0.26f, 0.36f), false);
            }

            // ---------------- Chest of drawers (hearth-side wall, at the front)
            // (Every house hides something in the top drawer: it is built below with the loot.)
            Vector3 dresser = P(hw - 0.25f, 0f, -1.3f);
            float front = hw - 0.49f; // the drawer fronts' plane (unmirrored x)
            {
                IntBlock(wood, dresser + new Vector3(0f, 0.95f, 0f), new Vector3(0.52f, 0.04f, 1.04f), ArchWoodCol(furniture), 2);
                foreach (float dz in new[] { -0.48f, 0.48f })
                    IntBlock(wood, dresser + new Vector3(0f, 0.46f, dz), new Vector3(0.48f, 0.9f, 0.04f), ArchWoodCol(furniture));
                IntBlock(wood, P(hw - 0.03f, 0.46f, -1.3f), new Vector3(0.03f, 0.9f, 0.96f), ArchWoodCol(furniture));
                IntBlock(wood, dresser + new Vector3(0f, 0.04f, 0f), new Vector3(0.46f, 0.08f, 0.96f), ArchWoodCol(furniture * 0.85f));
                foreach (float y in new[] { 0.1f, 0.5f, 0.9f })
                    IntBlock(wood, P(front + 0.02f, y, -1.3f), new Vector3(0.04f, 0.04f, 0.96f), ArchWoodCol(furniture * 0.9f));
                // the bottom drawer (always shut)
                IntBlock(wood, P(front + 0.02f, 0.3f, -1.3f), new Vector3(0.035f, 0.34f, 0.9f), ArchWoodCol(furniture));
                ArchLog(wood, P(front, 0.3f, -1.3f), P(front - 0.05f, 0.3f, -1.3f), 0.025f, 0.028f, ArchIron, 1100 + index, 6);
                IntCollider(room, "Chest of Drawers", dresser + new Vector3(0f, 0.48f, 0f), new Vector3(0.5f, 0.96f, 1.02f), false);
            }

            // ---------------- Barrel and crates by the door (bed side)
            {
                Vector3 bp = P(-2.1f, 0f, -1.8f);
                ArchLog(wood, bp, bp + Vector3.up * 0.88f, 0.29f, 0.29f, ArchWoodCol(furniture), 1200 + index, 12);
                foreach (float y in new[] { 0.14f, 0.74f })
                    ArchRing(wood, bp + Vector3.up * y, Vector3.up, 0.295f, 0.018f, 16, ArchIron, 4);
                IntCollider(room, "Barrel", bp + Vector3.up * 0.45f, new Vector3(0.6f, 0.9f, 0.6f), false);

                Vector3 cp = P(-1.45f, 0f, -1.88f);
                IntCrate(wood, cp, 0.58f, furniture, timber);
                IntCrate(wood, cp + new Vector3(0.04f, 0.58f, 0.02f), 0.4f, furniture, timber);
                IntCollider(room, "Crates", cp + new Vector3(0f, 0.49f, 0f), new Vector3(0.6f, 0.98f, 0.6f), false);
            }

            tris += IntMesh("Interior Timber", room, wood.B, _archWood, ShadowCastingMode.Off, true, "IntTimber" + index);
            tris += IntMesh("Interior Cloth", room, cloth, _intCloth, ShadowCastingMode.Off, true, "IntCloth" + index);
            tris += IntMesh("Interior Hearth", room, stone, _intStone, ShadowCastingMode.Off, true, "IntHearth" + index);
            tris += IntMesh("Interior Jars", room, clay, kit.Clay, ShadowCastingMode.Off, true, "IntJars" + index);

            // ---------------- Walls you can't walk through (the camera may), floor, roof
            IntCollider(room, "Interior Floor", new Vector3(0f, -0.25f, 0f), new Vector3(IntW + 0.6f, 0.5f, IntD + 0.6f), false);
            foreach (float sz in new[] { -1f, 1f })
                IntCollider(room, "Interior Wall", new Vector3(0f, 2.9f, sz * (hd + 0.2f)), new Vector3(IntW + 0.8f, 6f, 0.4f), true);
            foreach (float sx in new[] { -1f, 1f })
                IntCollider(room, "Interior Wall", new Vector3(sx * (hw + 0.2f), 2.9f, 0f), new Vector3(0.4f, 6f, IntD + 0.8f), true);
            {
                float ang = Mathf.Atan(IntPitch) * Mathf.Rad2Deg;
                float slopeLen = hd / Mathf.Cos(Mathf.Atan(IntPitch));
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 mid = new Vector3(0f, (IntH + ridgeY) * 0.5f, sz * hd * 0.5f);
                    Quaternion r = Quaternion.Euler(sz < 0f ? -ang : ang, 0f, 0f);
                    Vector3 up = r * Vector3.up;
                    IntCollider(room, "Interior Roof", mid + up * 0.25f, new Vector3(IntW + 0.4f, 0.5f, slopeLen + 0.6f), true, r);
                }
            }

            // ---------------- Doors
            float porchY = hut.Find("Porch Plank") != null ? ArchHutF : 0f;
            var outsideDoor = IntPoint(hut, "Front Door (go in)", new Vector3(0f, porchY, -ArchHutD * 0.5f - 0.45f), Quaternion.identity);
            var outsideSpawn = IntPoint(hut, "Front Door (step out)", new Vector3(0f, porchY + 0.05f, -ArchHutD * 0.5f - 0.9f), Quaternion.Euler(0f, 180f, 0f));
            var insideSpawn = IntPoint(room, "Inside Door (arrive)", new Vector3(0f, 0.05f, -hd + 1.35f), Quaternion.identity);
            var insideDoor = IntPoint(room, "Inside Door (go out)", new Vector3(0f, 0f, -hd + 0.3f), Quaternion.identity);

            var house = room.gameObject.AddComponent<HouseInterior>();
            house.houseName = houseName;
            house.volumeCentre = new Vector3(0f, 2.2f, 0f);
            house.volumeSize = new Vector3(IntW + 0.6f, 5f, IntD + 0.6f);
            house.insideSpawn = insideSpawn;
            house.insideDoor = insideDoor;
            house.outsideDoor = outsideDoor;
            house.outsideSpawn = outsideSpawn;
            house.doorRadius = 0.95f;
            house.roomLight = hearthLight;
            house.lightIntensity = 1.7f;
            house.fire = fireT;

            // ---------------- Pots and hidden finds
            // Pot spots: by the door (bed side), between hearth and shelves, by the bed head, front hearth side.
            Vector3 potDoor = P(-0.85f, 0f, -1.85f), potHearth = P(1.65f, 0f, 1.5f), potBed = P(-1.1f, 0f, 1.85f), potFront = P(1.2f, 0f, -1.75f);
            var found = new List<string>();
            string id = "house" + index;

            InteriorLoot Pot(Vector3 local, bool tall, InteriorLootKind? kind, int amount, string lootName)
            {
                var br = InteractablesBreakable(room, BreakableKind.Pot, tall, room.TransformPoint(local), m, kit);
                foreach (var r in br.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
                if (kind == null)
                {
                    // An ordinary pot: a heart when Asa is hurt, sometimes a shard; comes back later.
                    br.heartChance = 0.6f;
                    br.shardChance = 0.3f;
                    return null;
                }
                br.respawnSeconds = 0f;
                br.heartChance = 0f;
                br.shardChance = 0f;
                var loot = br.gameObject.AddComponent<InteriorLoot>();
                loot.lootId = id + "-" + lootName;
                loot.kind = kind.Value;
                loot.spot = InteriorLootSpot.Pot;
                loot.amount = amount;
                loot.pot = br;
                return loot;
            }

            InteriorLoot Drawer(InteriorLootKind kind, int amount)
            {
                var go = new GameObject("Chest of Drawers - top drawer");
                go.transform.SetParent(room, false);
                go.transform.localPosition = P(front, 0.71f, -1.3f);
                go.transform.localRotation = Quaternion.LookRotation(new Vector3(-mx, 0f, 0f)); // +Z out into the room
                var dm = new ArchMesh();
                IntBlock(dm, new Vector3(0f, 0f, -0.0175f), new Vector3(0.9f, 0.34f, 0.035f), ArchWoodCol(furniture));
                foreach (float dx in new[] { -0.43f, 0.43f })
                    IntBlock(dm, new Vector3(dx, -0.04f, -0.24f), new Vector3(0.02f, 0.22f, 0.42f), ArchWoodCol(furniture * 0.85f));
                IntBlock(dm, new Vector3(0f, -0.04f, -0.44f), new Vector3(0.86f, 0.22f, 0.02f), ArchWoodCol(furniture * 0.85f));
                IntBlock(dm, new Vector3(0f, -0.145f, -0.24f), new Vector3(0.86f, 0.015f, 0.42f), ArchWoodCol(furniture * 0.8f));
                ArchLog(dm, Vector3.zero, new Vector3(0f, 0f, 0.05f), 0.028f, 0.025f, ArchIron, 1300 + index, 6);
                var mesh = SaveMesh(dm.B.ToMesh("IntDrawer" + index), "IntDrawer" + index);
                var drawerT = MeshObj("Drawer", go.transform, mesh, _archWood, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
                drawerT.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                tris += dm.B.T.Count / 3;

                var loot = go.AddComponent<InteriorLoot>();
                loot.lootId = id + "-drawer";
                loot.kind = kind;
                loot.spot = InteriorLootSpot.Drawer;
                loot.amount = amount;
                loot.drawer = drawerT;
                loot.drawerOpenOffset = new Vector3(0f, 0f, 0.3f);
                loot.usePoint = IntPoint(go.transform, "Search Here", new Vector3(0f, -0.71f, 0.78f), Quaternion.identity);
                loot.useRange = 1.0f;
                loot.searchLabel = "Open the drawer";
                loot.hint = "A chest of drawers.";
                return loot;
            }

            InteriorLoot UnderBed(InteriorLootKind kind, int amount)
            {
                var go = new GameObject("Under the Bed");
                go.transform.SetParent(room, false);
                go.transform.localPosition = P(bedX, 0.06f, 1.0f);
                go.transform.localRotation = Quaternion.LookRotation(new Vector3(mx, 0f, 0f));
                var loot = go.AddComponent<InteriorLoot>();
                loot.lootId = id + "-bed";
                loot.kind = kind;
                loot.spot = InteriorLootSpot.UnderBed;
                loot.amount = amount;
                loot.usePoint = IntPoint(room, "Bedside", P(bedX + 0.95f, 0f, 1.0f), Quaternion.identity);
                loot.useRange = 1.0f;
                loot.searchLabel = "Look under the bed";
                loot.hint = "Something glints under the bed...";
                return loot;
            }

            void Item(InteriorLoot loot)
            {
                if (loot == null) return;
                if (loot.kind == InteriorLootKind.HeartPiece) loot.item = IntHeartPieceModel(loot.transform, kit);
                else if (loot.kind == InteriorLootKind.MapFragment) loot.item = IntMapModel(loot.transform, m);
            }

            int houseFinds = 0;
            void Note(InteriorLoot loot, string place)
            {
                if (loot == null) return;
                houseFinds++;
                string what = loot.kind == InteriorLootKind.SongShards ? loot.amount + " shards" :
                              loot.kind == InteriorLootKind.Hearts ? loot.amount + " hearts" :
                              loot.kind == InteriorLootKind.HeartPiece ? "Piece of Heart" : "map fragment";
                found.Add(what + " (" + place + ")");
            }

            string[] fragmentSea = { "moralith", "drowned-choir", "sunken-*" };
            string[] fragmentFar = { "silent-organ", "snow-island", "far-island", "sea-stack-cove" };
            InteriorLoot l;
            switch (index)
            {
                case 0:
                    l = Pot(potDoor, true, InteriorLootKind.SongShards, 5, "pot-door"); Note(l, "pot by the door");
                    l = UnderBed(InteriorLootKind.HeartPiece, 1); Item(l); Note(l, "under the bed");
                    l = Drawer(InteriorLootKind.MapFragment, 1); l.revealIds = fragmentSea; Item(l); Note(l, "top drawer");
                    Pot(potHearth, false, null, 0, "");
                    Pot(potBed, true, null, 0, "");
                    Pot(potFront, false, null, 0, "");
                    break;
                case 1:
                {
                    var chest = InteractablesChest(room, id + "-heart", room.TransformPoint(P(-0.6f, 0f, 1.7f)),
                        room.rotation * Quaternion.LookRotation(Vector3.back), ChestContents.HeartContainer, 1, false, m, kit, plinth: false);
                    foreach (var r in chest.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
                    houseFinds++;
                    found.Add("Heart Container (treasure chest by the bed)");
                    l = Pot(potDoor, true, InteriorLootKind.HeartPiece, 1, "pot-door"); Item(l); Note(l, "pot by the door");
                    l = Pot(potHearth, false, InteriorLootKind.Hearts, 3, "pot-hearth"); Note(l, "pot by the hearth");
                    l = Drawer(InteriorLootKind.SongShards, 10); Note(l, "top drawer");
                    Pot(potFront, false, null, 0, "");
                    break;
                }
                case 2:
                    l = UnderBed(InteriorLootKind.MapFragment, 1); l.revealIds = fragmentFar; Item(l); Note(l, "under the bed");
                    l = Drawer(InteriorLootKind.HeartPiece, 1); Item(l); Note(l, "top drawer");
                    l = Pot(potBed, true, InteriorLootKind.HeartPiece, 1, "pot-bed"); Item(l); Note(l, "pot by the bed");
                    l = Pot(potDoor, true, InteriorLootKind.SongShards, 8, "pot-door"); Note(l, "pot by the door");
                    l = Pot(potHearth, false, InteriorLootKind.Hearts, 3, "pot-hearth"); Note(l, "pot by the hearth");
                    Pot(potFront, false, null, 0, "");
                    break;
                default:
                    l = Drawer(InteriorLootKind.SongShards, 6); Note(l, "top drawer");
                    Pot(potDoor, true, null, 0, "");
                    Pot(potHearth, false, null, 0, "");
                    Pot(potFront, false, null, 0, "");
                    break;
            }

            finds += houseFinds;
            Vector3 doorWorld = outsideDoor.position;
            summary.Add(houseName + " (door at " + doorWorld.x.ToString("0.0") + ", " + doorWorld.y.ToString("0.0") + ", " + doorWorld.z.ToString("0.0") +
                        "; room at y " + room.position.y.ToString("0") + "): " + string.Join(", ", found));
            return tris;
        }

        // =====================================================================
        // Shell pieces
        // =====================================================================

        /// <summary>Floor boards, panelled-and-plastered walls and the roof's underside, all facing in.</summary>
        private static void IntShell(ArchMesh am, float mx, Color wallTone, Color floorTone, Color plaster, float ridgeY)
        {
            const float hw = IntW * 0.5f, hd = IntD * 0.5f, dado = 1.0f;
            Color gap = new Color(0.14f, 0.10f, 0.08f);

            // Floor: boards running front to back, each in two lengths, over a dark base that shows in the gaps.
            am.FlatQuad(new Vector3(-hw, -0.004f, -hd), new Vector3(hw, -0.004f, -hd), new Vector3(hw, -0.004f, hd), new Vector3(-hw, -0.004f, hd),
                Vector3.up, gap, gap, gap, gap);
            foreach (var (xc, w) in ArchSplit(-hw, hw, 0.26f, 0.014f))
            {
                float split = ArchRange(-1.2f, 1.2f);
                IntFloorBoard(am, xc, w, -hd, split - 0.006f, ArchWoodCol(floorTone));
                IntFloorBoard(am, xc, w, split + 0.006f, hd, ArchWoodCol(floorTone));
            }

            float RoofAt(float z) => IntH + IntPitch * (hd - Mathf.Abs(z));
            IntWall(am, new Vector3(-hw, 0f, -hd), Vector3.right, Vector3.forward, IntW, s => IntH, wallTone, plaster, dado);
            IntWall(am, new Vector3(-hw, 0f, hd), Vector3.right, Vector3.back, IntW, s => IntH, wallTone, plaster, dado);
            IntWall(am, new Vector3(-hw, 0f, -hd), Vector3.forward, Vector3.right, IntD, s => RoofAt(-hd + s), wallTone, plaster, dado);
            IntWall(am, new Vector3(hw, 0f, -hd), Vector3.forward, Vector3.left, IntD, s => RoofAt(-hd + s), wallTone, plaster, dado);

            // Underside of the roof: boards along the ridge, darker (smoke) towards the top.
            Color soot = new Color(0.36f, 0.27f, 0.2f);
            foreach (float sgn in new[] { -1f, 1f })
            {
                const int strips = 8;
                for (int k = 0; k < strips; k++)
                {
                    float t0 = k / (float)strips, t1 = (k + 1) / (float)strips;
                    float z0 = sgn * hd * (1f - t0), z1 = sgn * hd * (1f - t1);
                    float y0 = IntH + IntPitch * hd * t0, y1 = IntH + IntPitch * hd * t1;
                    Color c = ArchWoodCol(Color.Lerp(wallTone, soot, 0.3f + 0.45f * t1));
                    am.FlatQuad(new Vector3(-hw, y0, z0), new Vector3(hw, y0, z0), new Vector3(hw, y1, z1), new Vector3(-hw, y1, z1),
                        Vector3.down, c, c, ArchC(c, 0.9f), ArchC(c, 0.9f));
                }
            }

            // Window pane (sky light) on the bed-side gable wall, just in front of the plaster.
            float bedSide = -mx;
            float xw = bedSide * (hw - 0.006f);
            Vector3 n = new Vector3(-bedSide, 0f, 0f);
            Color skyTop = new Color(0.80f, 0.91f, 1f), skyLow = new Color(0.99f, 0.95f, 0.84f);
            am.FlatQuad(new Vector3(xw, 1.1f, -1.3f), new Vector3(xw, 1.1f, -0.5f), new Vector3(xw, 1.88f, -0.5f), new Vector3(xw, 1.88f, -1.3f),
                n, skyLow, skyLow, skyTop, skyTop);
        }

        /// <summary>
        /// Flat, one-sided trim on the walls (seen from inside only, like the shell): skirting, dado rail, wall
        /// plate and corner posts, the front door with its ledges and frame, and the window frame and curtains.
        /// </summary>
        private static void IntShellTrim(ArchMesh am, float mx, Color timber, Color furniture, Color paint)
        {
            const float hw = IntW * 0.5f, hd = IntD * 0.5f;
            const float doorHalf = 0.5f, frameHalf = 0.64f;
            float bedSide = -mx;
            // Each wall: a point on it, the direction s runs along it, its length, the inward normal.
            var walls = new (Vector3 o, Vector3 t, float len, Vector3 n, bool door)[]
            {
                (new Vector3(-hw, 0f, -hd), Vector3.right, IntW, Vector3.forward, true),
                (new Vector3(-hw, 0f, hd), Vector3.right, IntW, Vector3.back, false),
                (new Vector3(-hw, 0f, -hd), Vector3.forward, IntD, Vector3.right, false),
                (new Vector3(hw, 0f, -hd), Vector3.forward, IntD, Vector3.left, false),
            };
            foreach (var w in walls)
            {
                // Skirting and dado rail (broken by the door frame on the front wall).
                var spans = new List<Vector2>();
                if (w.door) { spans.Add(new Vector2(0f, hw - frameHalf)); spans.Add(new Vector2(hw + frameHalf, w.len)); }
                else spans.Add(new Vector2(0f, w.len));
                foreach (var sp in spans)
                {
                    IntStrip(am, w.o, w.t, w.n, sp.x, sp.y, 0f, 0.13f, 0.012f, ArchWoodCol(timber));
                    IntStrip(am, w.o, w.t, w.n, sp.x, sp.y, 0.96f, 1.04f, 0.016f, ArchWoodCol(timber));
                }
                IntStrip(am, w.o, w.t, w.n, 0f, w.len, IntH - 0.18f, IntH, 0.02f, ArchWoodCol(timber));
                // Corner posts.
                IntStrip(am, w.o, w.t, w.n, 0f, 0.15f, 0f, IntH, 0.026f, ArchWoodCol(timber));
                IntStrip(am, w.o, w.t, w.n, w.len - 0.15f, w.len, 0f, IntH, 0.026f, ArchWoodCol(timber));
            }

            // The front door (centred on the front wall): boards over a dark backing, two ledges, a latch, the frame.
            {
                var w = walls[0];
                Color doorTone = Color.Lerp(furniture, new Color(0.56f, 0.36f, 0.22f), 0.4f);
                IntStrip(am, w.o, w.t, w.n, hw - doorHalf, hw + doorHalf, 0f, 1.95f, 0.026f, new Color(0.12f, 0.08f, 0.06f));
                foreach (var (xc, bw) in ArchSplit(-doorHalf, doorHalf, 0.25f, 0.012f))
                    IntStrip(am, w.o, w.t, w.n, hw + xc - bw * 0.5f, hw + xc + bw * 0.5f, 0f, 1.95f, 0.03f, ArchWoodCol(doorTone));
                foreach (float y in new[] { 0.32f, 1.5f })
                    IntStrip(am, w.o, w.t, w.n, hw - doorHalf + 0.04f, hw + doorHalf - 0.04f, y, y + 0.12f, 0.04f, ArchWoodCol(doorTone * 0.9f));
                IntStrip(am, w.o, w.t, w.n, hw - 0.36f, hw - 0.26f, 0.92f, 1.04f, 0.045f, ArchIron);
                IntStrip(am, w.o, w.t, w.n, hw - frameHalf, hw - doorHalf, 0f, 2.08f, 0.04f, ArchWoodCol(timber));
                IntStrip(am, w.o, w.t, w.n, hw + doorHalf, hw + frameHalf, 0f, 2.08f, 0.04f, ArchWoodCol(timber));
                IntStrip(am, w.o, w.t, w.n, hw - frameHalf - 0.06f, hw + frameHalf + 0.06f, 1.95f, 2.12f, 0.045f, ArchWoodCol(timber));
            }

            // The window on the bed-side gable wall (z -1.3..-0.5, y 1.1..1.88; the pane is in the shell).
            {
                Vector3 o = new Vector3(bedSide * hw, 0f, -hd);
                Vector3 n = new Vector3(-bedSide, 0f, 0f);
                float s0 = -1.3f + hd, s1 = -0.5f + hd;
                IntStrip(am, o, Vector3.forward, n, s0 - 0.07f, s0, 1.04f, 1.95f, 0.02f, ArchWoodCol(timber));
                IntStrip(am, o, Vector3.forward, n, s1, s1 + 0.07f, 1.04f, 1.95f, 0.02f, ArchWoodCol(timber));
                IntStrip(am, o, Vector3.forward, n, s0 - 0.07f, s1 + 0.07f, 1.88f, 1.96f, 0.022f, ArchWoodCol(timber));
                IntStrip(am, o, Vector3.forward, n, s0 - 0.12f, s1 + 0.12f, 1.02f, 1.1f, 0.03f, ArchWoodCol(timber));
                float mid = (s0 + s1) * 0.5f;
                IntStrip(am, o, Vector3.forward, n, mid - 0.02f, mid + 0.02f, 1.1f, 1.88f, 0.014f, ArchWoodCol(timber));
                IntStrip(am, o, Vector3.forward, n, s0, s1, 1.47f, 1.51f, 0.016f, ArchWoodCol(timber));
                // Short curtains either side, in the house colour, and the rail.
                IntStrip(am, o, Vector3.forward, n, s0 - 0.32f, s0 - 0.08f, 1.0f, 1.94f, 0.04f, ArchC(paint, 1.05f));
                IntStrip(am, o, Vector3.forward, n, s1 + 0.08f, s1 + 0.32f, 1.0f, 1.94f, 0.04f, ArchC(paint, 1.05f));
                IntStrip(am, o, Vector3.forward, n, s0 - 0.38f, s1 + 0.38f, 1.94f, 1.98f, 0.045f, ArchIron);
            }
        }

        /// <summary>A flat strip on a wall (s along it from o, heights y0..y1), standing off it by off, facing in.</summary>
        private static void IntStrip(ArchMesh am, Vector3 o, Vector3 t, Vector3 inward, float s0, float s1, float y0, float y1, float off, Color c)
        {
            if (s1 - s0 < 0.005f || y1 - y0 < 0.005f) return;
            Vector3 b0 = o + inward * off + Vector3.up * y0;
            Vector3 a = b0 + t * s0, b = b0 + t * s1;
            Vector3 h = Vector3.up * (y1 - y0);
            am.FlatQuad(a, b, b + h, a + h, inward, ArchC(c, 0.86f), ArchC(c, 0.86f), c, c);
        }

        private static void IntFloorBoard(ArchMesh am, float xc, float w, float z0, float z1, Color c)
        {
            if (z1 - z0 < 0.02f) return;
            float a = xc - w * 0.5f, b = xc + w * 0.5f;
            am.FlatQuad(new Vector3(a, 0f, z0), new Vector3(b, 0f, z0), new Vector3(b, 0f, z1), new Vector3(a, 0f, z1), Vector3.up,
                ArchC(c, 0.9f), ArchC(c, 0.9f), c, c);
        }

        /// <summary>One wall seen from inside: vertical boards up to the dado, plaster above (its top follows topAt).</summary>
        private static void IntWall(ArchMesh am, Vector3 origin, Vector3 tangent, Vector3 inward, float len, System.Func<float, float> topAt,
            Color tone, Color plaster, float dado)
        {
            Color gap = new Color(0.16f, 0.11f, 0.08f);
            Vector3 back = -inward * 0.004f;
            am.FlatQuad(origin + back, origin + tangent * len + back, origin + tangent * len + Vector3.up * dado + back, origin + Vector3.up * dado + back,
                inward, gap, gap, gap, gap);
            foreach (var (sc, w) in ArchSplit(0f, len, 0.2f, 0.012f))
            {
                Color c = ArchWoodCol(tone);
                Vector3 a = origin + tangent * (sc - w * 0.5f), b = origin + tangent * (sc + w * 0.5f);
                am.FlatQuad(a, b, b + Vector3.up * dado, a + Vector3.up * dado, inward, ArchC(c, 0.82f), ArchC(c, 0.82f), c, c);
            }
            // Plaster in six hand-painted strips (on a gable the middle cut is the peak under the ridge).
            for (int k = 0; k < 6; k++)
            {
                float s0 = len * k / 6f, s1 = len * (k + 1) / 6f;
                Color c = ArchVary(plaster, 0.04f);
                Color top = ArchC(c, 1.03f), low = ArchC(c, 0.9f);
                Vector3 a = origin + tangent * s0 + Vector3.up * dado, b = origin + tangent * s1 + Vector3.up * dado;
                Vector3 at = origin + tangent * s0 + Vector3.up * topAt(s0), bt = origin + tangent * s1 + Vector3.up * topAt(s1);
                am.FlatQuad(a, b, bt, at, inward, low, low, top, top);
            }
        }

        /// <summary>A closed, outward-facing box round the room that only casts shadows (keeps the sun out).</summary>
        private static void IntShadowBox(ArchMesh am, float ridgeY)
        {
            const float hw = IntW * 0.5f + 0.06f, hd = IntD * 0.5f + 0.06f, yb = -0.4f;
            float eave = IntH + 0.06f, top = ridgeY + 0.14f;
            Color c = Color.gray;
            foreach (float sz in new[] { -1f, 1f })
            {
                am.FlatQuad(new Vector3(-hw, yb, sz * hd), new Vector3(hw, yb, sz * hd), new Vector3(hw, eave, sz * hd), new Vector3(-hw, eave, sz * hd),
                    new Vector3(0f, 0f, sz), c, c, c, c);
                am.FlatQuad(new Vector3(-hw, eave, sz * hd), new Vector3(hw, eave, sz * hd), new Vector3(hw, top, 0f), new Vector3(-hw, top, 0f),
                    new Vector3(0f, 1f, sz), c, c, c, c);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                var pts = new List<Vector3>
                {
                    new Vector3(sx * hw, yb, -hd), new Vector3(sx * hw, yb, hd), new Vector3(sx * hw, eave, hd),
                    new Vector3(sx * hw, top, 0f), new Vector3(sx * hw, eave, -hd),
                };
                am.FlatPoly(pts, new Vector3(sx, 0f, 0f), c, c);
            }
        }

        /// <summary>Six faces of a box (facing in or out).</summary>
        private static void IntBoxFaces(ArchMesh am, Vector3 c, Vector3 h, bool inward, Color col)
        {
            float f = inward ? -1f : 1f;
            am.FlatQuad(c + new Vector3(h.x, -h.y, -h.z), c + new Vector3(h.x, -h.y, h.z), c + new Vector3(h.x, h.y, h.z), c + new Vector3(h.x, h.y, -h.z), Vector3.right * f, col, col, col, col);
            am.FlatQuad(c + new Vector3(-h.x, -h.y, -h.z), c + new Vector3(-h.x, h.y, -h.z), c + new Vector3(-h.x, h.y, h.z), c + new Vector3(-h.x, -h.y, h.z), Vector3.left * f, col, col, col, col);
            am.FlatQuad(c + new Vector3(-h.x, h.y, -h.z), c + new Vector3(h.x, h.y, -h.z), c + new Vector3(h.x, h.y, h.z), c + new Vector3(-h.x, h.y, h.z), Vector3.up * f, col, col, col, col);
            am.FlatQuad(c + new Vector3(-h.x, -h.y, -h.z), c + new Vector3(-h.x, -h.y, h.z), c + new Vector3(h.x, -h.y, h.z), c + new Vector3(h.x, -h.y, -h.z), Vector3.down * f, col, col, col, col);
            am.FlatQuad(c + new Vector3(-h.x, -h.y, h.z), c + new Vector3(-h.x, h.y, h.z), c + new Vector3(h.x, h.y, h.z), c + new Vector3(h.x, -h.y, h.z), Vector3.forward * f, col, col, col, col);
            am.FlatQuad(c + new Vector3(-h.x, -h.y, -h.z), c + new Vector3(h.x, -h.y, -h.z), c + new Vector3(h.x, h.y, -h.z), c + new Vector3(-h.x, h.y, -h.z), Vector3.back * f, col, col, col, col);
        }

        // =====================================================================
        // Small helpers
        // =====================================================================

        /// <summary>An axis-aligned plank block centred at centre (chamfered, grain on top).</summary>
        private static void IntBlock(ArchMesh am, Vector3 centre, Vector3 size, Color col, int segs = 1)
        {
            ArchPlank(am, ArchTRS(centre + Vector3.back * (size.z * 0.5f), Quaternion.identity), size.z, size.x, size.y, col, segs, 0f, 0.012f);
        }

        /// <summary>A plank crate standing on its base centre: body, darker edge battens and a lid board.</summary>
        private static void IntCrate(ArchMesh am, Vector3 baseCentre, float s, Color tone, Color edge)
        {
            float h = s * 0.5f;
            IntBlock(am, baseCentre + Vector3.up * h, new Vector3(s - 0.04f, s - 0.02f, s - 0.04f), ArchWoodCol(tone));
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    IntBlock(am, baseCentre + new Vector3(sx * (h - 0.03f), h, sz * (h - 0.03f)), new Vector3(0.06f, s, 0.06f), ArchWoodCol(edge));
            foreach (float y in new[] { 0.04f, s - 0.04f })
                foreach (float sz in new[] { -1f, 1f })
                    IntBlock(am, baseCentre + new Vector3(0f, y, sz * (h - 0.01f)), new Vector3(s - 0.12f, 0.06f, 0.03f), ArchWoodCol(edge));
        }

        private static int IntMesh(string name, Transform parent, B b, Material mat, ShadowCastingMode shadows, bool isStatic, string asset, bool receive = true)
        {
            if (b == null || b.V.Count == 0) return 0;
            var mesh = SaveMesh(b.ToMesh(asset), asset);
            var t = MeshObj(name, parent, mesh, mat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: isStatic);
            var r = t.GetComponent<MeshRenderer>();
            r.shadowCastingMode = shadows;
            r.receiveShadows = receive;
            return b.T.Count / 3;
        }

        /// <summary>Copies a saved mesh (with its vertex colours) into a builder.</summary>
        private static void IntAppendMesh(B b, Mesh mesh, Matrix4x4 mtx)
        {
            if (mesh == null) return;
            var v = mesh.vertices;
            var n = mesh.normals;
            var c = mesh.colors;
            var t = mesh.triangles;
            var nm = mtx.inverse.transpose;
            int start = b.V.Count;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 nn = n != null && n.Length == v.Length ? nm.MultiplyVector(n[i]) : Vector3.up;
                b.Add(mtx.MultiplyPoint3x4(v[i]), nn.sqrMagnitude > 1e-12f ? nn.normalized : Vector3.up, c != null && c.Length == v.Length ? c[i] : Color.white);
            }
            for (int i = 0; i < t.Length; i++) b.T.Add(start + t[i]);
        }

        private static void IntCollider(Transform parent, string name, Vector3 localCentre, Vector3 size, bool cameraPassThrough, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCentre;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.isStatic = true;
            go.AddComponent<BoxCollider>().size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            if (cameraPassThrough) go.AddComponent<CameraPassThrough>();
        }

        private static Transform IntPoint(Transform parent, string name, Vector3 localPos, Quaternion localRot)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localRotation = localRot;
            return t;
        }

        /// <summary>A Piece of Heart: a small heart in a rosy halo (hidden until found).</summary>
        private static Transform IntHeartPieceModel(Transform parent, InteractablesKit kit)
        {
            var item = new GameObject("Piece of Heart").transform;
            item.SetParent(parent, false);
            var ps = kit.Pickups;
            if (ps != null && ps.heartMesh != null && ps.heartMaterial != null)
            {
                var heart = MeshObj("Heart", item, ps.heartMesh, ps.heartMaterial, Vector3.zero, Quaternion.identity, Vector3.one * 0.3f, isStatic: false);
                heart.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            else
            {
                var s = Prim(PrimitiveType.Sphere, "Heart", item, Vector3.zero, Vector3.one * 0.4f, kit.Gold);
                s.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            if (ps != null && ps.haloMesh != null && ps.heartHaloMaterial != null)
            {
                var halo = MeshObj("Halo", item, ps.haloMesh, ps.heartHaloMaterial, Vector3.zero, Quaternion.identity, Vector3.one * 0.95f, isStatic: false);
                halo.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            return item;
        }

        /// <summary>A torn sea-chart fragment: a rolled sheet tied with a red ribbon (hidden until found).</summary>
        private static Transform IntMapModel(Transform parent, Mats m)
        {
            var item = new GameObject("Map Fragment").transform;
            item.SetParent(parent, false);
            var roll = Prim(PrimitiveType.Cylinder, "Chart Roll", item, Vector3.zero, new Vector3(0.1f, 0.2f, 0.1f), _intParchment);
            roll.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var sheet = Prim(PrimitiveType.Cube, "Chart Sheet", item, new Vector3(0f, -0.03f, 0.13f), new Vector3(0.38f, 0.008f, 0.26f), _intParchment);
            sheet.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            var tie = Prim(PrimitiveType.Cylinder, "Ribbon", item, Vector3.zero, new Vector3(0.106f, 0.02f, 0.106f), m.Scarf);
            tie.localRotation = Quaternion.Euler(0f, 0f, 90f);
            foreach (var r in item.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            return item;
        }
    }
}
