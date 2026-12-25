using System;
using System.Text.RegularExpressions;

namespace Kare.BV
{
    // Pure calculations in the exported mesh's local frame (+Z forward, +X right).
    internal static class Motion
    {
        static readonly Regex WheelName = new Regex(@"wheel[ _-]*([lr])[ _-]*0*([1-6])(?:\s*\(clone\))?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        public static int Station(string name)
        {
            var match = WheelName.Match(name ?? "");
            if (!match.Success)
                return -1;
            return (match.Groups[1].Value.Equals("r", StringComparison.OrdinalIgnoreCase) ? 6 : 0)
                + match.Groups[2].Value[0] - '1';
        }
        public static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        public static float Travel(float step, float speed, float dt)
        {
            if (!Finite(step) || dt <= 0 || !Finite(dt) || Math.Abs(step) > 0.3f + 50f * dt)
                return 0;
            if (Finite(speed) && Math.Abs(speed) > .025f && Math.Abs(speed) < 50f)
            {
                // A mirrored source may report the opposite rotation convention.
                if (Math.Abs(step) > .001f && speed * step < 0)
                    speed = -speed;
                return speed * dt;
            }
            return Math.Abs(step) > .00008f ? step : 0;
        }
        public static float ArmDegrees(float y, float z, float lift)
        {
            double radius = Math.Sqrt(y * y + z * z);
            if (radius < .001 || !Finite(lift))
                return 0f;
            double to = y + Math.Max(-.12f, Math.Min(.16f, lift));
            to = Math.Max(-radius + .002, Math.Min(radius - .002, to));
            return (float)((Math.Asin(to / radius) - Math.Asin(y / radius)) * (-Math.Sign(z)) * 180 / Math.PI);
        }
        public static float Roll(float distance, float radius) => distance * (180f / (float)Math.PI) / radius;
        // Bottom run has decreasing V towards +Z. Decreasing V scrolls the texture backwards.
        public static float Phase(float phase, float distance)
        {
            float v = phase + -1.4943f * distance;
            return v - (float)Math.Floor(v);
        }
        public static float Clamp01(float value) => Math.Min(1f, Math.Max(0f, value));

        public struct Blend
        {
            public int a, b;
            public float wa, wb;
            public float Offset(float[] lifts) => wa * lifts[a] + wb * lifts[b];
        }
        public static Blend TrackBlend(float y, float z, float[] stations, float front, float rear)
        {
            int a = 0;
            while (a < 5 && z < stations[a + 1])
                ++a;
            int b = Math.Min(5, a + 1);
            float t = a == b ? 0 : Clamp01((stations[a] - z) / (stations[a] - stations[b]));
            float mask = Clamp01((.59f - y) / .33f) * Clamp01((front - z) / (front - stations[0]))
                * Clamp01((z - rear) / (stations[5] - rear));
            return new Blend { a = a, b = b, wa = mask * (1 - t), wb = mask * t };
        }
    }
}
