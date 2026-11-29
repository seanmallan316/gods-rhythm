using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A glowing sweetroot growing wild in the north woods: Darach's favourite treat (the last step of earning his
    /// trust). Asa picks one up by walking over it (on foot or on horseback). Picked state is saved per root
    /// through <see cref="WorldFlags"/> ("sweetroot:&lt;id&gt;"); <see cref="Held"/> is what Asa carries.
    /// </summary>
    public sealed class Sweetroot : MonoBehaviour, IWorldFlag
    {
        public static readonly List<Sweetroot> All = new List<Sweetroot>();

        /// <summary>Roots picked so far (this save).</summary>
        public static int Collected
        {
            get { int n = 0; foreach (var r in All) if (r != null && r.Taken) n++; return n; }
        }

        /// <summary>Roots given away (to Darach). Set by <see cref="DarachHorse"/>.</summary>
        public static int Spent { get; set; }

        /// <summary>Roots Asa is carrying.</summary>
        public static int Held => Mathf.Max(0, Collected - Spent);

        public string rootId = "";
        public float collectRadius = 1.5f;
        [Tooltip("The soft glow around the root (pulses).")]
        public Transform glow;

        public bool Taken { get; private set; }
        public string FlagId => "sweetroot:" + (string.IsNullOrEmpty(rootId) ? name : rootId);
        public bool FlagSet => Taken;

        private Vector3 _glowScale = Vector3.one;
        private float _seed;

        private void OnEnable() { All.Add(this); WorldFlags.Register(this); }
        private void OnDisable() { All.Remove(this); WorldFlags.Unregister(this); }

        private void Awake()
        {
            _seed = Random.value * 10f;
            if (glow != null) _glowScale = glow.localScale;
        }

        private void Update()
        {
            if (Taken) return;
            float t = Time.time + _seed;
            if (glow != null) glow.localScale = _glowScale * (0.85f + 0.15f * Mathf.Sin(t * 2.4f));
            var pc = PlayerController.Instance;
            if (pc == null || pc.Health == null || pc.Health.IsDead) return;
            Vector3 d = pc.transform.position - transform.position;
            if (d.y > 2.6f || d.y < -1.5f) return;
            d.y = 0f;
            if (d.sqrMagnitude < collectRadius * collectRadius) Collect();
        }

        private void Collect()
        {
            Taken = true;
            GameAudio.Play(GameAudio.Sfx.PickupHeart, transform.position, 0.9f, 1.25f);
            GameFX.Notes(transform.position + Vector3.up * 0.3f, new Color(1f, 0.85f, 0.45f), 10);
            int n = Collected, total = All.Count;
            HUD.ShowMessage(n == 1
                ? $"A glowing sweetroot! It smells of honey and moss.  ({n}/{total})"
                : $"Another sweetroot!  ({n}/{total})", 3f);
            Hide();
        }

        public void RestoreFlag()
        {
            if (Taken) return;
            Taken = true;
            Hide();
        }

        // Hide but stay enabled, so the root stays registered for saving and counting.
        private void Hide()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }
    }
}
