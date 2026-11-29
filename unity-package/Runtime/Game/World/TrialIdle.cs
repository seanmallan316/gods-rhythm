using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Gentle life for a character trial standing on its plinth: the torso breathes (a small scale swell)
    /// and the head slowly looks from side to side. Parts stay separate child objects so the model can
    /// later be driven by the game's own rig instead.
    /// </summary>
    public sealed class TrialIdle : MonoBehaviour
    {
        public Transform torso;
        public Transform head;
        [Tooltip("Objects that must turn with the head (hair, eyes).")]
        public Transform[] headFollowers;
        [Tooltip("Objects that swell with the breath (cowl, cloak).")]
        public Transform[] breathFollowers;
        public float breathsPerSecond = 0.28f;
        public float breathAmount = 0.012f;
        public float headTurnDegrees = 9f;
        public float headTurnSeconds = 7f;
        public float headNodDegrees = 2f;

        private Vector3 _torsoScale = Vector3.one;
        private Quaternion _headRot = Quaternion.identity;
        private Quaternion[] _followerRot;
        private Vector3[] _breathScale;
        private bool _cached;

        private void OnEnable() { Cache(); }

        private void Cache()
        {
            if (torso != null) _torsoScale = torso.localScale;
            if (head != null) _headRot = head.localRotation;
            int n = headFollowers != null ? headFollowers.Length : 0;
            _followerRot = new Quaternion[n];
            for (int i = 0; i < n; i++) _followerRot[i] = headFollowers[i] != null ? headFollowers[i].localRotation : Quaternion.identity;
            int m = breathFollowers != null ? breathFollowers.Length : 0;
            _breathScale = new Vector3[m];
            for (int i = 0; i < m; i++) _breathScale[i] = breathFollowers[i] != null ? breathFollowers[i].localScale : Vector3.one;
            _cached = true;
        }

        private void OnDisable()
        {
            if (!_cached) return;
            if (torso != null) torso.localScale = _torsoScale;
            if (head != null) head.localRotation = _headRot;
            if (headFollowers != null && _followerRot != null)
                for (int i = 0; i < headFollowers.Length && i < _followerRot.Length; i++)
                    if (headFollowers[i] != null) headFollowers[i].localRotation = _followerRot[i];
            if (breathFollowers != null && _breathScale != null)
                for (int i = 0; i < breathFollowers.Length && i < _breathScale.Length; i++)
                    if (breathFollowers[i] != null) breathFollowers[i].localScale = _breathScale[i];
        }

        private void Update()
        {
            if (!_cached) Cache();
            float t = Time.time;
            float breath = Mathf.Sin(t * breathsPerSecond * Mathf.PI * 2f) * 0.5f + 0.5f;
            var swell = new Vector3(1f + breathAmount * 0.6f * breath, 1f + breathAmount * 0.25f * breath, 1f + breathAmount * breath);
            if (torso != null) torso.localScale = Vector3.Scale(_torsoScale, swell);
            if (breathFollowers != null)
                for (int i = 0; i < breathFollowers.Length && i < _breathScale.Length; i++)
                    if (breathFollowers[i] != null) breathFollowers[i].localScale = Vector3.Scale(_breathScale[i], swell);

            float period = Mathf.Max(0.5f, headTurnSeconds);
            float yaw = Mathf.Sin(t / period * Mathf.PI * 2f) * headTurnDegrees;
            float nod = Mathf.Sin(t / period * Mathf.PI * 2f * 0.61f + 1.3f) * headNodDegrees;
            Quaternion turn = Quaternion.Euler(nod, yaw, 0f);
            if (head != null) head.localRotation = _headRot * turn;
            if (headFollowers != null)
                for (int i = 0; i < headFollowers.Length && i < _followerRot.Length; i++)
                    if (headFollowers[i] != null) headFollowers[i].localRotation = _followerRot[i] * turn;
        }
    }
}
