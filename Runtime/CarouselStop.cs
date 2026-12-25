using GHPC;
using GHPC.Weapons;
using UnityEngine;

namespace Kare.BV
{
    // Native counterclockwise travel can end with the last positive angle
    // applied in reverse. Resolve the final pose on this instance only.
    // No changes to the chosen slot, movement, acceleration or reload timer.
    internal sealed class CarouselStop
    {
        readonly AmmoCarousel carousel;
        internal CarouselStop(AmmoCarousel own)
        {
            carousel = own;
            own.FinishedRotation += Seat;
        }
        internal void Release()
        {
            if (carousel)
                carousel.FinishedRotation -= Seat;
        }
        void Seat()
        {
            if (!carousel || !carousel.RotationTransform || carousel.IsRotatingNow || AarController.InAar ||
                carousel.Capacity != MagazinePlan.ReadyCapacity)
                return;
            int slot = carousel.CurrentSlotIndex;
            if (slot < 0 || slot >= carousel.Capacity)
                return;
            float goal = carousel.LocalAngleOffset + (carousel.SlotsGoClockwise ? -1 : 1) * slot * carousel.SlotAngleInterval;
            var axis = carousel.RotationTransform;
            float delta = Mathf.DeltaAngle(axis.localEulerAngles.y, goal);
            if (Mathf.Abs(delta) > .0001f)
                axis.Rotate(0, delta, 0);
        }
    }
}
