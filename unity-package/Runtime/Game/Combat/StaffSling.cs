using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Where Asa's staff rides when it is put away: slung diagonally across his back, crystal up behind his
    /// right shoulder and the pommel down by his left hip, held by the leather loops of his sling strap.
    /// The values are in the space of Asa's "Body" (so the staff follows every lean, bob and swim stroke).
    /// The scene builder places the sling's loops from the same numbers, so they always line up.
    /// </summary>
    public static class StaffSling
    {
        /// <summary>Staff shaft direction on the back (pommel -> crystal), Body space.</summary>
        public static readonly Vector3 Axis = new Vector3(0.44f, 0.88f, -0.16f).normalized;
        /// <summary>The point on the back the middle of the shaft rests against, Body space.</summary>
        public static readonly Vector3 Centre = new Vector3(0.0f, 0.6f, -0.215f);
        /// <summary>Distance along the staff (its local Z, from the grip) that sits at <see cref="Centre"/>.</summary>
        public const float CentreAlongStaff = 0.42f;
        /// <summary>Positions along the staff (local Z) where the two sling loops hold it.</summary>
        public static readonly float[] LoopsAlongStaff = { 0.24f, 0.58f };

        /// <summary>The staff's local rotation inside Body when slung (its +Z runs along <see cref="Axis"/>).</summary>
        public static Quaternion Rotation => Quaternion.LookRotation(Axis, Vector3.back);
        /// <summary>The staff's local position (its grip / origin) inside Body when slung.</summary>
        public static Vector3 Position => Centre - Axis * CentreAlongStaff;
        /// <summary>A point on the slung staff's shaft, Body space.</summary>
        public static Vector3 PointAlong(float z) => Position + Axis * z;
    }
}
