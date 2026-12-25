using UnityEngine;
namespace Kare.BV
{
    // Independent upper and lower shock pivots. The rod slides inside the sleeve.
    internal sealed class Coupler
    {
        readonly ExteriorRig.Node moving, fixedEnd, arm;
        readonly Vector3 rest;
        internal Coupler(ExteriorRig.Node a, ExteriorRig.Node b, ExteriorRig.Node c)
        {
            moving = a;
            fixedEnd = b;
            arm = c;
            rest = a.pivot - b.pivot;
        }
        internal void Update(Vector3 shift, float angle)
        {
            Vector3 rod = arm.pivot + Quaternion.AngleAxis(angle, Vector3.right) * (moving.pivot - arm.pivot) - fixedEnd.pivot;
            float a = Vector3.SignedAngle(rest, rod, Vector3.right);
            fixedEnd.Pitch(a);
            moving.Pitch(a - angle);
        }
    }
}
