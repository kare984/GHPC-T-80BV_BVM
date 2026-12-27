using System;
using GHPC;
using GHPC.Effects;
using GHPC.Camera;
using GHPC.Equipment.Optics;
using GHPC.Equipment;
using GHPC.Equipment.Lamps;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
namespace Kare.BV
{
    // Retain the game's illumination switch, electrical damage and light
    // band filter. Do not clone spotlights or reveal IR on a normal camera.
    internal sealed class InfraredLamp
    {
        static readonly System.Reflection.FieldInfo list = AccessTools.Field(typeof(LightBandExclusiveItem), "_lights");
        readonly Vehicle vehicle;
        readonly ExteriorRig rig;
        readonly ExteriorRig.Node head, link;
        readonly Transform socket;
        readonly Vector3 tiePoint, baseVector;
        readonly Renderer filter;
        readonly int pane = -1;
        static readonly int emission = Shader.PropertyToID("_EmissionColor");
        readonly MaterialPropertyBlock glow = new MaterialPropertyBlock();
        bool shining;
        Light source;
        LightRenderMode mode;
        int mask;
        float check;
        Vector3 home;
        Quaternion neutral;
        internal InfraredLamp(Vehicle owner, ExteriorRig model)
        {
            vehicle = owner;
            rig = model;
            if (rig.Variant.Modern)
            {
                head = rig["ex_lantern_04"];
                filter = rig.Mesh("ex_lantern_04").GetComponent<Renderer>();
                pane = Array.FindIndex(filter.sharedMaterials, m => m && m.name.Contains("headlight_ik"));
                socket = new GameObject(rig.Variant.Key + " commander IR glass").transform;
                head.Mount(socket, new Vector3(.38771f, 2.39168f, .181f));
                return;
            }
            head = rig["bone_roll_03"];
            link = rig["bone_roll_02"];
            filter = rig.Mesh("ex_lantern_05").GetComponent<Renderer>();
            if (filter)
                pane = Array.FindIndex(filter.sharedMaterials, m => m && m.name.Contains("luna_filter_glass"));
            var face = new Vector3(.60535f, 1.66171f, 1.44648f);
            tiePoint = head.pivot + new Vector3(-.098f, 0, 0);
            baseVector = tiePoint - link.pivot;
            socket = new GameObject(rig.Variant.Key + " IR glass").transform;
            head.Mount(socket, face);
            // The exported lamp and barrel both slope down in their rest pose.
            // Cancel the art rest offset for the native light's straight axis.
            socket.localRotation = Quaternion.AngleAxis(1.5f, Vector3.right);
        }
        void Bind()
        {
            check = Time.unscaledTime + 1f;
            foreach (var m in vehicle.GetComponentsInChildren<EquipmentManager>(true))
            {
                if (m.AllLamps == null)
                    continue;
                foreach (var info in m.AllLamps)
                {
                    if (info == null || info.Type != LampType.GunnerSpotlight || info.Lamps == null)
                        continue;
                    foreach (var item in info.Lamps)
                    {
                        if (!item || item.ShowInStandard || !item.ShowInNightVision)
                            continue;
                        var lights = list?.GetValue(item) as Light[];
                        if (lights == null)
                            continue;
                        foreach (var l in lights)
                        {
                            if (!l || l.type != LightType.Spot || l.GetComponentInParent<Vehicle>(true) != vehicle)
                                continue;
                            source = l;
                            mode = l.renderMode;
                            mask = l.cullingMask;
                            home = l.transform.localPosition;
                            neutral = l.transform.localRotation;
                            MelonLogger.Msg("[" + rig.Variant.Key + "] LUNA linked to " + head.joint.name + " IR only, range=" + l.range + " power=" + l.intensity);
                            return;
                        }
                    }
                }
            }
        }
        internal void Pose(float pitch)
        {
            if (!socket)
                return;
            if (rig.Variant.Modern)
                return;
            head.Pitch(pitch);
            var parent = link.joint.parent;
            var top = parent.InverseTransformPoint(head.joint.TransformPoint(tiePoint - head.pivot));
            link.Pose(Quaternion.FromToRotation(baseVector, top - link.joint.localPosition));
        }
        void SetLens(bool on)
        {
            if (!filter || pane < 0 || on == shining)
                return;
            // Scope emission to this lamp's filter only. Never change the
            // shared material, the metal enclosure, or another vehicle.
            filter.GetPropertyBlock(glow, pane);
            glow.SetColor(emission, on ? new Color(.9f, .9f, .9f) : Color.black);
            filter.SetPropertyBlock(glow, pane);
            shining = on;
        }
        internal void Step(bool hide)
        {
            if (!socket)
                return;
            if (!source && Time.unscaledTime >= check)
                Bind();
            if (!source)
            {
                SetLens(false);
                return;
            }
            source.transform.SetPositionAndRotation(socket.position + socket.forward * .032f, socket.rotation);
            source.renderMode = LightRenderMode.ForcePixel;
            int target = hide ? 0 : mask;
            if (source.cullingMask != target)
                source.cullingMask = target;
            SetLens(!hide && source.isActiveAndEnabled && target != 0 && CameraManager.Instance &&
                CameraManager.Instance.CurrentLightMode == NightVisionType.Intensifier);
        }
        internal void Release()
        {
            SetLens(false);
            if (source)
            {
                source.cullingMask = mask;
                source.renderMode = mode;
                source.transform.localPosition = home;
                source.transform.localRotation = neutral;
            }
            if (socket)
                UnityEngine.Object.Destroy(socket.gameObject);
        }
    }
}
