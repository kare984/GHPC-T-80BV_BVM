using GHPC.Effects;
using UnityEngine;

namespace Kare.BV
{
    // GHPC owns the separation threshold, impulse, colliders and wreck lifetime.
    // The custom rig has a different origin and, on some vehicles, a tilted bearing.
    internal sealed class TurretSeparation
    {
        readonly DetachableParent source;
        readonly GHPC.Unit vehicle;
        readonly Transform pivot, seat, gun, originalParent;
        readonly Vector3 seatedPosition, seatedScale;
        Vector3 offset;
        Quaternion orientation, gunElevation;
        bool released;
        internal bool InFlight { get; private set; }

        internal TurretSeparation(GHPC.Unit owner, DetachableParent part, ExteriorRig rig)
        {
            vehicle = owner;
            source = part;
            originalParent = part.Transform.parent;
            pivot = rig["bone_turret"].joint;
            seat = pivot.parent;
            seatedPosition = pivot.localPosition;
            seatedScale = pivot.localScale;
            gun = rig["bone_gun"].joint;
            RecordPose();
            part.DidDetach += Release;
            if (part.Detached)
                Release();
        }

        // Record after the hull fit, traverse and elevation have all run.
        // DidDetach fires after the native turret has already moved clear.
        internal void RecordPose()
        {
            if (released || !source || !source.Transform || !pivot || !gun)
                return;
            Transform body = source.Transform;
            offset = body.InverseTransformPoint(pivot.position);
            orientation = Quaternion.Inverse(body.rotation) * pivot.rotation;
            gunElevation = gun.localRotation;
        }

        void Release()
        {
            if (released || !pivot || !source || !source.Transform)
                return;
            released = true;
            // A detached turret may unload before Unit.OnDisable runs on the hull.
            // Forward this vehicle's activation only while the native part exists.
            if (vehicle)
            {
                vehicle.ActivationToggled -= source.HandleActivationToggle;
                vehicle.ActivationToggled += ToggleWreck;
            }
            FollowWreck();
        }

        void ToggleWreck(bool active)
        {
            if (source)
                source.HandleActivationToggle(active);
        }

        void FollowWreck()
        {
            pivot.SetParent(source.Transform, true);
            pivot.localPosition = offset;
            pivot.localRotation = orientation;
            if (gun)
                gun.localRotation = gunElevation;
            InFlight = true;
        }

        internal void Sync()
        {
            if (!released || !source || !source.Transform || !pivot)
                return;
            // The after-action viewer reparents a turret for a pre-blast shot.
            bool seated = originalParent && source.Transform.parent == originalParent;
            if (InFlight && seated && seat)
            {
                pivot.SetParent(seat, false);
                pivot.localPosition = seatedPosition;
                pivot.localScale = seatedScale;
                InFlight = false;
            }
            else if (!InFlight && !seated)
                FollowWreck();
        }

        internal void Dispose()
        {
            if (released && vehicle)
            {
                vehicle.ActivationToggled -= ToggleWreck;
                if (source)
                    vehicle.ActivationToggled += source.HandleActivationToggle;
            }
            if (source)
                source.DidDetach -= Release;
            if (InFlight && pivot)
                Object.Destroy(pivot.gameObject);
        }
    }
}
