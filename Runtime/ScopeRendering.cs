using System.Collections.Generic;
using System.Threading;
using GHPC;
using GHPC.Camera;
using GHPC.Player;
using GHPC.Rendering;
using GHPC.Thermals;
using GHPC.Equipment.Optics;
using HarmonyLib;
using MelonLoader;
using Unity.Mathematics;
using UnityEngine;

namespace Kare.BV
{
    // The renderer can pre-collect scenery before suspension and turret motion
    // have reached the optical slots. Match the camera at the render boundary.
    internal static class ScopeRendering
    {
        static CamInfoCaptured pose;
        static int rendererId, frame = -1, lastMiss = -100;

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            var type = AccessTools.TypeByName("GHPC.Rendering.Instancing.InstancedMeshRenderer");
            var capture = type == null ? null : AccessTools.Method(type, "PrepareAndScheduleCollection");
            var cull = type == null ? null : AccessTools.Method(type, "OnCameraPreCull");
            if (capture == null || cull == null ||
                AccessTools.Field(type, "preCollectCameraList")?.FieldType != typeof(List<Camera>) ||
                AccessTools.Field(type, "camInfosCaptured")?.FieldType != typeof(List<CamInfoCapturedSource>))
            {
                MelonLogger.Warning("[T80BV] Scenery snapshot API unavailable");
                return;
            }
            harmony.Patch(capture, postfix: new HarmonyMethod(typeof(ScopeRendering), nameof(Collected)));
            harmony.Patch(cull, prefix: new HarmonyMethod(typeof(ScopeRendering), nameof(BeforeCull)));
            var gather = AccessTools.Method(type, "GetPreCollectCameras");
            if (gather != null)
                harmony.Patch(gather, postfix: new HarmonyMethod(typeof(ScopeRendering), nameof(ReserveMovingCamera)));
            var submit = AccessTools.Method(type, "SubmitCollectedInstances");
            if (submit != null && AccessTools.Field(type, "procThreadHandleDeferredEnd")?.FieldType == typeof(EventWaitHandle))
                harmony.Patch(submit, prefix: new HarmonyMethod(typeof(ScopeRendering), nameof(BeforeSubmit)));
        }

        static bool OwnScope(Camera cam)
        {
            var main = CameraManager.MainCam;
            if (!cam || !main || AarController.InAar)
                return false;
            var slot = CameraSlot.ActiveInstance;
            if (!slot || (main.transform.parent != slot.transform && SosnaFireControl.CommanderControl() == null))
                return false;
            if (cam != main)
            {
                // A linked thermal pass is normally on demand. If it was
                // queued earlier, collect it again at its own render boundary.
                var flir = FLIRCamera.Instance;
                if (slot.VisionType != NightVisionType.Thermal || !flir || flir.gameObject != cam.gameObject)
                    return false;
            }
            var input = PlayerInput.Instance;
            if (!input || input.IsMapActive)
                return false;
            var binding = slot.GetComponentInParent<VisualBinding>(true);
            return binding && binding.isActiveAndEnabled && binding.UsesScope(slot, input.CurrentPlayerUnit);
        }

        static void Collected(MonoBehaviour __instance, Camera __0, List<CamInfoCapturedSource> ___camInfosCaptured)
        {
            var cam = CameraManager.MainCam;
            if (!cam || (__0 && __0 != cam))
                return;
            frame = -1;
            foreach (var source in ___camInfosCaptured)
            {
                if (source.camera != cam)
                    continue;
                pose = source.camInfoCaptured;
                frame = Time.frameCount;
                rendererId = __instance.GetInstanceID();
                break;
            }
        }

        static bool Matches(MonoBehaviour renderer, Camera cam)
        {
            if (frame != Time.frameCount || rendererId != renderer.GetInstanceID() || pose.instanceID != cam.GetInstanceID() ||
                pose.aspect != cam.aspect || pose.fieldOfView != cam.fieldOfView || pose.cullingMask != cam.cullingMask ||
                pose.nearClipPlane != cam.nearClipPlane || pose.farClipPlane != cam.farClipPlane)
                return false;

            // Match the native component-sum comparison, including q == -q.
            // Quaternion.Angle rounds very small but visible turns to zero.
            const float limit = .000999f;
            var t = cam.transform;
            float3 location = t.position;
            quaternion aim = t.rotation;
            return math.csum(math.abs(location - pose.position)) < limit &&
                (math.csum(math.abs(aim.value - pose.rotation.value)) < limit ||
                 math.csum(math.abs(aim.value + pose.rotation.value)) < limit);
        }

        // Once a moving eye has needed a correction, let the renderer gather
        // it once, at its final position. Periodically retry the fast path so
        // a stationary player gets asynchronous pre-collection back.
        static void ReserveMovingCamera(List<Camera> ___preCollectCameraList)
        {
            if (Time.frameCount - lastMiss > 12)
                return;
            var cam = CameraManager.MainCam;
            if (OwnScope(cam))
                while (___preCollectCameraList.Remove(cam))
                {
                }
        }

        static void BeforeCull(MonoBehaviour __instance, Camera __0, List<Camera> ___preCollectCameraList)
        {
            if (!OwnScope(__0) || Matches(__instance, __0) || !___preCollectCameraList.Contains(__0))
                return;
            if (__0 == CameraManager.MainCam)
                lastMiss = Time.frameCount;
            // The native backup list may have inserted this camera a second time.
            // A missing entry requests a fresh native pass for this camera only.
            while (___preCollectCameraList.Remove(__0))
            {
            }
        }

        static void BeforeSubmit(Camera __0, EventWaitHandle ___procThreadHandleDeferredEnd)
        {
            // The game's own wait is inside its dictionary enumeration. Finish
            // deferred mesh registrations first, only when using our gunner view.
            if (OwnScope(__0))
                ___procThreadHandleDeferredEnd.WaitOne(100);
        }
    }
}
