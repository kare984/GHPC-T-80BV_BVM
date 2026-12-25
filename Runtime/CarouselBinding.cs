using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC.Weapons;
using GHPC.Weaponry;
using UnityEngine;
using DC = GHPC.Equipment.DestructibleComponent;
using Rack = GHPC.Weapons.AmmoRack;

namespace Kare.BV
{
    internal sealed partial class GameHitBinding
    {
        // Signed art IDs refer to the two source collections, NOT mounts.
        // Positive = body, negative = turret. Each pair is projectile, charge.
        // Use the authored Hull/Turret parent even for split spare storage.
        internal static readonly int[][] PartsByRack ={
            Enumerable.Range(1,28).SelectMany(i=>new[]{-i,i}).ToArray(),
            // Keep the loose pairs in their own stowage clusters.
            new[]{-29,29, -30,32, -31,33, -34,31, -33,34, -35,35, -36,36, -37,37, -32,38, -38,30}
        };
        static string ArtName(int id) => "ammo_" + (id < 0 ? "turret_" : "body_") + Math.Abs(id).ToString("00") + "_xray";
        readonly List<Seat> seats = new List<Seat>(38);
        MainMagazine magazine;
        Transform hub;
        Quaternion rest;
        AmmoCarousel drive;
        float lastAngle = float.NaN;

        void PrepareCarousel()
        {
            var art = view.InteriorArt;
            var rack = art["ammo_rack_turret_xray"].transform;
            drive = magazine.Gun.Feed.Carousel;
            rest = Quaternion.identity;
            hub = new GameObject("BV MZ").transform;
            hub.SetParent(rack.parent, false);
            rack.SetParent(hub, false);
            foreach (int id in PartsByRack[0])
                art[ArtName(id)].transform.SetParent(hub, false);
            Spin();
        }
        void Spin()
        {
            if (!drive || !drive.RotationTransform || !hub)
                return;
            float angle = drive.RotationTransform.localEulerAngles.y;
            if (angle == lastAngle)
                return;
            hub.localRotation = rest * Quaternion.Euler(0, angle, 0);
            lastAngle = angle;
        }

        sealed class Seat
        {
            internal Rack rack;
            internal int index;
            internal Channel round, charge;
            internal MeshRenderer body, bag;
            AmmoStoredVisual current;
            bool initialized;
            internal Vector3 roundCenter, chargeCenter;
            // In GHPC a cluster tests distance between the FlammableItems, not
            // just between their colliders. Keep the inert, masked model roots
            // in their own slots and put the live fire sources at OUR centers.
            static void Follow(Channel ch, Transform root, MeshRenderer art, Vector3 center)
            {
                var item = ch.target;
                if (!item || !root)
                    return;
                // A freshly restowed component sets its own collider in Start.
                // Restore this slot's collision reference once that has happened.
                if (item.ComponentCollision != ch.hit)
                    item.ComponentCollision = ch.hit;
                Vector3 delta = art.transform.TransformPoint(center) - item.transform.position;
                if (delta.sqrMagnitude > 1e-8f)
                    root.position += delta;
            }
            internal void Align()
            {
                if (!current)
                    return;
                Follow(round, current.transform, body, roundCenter);
                Follow(charge, current.ChargeVisual, bag, chargeCenter);
            }
            // The global inspection switch owns enabled. Slot occupancy is
            // independent, so entering X-ray cannot reveal empty cassettes.
            internal void Occupancy(bool occupied)
            {
                body.forceRenderingOff = bag.forceRenderingOff = !occupied;
            }
            internal void Bind()
            {
                if (!rack)
                    return;
                var slot = rack.VisualSlots[index];
                AmmoStoredVisual next = null;
                for (int i = 0; slot && i < slot.childCount; i++)
                {
                    var v = slot.GetChild(i).GetComponent<AmmoStoredVisual>();
                    if (v && !v.Hidden && v.AmmoType != null && v.ChargeVisual)
                    {
                        next = v;
                        break;
                    }
                }
                if (initialized && ReferenceEquals(current, next))
                    return;
                current = next;
                initialized = true;
                DC projectile = null, propellant = null;
                if (next)
                {
                    projectile = next.GetComponentInChildren<DC>(true);
                    propellant = next.ChargeVisual.GetComponentInChildren<DC>(true);
                    if (!projectile || !propellant || projectile == propellant)
                        throw new InvalidDataException("Unpaired BV round in " + rack.name + " #" + index);
                }
                round.Connect(projectile);
                charge.Connect(propellant);
                Occupancy(next != null);
                Align();
            }
        }
        bool reviewing;
        void Review(LoadoutSnapshot pose)
        {
            // A saved review can come from an older rack layout. Missing
            // entries are empty, never index them using a different capacity.
            var rows = pose.AllVisibleRounds;
            int k = 0;
            for (int r = 0; r < PartsByRack.Length; r++)
            {
                var row = r < rows.Length ? rows[r] : null;
                for (int i = 0; i < PartsByRack[r].Length / 2; i++)
                {
                    var s = seats[k++];
                    s.Occupancy(row != null && i < row.Length && row[i].AmmoVisualModel != null);
                }
            }
            reviewing = true;
        }
        void EndReview()
        {
            if (!reviewing || GHPC.AarController.InAar)
                return;
            foreach (var seat in seats)
                seat.Occupancy(seat.round.target != null);
            reviewing = false;
        }
        void BindSeats()
        {
            PrepareCarousel();
            var parts = PartsByRack.SelectMany(a => a);
            if (parts.Distinct().Count() != 76 || parts.Count() != 76)
                throw new InvalidDataException("Duplicate BV cassette part");
            for (int r = 0; r < PartsByRack.Length; r++)
            {
                var rack = magazine.Racks[r];
                int[] ids = PartsByRack[r];
                if (rack.VisualSlots.Count * 2 != ids.Length)
                    throw new InvalidDataException(rack.name);
                for (int i = 0; i < ids.Length / 2; i++)
                {
                    var body = view.InteriorArt[ArtName(ids[2 * i])];
                    var bag = view.InteriorArt[ArtName(ids[2 * i + 1])];
                    if (body.sharedMesh.triangles.Length != 94 * 6 || !(bag.sharedMesh.triangles.Length == 44 * 6 || bag.sharedMesh.triangles.Length == 60 * 6))
                        throw new InvalidDataException(body.name + " / " + bag.name);
                    var seat = new Seat
                    {
                        rack = rack,
                        index = i,
                        round = MeshZone(body, true),
                        charge = MeshZone(bag, true),
                        roundCenter = body.sharedMesh.bounds.center,
                        chargeCenter = bag.sharedMesh.bounds.center,
                        body = body.GetComponent<MeshRenderer>(),
                        bag = bag.GetComponent<MeshRenderer>()
                    };
                    seats.Add(seat);
                    seat.Bind();
                }
                rack.AmmoSetupChanged += StockChanged;
            }
            magazine.Review += Review;
        }
        void StockChanged()
        {
            // Update on the same inventory event as GHPC. This also covers
            // restow, ignition, empty loads and losing a selected cassette.
            foreach (var seat in seats)
                seat.Bind();
        }
        void ReleaseSeats()
        {
            if (magazine)
                magazine.Review -= Review;
            if (magazine && magazine.Racks != null)
                foreach (var rack in magazine.Racks)
                    if (rack)
                        rack.AmmoSetupChanged -= StockChanged;
            seats.Clear();
        }
    }
}
