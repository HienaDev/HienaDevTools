using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HienaDev.DevTools
{
    /// <summary>Simple black and white shapes and patterns for shaders, UI and VFX: grids, radar grids, dots, checks, stripes,
    /// gradients, rays, spirals, noise, cells, single shapes... Crisp, smooth edges at any size, most of them loop.</summary>
    public static class TextureShapes
    {
        public class Kind { public string name, about, group; public bool loops; public TexturePatterns.Knob[] knobs; public Func<float[], int, Func<float, float, float, float>> distance; public Func<float[], int, Func<float, float, float>> value; }
        static TexturePatterns.Knob K(string n, float lo, float hi, float def, bool whole = false, string tip = "") => new TexturePatterns.Knob(n, lo, hi, def, whole, tip);
        static float Fr(float x) => x - Mathf.Floor(x);
        static float ToLine(float x) => Mathf.Abs(Fr(x + 0.5f) - 0.5f); // how far x is from the nearest whole number
        const float Tau = Mathf.PI * 2;

        // Each "distance" kind gives, for a spot (u, v) and the size of one pixel, how far it is from the shape in texture units:
        // below 0 is inside. The edge is then drawn smooth at any size. "value" kinds give the brightness directly (gradients, noise).
        public static readonly Kind[] Kinds =
        {
            new Kind { group = "LINES", name = "Grid", about = "Squares of lines, with optional thinner lines between", loops = true,
                knobs = new[] { K("Across", 1, 64, 8, true), K("Down", 1, 64, 8, true), K("Line width", 0.0005f, 0.5f, 0.06f, false, "Part of one square"), K("Small lines", 0, 10, 0, true, "Thinner lines inside each square"), K("Small line width", 0.0005f, 0.5f, 0.03f) },
                distance = (k, s) => (u, v, px) =>
                {
                    float nx = k[0], ny = k[1], d = Mathf.Min(ToLine(u * nx) / nx, ToLine(v * ny) / ny) - k[2] * 0.5f / Mathf.Max(nx, ny);
                    if (k[3] >= 1) { float mx = nx * (k[3] + 1), my = ny * (k[3] + 1); d = Mathf.Min(d, Mathf.Min(ToLine(u * mx) / mx, ToLine(v * my) / my) - k[4] * 0.5f / Mathf.Max(nx, ny)); }
                    return d;
                } },
            new Kind { group = "LINES", name = "Radar", about = "Rings and spokes from the middle, like a radar or a target",
                knobs = new[] { K("Rings", 0, 20, 4, true), K("Spokes", 0, 48, 8, true), K("Line width", 0.0002f, 0.05f, 0.006f), K("Middle dot", 0, 0.1f, 0.01f), K("Cut outside", 0, 1, 1, true, "1: nothing past the outer ring") },
                distance = (k, s) => (u, v, px) =>
                {
                    float x = u - 0.5f, y = v - 0.5f, r = Mathf.Sqrt(x * x + y * y); float hw = k[2] * 0.5f, d = 9;
                    if (k[0] >= 1) { float rr = r / 0.5f * k[0]; if (rr >= 0.5f) d = Mathf.Min(d, ToLine(rr) * 0.5f / k[0] - hw); }
                    if (k[1] >= 1) { float a = (Mathf.Atan2(y, x) / Tau + 1) * k[1]; d = Mathf.Min(d, ToLine(a) / k[1] * Tau * r - hw); }
                    if (k[3] > 0) d = Mathf.Min(d, r - k[3]); if (k[4] > 0.5f && r > 0.5f + hw) d = Mathf.Max(d, r - 0.5f - hw); return d;
                } },
            new Kind { group = "LINES", name = "Stripes", about = "Straight lines, straight or slanted (still loops)", loops = true,
                knobs = new[] { K("How many", 1, 64, 8, true), K("Slant", -8, 8, 0, true, "0 across, 1 diagonal... whole steps so it loops"), K("Width", 0.02f, 0.98f, 0.5f, false, "How much of each stripe is filled") },
                distance = (k, s) => (u, v, px) => { float t = v * k[0] + u * k[1]; float len = Mathf.Sqrt(k[0] * k[0] + k[1] * k[1]); return (ToLine(t) - k[2] * 0.5f) / len; } },
            new Kind { group = "LINES", name = "Waves", about = "Wavy lines", loops = true,
                knobs = new[] { K("How many", 1, 40, 6, true), K("Wave height", 0, 1, 0.3f), K("Waves across", 1, 12, 2, true), K("Line width", 0.001f, 0.9f, 0.15f) },
                distance = (k, s) => (u, v, px) => { float y = v * k[0] + k[1] * 0.5f * Mathf.Sin(Tau * u * k[2]); float g = k[1] * 0.5f * Tau * k[2] * Mathf.Cos(Tau * u * k[2]); return (ToLine(y) - k[3] * 0.5f) / Mathf.Sqrt(k[0] * k[0] + g * g); } },
            new Kind { group = "LINES", name = "Hex grid", about = "Honeycomb lines (loops: slightly squashed to fit)", loops = true,
                knobs = new[] { K("Across", 1, 32, 6, true), K("Line width", 0.001f, 0.5f, 0.08f) },
                distance = (k, s) => (u, v, px) => { float n = k[0], m = Mathf.Max(1, Mathf.Round(n / 1.7320508f)); var p = new Vector2(u * n, v * m * 1.7320508f); var h = Hex(p); return (0.5f - h) / n - k[1] * 0.5f / n; } },
            new Kind { group = "LINES", name = "Triangles", about = "A grid of triangles (even numbers loop)", loops = true,
                knobs = new[] { K("Across", 1, 32, 6, true), K("Line width", 0.001f, 0.5f, 0.06f) },
                distance = (k, s) => (u, v, px) => { float n = k[0]; float a = ToLine(v * n), b = ToLine((u + v * 0.5f) * n), c = ToLine((u - v * 0.5f) * n); return Mathf.Min(a, Mathf.Min(b, c) * 0.894f) / n - k[1] * 0.5f / n; } },
            new Kind { group = "LINES", name = "Brick lines", about = "The lines between bricks", loops = true,
                knobs = new[] { K("Rows", 1, 32, 8, true), K("Bricks a row", 1, 16, 4, true), K("Line width", 0.001f, 0.5f, 0.08f) },
                distance = (k, s) => (u, v, px) => { float row = Mathf.Floor(v * k[0]); float x = u * k[1] + (((int)row & 1) == 1 ? 0.5f : 0); float dy = ToLine(v * k[0]) / k[0], dx = ToLine(x) / k[1]; return Mathf.Min(dx, dy) - k[2] * 0.5f / k[0]; } },
            new Kind { group = "LINES", name = "Cells", about = "Uneven cells (Voronoi): cracks, scales, stained glass", loops = true,
                knobs = new[] { K("Across", 1, 32, 6, true), K("Line width", 0.001f, 0.5f, 0.05f), K("Uneven", 0, 1, 1) },
                distance = (k, s) => (u, v, px) => { int n = (int)k[0]; TexturePatterns.Cells(u * n, v * n, n, n, k[2], s, out _, out float edge, out _, out _); return edge / n - k[1] * 0.5f / n; } },

            new Kind { group = "DOTS AND SHAPES", name = "Dots", about = "A grid of dots (straight or in honeycomb rows)", loops = true,
                knobs = new[] { K("Across", 1, 64, 8, true), K("Dot size", 0.02f, 1.2f, 0.5f, false, "1: the dots touch"), K("Honeycomb rows", 0, 1, 0, true) },
                distance = (k, s) => (u, v, px) => { float n = k[0]; float x = u * n, y = v * n; if (k[2] > 0.5f && ((int)Mathf.Floor(y) & 1) == 1) x += 0.5f; var q = new Vector2(Fr(x) - 0.5f, Fr(y) - 0.5f); return (q.magnitude - k[1] * 0.5f) / n; } },
            new Kind { group = "DOTS AND SHAPES", name = "Checker", about = "Chessboard squares", loops = true,
                knobs = new[] { K("Across", 1, 64, 8, true) },
                distance = (k, s) => (u, v, px) => { float n = k[0]; float x = u * n, y = v * n; bool on = (((int)Mathf.Floor(x) + (int)Mathf.Floor(y)) & 1) == 0; float e = Mathf.Min(ToLine(x), ToLine(y)) / n; return on ? -e : e; } },
            new Kind { group = "DOTS AND SHAPES", name = "One shape", about = "A single circle, box, polygon, star or heart, filled or as an outline",
                knobs = new[] { K("Shape", 0, 6, 2, true, "0 square, 1 rounded, 2 circle, 3 polygon, 4 diamond, 5 star, 6 heart"), K("Size", 0.05f, 1, 0.8f), K("Outline only", 0, 0.3f, 0, false, "0: filled; above 0: just an outline this thick"), K("Sides / points", 3, 12, 6, true), K("Roundness / thinness", 0.05f, 0.95f, 0.45f), K("Turn", -180, 180, 0) },
                distance = (k, s) => { var cs = new CropStep { shape = Mathf.Clamp((int)k[0], 0, 6), sides = (int)k[3], points = (int)k[3], round = k[4], inner = k[4], turn = k[5] }; return (u, v, px) => { var q = new Vector2(u - 0.5f, v - 0.5f) * 2 / Mathf.Max(0.01f, k[1]); float d = cs.Dist(q) * k[1] * 0.5f; return k[2] > 0 ? Mathf.Abs(d + k[2] * 0.25f) - k[2] * 0.25f : d; }; } },
            new Kind { group = "DOTS AND SHAPES", name = "Rays", about = "Rays from the middle, like a sunburst",
                knobs = new[] { K("Rays", 2, 64, 12, true), K("Width", 0.05f, 0.95f, 0.5f), K("Turn", 0, 1, 0) },
                distance = (k, s) => (u, v, px) => { float x = u - 0.5f, y = v - 0.5f, r = Mathf.Sqrt(x * x + y * y); float a = (Mathf.Atan2(y, x) / Tau + 1 + k[2] / k[0]) * k[0]; return (ToLine(a) - k[1] * 0.5f) / k[0] * Tau * Mathf.Max(r, 1e-4f); } },
            new Kind { group = "DOTS AND SHAPES", name = "Spiral", about = "A spiral line from the middle",
                knobs = new[] { K("Turns", 1, 20, 5, true), K("Arms", 1, 8, 1, true), K("Line width", 0.001f, 0.95f, 0.3f) },
                distance = (k, s) => (u, v, px) => { float x = u - 0.5f, y = v - 0.5f, r = Mathf.Sqrt(x * x + y * y) / 0.5f; float a = Mathf.Atan2(y, x) / Tau; float t = r * k[0] - a * k[1]; float d = (ToLine(t * 1) - k[2] * 0.5f) / k[0] * 0.5f; return r > 1 ? Mathf.Max(d, (r - 1) * 0.5f) : d; } },

            new Kind { group = "GRADIENTS AND NOISE", name = "Gradient", about = "Dark to light: straight, round, around, or diamond", loops = false,
                knobs = new[] { K("Kind", 0, 3, 0, true, "0 straight, 1 round, 2 around (like a clock), 3 diamond"), K("Turn", 0, 360, 90), K("Steps", 0, 16, 0, true, "0: smooth; or this many flat bands"), K("Repeat", 1, 8, 1, true) },
                value = (k, s) => (u, v) =>
                {
                    float x = u - 0.5f, y = v - 0.5f, t; float a = k[1] * Mathf.Deg2Rad;
                    switch ((int)k[0]) { case 1: t = Mathf.Sqrt(x * x + y * y) / 0.5f; break; case 2: t = Fr(Mathf.Atan2(y, x) / Tau + k[1] / 360f); break; case 3: t = (Mathf.Abs(x) + Mathf.Abs(y)) / 0.5f; break; default: t = (x * Mathf.Cos(a) + y * Mathf.Sin(a)) + 0.5f; break; }
                    t = Mathf.Clamp01(t); if (k[3] > 1) t = Fr(t * k[3] - 1e-5f); if (k[2] >= 1) t = Mathf.Floor(t * k[2]) / Mathf.Max(1, k[2] - 1); return Mathf.Clamp01(t);
                } },
            new Kind { group = "GRADIENTS AND NOISE", name = "Radar sweep", about = "A bright line with a fading trail behind it, in a circle: spin it (Shader maker: Radar) for a radar screen",
                knobs = new[] { K("Trail length", 0.02f, 1, 0.25f, false, "How far round the trail reaches (1: all the way)"), K("Trail fade", 0.3f, 6, 2, false, "Higher: fades out faster"), K("Line width", 0, 0.05f, 0.006f), K("Turn", 0, 360, 90), K("Clockwise", 0, 1, 1, true), K("Cut outside", 0, 1, 1, true) },
                value = (k, s) => (u, v) =>
                {
                    float x = u - 0.5f, y = v - 0.5f, r = Mathf.Sqrt(x * x + y * y); if (k[5] > 0.5f && r > 0.5f) return 0; float a = Fr(Mathf.Atan2(y, x) / Tau - k[3] / 360f); float behind = k[4] > 0.5f ? a : 1 - a; // 0 on the line, growing behind it
                    float trail = behind < k[0] ? Mathf.Pow(1 - behind / k[0], k[1]) : 0; float lw = k[2] / Mathf.Max(r, 1e-4f) / Tau; float line = lw > 0 ? Mathf.Clamp01(1 - Mathf.Min(behind, 1 - behind) / lw) : 0; return Mathf.Clamp01(Mathf.Max(trail * 0.85f, line)) * (k[5] > 0.5f ? Mathf.Clamp01((0.5f - r) / 0.0025f) : 1); // (a smooth rim)
                } },
            new Kind { group = "GRADIENTS AND NOISE", name = "Soft circle", about = "A round glow that fades out: particles, light spots, vignettes",
                knobs = new[] { K("Size", 0.05f, 1, 0.9f), K("Hard middle", 0, 0.95f, 0.1f, false, "How much of it is full white before it fades"), K("Fade curve", 0.3f, 4, 1.5f) },
                value = (k, s) => (u, v) => { float r = new Vector2(u - 0.5f, v - 0.5f).magnitude / (0.5f * k[0]); float t = Mathf.Clamp01((1 - r) / Mathf.Max(0.001f, 1 - k[1])); return Mathf.Pow(t, k[2]); } },
            new Kind { group = "GRADIENTS AND NOISE", name = "Noise", about = "Soft cloudy noise that loops (for dissolves, clouds, distortion)", loops = true,
                knobs = new[] { K("Size", 1, 32, 4, true, "Fewer, bigger blobs to the left"), K("Detail", 1, 6, 4, true), K("Contrast", 0.2f, 4, 1.2f), K("Cut", 0, 1, 0, false, "Above 0: hard black and white at this level") },
                value = (k, s) => { var n = new TextureOps.TileNoise(s, (int)k[0]); int oct = (int)k[1]; return (u, v) => { float a = 0, amp = 1, tot = 0; for (int o = 0; o < oct; o++) { var no = new TextureOps.TileNoise(s + o * 31, (int)k[0] << o); a += no.Fbm(u, v) * amp; tot += amp; amp *= 0.5f; } a /= tot; a = Mathf.Clamp01((a - 0.5f) * k[2] + 0.5f); return k[3] > 0 ? Mathf.SmoothStep(0, 1, Mathf.Clamp01((a - k[3]) * 40 + 0.5f)) : a; }; } },
        };
        static float Hex(Vector2 p)
        {
            // distance to the nearest hex middle, measured so a hex's edge is 0.5
            var a = new Vector2(Fr(p.x) - 0.5f, Fr(p.y / 1.7320508f) * 1.7320508f - 0.8660254f); var b = new Vector2(Fr(p.x + 0.5f) - 0.5f, Fr(p.y / 1.7320508f + 0.5f) * 1.7320508f - 0.8660254f);
            var q = a.sqrMagnitude < b.sqrMagnitude ? a : b; q = new Vector2(Mathf.Abs(q.x), Mathf.Abs(q.y)); return Mathf.Max(q.x, q.x * 0.5f + q.y * 0.8660254f);
        }

        [Serializable]
        public class Look
        {
            public Color shape = Color.white, back = Color.black; public bool seeThrough, invert; public float soft, glow, glowSize = 0.03f;
        }

        public static Pixels Make(int kind, float[] k, int seed, int size, Look look)
        {
            var kd = Kinds[Mathf.Clamp(kind, 0, Kinds.Length - 1)]; var o = new Pixels(size, size); float px = 1f / size; var dist = kd.distance?.Invoke(k, seed); var val = kd.value?.Invoke(k, seed);
            float aa = px * 1.2f + look.soft * 0.05f; var back = look.seeThrough ? new Color(look.back.r, look.back.g, look.back.b, 0) : look.back;
            TextureOps.Rows(size, y =>
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) * px, v = (y + 0.5f) * px, t;
                    if (dist != null) { float d = dist(u, v, px); t = Mathf.Clamp01(0.5f - d / aa); if (look.glow > 0 && d > 0) t = Mathf.Max(t, Mathf.Exp(-d / Mathf.Max(1e-4f, look.glowSize)) * look.glow); }
                    else t = val(u, v);
                    if (look.invert) t = 1 - t; o.c[y * size + x] = Color.Lerp(back, look.shape, t);
                }
            });
            return o;
        }
    }

    /// <summary>The Shapes page: pick a shape, set it with sliders, save it as a PNG (or open it on the Edit page).</summary>
    public partial class TextureStudioWindow
    {
        [SerializeField] int m_ShpKind, m_ShpSeed = 1, m_ShpSize = 1024, m_ShpRepeat = 1; [SerializeField] List<float> m_ShpVals = new List<float>(); [SerializeField] TextureShapes.Look m_ShpLook = new TextureShapes.Look(); [SerializeField] string m_ShpName = "";
        Texture2D m_ShpTex; string m_ShpKey = "", m_ShpWant = ""; System.Threading.Tasks.Task<Pixels> m_ShpTask; Vector2 m_ShpScroll, m_ShpListScroll;
        TextureShapes.Kind ShpK => TextureShapes.Kinds[Mathf.Clamp(m_ShpKind, 0, TextureShapes.Kinds.Length - 1)];
        void ShpDefaults() { m_ShpVals = ShpK.knobs.Select(q => q.def).ToList(); m_ShpName = ""; }
        void ShapesTick()
        {
            if (m_ShpVals.Count != ShpK.knobs.Length) ShpDefaults(); if (m_ShpLook == null) m_ShpLook = new TextureShapes.Look();
            string key = m_ShpKind + "|" + m_ShpSeed + "|" + string.Join(",", m_ShpVals) + "|" + JsonUtility.ToJson(m_ShpLook);
            if (m_ShpTask != null && m_ShpTask.IsCompleted) { if (m_ShpTask.Status == System.Threading.Tasks.TaskStatus.RanToCompletion) { Put(ref m_ShpTex, m_ShpTask.Result); m_ShpKey = m_ShpWant; } else { Debug.LogWarning("[Texture Studio] shape: " + m_ShpTask.Exception?.GetBaseException()); m_ShpKey = m_ShpWant; } m_ShpTask = null; Repaint(); }
            if (m_ShpTask == null && key != m_ShpKey) { m_ShpWant = key; int kind = m_ShpKind, seed = m_ShpSeed; var v = m_ShpVals.ToArray(); var look = JsonUtility.FromJson<TextureShapes.Look>(JsonUtility.ToJson(m_ShpLook)); m_ShpTask = System.Threading.Tasks.Task.Run(() => TextureShapes.Make(kind, v, seed, 384, look)); }
        }

        void ShapesPage(Rect body)
        {
            ShapesTick(); const float gap = 6; var left = new Rect(body.x + gap, body.y + gap, 176, body.height - gap * 2); var mid = new Rect(left.xMax + gap, left.y, 330, left.height); var right = new Rect(mid.xMax + gap, left.y, body.xMax - mid.xMax - gap * 2, left.height);
            EditorGUI.DrawRect(left, Panel); EditorGUI.DrawRect(mid, Panel); EditorGUI.DrawRect(right, new Color(0.07f, 0.075f, 0.09f));
            // the list of shapes, in groups
            GUILayout.BeginArea(new Rect(left.x + 6, left.y + 6, left.width - 12, left.height - 12)); m_ShpListScroll = GUILayout.BeginScrollView(m_ShpListScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none); string group = null;
            for (int i = 0; i < TextureShapes.Kinds.Length; i++)
            {
                var k = TextureShapes.Kinds[i]; if (k.group != group) { group = k.group; GUILayout.Space(group == TextureShapes.Kinds[0].group ? 0 : 6); GUILayout.Label(group, m_Head); }
                var bg = GUI.backgroundColor; if (i == m_ShpKind) GUI.backgroundColor = Accent; if (GUILayout.Button(new GUIContent(k.name, k.about), GUILayout.Height(24))) { if (m_ShpKind != i) { m_ShpKind = i; ShpDefaults(); } } GUI.backgroundColor = bg;
            }
            GUILayout.EndScrollView(); GUILayout.EndArea();
            // its sliders, the look, and saving
            var kind = ShpK; GUILayout.BeginArea(new Rect(mid.x + 12, mid.y + 8, mid.width - 24, mid.height - 14)); m_ShpScroll = GUILayout.BeginScrollView(m_ShpScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none); EditorGUIUtility.labelWidth = 110;
            GUILayout.Label(kind.name.ToUpper(), m_Head); GUILayout.Label(kind.about + (kind.loops ? " (loops)." : "."), m_Hint);
            for (int i = 0; i < kind.knobs.Length && i < m_ShpVals.Count; i++) { var kn = kind.knobs[i]; float v = FreeSlider(new GUIContent(kn.name, kn.tip + (kn.tip.Length > 0 ? ". " : "") + "Type any number in the box, even past the slider's ends"), m_ShpVals[i], kn.lo, kn.hi); if (kn.whole) v = Mathf.Round(v); m_ShpVals[i] = v; }
            GUILayout.BeginHorizontal(); if (GUILayout.Button("Back to its usual", EditorStyles.miniButton)) ShpDefaults(); if ((kind.name == "Cells" || kind.name == "Noise") && GUILayout.Button("Another one", EditorStyles.miniButton)) m_ShpSeed = UnityEngine.Random.Range(1, 99999); GUILayout.EndHorizontal();
            var lk = m_ShpLook; GUILayout.Space(6); GUILayout.Label("LOOK", m_Head);
            lk.shape = EditorGUILayout.ColorField(new GUIContent("Shape colour"), lk.shape, true, true, false); lk.back = EditorGUILayout.ColorField(new GUIContent("Background"), lk.back, true, false, false);
            lk.seeThrough = EditorGUILayout.Toggle(new GUIContent("Clear background", "The background is clear: good for UI, decals and masks read from alpha"), lk.seeThrough); lk.invert = EditorGUILayout.Toggle("Swap (invert)", lk.invert);
            if (kind.distance != null) { lk.soft = EditorGUILayout.Slider(new GUIContent("Soft edge", "0: crisp"), lk.soft, 0, 1); lk.glow = EditorGUILayout.Slider(new GUIContent("Glow", "A soft halo round the lines"), lk.glow, 0, 1); if (lk.glow > 0) lk.glowSize = EditorGUILayout.Slider("Glow size", lk.glowSize, 0.002f, 0.2f); }
            GUILayout.BeginHorizontal(); if (GUILayout.Button("White on black", EditorStyles.miniButton)) { lk.shape = Color.white; lk.back = Color.black; lk.seeThrough = false; } if (GUILayout.Button("Black on white", EditorStyles.miniButton)) { lk.shape = Color.black; lk.back = Color.white; lk.seeThrough = false; } if (GUILayout.Button("White, clear back", EditorStyles.miniButton)) { lk.shape = Color.white; lk.seeThrough = true; } GUILayout.EndHorizontal();
            GUILayout.Space(6); GUILayout.Label("SAVE", m_Head); if (m_ShpName.Length == 0) m_ShpName = kind.name; m_ShpName = EditorGUILayout.TextField("Name", m_ShpName);
            m_ShpSize = EditorGUILayout.IntPopup("Size", m_ShpSize, new[] { "256", "512", "1024", "2048", "4096" }, new[] { 256, 512, 1024, 2048, 4096 });
            var old = GUI.backgroundColor; GUI.backgroundColor = Accent; if (GUILayout.Button(new GUIContent("Save the texture", "A PNG in Assets/Textures/Shapes"), GUILayout.Height(28))) EditorGUIUtility.PingObject(SaveShape()); GUI.backgroundColor = old;
            if (GUILayout.Button(new GUIContent("Save it and edit it", "Saves it, then opens it on the Edit page to add more (glow map, colours, effects)"))) { var t = SaveShape(); if (t) { SetSource(t); m_Page = Page.Edit; } }
            EditorGUIUtility.labelWidth = 0; GUILayout.EndScrollView(); GUILayout.EndArea();
            // the picture
            EditorGUI.DrawRect(new Rect(right.x, right.y, right.width, 30), Panel); GUILayout.BeginArea(new Rect(right.x + 8, right.y + 5, right.width - 16, 22)); GUILayout.BeginHorizontal();
            if (Pill("Once", m_ShpRepeat == 1)) m_ShpRepeat = 1; if (Pill("2 × 2", m_ShpRepeat == 2, "To see if it loops")) m_ShpRepeat = 2; if (Pill("3 × 3", m_ShpRepeat == 3)) m_ShpRepeat = 3; GUILayout.FlexibleSpace(); GUILayout.Label(m_ShpTask != null ? "updating..." : "", m_Hint); GUILayout.EndHorizontal(); GUILayout.EndArea();
            var area = new Rect(right.x, right.y + 30, right.width, right.height - 30); var pic = Fit(area, 1, 12);
            for (int y = 0; y < pic.height; y += 16) for (int x = 0; x < pic.width; x += 16) if (((x + y) / 16 & 1) == 0) EditorGUI.DrawRect(new Rect(pic.x + x, pic.y + y, Mathf.Min(16, pic.width - x), Mathf.Min(16, pic.height - y)), new Color(1, 1, 1, 0.06f));
            if (m_ShpTex) { m_ShpTex.wrapMode = TextureWrapMode.Repeat; GUI.DrawTextureWithTexCoords(pic, m_ShpTex, new Rect(0, 0, m_ShpRepeat, m_ShpRepeat), true); } else GUI.Label(pic, "Making it...", m_Empty);
        }

        /// <summary>A slider and a number box: the slider covers the usual range, the box takes any number (0 or more if the range starts at 0 or above).</summary>
        static float FreeSlider(GUIContent label, float v, float lo, float hi)
        {
            var r = EditorGUILayout.GetControlRect(); r = EditorGUI.PrefixLabel(r, label); var sr = new Rect(r.x, r.y, r.width - 58, r.height); var fr = new Rect(r.xMax - 54, r.y, 54, r.height);
            float s = GUI.HorizontalSlider(sr, Mathf.Clamp(v, lo, hi), lo, hi); if (!Mathf.Approximately(s, Mathf.Clamp(v, lo, hi))) v = s;
            float f = EditorGUI.FloatField(fr, v); if (!Mathf.Approximately(f, v)) v = lo >= 0 ? Mathf.Max(0, f) : f; return v;
        }
        Texture2D SaveShape()
        {
            var name = TextureShelf.Clean(m_ShpName); if (name.Length == 0) name = ShpK.name; MovFolder("Assets/Textures/Shapes"); EditorUtility.DisplayProgressBar("Texture Studio", "Making " + name + "...", 0.3f);
            try { var p = TextureShapes.Make(m_ShpKind, m_ShpVals.ToArray(), m_ShpSeed, m_ShpSize, m_ShpLook); return Pixels.SaveAt(p, AssetDatabase.GenerateUniqueAssetPath("Assets/Textures/Shapes/" + name + ".png"), null, false, false, m_ShpLook.seeThrough); }
            finally { EditorUtility.ClearProgressBar(); }
        }
    }
}
