using System;
using System.Collections;
using System.Text;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Benchmark mode for player builds: launch with <c>-grbench</c> and the game times the title flyover, then
    /// starts play, visits a few fixed spots (village, cliffs, Hush Fortress), times each, writes one line per spot
    /// to the player log ("[GR Bench] ...") plus a copy in grbench.txt next to the log, and quits. V-sync is off
    /// during the run so the numbers show the real frame cost. Autosave and the save on quit are suppressed, so
    /// teleporting Asa around never lands in the save.
    /// </summary>
    public sealed class Benchmark : MonoBehaviour
    {
        private struct Spot { public string Name; public Vector3 Pos; public Spot(string n, Vector3 p) { Name = n; Pos = p; } }

        private static readonly Spot[] Spots =
        {
            new Spot("village", new Vector3(0f, 9f, -24f)),
            new Spot("cliffs", new Vector3(-13f, 10f, 8f)),
            new Spot("fortress", new Vector3(847f, 81f, -480f)),
            new Spot("dock", new Vector3(261.7f, 2.5f, 219.6f)), // on the planks
            new Spot("frostcrown", new Vector3(-12f, 0f, 1110f)), // the height comes from the ground (see Teleport)
        };

        public const float SettleSeconds = 2.5f, MeasureSeconds = 6f;

        public static bool Running { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Running || Array.IndexOf(Environment.GetCommandLineArgs(), "-grbench") < 0) return;
            Running = true;
            var go = new GameObject("GR Benchmark");
            DontDestroyOnLoad(go);
            go.AddComponent<Benchmark>();
        }

        private readonly StringBuilder _report = new StringBuilder();

        private IEnumerator Start()
        {
            // -grquality N: run at quality level N (as if picked in the settings menu).
            var args = Environment.GetCommandLineArgs();
            int qi = Array.IndexOf(args, "-grquality");
            if (qi >= 0 && qi + 1 < args.Length && int.TryParse(args[qi + 1], out int q)) GameSettings.QualityLevel = q;
            // -grscale 0.5..1: render scale; -graa 0|1: anti-aliasing off/on (default: the automatic choice).
            int si = Array.IndexOf(args, "-grscale");
            if (si >= 0 && si + 1 < args.Length && float.TryParse(args[si + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sc)) GameSettings.RenderScale = sc;
            int ai = Array.IndexOf(args, "-graa");
            if (ai >= 0 && ai + 1 < args.Length && int.TryParse(args[ai + 1], out int aa)) GameSettings.AntiAliasing = aa;
            // -greffects 0|1|2: effects Low/Medium/High (default: the automatic choice).
            int ei = Array.IndexOf(args, "-greffects");
            if (ei >= 0 && ei + 1 < args.Length && int.TryParse(args[ei + 1], out int ef)) GameSettings.Effects = ef;
            GameSettings.Apply();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            if (SaveSystem.Instance != null) SaveSystem.Instance.SuppressSaves();
            Line("[GR Bench] " + SystemInfo.graphicsDeviceName + ", " + SystemInfo.processorType + ", " + Screen.width + "x" + Screen.height +
                 ", quality " + QualitySettings.names[QualitySettings.GetQualityLevel()] + ", render scale " + GameSettings.EffectiveRenderScale.ToString("0.00") +
                 ", AA " + (GameSettings.EffectiveAntiAliasing ? "on" : "off") + ", effects " + GameSettings.EffectsName + (GameSettings.LowPowerGpu ? " (low-power GPU detected)" : ""));

            // Cost probes: -grnopost (camera post-processing off), -grnoshadows (main light shadows off),
            // -grnograss (grass renderers off). One at a time shows what each costs.
            string probes = "";
            if (Array.IndexOf(args, "-grnopost") >= 0)
            {
                probes += " nopost";
#if GR_URP
                foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                {
                    var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                    if (data != null) data.renderPostProcessing = false;
                }
#endif
            }
            if (Array.IndexOf(args, "-grnoshadows") >= 0)
            {
                probes += " noshadows";
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.shadows = LightShadows.None;
            }
            if (Array.IndexOf(args, "-grnograss") >= 0)
            {
                probes += " nograss";
                int n = 0;
                foreach (var g in FindObjectsByType<GrassField>(FindObjectsSortMode.None)) { g.enabled = false; n++; }
                probes += "(" + n + ")";
            }
            if (Array.IndexOf(args, "-grnoocean") >= 0)
            {
                probes += " noocean";
                foreach (var o in FindObjectsByType<OceanSystem>(FindObjectsSortMode.None))
                    foreach (var r in o.GetComponentsInChildren<Renderer>()) r.enabled = false;
            }
            if (Array.IndexOf(args, "-grnofar") >= 0)
            {
                // Far scenery off: everything more than 150 m from the village centre (rough "how much does the horizon cost").
                probes += " nofar";
                foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                    if ((r.bounds.center - new Vector3(0f, 9f, -24f)).sqrMagnitude > 150f * 150f && r.GetComponentInParent<OceanSystem>() == null) r.enabled = false;
            }
            if (probes.Length > 0) Line("[GR Bench] probes:" + probes);

            yield return new WaitForSecondsRealtime(SettleSeconds);
            yield return Measure("title flyover");

            var title = FindFirstObjectByType<TitleScreen>();
            if (title != null) title.RequestStart();
            yield return new WaitForSecondsRealtime(4f);

            foreach (var s in Spots)
            {
                Teleport(s.Pos);
                yield return new WaitForSecondsRealtime(SettleSeconds);
                yield return Measure(s.Name);
                // -grshots TAG: a screenshot per spot (persistentDataPath/bench_TAG_spot.png) to compare settings by eye.
                int shi = Array.IndexOf(args, "-grshots");
                if (shi >= 0 && shi + 1 < args.Length)
                {
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.persistentDataPath, "bench_" + args[shi + 1] + "_" + s.Name + ".png"));
                    yield return null;
                    yield return null;
                }
            }

            try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.persistentDataPath, "grbench.txt"), _report.ToString()); }
            catch (Exception e) { Debug.LogWarning("[GR Bench] could not write grbench.txt: " + e.Message); }
            Line("[GR Bench] done");
            Application.Quit();
        }

        private IEnumerator Measure(string name)
        {
            int frames = 0;
            float worst = 0f;
            float start = Time.realtimeSinceStartup, last = start;
            while (Time.realtimeSinceStartup - start < MeasureSeconds)
            {
                yield return null;
                float now = Time.realtimeSinceStartup;
                worst = Mathf.Max(worst, now - last);
                last = now;
                frames++;
            }
            float total = Time.realtimeSinceStartup - start;
            float avgMs = total / Mathf.Max(1, frames) * 1000f;
            Line(string.Format("[GR Bench] {0}: {1:0.0} fps avg ({2:0.0} ms), worst frame {3:0.0} ms, {4} frames",
                name, frames / total, avgMs, worst * 1000f, frames));
        }

        private void Line(string s)
        {
            Debug.Log(s);
            _report.AppendLine(s);
        }

        private static void Teleport(Vector3 pos)
        {
            var p = PlayerController.Instance;
            if (p == null) return;
            // Stand on the ground: a spot with a height looks just below it (so roofs above don't catch it);
            // a spot at height 0 takes the highest ground there.
            var cc = p.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            Vector3 from = pos.y > 0f ? pos + Vector3.up * 3f : new Vector3(pos.x, 400f, pos.z);
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 800f, ~0, QueryTriggerInteraction.Ignore))
                pos.y = hit.point.y + 0.3f;
            if (cc != null) cc.enabled = false;
            p.transform.position = pos;
            var rb = p.GetComponent<Rigidbody>();
            if (rb != null) { rb.position = pos; rb.linearVelocity = Vector3.zero; }
            if (cc != null) cc.enabled = true;
        }
    }
}
