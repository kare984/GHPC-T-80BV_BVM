using System;
using System.IO;
using UnityEngine;

namespace Kare.BV
{
    [Serializable]
    internal sealed class ArenaSpeedBand
    {
        public float minimum, maximum, chancePercent;
        public ArenaSpeedBand(float a, float b, float p)
        {
            minimum = a;
            maximum = b;
            chancePercent = p;
        }
    }

    [Serializable]
    internal sealed class ArenaMSettings
    {
        public bool enabled = true, effects = true;
        public string mode = "Range";
        public float horizontalHalfAngle = 45, verticalHalfAngle = 45, verticalCenterElevation = 0;
        public float minimumSpeed = 70, maximumSpeed = 1800;
        public ArenaSpeedBand[] bands =
        {
            new ArenaSpeedBand(200, 1000, 100),
            new ArenaSpeedBand(1000, 1500, 75),
            new ArenaSpeedBand(1500, 2000, 50)
        };
        public float detectionRadius = 50, interceptRadius = 12, maximumMissDistance = 3, minimumCaliberMm = 35;
        [Newtonsoft.Json.JsonIgnore]
        public float launchLeadSeconds = .06f;
        internal static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        internal void Validate()
        {
            if (mode != "Range" && mode != "Bands")
                throw new InvalidDataException("mode must be Range or Bands");
            if (!Finite(horizontalHalfAngle) || horizontalHalfAngle <= 0 || horizontalHalfAngle > 180 || !Finite(verticalHalfAngle) || verticalHalfAngle <= 0 || verticalHalfAngle > 180)
                throw new InvalidDataException("Half angles must be >0 and <=180");
            if (!Finite(verticalCenterElevation) || verticalCenterElevation - verticalHalfAngle < -90 || verticalCenterElevation + verticalHalfAngle > 90)
                throw new InvalidDataException("Elevation bounds must remain inside -90..90 degrees");
            if (!Finite(detectionRadius) || detectionRadius < interceptRadius || detectionRadius > 200 || !Finite(interceptRadius) || interceptRadius < 3 || interceptRadius > 100 || !Finite(maximumMissDistance) || maximumMissDistance <= 0 || maximumMissDistance > interceptRadius || !Finite(minimumCaliberMm) || minimumCaliberMm < 0 || !Finite(launchLeadSeconds) || launchLeadSeconds < 0 || launchLeadSeconds > .25f)
                throw new InvalidDataException("Invalid detection/interception geometry/caliber/lead");
            // Only the selected speed scheme is validated and evaluated.
            if (mode == "Range")
            {
                if (!Finite(minimumSpeed) || !Finite(maximumSpeed) || minimumSpeed < 0 || maximumSpeed <= minimumSpeed)
                    throw new InvalidDataException("Invalid Range speed bounds");
            }
            else
            {
                if (bands == null || bands.Length != 3)
                    throw new InvalidDataException("Bands requires exactly three bands");
                for (int i = 0; i < 3; i++)
                {
                    var b = bands[i];
                    if (b == null || !Finite(b.minimum) || !Finite(b.maximum) || !Finite(b.chancePercent) || b.minimum < 0 || b.maximum <= b.minimum || b.chancePercent < 0 || b.chancePercent > 100 || (i > 0 && b.minimum < bands[i - 1].maximum))
                        throw new InvalidDataException("Invalid or overlapping speed band " + (i + 1));
                }
            }
        }

        internal float Chance(float speed)
        {
            if (!Finite(speed) || speed < 0)
                return 0;
            if (mode == "Range")
                return speed >= minimumSpeed && speed <= maximumSpeed ? 1 : 0;
            if (mode != "Bands")
                return 0;
            for (int i = 0; i < bands.Length; i++)
            {
                var b = bands[i];
                if (speed >= b.minimum && (speed < b.maximum || (i == bands.Length - 1 && speed == b.maximum)))
                    return b.chancePercent / 100f;
            }

            return 0;
        }
    }

    internal static class ArenaSettings
    {
        internal static ArenaMSettings Current = new ArenaMSettings();
        internal static string Serialize(ArenaMSettings config) => Newtonsoft.Json.JsonConvert.SerializeObject(config, Newtonsoft.Json.Formatting.Indented);
        static string stamp;
        static float next;
        static string lastError;
        internal static void Refresh()
        {
            if (Time.unscaledTime < next)
                return;
            next = Time.unscaledTime + 2;
            try
            {
                var config = RemotePreferences.Arena();
                var now = Serialize(config);
                if (now == stamp)
                    return;
                Current = config;
                stamp = now;
                lastError = null;
                MelonLoader.MelonLogger.Msg("[ARENA_M_CONFIG] mode=" + config.mode + " horizontalHalfAngle=" + config.horizontalHalfAngle + " elevationMin=" + (config.verticalCenterElevation - config.verticalHalfAngle) + " elevationMax=" + (config.verticalCenterElevation + config.verticalHalfAngle) + "");
            }
            catch (Exception e)
            {
                if (e.Message != lastError)
                {
                    lastError = e.Message;
                    MelonLoader.MelonLogger.Msg("[ARENA_M_CONFIG] retained last valid settings: " + e.Message);
                }
            }
        }
    }
}
