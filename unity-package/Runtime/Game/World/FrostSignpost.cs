using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A carved signpost that "reads itself": when Asa walks up to it (on foot) its message shows once per
    /// approach. Used for the quest-free hint at the home dock pointing to the Frostcrown Isles, and the
    /// welcome sign on the isles' own dock.
    /// </summary>
    public sealed class FrostSignpost : MonoBehaviour
    {
        [TextArea] public string message = "";
        public float readRadius = 2.6f;
        public float messageSeconds = 5f;

        private bool _inside;
        private float _next;

        private void Update()
        {
            if (Time.time < _next) return;
            _next = Time.time + 0.2f;
            var pc = PlayerController.Instance;
            if (pc == null || TitleScreen.Active || string.IsNullOrEmpty(message)) { _inside = false; return; }
            Vector3 d = pc.transform.position - transform.position;
            d.y = 0f;
            bool inside = !pc.IsOnBoat && d.sqrMagnitude < readRadius * readRadius && Mathf.Abs(pc.transform.position.y - transform.position.y) < 3f;
            if (inside && !_inside) HUD.ShowMessage(message, messageSeconds);
            _inside = inside;
        }
    }
}
