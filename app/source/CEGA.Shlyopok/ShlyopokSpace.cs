using UnityEngine;

namespace Cega.Shlyopok
{
    // V6 coordinates use +Z for the face and +Y for up.
    // Maxwell's animated mesh uses -X for the face and +Z for up.
    internal static class ShlyopokSpace
    {
        internal static Vector3 Point(float x, float y, float z)
        {
            return new Vector3(.056f - .700f * z, -.0057f - 1.030f * x, -.0070f + .830f * y);
        }

        internal static Vector3 Normal(float x, float y, float z)
        {
            // Inverse transpose of the linear part of Point.
            return new Vector3(-z / .700f, -x / 1.030f, y / .830f).normalized;
        }
    }
}
