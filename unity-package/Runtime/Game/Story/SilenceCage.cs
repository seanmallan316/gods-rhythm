using GodsRhythm.Core.Combat;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A cage of silence: a grey orb prison hovering beside the dormant Grey Warden, banded with dark
    /// meridians of hush and circled by little orbs of silence. Whoever is inside hangs still and grey.
    /// The staff can't break it (it hums a dull note back); when the Warden's song is restored
    /// <see cref="ChapterOne"/> calls <see cref="Open"/> and it bursts in a ring of colour.
    /// </summary>
    public sealed class SilenceCage : MonoBehaviour, IHittable
    {
        [Tooltip("Where the prisoner is held (a child inside the orb).")]
        public Transform slot;
        [Tooltip("The pale outer shell (pulses on the beat).")]
        public Transform shell;
        [Tooltip("The dark bands of silence (turn slowly).")]
        public Transform bars;
        [Tooltip("Small orbs circling the cage.")]
        public Transform[] orbiters = new Transform[0];
        public float orbitRadius = 1.6f;
        public float hoverAmount = 0.12f;

        /// <summary>True once the cage has burst.</summary>
        public bool IsOpen { get; private set; }
        /// <summary>The cage is visible and holding (or ready to hold) someone.</summary>
        public bool IsShown => gameObject.activeInHierarchy && !IsOpen;

        private Vector3 _shellScale = Vector3.one, _barsScale = Vector3.one, _barsPos;
        private float _openT = -1f;
        private float _hintAt;
        private int _lastBeat = -1;
        private float _pulse;
        private Transform _prisoner;
        private Vector3 _orbBase;

        private void Awake()
        {
            if (shell != null) _shellScale = shell.localScale;
            if (bars != null) { _barsScale = bars.localScale; _barsPos = bars.localPosition; }
            _orbBase = slot != null ? slot.localPosition : Vector3.up * 1.1f;
        }

        /// <summary>Shows or hides the cage (closed, intact).</summary>
        public void Show(bool show)
        {
            if (show)
            {
                IsOpen = false;
                _openT = -1f;
                if (shell != null) { shell.gameObject.SetActive(true); shell.localScale = _shellScale; }
                if (bars != null) { bars.gameObject.SetActive(true); bars.localScale = _barsScale; bars.localPosition = _barsPos; }
                foreach (var o in orbiters) if (o != null) o.gameObject.SetActive(true);
            }
            gameObject.SetActive(show);
        }

        /// <summary>Puts someone inside (they are moved to the slot each frame until released).</summary>
        public void Hold(Transform prisoner)
        {
            _prisoner = prisoner;
            if (prisoner != null && slot != null) prisoner.position = slot.position + Vector3.down * 0.5f;
        }

        /// <summary>Releases whoever is inside and returns them (or null).</summary>
        public Transform Release()
        {
            var p = _prisoner;
            _prisoner = null;
            return p;
        }

        /// <summary>Bursts the cage with a ring of colour. The prisoner stays put until <see cref="Release"/>.</summary>
        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            _openT = 0f;
            Vector3 c = Centre;
            GameAudio.Play(GameAudio.Sfx.Restore, c, 1f, 1.1f);
            GameAudio.Play(GameAudio.Sfx.HuskFreed, c, 0.9f, 1.3f);
            GameFX.ColourBurst(c, GameFX.HelixPalette(), 60);
            GameFX.Ring(c + Vector3.down * 0.9f, new Color(1f, 0.85f, 0.45f), 7f, 60, 0.4f);
            GameFX.Notes(c, new Color(1f, 0.95f, 0.8f), 12);
            ThirdPersonCamera.Instance?.Shake(0.15f);
        }

        private Vector3 Centre => (slot != null ? slot.position : transform.position + Vector3.up * 1.1f);

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            if (_openT >= 0f)
            {
                _openT += dt;
                float u = Mathf.Clamp01(_openT / 0.6f);
                if (shell != null) shell.localScale = _shellScale * (1f + 0.8f * u) * (1f - u * u);
                if (bars != null) bars.localScale = _barsScale * (1f + 1.5f * u) * (1f - u);
                foreach (var o in orbiters)
                    if (o != null) o.position += (o.position - Centre).normalized * dt * 9f;
                if (_openT > 0.65f)
                {
                    if (shell != null) shell.gameObject.SetActive(false);
                    if (bars != null) bars.gameObject.SetActive(false);
                    foreach (var o in orbiters) if (o != null) o.gameObject.SetActive(false);
                    _openT = -1f;
                }
                HoldPrisoner(t);
                return;
            }
            if (IsOpen) { HoldPrisoner(t); return; }

            // Pulse on the beat: the shell swells a touch, like a held breath.
            var s = GameSession.Instance;
            int beat = s != null && s.Beat != null ? s.Beat.BeatIndex : Mathf.FloorToInt(t / 0.625f);
            if (beat != _lastBeat) { _lastBeat = beat; _pulse = 1f; }
            _pulse = Mathf.MoveTowards(_pulse, 0f, dt * 3f);
            float hover = Mathf.Sin(t * 1.3f) * hoverAmount;
            if (shell != null)
            {
                shell.localScale = _shellScale * (1f + 0.05f * _pulse);
                shell.localPosition = new Vector3(shell.localPosition.x, _orbBase.y + hover, shell.localPosition.z);
            }
            if (bars != null)
            {
                bars.localRotation = Quaternion.Euler(0f, t * 14f, Mathf.Sin(t * 0.5f) * 6f);
                bars.localPosition = _barsPos + Vector3.up * hover;
            }
            for (int i = 0; i < orbiters.Length; i++)
            {
                var o = orbiters[i];
                if (o == null) continue;
                float a = t * 0.9f + i * Mathf.PI * 2f / Mathf.Max(1, orbiters.Length);
                float y = Mathf.Sin(t * 1.7f + i * 1.3f) * 0.45f;
                o.localPosition = _orbBase + new Vector3(Mathf.Cos(a) * orbitRadius, y, Mathf.Sin(a) * orbitRadius);
            }
            HoldPrisoner(t);
        }

        private void HoldPrisoner(float t)
        {
            if (_prisoner == null || slot == null) return;
            // Hangs inside, turning slowly and bobbing with the orb.
            _prisoner.position = slot.position + Vector3.down * 0.5f + Vector3.up * (Mathf.Sin(t * 1.3f) * hoverAmount);
            _prisoner.rotation = Quaternion.Euler(0f, t * 10f, 0f);
        }

        public bool TakeHit(int damage, Vector3 from, SwingInfo swing, out bool killed)
        {
            killed = false;
            if (IsOpen) return false;
            Vector3 c = Centre;
            GameAudio.Play(GameAudio.Sfx.ShieldBlock, c, 0.7f, 0.6f);
            GameFX.Sparks(c, from, new Color(0.6f, 0.6f, 0.68f), 10, 4f);
            if (Time.time > _hintAt)
            {
                _hintAt = Time.time + 5f;
                HUD.ShowMessage("The cage swallows the blow. Only a restored song can break the silence holding it.", 3f);
            }
            return true;
        }
    }
}
