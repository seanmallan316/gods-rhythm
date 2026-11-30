using System;
using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// The stylised Maestro (maestro_front / maestro_back, painted fog keyed out), built with the enemy pipeline in
    /// StylisedEnemies.cs and swapped into the sculpted model's Body at the end of CastBuildMaestro, so both
    /// instances (the Fortress Maestro from the Cast module and the Silent Organ boss, which calls the same builder
    /// and scales it 1.3x) get it. Parts and their contracts:
    /// - "MaestroRobes": coat, robes, stoles, sleeves and boots in one rounded shell (casts the shadow); its glow
    ///   skin is "MaestroHelix" (CastPresence.glows pulses it; MaestroBoss leaves it out of bodyRenderers).
    /// - four mantle renderers with the names MaestroBoss collects as mantleRenderers: "MaestroOrganPipes" and
    ///   "MaestroPipeBands" (the left and right pipe clusters, own shells behind the shoulders) and "MaestroMantle" /
    ///   "MaestroPipeMouths" (the left and right halves of the gothic shoulder mantle, laid proud of the robe; the
    ///   robe under them is drawn darker once they shatter). Their first material is a plain pewter on an empty
    ///   submesh, so the runtime's pipe shards (which copy sharedMaterial) are pewter, not a patch of the atlas.
    /// - "Head" (pivot at the neck; CastPresence nods it) with two small soft eye glows; the old face rig is gone,
    ///   so CastPresence's eyes / lids / mouths are cleared (it skips them when empty).
    /// - "Baton Arm" (pivot at the right shoulder; CastPresence and MaestroBoss swing it) with the hand and forearm
    ///   and a "MaestroBaton" in the hand.
    /// - "Pipe Mouths" > "Pipe Mouth" mist points at the pipe tops, and the "Helix Light" on the chest.
    /// Switch: UseStylisedMaestro; on any failure the sculpted Maestro stays.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private static readonly bool UseStylisedMaestro = true;

        private static Mesh _seBatonMesh;
        private static Material _seBatonMat;

        private static SeSpec SeMaestroSpec()
        {
            // the painted fog round the hem and boots: pale, colourless and low down (the stoles are kept)
            Func<int, int, Color32, bool> fog = (x, y, c) =>
            {
                if (y < 900) return false;
                int mn = Math.Min(c.r, Math.Min(c.g, c.b)), mx = Math.Max(c.r, Math.Max(c.g, c.b));
                int lum = (c.r + c.g + c.b) / 3;
                bool low = y > 1360 && Mathf.Abs(x - 505) > 110; // round the boots the fog is thicker and darker
                if (mx - mn > (low ? 26 : 20) || lum < (low ? 92 : 118)) return false;
                return !(Mathf.Abs(x - 505) < 75 && y < 1060);
            };
            Func<string, Func<float, float, bool>, SePart> pipes = (n, r) => new SePart
            {
                name = n, region = r, depthRatio = 0.75f, maxHalf = 30f, minHalf = 3f, lead = true, tops = true, glow = false,
                zc = (x, y) => -70f,
            };
            Func<string, Func<float, float, bool>, SePart> mantle = (n, r) => new SePart
            {
                name = n, region = r, mode = 1, lift = 10f, inner = 20f, lead = true, glow = false,
            };
            Func<float, float, bool> band = SeEll(505f, 300f, 275f, 48f);
            return new SeSpec
            {
                key = "maestro", label = "Maestro",
                front = "maestro_front.png", back = "maestro_back.png",
                frontCrop = new RectInt(0, 0, 0, 0), backCrop = new RectInt(0, 0, 0, 0),
                maxY = 1512, cx = 505f, sole = 1505f, s = 2.15f / 1495f,
                bgKey = fog,
                // the painted baton (a thin line from the hand down to its tip): rebuilt in 3D in the hand, so not painted on the robe
                drop = (x, y) =>
                {
                    if (x > 184f || y < 515f || y > 705f) return false;
                    Vector2 a = new Vector2(190f, 535f), ab = new Vector2(25f, 690f) - a, p = new Vector2(x, y) - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p, ab) / ab.sqrMagnitude);
                    return (p - ab * t).magnitude < 8f;
                },
                warpPct = 0.06f, warpSmooth = 40f,
                protect = new[] { new RectInt(440, 95, 100, 50) },
                zc = (x, y) => 15f * SeS(230f, 180f, y) + 60f * SeS(800f, 840f, x) * SeS(500f, 540f, y) * SeS(700f, 660f, y),
                glow = (r, g, b) => SeS(0.65f, 0.8f, 0.3f * r + 0.59f * g + 0.11f * b) * SeS(0.04f, 0.12f, b - g) * SeS(0.75f, 0.9f, b),
                glowTint = new Color(0.85f, 0.7f, 1f), glowIntensity = 1.1f,
                parts = new[]
                {
                    new SePart { name = "Head", region = SeEll(490f, 100f, 90f, 108f), depthRatio = 0.9f, maxHalf = 90f, minHalf = 4f,
                                 hasPivot = true, pivot = new Vector2(492f, 205f), glowName = "MaestroMark" },
                    pipes("MaestroOrganPipes", (x, y) => x < 432f && y > 30f && y < 272f),
                    pipes("MaestroPipeBands", (x, y) => x > 578f && y > 30f && y < 272f),
                    new SePart { name = "Baton Arm", region = (x, y) => x < 300f && y > 455f && y < 585f, depthRatio = 0.8f, maxHalf = 45f, minHalf = 4f,
                                 hasPivot = true, pivot = new Vector2(330f, 330f), glow = false, zc = (x, y) => 60f },
                    new SePart { name = "MaestroRobes", shadow = true, depthRatio = 0.8f, maxHalf = 150f, minHalf = 5f, glowName = "MaestroHelix" },
                    mantle("MaestroMantle", (x, y) => band(x, y) && x < 430f),
                    mantle("MaestroPipeMouths", (x, y) => band(x, y) && x > 580f),
                },
                tris = 62000, atlasW = 2048, atlasH = 2048,
                points = new[] { new Vector2(505f, 270f), new Vector2(195f, 530f) }, // helix light, baton hand
                eyes = new[] { new Vector2(470f, 125f), new Vector2(513f, 122f) },
                eyeSize = 0.014f, eyeColor = new Color(0.82f, 0.7f, 1f), eyeIntensity = 0.8f, eyeLift = 2f,
                shade = new Color(0.72f, 0.68f, 0.88f),
                leadColor = new Color(0.6f, 0.6f, 0.64f),
            };
        }

        /// <summary>Replaces the sculpted Maestro's Body children with the stylised parts and rewires its CastPresence. Leaves it as built on failure.</summary>
        private static void SeMaestro(Transform body, CastPresence cp)
        {
            if (!UseStylisedMaestro || body == null || cp == null) return;
            var kit = SeGetKit("maestro", SeMaestroSpec);
            if (kit == null) return;
            GameObject tmp = null;
            try
            {
                tmp = new GameObject("StylisedTemp");
                tmp.transform.SetParent(body, false);
                var tt = tmp.transform;
                var made = new List<GameObject>();
                var map = SeSpawn(kit, tt, made, new[] { "MaestroEyeGlowL", "MaestroEyeGlowR" }, out _);
                Transform head = map["Head"], arm = map["Baton Arm"], robes = map["MaestroRobes"];
                foreach (var n in new[] { "MaestroEyeGlowL", "MaestroEyeGlowR" })
                {
                    var e = tt.Find(n);
                    if (e != null) e.SetParent(head, true); // they nod with the head
                }

                // the baton in the hand, pointing out to his right, down and forward
                if (_seBatonMesh == null || _seBatonMat == null)
                {
                    _seBatonMesh = SeTaper("MaestroBaton", 0.42f, 0.011f, 0.0028f, 10, 14);
                    AssetDatabase.CreateAsset(_seBatonMesh, SeRoot + "/EnemyMaestro/Meshes/MaestroBaton.asset");
                    _seBatonMat = SeToon(SeRoot + "/EnemyMaestro/Materials", "MaestroTintBaton", new Color(0.07f, 0.06f, 0.08f), null, new Color(0.7f, 0.7f, 0.8f), true);
                }
                Vector3 hand = kit.points.Length > 1 ? kit.points[1] : arm.localPosition + new Vector3(0.4f, -0.38f, 0.3f);
                var baton = SeObj("MaestroBaton", arm, hand - arm.localPosition, _seBatonMesh, new[] { _seBatonMat }, false);
                baton.transform.localRotation = Quaternion.FromToRotation(Vector3.up, new Vector3(0.55f, -0.45f, 0.7f).normalized);

                // mist breathes from the pipe tops
                var mistRoot = new GameObject("Pipe Mouths").transform;
                mistRoot.SetParent(tt, false);
                var mist = new List<Transform>();
                foreach (var pn in new[] { "MaestroOrganPipes", "MaestroPipeBands" })
                {
                    if (!kit.tops.TryGetValue(pn, out var tops) || tops.Count == 0) continue;
                    int want = Mathf.Min(9, tops.Count);
                    for (int i = 0; i < want; i++)
                    {
                        var mp = new GameObject("Pipe Mouth").transform;
                        mp.SetParent(mistRoot, false);
                        mp.localPosition = tops[Mathf.RoundToInt(i * (tops.Count - 1) / Mathf.Max(1f, want - 1f))];
                        mist.Add(mp);
                    }
                }

                var lightGo = new GameObject("Helix Light");
                lightGo.transform.SetParent(tt, false);
                lightGo.transform.localPosition = (kit.points.Length > 0 ? kit.points[0] : new Vector3(0f, 1.58f, 0.15f)) + new Vector3(0f, 0f, 0.25f);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(0.72f, 0.45f, 1f);
                light.range = 3.2f;
                light.intensity = 1.3f;
                light.shadows = LightShadows.None;

                var helixT = robes.Find("MaestroHelix");
                var helix = helixT != null ? helixT.GetComponent<Renderer>() : null;
                if (map["MaestroOrganPipes"] == null || map["MaestroPipeBands"] == null) throw new InvalidOperationException("pipe clusters missing");

                // success: the sculpted parts go, the stylised ones take their place
                for (int i = body.childCount - 1; i >= 0; i--)
                {
                    var c = body.GetChild(i);
                    if (c != tt) UnityEngine.Object.DestroyImmediate(c.gameObject);
                }
                while (tt.childCount > 0) tt.GetChild(0).SetParent(body, false);
                UnityEngine.Object.DestroyImmediate(tmp);
                tmp = null;

                cp.head = head;
                cp.eyes = new Transform[0];
                cp.lids = new Transform[0];
                cp.mouthClosed = null;
                cp.mouthOpen = null;
                cp.glows = helix != null ? new[] { helix } : new Renderer[0];
                cp.lights = new[] { light };
                cp.baton = arm;
                cp.mistPoints = mist.ToArray();
                EditorUtility.SetDirty(cp);
                Debug.Log("[God's Rhythm] Stylised Maestro placed: " + kit.tris + " triangles, " + mist.Count + " pipe mouths.");
            }
            catch (Exception e)
            {
                Debug.LogError("[God's Rhythm] Stylised Maestro: placing it failed; keeping the sculpted Maestro: " + e);
                if (tmp != null) UnityEngine.Object.DestroyImmediate(tmp);
            }
        }

        /// <summary>A tapered rod along +Y from y = 0 (rounded grip end) to the point at y = len.</summary>
        private static Mesh SeTaper(string name, float len, float r0, float r1, int sides, int rings)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int j = 0; j <= rings; j++)
            {
                float f = j / (float)rings;
                float r = j == 0 ? r0 * 0.6f : j == rings ? 0.0005f : Mathf.Lerp(r0, r1, Mathf.Pow(f, 0.6f));
                float y = j == 0 ? -0.004f : f * len;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i / (float)sides * Mathf.PI * 2f;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    v.Add(d * r + Vector3.up * y);
                    n.Add(d);
                    uv.Add(new Vector2(i / (float)sides, f));
                }
            }
            int w = sides + 1;
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < sides; i++)
                {
                    int a = j * w + i, b = a + 1, c = a + w, d = c + 1;
                    t.Add(a); t.Add(c); t.Add(b); t.Add(b); t.Add(c); t.Add(d);
                }
            return SeMesh(name, v, n, uv, false, t);
        }
    }
}
