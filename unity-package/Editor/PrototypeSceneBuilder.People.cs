using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;

namespace GodsRhythm.EditorTools
{
    // Villagers and dialogue: the dialogue box and context prompt systems, and three villagers in and
    // around the village (old Teodor the fisherman, Pip the kid, Marigold the baker), sculpted with the
    // character kit in PrototypeSceneBuilder.Characters.cs to match Asa: smooth bodies, conformed faces
    // with blinking lids, brows and a mouth that flaps while their words type out (see Villager).
    // The costumes follow the creator's turnarounds in docs/concept-art/characters (pip_*, marigold_*,
    // teodor_*); patterned cloth (Teodor's wave-motif shawl, Marigold's embroidered hem, the flour-dusted
    // apron, Pip's burlap vest, the wicker creel) is painted with vertex colours on vertex-colour toon materials.
    public static partial class PrototypeSceneBuilder
    {
        static partial void BuildPeople(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            if (systems.GetComponent<DialogueBox>() == null) systems.AddComponent<DialogueBox>();
            if (systems.GetComponent<ContextPrompt>() == null) systems.AddComponent<ContextPrompt>();

            var parent = new GameObject("Villagers").transform;

            // All three stand on village paths (trees and rocks keep off the paths): the baker between the
            // west cottages, the kid just up the hill path from where Asa wakes, the fisherman on the
            // east path that leads towards the shore and the boat.
            Vector3 square = Ground(gen, island, new Vector3(-1f, 0f, -28f));
            Vector3 spawn = Ground(gen, island, new Vector3(0f, 0f, -24f));

            Vector3 bakerAt = Ground(gen, island, new Vector3(-6.5f, 0f, -27.2f));
            BuildBaker(parent, bakerAt, PeopleYaw(bakerAt, square), m);

            Vector3 kidAt = Ground(gen, island, new Vector3(0.7f, 0f, -20.6f));
            BuildKid(parent, kidAt, PeopleYaw(kidAt, spawn), m);

            Vector3 fisherAt = Ground(gen, island, new Vector3(6.6f, 0f, -22.6f));
            BuildFisherman(parent, fisherAt, PeopleYaw(fisherAt, spawn), m);
        }

        // Per-villager switches: true = the stylised model built from the concept pictures (AsaRealisticTrial.BuildVillagerBody),
        // false = the sculpted cartoon villager.
        private static readonly bool UseStylisedPip = true, UseStylisedMarigold = true, UseStylisedTeodor = true;

        private static float PeopleYaw(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 0.001f ? Quaternion.LookRotation(d).eulerAngles.y : 0f;
        }

        // ------------------------------------------------------------------ shared pieces

        /// <summary>Root with collider, kinematic body and Villager; returns the animated Body child.</summary>
        private static Villager PeopleRoot(Transform parent, string name, Vector3 pos, float yaw, float height, float radius, out Transform body)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var col = go.AddComponent<CapsuleCollider>();
            col.height = height;
            col.radius = radius;
            col.center = new Vector3(0f, height * 0.5f, 0f);
            var rb = go.AddComponent<Rigidbody>(); // kinematic, so moving the collider around is cheap
            rb.isKinematic = true;
            rb.useGravity = false;
            body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            return go.AddComponent<Villager>();
        }

        /// <summary>A "Head" pivot on the body with the sculpted face, ears and nose, wired into the Villager
        /// (eyes, lids, brows, closed / talking mouths, nodding head).</summary>
        private static Transform PeopleHead(Transform body, Vector3 at, CharHead hs, CharFaceStyle st, Material skin, Villager v,
            string closedShape, Vector3 noseSize, Vector2 noseAt, Material noseMat, Vector3 earSize)
        {
            var head = new GameObject("Head").transform;
            head.SetParent(body, false);
            head.localPosition = at;
            CharObj("Face", head, CharSurface((u, w) => hs.Surface(CharSphereDir(u, w)), (u, w) => hs.C, 48, 36), skin, Vector3.zero, Quaternion.identity);
            Vector3 nd = hs.FaceDir(noseAt.x, noseAt.y);
            CharObj("Nose", head, CharEllipsoid(noseSize, 18, 12), noseMat != null ? noseMat : skin,
                hs.OnDir(nd, noseSize.z * 0.3f), Quaternion.LookRotation(hs.Normal(nd), Vector3.up));
            foreach (float sx in new[] { -1f, 1f })
            {
                float ey = earSize.y;
                CharObj(sx < 0f ? "EarL" : "EarR", head, CharEllipsoid(earSize, 18, 12, 1f, p => new Vector3(p.x, p.y, p.z - 0.008f * (p.y / ey) * (p.y / ey))),
                    skin, hs.OnDir(new Vector3(sx, -0.05f, 0.05f), -0.006f), Quaternion.Euler(0f, -sx * 12f, -sx * 8f));
            }

            var face = CharBuildFace(head, hs, st, new[] { new[] { "MouthClosed", closedShape }, new[] { "MouthOpen", "Talk" } });
            face.Mouths["MouthOpen"].SetActive(false);
            v.head = head;
            v.eyes = new[] { face.Whites[0], face.Whites[1] };
            v.lids = new[] { face.Lids[0], face.Lids[1] };
            v.brows = new[] { face.Brows[0], face.Brows[1] };
            v.lidDrop = face.LidDrop;
            v.lidForward = face.LidForward;
            v.mouthClosed = face.Mouths["MouthClosed"];
            v.mouthOpen = face.Mouths["MouthOpen"];
            return head;
        }

        private static void PeopleBlush(Transform head, CharHead hs, Material blush, float x, float y, Vector2 r)
        {
            foreach (float sx in new[] { -1f, 1f })
                CharObj(sx < 0f ? "CheekL" : "CheekR", head, CharFaceDecal(hs, new Vector2(sx * x, y), r, 0.0012f, 0.0016f), blush, Vector3.zero, Quaternion.identity, false);
        }

        /// <summary>(radiusX, radiusZ) of a lathe profile at height y, scanning down from the top (for laying panels on it).</summary>
        private static Vector2 PeopleProfileAt(Vector3[] keys, float y)
        {
            const int steps = 400;
            Vector3 prev = CharSpline(keys, 1f);
            for (int i = steps - 1; i >= 0; i--)
            {
                Vector3 k = CharSpline(keys, i / (float)steps);
                if (k.x <= y && prev.x > k.x)
                {
                    float t = Mathf.InverseLerp(k.x, prev.x, y);
                    return new Vector2(Mathf.Lerp(k.y, prev.y, t), Mathf.Lerp(k.z, prev.z, t));
                }
                prev = k;
            }
            return new Vector2(prev.y, prev.z);
        }

        private static CharFaceStyle PeopleStyle(Mats m, Material iris, Material brow)
        {
            return new CharFaceStyle
            {
                White = m.EyeWhite, Iris = iris, Pupil = m.Eye, Shine = CharShineMat(),
                Lash = CharLashMat("VillagerLash", new Color(0.18f, 0.1f, 0.08f)), Brow = brow, Mouth = CharMouthMat(),
            };
        }

        // ------------------------------------------------------------------ concept-sheet costume helpers (PeopleV*)

        /// <summary>Deterministic 0..1 hash (so every rebuild sculpts the same hair and fringes).</summary>
        private static float PeopleVRand(int i, int salt)
        {
            float s = Mathf.Sin(i * 12.9898f + salt * 78.233f + 0.5f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        /// <summary>Smooth noise that wraps round an angle (no seam on a lathe).</summary>
        private static float PeopleVNoise(float th, float y, float fTh, float fY, float seed)
        {
            return Mathf.PerlinNoise(seed + Mathf.Cos(th) * fTh + y * fY, seed * 1.37f + 11.3f + Mathf.Sin(th) * fTh + y * fY * 0.61f);
        }

        /// <summary>A copy of the mesh with every vertex tinted (alpha 0: no wind sway), for vertex-colour materials.</summary>
        private static B PeopleVTint(B b, Color c)
        {
            var o = new B();
            o.Append(b, Matrix4x4.identity, new Color(c.r, c.g, c.b, 0f));
            return o;
        }

        /// <summary>CharLathe with an optional vertex colour from (angle, key height).</summary>
        private static B PeopleVLathe(Vector3[] keys, int nu, int nv, System.Func<float, float, float> radial, System.Func<float, float, float> lift,
            System.Func<float, float, Color> col)
        {
            System.Func<float, float, Vector3> P = (uu, vv) =>
            {
                Vector3 k = CharSpline(keys, vv);
                float th = uu * Mathf.PI * 2f;
                float rm = radial != null ? radial(th, k.x) : 1f;
                float ly = k.x + (lift != null ? lift(th, k.x) : 0f);
                return new Vector3(Mathf.Cos(th) * k.y * rm, ly, Mathf.Sin(th) * k.z * rm);
            };
            System.Func<float, float, Color> c2 = null;
            if (col != null)
                c2 = (uu, vv) =>
                {
                    Color cc = col(uu * Mathf.PI * 2f, CharSpline(keys, Mathf.Clamp01(vv)).x);
                    cc.a = 0f;
                    return cc;
                };
            return CharSurface(P, (uu, vv) => new Vector3(0f, CharSpline(keys, Mathf.Clamp01(vv)).x, 0f), nu, nv, c2);
        }

        /// <summary>A fast (radiusX, radiusZ)-at-height lookup for a lathe profile (same answer as PeopleProfileAt).</summary>
        private static System.Func<float, Vector2> PeopleVProfile(Vector3[] keys)
        {
            const int n = 256;
            var ks = new Vector3[n + 1];
            for (int i = 0; i <= n; i++) ks[i] = CharSpline(keys, i / (float)n);
            return yy =>
            {
                Vector3 prev = ks[n];
                for (int i = n - 1; i >= 0; i--)
                {
                    Vector3 k = ks[i];
                    if (k.x <= yy && prev.x > k.x)
                    {
                        float t = Mathf.InverseLerp(k.x, prev.x, yy);
                        return new Vector2(Mathf.Lerp(k.y, prev.y, t), Mathf.Lerp(k.z, prev.z, t));
                    }
                    prev = k;
                }
                return new Vector2(prev.y, prev.z);
            };
        }

        /// <summary>Hem point of a lathe at its key (y, rx, rz), with the same radial / lift functions.</summary>
        private static Vector3 PeopleVHemPoint(Vector3 key, float th, System.Func<float, float, float> radial, System.Func<float, float, float> lift)
        {
            float rm = radial != null ? radial(th, key.x) : 1f;
            float ly = lift != null ? lift(th, key.x) : 0f;
            return new Vector3(Mathf.Cos(th) * key.y * rm, key.x + ly, Mathf.Sin(th) * key.z * rm);
        }

        /// <summary>Outward normal of a surface map, flipped away from the body's vertical axis.</summary>
        private static System.Func<float, float, Vector3> PeopleVNormalOf(System.Func<float, float, Vector3> mapP)
        {
            return (aa, yy) =>
            {
                Vector3 n = CharMapNormal(mapP, aa, yy);
                Vector3 p = mapP(aa, yy);
                var radial = new Vector3(p.x, 0f, p.z);
                if (Vector3.Dot(n, radial) < 0f) n = -n;
                if (n.sqrMagnitude < 1e-8f) n = radial.sqrMagnitude > 1e-8f ? radial.normalized : Vector3.forward;
                return n;
            };
        }

        /// <summary>Any unit vector perpendicular to d.</summary>
        private static Vector3 PeopleVPerp(Vector3 d)
        {
            d = d.sqrMagnitude > 1e-10f ? d.normalized : Vector3.up;
            return Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        }

        /// <summary>A twisted rope ring (beads along it read as the twist).</summary>
        private static B PeopleVRope(Vector3 c, Vector3 axis, float rx, float rz, float r, int twists)
        {
            int n = Mathf.Max(16, twists * 2);
            float half = twists * 0.5f;
            return CharRing(c, axis, rx, rz, r, r, n, null, th => 0.8f + 0.35f * Mathf.Abs(Mathf.Sin(th * half)));
        }

        /// <summary>A twisted rope along a path.</summary>
        private static B PeopleVRopePath(Vector3[] pts, float r)
        {
            float len = 0f;
            for (int i = 1; i < pts.Length; i++) len += Vector3.Distance(pts[i - 1], pts[i]);
            len = Mathf.Max(len, 0.001f);
            float beads = Mathf.Max(2f, len / (r * 2.2f));
            int nv = Mathf.Clamp(Mathf.CeilToInt(beads * 4f), 12, 400);
            float cap = Mathf.Clamp(r * 1.5f / len, 0.01f, 0.2f);
            System.Func<float, float> w = vv => r * (0.82f + 0.3f * Mathf.Abs(Mathf.Sin(vv * beads * Mathf.PI))) * CharCap(vv, cap);
            return CharTube(pts, CharFill(PeopleVPerp(pts[pts.Length - 1] - pts[0]), pts.Length), w, w, nv, 8);
        }

        /// <summary>Frayed threads hanging from a hem (hem(angle) gives the hem point).</summary>
        private static B PeopleVFringe(System.Func<float, Vector3> hem, int n, float len, float r, int salt)
        {
            var b = new B();
            for (int i = 0; i < n; i++)
            {
                float th = (i + 0.6f * PeopleVRand(i, salt)) / n * Mathf.PI * 2f;
                Vector3 p = hem(th);
                var o = new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th));
                float l = len * (0.45f + 0.9f * PeopleVRand(i, salt + 1));
                Vector3 sway = new Vector3(PeopleVRand(i, salt + 2) - 0.5f, 0f, PeopleVRand(i, salt + 3) - 0.5f) * (l * 0.35f);
                var pts = new[]
                {
                    p + Vector3.up * 0.006f - o * 0.002f,
                    p + Vector3.down * (l * 0.5f) + o * 0.004f + sway * 0.4f,
                    p + Vector3.down * l + o * 0.006f + sway,
                };
                b.Append(CharLimb(pts, r, r * 0.45f, PeopleVPerp(pts[2] - pts[0]), 0.2f, -1f, 6, 5), Matrix4x4.identity, Color.white);
            }
            return b;
        }

        /// <summary>A loose diamond-mesh net of thin cords over a map (a, b in 0..1) -> point.</summary>
        private static B PeopleVNet(System.Func<float, float, Vector3> map, int nx, int ny, float r)
        {
            var b = new B();
            for (int fam = 0; fam < 2; fam++)
                for (int i = -ny; i <= nx; i++)
                {
                    var pts = new List<Vector3>();
                    for (int k = 0; k <= ny; k++)
                    {
                        int ia = fam == 0 ? i + k : i + ny - k;
                        if (ia < 0 || ia > nx) continue;
                        pts.Add(map(ia / (float)nx, k / (float)ny));
                    }
                    if (pts.Count < 2) continue;
                    b.Append(CharLimb(pts.ToArray(), r, r, PeopleVPerp(pts[pts.Count - 1] - pts[0]), 0.05f, -1f, pts.Count * 3, 5), Matrix4x4.identity, Color.white);
                }
            return b;
        }

        /// <summary>CharPanel coloured by the panel's own 2D coordinates.</summary>
        private static B PeopleVPanel(System.Func<float, float, Vector3> mapP, System.Func<float, float, Vector3> mapN, Vector2 c,
            System.Func<float, Vector2> outline, float thick, float off, int nu, int nv, System.Func<float, float, Color> colXY)
        {
            System.Func<float, float, Color> col = null;
            if (colXY != null)
                col = (uu, vv) =>
                {
                    Vector2 q = c + outline(uu * Mathf.PI * 2f) * Mathf.Sin(Mathf.Clamp01(vv) * Mathf.PI);
                    Color cc = colXY(q.x, q.y);
                    cc.a = 0f;
                    return cc;
                };
            return CharPanel(mapP, mapN, c, outline, thick, off, nu, nv, col);
        }

        /// <summary>A bare foot on a sole with straps over the toes and instep, round the ankle (leather or rope).</summary>
        private static void PeopleVSandal(Transform body, string side, float x, float z, Vector3 foot, Material skin, Material sole, Material strap, bool rope, float ankleR)
        {
            float soleH = rope ? 0.013f : 0.011f;
            float fy = soleH * 2f + foot.y * 0.55f;
            float lo = -foot.y * 0.55f;
            System.Func<Vector3, Vector3> flat = p => { if (p.y < lo) p.y = Mathf.Lerp(p.y, lo, 0.8f); return p; };
            CharObj("Foot" + side, body, CharEllipsoid(foot, 22, 14, 0.85f, flat), skin, new Vector3(x, fy, z), Quaternion.identity);
            CharObj("Sole" + side, body, CharEllipsoid(new Vector3(foot.x * 1.18f, soleH, foot.z * 1.12f), 24, 8, 0.55f), sole, new Vector3(x, soleH, z), Quaternion.identity);
            var straps = new B();
            System.Action<Vector3, Vector3, float, float> ring = (c, axis, rx, rz) =>
                straps.Append(rope ? PeopleVRope(c, axis, rx, rz, 0.0065f, 16) : CharRing(c, axis, rx, rz, 0.012f, 0.0035f, 24), Matrix4x4.identity, Color.white);
            ring(new Vector3(x, fy - 0.002f, z + foot.z * 0.45f), new Vector3(0f, 0.3f, 1f), foot.x * 0.88f + 0.004f, foot.y * 0.75f + 0.006f);
            ring(new Vector3(x, fy, z + foot.z * 0.05f), new Vector3(0f, 0.55f, 1f), foot.x + 0.004f, foot.y + 0.006f);
            float ankleY = fy + foot.y * 0.9f + 0.012f;
            ring(new Vector3(x, ankleY, z - foot.z * 0.45f), Vector3.up, ankleR + 0.008f, ankleR + 0.008f);
            if (rope) ring(new Vector3(x, ankleY + 0.02f, z - foot.z * 0.45f), Vector3.up, ankleR + 0.007f, ankleR + 0.007f);
            CharObj("Straps" + side, body, straps, strap, Vector3.zero, Quaternion.identity);
        }

        /// <summary>
        /// A cloth hood over a sculpted head: a thick shell (outer surface out to the rim, rounded over and back
        /// in as the lining) whose face opening follows a hairline-style height per angle, with a ragged edge
        /// and a peak drooping at the back. col gets (angle, v): v below 0.5 is the outside, above it the lining.
        /// </summary>
        private static B PeopleVHood(CharHead hs, float front, float side, float back, float inner, float outer, float peak, System.Func<float, float, Color> col)
        {
            Vector3 pk = new Vector3(0f, 0.45f, -0.89f).normalized;
            System.Func<float, float, Vector3> P = (uu, vv) =>
            {
                float th = uu * Mathf.PI * 2f, s = Mathf.Sin(th);
                float h = side + (front - side) * Mathf.Pow(Mathf.Max(0f, s), 1.3f) + (back - side) * Mathf.Pow(Mathf.Max(0f, -s), 0.9f);
                h += 0.03f * Mathf.Sin(th * 9f + 0.7f) + 0.018f * Mathf.Sin(th * 17f);
                float phEnd = Mathf.Acos(Mathf.Clamp(-h, -1f, 1f));
                float w = Mathf.Clamp01(vv);
                float e = 2f * w - 1f;
                float t = 1f - e * e;
                float ph = Mathf.Lerp(Mathf.PI, phEnd, t);
                float sp = Mathf.Sin(ph);
                var dir = new Vector3(sp * Mathf.Cos(th), -Mathf.Cos(ph), sp * s);
                float k = Mathf.Clamp01((w - 0.5f) / 0.3f + 0.5f);
                float off = Mathf.Lerp(outer, inner, 0.5f - 0.5f * Mathf.Cos(k * Mathf.PI));
                float pd = Mathf.Max(0f, Vector3.Dot(dir, pk));
                off += peak * pd * pd * pd * (1f - 0.6f * k);
                return hs.Surface(dir) + hs.Normal(dir) * off;
            };
            System.Func<float, float, Color> c2 = null;
            if (col != null)
                c2 = (uu, vv) =>
                {
                    Color cc = col(uu * Mathf.PI * 2f, Mathf.Clamp01(vv));
                    cc.a = 0f;
                    return cc;
                };
            return CharSurface(P, (uu, vv) => hs.C, 72, 64, c2);
        }

        /// <summary>A little daisy (petals round a centre) facing along n, appended in vertex colours.</summary>
        private static void PeopleVFlower(B b, Vector3 c, Vector3 n, float r, Color petal, Color centre, int petals)
        {
            n = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.forward;
            Quaternion q = Quaternion.LookRotation(n, Mathf.Abs(n.y) < 0.95f ? Vector3.up : Vector3.forward);
            var leaf = CharEllipsoid(new Vector3(r * 0.32f, r * 0.62f, r * 0.12f), 10, 6);
            for (int k = 0; k < petals; k++)
            {
                Quaternion pr = q * Quaternion.Euler(0f, 0f, k * 360f / petals);
                b.Append(leaf, Matrix4x4.TRS(c + pr * new Vector3(0f, r * 0.55f, 0f), pr * Quaternion.Euler(-12f, 0f, 0f), Vector3.one), new Color(petal.r, petal.g, petal.b, 0f));
            }
            b.Append(CharEllipsoid(new Vector3(r * 0.3f, r * 0.3f, r * 0.2f), 10, 6), Matrix4x4.TRS(c + n * (r * 0.08f), q, Vector3.one), new Color(centre.r, centre.g, centre.b, 0f));
        }

        // ------------------------------------------------------------------ Teodor, the old fisherman

        // teodor_*.png: old, stooped and white-bearded, wild grey hair under a ragged blue hood and shawl with
        // tan wave motifs and frayed fringes, layered linen and brown cloth over baggy trousers, rope belts with
        // cork floats, a wicker creel with netting on his back, rope sandals, and a bent driftwood rod used as a
        // staff, bound with rope, a glass float and a hook hanging from its crook.
        private static void BuildFisherman(Transform parent, Vector3 pos, float yaw, Mats m)
        {
            var v = PeopleRoot(parent, "Villager - Teodor (fisherman)", pos, yaw, 1.6f, 0.38f, out var body);
            var linen = Mats.Toon("VillagerTeoLinen", new Color(0.84f, 0.77f, 0.63f)); Mats.Paint(linen, 0.14f, 2.5f);
            var linenFray = Mats.Toon("VillagerTeoLinenFray", new Color(0.80f, 0.72f, 0.58f), outline: false);
            var cloth = Mats.Toon("VillagerTeoBrown", new Color(0.46f, 0.32f, 0.20f)); Mats.Paint(cloth, 0.16f, 2.2f);
            var clothFray = Mats.Toon("VillagerTeoBrownFray", new Color(0.42f, 0.29f, 0.18f), outline: false);
            var trousers = Mats.Toon("VillagerTeoTrousers", new Color(0.50f, 0.36f, 0.23f)); Mats.Paint(trousers, 0.16f, 2.4f);
            var shawl = Mats.Toon("VillagerTeoShawl", Color.white, vertexColor: true); Mats.Paint(shawl, 0.12f, 3f);
            var shawlFray = Mats.Toon("VillagerTeoShawlFray", new Color(0.27f, 0.33f, 0.50f), outline: false);
            var rope = Mats.Toon("VillagerTeoRope", new Color(0.74f, 0.61f, 0.40f)); Mats.Paint(rope, 0.12f, 4f);
            var cork = Mats.Toon("VillagerCork", new Color(0.82f, 0.66f, 0.45f)); Mats.Paint(cork, 0.2f, 6f);
            var wicker = Mats.Toon("VillagerTeoWicker", Color.white, vertexColor: true);
            var netMat = Mats.Toon("VillagerTeoNet", new Color(0.74f, 0.70f, 0.56f), outline: false);
            var drift = Mats.Toon("VillagerTeoDriftwood", new Color(0.60f, 0.48f, 0.36f)); Mats.Paint(drift, 0.18f, 3f);
            var glass = Mats.Toon("VillagerTeoGlass", new Color(0.42f, 0.70f, 0.68f));
            Mats.SetColor(glass, "_SpecColor", Color.white); Mats.SetFloat(glass, "_SpecSize", 0.07f); Mats.SetFloat(glass, "_RimStrength", 0.6f);
            var hookMat = Mats.Toon("VillagerTeoHook", new Color(0.30f, 0.30f, 0.33f));
            var beard = Mats.Toon("VillagerTeoBeard", new Color(0.91f, 0.90f, 0.86f));
            var greyHair = Mats.Toon("VillagerTeoHair", new Color(0.76f, 0.75f, 0.72f));
            var weathered = Mats.Toon("VillagerSkinWeathered", new Color(0.90f, 0.68f, 0.54f));
            var nose = Mats.Toon("VillagerNoseRuddy", new Color(0.94f, 0.58f, 0.50f));
            var blush = Mats.Toon("VillagerBlush", new Color(1f, 0.6f, 0.6f), outline: false);

            Color indigo = new Color(0.22f, 0.29f, 0.46f), indigoDark = new Color(0.14f, 0.19f, 0.32f);
            Color tan = new Color(0.80f, 0.67f, 0.45f), moss = new Color(0.47f, 0.47f, 0.27f);

            // A stoop: the whole body leans forward (the Villager keeps it while animating).
            body.localRotation = Quaternion.Euler(8f, 0f, 0f);

            // Bare shins under baggy, gathered trousers tied with rope; rope sandals.
            var ties = new B();
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                float lx = sx * 0.12f;
                CharObj("Leg" + side, body, CharLimb(new[] { new Vector3(lx, 0.36f, 0f), new Vector3(lx, 0.2f, 0.01f), new Vector3(lx, 0.07f, 0f) }, 0.05f, 0.04f, Vector3.forward, 0.15f),
                    weathered, Vector3.zero, Quaternion.identity);
                CharObj("Trouser" + side, body, CharLimb(new[] { new Vector3(lx * 0.75f, 0.64f, 0f), new Vector3(lx * 1.08f, 0.47f, 0.02f), new Vector3(lx, 0.31f, 0.01f) },
                    0.11f, 0.075f, Vector3.forward, 0.12f, 0.125f), trousers, Vector3.zero, Quaternion.identity);
                CharObj("TrouserCuff" + side, body, CharRing(new Vector3(lx, 0.305f, 0.01f), Vector3.up, 0.072f, 0.072f, 0.03f, 0.02f, 24, ct => 0.008f * Mathf.Sin(ct * 5f + sx)),
                    trousers, Vector3.zero, Quaternion.identity);
                ties.Append(PeopleVRope(new Vector3(lx, 0.33f, 0.01f), Vector3.up, 0.08f, 0.08f, 0.006f, 18), Matrix4x4.identity, Color.white);
                PeopleVSandal(body, side, lx, 0.035f, new Vector3(0.05f, 0.03f, 0.088f), weathered, rope, rope, true, 0.04f);
            }
            CharObj("LegTies", body, ties, rope, Vector3.zero, Quaternion.identity);

            // Layers: a long linen shirt, a ragged brown overskirt, then a blue tabard with tan wave bands.
            Vector3[] linenKeys =
            {
                new Vector3(0.42f, 0f, 0f), new Vector3(0.425f, 0.27f, 0.235f), new Vector3(0.47f, 0.28f, 0.24f), new Vector3(0.56f, 0.28f, 0.24f),
                new Vector3(0.66f, 0.29f, 0.245f), new Vector3(0.78f, 0.30f, 0.25f), new Vector3(0.88f, 0.285f, 0.235f), new Vector3(0.96f, 0.22f, 0.18f),
                new Vector3(1.01f, 0.13f, 0.11f), new Vector3(1.04f, 0.07f, 0.07f), new Vector3(1.05f, 0f, 0f),
            };
            System.Func<float, float, float> linenFolds = (th, yy) => 1f + 0.04f * CharSmooth(0.55f, 0.43f, yy) * Mathf.Sin(th * 8f + 0.4f);
            System.Func<float, float, float> linenHem = (th, yy) => CharSmooth(0.5f, 0.425f, yy) * (0.014f * Mathf.Sin(th * 9f) + 0.008f * Mathf.Sin(th * 21f + 0.5f));
            CharObj("Torso", body, CharLathe(linenKeys, 64, 60, linenFolds, linenHem), linen, Vector3.zero, Quaternion.identity);
            CharObj("TorsoFray", body, PeopleVFringe(th => PeopleVHemPoint(linenKeys[1], th, linenFolds, linenHem), 64, 0.03f, 0.004f, 3),
                linenFray, Vector3.zero, Quaternion.identity, false);

            Vector3[] brownKeys =
            {
                new Vector3(0.455f, 0.292f, 0.252f), new Vector3(0.47f, 0.30f, 0.26f), new Vector3(0.55f, 0.297f, 0.256f), new Vector3(0.64f, 0.302f, 0.257f),
                new Vector3(0.70f, 0.30f, 0.252f), new Vector3(0.72f, 0.26f, 0.21f), new Vector3(0.73f, 0f, 0f),
            };
            System.Func<float, float, float> brownFolds = (th, yy) => 1f + 0.035f * CharSmooth(0.56f, 0.46f, yy) * Mathf.Sin(th * 7f + 1.1f);
            System.Func<float, float, float> brownHem = (th, yy) => CharSmooth(0.53f, 0.455f, yy) *
                (-0.035f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(th * 4f + 0.6f)), 3f) + 0.01f * Mathf.Sin(th * 13f + 0.2f));
            CharObj("Overskirt", body, CharLathe(brownKeys, 64, 40, brownFolds, brownHem), cloth, Vector3.zero, Quaternion.identity);
            CharObj("OverskirtFray", body, PeopleVFringe(th => PeopleVHemPoint(brownKeys[0], th, brownFolds, brownHem), 56, 0.035f, 0.005f, 7),
                clothFray, Vector3.zero, Quaternion.identity, false);

            Vector3[] tabKeys =
            {
                new Vector3(0.48f, 0.312f, 0.272f), new Vector3(0.495f, 0.32f, 0.28f), new Vector3(0.52f, 0.32f, 0.28f), new Vector3(0.56f, 0.318f, 0.277f),
                new Vector3(0.60f, 0.316f, 0.273f), new Vector3(0.64f, 0.316f, 0.272f), new Vector3(0.68f, 0.312f, 0.267f), new Vector3(0.715f, 0.30f, 0.25f),
                new Vector3(0.735f, 0.255f, 0.205f), new Vector3(0.745f, 0f, 0f),
            };
            System.Func<float, float, float> tabFolds = (th, yy) => 1f + 0.03f * CharSmooth(0.56f, 0.48f, yy) * Mathf.Sin(th * 6f + 2f);
            System.Func<float, float, float> tabHem = (th, yy) => CharSmooth(0.56f, 0.48f, yy) * (0.012f * Mathf.Sin(th * 11f + 0.3f) + 0.007f * Mathf.Sin(th * 23f));
            System.Func<float, float, Color> tabCol = (th, yy) =>
            {
                Color c0 = Color.Lerp(indigoDark, indigo, 0.3f + 0.7f * PeopleVNoise(th, yy, 1.6f, 9f, 3f));
                if (Mathf.Abs(yy - 0.497f) < 0.005f) return tan;
                if (Mathf.Abs(yy - (0.52f + 0.008f * Mathf.Sin(th * 16f))) < 0.0065f) return tan;
                // The big wave across the front.
                float df = Mathf.DeltaAngle(th * Mathf.Rad2Deg, 90f) * Mathf.Deg2Rad;
                if (Mathf.Abs(df) < 0.55f && Mathf.Abs(yy - (0.585f + 0.022f * Mathf.Sin(df * 9f))) < 0.008f) return tan;
                return c0;
            };
            CharObj("Tabard", body, PeopleVLathe(tabKeys, 160, 56, tabFolds, tabHem, tabCol), shawl, Vector3.zero, Quaternion.identity);
            CharObj("TabardFray", body, PeopleVFringe(th => PeopleVHemPoint(tabKeys[0], th, tabFolds, tabHem), 80, 0.035f, 0.0045f, 11),
                shawlFray, Vector3.zero, Quaternion.identity, false);

            // Two rope belts, knotted at his right hip, with cork floats hanging off them.
            {
                var belts = new B();
                foreach (var b in new[] { new Vector2(0.645f, 3f), new Vector2(0.685f, -4f) })
                {
                    Vector2 tr = PeopleProfileAt(tabKeys, b.x);
                    belts.Append(PeopleVRope(new Vector3(0f, b.x, 0f), Quaternion.Euler(0f, 0f, b.y) * Vector3.up, tr.x + 0.012f, tr.y + 0.012f, 0.011f, 48), Matrix4x4.identity, Color.white);
                }
                float thK = Mathf.PI * 0.5f - 0.55f;
                Vector2 kr = PeopleProfileAt(tabKeys, 0.665f);
                var knot = new Vector3(Mathf.Cos(thK) * (kr.x + 0.025f), 0.665f, Mathf.Sin(thK) * (kr.y + 0.025f));
                for (int i = 0; i < 3; i++)
                    belts.Append(CharEllipsoid(new Vector3(0.026f, 0.022f, 0.02f), 14, 10, 1f, p => p * (1f + 0.15f * Mathf.Sin(p.x * 160f) * Mathf.Sin(p.y * 140f))),
                        Matrix4x4.Translate(knot + new Vector3((i - 1) * 0.018f, (i % 2) * 0.012f, 0.004f)), Color.white);
                var drop1 = knot + new Vector3(0.01f, -0.15f, 0.05f);
                var drop2 = knot + new Vector3(0.035f, -0.21f, 0.03f);
                belts.Append(PeopleVRopePath(new[] { knot, knot + new Vector3(0.006f, -0.07f, 0.035f), drop1 }, 0.007f), Matrix4x4.identity, Color.white);
                belts.Append(PeopleVRopePath(new[] { knot, knot + new Vector3(0.02f, -0.1f, 0.025f), drop2 }, 0.007f), Matrix4x4.identity, Color.white);
                CharObj("RopeBelts", body, belts, rope, Vector3.zero, Quaternion.identity);
                Vector3[] corkKeys = { new Vector3(-0.026f, 0f, 0f), new Vector3(-0.025f, 0.026f, 0.026f), new Vector3(0.024f, 0.029f, 0.029f), new Vector3(0.026f, 0f, 0f) };
                var corks = new B();
                corks.Append(CharLathe(corkKeys, 20, 12), Matrix4x4.TRS(drop1 + Vector3.down * 0.024f, Quaternion.Euler(0f, 0f, 8f), Vector3.one), Color.white);
                corks.Append(CharLathe(corkKeys, 20, 12), Matrix4x4.TRS(drop2 + Vector3.down * 0.024f, Quaternion.Euler(6f, 0f, -10f), Vector3.one), Color.white);
                CharObj("Corks", body, corks, cork, Vector3.zero, Quaternion.identity);
            }

            // The ragged blue shawl over his shoulders and arms: shorter at the front (with an opening where his
            // left forearm comes out to hold the rod), long at the sides, tan wave bands, moss stains, fringe.
            Vector3[] shawlKeys =
            {
                new Vector3(0.66f, 0.43f, 0.38f), new Vector3(0.615f, 0.495f, 0.445f), new Vector3(0.60f, 0.515f, 0.465f), new Vector3(0.615f, 0.52f, 0.47f),
                new Vector3(0.64f, 0.515f, 0.465f), new Vector3(0.665f, 0.51f, 0.46f), new Vector3(0.69f, 0.505f, 0.455f), new Vector3(0.72f, 0.495f, 0.445f),
                new Vector3(0.80f, 0.465f, 0.415f), new Vector3(0.88f, 0.42f, 0.37f), new Vector3(0.94f, 0.36f, 0.31f), new Vector3(0.99f, 0.28f, 0.24f),
                new Vector3(1.03f, 0.19f, 0.17f), new Vector3(1.065f, 0.12f, 0.115f), new Vector3(1.08f, 0f, 0f),
            };
            var shawlProf = PeopleVProfile(shawlKeys);
            System.Func<float, float, float> shawlRad = (th, yy) => 1.04f * (1f - 0.32f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(th)), 2f) * CharSmooth(0.7f, 0.95f, yy));
            System.Func<float, float, float> shawlLift = (th, yy) =>
            {
                float w = CharSmooth(0.95f, 0.6f, yy);
                float fr = Mathf.Max(0f, Mathf.Sin(th));
                float sides = Mathf.Pow(Mathf.Abs(Mathf.Cos(th)), 6f);
                float dl = th - 2.5f;
                return w * (0.15f * fr * fr - 0.07f * sides + 0.11f * Mathf.Exp(-dl * dl / 0.2f) + 0.012f * Mathf.Sin(th * 17f) + 0.008f * Mathf.Sin(th * 29f + 2f));
            };
            System.Func<float, float, Color> shawlCol = (th, yy) =>
            {
                Color c0 = Color.Lerp(indigoDark, indigo, 0.25f + 0.75f * PeopleVNoise(th, yy, 1.8f, 10f, 7f));
                if (Mathf.Abs(yy - 0.638f) < 0.0045f || Mathf.Abs(yy - 0.70f) < 0.0045f) return tan;
                if (Mathf.Abs(yy - (0.668f + 0.011f * Mathf.Sin(th * 18f))) < 0.006f) return tan;
                if (Mathf.Abs(yy - 0.905f) < 0.005f || Mathf.Abs(yy - 0.965f) < 0.005f) return tan;
                if (Mathf.Abs(yy - (0.935f + 0.012f * Mathf.Sin(th * 14f + 1f))) < 0.008f) return tan;
                float mo = PeopleVNoise(th, yy, 2.6f, 7f, 19f);
                if (yy < 0.75f && mo > 0.6f) c0 = Color.Lerp(c0, moss, 0.75f * CharSmooth(0.6f, 0.68f, mo));
                return c0;
            };
            CharObj("Shawl", body, PeopleVLathe(shawlKeys, 160, 84, shawlRad, shawlLift, shawlCol), shawl, Vector3.zero, Quaternion.identity);
            CharObj("ShawlFray", body, PeopleVFringe(th => PeopleVHemPoint(shawlKeys[2], th, shawlRad, shawlLift), 120, 0.05f, 0.0055f, 17),
                shawlFray, Vector3.zero, Quaternion.identity, false);
            System.Func<float, float, float, Vector3> shawlAt = (th, yy, off) =>
            {
                Vector2 sr = shawlProf(yy);
                float rm = shawlRad(th, yy);
                return new Vector3(Mathf.Cos(th) * (sr.x * rm + off), yy, Mathf.Sin(th) * (sr.y * rm + off));
            };

            // Arms: rolled linen sleeves coming out from under the shawl, weathered forearms with rope bracelets.
            // The right arm hangs; the left reaches forward to hold the rod.
            {
                var bracelets = new B();
                // Right.
                CharObj("ArmR", body, CharLimb(new[] { new Vector3(0.26f, 0.94f, 0f), new Vector3(0.34f, 0.78f, 0.03f), new Vector3(0.37f, 0.62f, 0.06f) },
                    0.085f, 0.072f, Vector3.forward, 0.15f), linen, Vector3.zero, Quaternion.identity);
                CharObj("CuffR", body, CharRing(new Vector3(0.372f, 0.612f, 0.063f), new Vector3(0.03f, -0.16f, 0.03f), 0.072f, 0.072f, 0.03f, 0.02f, 20, ct => 0.006f * Mathf.Sin(ct * 4f)),
                    linen, Vector3.zero, Quaternion.identity);
                CharObj("ForearmR", body, CharLimb(new[] { new Vector3(0.37f, 0.62f, 0.06f), new Vector3(0.378f, 0.52f, 0.08f), new Vector3(0.385f, 0.45f, 0.1f) },
                    0.05f, 0.042f, Vector3.forward, 0.15f), weathered, Vector3.zero, Quaternion.identity);
                CharObj("HandR", body, CharHand(new Vector3(0.39f, 0.415f, 0.11f), -1f, 1.35f), weathered, Vector3.zero, Quaternion.identity);
                bracelets.Append(PeopleVRope(new Vector3(0.384f, 0.465f, 0.097f), new Vector3(0.007f, -0.07f, 0.02f), 0.047f, 0.047f, 0.006f, 14), Matrix4x4.identity, Color.white);
                // Left.
                CharObj("ArmL", body, CharLimb(new[] { new Vector3(-0.26f, 0.94f, 0f), new Vector3(-0.335f, 0.79f, 0.05f), new Vector3(-0.35f, 0.67f, 0.12f) },
                    0.085f, 0.072f, Vector3.forward, 0.15f), linen, Vector3.zero, Quaternion.identity);
                CharObj("CuffL", body, CharRing(new Vector3(-0.352f, 0.672f, 0.15f), new Vector3(-0.02f, 0.035f, 0.2f), 0.07f, 0.07f, 0.03f, 0.02f, 20, ct => 0.006f * Mathf.Sin(ct * 4f + 1f)),
                    linen, Vector3.zero, Quaternion.identity);
                CharObj("ForearmL", body, CharLimb(new[] { new Vector3(-0.35f, 0.67f, 0.12f), new Vector3(-0.36f, 0.685f, 0.23f), new Vector3(-0.368f, 0.703f, 0.32f) },
                    0.05f, 0.042f, Vector3.forward, 0.15f), weathered, Vector3.zero, Quaternion.identity);
                CharObj("HandL", body, CharHand(new Vector3(-0.372f, 0.71f, 0.355f), 1f, 1.35f), weathered, Vector3.zero, Quaternion.identity);
                bracelets.Append(PeopleVRope(new Vector3(-0.366f, 0.7f, 0.305f), new Vector3(-0.02f, 0.035f, 0.2f), 0.047f, 0.047f, 0.006f, 14), Matrix4x4.identity, Color.white);
                CharObj("Bracelets", body, bracelets, rope, Vector3.zero, Quaternion.identity);
            }

            // Rope knot where the shawl is tied at his right shoulder, and the creel's rope straps over both shoulders.
            Vector3 creelPos = new Vector3(0f, 0.6f, -0.62f);
            Quaternion creelRot = Quaternion.Euler(-8f, 0f, 0f);
            {
                var straps = new B();
                Vector3 sk = shawlAt(Mathf.PI * 0.5f - 0.75f, 0.95f, 0.022f);
                for (int i = 0; i < 4; i++)
                    straps.Append(CharEllipsoid(new Vector3(0.03f, 0.024f, 0.022f), 14, 10, 1f, p => p * (1f + 0.15f * Mathf.Sin(p.x * 150f) * Mathf.Sin(p.z * 130f))),
                        Matrix4x4.Translate(sk + new Vector3((i % 2 - 0.5f) * 0.03f, (i / 2 - 0.5f) * 0.028f, 0f)), Color.white);
                straps.Append(PeopleVRopePath(new[] { sk, sk + new Vector3(0.02f, -0.08f, 0.03f), sk + new Vector3(0.035f, -0.17f, 0.045f) }, 0.008f), Matrix4x4.identity, Color.white);
                float[] phis = { 1.0f, 0.55f, 0.9f, 1.57f, 2.3f, 2.7f };
                float[] ys = { 0.74f, 0.82f, 0.97f, 1.02f, 0.98f, 0.9f };
                float[] offs = { 0.03f, 0.02f, 0.016f, 0.016f, 0.016f, 0.016f };
                foreach (float sx in new[] { -1f, 1f })
                {
                    var pts = new Vector3[phis.Length + 1];
                    for (int i = 0; i < phis.Length; i++) pts[i] = shawlAt(Mathf.PI * 0.5f - sx * phis[i], ys[i], offs[i]);
                    pts[phis.Length] = creelPos + creelRot * new Vector3(sx * 0.08f, 0.3f, 0.12f);
                    straps.Append(PeopleVRopePath(pts, 0.0095f), Matrix4x4.identity, Color.white);
                }
                CharObj("CreelStraps", body, straps, rope, Vector3.zero, Quaternion.identity);
            }

            // The wicker creel on his back, a bundle of net on top and more net hanging down its side, corks on cords.
            {
                var creel = new GameObject("Creel").transform;
                creel.SetParent(body, false);
                creel.localPosition = creelPos;
                creel.localRotation = creelRot;
                Vector3[] basketKeys =
                {
                    new Vector3(0f, 0f, 0f), new Vector3(0.004f, 0.12f, 0.085f), new Vector3(0.03f, 0.14f, 0.1f), new Vector3(0.09f, 0.15f, 0.108f),
                    new Vector3(0.16f, 0.16f, 0.115f), new Vector3(0.22f, 0.168f, 0.122f), new Vector3(0.28f, 0.175f, 0.13f), new Vector3(0.30f, 0.18f, 0.135f),
                    new Vector3(0.312f, 0.172f, 0.128f), new Vector3(0.305f, 0.158f, 0.115f), new Vector3(0.285f, 0f, 0f),
                };
                const float rowH = 0.05f;
                System.Func<float, float, float> weave = (th, yy) => 1f + 0.015f * Mathf.Sin(th * 24f) * Mathf.Sin(yy * Mathf.PI * 2f / rowH) + 0.008f * Mathf.Cos(yy * Mathf.PI * 4f / rowH);
                System.Func<float, float, Color> weaveCol = (th, yy) =>
                {
                    float sgn = Mathf.Sin(th * 24f) * Mathf.Sin(yy * Mathf.PI * 2f / rowH);
                    Color c0 = sgn > 0f ? new Color(0.70f, 0.52f, 0.30f) : new Color(0.50f, 0.35f, 0.19f);
                    return c0 * (0.88f + 0.22f * PeopleVNoise(th, yy, 1.5f, 6f, 23f));
                };
                CharObj("Basket", creel, PeopleVLathe(basketKeys, 96, 80, weave, null, weaveCol), wicker, Vector3.zero, Quaternion.identity);
                CharObj("BasketRim", creel, PeopleVRope(new Vector3(0f, 0.305f, 0f), Vector3.up, 0.182f, 0.137f, 0.011f, 40), rope, Vector3.zero, Quaternion.identity);
                CharObj("NetBundle", creel, CharEllipsoid(new Vector3(0.16f, 0.065f, 0.12f), 28, 16, 1f, p => p * (1f + 0.15f * Mathf.Sin(p.x * 40f) * Mathf.Sin(p.z * 45f + 1f))),
                    netMat, new Vector3(0.01f, 0.33f, 0f), Quaternion.identity);
                var basketProf = PeopleVProfile(basketKeys);
                System.Func<float, float, Vector3> drape = (na, nb) =>
                {
                    float th = Mathf.Lerp(-1.8f, 0.5f, na);
                    float yy = 0.33f - nb * (0.5f + 0.1f * Mathf.Sin(na * 7f));
                    Vector2 br = basketProf(Mathf.Clamp(yy, 0.03f, 0.3f));
                    float rr = 1f + (0.012f + 0.02f * nb) / Mathf.Max(0.05f, br.x);
                    if (yy < 0.03f) rr *= Mathf.Lerp(1f, 0.7f, CharSmooth(0.03f, -0.15f, yy));
                    return new Vector3(Mathf.Cos(th) * br.x * rr, yy, Mathf.Sin(th) * br.y * rr);
                };
                CharObj("Net", creel, PeopleVNet(drape, 10, 9, 0.0028f), netMat, Vector3.zero, Quaternion.identity, false);
                var cords = new B();
                var corks = new B();
                Vector3[] corkKeys = { new Vector3(-0.028f, 0f, 0f), new Vector3(-0.027f, 0.03f, 0.03f), new Vector3(0.026f, 0.033f, 0.033f), new Vector3(0.028f, 0f, 0f) };
                for (int i = 0; i < 2; i++)
                {
                    float th = Mathf.PI + 0.35f + i * 0.35f;
                    var rim = new Vector3(Mathf.Cos(th) * 0.19f, 0.3f, Mathf.Sin(th) * 0.145f);
                    var end = new Vector3(Mathf.Cos(th) * 0.21f, 0.14f - i * 0.07f, Mathf.Sin(th) * 0.16f);
                    cords.Append(PeopleVRopePath(new[] { rim, Vector3.Lerp(rim, end, 0.5f) + new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th)) * 0.02f, end }, 0.0055f), Matrix4x4.identity, Color.white);
                    corks.Append(CharLathe(corkKeys, 20, 12), Matrix4x4.TRS(end + Vector3.down * 0.03f, Quaternion.Euler(0f, 0f, 6f - i * 12f), Vector3.one), Color.white);
                }
                CharObj("CreelCords", creel, cords, rope, Vector3.zero, Quaternion.identity);
                CharObj("CreelCorks", creel, corks, cork, Vector3.zero, Quaternion.identity);
            }

            // Head: weathered face, big ruddy nose, small kind eyes under bushy brows, a long scraggly white beard.
            var hs = new CharHead { C = new Vector3(0f, 0.15f, 0f), R = new Vector3(0.22f, 0.215f, 0.21f), Jaw = 0.1f, Chin = 0.01f, Cheek = 0.02f, CheekY = -0.25f, Back = 0.02f };
            var st = PeopleStyle(m, CharIrisMat("VillagerIrisGrey", new Color(0.35f, 0.45f, 0.55f)), beard);
            st.EyeX = 0.08f; st.EyeY = 0.005f; st.EyeA = 0.034f; st.EyeB = 0.03f; st.EyeDepth = 0.009f; st.EyeRoll = -8f;
            st.IrisW = 0.78f; st.IrisH = 0.86f; st.IrisY = -0.04f; st.LashW = 0.004f; st.LashFlick = 0.004f;
            st.BrowY = 0.055f; st.BrowIn = 0.025f; st.BrowOut = 0.13f; st.BrowW = 0.026f; st.BrowArch = 0.012f; st.BrowThick = 0.012f;
            st.MouthY = -0.115f; st.MouthScale = 0.85f; st.MouthOff = 0.044f; // the mouth sits on the beard
            var head = PeopleHead(body, new Vector3(0f, 1.06f, 0.02f), hs, st, weathered, v, "Smile",
                new Vector3(0.055f, 0.048f, 0.05f), new Vector2(0f, -0.03f), nose, new Vector3(0.03f, 0.055f, 0.04f));
            PeopleBlush(head, hs, blush, 0.11f, -0.045f, new Vector2(0.03f, 0.018f));

            System.Func<Vector3, Vector3> wispy = p => p * (1f + 0.07f * Mathf.Sin(p.x * 46f + 0.5f) * Mathf.Sin(p.y * 38f + 1f) + 0.04f * Mathf.Sin(p.z * 60f));
            var beardMesh = new B();
            beardMesh.Append(CharEllipsoid(new Vector3(0.2f, 0.16f, 0.15f), 32, 22, 1f, wispy), Matrix4x4.Translate(hs.C + new Vector3(0f, -0.15f, 0.07f)), Color.white);
            beardMesh.Append(CharEllipsoid(new Vector3(0.13f, 0.12f, 0.1f), 26, 18, 1f, wispy), Matrix4x4.Translate(hs.C + new Vector3(0f, -0.25f, 0.15f)), Color.white);
            beardMesh.Append(CharEllipsoid(new Vector3(0.07f, 0.08f, 0.065f), 20, 14, 1f, wispy), Matrix4x4.Translate(hs.C + new Vector3(0f, -0.34f, 0.23f)), Color.white);
            foreach (float sx in new[] { -1f, 1f })
                beardMesh.Append(CharLock(hs, new[] { new Vector3(sx * 0.95f, 0f, 0.1f), new Vector3(sx * 0.9f, -0.35f, 0.3f), new Vector3(sx * 0.7f, -0.65f, 0.45f) },
                    new[] { 0.01f, 0.025f, 0.035f }, 0.07f, 0.03f), Matrix4x4.identity, Color.white);
            CharObj("Beard", head, beardMesh, beard, Vector3.zero, Quaternion.identity);
            var tache = new B();
            foreach (float sx in new[] { -1f, 1f })
            {
                var pts = new[] { hs.On(sx * 0.012f, -0.075f, 0.03f), hs.On(sx * 0.06f, -0.088f, 0.04f), hs.On(sx * 0.105f, -0.12f, 0.035f) };
                var ups = new[] { hs.NormalAt(sx * 0.012f, -0.075f), hs.NormalAt(sx * 0.06f, -0.088f), hs.NormalAt(sx * 0.105f, -0.12f) };
                tache.Append(CharTube(pts, ups, w => 0.022f * Mathf.Lerp(1f, 0.3f, w) * CharCap(w, 0.15f), w => 0.014f * CharCap(w, 0.15f), 20, 10), Matrix4x4.identity, Color.white);
            }
            CharObj("Moustache", head, tache, beard, Vector3.zero, Quaternion.identity);

            // Wild grey hair spilling out from under the hood round his face: each lock starts inside the hood
            // (below its lining) and hangs out past the rim, which sits at the same height the hood uses below.
            var locks = new B();
            foreach (float sx in new[] { -1f, 1f })
                for (int k = 0; k < 4; k++)
                {
                    float al = (40f + k * 15f) * Mathf.Deg2Rad;
                    float ca = Mathf.Cos(al), sa = Mathf.Sin(al);
                    float rimY = -0.7f + 1.2f * Mathf.Pow(ca, 1.3f);
                    locks.Append(CharLock(hs, new[] { new Vector3(sx * sa, rimY + 0.15f, ca), new Vector3(sx * sa * 1.02f, rimY - 0.05f, ca + 0.04f), new Vector3(sx * sa * 1.05f, rimY - 0.22f - 0.03f * k, ca + 0.08f) },
                        new[] { 0.02f, 0.03f, 0.045f + 0.01f * (k % 2) }, 0.055f, 0.022f), Matrix4x4.identity, Color.white);
                }
            for (int k = 0; k < 3; k++)
            {
                float fx = (k - 1) * 0.07f;
                locks.Append(CharLock(hs, new[] { hs.FaceDir(fx, 0.15f), hs.FaceDir(fx + 0.03f, 0.115f), hs.FaceDir(fx + 0.05f, 0.095f) },
                    new[] { 0.025f, 0.03f, 0.03f }, 0.04f, 0.016f), Matrix4x4.identity, Color.white);
            }
            CharObj("Hair", head, locks, greyHair, Vector3.zero, Quaternion.identity);

            // The hood: indigo with a tan wave band near the ragged rim, a dark lining, a peak drooping at the back.
            System.Func<float, float, Color> hoodCol = (th, hv) =>
            {
                if (hv > 0.5f) return indigoDark * 0.8f;
                if (Mathf.Abs(hv - (0.335f + 0.01f * Mathf.Sin(th * 12f))) < 0.012f) return tan;
                if (Mathf.Abs(hv - 0.3f) < 0.005f) return tan;
                Color c0 = Color.Lerp(indigoDark, indigo, 0.25f + 0.75f * PeopleVNoise(th, hv, 1.7f, 6f, 31f));
                float mo = PeopleVNoise(th, hv, 2.2f, 5f, 37f);
                return mo > 0.64f ? Color.Lerp(c0, moss, 0.6f) : c0;
            };
            CharObj("Hood", head, PeopleVHood(hs, 0.5f, -0.7f, -0.85f, 0.035f, 0.055f, 0.07f, hoodCol), shawl, Vector3.zero, Quaternion.identity);

            // The rod: a bent driftwood staff planted beside his left foot and gripped in his left hand, bound with
            // rope, its crook hanging a line with a netted glass float and a hook. It is counter-rotated against the
            // stoop so it stands upright.
            var rod = new GameObject("Rod").transform;
            rod.SetParent(body, false);
            rod.localRotation = Quaternion.Euler(-8f, 0f, 0f);
            Vector3[] rodPts =
            {
                new Vector3(-0.41f, 0.01f, 0.47f), new Vector3(-0.385f, 0.35f, 0.46f), new Vector3(-0.372f, 0.654f, 0.45f), new Vector3(-0.362f, 1.0f, 0.44f),
                new Vector3(-0.355f, 1.35f, 0.445f), new Vector3(-0.35f, 1.62f, 0.47f), new Vector3(-0.35f, 1.78f, 0.54f), new Vector3(-0.35f, 1.84f, 0.65f),
                new Vector3(-0.35f, 1.81f, 0.77f), new Vector3(-0.35f, 1.74f, 0.84f),
            };
            System.Func<float, float> rodR = rv => (0.022f - 0.01f * rv) * (1f + 0.12f * Mathf.Sin(rv * 53f) + 0.07f * Mathf.Sin(rv * 127f + 1f)) * CharCap(rv, 0.012f);
            CharObj("Pole", rod, CharTube(rodPts, CharFill(Vector3.right, rodPts.Length), rodR, rodR, 140, 10), drift, Vector3.zero, Quaternion.identity);
            var bind = new B();
            foreach (float bv in new[] { 0.06f, 0.3f, 0.36f, 0.55f, 0.7f, 0.8f, 0.88f, 0.95f })
                for (int k = 0; k < 2; k++)
                {
                    float vb = bv + k * 0.009f;
                    Vector3 c = CharSpline(rodPts, vb);
                    Vector3 tg = CharSpline(rodPts, Mathf.Min(1f, vb + 0.004f)) - CharSpline(rodPts, Mathf.Max(0f, vb - 0.004f));
                    float rr = rodR(Mathf.Clamp(vb, 0.05f, 0.95f)) + 0.005f;
                    bind.Append(PeopleVRope(c, tg.sqrMagnitude > 1e-10f ? tg.normalized : Vector3.up, rr, rr, 0.0055f, 12), Matrix4x4.identity, Color.white);
                }
            CharObj("Bindings", rod, bind, rope, Vector3.zero, Quaternion.identity);
            Vector3 tip = CharSpline(rodPts, 0.985f);
            Vector3 floatAt = tip + Vector3.down * 0.21f;
            Vector3 lineEnd = tip + Vector3.down * 0.31f;
            CharObj("Line", rod, CharLimb(new[] { tip, tip + new Vector3(0f, -0.15f, 0.002f), lineEnd }, 0.0025f, 0.0025f, Vector3.forward, 0.05f, -1f, 12, 6),
                m.Sail, Vector3.zero, Quaternion.identity);
            CharObj("Float", rod, CharEllipsoid(new Vector3(0.042f, 0.042f, 0.042f), 20, 14), glass, floatAt, Quaternion.identity);
            var floatNet = new B();
            floatNet.Append(CharRing(floatAt, Vector3.up, 0.044f, 0.044f, 0.0028f, 0.0028f, 24), Matrix4x4.identity, Color.white);
            floatNet.Append(CharRing(floatAt, Vector3.right, 0.044f, 0.044f, 0.0028f, 0.0028f, 24), Matrix4x4.identity, Color.white);
            floatNet.Append(CharRing(floatAt, Vector3.forward, 0.044f, 0.044f, 0.0028f, 0.0028f, 24), Matrix4x4.identity, Color.white);
            CharObj("FloatNet", rod, floatNet, rope, Vector3.zero, Quaternion.identity);
            var hookPts = new[] { lineEnd, lineEnd + new Vector3(0f, -0.045f, 0f), lineEnd + new Vector3(0f, -0.068f, 0.012f), lineEnd + new Vector3(0f, -0.064f, 0.03f), lineEnd + new Vector3(0f, -0.05f, 0.034f) };
            CharObj("Hook", rod, CharTube(hookPts, CharFill(Vector3.right, hookPts.Length), hw => 0.0035f * CharCap(hw, 0.04f), hw => 0.0035f * CharCap(hw, 0.04f), 30, 8),
                hookMat, Vector3.zero, Quaternion.identity);

            if (UseStylisedTeodor) AsaRealisticTrial.BuildVillagerBody("teodor", body, v);
            v.displayName = "Old Teodor";
            v.nameColor = new Color(1f, 0.80f, 0.22f);
            v.body = body;
            v.voicePitch = 1.25f;
            v.wanderRadius = 1.2f;
            v.walkSpeed = 0.55f;
            v.idleSeconds = new Vector2(4f, 9f);
            v.breathRate = 0.25f;
            v.breathAmount = 0.03f;
            v.stepBounce = 0.03f;
            v.lines = new[]
            {
                "Ahoy, young Asa. Forty years I've fished these waters, and I've never once heard 'em go this quiet.",
                "My little boat's tied up at the dock in the bay, south-east of the village. Walk right up to her and press {interact} to climb aboard.",
                "Mind, a sail's no use if the wind's against you. Play the Song of Breath on that Helix of yours - G A C, C A G - and the wind will swing round to fill her.",
                "Once you're out, {sail} raises the sail and {hop} gives her a little hop over the swell. Steer gentle. The sea forgives, but she doesn't forget.",
            };
            v.linesAfterStone = new[]
            {
                "Did you hear that? The old stone up the hill is humming again. Gave me goosebumps right through my shawl.",
                "If a stone can remember its song, maybe the sea can too. Take the boat out, Asa. Bring an old man back a tune.",
                "And don't forget: G A C, C A G. Wind at your back, or you're rowing with your hands.",
            };
            v.linesAfterWarden = new[]
            {
                "They say the Grey Warden's kneeling in the north clearing, singing like a ship's bell. Never thought I'd live to hear it.",
                "The island's breathing again, Asa. Go on, the sea's waiting. {sail} for the sail, and mind the gulls.",
            };
        }

        // ------------------------------------------------------------------ Pip, the kid

        // pip_*.png: wild spiky red hair, freckles, green eyes and a big open grin; a burlap vest (olive-green at
        // the front, brown at the back) over a frayed linen tunic, a wide belt with a brass buckle, a hanging
        // strap end and a pouch, rolled brown shorts, cream cloth wraps criss-crossed on the shins, leather sandals.
        private static void BuildKid(Transform parent, Vector3 pos, float yaw, Mats m)
        {
            var v = PeopleRoot(parent, "Villager - Pip (kid)", pos, yaw, 1.05f, 0.28f, out var body);
            var linen = Mats.Toon("VillagerPipLinen", new Color(0.87f, 0.77f, 0.59f)); Mats.Paint(linen, 0.1f, 2.2f);
            var linenFray = Mats.Toon("VillagerPipLinenFray", new Color(0.84f, 0.74f, 0.56f), outline: false);
            var vestMat = Mats.Toon("VillagerPipVest", Color.white, vertexColor: true); Mats.Paint(vestMat, 0.14f, 2.6f);
            var trim = Mats.Toon("VillagerPipVestTrim", new Color(0.62f, 0.50f, 0.30f));
            var shorts = Mats.Toon("VillagerPipShorts", new Color(0.50f, 0.35f, 0.21f)); Mats.Paint(shorts, 0.1f, 2f);
            var leather = Mats.Toon("VillagerPipLeather", new Color(0.42f, 0.26f, 0.15f)); Mats.Paint(leather, 0.12f, 3f);
            var brass = Mats.Toon("VillagerBrass", new Color(0.86f, 0.66f, 0.30f));
            Mats.SetColor(brass, "_SpecColor", new Color(1f, 0.9f, 0.6f)); Mats.SetFloat(brass, "_SpecSize", 0.1f);
            var wrap = Mats.Toon("VillagerPipWrap", new Color(0.90f, 0.84f, 0.70f)); Mats.Paint(wrap, 0.08f, 3f);
            var wrapBand = Mats.Toon("VillagerPipWrapBand", new Color(0.74f, 0.62f, 0.44f));
            var hairMat = Mats.Toon("VillagerPipHair", new Color(0.86f, 0.34f, 0.13f));
            var blush = Mats.Toon("VillagerBlush", new Color(1f, 0.6f, 0.6f), outline: false);
            var freckle = Mats.Toon("VillagerFreckle", new Color(0.86f, 0.52f, 0.34f), outline: false);
            var stripe = Mats.Toon("VillagerShirtStripe", new Color(1f, 0.93f, 0.78f));

            // Short, with a big head: about two thirds of Asa's height. Legs, shin wraps and sandals.
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                float lx = sx * 0.08f;
                CharObj("Leg" + side, body, CharLimb(new[] { new Vector3(lx, 0.31f, 0f), new Vector3(lx, 0.18f, 0.01f), new Vector3(lx, 0.06f, 0f) }, 0.042f, 0.034f, Vector3.forward, 0.15f),
                    m.Skin, Vector3.zero, Quaternion.identity);
                var wraps = new B();
                wraps.Append(CharLimb(new[] { new Vector3(lx, 0.198f, 0.004f), new Vector3(lx, 0.135f, 0.008f), new Vector3(lx, 0.072f, 0.005f) }, 0.047f, 0.041f, Vector3.forward, 0.25f),
                    Matrix4x4.identity, Color.white);
                wraps.Append(CharRing(new Vector3(lx, 0.192f, 0.005f), Vector3.up, 0.048f, 0.047f, 0.012f, 0.008f, 20, wt => 0.003f * Mathf.Sin(wt * 3f)), Matrix4x4.identity, Color.white);
                CharObj("Wrap" + side, body, wraps, wrap, Vector3.zero, Quaternion.identity);
                var bands = new B();
                for (int k = 0; k < 4; k++)
                {
                    float by = 0.092f + k * 0.026f;
                    foreach (float tilt in new[] { -24f, 24f })
                        bands.Append(CharRing(new Vector3(lx, by, 0.007f), Quaternion.Euler(0f, 0f, tilt) * Vector3.up, 0.05f, 0.054f, 0.0075f, 0.0035f, 24), Matrix4x4.identity, Color.white);
                }
                CharObj("WrapBands" + side, body, bands, wrapBand, Vector3.zero, Quaternion.identity);
                PeopleVSandal(body, side, lx, 0.025f, new Vector3(0.036f, 0.026f, 0.062f), m.Skin, leather, leather, false, 0.035f);
            }

            // Rolled brown shorts: a seat and two legs with turned-up cuffs at the knee.
            Vector3[] shortsKeys =
            {
                new Vector3(0.27f, 0f, 0f), new Vector3(0.275f, 0.15f, 0.125f), new Vector3(0.31f, 0.165f, 0.137f), new Vector3(0.36f, 0.16f, 0.132f),
                new Vector3(0.385f, 0.14f, 0.118f), new Vector3(0.39f, 0f, 0f),
            };
            CharObj("Shorts", body, CharLathe(shortsKeys, 40, 30), shorts, Vector3.zero, Quaternion.identity);
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                CharObj("ShortsLeg" + side, body, CharLimb(new[] { new Vector3(sx * 0.065f, 0.32f, 0f), new Vector3(sx * 0.082f, 0.26f, 0.004f), new Vector3(sx * 0.088f, 0.215f, 0.005f) },
                    0.074f, 0.064f, Vector3.forward, 0.1f), shorts, Vector3.zero, Quaternion.identity);
                CharObj("ShortsCuff" + side, body, CharRing(new Vector3(sx * 0.088f, 0.212f, 0.005f), Vector3.up, 0.069f, 0.067f, 0.02f, 0.016f, 24, ct => 0.004f * Mathf.Sin(ct * 4f + sx)),
                    shorts, Vector3.zero, Quaternion.identity);
            }

            // Linen tunic to the thigh, frayed at the hem, laced at the neck.
            Vector3[] tunicKeys =
            {
                new Vector3(0.262f, 0f, 0f), new Vector3(0.265f, 0.172f, 0.148f), new Vector3(0.29f, 0.18f, 0.153f), new Vector3(0.34f, 0.172f, 0.146f),
                new Vector3(0.42f, 0.172f, 0.146f), new Vector3(0.50f, 0.17f, 0.142f), new Vector3(0.56f, 0.155f, 0.13f), new Vector3(0.605f, 0.11f, 0.095f),
                new Vector3(0.635f, 0.06f, 0.055f), new Vector3(0.645f, 0f, 0f),
            };
            System.Func<float, float, float> tunicFolds = (th, yy) => 1f + 0.03f * CharSmooth(0.33f, 0.265f, yy) * Mathf.Sin(th * 7f);
            System.Func<float, float, float> tunicHem = (th, yy) => CharSmooth(0.31f, 0.265f, yy) * (0.010f * Mathf.Sin(th * 11f) + 0.006f * Mathf.Sin(th * 23f + 1.3f) - 0.004f);
            CharObj("Shirt", body, CharLathe(tunicKeys, 48, 46, tunicFolds, tunicHem), linen, Vector3.zero, Quaternion.identity);
            CharObj("ShirtFray", body, PeopleVFringe(th => PeopleVHemPoint(tunicKeys[1], th, tunicFolds, tunicHem), 56, 0.016f, 0.0028f, 5),
                linenFray, Vector3.zero, Quaternion.identity, false);
            var tunicProf = PeopleVProfile(tunicKeys);
            {
                var laces = new B();
                System.Func<float, float, Vector3> front = (lxx, lyy) => new Vector3(lxx, lyy, tunicProf(lyy).y * Mathf.Sqrt(Mathf.Max(0f, 1f - lxx * lxx / 0.012f)) + 0.004f);
                laces.Append(CharLimb(new[] { front(0f, 0.628f), front(0f, 0.6f), front(0f, 0.572f) }, 0.004f, 0.003f, Vector3.right, 0.2f), Matrix4x4.identity, Color.white);
                foreach (float ly0 in new[] { 0.585f, 0.608f })
                {
                    laces.Append(CharLimb(new[] { front(-0.016f, ly0 + 0.012f), front(0f, ly0), front(0.016f, ly0 - 0.012f) }, 0.0035f, 0.0035f, Vector3.forward, 0.2f), Matrix4x4.identity, Color.white);
                    laces.Append(CharLimb(new[] { front(0.016f, ly0 + 0.012f), front(0f, ly0), front(-0.016f, ly0 - 0.012f) }, 0.0035f, 0.0035f, Vector3.forward, 0.2f), Matrix4x4.identity, Color.white);
                }
                CharObj("Laces", body, laces, leather, Vector3.zero, Quaternion.identity);
            }

            // Burlap vest, open at the front: one panel wrapped round from the back, olive at the front and brown
            // at the back, with braided trim down the front edges and straps over the shoulders.
            {
                const float vestGap = 0.42f;
                float vestA = Mathf.PI - vestGap;
                System.Func<float, float, Vector3> onTunic = (aa, yy) =>
                {
                    Vector2 tr = tunicProf(yy);
                    float th = -Mathf.PI * 0.5f - aa;
                    return new Vector3(Mathf.Cos(th) * tr.x, yy, Mathf.Sin(th) * tr.y);
                };
                var tunicN = PeopleVNormalOf(onTunic);
                System.Func<float, float, Color> vestCol = (aa, yy) =>
                {
                    float fr = CharSmooth(1.7f, 2.45f, Mathf.Abs(aa));
                    Color c0 = Color.Lerp(new Color(0.47f, 0.31f, 0.18f), new Color(0.41f, 0.43f, 0.23f), fr);
                    return c0 * (0.82f + 0.3f * Mathf.PerlinNoise(aa * 3.1f + 5f, yy * 38f + 2f));
                };
                CharObj("Vest", body, PeopleVPanel(onTunic, tunicN, new Vector2(0f, 0.4675f),
                    oth => new Vector2(vestA * CharSPow(Mathf.Cos(oth), 0.35f), 0.1225f * CharSPow(Mathf.Sin(oth), 0.4f)), 0.006f, 0.011f, 96, 16, vestCol),
                    vestMat, Vector3.zero, Quaternion.identity);
                var vt = new B();
                foreach (float sx in new[] { -1f, 1f })
                {
                    float ae = -sx * vestA * 0.985f; // -a is the character's right (+x)
                    var pts = new Vector3[5];
                    var ups = new Vector3[5];
                    for (int i = 0; i < 5; i++)
                    {
                        float ty = Mathf.Lerp(0.36f, 0.578f, i / 4f);
                        ups[i] = tunicN(ae, ty);
                        pts[i] = onTunic(ae, ty) + ups[i] * 0.016f;
                    }
                    vt.Append(CharTube(pts, ups, tw => 0.009f * CharCap(tw, 0.04f), tw => 0.006f * CharCap(tw, 0.04f), 30, 8), Matrix4x4.identity, Color.white);
                    // Shoulder strap: front edge, over the top of the shoulder, down to the back.
                    var sp = new[]
                    {
                        onTunic(-sx * (vestA - 0.25f), 0.572f) + tunicN(-sx * (vestA - 0.25f), 0.572f) * 0.014f,
                        new Vector3(sx * 0.128f, 0.6f, 0.02f),
                        new Vector3(sx * 0.125f, 0.603f, -0.03f),
                        onTunic(-sx * 0.6f, 0.572f) + tunicN(-sx * 0.6f, 0.572f) * 0.014f,
                    };
                    var su = new[] { tunicN(-sx * (vestA - 0.25f), 0.572f), new Vector3(sx * 0.3f, 1f, 0.2f).normalized, new Vector3(sx * 0.3f, 1f, -0.2f).normalized, tunicN(-sx * 0.6f, 0.572f) };
                    vt.Append(CharTube(sp, su, tw => 0.024f * CharCap(tw, 0.05f), tw => 0.007f * CharCap(tw, 0.05f), 24, 8), Matrix4x4.identity, Color.white);
                }
                CharObj("VestTrim", body, vt, trim, Vector3.zero, Quaternion.identity);
            }

            // Wide leather belt with a brass buckle, its long end hanging down the front, and a pouch on the right hip.
            {
                const float beltY = 0.372f;
                Vector2 br = tunicProf(beltY);
                float bx = br.x + 0.021f, bz = br.y + 0.021f;
                CharObj("Belt", body, CharRing(new Vector3(0f, beltY, 0f), Vector3.up, bx, bz, 0.024f, 0.01f, 40), leather, Vector3.zero, Quaternion.identity);
                float zf = bz + 0.01f;
                var buckle = new B();
                buckle.Append(CharRing(new Vector3(0.012f, beltY, zf + 0.004f), Vector3.forward, 0.026f, 0.021f, 0.005f, 0.006f, 20), Matrix4x4.identity, Color.white);
                buckle.Append(CharLimb(new[] { new Vector3(-0.012f, beltY, zf + 0.007f), new Vector3(0.03f, beltY, zf + 0.007f) }, 0.0035f, 0.003f, Vector3.up, 0.2f), Matrix4x4.identity, Color.white);
                CharObj("Buckle", body, buckle, brass, Vector3.zero, Quaternion.identity);
                var tail = new[]
                {
                    new Vector3(0.045f, beltY - 0.004f, zf),
                    new Vector3(0.06f, 0.3f, tunicProf(0.3f).y * 1.03f + 0.012f),
                    new Vector3(0.066f, 0.235f, tunicProf(0.27f).y * 1.03f + 0.02f),
                };
                CharObj("BeltEnd", body, CharTube(tail, CharFill(Vector3.forward, 3), tw => 0.013f * CharCap(tw, 0.05f), tw => 0.0035f, 18, 8), leather, Vector3.zero, Quaternion.identity);

                float thP = 0.57f;
                Vector2 pr = tunicProf(0.315f);
                var pouch = new GameObject("Pouch").transform;
                pouch.SetParent(body, false);
                pouch.localPosition = new Vector3(Mathf.Cos(thP) * (pr.x + 0.035f), 0.315f, Mathf.Sin(thP) * (pr.y + 0.035f));
                pouch.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(thP) / pr.x, 0f, Mathf.Sin(thP) / pr.y).normalized, Vector3.up);
                CharObj("PouchBag", pouch, CharEllipsoid(new Vector3(0.045f, 0.04f, 0.022f), 20, 14, 0.55f), leather, Vector3.zero, Quaternion.identity);
                CharObj("PouchFlap", pouch, CharEllipsoid(new Vector3(0.047f, 0.022f, 0.012f), 20, 10, 0.6f), leather, new Vector3(0f, 0.022f, 0.016f), Quaternion.Euler(-12f, 0f, 0f));
                CharObj("PouchButton", pouch, CharEllipsoid(new Vector3(0.008f, 0.008f, 0.005f), 10, 8), brass, new Vector3(0f, 0.008f, 0.03f), Quaternion.identity);
                CharObj("PouchLoop", pouch, CharLimb(new[] { new Vector3(0f, 0.03f, -0.005f), new Vector3(0f, 0.05f, -0.012f), new Vector3(0f, 0.062f, -0.02f) }, 0.009f, 0.009f, Vector3.right, 0.2f),
                    leather, Vector3.zero, Quaternion.identity);
            }

            // Short rolled linen sleeves and bare arms flung out a little: an excitable kid.
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                CharObj("Sleeve" + side, body, CharEllipsoid(new Vector3(0.072f, 0.068f, 0.068f), 20, 14), linen, new Vector3(sx * 0.162f, 0.548f, 0f), Quaternion.Euler(0f, 0f, sx * 35f));
                CharObj("SleeveCuff" + side, body, CharRing(new Vector3(sx * 0.198f, 0.5f, 0.006f), new Vector3(sx * 0.065f, -0.09f, 0.02f), 0.042f, 0.042f, 0.016f, 0.012f, 20, ct => 0.003f * Mathf.Sin(ct * 5f)),
                    linen, Vector3.zero, Quaternion.identity);
                CharObj("Arm" + side, body, CharLimb(new[] { new Vector3(sx * 0.175f, 0.535f, 0f), new Vector3(sx * 0.24f, 0.445f, 0.02f), new Vector3(sx * 0.282f, 0.365f, 0.03f) },
                    0.032f, 0.028f, Vector3.forward, 0.15f), m.Skin, Vector3.zero, Quaternion.identity);
                CharObj("Hand" + side, body, CharHand(new Vector3(sx * 0.295f, 0.33f, 0.035f), -sx, 0.95f), m.Skin, Vector3.zero, Quaternion.identity);
            }

            // Head: big round green eyes, a wide open grin, freckles and rosy cheeks, sticky-out ears.
            var hs = new CharHead { C = new Vector3(0f, 0.18f, 0f), R = new Vector3(0.245f, 0.235f, 0.228f), Jaw = 0.16f, Chin = 0.008f, Cheek = 0.018f, Back = 0.02f };
            var st = PeopleStyle(m, CharIrisMat("VillagerIrisGreen", new Color(0.36f, 0.6f, 0.28f)), hairMat);
            st.EyeX = 0.09f; st.EyeY = -0.012f; st.EyeA = 0.05f; st.EyeB = 0.062f; st.EyeDepth = 0.012f; st.EyeRoll = 4f;
            st.IrisW = 0.66f; st.IrisH = 0.66f;
            st.BrowY = 0.074f; st.BrowIn = 0.04f; st.BrowOut = 0.128f; st.BrowW = 0.01f; st.BrowArch = 0.02f; st.BrowThick = 0.0035f;
            st.MouthY = -0.112f; st.MouthScale = 1.2f;
            var head = PeopleHead(body, new Vector3(0f, 0.62f, 0f), hs, st, m.Skin, v, "OpenSmile",
                new Vector3(0.024f, 0.02f, 0.022f), new Vector2(0f, -0.07f), null, new Vector3(0.034f, 0.056f, 0.04f));
            PeopleBlush(head, hs, blush, 0.125f, -0.08f, new Vector2(0.032f, 0.018f));
            var dots = new B();
            for (int k = 0; k < 22; k++)
            {
                float frX = (k % 2 == 0 ? -1f : 1f) * Mathf.Lerp(0.045f, 0.155f, PeopleVRand(k, 21));
                float frY = Mathf.Lerp(-0.09f, -0.035f, PeopleVRand(k, 22));
                dots.Append(CharFaceDecal(hs, new Vector2(frX, frY), Vector2.one * Mathf.Lerp(0.0035f, 0.0055f, PeopleVRand(k, 23)), 0.0008f, 0.0022f, 10, 4), Matrix4x4.identity, Color.white);
            }
            CharObj("Freckles", head, dots, freckle, Vector3.zero, Quaternion.identity, false);

            // Wild, spiky red hair: a cap, dozens of spikes all over the crown, a quiff flicking up at the front,
            // tufts over the ears and down the nape.
            CharObj("Hair", head, CharHairCap(hs, 0.52f, 0.1f, -0.5f, 0.03f, 12, 0.018f), hairMat, Vector3.zero, Quaternion.identity);
            var spikes = new B();
            int made = 0;
            for (int i = 0; made < 32 && i < 300; i++)
            {
                float yawS = PeopleVRand(i, 11) * Mathf.PI * 2f;
                float e = Mathf.Lerp(0.05f, 0.97f, Mathf.Sqrt(PeopleVRand(i, 12)));
                float ce = Mathf.Sqrt(1f - e * e);
                var d0 = new Vector3(Mathf.Cos(yawS) * ce, e, Mathf.Sin(yawS) * ce);
                if (d0.z > 0.3f && d0.y < 0.62f) continue;                          // keep the face clear
                if (d0.y < 0.25f && Mathf.Abs(d0.x) > 0.6f && d0.z > -0.3f) continue; // and the ears
                made++;
                Vector3 tangent = Vector3.Cross(d0, new Vector3(PeopleVRand(i, 13) - 0.5f, 0.3f, PeopleVRand(i, 14) - 0.5f));
                tangent = tangent.sqrMagnitude > 1e-6f ? tangent.normalized : Vector3.right;
                Vector3 grow = (d0 * 0.6f + Vector3.up * 0.35f + tangent * 0.45f).normalized;
                float len = Mathf.Lerp(0.6f, 1.15f, PeopleVRand(i, 15));
                var dirs = new[] { d0, (d0 + grow * (0.22f * len)).normalized, (d0 + grow * (0.42f * len)).normalized };
                var offs = new[] { 0.01f, 0.03f + 0.03f * len, 0.06f + 0.06f * len };
                spikes.Append(CharLock(hs, dirs, offs, 0.042f, 0.016f, 12), Matrix4x4.identity, Color.white);
            }
            for (int k = 0; k < 5; k++)
            {
                float x0 = -0.11f + k * 0.055f, dx = (k - 2) * 0.012f;
                spikes.Append(CharLock(hs, new[] { hs.FaceDir(x0, 0.16f), hs.FaceDir(x0 + dx, 0.2f), hs.FaceDir(x0 + dx * 2.2f, 0.225f) },
                    new[] { 0.025f, 0.055f, 0.09f + 0.01f * (k % 2) }, 0.045f, 0.018f), Matrix4x4.identity, Color.white);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                spikes.Append(CharLock(hs, new[] { new Vector3(sx * 0.9f, 0.3f, -0.3f), new Vector3(sx * 1.12f, 0.05f, -0.4f), new Vector3(sx * 1.25f, -0.05f, -0.35f) },
                    new[] { 0.02f, 0.05f, 0.08f }, 0.08f, 0.028f), Matrix4x4.identity, Color.white);
                spikes.Append(CharLock(hs, new[] { new Vector3(sx * 0.92f, 0.32f, 0.25f), new Vector3(sx * 1f, 0.08f, 0.3f), new Vector3(sx * 0.98f, -0.12f, 0.33f) },
                    new[] { 0.02f, 0.025f, 0.02f }, 0.045f, 0.018f), Matrix4x4.identity, Color.white);
                spikes.Append(CharLock(hs, new[] { new Vector3(sx * 0.3f, -0.1f, -0.95f), new Vector3(sx * 0.4f, -0.3f, -0.95f), new Vector3(sx * 0.45f, -0.45f, -0.85f) },
                    new[] { 0.02f, 0.04f, 0.06f }, 0.06f, 0.02f), Matrix4x4.identity, Color.white);
            }
            CharObj("HairTufts", head, spikes, hairMat, Vector3.zero, Quaternion.identity);

            // A little pinwheel in the Helix colours tucked into the back of his belt; it spins faster in strong wind.
            CharObj("PinwheelStick", body, CharLimb(new[] { new Vector3(-0.1f, 0.33f, -0.165f), new Vector3(-0.13f, 0.55f, -0.2f) }, 0.008f, 0.007f, Vector3.forward, 0.08f),
                m.Wood, Vector3.zero, Quaternion.identity);
            var wheel = new GameObject("Pinwheel").transform;
            wheel.SetParent(body, false);
            wheel.localPosition = new Vector3(-0.13f, 0.55f, -0.215f);
            wheel.localRotation = Quaternion.Euler(0f, 180f, 0f);
            wheel.localScale = Vector3.one * 0.75f;
            Material[] bladeMats = { m.Butterfly[0], m.Butterfly[1], m.Butterfly[2], m.Scarf };
            var bladePts = new[] { new Vector3(0f, 0.008f, 0f), new Vector3(0.012f, 0.05f, 0.008f), new Vector3(0.03f, 0.1f, 0.022f) };
            var blade = CharTube(bladePts, CharFill(Vector3.forward, 3), bw => 0.036f * Mathf.Sin(Mathf.PI * (0.15f + 0.8f * bw)) * CharCap(bw, 0.08f), bw => 0.003f * CharCap(bw, 0.08f), 16, 8);
            for (int i = 0; i < 4; i++)
                CharObj("Blade", wheel, blade, bladeMats[i], Vector3.zero, Quaternion.Euler(0f, 0f, i * 90f));
            CharObj("Hub", wheel, CharEllipsoid(new Vector3(0.018f, 0.018f, 0.014f), 12, 8), stripe, new Vector3(0f, 0f, 0.012f), Quaternion.identity);

            if (UseStylisedPip) AsaRealisticTrial.BuildVillagerBody("pip", body, v); // replaces the cartoon body above (kept on failure)
            v.displayName = "Pip";
            v.nameColor = new Color(0.45f, 0.78f, 1f);
            v.body = body;
            v.spinner = wheel != null ? wheel : null; // gone when the stylised body replaced the cartoon one
            v.voicePitch = 2.4f;
            v.wanderRadius = 2.6f;
            v.walkSpeed = 1.5f;
            v.idleSeconds = new Vector2(1.2f, 3.5f);
            v.noticeRange = 6.5f;
            v.breathRate = 0.5f;
            v.breathAmount = 0.02f;
            v.stepBounce = 0.08f;
            v.lines = new[]
            {
                "Asa! Asa! Did you see the wisps? Floaty grey things that spit little balls of quiet at you!",
                "But you can hit the balls right back at 'em! Swing {attack} when one gets close. If you swing on the beat it goes WHOOSH, extra fast!",
                "Grandpa Teodor says the Singing Stone up the hill hums half a tune, and you have to sing the other half back. A goes with T, C goes with G. I think.",
                "Hold {helix} to get your Helix out! ...Can I hold it? No? Okay. Maybe later. Maybe tomorrow?",
            };
            v.linesAfterStone = new[]
            {
                "The stone sang back! I heard it all the way down here! Teach me, teach me, teach me!",
                "I'm practising the wind one: G A C, C A G. My hair stands up even more when the wind sings. Teodor says it's listening.",
                "The wisps are still grumpy, though. Remember, hit their quiet-balls back on the beat. WHOOSH!",
            };
            v.linesAfterWarden = new[]
            {
                "You beat the big grey stone guy?! No way. NO WAY. You're the bravest person on the whole island. Except me. I'm second.",
                "When I grow up I'm gonna carry a Helix too. I've been practising my sword face. Grrrr! ...Was that scary?",
            };
        }

        // ------------------------------------------------------------------ Marigold, the baker

        // marigold_*.png: plump and rosy, curly red hair piled in a bun under a cream headscarf with flowers,
        // flour on her cheeks; a rose-pink dress with an embroidered leaf-vine hem band over a cream petticoat,
        // puffed sleeves with embroidered cuffs, a flour-dusted cream apron (bib, pocket, straps crossed at the
        // back, a big bow), a striped tea towel tucked at her waist, short brown boots, and a scored round loaf.
        private static void BuildBaker(Transform parent, Vector3 pos, float yaw, Mats m)
        {
            var v = PeopleRoot(parent, "Villager - Marigold (baker)", pos, yaw, 1.45f, 0.42f, out var body);
            var dress = Mats.Toon("VillagerMariDress", Color.white, vertexColor: true); Mats.Paint(dress, 0.12f, 2.2f);
            var petticoat = Mats.Toon("VillagerMariPetticoat", new Color(0.93f, 0.87f, 0.74f)); Mats.Paint(petticoat, 0.08f, 2.5f);
            var apron = Mats.Toon("VillagerMariApron", Color.white, vertexColor: true); Mats.Paint(apron, 0.1f, 2.5f);
            var cuff = Mats.Toon("VillagerMariCuff", new Color(0.88f, 0.70f, 0.48f));
            var hair = Mats.Toon("VillagerMariHair", new Color(0.72f, 0.30f, 0.14f));
            var skin = Mats.Toon("VillagerSkinRosy", new Color(0.97f, 0.77f, 0.64f));
            var blush = Mats.Toon("VillagerMariBlush", new Color(1f, 0.55f, 0.55f), outline: false);
            var boots = Mats.Toon("VillagerMariBoots", new Color(0.45f, 0.29f, 0.18f)); Mats.Paint(boots, 0.14f, 3f);
            var loafMat = Mats.Toon("VillagerMariLoaf", Color.white, vertexColor: true);
            var crumb = Mats.Toon("VillagerMariCrumb", new Color(0.96f, 0.88f, 0.68f), outline: false);
            var flour = Mats.Toon("VillagerFlour", new Color(1f, 0.99f, 0.95f), outline: false);
            var scarf = Mats.Toon("VillagerMariScarf", new Color(0.94f, 0.89f, 0.78f));
            var scarfRed = Mats.Toon("VillagerMariScarfRed", new Color(0.78f, 0.30f, 0.32f));
            var towel = Mats.Toon("VillagerMariTowel", Color.white, vertexColor: true);
            var flowerMat = Mats.Toon("VillagerMariFlower", Color.white, vertexColor: true, outline: false);
            var brass = Mats.Toon("VillagerBrass", new Color(0.86f, 0.66f, 0.30f));
            Mats.SetColor(brass, "_SpecColor", new Color(1f, 0.9f, 0.6f)); Mats.SetFloat(brass, "_SpecSize", 0.1f);

            Color rose = new Color(0.80f, 0.42f, 0.47f), gold = new Color(0.93f, 0.80f, 0.55f);
            Color cream = new Color(0.92f, 0.87f, 0.75f);

            // Short brown boots peeping out under the hem.
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                float bx = sx * 0.13f, bz = 0.1f;
                var boot = new B();
                boot.Append(CharLimb(new[] { new Vector3(bx, 0.24f, bz - 0.01f), new Vector3(bx, 0.14f, bz), new Vector3(bx, 0.06f, bz + 0.01f) }, 0.065f, 0.06f, Vector3.forward, 0.1f),
                    Matrix4x4.identity, Color.white);
                boot.Append(CharEllipsoid(new Vector3(0.068f, 0.05f, 0.115f), 24, 14, 0.6f, p => { if (p.y < -0.035f) p.y = Mathf.Lerp(p.y, -0.04f, 0.6f); return p; }),
                    Matrix4x4.Translate(new Vector3(bx, 0.05f, bz + 0.06f)), Color.white);
                boot.Append(CharRing(new Vector3(bx, 0.16f, bz), Vector3.up, 0.07f, 0.07f, 0.022f, 0.012f, 24, ct => 0.006f * Mathf.Sin(ct * 4f + sx)), Matrix4x4.identity, Color.white);
                CharObj("Boot" + side, body, boot, boots, Vector3.zero, Quaternion.Euler(0f, sx * 8f, 0f));
            }

            // Round and short: one dress from a wide bell of a skirt up over a big soft middle, a cream
            // petticoat showing at the hem, and a separate finely-tessellated band carrying the embroidery.
            Vector3[] dressKeys =
            {
                new Vector3(0.165f, 0f, 0f), new Vector3(0.155f, 0.36f, 0.33f), new Vector3(0.16f, 0.388f, 0.358f), new Vector3(0.2f, 0.385f, 0.355f),
                new Vector3(0.3f, 0.362f, 0.332f), new Vector3(0.42f, 0.34f, 0.31f), new Vector3(0.58f, 0.37f, 0.335f), new Vector3(0.72f, 0.345f, 0.305f),
                new Vector3(0.84f, 0.275f, 0.245f), new Vector3(0.93f, 0.17f, 0.15f), new Vector3(0.98f, 0.08f, 0.07f), new Vector3(0.99f, 0f, 0f),
            };
            System.Func<float, float, float> skirtFolds = (th, yy) =>
            {
                float hm = CharSmooth(0.45f, 0.16f, yy);
                return 1f + hm * (0.035f * Mathf.Sin(th * 9f + 0.3f) + 0.018f * Mathf.Sin(th * 15f));
            };
            System.Func<float, float, float> skirtHem = (th, yy) => CharSmooth(0.24f, 0.16f, yy) * (0.006f * Mathf.Sin(th * 13f) + 0.004f * Mathf.Sin(th * 29f + 1f));
            System.Func<float, float, Color> dressCol = (th, yy) => rose * (0.9f + 0.16f * PeopleVNoise(th, yy, 1.5f, 8f, 41f));
            CharObj("Dress", body, PeopleVLathe(dressKeys, 72, 88, skirtFolds, skirtHem, dressCol), dress, Vector3.zero, Quaternion.identity);
            var dressProf = PeopleVProfile(dressKeys);
            {
                var bandKeys = new Vector3[9];
                for (int bk = 0; bk < 9; bk++)
                {
                    float by = Mathf.Lerp(0.168f, 0.305f, bk / 8f);
                    Vector2 bandR = dressProf(by);
                    bandKeys[bk] = new Vector3(by, bandR.x * 1.006f, bandR.y * 1.006f);
                }
                const float leafStep = Mathf.PI * 2f / 48f;
                System.Func<float, float, Color> hemCol = (th, yy) =>
                {
                    if (Mathf.Abs(yy - 0.19f) < 0.0055f || Mathf.Abs(yy - 0.285f) < 0.0055f) return gold;
                    float ys = 0.2375f + 0.011f * Mathf.Sin(th * 24f);
                    if (Mathf.Abs(yy - ys) < 0.0035f) return gold;
                    int lk = Mathf.RoundToInt(th / leafStep);
                    float du = (th - lk * leafStep) * 0.37f;
                    float lside = (lk % 2 == 0) ? 1f : -1f;
                    float yk = 0.2375f + 0.011f * Mathf.Sin(lk * leafStep * 24f) + lside * 0.012f;
                    float dv = yy - yk;
                    if ((du / 0.011f) * (du / 0.011f) + (dv / 0.0055f) * (dv / 0.0055f) < 1f) return gold;
                    return dressCol(th, yy);
                };
                CharObj("HemBand", body, PeopleVLathe(bandKeys, 288, 30, skirtFolds, skirtHem, hemCol), dress, Vector3.zero, Quaternion.identity);
                Vector3[] petKeys =
                {
                    new Vector3(0.122f, 0f, 0f), new Vector3(0.124f, 0.385f, 0.355f), new Vector3(0.135f, 0.395f, 0.365f), new Vector3(0.17f, 0.37f, 0.34f), new Vector3(0.2f, 0f, 0f),
                };
                CharObj("Petticoat", body, CharLathe(petKeys, 72, 20, skirtFolds, (th, yy) => CharSmooth(0.14f, 0.124f, yy) * 0.006f * Mathf.Abs(Mathf.Sin(th * 20f))),
                    petticoat, Vector3.zero, Quaternion.identity);
            }

            // Puffed sleeves to below the elbow with embroidered cuffs; forearms bent forward holding the loaf.
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                CharObj("UpperArm" + side, body, PeopleVTint(CharLimb(new[] { new Vector3(sx * 0.28f, 0.87f, 0f), new Vector3(sx * 0.37f, 0.77f, 0.04f), new Vector3(sx * 0.385f, 0.67f, 0.1f), new Vector3(sx * 0.355f, 0.645f, 0.17f) },
                    0.088f, 0.078f, Vector3.forward, 0.15f, 0.102f), rose), dress, Vector3.zero, Quaternion.identity);
                CharObj("Cuff" + side, body, CharRing(new Vector3(sx * 0.35f, 0.643f, 0.18f), new Vector3(-sx * 0.18f, -0.035f, 0.25f), 0.07f, 0.07f, 0.022f, 0.012f, 24),
                    cuff, Vector3.zero, Quaternion.identity);
                CharObj("Forearm" + side, body, CharLimb(new[] { new Vector3(sx * 0.355f, 0.645f, 0.16f), new Vector3(sx * 0.3f, 0.635f, 0.24f), new Vector3(sx * 0.19f, 0.625f, 0.36f) },
                    0.058f, 0.045f, Vector3.forward, 0.15f), skin, Vector3.zero, Quaternion.identity);
                CharObj("Hand" + side, body, CharHand(new Vector3(sx * 0.16f, 0.63f, 0.39f), -sx, 1.3f), skin, Vector3.zero, Quaternion.identity);
            }

            // The apron: skirt and bib laid on the dress front, flour-dusted and a little stained, a pocket, straps
            // over the shoulders crossing at the back, and a big bow with long tails at the back of the waist tie.
            System.Func<float, float, Vector3> onDress = (px, py) =>
            {
                Vector2 dr = dressProf(py);
                float cx = Mathf.Clamp(px / dr.x, -0.97f, 0.97f);
                return new Vector3(px, py, dr.y * Mathf.Sqrt(1f - cx * cx));
            };
            System.Func<float, float, Vector3> dressN = (px, py) => CharMapNormal(onDress, px, py);
            System.Func<float, float, float, Vector3> dressAt = (th, py, off) =>
            {
                Vector2 dr = dressProf(py);
                return new Vector3(Mathf.Cos(th) * (dr.x + off), py, Mathf.Sin(th) * (dr.y + off));
            };
            System.Func<float, float, Color> apronCol = (px, py) =>
            {
                Color c0 = cream;
                float stain = Mathf.PerlinNoise(px * 6f + 11f, py * 7f + 3f);
                c0 = Color.Lerp(c0, new Color(0.80f, 0.69f, 0.52f), CharSmooth(0.5f, 0.75f, stain) * 0.55f);
                float dust = Mathf.PerlinNoise(px * 11f + 2f, py * 13f + 7f);
                return Color.Lerp(c0, new Color(1f, 0.99f, 0.96f), CharSmooth(0.55f, 0.72f, dust) * 0.8f);
            };
            CharObj("Apron", body, PeopleVPanel(onDress, dressN, new Vector2(0f, 0.51f),
                ath => new Vector2((0.235f - 0.035f * Mathf.Sin(ath)) * CharSPow(Mathf.Cos(ath), 0.4f), 0.235f * CharSPow(Mathf.Sin(ath), 0.45f)), 0.005f, 0.016f, 64, 14, apronCol),
                apron, Vector3.zero, Quaternion.identity);
            CharObj("ApronBib", body, PeopleVPanel(onDress, dressN, new Vector2(0f, 0.835f),
                ath => new Vector2((0.125f - 0.01f * Mathf.Sin(ath)) * CharSPow(Mathf.Cos(ath), 0.5f), 0.085f * CharSPow(Mathf.Sin(ath), 0.5f)), 0.005f, 0.01f, 40, 12, apronCol),
                apron, Vector3.zero, Quaternion.identity);
            CharObj("Pocket", body, PeopleVPanel(onDress, dressN, new Vector2(0.12f, 0.42f), CharEllipseOutline(0.065f, 0.055f, 0.5f), 0.004f, 0.028f, 32, 10,
                (px, py) => apronCol(px, py) * 0.93f), apron, Vector3.zero, Quaternion.identity);
            CharObj("FlourSmudge", body, CharPanel(onDress, dressN, new Vector2(-0.1f, 0.66f), CharEllipseOutline(0.05f, 0.03f), 0.0015f, 0.024f, 20, 8),
                flour, Vector3.zero, Quaternion.identity, false);
            {
                var tie = new B();
                var buckles = new B();
                foreach (float sx in new[] { -1f, 1f })
                {
                    float[] phis = { 0.45f, 1.0f, 1.57f, 2.15f, 2.65f, Mathf.PI + 0.25f, Mathf.PI + 0.55f };
                    float[] ys = { 0.905f, 0.93f, 0.935f, 0.925f, 0.86f, 0.79f, 0.75f };
                    var pts = new Vector3[phis.Length];
                    var ups = new Vector3[phis.Length];
                    for (int i = 0; i < phis.Length; i++)
                    {
                        float th = Mathf.PI * 0.5f - sx * phis[i];
                        pts[i] = dressAt(th, ys[i], 0.012f);
                        ups[i] = new Vector3(Mathf.Cos(th), 0.3f, Mathf.Sin(th)).normalized;
                    }
                    tie.Append(CharTube(pts, ups, tw => 0.021f * CharCap(tw, 0.02f), tw => 0.005f * CharCap(tw, 0.02f), 60, 8), Matrix4x4.identity, cream);
                    buckles.Append(CharRing(pts[0], ups[0], 0.014f, 0.012f, 0.004f, 0.004f, 16), Matrix4x4.identity, Color.white);
                }
                Vector2 wr = dressProf(0.745f);
                tie.Append(CharRing(new Vector3(0f, 0.745f, 0f), Vector3.up, wr.x * 1.035f, wr.y * 1.035f, 0.022f, 0.008f, 40), Matrix4x4.identity, cream);
                Vector3 back = new Vector3(0f, 0.745f, -wr.y * 1.06f);
                foreach (float sx in new[] { -1f, 1f })
                {
                    tie.Append(CharEllipsoid(new Vector3(0.085f, 0.05f, 0.022f), 18, 12), Matrix4x4.TRS(back + new Vector3(sx * 0.075f, 0.012f, -0.012f), Quaternion.Euler(0f, 0f, sx * 22f), Vector3.one), cream);
                    var tp = new[]
                    {
                        back + new Vector3(sx * 0.01f, -0.01f, -0.016f),
                        new Vector3(sx * 0.03f, 0.66f, -(dressProf(0.66f).y + 0.03f)),
                        new Vector3(sx * 0.05f, 0.56f, -(dressProf(0.56f).y + 0.035f)),
                        new Vector3(sx * 0.065f, 0.47f, -(dressProf(0.47f).y + 0.03f)),
                    };
                    tie.Append(CharTube(tp, CharFill(Vector3.back, tp.Length), tw => 0.028f * CharCap(tw, 0.03f), tw => 0.006f * CharCap(tw, 0.03f), 30, 8), Matrix4x4.identity, cream);
                }
                tie.Append(CharEllipsoid(new Vector3(0.03f, 0.028f, 0.02f), 12, 8), Matrix4x4.Translate(back + new Vector3(0f, 0f, -0.016f)), cream);
                CharObj("ApronTie", body, tie, apron, Vector3.zero, Quaternion.identity);
                CharObj("ApronBuckles", body, buckles, brass, Vector3.zero, Quaternion.identity);
            }

            // A striped tea towel tucked into the waist tie on her right, fringed at the bottom.
            {
                System.Func<float, float, Color> towelCol = (px, py) =>
                {
                    if ((py > 0.475f && py < 0.49f) || (py > 0.5f && py < 0.507f) || (py > 0.517f && py < 0.524f)) return new Color(0.76f, 0.30f, 0.30f);
                    return new Color(0.93f, 0.89f, 0.79f) * (0.94f + 0.08f * Mathf.PerlinNoise(px * 20f, py * 20f));
                };
                CharObj("TeaTowel", body, PeopleVPanel(onDress, dressN, new Vector2(0.21f, 0.6f),
                    tth => new Vector2(0.055f * CharSPow(Mathf.Cos(tth), 0.5f), 0.15f * CharSPow(Mathf.Sin(tth), 0.35f)), 0.006f, 0.03f, 40, 12, towelCol),
                    towel, Vector3.zero, Quaternion.identity);
                var tw2 = new B();
                Vector3 rollAt = onDress(0.21f, 0.745f) + dressN(0.21f, 0.745f) * 0.036f;
                tw2.Append(CharEllipsoid(new Vector3(0.065f, 0.022f, 0.02f), 16, 10), Matrix4x4.Translate(rollAt), new Color(0.93f, 0.89f, 0.79f));
                for (int i = 0; i < 9; i++)
                {
                    float fx = 0.165f + i * 0.0112f;
                    Vector3 s0 = onDress(fx, 0.455f) + dressN(fx, 0.455f) * 0.03f;
                    tw2.Append(CharLimb(new[] { s0 + Vector3.up * 0.004f, s0 + Vector3.down * 0.015f, s0 + Vector3.down * (0.026f + 0.006f * PeopleVRand(i, 51)) }, 0.003f, 0.002f, Vector3.forward, 0.2f, -1f, 6, 5),
                        Matrix4x4.identity, new Color(0.93f, 0.89f, 0.79f));
                }
                CharObj("TeaTowelFringe", body, tw2, towel, Vector3.zero, Quaternion.identity);
            }

            // The round loaf: golden crust darker underneath, flour-dusted on top, three pale scored cuts.
            Vector3 loafC = new Vector3(0f, 0.685f, 0.445f);
            var loafR = new Vector3(0.155f, 0.085f, 0.125f);
            System.Func<float, float, Color> loafCol = (lu, lv) =>
            {
                Color c0 = Color.Lerp(new Color(0.55f, 0.32f, 0.15f), new Color(0.86f, 0.56f, 0.26f), CharSmooth(0.2f, 0.6f, lv));
                float fl = PeopleVNoise(lu * Mathf.PI * 2f, lv, 2.5f, 4f, 53f);
                if (lv > 0.6f) c0 = Color.Lerp(c0, new Color(0.96f, 0.92f, 0.84f), CharSmooth(0.5f, 0.68f, fl) * 0.7f);
                c0.a = 0f;
                return c0;
            };
            CharObj("Loaf", body, CharEllipsoid(loafR, 36, 20, 1f, p => new Vector3(p.x, p.y * (p.y > 0f ? 1.15f : 0.75f), p.z) * (1f + 0.03f * Mathf.Sin(p.x * 30f)), loafCol),
                loafMat, loafC, Quaternion.identity);
            {
                var scores = new B();
                var sd = new Vector2(0.8f, 0.6f);
                var sp = new Vector2(-0.6f, 0.8f);
                for (int k = -1; k <= 1; k++)
                {
                    var pts = new Vector3[5];
                    for (int i = 0; i < 5; i++)
                    {
                        float s = Mathf.Lerp(-1f, 1f, i / 4f);
                        Vector2 q = sp * (k * 0.042f) + sd * (s * 0.06f) + sp * (0.008f * (1f - s * s));
                        float inside = 1f - (q.x / loafR.x) * (q.x / loafR.x) - (q.y / loafR.z) * (q.y / loafR.z);
                        float ty = loafR.y * 1.15f * Mathf.Sqrt(Mathf.Max(0.02f, inside));
                        pts[i] = loafC + new Vector3(q.x, ty + 0.004f, q.y);
                    }
                    scores.Append(CharTube(pts, CharFill(Vector3.up, 5), sw => 0.008f * CharCap(sw, 0.15f), sw => 0.004f * CharCap(sw, 0.15f), 20, 8), Matrix4x4.identity, Color.white);
                }
                CharObj("LoafScore", body, scores, crumb, Vector3.zero, Quaternion.identity, false);
            }

            // Head: round rosy face with flour on her cheeks, kind brown eyes, curly red hair piled into a bun,
            // a cream headscarf with a red embroidered stripe tied at the nape, daisies tucked in the bun.
            var hs = new CharHead { C = new Vector3(0f, 0.14f, 0f), R = new Vector3(0.225f, 0.215f, 0.212f), Jaw = 0.06f, Chin = 0.015f, Cheek = 0.026f, CheekY = -0.28f, Back = 0.02f };
            var st = PeopleStyle(m, CharIrisMat("VillagerIrisBrown", new Color(0.42f, 0.26f, 0.15f)), hair);
            st.EyeX = 0.082f; st.EyeY = 0f; st.EyeA = 0.04f; st.EyeB = 0.044f; st.EyeDepth = 0.01f; st.EyeRoll = -3f;
            st.IrisW = 0.72f; st.IrisH = 0.74f; st.LashW = 0.0045f; st.LashFlick = 0.009f;
            st.BrowY = 0.075f; st.BrowIn = 0.035f; st.BrowOut = 0.12f; st.BrowW = 0.008f; st.BrowArch = 0.018f; st.BrowThick = 0.003f;
            st.MouthY = -0.105f; st.MouthScale = 1f;
            var head = PeopleHead(body, new Vector3(0f, 0.98f, 0.02f), hs, st, skin, v, "Smile",
                new Vector3(0.032f, 0.028f, 0.03f), new Vector2(0f, -0.05f), null, new Vector3(0.028f, 0.046f, 0.036f));
            PeopleBlush(head, hs, blush, 0.115f, -0.06f, new Vector2(0.04f, 0.026f));
            {
                var fc = new B();
                fc.Append(CharFaceDecal(hs, new Vector2(0.13f, -0.035f), new Vector2(0.022f, 0.012f), 0.0012f, 0.0026f), Matrix4x4.identity, Color.white);
                fc.Append(CharFaceDecal(hs, new Vector2(0.145f, -0.062f), new Vector2(0.012f, 0.008f), 0.0012f, 0.0026f), Matrix4x4.identity, Color.white);
                fc.Append(CharFaceDecal(hs, new Vector2(-0.14f, -0.05f), new Vector2(0.014f, 0.009f), 0.0012f, 0.0026f), Matrix4x4.identity, Color.white);
                CharObj("FlourCheeks", head, fc, flour, Vector3.zero, Quaternion.identity, false);
            }

            CharObj("Hair", head, CharHairCap(hs, 0.6f, 0.02f, -0.45f, 0.03f, 16, 0.02f), hair, Vector3.zero, Quaternion.identity);
            {
                var curls = new B();
                for (int k = 0; k < 14; k++)
                {
                    float a = Mathf.Lerp(-2.4f, 2.4f, k / 13f);
                    float dy = 0.55f - 0.35f * CharSmooth(0.5f, 1.6f, Mathf.Abs(a)) + 0.06f * Mathf.Sin(k * 1.7f);
                    float dh = Mathf.Sqrt(1f - dy * dy);
                    var dir = new Vector3(Mathf.Sin(a) * dh, dy, Mathf.Cos(a) * dh);
                    curls.Append(CharEllipsoid(Vector3.one * (0.032f + 0.008f * PeopleVRand(k, 61)), 14, 10), Matrix4x4.Translate(hs.OnDir(dir, 0.026f)), Color.white);
                }
                foreach (float sx in new[] { -1f, 1f })
                    for (int r = 0; r < 2; r++)
                    {
                        Vector3 start = hs.OnDir(r == 0 ? new Vector3(sx * 0.85f, 0.05f, 0.45f) : new Vector3(sx * 0.9f, -0.05f, -0.3f), 0.02f);
                        float rl = r == 0 ? 0.11f : 0.13f;
                        var hp = new Vector3[9];
                        for (int i = 0; i < 9; i++)
                        {
                            float t = i / 8f;
                            hp[i] = start + new Vector3(Mathf.Cos(t * Mathf.PI * 4f) * 0.012f * sx, -rl * t, Mathf.Sin(t * Mathf.PI * 4f) * 0.012f);
                        }
                        curls.Append(CharTube(hp, CharFill(Vector3.right, 9), cw => 0.011f * Mathf.Lerp(1f, 0.5f, cw) * CharCapEnd(cw, 0.1f), cw => 0.009f * Mathf.Lerp(1f, 0.5f, cw) * CharCapEnd(cw, 0.1f), 40, 8),
                            Matrix4x4.identity, Color.white);
                    }
                CharObj("HairCurls", head, curls, hair, Vector3.zero, Quaternion.identity);

                Vector3 bunC = hs.C + new Vector3(0f, 0.17f, -0.14f);
                var bun = new B();
                bun.Append(CharEllipsoid(new Vector3(0.08f, 0.072f, 0.075f), 22, 16), Matrix4x4.Translate(bunC), Color.white);
                for (int k = 0; k < 7; k++)
                {
                    float a = k * Mathf.PI * 2f / 7f;
                    var od = new Vector3(Mathf.Cos(a), 0.35f + 0.3f * Mathf.Sin(a * 2f), Mathf.Sin(a)).normalized;
                    bun.Append(CharEllipsoid(Vector3.one * (0.045f + 0.01f * PeopleVRand(k, 71)), 16, 12), Matrix4x4.Translate(bunC + od * 0.055f), Color.white);
                }
                CharObj("Bun", head, bun, hair, Vector3.zero, Quaternion.identity);

                var flowers = new B();
                foreach (var fd in new[] { new Vector3(0.5f, 0.4f, -0.75f), new Vector3(-0.3f, 0.55f, -0.75f), new Vector3(0.75f, 0.1f, -0.6f) })
                {
                    Vector3 fn = fd.normalized;
                    PeopleVFlower(flowers, bunC + fn * 0.088f, fn, 0.022f, new Color(1f, 0.88f, 0.55f), new Color(0.95f, 0.55f, 0.15f), 8);
                }
                CharObj("Flowers", head, flowers, flowerMat, Vector3.zero, Quaternion.identity);

                // Headscarf: a band from above the forehead back down to a knot at the nape, under the bun.
                var sn = new Vector3(0f, 0.832f, -0.555f);
                Vector3 scC = hs.C + new Vector3(0f, 0.032f, -0.022f);
                CharObj("Headscarf", head, CharRing(scC, sn, 0.278f, 0.268f, 0.026f, 0.012f, 48), scarf, Vector3.zero, Quaternion.identity);
                CharObj("HeadscarfStripe", head, CharRing(scC, sn, 0.279f, 0.269f, 0.007f, 0.0135f, 48), scarfRed, Vector3.zero, Quaternion.identity);
                Vector3 knotAt = scC - new Vector3(0f, 0.555f, 0.832f) * 0.268f + new Vector3(0f, 0f, -0.012f);
                var tieB = new B();
                tieB.Append(CharEllipsoid(new Vector3(0.03f, 0.026f, 0.02f), 12, 8), Matrix4x4.Translate(knotAt), Color.white);
                foreach (float sx in new[] { -1f, 1f })
                {
                    var tp = new[] { knotAt, knotAt + new Vector3(sx * 0.025f, -0.07f, -0.01f), knotAt + new Vector3(sx * 0.05f, -0.15f, 0.0f) };
                    tieB.Append(CharTube(tp, CharFill(Vector3.back, 3), tw => 0.02f * Mathf.Lerp(1f, 0.6f, tw) * CharCap(tw, 0.05f), tw => 0.004f * CharCap(tw, 0.05f), 20, 8), Matrix4x4.identity, Color.white);
                }
                CharObj("HeadscarfTie", head, tieB, scarf, Vector3.zero, Quaternion.identity);
            }

            if (UseStylisedMarigold) AsaRealisticTrial.BuildVillagerBody("marigold", body, v);
            v.displayName = "Marigold";
            v.nameColor = new Color(1f, 0.62f, 0.66f);
            v.body = body;
            v.voicePitch = 1.65f;
            v.wanderRadius = 1.8f;
            v.walkSpeed = 0.7f;
            v.idleSeconds = new Vector2(3f, 7f);
            v.breathRate = 0.3f;
            v.breathAmount = 0.035f;
            v.stepBounce = 0.04f;
            v.lines = new[]
            {
                "Oh, Asa, dear! Come here, let me look at you. Too thin. Always too thin.",
                "My bread won't rise since the silence came. Dough needs a song, you know. Everything does.",
                "If you're going north past the meadow, there's something big kneeling in the clearing up there. Grey as old flour, and twice as stubborn.",
                "When it swings that great arm round, don't run. Meet it with your blade - {attack} right as the swing comes, on the beat - and it'll stagger. Same as kneading, really. It's all in the timing.",
            };
            v.linesAfterStone = new[]
            {
                "The stone's singing! And would you believe it, my loaves came up golden this morning. Golden!",
                "Here, take a crust. No arguing. Heroes need crusts.",
                "Now, that grey brute in the north clearing. Remember: when it sweeps, you swing. On the beat. Like kneading.",
            };
            v.linesAfterWarden = new[]
            {
                "The Warden's free! Oh, I could cry into my dough. I won't, mind. Salt's expensive.",
                "Come by later, I'm baking a loaf shaped like your Helix. It's mostly a twisty roll, but don't tell anyone.",
            };
        }
    }
}
