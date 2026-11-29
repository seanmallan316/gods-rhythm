using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A hidden pocket of ancient air tucked away in the deep (in crevices, behind ruins, down the trench).
    /// Asa can hold his breath for a long time on his own, but not forever: each bubble he finds refills it
    /// and permanently lengthens how long he can stay down. Saved through <see cref="WorldFlags"/>.
    /// </summary>
    public sealed class HiddenBubble : MonoBehaviour, IWorldFlag
    {
        public static readonly List<HiddenBubble> All = new List<HiddenBubble>();
        /// <summary>Bubbles found so far (this save).</summary>
        public static int Collected
        {
            get { int n = 0; foreach (var b in All) if (b != null && b.Taken) n++; return n; }
        }

        public string bubbleId = "";
        [Tooltip("Extra seconds of breath this bubble adds, for good.")]
        public float bonusSeconds = 20f;
        public float collectRadius = 1.7f;
        public Material glowMaterial;

        public bool Taken { get; private set; }
        public string FlagId => "airbubble:" + (string.IsNullOrEmpty(bubbleId) ? name : bubbleId);
        public bool FlagSet => Taken;

        /// <summary>Total permanent breath bonus from every bubble found.</summary>
        public static float TotalBonus
        {
            get { float s = 0f; foreach (var b in All) if (b != null && b.Taken) s += b.bonusSeconds; return s; }
        }

        private Transform _core, _halo;
        private readonly Transform[] _small = new Transform[5];
        private float _seed;

        private void OnEnable() { All.Add(this); WorldFlags.Register(this); }
        private void OnDisable() { All.Remove(this); WorldFlags.Unregister(this); }

        private void Awake()
        {
            _seed = Random.value * 10f;
            _core = MakeSphere("Air", 0.42f);
            _halo = MakeSphere("Air Halo", 0.8f);
            for (int i = 0; i < _small.Length; i++) _small[i] = MakeSphere("Air Bead", 0.12f);
        }

        private Transform MakeSphere(string n, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = n;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (glowMaterial != null) r.sharedMaterial = glowMaterial;
            return go.transform;
        }

        private void Update()
        {
            if (Taken) return;
            float t = Time.time + _seed;
            // A quivering pearl of air with little beads circling it, catching the light.
            if (_core != null) _core.localScale = Vector3.one * (0.42f + Mathf.Sin(t * 3.1f) * 0.04f);
            if (_halo != null) _halo.localScale = Vector3.one * (0.8f + Mathf.Sin(t * 1.7f) * 0.12f);
            for (int i = 0; i < _small.Length; i++)
            {
                if (_small[i] == null) continue;
                float a = t * 1.4f + i * Mathf.PI * 2f / _small.Length;
                _small[i].localPosition = new Vector3(Mathf.Cos(a) * 0.55f, Mathf.Sin(t * 2f + i) * 0.25f, Mathf.Sin(a) * 0.55f);
            }
            transform.localPosition += Vector3.up * (Mathf.Sin(t * 1.2f) * 0.0015f);

            var pc = PlayerController.Instance;
            if (pc == null) return;
            Vector3 chest = pc.transform.position + Vector3.up * 0.9f;
            if ((chest - transform.position).sqrMagnitude < collectRadius * collectRadius) Collect();
        }

        private void Collect()
        {
            Taken = true;
            GameAudio.Play(GameAudio.Sfx.PickupShard, transform.position, 1f, 0.8f);
            GameAudio.Play(GameAudio.Sfx.Splash, transform.position, 0.6f, 1.6f);
            GameFX.Ring(transform.position, new Color(0.7f, 0.95f, 1f), 3.5f, 32, 0.25f);
            GameFX.Notes(transform.position, new Color(0.75f, 0.95f, 1f), 10);
            UnderwaterZone.OnBubbleFound();
            int n = Collected, total = All.Count;
            HUD.ShowMessage($"A hidden bubble of ancient air! Asa can stay under longer.  ({n}/{total})", 3f);
            Hide();
        }

        public void RestoreFlag()
        {
            if (Taken) return;
            Taken = true;
            Hide();
        }

        // Hide the visuals but stay enabled, so the bubble stays registered for saving and counting.
        private void Hide()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }
    }
}
