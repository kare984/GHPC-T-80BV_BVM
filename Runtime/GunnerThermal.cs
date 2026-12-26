using GHPC;
using GHPC.Camera;
using GHPC.Thermals;
using GHPC.Equipment.Optics;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using MelonLoader;

namespace Kare.BV
{
    // Use the scene's actual thermal renderer. CameraSlot supplies the override
    // when the player switches channels. Never apply a global quality change.
    internal sealed class GunnerThermal
    {
        readonly CameraSlot day, eye;
        readonly NightVisionType vision;
        readonly bool onlyNight, custom, mechanical, polarity;
        readonly int w, h;
        readonly float blur, vibrationBlur, vibrationShake;
        OpticAlignment alignment;
        bool azimuth, elevation;
        readonly Quaternion localRotation;
        readonly float defaultFov;
        readonly float[] otherFovs;
        readonly bool aspect, freeZoom, wrap;
        readonly FilterMode filtering;
        readonly Material blit;
        UsableOptic optic;
        readonly PostProcessVolume green;
        PostProcessVolume alt;
        readonly float weight;
        int width, height;

        internal GunnerThermal(CameraSlot sight, CameraSlot alternate)
        {
            day = sight;
            eye = alternate;
            vision = eye.VisionType;
            onlyNight = day.NightSightAtNightOnly;
            custom = eye.OverrideFLIRResolution;
            w = eye.FLIRWidth;
            h = eye.FLIRHeight;
            filtering = eye.FLIRFilterMode;
            mechanical = eye.DoMechanicalFLIR;
            blit = eye.FLIRBlitMaterialOverride;
            polarity = eye.CanToggleFlirPolarity;
            blur = eye.BaseBlur;
            vibrationBlur = eye.VibrationBlurScale;
            vibrationShake = eye.VibrationShakeMultiplier;
            localRotation = eye.transform.localRotation;
            green = eye.GetComponentInChildren<PostProcessVolume>(true);
            if (green)
            {
                weight = green.weight;
                green.weight = 0;
            }
            day.NightSightAtNightOnly = false;
            // Let GHPC handle each channel's input, including fine and end-stop zoom.
            // Copy the day lens range without sharing mutable camera settings.
            defaultFov = eye.DefaultFov;
            otherFovs = eye.OtherFovs;
            aspect = eye.fovAspect;
            freeZoom = eye.AllowFreeZoom;
            wrap = eye.WrapFovLevels;
            if (eye.FovIndex > (day.OtherFovs?.Length ?? 0))
                eye.CycleZoom(false, true);
            eye.DefaultFov = day.DefaultFov;
            eye.OtherFovs = (float[])day.OtherFovs?.Clone();
            eye.fovAspect = day.fovAspect;
            eye.AllowFreeZoom = day.AllowFreeZoom;
            eye.WrapFovLevels = day.WrapFovLevels;
            eye.VisionType = NightVisionType.Thermal;
            eye.CanToggleFlirPolarity = true;
            eye.DoMechanicalFLIR = false;
            eye.FLIRBlitMaterialOverride = null;
            eye.FLIRFilterMode = FilterMode.Bilinear;
            // The thermal sensor's pixel grid defines the image quality.
            // Do not add the former night tube's driving blur or shake.
            eye.VibrationBlurScale = 0f;
            eye.VibrationShakeMultiplier = 0f;
            eye.BaseBlur = 0;
            Step();
            MelonLogger.Msg("[T80BV] gunner FLIR linked " + (eye.OverrideFLIRResolution ? eye.FLIRWidth + "x" + eye.FLIRHeight : "native") + " polarity=dual");
        }
        void RestoreOptic()
        {
            if (!optic)
                return;
            optic.Alignment = alignment;
            optic.RotateAzimuth = azimuth;
            optic.RotateElevation = elevation;
            optic.AltNightPost = alt;
        }

        internal void Step()
        {
            if (!eye)
                return;
            // UsableOptic registers with the slot in Start. Its component
            // can be on a different object from the CameraSlot transform.
            var registered = eye.PairedOptic;
            if (registered && registered != optic)
            {
                RestoreOptic();
                optic = registered;
                alignment = optic.Alignment;
                azimuth = optic.RotateAzimuth;
                elevation = optic.RotateElevation;
                alt = optic.AltNightPost;
                optic.AltNightPost = null;
            }
            var reference = day ? day.PairedOptic : null;
            if (optic && reference && optic.FCS && reference.FCS == optic.FCS)
            {
                optic.Alignment = reference.Alignment;
                optic.RotateAzimuth = reference.RotateAzimuth;
                optic.RotateElevation = reference.RotateElevation;
            }
            int sw = Screen.width, sh = Screen.height;
            if (width == sw && height == sh)
                return;
            width = sw;
            height = sh;
            int rows = Settings.ThermalHeight;
            eye.OverrideFLIRResolution = rows > 0;
            eye.FLIRHeight = rows > 0 ? Mathf.Min(rows, sh) : sh;
            eye.FLIRWidth = Mathf.Max(1, Mathf.RoundToInt(eye.FLIRHeight * (float)sw / Mathf.Max(1, sh)));
            if (eye.IsActive && FLIRCamera.Instance)
            {
                var flir = FLIRCamera.Instance;
                flir.WidthOverride = eye.OverrideFLIRResolution ? eye.FLIRWidth : (int?)null;
                flir.HeightOverride = eye.OverrideFLIRResolution ? eye.FLIRHeight : (int?)null;
            }
        }
        internal void Release()
        {
            if (day)
                day.NightSightAtNightOnly = onlyNight;
            if (green)
                green.weight = weight;
            RestoreOptic();
            if (!eye)
                return;
            if (eye.FovIndex > (otherFovs?.Length ?? 0))
                eye.CycleZoom(false, true);
            eye.DefaultFov = defaultFov;
            eye.OtherFovs = otherFovs;
            eye.fovAspect = aspect;
            eye.AllowFreeZoom = freeZoom;
            eye.WrapFovLevels = wrap;
            eye.VisionType = vision;
            eye.OverrideFLIRResolution = custom;
            eye.FLIRWidth = w;
            eye.FLIRHeight = h;
            eye.FLIRFilterMode = filtering;
            eye.DoMechanicalFLIR = mechanical;
            eye.FLIRBlitMaterialOverride = blit;
            eye.CanToggleFlirPolarity = polarity;
            eye.transform.localRotation = localRotation;
            eye.VibrationBlurScale = vibrationBlur;
            eye.VibrationShakeMultiplier = vibrationShake;
            eye.BaseBlur = blur;
        }
    }
}
