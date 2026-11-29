using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// Boat V2: rebuilds the look of Asa's sailboat to match docs/concept-art/props/boat_*.png, in place.
    /// The existing "Boat" (BoatController, the invisible "Hull" collider, "Seat", "SailPivot", the bow
    /// spray and wake emitters, BoatWake, BowWave, the label) is kept exactly as it is; only the old hull,
    /// mast, pennant, rudder, tiller, thwarts, boom and gaff renderers are switched off, and the "Sail"
    /// object under SailPivot gets the new square sail mesh. Hull length and beam (3.3 x 1.55 m, stem at
    /// z ~1.95, stern at ~-1.65) are unchanged, so the bow wave, wake and buoyancy still fit.
    ///
    /// New visuals: a clinker-built double-ended hull of overlapping strakes (cream, blue, red) with rivet
    /// heads, a gunwale rail with carved knotwork panels, an inner planked hull with ribs, floorboards,
    /// two thwarts, an iron-banded chest and a rope coil; a dragon-head stem with a plaited neck and a
    /// spiral-scroll stern post; iron mooring rings with rope; a steering oar with iron straps on the
    /// starboard quarter; a lashed, iron-banded mast with a cap; yard and boom laced to a single square
    /// sail (four wavy music-staff stripes, slight billow); a red pennant; shrouds, forestay and halyard.
    /// The moving bits (oar, spars, pennant, running rigging) are driven by BoatDressing.
    /// Runs after BuildSailing.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>Replaces the boat's visuals with the Norse-style concept-art boat.</summary>
        static partial void BuildBoatV2Dressing(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        // ------------------------------------------------------------------ hull shape (boat local, bow +Z)

        private const float BoatV2SternZ = -1.65f, BoatV2BowZ = 1.95f, BoatV2HalfBeam = 0.775f;
        private const float BoatV2Lap = 0.016f;   // how far each strake's lower edge stands proud of the next
        private const float BoatV2Plank = 0.03f;  // plank thickness (outer skin to inner skin)
        // Strake boundaries as a fraction of the gunwale-to-keel depth: 2 cream, 2 blue, 4 red.
        private static readonly float[] BoatV2StrakeF = { 0f, 0.09f, 0.18f, 0.26f, 0.34f, 0.5f, 0.66f, 0.83f, 1f };
        private static readonly Color[] BoatV2StrakeCols =
        {
            new Color(0.94f, 0.88f, 0.74f), new Color(0.91f, 0.85f, 0.70f),
            new Color(0.20f, 0.50f, 0.74f), new Color(0.17f, 0.45f, 0.69f),
            new Color(0.70f, 0.18f, 0.13f), new Color(0.66f, 0.16f, 0.12f), new Color(0.62f, 0.15f, 0.11f), new Color(0.58f, 0.14f, 0.10f),
        };
        private static readonly Color BoatV2InnerWood = new Color(0.62f, 0.43f, 0.25f);
        private static readonly Color BoatV2RailWood = new Color(0.72f, 0.49f, 0.26f);
        private static readonly Color BoatV2PostWood = new Color(0.78f, 0.55f, 0.30f);
        private static readonly Color BoatV2Gold = new Color(0.86f, 0.62f, 0.33f);
        private static readonly Color BoatV2GoldDark = new Color(0.56f, 0.37f, 0.19f);
        private static readonly Color BoatV2IronCol = new Color(0.25f, 0.24f, 0.25f);
        private static readonly Color BoatV2RopeCol = new Color(0.83f, 0.69f, 0.47f);

        // Knotwork panels on the top strake (t ranges), and the mooring rings (t).
        private static readonly Vector2[] BoatV2Panels = { new Vector2(0.66f, 0.82f), new Vector2(0.17f, 0.31f) };
        private static readonly float[] BoatV2Rings = { 0.885f, 0.105f };

        private delegate void BoatV2GridFn(int i, int j, out Vector3 p, out Vector3 n, out Color c);

        private static float BoatV2W(float t) =>
            Mathf.Max(0.03f, BoatV2HalfBeam * Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Clamp01(t)))));

        private static float BoatV2Sheer(float t)
        {
            float e = Mathf.Abs(2f * t - 1f);
            return 0.68f + 0.26f * Mathf.Pow(e, 2.5f) + 0.06f * t * t; // rises to both ends, a little more at the bow
        }

        private static float BoatV2Keel(float t) => -0.3f + 0.38f * Mathf.Pow(Mathf.Abs(2f * t - 1f), 2.5f);

        /// <summary>The gunwale reaches further out than the keel at each end (raked stem and stern).</summary>
        private static float BoatV2Rake(float t) => t > 0.5f ? 0.2f * Mathf.Pow(2f * t - 1f, 3f) : -0.14f * Mathf.Pow(1f - 2f * t, 3f);

        private static float BoatV2TAtZ(float z) => Mathf.InverseLerp(BoatV2SternZ, BoatV2BowZ, z);

        /// <summary>Hull outer surface. t: 0 stern .. 1 bow; f: 0 gunwale .. 1 keel; side: -1 port, +1 starboard (0 = centreline).</summary>
        private static Vector3 BoatV2S(float t, float f, float side)
        {
            t = Mathf.Clamp01(t); f = Mathf.Clamp01(f);
            float sh = BoatV2Sheer(t), k = BoatV2Keel(t);
            float x = side * BoatV2W(t) * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(f, 1.4286f)), 0.4f);
            float y = sh - (sh - k) * f;
            float z = Mathf.Lerp(BoatV2SternZ, BoatV2BowZ, t) + BoatV2Rake(t) * (1f - f);
            return new Vector3(x, y, z);
        }

        /// <summary>Outward unit normal of the hull surface (finite differences, never NaN).</summary>
        private static Vector3 BoatV2N(float t, float f, float side)
        {
            const float e = 0.004f;
            float t0 = Mathf.Max(0f, t - e), t1 = Mathf.Min(1f, t + e);
            float f0 = Mathf.Max(0f, f - e), f1 = Mathf.Min(1f, f + e);
            Vector3 dt = BoatV2S(t1, f, side) - BoatV2S(t0, f, side);
            Vector3 df = BoatV2S(t, f1, side) - BoatV2S(t, f0, side);
            Vector3 n = Vector3.Cross(df, dt);
            Vector3 p = BoatV2S(t, f, side);
            Vector3 outRef = p - new Vector3(0f, BoatV2Sheer(t) + 0.15f, p.z);
            if (!BoatV2Finite(n) || n.sqrMagnitude < 1e-14f) n = outRef;
            if (Vector3.Dot(n, outRef) < 0f) n = -n;
            return BoatV2Safe(n);
        }

        private static float BoatV2FAtY(float t, float y)
        {
            float sh = BoatV2Sheer(t), k = BoatV2Keel(t);
            return Mathf.Clamp01((sh - y) / Mathf.Max(0.01f, sh - k));
        }

        /// <summary>Half-width of the hull's outer skin at height y (0 below the keel).</summary>
        private static float BoatV2HalfWidthAtY(float t, float y)
        {
            if (y <= BoatV2Keel(t)) return 0f;
            return Mathf.Abs(BoatV2S(t, BoatV2FAtY(t, y), 1f).x);
        }

        /// <summary>Offset of the top strake's surface (it laps outwards towards its lower edge).</summary>
        private static float BoatV2Off0(float f) => BoatV2Lap * Mathf.Clamp01(f / BoatV2StrakeF[1]);

        // ------------------------------------------------------------------ build

        static partial void BuildBoatV2Dressing(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            var boat = Object.FindFirstObjectByType<BoatController>();
            if (boat == null) { Debug.LogWarning("[God's Rhythm] BoatV2: no boat found."); return; }
            var root = boat.transform;

            // Materials. (Names avoid "Boat" so the lighting pass sorts sail and pennant as cloth.)
            var hullMat = Mats.Toon("Longship Hull Wood", Color.white, vertexColor: true, outline: true);
            Mats.Paint(hullMat, 0.12f, 1.2f);
            Mats.SetColor(hullMat, "_OutlineColor", new Color(0.16f, 0.09f, 0.05f));
            Mats.SetFloat(hullMat, "_OutlineWidth", 1.0f);
            var carveMat = Mats.Toon("Longship Carved Wood", Color.white, vertexColor: true, outline: false);
            Mats.Paint(carveMat, 0.1f, 2.2f);
            var ironMat = Mats.Toon("Longship Iron", BoatV2IronCol, outline: false);
            Mats.SetColor(ironMat, "_SpecColor", new Color(0.55f, 0.55f, 0.55f));
            Mats.SetFloat(ironMat, "_SpecSize", 0.12f);
            var ropeMat = Mats.Toon("Longship Rope", BoatV2RopeCol, outline: false);
            Mats.Paint(ropeMat, 0.1f, 3f);
            var sailMat = Mats.Toon("Longship Sail Cloth", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(sailMat, "_ShadeColor", new Color(0.74f, 0.72f, 0.84f));
            Mats.SetFloat(sailMat, "_BandSoftness", 0.22f);
            Mats.SetFloat(sailMat, "_AmbientStrength", 0.3f);
            var pennantMat = Mats.Toon("Longship Pennant Cloth", new Color(0.86f, 0.15f, 0.12f), outline: false);
            Mats.SetColor(pennantMat, "_ShadeColor", new Color(0.55f, 0.1f, 0.14f));

            // 1. Switch the old visuals off (objects, names and components stay for anything that uses them).
            foreach (var n in new[] { "Hull Model", "Thwart", "Stern Seat", "Rudder", "Tiller", "Mast", "Mast Cap", "Pennant" })
                BoatV2Hide(root, n);
            Transform pivot = boat.sail;
            if (pivot != null) { BoatV2Hide(pivot, "Boom"); BoatV2Hide(pivot, "Gaff"); }
            float mastZ = pivot != null ? pivot.localPosition.z : 0.55f;

            // 2. Static dressing, merged per material.
            var model = new GameObject("BoatV2 Model").transform;
            model.SetParent(root, false);
            var hull = new B();
            var carve = new B();
            var iron = new B();
            var rope = new B();
            BoatV2Hull(hull, carve, iron);
            BoatV2Posts(hull, carve);
            BoatV2Interior(hull, iron, rope, mastZ);
            BoatV2Mast(hull, iron, rope, mastZ);
            BoatV2Mooring(iron, rope);
            BoatV2StandingRigging(rope, iron, mastZ);
            var oar = BoatV2SteeringOar(root, hullMat, ironMat, hull, iron);

            MeshObj("BoatV2 Hull", model, SaveMesh(hull.ToMesh("BoatV2Hull"), "BoatV2Hull"), hullMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            MeshObj("BoatV2 Carvings", model, SaveMesh(carve.ToMesh("BoatV2Carvings"), "BoatV2Carvings"), carveMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            MeshObj("BoatV2 Ironwork", model, SaveMesh(iron.ToMesh("BoatV2Ironwork"), "BoatV2Ironwork"), ironMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            MeshObj("BoatV2 Rope", model, SaveMesh(rope.ToMesh("BoatV2Rope"), "BoatV2Rope"), ropeMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

            // 3. Pennant at the masthead: a chain of segments BoatDressing waves down the wind.
            var pen = new GameObject("BoatV2 Pennant").transform;
            pen.SetParent(root, false);
            pen.localPosition = new Vector3(0f, 3.96f, mastZ);
            pen.localRotation = Quaternion.Euler(20f, 180f, 0f); // streams aft until the wind takes it
            const int segCount = 5;
            const float segLen = 0.15f;
            var segs = new Transform[segCount];
            Transform segParent = pen;
            for (int k = 0; k < segCount; k++)
            {
                var s = new GameObject("Segment " + k).transform;
                s.SetParent(segParent, false);
                s.localPosition = new Vector3(0f, 0f, k == 0 ? 0.06f : segLen);
                float h0 = Mathf.Lerp(0.19f, 0.02f, k / (float)segCount);
                float h1 = k == segCount - 1 ? 0.004f : Mathf.Lerp(0.19f, 0.02f, (k + 1) / (float)segCount);
                var mesh = SaveMesh(BoatV2PennantSeg(segLen, h0, h1).ToMesh("BoatV2Pennant" + k), "BoatV2Pennant");
                MeshObj("Cloth", s, mesh, pennantMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
                segs[k] = s;
                segParent = s;
            }

            var dress = root.gameObject.GetComponent<BoatDressing>();
            if (dress == null) dress = root.gameObject.AddComponent<BoatDressing>();
            dress.boat = boat;
            dress.steeringOar = oar;
            dress.pennant = pen;
            dress.pennantSegments = segs;

            if (pivot == null)
            {
                Debug.LogWarning("[God's Rhythm] BoatV2: the boat has no sail pivot; sail, yard and boom not rebuilt.");
                return;
            }

            // 4. The rig on the sail pivot. Raised so the boom clears Asa's head (he stands at z -0.8).
            pivot.localPosition = new Vector3(pivot.localPosition.x, 1.35f, mastZ);
            // Square sail laced to a yard and boom, set just to starboard of the mast (pivot-local coordinates).
            Vector3 tack = new Vector3(0.1f, 0.06f, 0.4f), clew = new Vector3(0.1f, 0.06f, -1.7f);
            Vector3 throat = new Vector3(0.1f, 2.0f, 0.24f), peak = new Vector3(0.1f, 2.45f, -1.75f);
            var sailMesh = SaveMesh(BoatV2SailMesh(tack, clew, peak, throat, 0.2f).ToMesh("BoatV2Sail"), "BoatV2Sail");
            var sailT = pivot.Find("Sail");
            if (sailT == null) sailT = MeshObj("Sail", pivot, sailMesh, sailMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            else
            {
                var mf = sailT.GetComponent<MeshFilter>();
                if (mf == null) mf = sailT.gameObject.AddComponent<MeshFilter>();
                mf.sharedMesh = sailMesh;
                var mr = sailT.GetComponent<MeshRenderer>();
                if (mr == null) mr = sailT.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = sailMat;
                mr.enabled = true;
                sailT.localPosition = Vector3.zero;
                sailT.localRotation = Quaternion.identity;
                sailT.localScale = Vector3.one;
                sailT.gameObject.isStatic = false;
            }

            // Yard: 0.05 m above the sail head, from just forward of the throat to just past the peak.
            Vector3 y0 = new Vector3(0.1f, 2.023f, 0.36f), y1 = new Vector3(0.1f, 2.534f, -1.9f);
            Vector3 yd = y1 - y0;
            float yardLen = yd.magnitude;
            var yardMount = new GameObject("BoatV2 Yard Mount").transform;
            yardMount.SetParent(pivot, false);
            yardMount.localPosition = (y0 + y1) * 0.5f;
            var yardSpar = new GameObject("BoatV2 Yard").transform;
            yardSpar.SetParent(yardMount, false);
            yardSpar.localRotation = Quaternion.LookRotation(yd.normalized, Vector3.up);
            BoatV2SparObjects(yardSpar, "Yard", yardLen, 0.042f, -1f, hullMat, ironMat, ropeMat);
            var yardAnchor = new GameObject("BoatV2 Halyard Anchor").transform;
            yardAnchor.SetParent(yardSpar, false);
            // Where the yard crosses the mast (pivot z = 0), measured along the yard from its middle.
            float crossAlong = (0f - yardMount.localPosition.z) * yardLen / Mathf.Max(0.01f, Mathf.Abs(yd.z));
            yardAnchor.localPosition = new Vector3(0f, 0.035f, -crossAlong);

            // Boom along the foot.
            Vector3 b0 = new Vector3(0.1f, 0.02f, 0.5f), b1 = new Vector3(0.1f, 0.02f, -1.88f);
            float boomLen = (b1 - b0).magnitude;
            var boomMount = new GameObject("BoatV2 Boom Mount").transform;
            boomMount.SetParent(pivot, false);
            boomMount.localPosition = (b0 + b1) * 0.5f;
            var boomSpar = new GameObject("BoatV2 Boom").transform;
            boomSpar.SetParent(boomMount, false);
            BoatV2SparObjects(boomSpar, "Boom", boomLen, 0.04f, 1f, hullMat, ironMat, ropeMat);
            var boomAnchor = new GameObject("BoatV2 Sheet Anchor").transform;
            boomAnchor.SetParent(boomSpar, false);
            boomAnchor.localPosition = new Vector3(0f, -0.035f, -boomLen * 0.5f + 0.11f);

            // 5. Running rigging: unit ropes stretched by BoatDressing.
            var unit = new B();
            BoatV2Tube(unit, new List<Vector3> { Vector3.zero, Vector3.forward * 0.5f, Vector3.forward }, 0.009f, 0.009f, 6, Color.white, Color.white, false);
            var ropeUnit = SaveMesh(unit.ToMesh("BoatV2RopeUnit"), "BoatV2RopeUnit");
            var halyard = MeshObj("BoatV2 Halyard", root, ropeUnit, ropeMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            var sheet = MeshObj("BoatV2 Sheet", root, ropeUnit, ropeMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            var block = new GameObject("BoatV2 Halyard Block").transform;
            block.SetParent(root, false);
            block.localPosition = new Vector3(0f, 3.84f, mastZ + 0.075f);
            var cleat = new GameObject("BoatV2 Sheet Cleat").transform;
            cleat.SetParent(root, false);
            cleat.localPosition = new Vector3(0f, 0.45f, -1.3f);

            dress.sailPivot = pivot;
            dress.counterScaled = new[] { yardMount, boomMount };
            dress.yardSpar = yardSpar;
            dress.yardSlope = new Vector2(yd.y, yd.z);
            dress.ropes = new[] { halyard, sheet };
            dress.ropeFrom = new[] { block, boomAnchor };
            dress.ropeTo = new[] { yardAnchor, cleat };
            dress.UpdateSpars();
            dress.SnapRopes();

            Debug.Log("[God's Rhythm] BoatV2: Norse-style boat dressing built (" +
                      (hull.V.Count + carve.V.Count + iron.V.Count + rope.V.Count) + " static vertices).");
        }

        // ------------------------------------------------------------------ hull

        private static void BoatV2Hull(B hull, B carve, B iron)
        {
            const int NT = 56;
            var F = BoatV2StrakeF;
            for (int si = 0; si < 2; si++)
            {
                float side = si == 0 ? -1f : 1f;
                // Clinker strakes: each laps outwards towards its lower edge, over the top of the next one.
                for (int i = 0; i < 8; i++)
                {
                    float fa = F[i], fb = F[i + 1];
                    float fe = i < 7 ? fb + 0.014f : 1f;
                    Color baseC = BoatV2StrakeCols[i];
                    int ii = i;
                    BoatV2Grid(hull, NT, 3, (int a, int j, out Vector3 p, out Vector3 n, out Color c) =>
                    {
                        float t = a / (float)NT, f = Mathf.Lerp(fa, fe, j / 3f);
                        n = BoatV2N(t, f, side);
                        float off = BoatV2Lap * Mathf.Clamp01((f - fa) / (fb - fa));
                        p = BoatV2S(t, f, side) + n * off;
                        float grain = 0.92f + 0.12f * Mathf.PerlinNoise(t * 26f + ii * 3.1f, f * 9f + side * 4f);
                        float lapShade = j == 3 ? 0.84f : (j == 0 ? 1.04f : 1f);
                        c = BoatV2Mul(baseC, grain * lapShade);
                    });
                    if (i < 7)
                    {
                        // The shadowed lip where the strake's edge stands proud of the next.
                        int start = hull.V.Count;
                        Color lc = BoatV2Mul(baseC, 0.55f);
                        for (int a = 0; a <= NT; a++)
                        {
                            float t = a / (float)NT;
                            Vector3 n = BoatV2N(t, fe, side);
                            Vector3 sp = BoatV2S(t, fe, side);
                            Vector3 down = BoatV2S(t, Mathf.Min(1f, fe + 0.01f), side) - sp;
                            Vector3 ln = BoatV2Safe(BoatV2Safe(down) * 0.85f + n * 0.15f);
                            hull.Add(sp + n * BoatV2Lap, ln, lc);
                            hull.Add(sp - n * 0.002f, ln, lc);
                        }
                        for (int a = 0; a < NT; a++)
                        {
                            int q = start + a * 2;
                            BoatV2Quad(hull, q, q + 2, q + 3, q + 1);
                        }

                        // Rivet heads along the lap, staggered strake to strake.
                        float fr = fb - 0.22f * (fb - fa);
                        const int count = 16;
                        for (int k = 0; k < count; k++)
                        {
                            float t = 0.06f + (k + (i % 2) * 0.5f) / count * 0.88f;
                            if (i == 0 && BoatV2NearPanelOrRing(t)) continue;
                            Vector3 n = BoatV2N(t, fr, side);
                            Vector3 p = BoatV2S(t, fr, side) + n * (BoatV2Lap * 0.78f + 0.001f);
                            BoatV2Dome(iron, p, n, 0.014f, 0.009f, BoatV2IronCol);
                        }
                    }
                }

                // Inner skin: planks seen from inside the boat, a band per strake.
                var rows = new List<float>();
                for (int i = 0; i < 8; i++) { rows.Add(F[i]); rows.Add((F[i] + F[i + 1]) * 0.5f); }
                rows.Add(1f);
                BoatV2Grid(hull, NT, rows.Count - 1, (int a, int j, out Vector3 p, out Vector3 n, out Color c) =>
                {
                    float t = a / (float)NT, f = rows[j];
                    Vector3 n0 = BoatV2N(t, f, side);
                    p = BoatV2S(t, f, side) - n0 * BoatV2Plank;
                    n = -n0;
                    int band = Mathf.Min(7, j / 2);
                    float grain = 0.92f + 0.1f * Mathf.PerlinNoise(t * 30f + band * 2.3f, side * 3f);
                    c = BoatV2Mul(BoatV2InnerWood, (band % 2 == 0 ? 1f : 0.88f) * grain);
                });

                // Gunwale rail capping both skins, and a thin moulding just under it outside.
                var rail = new List<Vector3>();
                var mould = new List<Vector3>();
                for (int a = 0; a <= 64; a++)
                {
                    float t = Mathf.Lerp(0.012f, 0.988f, a / 64f);
                    Vector3 n = BoatV2N(t, 0f, side);
                    rail.Add(BoatV2S(t, 0f, side) - n * 0.012f + Vector3.up * 0.02f);
                    mould.Add(BoatV2S(t, 0.004f, side) + n * 0.008f - Vector3.up * 0.012f);
                }
                BoatV2Tube(hull, rail, 0.032f, 0.032f, 8, BoatV2RailWood, BoatV2RailWood, true);
                BoatV2Tube(hull, mould, 0.014f, 0.014f, 6, BoatV2Mul(BoatV2RailWood, 0.9f), BoatV2Mul(BoatV2RailWood, 0.9f), true);

                // Carved knotwork panels on the top strake, fore and aft.
                foreach (var r in BoatV2Panels) BoatV2HullPanel(carve, r.x, r.y, side);
            }

            // Keel strip along the centreline, where the two sides meet.
            var keel = new List<Vector3>();
            for (int a = 0; a <= 40; a++)
            {
                float t = a / 40f;
                Vector3 n = BoatV2Safe(BoatV2N(t, 1f, -1f) + BoatV2N(t, 1f, 1f));
                if (n.y > 0f) n = Vector3.down;
                keel.Add(BoatV2S(t, 1f, 0f) + n * 0.012f);
            }
            BoatV2Tube(hull, keel, 0.036f, 0.036f, 8, BoatV2Mul(BoatV2PostWood, 0.8f), BoatV2Mul(BoatV2PostWood, 0.8f), true);
        }

        private static bool BoatV2NearPanelOrRing(float t)
        {
            foreach (var r in BoatV2Panels) if (t > r.x - 0.01f && t < r.y + 0.01f) return true;
            foreach (var r in BoatV2Rings) if (Mathf.Abs(t - r) < 0.03f) return true;
            return false;
        }

        /// <summary>A raised panel of three-strand plaitwork with border beads, on the top (cream) strake.</summary>
        private static void BoatV2HullPanel(B carve, float ta, float tb, float side)
        {
            const float fc = 0.045f, half = 0.033f;
            BoatV2Grid(carve, 40, 1, (int a, int j, out Vector3 p, out Vector3 n, out Color c) =>
            {
                float t = Mathf.Lerp(ta, tb, a / 40f), f = fc + (j == 0 ? -half : half);
                n = BoatV2N(t, f, side);
                p = BoatV2S(t, f, side) + n * (BoatV2Off0(f) + 0.003f);
                c = BoatV2GoldDark;
            });
            foreach (float e in new[] { -half - 0.001f, half + 0.001f })
            {
                var border = new List<Vector3>();
                for (int a = 0; a <= 40; a++)
                {
                    float t = Mathf.Lerp(ta, tb, a / 40f), f = fc + e;
                    border.Add(BoatV2S(t, f, side) + BoatV2N(t, f, side) * (BoatV2Off0(f) + 0.004f));
                }
                BoatV2Tube(carve, border, 0.0055f, 0.0055f, 5, BoatV2Gold, BoatV2Gold, true);
            }
            foreach (float t in new[] { ta, tb })
            {
                var bar = new List<Vector3>();
                for (int a = 0; a <= 4; a++)
                {
                    float f = fc - half + 2f * half * a / 4f;
                    bar.Add(BoatV2S(t, f, side) + BoatV2N(t, f, side) * (BoatV2Off0(f) + 0.004f));
                }
                BoatV2Tube(carve, bar, 0.0055f, 0.0055f, 5, BoatV2Gold, BoatV2Gold, true);
            }
            var path = new List<Vector3>();
            var outward = new List<Vector3>();
            var offs = new List<float>();
            for (int a = 0; a <= 120; a++)
            {
                float t = Mathf.Lerp(ta + 0.004f, tb - 0.004f, a / 120f);
                Vector3 n = BoatV2N(t, fc, side);
                path.Add(BoatV2S(t, fc, side) + n * (BoatV2Off0(fc) + 0.003f));
                outward.Add(n);
                offs.Add(0.006f);
            }
            BoatV2Braid(carve, path, outward, offs, 0.019f, 0.085f, 0.0065f, BoatV2Gold, 3);
        }

        // ------------------------------------------------------------------ stem (dragon) and stern (scroll)

        private static void BoatV2Posts(B hull, B carve)
        {
            // Stem: follows the hull's raked bow line, then rises into a neck and the dragon head.
            var stemCtrl = new List<Vector3>
            {
                BoatV2S(0.975f, 1f, 0f), BoatV2S(1f, 0.8f, 0f), BoatV2S(1f, 0.5f, 0f), BoatV2S(1f, 0.2f, 0f), BoatV2S(1f, 0f, 0f),
                new Vector3(0f, 1.15f, 2.22f), new Vector3(0f, 1.32f, 2.25f), new Vector3(0f, 1.48f, 2.22f), new Vector3(0f, 1.6f, 2.19f),
            };
            var stem = BoatV2Resample(BoatV2Curve(stemCtrl, 8), 0.01f);
            const float stemHw0 = 0.062f, stemHw1 = 0.05f;
            BoatV2Sweep(hull, stem, stemHw0, stemHw1, 0.08f, 0.062f, 10, BoatV2PostWood, BoatV2Mul(BoatV2PostWood, 1.05f), true, Vector3.right);
            BoatV2PostBraid(carve, stem, stemHw0, stemHw1, 0.32f, 1.5f, 0.04f);
            BoatV2DragonHead(carve, stem);

            // Stern post: up the stern line, then a spiral scroll curling forward over the boat.
            var sternCtrl = new List<Vector3>
            {
                BoatV2S(0.015f, 1f, 0f), BoatV2S(0f, 0.8f, 0f), BoatV2S(0f, 0.5f, 0f), BoatV2S(0f, 0.2f, 0f), BoatV2S(0f, 0f, 0f),
                new Vector3(0f, 1.06f, -1.84f), new Vector3(0f, 1.15f, -1.86f),
            };
            var stern = BoatV2Curve(sternCtrl, 8);
            const float r0 = 0.13f, r1 = 0.028f, turns = 1.3f;
            Vector3 centre = new Vector3(0f, 1.15f, -1.86f + r0);
            const int spiralSteps = 44;
            for (int i = 1; i <= spiralSteps; i++)
            {
                float u = i / (float)spiralSteps;
                float phi = Mathf.PI - u * turns * Mathf.PI * 2f;
                float r = Mathf.Lerp(r0, r1, u);
                stern.Add(centre + new Vector3(0f, Mathf.Sin(phi) * r, Mathf.Cos(phi) * r));
            }
            stern = BoatV2Resample(stern, 0.01f);
            const float sternHw0 = 0.058f, sternHw1 = 0.028f;
            BoatV2Sweep(hull, stern, sternHw0, sternHw1, 0.068f, 0.018f, 10, BoatV2PostWood, BoatV2Mul(BoatV2PostWood, 1.05f), true, Vector3.right);
            BoatV2PostBraid(carve, stern, sternHw0, sternHw1, 0.32f, 0.95f, 0.03f);
            // A carved boss at the heart of the scroll.
            BoatV2AddBlob(carve, 3f, BoatV2Gold, BoatV2GoldDark, centre, Vector3.zero, new Vector3(0.055f, 0.03f, 0.03f), 0.05f, 1);
        }

        /// <summary>Plaitwork running up both flat faces of a post, between two heights.</summary>
        private static void BoatV2PostBraid(B carve, List<Vector3> post, float hw0, float hw1, float yMin, float yMax, float amp)
        {
            var arc = BoatV2Arc(post);
            float total = Mathf.Max(1e-4f, arc[arc.Length - 1]);
            foreach (float sx in new[] { -1f, 1f })
            {
                var path = new List<Vector3>();
                var outward = new List<Vector3>();
                var offs = new List<float>();
                bool started = false;
                for (int i = 0; i < post.Count; i++)
                {
                    if (post[i].y < yMin || post[i].y > yMax) { if (started) break; continue; }
                    started = true;
                    float hw = Mathf.Lerp(hw0, hw1, arc[i] / total);
                    path.Add(post[i]);
                    outward.Add(Vector3.right * sx);
                    offs.Add(hw + 0.001f);
                }
                BoatV2Braid(carve, path, outward, offs, amp, 0.075f, 0.008f, BoatV2Gold, 3);
            }
        }

        private static void BoatV2DragonHead(B carve, List<Vector3> stem)
        {
            Color gold = BoatV2Gold, goldD = BoatV2GoldDark, goldL = new Color(0.95f, 0.74f, 0.42f);
            Color dark = new Color(0.12f, 0.07f, 0.05f), tooth = new Color(0.96f, 0.92f, 0.8f), mouth = new Color(0.52f, 0.1f, 0.08f);
            Vector3 top = stem[stem.Count - 1];
            Vector3 h = top + new Vector3(0f, 0.09f, 0.05f); // skull centre

            BoatV2AddBlob(carve, 5f, goldL, goldD, h, Vector3.zero, new Vector3(0.1f, 0.105f, 0.15f), 0.08f, 2);                       // skull
            BoatV2AddBlob(carve, 6f, gold, goldD, h + new Vector3(0f, -0.02f, 0.14f), new Vector3(8f, 0f, 0f), new Vector3(0.072f, 0.062f, 0.12f), 0.06f, 2); // snout
            BoatV2AddBlob(carve, 7f, goldL, gold, h + new Vector3(0f, -0.005f, 0.23f), Vector3.zero, new Vector3(0.056f, 0.05f, 0.045f), 0.05f, 1);          // nose
            BoatV2AddBlob(carve, 8f, gold, goldD, h + new Vector3(0f, -0.1f, 0.12f), new Vector3(16f, 0f, 0f), new Vector3(0.062f, 0.03f, 0.12f), 0.05f, 1);   // open lower jaw
            BoatV2AddBlob(carve, 9f, mouth, mouth, h + new Vector3(0f, -0.066f, 0.12f), Vector3.zero, new Vector3(0.052f, 0.03f, 0.1f), 0.03f, 1);           // mouth
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float dz in new[] { 0.1f, 0.16f, 0.21f })
                    BoatV2AddSpike(carve, 0.008f, 0.028f, tooth, tooth, h + new Vector3(sx * 0.043f, -0.058f, dz), Quaternion.Euler(180f, 0f, 0f), Vector3.one);
                foreach (float dz in new[] { 0.08f, 0.13f, 0.18f })
                    BoatV2AddSpike(carve, 0.007f, 0.024f, tooth, tooth, h + new Vector3(sx * 0.04f, -0.095f - (dz - 0.08f) * 0.29f, dz), Quaternion.identity, Vector3.one);
                BoatV2AddSpike(carve, 0.01f, 0.045f, tooth, tooth, h + new Vector3(sx * 0.048f, -0.05f, 0.235f), Quaternion.Euler(180f, 0f, 0f), Vector3.one); // fangs
                BoatV2AddBlob(carve, 10f + sx, goldL, gold, h + new Vector3(sx * 0.055f, 0.06f, 0.07f), new Vector3(0f, sx * 15f, 0f), new Vector3(0.032f, 0.028f, 0.075f), 0.05f, 1); // brow
                BoatV2AddBlob(carve, 12f, dark, dark, h + new Vector3(sx * 0.072f, 0.035f, 0.085f), Vector3.zero, Vector3.one * 0.022f, 0.02f, 1);   // eye
                BoatV2AddBlob(carve, 13f, dark, dark, h + new Vector3(sx * 0.026f, 0.01f, 0.265f), Vector3.zero, Vector3.one * 0.012f, 0.02f, 1);    // nostril
                BoatV2AddSpike(carve, 0.028f, 0.24f, gold, goldL, h + new Vector3(sx * 0.05f, 0.08f, -0.06f), Quaternion.Euler(-62f, 0f, -sx * 18f), Vector3.one); // horn
                BoatV2AddSpike(carve, 0.045f, 0.14f, gold, goldL, h + new Vector3(sx * 0.09f, 0f, -0.02f), Quaternion.Euler(-75f, 0f, -sx * 60f), new Vector3(1f, 1f, 0.35f)); // frill
                BoatV2AddSpike(carve, 0.02f, 0.08f, gold, goldL, h + new Vector3(sx * 0.08f, -0.06f, 0f), Quaternion.Euler(-95f, 0f, -sx * 40f), Vector3.one); // cheek spike
            }
            BoatV2AddSpike(carve, 0.025f, 0.1f, gold, goldD, h + new Vector3(0f, -0.12f, 0.02f), Quaternion.Euler(-150f, 0f, 0f), new Vector3(0.6f, 1f, 1f)); // chin beard

            // A crest of fins down the back of the neck.
            for (int i = 0; i < stem.Count; i += 5)
            {
                Vector3 p = stem[i];
                if (p.y < 1.02f || p.y > 1.62f) continue;
                Vector3 T = stem[Mathf.Min(i + 1, stem.Count - 1)] - stem[Mathf.Max(i - 1, 0)];
                Vector3 aft = BoatV2Safe(Vector3.Cross(Vector3.right, T));
                if (aft.z > 0f) aft = -aft;
                Vector3 dir = BoatV2Safe(aft * 0.8f + Vector3.up * 0.6f);
                float size = Mathf.Lerp(0.07f, 0.12f, Mathf.InverseLerp(1.02f, 1.62f, p.y));
                BoatV2AddSpike(carve, 0.03f, size, gold, goldL, p + aft * 0.05f, Quaternion.FromToRotation(Vector3.up, dir), new Vector3(0.45f, 1f, 1f));
            }
        }

        // ------------------------------------------------------------------ interior

        private static void BoatV2Interior(B hull, B iron, B rope, float mastZ)
        {
            Color ribC = new Color(0.5f, 0.33f, 0.19f);
            // Ribs (frames) following the inner skin from gunwale to gunwale.
            foreach (float t in new[] { 0.14f, 0.24f, 0.34f, 0.44f, 0.56f, 0.66f, 0.76f, 0.86f })
            {
                var path = new List<Vector3>();
                for (int a = 0; a <= 14; a++)
                {
                    float f = Mathf.Lerp(0.02f, 1f, a / 14f);
                    path.Add(BoatV2S(t, f, -1f) - BoatV2N(t, f, -1f) * (BoatV2Plank + 0.016f));
                }
                for (int a = 14; a >= 0; a--)
                {
                    float f = Mathf.Lerp(0.02f, 1f, a / 14f);
                    path.Add(BoatV2S(t, f, 1f) - BoatV2N(t, f, 1f) * (BoatV2Plank + 0.016f));
                }
                BoatV2Tube(hull, BoatV2Resample(path, 0.03f), 0.022f, 0.022f, 6, ribC, ribC, true);
            }

            // Floorboards: planks along the boat, each as long as the hull is wide enough for it.
            Color floorC = new Color(0.74f, 0.55f, 0.34f);
            int pi = 0;
            foreach (float xc in new[] { -0.4f, -0.24f, -0.08f, 0.08f, 0.24f, 0.4f })
            {
                float tMin = 0.5f, tMax = 0.5f;
                bool Fits(float t) => BoatV2HalfWidthAtY(t, -0.03f) - BoatV2Plank - 0.01f >= Mathf.Abs(xc) + 0.072f;
                if (!Fits(0.5f)) { pi++; continue; }
                while (tMin > 0.01f && Fits(tMin - 0.005f)) tMin -= 0.005f;
                while (tMax < 0.99f && Fits(tMax + 0.005f)) tMax += 0.005f;
                float zA = Mathf.Lerp(BoatV2SternZ, BoatV2BowZ, tMin) + 0.02f, zB = Mathf.Lerp(BoatV2SternZ, BoatV2BowZ, tMax) - 0.02f;
                if (zB - zA < 0.2f) { pi++; continue; }
                Color c = BoatV2Mul(floorC, 0.9f + 0.12f * Mathf.PerlinNoise(pi * 1.7f, 0.3f));
                hull.Append(PM.Box(new Vector3(0.144f, 0.03f, zB - zA), c, BoatV2Mul(c, 0.8f)), Matrix4x4.Translate(new Vector3(xc, -0.015f, (zA + zB) * 0.5f)), Color.white);
                pi++;
            }

            // Two thwart benches: one through the mast, one aft by the steering oar.
            Color benchC = new Color(0.78f, 0.58f, 0.36f);
            BoatV2Bench(hull, mastZ, 0.4f, benchC);
            BoatV2Bench(hull, -1.3f, 0.42f, benchC);
            hull.Append(PM.Box(new Vector3(0.04f, 0.03f, 0.1f), benchC, BoatV2Mul(benchC, 0.8f)), Matrix4x4.Translate(new Vector3(0f, 0.435f, -1.3f)), Color.white); // sheet cleat

            // Iron-banded chest, forward on the floorboards.
            var cm = Matrix4x4.TRS(new Vector3(-0.16f, 0f, 1.02f), Quaternion.Euler(0f, 6f, 0f), Vector3.one);
            Color chestC = new Color(0.66f, 0.44f, 0.24f), chestD = new Color(0.5f, 0.32f, 0.17f);
            hull.Append(PM.Box(new Vector3(0.34f, 0.2f, 0.24f), chestC, chestD), cm * Matrix4x4.Translate(new Vector3(0f, 0.1f, 0f)), Color.white);
            hull.Append(PM.Box(new Vector3(0.36f, 0.07f, 0.26f), BoatV2Mul(chestC, 1.08f), chestC), cm * Matrix4x4.Translate(new Vector3(0f, 0.235f, 0f)), Color.white);
            foreach (float bx in new[] { -0.11f, 0.11f })
                iron.Append(PM.Box(new Vector3(0.026f, 0.282f, 0.272f), BoatV2IronCol, BoatV2IronCol), cm * Matrix4x4.Translate(new Vector3(bx, 0.137f, 0f)), Color.white);
            iron.Append(PM.Box(new Vector3(0.366f, 0.016f, 0.266f), BoatV2IronCol, BoatV2IronCol), cm * Matrix4x4.Translate(new Vector3(0f, 0.2f, 0f)), Color.white);
            iron.Append(PM.Box(new Vector3(0.065f, 0.075f, 0.014f), BoatV2IronCol, BoatV2IronCol), cm * Matrix4x4.Translate(new Vector3(0f, 0.19f, -0.134f)), Color.white);
            foreach (float hx in new[] { -0.177f, 0.177f })
                BoatV2Torus(iron, cm.MultiplyPoint3x4(new Vector3(hx, 0.13f, 0f)), cm.MultiplyVector(Vector3.right), 0.03f, 0.006f, 10, 4, BoatV2IronCol);

            // A coil of rope beside it, with its tail trailing aft.
            var coil = new List<Vector3>();
            Vector3 cc = new Vector3(0.2f, 0.02f, 1.02f);
            const int perTurn = 20;
            const float turns = 3.2f;
            int steps = Mathf.RoundToInt(perTurn * turns);
            for (int i = 0; i <= steps; i++)
            {
                float a = i / (float)perTurn * Mathf.PI * 2f;
                coil.Add(cc + new Vector3(Mathf.Cos(a) * 0.12f, a / (Mathf.PI * 2f) * 0.036f, Mathf.Sin(a) * 0.12f));
            }
            BoatV2Tube(rope, coil, 0.018f, 0.018f, 6, BoatV2RopeCol, BoatV2RopeCol, true);
            Vector3 last = coil[coil.Count - 1];
            var tail = BoatV2Curve(new List<Vector3> { last, last + new Vector3(0.05f, -0.05f, -0.07f), new Vector3(0.3f, 0.02f, 0.82f), new Vector3(0.26f, 0.02f, 0.66f) }, 8);
            BoatV2Tube(rope, tail, 0.018f, 0.016f, 6, BoatV2RopeCol, BoatV2RopeCol, true);
        }

        private static void BoatV2Bench(B b, float z, float topY, Color c)
        {
            float t = BoatV2TAtZ(z);
            float hw = BoatV2HalfWidthAtY(t, topY - 0.05f) - BoatV2Plank - 0.01f;
            if (hw < 0.1f) return;
            Color d = BoatV2Mul(c, 0.82f);
            foreach (float dz in new[] { -0.066f, 0.066f })
                b.Append(PM.Box(new Vector3(hw * 2f, 0.045f, 0.122f), c, d), Matrix4x4.Translate(new Vector3(0f, topY - 0.0225f, z + dz)), Color.white);
            float kx = BoatV2HalfWidthAtY(t, topY - 0.14f) - BoatV2Plank - 0.03f;
            float legH = topY - 0.045f;
            foreach (float sx in new[] { -1f, 1f })
            {
                if (kx > 0.1f)
                    b.Append(PM.Box(new Vector3(0.05f, 0.14f, 0.1f), d, BoatV2Mul(d, 0.9f)), Matrix4x4.Translate(new Vector3(sx * kx, topY - 0.115f, z)), Color.white); // knee
                b.Append(PM.Box(new Vector3(0.055f, legH, 0.055f), d, BoatV2Mul(d, 0.85f)), Matrix4x4.Translate(new Vector3(sx * 0.26f, legH * 0.5f, z)), Color.white); // leg
            }
        }

        // ------------------------------------------------------------------ mast and standing rigging

        private static void BoatV2Mast(B hull, B iron, B rope, float mastZ)
        {
            Color mastC = new Color(0.55f, 0.36f, 0.2f);
            var mast = new List<Vector3>();
            for (int i = 0; i <= 8; i++) mast.Add(new Vector3(0f, Mathf.Lerp(-0.1f, 4.0f, i / 8f), mastZ));
            BoatV2Tube(hull, mast, 0.068f, 0.052f, 10, mastC, BoatV2Mul(mastC, 1.1f), true);

            float MastR(float y) => Mathf.Lerp(0.068f, 0.052f, Mathf.InverseLerp(-0.1f, 4.0f, y));
            // Rope lashings where it meets the thwart, with an X binding over them.
            for (float y = 0.42f; y <= 0.521f; y += 0.024f)
                BoatV2Torus(rope, new Vector3(0f, y, mastZ), Vector3.up, MastR(y) + 0.011f, 0.012f, 16, 5, BoatV2RopeCol);
            foreach (float tilt in new[] { 25f, -25f })
                BoatV2Torus(rope, new Vector3(0f, 0.47f, mastZ), Quaternion.Euler(tilt, 0f, 0f) * Vector3.up, MastR(0.47f) + 0.02f, 0.01f, 18, 5, BoatV2RopeCol);
            BoatV2Tube(iron, new List<Vector3> { new Vector3(0f, 0.55f, mastZ), new Vector3(0f, 0.6f, mastZ) }, 0.073f, 0.073f, 12, BoatV2IronCol, BoatV2IronCol, true);
            // Upper lashing, iron band, the halyard block and the cap.
            for (float y = 3.58f; y <= 3.681f; y += 0.024f)
                BoatV2Torus(rope, new Vector3(0f, y, mastZ), Vector3.up, MastR(y) + 0.011f, 0.012f, 16, 5, BoatV2RopeCol);
            BoatV2Tube(iron, new List<Vector3> { new Vector3(0f, 3.74f, mastZ), new Vector3(0f, 3.8f, mastZ) }, 0.064f, 0.064f, 12, BoatV2IronCol, BoatV2IronCol, true);
            hull.Append(PM.Box(new Vector3(0.05f, 0.1f, 0.06f), BoatV2PostWood, mastC), Matrix4x4.Translate(new Vector3(0f, 3.86f, mastZ + 0.07f)), Color.white);
            BoatV2Tube(hull, new List<Vector3> { new Vector3(0f, 3.99f, mastZ), new Vector3(0f, 4.05f, mastZ) }, 0.07f, 0.07f, 12, BoatV2PostWood, BoatV2PostWood, true);
            BoatV2AddBlob(hull, 2f, BoatV2Gold, BoatV2PostWood, new Vector3(0f, 4.07f, mastZ), Vector3.zero, new Vector3(0.055f, 0.045f, 0.055f), 0.03f, 1);
            BoatV2Torus(iron, new Vector3(0f, 3.99f, mastZ), Vector3.up, 0.07f, 0.01f, 16, 5, BoatV2IronCol);
            iron.Append(PM.Box(new Vector3(0.02f, 0.02f, 0.1f), BoatV2IronCol, BoatV2IronCol), Matrix4x4.Translate(new Vector3(0f, 3.95f, mastZ + 0.06f)), Color.white); // pennant bracket
            // The halyard's fall down the forward face of the mast to a cleat.
            BoatV2Tube(rope, new List<Vector3> { new Vector3(0f, 3.84f, mastZ + 0.075f), new Vector3(0f, 2f, mastZ + 0.075f), new Vector3(0f, 0.9f, mastZ + 0.075f) }, 0.009f, 0.009f, 6, BoatV2RopeCol, BoatV2RopeCol, true);
            hull.Append(PM.Box(new Vector3(0.03f, 0.03f, 0.12f), BoatV2PostWood, mastC), Matrix4x4.Translate(new Vector3(0f, 0.88f, mastZ + 0.08f)), Color.white);
        }

        private static void BoatV2StandingRigging(B rope, B iron, float mastZ)
        {
            // Shrouds to the gunwale on each side, a little aft of the mast.
            float t = BoatV2TAtZ(mastZ - 0.2f);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 top = new Vector3(side * 0.03f, 3.66f, mastZ);
                Vector3 bottom = BoatV2S(t, 0f, side) + Vector3.up * 0.04f;
                BoatV2Rope(rope, top, bottom, 0.03f, 0.011f);
                iron.Append(PM.Box(new Vector3(0.03f, 0.05f, 0.05f), BoatV2IronCol, BoatV2IronCol), Matrix4x4.Translate(bottom + Vector3.down * 0.02f), Color.white);
            }
            // Forestay from the masthead down to the dragon's neck.
            BoatV2Rope(rope, new Vector3(0f, 3.7f, mastZ + 0.06f), new Vector3(0f, 1.2f, 2.3f), 0.04f, 0.011f);
        }

        private static void BoatV2Rope(B rope, Vector3 a, Vector3 b, float sag, float r)
        {
            var pts = new List<Vector3>();
            for (int i = 0; i <= 12; i++)
            {
                float u = i / 12f;
                pts.Add(Vector3.Lerp(a, b, u) + Vector3.down * (sag * 4f * u * (1f - u)));
            }
            BoatV2Tube(rope, pts, r, r, 6, BoatV2RopeCol, BoatV2RopeCol, true);
        }

        private static void BoatV2Mooring(B iron, B rope)
        {
            foreach (float side in new[] { -1f, 1f })
                foreach (float t in BoatV2Rings)
                {
                    Vector3 n = BoatV2N(t, 0.03f, side);
                    Vector3 st = BoatV2S(t, 0.03f, side) + n * (BoatV2Off0(0.03f) + 0.01f);
                    Vector3 along = BoatV2Safe(BoatV2S(t + 0.01f, 0.03f, side) - BoatV2S(t - 0.01f, 0.03f, side));
                    iron.Append(PM.Box(new Vector3(0.03f, 0.022f, 0.02f), BoatV2IronCol, BoatV2IronCol), Matrix4x4.TRS(st, Quaternion.LookRotation(n, Vector3.up), Vector3.one), Color.white);
                    Vector3 ringC = st + n * 0.01f - Vector3.up * 0.05f;
                    BoatV2Torus(iron, ringC, along, 0.048f, 0.008f, 16, 5, BoatV2IronCol);
                    // A rope through the ring, sagging along the hull and back in over the gunwale.
                    float dt = t > 0.5f ? -0.05f : 0.05f;
                    Vector3 dir = BoatV2Safe(BoatV2S(t + dt, 0f, side) - BoatV2S(t, 0f, side));
                    var ctrl = new List<Vector3>
                    {
                        ringC - Vector3.up * 0.045f,
                        ringC - Vector3.up * 0.12f + n * 0.05f + dir * 0.1f,
                        BoatV2S(t + dt, 0f, side) + BoatV2N(t + dt, 0f, side) * 0.05f + Vector3.up * 0.03f,
                        BoatV2S(t + dt * 1.3f, 0f, side) - BoatV2N(t + dt * 1.3f, 0f, side) * 0.07f + Vector3.up * 0.04f,
                        BoatV2S(t + dt * 1.4f, 0.25f, side) - BoatV2N(t + dt * 1.4f, 0.25f, side) * 0.06f,
                    };
                    BoatV2Tube(rope, BoatV2Curve(ctrl, 6), 0.013f, 0.013f, 6, BoatV2RopeCol, BoatV2RopeCol, true);
                }
        }

        // ------------------------------------------------------------------ steering oar

        private static Transform BoatV2SteeringOar(Transform root, Material woodMat, Material ironMat, B hullWood, B hullIron)
        {
            const float zo = -1.2f;
            float to = BoatV2TAtZ(zo);
            float xo = BoatV2W(to) + 0.075f;
            var pivot = new GameObject("BoatV2 Steering Oar").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(xo, 0.5f, zo);

            var ow = new B();
            var oi = new B();
            Color oarC = new Color(0.66f, 0.45f, 0.25f), oarD = new Color(0.55f, 0.36f, 0.2f);
            BoatV2Tube(ow, new List<Vector3> { new Vector3(0f, 0.6f, 0f), new Vector3(0f, 0.1f, 0f), new Vector3(0f, -0.38f, 0f) }, 0.04f, 0.046f, 8, oarC, oarD, true);
            ow.Append(PM.Box(new Vector3(0.05f, 0.16f, 0.12f), oarC, oarD), Matrix4x4.Translate(new Vector3(0f, -0.4f, -0.03f)), Color.white);
            ow.Append(PM.Box(new Vector3(0.042f, 0.6f, 0.24f), oarC, oarD), Matrix4x4.Translate(new Vector3(0f, -0.76f, -0.08f)), Color.white);
            BoatV2AddBlob(ow, 9f, oarD, oarD, new Vector3(0f, -1.06f, -0.08f), Vector3.zero, new Vector3(0.021f, 0.045f, 0.12f), 0.02f, 1);
            // Tiller bar reaching inboard from the head of the oar.
            ow.Append(PM.Box(new Vector3(0.075f, 0.08f, 0.075f), oarC, oarD), Matrix4x4.Translate(new Vector3(0f, 0.54f, 0f)), Color.white);
            BoatV2Tube(ow, new List<Vector3> { new Vector3(0f, 0.55f, 0f), new Vector3(-0.25f, 0.57f, 0.01f), new Vector3(-0.5f, 0.6f, 0.03f) }, 0.026f, 0.022f, 7, oarC, oarC, true);
            BoatV2AddBlob(ow, 4f, oarC, oarD, new Vector3(-0.52f, 0.6f, 0.03f), Vector3.zero, Vector3.one * 0.03f, 0.05f, 1);
            // Iron straps that turn with it.
            foreach (float y in new[] { 0.32f, 0.04f })
                BoatV2Tube(oi, new List<Vector3> { new Vector3(0f, y, 0f), new Vector3(0f, y + 0.045f, 0f) }, 0.05f, 0.05f, 10, BoatV2IronCol, BoatV2IronCol, true);
            foreach (float y in new[] { -0.5f, -0.95f })
                oi.Append(PM.Box(new Vector3(0.052f, 0.045f, 0.25f), BoatV2IronCol, BoatV2IronCol), Matrix4x4.Translate(new Vector3(0f, y, -0.08f)), Color.white);
            MeshObj("Oar", pivot, SaveMesh(ow.ToMesh("BoatV2Oar"), "BoatV2Oar"), woodMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            MeshObj("Oar Ironwork", pivot, SaveMesh(oi.ToMesh("BoatV2OarIron"), "BoatV2OarIron"), ironMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

            // Fixed brackets on the hull: strap plates out to iron rings the shaft turns in, and a wooden boss.
            foreach (float yw in new[] { 0.72f, 0.33f })
            {
                float hx = Mathf.Abs(BoatV2S(to, BoatV2FAtY(to, yw), 1f).x);
                float x0 = hx - 0.01f, x1 = xo - 0.05f;
                if (x1 > x0 + 0.01f)
                    hullIron.Append(PM.Box(new Vector3(x1 - x0, 0.035f, 0.045f), BoatV2IronCol, BoatV2IronCol), Matrix4x4.Translate(new Vector3((x0 + x1) * 0.5f, yw, zo)), Color.white);
                BoatV2Torus(hullIron, new Vector3(xo, yw, zo), Vector3.up, 0.058f, 0.011f, 14, 5, BoatV2IronCol);
            }
            float bx = Mathf.Abs(BoatV2S(to, BoatV2FAtY(to, 0.52f), 1f).x);
            if (xo - 0.05f > bx)
                hullWood.Append(PM.Box(new Vector3(xo - 0.05f - bx + 0.02f, 0.14f, 0.16f), BoatV2PostWood, BoatV2Mul(BoatV2PostWood, 0.8f)),
                    Matrix4x4.Translate(new Vector3((bx + xo - 0.05f) * 0.5f - 0.01f, 0.52f, zo)), Color.white);
            return pivot;
        }

        // ------------------------------------------------------------------ spars, sail, pennant

        /// <summary>A tapered spar along local Z with iron ferrules and rope lacing rings (ringDir -1 = rings hang below).</summary>
        private static void BoatV2SparObjects(Transform spar, string name, float len, float r, float ringDir, Material woodMat, Material ironMat, Material ropeMat)
        {
            var w = new B();
            var i = new B();
            var rp = new B();
            Color sparC = new Color(0.62f, 0.4f, 0.21f);
            var path = new List<Vector3>();
            for (int k = 0; k <= 12; k++) path.Add(new Vector3(0f, 0f, -len * 0.5f + len * k / 12f));
            BoatV2Sweep(w, path, r, r, r, r, 9, sparC, BoatV2Mul(sparC, 0.9f), true, default, s => 0.72f + 0.28f * Mathf.Sin(Mathf.PI * s));
            foreach (float e in new[] { -1f, 1f })
                BoatV2Tube(i, new List<Vector3> { new Vector3(0f, 0f, e * (len * 0.5f - 0.06f)), new Vector3(0f, 0f, e * (len * 0.5f - 0.005f)) },
                    r * 0.75f + 0.006f, r * 0.75f + 0.006f, 9, BoatV2IronCol, BoatV2IronCol, true);
            int count = Mathf.Max(1, Mathf.FloorToInt((len - 0.3f) / 0.24f) + 1);
            float span = (count - 1) * 0.24f;
            for (int k = 0; k < count; k++)
            {
                float z = -span * 0.5f + k * 0.24f;
                BoatV2Torus(rp, new Vector3(0f, ringDir * 0.02f, z), Vector3.forward, 0.055f, 0.008f, 12, 5, BoatV2RopeCol);
            }
            MeshObj(name + " Wood", spar, SaveMesh(w.ToMesh("BoatV2" + name), "BoatV2" + name), woodMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            MeshObj(name + " Ironwork", spar, SaveMesh(i.ToMesh("BoatV2" + name + "Iron"), "BoatV2" + name + "Iron"), ironMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            MeshObj(name + " Lacing", spar, SaveMesh(rp.ToMesh("BoatV2" + name + "Lacing"), "BoatV2" + name + "Lacing"), ropeMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
        }

        private static Vector3 BoatV2SailP(Vector3 tack, Vector3 clew, Vector3 peak, Vector3 throat, float billow, float u, float v)
        {
            Vector3 foot = Vector3.Lerp(tack, clew, u), head = Vector3.Lerp(throat, peak, u);
            Vector3 p = Vector3.Lerp(foot, head, v);
            p.x += billow * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * (0.12f + 0.88f * v))
                   + 0.012f * Mathf.Sin(u * 17f + v * 5f) * Mathf.Sin(Mathf.PI * v); // a few soft wrinkles
            return p;
        }

        private static Vector3 BoatV2SailN(Vector3 tack, Vector3 clew, Vector3 peak, Vector3 throat, float billow, float u, float v)
        {
            const float e = 0.01f;
            float u0 = Mathf.Max(0f, u - e), u1 = Mathf.Min(1f, u + e), v0 = Mathf.Max(0f, v - e), v1 = Mathf.Min(1f, v + e);
            Vector3 du = BoatV2SailP(tack, clew, peak, throat, billow, u1, v) - BoatV2SailP(tack, clew, peak, throat, billow, u0, v);
            Vector3 dv = BoatV2SailP(tack, clew, peak, throat, billow, u, v1) - BoatV2SailP(tack, clew, peak, throat, billow, u, v0);
            Vector3 n = Vector3.Cross(dv, du);
            if (!BoatV2Finite(n) || n.sqrMagnitude < 1e-14f) n = Vector3.right;
            if (n.x < 0f) n = -n;
            return BoatV2Safe(n);
        }

        /// <summary>
        /// Double-sided square sail in the pivot's YZ plane (billowing to +X), weathered cream with darker
        /// hems, leather corner patches and four wavy dark music-staff stripes (vertex colours).
        /// </summary>
        private static B BoatV2SailMesh(Vector3 tack, Vector3 clew, Vector3 peak, Vector3 throat, float billow)
        {
            var b = new B();
            const int U = 16, V = 18;
            Color cloth = new Color(0.95f, 0.89f, 0.74f), hem = new Color(0.8f, 0.71f, 0.55f), patch = new Color(0.7f, 0.52f, 0.33f);
            Color ink = new Color(0.16f, 0.14f, 0.16f);
            for (int sd = 0; sd < 2; sd++)
            {
                float sgn = sd == 0 ? 1f : -1f;
                BoatV2Grid(b, U, V, (int i, int j, out Vector3 p, out Vector3 n, out Color c) =>
                {
                    float u = i / (float)U, v = j / (float)V;
                    Vector3 nn = BoatV2SailN(tack, clew, peak, throat, billow, u, v);
                    n = nn * sgn;
                    p = BoatV2SailP(tack, clew, peak, throat, billow, u, v) + nn * (0.003f * sgn);
                    Color col = BoatV2Mul(cloth, 0.92f + 0.1f * Mathf.PerlinNoise(u * 5.3f + 2.1f, v * 4.7f + 7.3f));
                    float seam = Mathf.Abs(Mathf.Repeat(u * 5f, 1f) - 0.5f);
                    if (seam > 0.44f) col = BoatV2Mul(col, 0.95f);
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    if (edge < 0.04f) col = Color.Lerp(col, hem, 0.6f);
                    float corner = Mathf.Min(Mathf.Min(u + v, 1f - u + v), Mathf.Min(u + 1f - v, 2f - u - v));
                    if (corner < 0.12f) col = patch;
                    col.a = 1f;
                    c = col;
                });
                for (int l = 0; l < 4; l++)
                {
                    int ll = l;
                    BoatV2Grid(b, 28, 1, (int i, int j, out Vector3 p, out Vector3 n, out Color c) =>
                    {
                        float u = Mathf.Lerp(0.05f, 0.965f, i / 28f);
                        float vc = 0.36f + ll * 0.11f + 0.022f * Mathf.Sin(Mathf.PI * 2f * 1.1f * u + 0.6f + ll * 0.25f);
                        float v = vc + (j == 0 ? -0.0075f : 0.0075f);
                        Vector3 nn = BoatV2SailN(tack, clew, peak, throat, billow, u, v);
                        n = nn * sgn;
                        p = BoatV2SailP(tack, clew, peak, throat, billow, u, v) + nn * (0.007f * sgn);
                        c = ink;
                    });
                }
            }
            return b;
        }

        /// <summary>One pennant segment along +Z hanging below its top edge, double-sided.</summary>
        private static B BoatV2PennantSeg(float len, float h0, float h1)
        {
            var b = new B();
            Color c0 = Color.white, c1 = new Color(0.92f, 0.92f, 0.92f);
            for (int sd = 0; sd < 2; sd++)
            {
                float sgn = sd == 0 ? 1f : -1f;
                Vector3 n = Vector3.right * sgn, o = Vector3.right * (0.002f * sgn);
                int a = b.Add(o, n, c0);
                b.Add(o + new Vector3(0f, 0f, len), n, c1);
                b.Add(o + new Vector3(0f, -h1, len), n, c1);
                b.Add(o + new Vector3(0f, -h0, 0f), n, c0);
                BoatV2Quad(b, a, a + 1, a + 2, a + 3);
            }
            return b;
        }

        // ------------------------------------------------------------------ geometry helpers

        private static void BoatV2Hide(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t == null) return;
            foreach (var r in t.GetComponents<Renderer>()) r.enabled = false;
        }

        private static bool BoatV2Finite(Vector3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        private static Vector3 BoatV2Safe(Vector3 n) => BoatV2Finite(n) && n.sqrMagnitude > 1e-14f ? n.normalized : Vector3.up;

        private static Color BoatV2Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        private static Vector3 BoatV2Perp(Vector3 n)
        {
            Vector3 a = Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right;
            return BoatV2Safe(Vector3.Cross(n, a));
        }

        /// <summary>Adds a quad (i0..i3 around its edge) wound so it faces along its vertex normals.</summary>
        private static void BoatV2Quad(B b, int i0, int i1, int i2, int i3)
        {
            Vector3 want = b.N[i0] + b.N[i1] + b.N[i2] + b.N[i3];
            Vector3 p0 = b.V[i0];
            Vector3 face = Vector3.Cross(b.V[i1] - p0, b.V[i2] - p0) + Vector3.Cross(b.V[i2] - p0, b.V[i3] - p0);
            if (Vector3.Dot(face, want) >= 0f) { b.Tri(i0, i1, i2); b.Tri(i0, i2, i3); }
            else { b.Tri(i0, i2, i1); b.Tri(i0, i3, i2); }
        }

        private static void BoatV2Tri(B b, int i0, int i1, int i2, Vector3 want)
        {
            Vector3 face = Vector3.Cross(b.V[i1] - b.V[i0], b.V[i2] - b.V[i0]);
            if (Vector3.Dot(face, want) >= 0f) b.Tri(i0, i1, i2);
            else b.Tri(i0, i2, i1);
        }

        /// <summary>A (ni+1) x (nj+1) vertex grid from a callback, quads facing along the normals.</summary>
        private static void BoatV2Grid(B b, int ni, int nj, BoatV2GridFn fn)
        {
            int start = b.V.Count;
            for (int i = 0; i <= ni; i++)
                for (int j = 0; j <= nj; j++)
                {
                    fn(i, j, out var p, out var n, out var c);
                    b.Add(p, BoatV2Safe(n), c);
                }
            for (int i = 0; i < ni; i++)
                for (int j = 0; j < nj; j++)
                {
                    int a = start + i * (nj + 1) + j;
                    int bb = a + nj + 1;
                    BoatV2Quad(b, a, bb, bb + 1, a + 1);
                }
        }

        private static float[] BoatV2Arc(IList<Vector3> path)
        {
            var arc = new float[path.Count];
            for (int i = 1; i < path.Count; i++) arc[i] = arc[i - 1] + Vector3.Distance(path[i - 1], path[i]);
            return arc;
        }

        private static void BoatV2Tube(B b, IList<Vector3> path, float r0, float r1, int sides, Color c0, Color c1, bool caps) =>
            BoatV2Sweep(b, path, r0, r1, r0, r1, sides, c0, c1, caps, default, null);

        /// <summary>
        /// Sweeps an ellipse (half-width hw across fixedSide, half-depth hd) along a path. With fixedSide
        /// zero the frame is parallel-transported (ropes, spars); otherwise the width stays across it (posts).
        /// </summary>
        private static void BoatV2Sweep(B b, IList<Vector3> pathIn, float hw0, float hw1, float hd0, float hd1, int sides, Color c0, Color c1, bool caps,
            Vector3 fixedSide, System.Func<float, float> profile = null)
        {
            // Drop repeated points so no tangent is zero.
            var path = new List<Vector3>();
            foreach (var p in pathIn)
                if (BoatV2Finite(p) && (path.Count == 0 || (p - path[path.Count - 1]).sqrMagnitude > 1e-10f)) path.Add(p);
            int n = path.Count;
            if (n < 2 || sides < 3) return;
            var arc = BoatV2Arc(path);
            float total = Mathf.Max(arc[n - 1], 1e-5f);
            bool fixedFrame = fixedSide.sqrMagnitude > 1e-8f;
            Vector3 prevT = BoatV2Safe(path[1] - path[0]);
            Vector3 prevSide = fixedFrame ? fixedSide.normalized : BoatV2Perp(prevT);
            var tangents = new Vector3[n];
            int start = b.V.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 T = path[Mathf.Min(i + 1, n - 1)] - path[Mathf.Max(i - 1, 0)];
                T = T.sqrMagnitude < 1e-12f ? prevT : T.normalized;
                Vector3 side = fixedFrame ? fixedSide.normalized : prevSide;
                side -= T * Vector3.Dot(side, T);
                side = side.sqrMagnitude < 1e-8f ? BoatV2Perp(T) : side.normalized;
                Vector3 other = BoatV2Safe(Vector3.Cross(T, side));
                prevT = T; prevSide = side; tangents[i] = T;
                float s = arc[i] / total;
                float k = profile != null ? profile(s) : 1f;
                float hw = Mathf.Max(1e-4f, Mathf.Lerp(hw0, hw1, s) * k), hd = Mathf.Max(1e-4f, Mathf.Lerp(hd0, hd1, s) * k);
                Color c = Color.Lerp(c0, c1, s);
                c.a = 1f;
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    b.Add(path[i] + side * (ca * hw) + other * (sa * hd), BoatV2Safe(side * (ca / hw) + other * (sa / hd)), c);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a0 = start + i * sides + j, a1 = start + i * sides + (j + 1) % sides;
                    BoatV2Quad(b, a0, a0 + sides, a1 + sides, a1);
                }
            if (!caps) return;
            for (int e = 0; e < 2; e++)
            {
                int ring = e == 0 ? 0 : n - 1;
                Vector3 cn = e == 0 ? -tangents[0] : tangents[n - 1];
                Color cc = b.C[start + ring * sides];
                int centre = b.Add(path[ring], cn, cc);
                int first = b.V.Count;
                for (int j = 0; j < sides; j++) b.Add(b.V[start + ring * sides + j], cn, cc);
                for (int j = 0; j < sides; j++) BoatV2Tri(b, centre, first + j, first + (j + 1) % sides, cn);
            }
        }

        private static void BoatV2Torus(B b, Vector3 c, Vector3 axis, float R, float r, int segs, int sides, Color col)
        {
            axis = BoatV2Safe(axis);
            Vector3 u = BoatV2Perp(axis), v = Vector3.Cross(axis, u);
            int start = b.V.Count;
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                Vector3 dir = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                Vector3 cc = c + dir * R;
                for (int j = 0; j < sides; j++)
                {
                    float q = j * Mathf.PI * 2f / sides;
                    Vector3 nn = BoatV2Safe(dir * Mathf.Cos(q) + axis * Mathf.Sin(q));
                    b.Add(cc + nn * r, nn, col);
                }
            }
            for (int i = 0; i < segs; i++)
                for (int j = 0; j < sides; j++)
                {
                    int i2 = (i + 1) % segs, j2 = (j + 1) % sides;
                    BoatV2Quad(b, start + i * sides + j, start + i2 * sides + j, start + i2 * sides + j2, start + i * sides + j2);
                }
        }

        /// <summary>A low dome (rivet head) on a surface point p with normal n.</summary>
        private static void BoatV2Dome(B b, Vector3 p, Vector3 n, float r, float h, Color col)
        {
            n = BoatV2Safe(n);
            Vector3 u = BoatV2Perp(n), v = Vector3.Cross(n, u);
            int apex = b.Add(p + n * h, n, col);
            const int sides = 6;
            int first = b.V.Count;
            for (int k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                Vector3 radial = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                b.Add(p + radial * r - n * 0.002f, BoatV2Safe(radial * 0.7f + n * 0.7f), col);
            }
            for (int k = 0; k < sides; k++) BoatV2Tri(b, apex, first + k, first + (k + 1) % sides, n);
        }

        private static void BoatV2AddBlob(B b, float seed, Color top, Color bottom, Vector3 pos, Vector3 euler, Vector3 scale, float lump, int subdiv) =>
            b.Append(PM.Blob(seed, top, bottom, lump, subdiv), Matrix4x4.TRS(pos, Quaternion.Euler(euler), scale), Color.white);

        private static void BoatV2AddSpike(B b, float r, float height, Color c0, Color c1, Vector3 pos, Quaternion rot, Vector3 scale) =>
            b.Append(PM.Spike(r, height, c0, c1, 6), Matrix4x4.TRS(pos, rot, scale), Color.white);

        /// <summary>Three-strand plait running along a path, standing off the surface along 'outward'.</summary>
        private static void BoatV2Braid(B b, List<Vector3> path, List<Vector3> outward, List<float> baseOff, float amp, float period, float r, Color c, int strands)
        {
            int n = path.Count;
            if (n < 3) return;
            var arc = BoatV2Arc(path);
            for (int k = 0; k < strands; k++)
            {
                float ph = k * Mathf.PI * 2f / strands;
                var pts = new List<Vector3>(n);
                for (int i = 0; i < n; i++)
                {
                    Vector3 T = path[Mathf.Min(i + 1, n - 1)] - path[Mathf.Max(i - 1, 0)];
                    Vector3 o = BoatV2Safe(outward[i]);
                    Vector3 mm = Vector3.Cross(o, T);
                    mm = mm.sqrMagnitude < 1e-12f ? BoatV2Perp(o) : mm.normalized;
                    float w = arc[i] / period * Mathf.PI * 2f + ph;
                    pts.Add(path[i] + o * (baseOff[i] + r * 0.7f * Mathf.Cos(w)) + mm * (amp * Mathf.Sin(w)));
                }
                BoatV2Tube(b, pts, r, r, 5, c, c, true);
            }
        }

        private static List<Vector3> BoatV2Curve(IList<Vector3> c, int per)
        {
            var o = new List<Vector3>();
            int n = c.Count;
            if (n == 0) return o;
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = c[Mathf.Max(i - 1, 0)], p1 = c[i], p2 = c[i + 1], p3 = c[Mathf.Min(i + 2, n - 1)];
                for (int s = 0; s < per; s++)
                {
                    float t = s / (float)per, t2 = t * t, t3 = t2 * t;
                    o.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            o.Add(c[n - 1]);
            return o;
        }

        /// <summary>Evenly spaced points along a polyline (keeps both ends).</summary>
        private static List<Vector3> BoatV2Resample(List<Vector3> p, float step)
        {
            var o = new List<Vector3>();
            if (p.Count == 0) return o;
            o.Add(p[0]);
            float carry = 0f;
            for (int i = 0; i < p.Count - 1; i++)
            {
                Vector3 a = p[i], b = p[i + 1];
                float len = Vector3.Distance(a, b);
                if (len < 1e-6f) continue;
                float d = step - carry;
                while (d <= len) { o.Add(Vector3.Lerp(a, b, d / len)); d += step; }
                carry = len - (d - step);
            }
            Vector3 end = p[p.Count - 1];
            if ((o[o.Count - 1] - end).magnitude < step * 0.3f && o.Count > 1) o[o.Count - 1] = end;
            else o.Add(end);
            return o;
        }
    }
}
