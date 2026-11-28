namespace GodsRhythm.Core.Locomotion
{
    /// <summary>
    /// Remembers a button press for a short window so presses made slightly early
    /// (for example during a landing or the end of a roll) are not lost.
    /// </summary>
    public sealed class InputBuffer
    {
        private float _remaining;

        public float Window { get; set; }

        public InputBuffer(float window) { Window = window; }

        public bool IsPending => _remaining > 0f;

        public void Press() => _remaining = Window;

        public void Tick(float dt)
        {
            if (_remaining > 0f) _remaining -= dt;
        }

        /// <summary>Returns true (and clears the press) if a press is pending.</summary>
        public bool Consume()
        {
            if (_remaining <= 0f) return false;
            _remaining = 0f;
            return true;
        }

        public void Clear() => _remaining = 0f;
    }
}
