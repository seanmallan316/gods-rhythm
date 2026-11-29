using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Marks a collider the camera may pass through (a house interior's walls). Only used while
    /// <see cref="ThirdPersonCamera.Indoors"/> is on: the walls are one-sided, so a camera outside them looks
    /// into the room like a doll's house.
    /// </summary>
    public sealed class CameraPassThrough : MonoBehaviour { }
}
