using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace Kare.BV
{
    // Optical artwork is drawn on the display side of the FLIR sensor.
    // The centre grid follows angular zoom, the instrument strip stays fixed.
    internal sealed class SightDisplay
    {
        static Vector4[][][] drawings;
        static readonly float[][] rows = new float[3][];
        static void ReadDrawings()
        {
            if (drawings != null)
                return;
            var plates = new Vector4[2][][];
            using (var stream = typeof(SightDisplay).Assembly.GetManifestResourceStream("BV42.bytes"))
            using (var r = new BinaryReader(stream))
            {
                if (new string(r.ReadChars(4)) != "BV42")
                    throw new InvalidDataException("1G42 signature");
                foreach (int i in new[] { 0, 1 })
                {
                    var plate = plates[i] = new Vector4[9][];
                    for (int j = 0; j < plate.Length; j++)
                    {
                        int n = r.ReadInt32();
                        if (n < 1 || n > 500)
                            throw new InvalidDataException("1G42 strokes");
                        var group = plate[j] = new Vector4[n];
                        for (int k = 0; k < n; k++)
                            group[k] = new Vector4(r.ReadSingle(), -r.ReadSingle(), r.ReadSingle(), -r.ReadSingle());
                    }
                }
                for (int i = 0; i < 3; i++)
                {
                    int n = r.ReadInt32();
                    if (n < 2 || n > 50)
                        throw new InvalidDataException("1G42 scale");
                    var row = rows[i] = new float[n];
                    for (int j = 0; j < n; j++)
                        row[j] = r.ReadSingle();
                }
            }
            drawings = plates;
        }
        static float Deflection(float range, int row)
        {
            if (row < 0 || row >= rows.Length || !(range > 0))
                return 0;
            var points = rows[row];
            float index = Mathf.Min(range / (row == 0 ? 200f : 100f), points.Length - 1);
            int low = Mathf.Min((int)index, points.Length - 2);
            return Mathf.Lerp(points[low], points[low + 1], index - low);
        }
        Canvas canvas;
        SightLayer centre, scales, meter;
        int width, height, plate = -1;
        bool illuminated;
        float scale;
        SightLayer Layer(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)) { layer = 5 };
            go.transform.SetParent(canvas.transform, false);
            var layer = go.AddComponent<SightLayer>();
            layer.raycastTarget = false;
            return layer;
        }
        void Build()
        {
            ReadDrawings();
            var top = new GameObject("BV 1A33", typeof(RectTransform), typeof(Canvas)) { layer = 5 };
            canvas = top.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100;
            centre = Layer("1G42 grid");
            scales = Layer("1G42 range scales");
            meter = Layer("1A33 indicators");
            width = -1;
        }
        internal void Show(float fov, float range, bool thermal, int row, float reported, bool invalid, bool ready, bool lit)
        {
            if (Screen.width <= 0 || Screen.height <= 0 || !(fov > 0f))
            {
                Hide();
                return;
            }
            if (!canvas)
                Build();
            if (!canvas.gameObject.activeSelf)
                canvas.gameObject.SetActive(true);
            float s = Screen.height / (2000f * Mathf.Tan(.5f * fov * Mathf.Deg2Rad));
            int idx = thermal ? 1 : 0;
            if (width != Screen.width || height != Screen.height || plate != idx || illuminated != lit || Mathf.Abs(s - scale) > .002f)
            {
                width = Screen.width;
                height = Screen.height;
                scale = s;
                plate = idx;
                illuminated = lit;
                var size = new Vector2(width, height);
                var ink = drawings[idx];
                float instrument = Mathf.Min(height / 136f, width / 167f);
                centre.Setup(ink, 0, s, size, thermal, lit);
                scales.Setup(ink, 1, instrument, size, thermal, lit);
                meter.Setup(ink, 2, instrument, size, thermal, lit);
            }
            meter.SetReading(Mathf.Clamp(Mathf.RoundToInt(reported), 0, 9999), invalid, ready, row);
            scales.SetOffset(Deflection(range, row));
        }
        internal void Hide()
        {
            if (canvas && canvas.gameObject.activeSelf)
                canvas.gameObject.SetActive(false);
        }
        internal void Release()
        {
            Hide();
            if (canvas)
                UnityEngine.Object.Destroy(canvas.gameObject);
            canvas = null;
        }
    }

    internal sealed partial class SightLayer : Graphic
    {
        Vector4[][] ink;
        float scale, offset;
        int layerIndex, reading, row;
        bool invalid, ready, thermal, lit;
        internal void Setup(Vector4[][] groups, int index, float s, Vector2 size, bool flir, bool lit)
        {
            ink = groups;
            scale = s;
            layerIndex = index;
            thermal = flir;
            this.lit = lit;
            rectTransform.sizeDelta = size;
            rectTransform.anchoredPosition = Vector2.zero;
            SetVerticesDirty();
        }
        internal void SetOffset(float value)
        {
            if (Mathf.Abs(offset - value) < .0001f)
                return;
            offset = value;
            SetVerticesDirty();
        }
        internal void SetReading(int value, bool error, bool loaded, int index)
        {
            if (value == reading && invalid == error && ready == loaded && row == index)
                return;
            reading = value;
            invalid = error;
            ready = loaded;
            row = index;
            SetVerticesDirty();
        }
        static void Strip(VertexHelper v, int i)
        {
            v.AddTriangle(i, i + 1, i + 2);
            v.AddTriangle(i + 2, i + 1, i + 3);
        }
        static void Pair(VertexHelper v, Vector2 a, Vector2 b, Color32 color)
        {
            v.AddVert(a, color, Vector2.zero);
            v.AddVert(b, color, Vector2.zero);
        }
        void Line(VertexHelper v, Vector2 a, Vector2 b, Color32 ink, float radius)
        {
            Vector2 d = (b - a).normalized;
            var n = new Vector2(-d.y, d.x);
            a -= d * radius * .44f;
            b += d * radius * .44f;
            Vector2 outside = n * (radius + .54f), inside = n * (radius - .52f);
            int first = v.currentVertCount;
            var clear = ink;
            clear.a = 0;
            Pair(v, a - outside, b - outside, clear);
            Pair(v, a - inside, b - inside, ink);
            Pair(v, a + inside, b + inside, ink);
            Pair(v, a + outside, b + outside, clear);
            Strip(v, first);
            Strip(v, first + 2);
            Strip(v, first + 4);
        }
        // The first group is a set of digits, not one vertical stroke.
        // Cull a whole glyph at once when it crosses the LED bezel.
        static readonly float[] bottom = { 2.006f, 3.981f, 6.697f, 10.594f, 15.472f, 21.931f, 30.022f, 39.728f };
        static float VisibleNumeral(float span)
        {
            for (int i = bottom.Length - 1; i >= 0; i--)
                if (span >= bottom[i])
                    return bottom[i];
            return 0;
        }
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            if (ink == null)
                return;
            if (layerIndex == 2)
            {
                if (!thermal)
                    Aperture(v);
                Indicators(v);
                return;
            }
            var light = new Color32(245, 247, 238, 235);
            var dark = new Color32(7, 9, 8, 243);
            if (lit && !thermal)
                light = new Color32(255, 61, 37, 249);
            float h = Mathf.Min(rectTransform.rect.height, rectTransform.rect.width * .73f);
            float clear = -.352f * h;
            float lastDigit = VisibleNumeral(-clear / scale);
            float w = Mathf.Clamp(scale * (layerIndex == 0 ? .099f : .081f), .57f, 1.41f);
            Vector2 edge = rectTransform.rect.size * .5f + Vector2.one * 3;
            // Thermal outlines keep the reticle visible over both polarities.
            for (int pass = thermal || lit ? 0 : 1; pass < 2; pass++)
            {
                var col = (thermal || lit) && pass == 1 ? light : dark;
                float stroke = pass == 0 ? w + .85f : w;
                for (int i = 0; i < ink.Length; i++)
                {
                    if ((i < 3 || i == 4) != (layerIndex == 0))
                        continue;
                    var shift = i >= 5 ? Vector2.down * (scale * offset) : Vector2.zero;
                    foreach (var line in ink[i])
                    {
                        if (i == 0 && Mathf.Max(-line.y, -line.w) > lastDigit)
                            continue;
                        var a = new Vector2(line.x, line.y) * scale + shift;
                        var b = new Vector2(line.z, line.w) * scale + shift;
                        if ((a.y > edge.y && b.y > edge.y) || (a.y < -edge.y && b.y < -edge.y) ||
                           (a.x > edge.x && b.x > edge.x) || (a.x < -edge.x && b.x < -edge.x))
                            continue;
                        if (i <= 1 && Mathf.Min(a.y, b.y) < clear)
                        {
                            // Reserve a clean band around the range readout.
                            if (Mathf.Max(a.y, b.y) <= clear)
                                continue;
                            if (a.y < clear)
                                a = Vector2.Lerp(a, b, (clear - a.y) / (b.y - a.y));
                            if (b.y < clear)
                                b = Vector2.Lerp(b, a, (clear - b.y) / (a.y - b.y));
                        }
                        // The instrument moves within its upper window. Do
                        // not let the tails of the scale cover the aim mark.
                        if (i >= 5 && Mathf.Min(a.y, b.y) < h * .061f)
                            continue;
                        Line(v, a, b, col, stroke);
                    }
                }
            }
        }
        static readonly int[] Digits = { 63, 6, 91, 79, 102, 109, 125, 7, 127, 111 };
        // Separate marking to the right of the four seven-segment digits.
        // Б (dart), О (HE), Н (HEAT), У (guided), П (coaxial).
        static readonly float[][] Labels ={
            new float[]{ .53f,1,-.57f,1,-.57f,-1,.28f,-1,.6f,-.71f,.6f,-.1f,.29f,.19f,-.57f,.19f },
            new float[]{ -.29f,1,.29f,1,.58f,.69f,.58f,-.69f,.29f,-1,-.29f,-1,-.58f,-.69f,-.58f,.69f,-.29f,1 },
            new float[]{ -.6f,1,-.6f,-1,99,0,-.6f,.04f,.6f,.04f,99,0,.6f,1,.6f,-1 },
            new float[]{ -.72f,1,0,-.24f,99,0,.68f,1,-.36f,-1,-.66f,-1 },
            new float[]{ -.6f,-1,-.6f,1,.6f,1,.6f,-1 }
        };
        void Indicators(VertexHelper v)
        {
            float h = Mathf.Min(rectTransform.rect.height, rectTransform.rect.width * .73f);
            var center = Vector2.down * (.402f * h);
            float u = .0158f * h;
            var red = new Color32(255, 52, 27, 255);
            var black = new Color32(3, 4, 3, 222);
            Line(v, center - new Vector2(7.3f * u, 0), center + new Vector2(7.3f * u, 0), black, 2 * u);
            void Draw(float x, int bits)
            {
                Vector2 c = center + Vector2.right * (x * u);
                void Dash(int bit, float x1, float y1, float x2, float y2)
                {
                    if ((bits & (1 << bit)) == 0)
                        return;
                    Line(v, c + new Vector2(x1, y1) * u, c + new Vector2(x2, y2) * u, red, Mathf.Max(.71f, .084f * u));
                }
                Dash(0, -.48f, 1.09f, .48f, 1.09f);
                Dash(1, .6f, .98f, .6f, .13f);
                Dash(2, .6f, -.13f, .6f, -.98f);
                Dash(3, -.48f, -1.09f, .48f, -1.09f);
                Dash(4, -.6f, -.98f, -.6f, -.13f);
                Dash(5, -.6f, .13f, -.6f, .98f);
                Dash(6, -.48f, 0, .48f, 0);
            }
            int number = reading;
            for (int i = 0; i < 4; i++)
            {
                Draw(3.12f - 2.08f * i, invalid ? 64 : Digits[number % 10]);
                number /= 10;
            }
            var glyph = Labels[Mathf.Clamp(row, 0, Labels.Length - 1)];
            var anchor = center + Vector2.right * (5.96f * u);
            for (int i = 2; i < glyph.Length; i += 2)
            {
                if (glyph[i - 2] == 99 || glyph[i] == 99)
                    continue;
                Line(v, anchor + new Vector2(glyph[i - 2], glyph[i - 1]) * u,
                    anchor + new Vector2(glyph[i], glyph[i + 1]) * u, red, Mathf.Max(.77f, .091f * u));
            }
            if (!ready)
                return;
            var pos = center - Vector2.right * (5.88f * u);
            var green = new Color32(19, 255, 64, 255);
            int first = v.currentVertCount;
            v.AddVert(pos, green, Vector2.zero);
            for (int i = 0; i <= 24; i++)
            {
                float a = i * Mathf.PI / 12;
                v.AddVert(pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (.49f * u), green, Vector2.zero);
                if (i > 0)
                    v.AddTriangle(first, first + i, first + i + 1);
            }
        }
        void Aperture(VertexHelper v)
        {
            var size = rectTransform.rect.size;
            float radius = Mathf.Min(size.y * .596f, size.x * .47f);
            float width = radius * .162f;
            const int divisions = 224, bands = 10;
            for (int j = 0; j <= bands; j++)
            {
                float r = radius + width * (j / (float)bands - .5f);
                float next = j == bands ? size.magnitude : r + width / bands;
                Color c = new Color(0, 0, 0, Mathf.SmoothStep(0, 1, j / (float)bands));
                Color end = new Color(0, 0, 0, Mathf.SmoothStep(0, 1, (j + 1) / (float)bands));
                for (int i = 0; i <= divisions; i++)
                {
                    float theta = i * (2f * Mathf.PI / divisions);
                    var dir = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
                    v.AddVert(dir * r, c, Vector2.zero);
                    v.AddVert(dir * next, end, Vector2.zero);
                    if (i > 0)
                        Strip(v, v.currentVertCount - 4);
                }
            }
        }
    }
}
