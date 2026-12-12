using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HienaDev.DevTools
{
    /// <summary>A picture as plain colours, to read from anywhere.</summary>
    public class FacePainterImage
    {
        public int w, h; public Color[] c;
        public float Aspect => h > 0 ? w / (float)h : 1f;

        static readonly Dictionary<Texture2D, (Hash128 hash, FacePainterImage img)> s_Cache = new Dictionary<Texture2D, (Hash128, FacePainterImage)>();

        /// <summary>The picture at full quality (from the PNG/JPG file when there is one, else what Unity imported).</summary>
        public static FacePainterImage Of(Texture2D t)
        {
            if (!t) return null;
            var hash = t.imageContentsHash;
            if (s_Cache.TryGetValue(t, out var k) && k.hash == hash && k.img != null) return k.img;
            FacePainterImage img = null;
            try
            {
                var path = AssetDatabase.GetAssetPath(t); var ext = Path.GetExtension(path).ToLowerInvariant();
                var imp = AssetImporter.GetAtPath(path) as TextureImporter; bool srgb = imp == null || imp.sRGBTexture;
                if ((ext == ".png" || ext == ".jpg" || ext == ".jpeg") && File.Exists(path))
                {
                    var tmp = new Texture2D(2, 2, TextureFormat.RGBA32, false, !srgb);
                    if (tmp.LoadImage(File.ReadAllBytes(path))) img = new FacePainterImage { w = tmp.width, h = tmp.height, c = tmp.GetPixels() };
                    UnityEngine.Object.DestroyImmediate(tmp);
                }
                if (img == null)
                {
                    var rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32, srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
                    Graphics.Blit(t, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
                    var read = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false, !srgb);
                    read.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); read.Apply();
                    RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                    img = new FacePainterImage { w = t.width, h = t.height, c = read.GetPixels() };
                    UnityEngine.Object.DestroyImmediate(read);
                }
            }
            catch (Exception e) { Debug.LogWarning("[Face Painter] Couldn't read " + t.name + ": " + e.Message); }
            if (s_Cache.Count > 40) s_Cache.Clear();
            s_Cache[t] = (hash, img); return img;
        }

        public Color Sample(Vector2 uv, FacePainterOutside how)
        {
            float u = uv.x, v = uv.y;
            if (how == FacePainterOutside.Stretch) { u = Mathf.Clamp01(u); v = Mathf.Clamp01(v); }
            else if (how == FacePainterOutside.Mirror) { u = Mathf.PingPong(u, 1f); v = Mathf.PingPong(v, 1f); }
            float x = u * w - 0.5f, y = v * h - 0.5f; int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y); float fx = x - x0, fy = y - y0;
            Color P(int px, int py)
            {
                if (how == FacePainterOutside.Repeat) { px = ((px % w) + w) % w; py = ((py % h) + h) % h; }
                else { px = Mathf.Clamp(px, 0, w - 1); py = Mathf.Clamp(py, 0, h - 1); }
                return c[py * w + px];
            }
            return Color.Lerp(Color.Lerp(P(x0, y0), P(x0 + 1, y0), fx), Color.Lerp(P(x0, y0 + 1), P(x0 + 1, y0 + 1), fx), fy);
        }
    }

    /// <summary>Turns a painting into a texture: where every face goes on the new texture (the model's own UVs, or new
    /// ones packed from the pieces), then each face drawn from its picture.</summary>
    public static class FacePainterBake
    {
        // ------------------------------------------------------------------ frames on pictures

        /// <summary>Where a point of the laid-flat faces lands on the picture (0..1 across it).</summary>
        public static Vector2 PictureUV(FacePainterFrame fr, FacePainterModel.Flat flat, Vector2 p, float aspect)
        {
            var s = flat.Size; var m = flat.Mid;
            return FrameUV(fr, new Vector2((p.x - m.x) / s.x, (p.y - m.y) / s.y), aspect);
        }

        /// <summary>Where a point of the laid-flat faces sits in the frame (-0.5..0.5 across it).</summary>
        public static Vector2 FrameLocal(FacePainterModel.Flat flat, Vector2 p) { var s = flat.Size; var m = flat.Mid; return new Vector2((p.x - m.x) / s.x, (p.y - m.y) / s.y); }

        /// <summary>Where every corner of every face of a piece lands on its picture, with the points moved by hand.</summary>
        public static Dictionary<Vector2Int, Vector2[]> PieceUVs(FacePainterPiece piece, FacePainterModel model, FacePainterModel.Flat flat, float aspect)
        {
            Dictionary<Vector2Int, Vector2> pins = null;
            if (piece.pins != null && piece.pins.Count > 0) { pins = new Dictionary<Vector2Int, Vector2>(); foreach (var p in piece.pins) pins[p.point] = p.at; }
            var r = new Dictionary<Vector2Int, Vector2[]>(flat.corners.Count);
            foreach (var kv in flat.corners)
            {
                var part = model.parts[kv.Key.x]; var o = new Vector2[3];
                for (int i = 0; i < 3; i++)
                {
                    var local = pins != null && pins.TryGetValue(new Vector2Int(kv.Key.x, part.Point(kv.Key.y, i)), out var at) ? at : FrameLocal(flat, kv.Value[i]);
                    o[i] = FrameUV(piece.frame, local, aspect);
                }
                r[kv.Key] = o;
            }
            return r;
        }

        /// <summary>A point of the frame (-0.5..0.5 across it) on the picture (0..1).</summary>
        public static Vector2 FrameUV(FacePainterFrame fr, Vector2 local, float aspect)
        {
            var l = new Vector2(local.x * fr.size.x, local.y * fr.size.y); if (fr.flip) l.x = -l.x;
            float a = fr.turn * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            var r = new Vector2(l.x * cs - l.y * sn, l.x * sn + l.y * cs);
            return new Vector2((fr.centre.x * aspect + r.x) / Mathf.Max(1e-6f, aspect), fr.centre.y + r.y);
        }

        /// <summary>A frame that shows the faces in their real shape, as big as fits in <paramref name="fill"/> of the
        /// picture, in its middle.</summary>
        public static FacePainterFrame FitFrame(FacePainterModel.Flat flat, float aspect, float fill = 0.7f, bool cover = false)
        {
            var s = flat.Size; float ratio = s.x / s.y;
            float h = cover ? Mathf.Max(1f, aspect / ratio) : Mathf.Min(1f, aspect / ratio); h *= fill;
            return new FacePainterFrame { centre = new Vector2(0.5f, 0.5f), size = new Vector2(h * ratio, h) };
        }

        // ------------------------------------------------------------------ where each face goes

        public class Plan
        {
            public bool newUVs; public int size; public string key;
            public Vector2[][] uv;        // per part: per triangle corner (tri*3+c), 0..1 on the new texture
            public int[][] chart;         // per part: per triangle, which chart it's in (for building the mesh)
            public int[][] layer;         // per part: per triangle, which texture it's painted on
            public List<Layer> layers = new List<Layer>();
        }

        /// <summary>One texture of the model (a model with several materials has several). On the model's own UVs each is
        /// painted on its own; with new UVs there is one for everything.</summary>
        public class Layer
        {
            public Texture2D tex; public Material material; public string name = "texture";
            public readonly List<Material> materials = new List<Material>();
            public int Size(FacePainterSet set) => set.bake.size > 0 ? set.bake.size : tex ? Mathf.Clamp(Mathf.Max(tex.width, tex.height), 64, 8192) : 512;
        }

        static Material MaterialOf(FacePainterSet set, int part, int sub)
        {
            var mats = part < set.parts.Count ? set.parts[part].materials : null;
            return mats != null && mats.Length > 0 ? mats[Mathf.Min(sub, mats.Length - 1)] : null;
        }

        static Texture2D MainTex(Material m)
        {
            if (!m) return null; string main = m.HasProperty("_BaseMap") ? "_BaseMap" : m.HasProperty("_MainTex") ? "_MainTex" : null;
            return main != null ? m.GetTexture(main) as Texture2D : null;
        }

        static Vector4 MainST(Material m)
        {
            if (!m) return new Vector4(1, 1, 0, 0); string main = m.HasProperty("_BaseMap") ? "_BaseMap" : m.HasProperty("_MainTex") ? "_MainTex" : null; if (main == null) return new Vector4(1, 1, 0, 0);
            var sc = m.GetTextureScale(main); var of = m.GetTextureOffset(main); return new Vector4(sc.x, sc.y, of.x, of.y);
        }

        /// <summary>The bake size: the one picked, or (0) the size of the model's own texture.</summary>
        public static int SizeOf(FacePainterSet set)
        {
            if (set.bake.size > 0) return set.bake.size;
            int best = 0;
            foreach (var p in set.parts) foreach (var m in p.materials) if (m && m.mainTexture) best = Mathf.Max(best, Mathf.Max(m.mainTexture.width, m.mainTexture.height));
            return best > 0 ? Mathf.Clamp(best, 64, 8192) : 1024;
        }

        public static bool WantsNewUVs(FacePainterSet set, FacePainterModel model, out string why)
        {
            why = "";
            if (set.bake.uvs == FacePainterUVs.MakeNew) { why = "you asked for new ones"; return true; }
            bool ok = model.UVsAreUsable(out why);
            if (set.bake.uvs == FacePainterUVs.KeepTheModels) return false;
            return !ok;
        }

        static string PlanKey(FacePainterSet set, bool newUVs, int size)
        {
            unchecked
            {
                int h = newUVs ? 1 : 2; h = h * 31 + size; h = h * 31 + set.bake.padding; h = h * 31 + (int)set.bake.rest; h = h * 31 + (int)(set.bake.restAngle * 10);
                foreach (var p in set.pieces) h = h * 31 + p.Version();
                return h.ToString();
            }
        }

        public static Plan MakePlan(FacePainterSet set, FacePainterModel model, bool newUVs, int size, Plan reuse = null)
        {
            var key = PlanKey(set, newUVs, size); if (reuse != null && reuse.key == key) return reuse;
            var plan = new Plan { newUVs = newUVs, size = size, key = key, uv = new Vector2[model.parts.Count][], chart = new int[model.parts.Count][] };
            for (int pi = 0; pi < model.parts.Count; pi++) { plan.uv[pi] = new Vector2[model.parts[pi].t.Length]; plan.chart[pi] = new int[model.parts[pi].Count]; }
            plan.layer = new int[model.parts.Count][]; for (int pi = 0; pi < model.parts.Count; pi++) plan.layer[pi] = new int[model.parts[pi].Count];
            if (!newUVs)
            {
                // each texture of the model on its own; a face lands where its material reads its texture
                var byKey = new Dictionary<UnityEngine.Object, int>();
                for (int pi = 0; pi < model.parts.Count; pi++)
                {
                    var p = model.parts[pi];
                    for (int f = 0; f < p.Count; f++)
                    {
                        var m = MaterialOf(set, pi, p.sub[f]); var tex = MainTex(m); UnityEngine.Object k = tex ? (UnityEngine.Object)tex : m ? (UnityEngine.Object)m : set;
                        if (!byKey.TryGetValue(k, out int li)) { li = byKey[k] = plan.layers.Count; plan.layers.Add(new Layer { tex = tex, material = m, name = tex ? tex.name : m ? m.name : "texture" }); }
                        var L = plan.layers[li]; if (m && !L.materials.Contains(m)) L.materials.Add(m);
                        plan.layer[pi][f] = li; var st = MainST(m);
                        for (int c = 0; c < 3; c++) { var u = p.UV(f, c); plan.uv[pi][f * 3 + c] = new Vector2(u.x * st.x + st.z, u.y * st.y + st.w); }
                    }
                }
                return plan;
            }
            plan.layers.Add(new Layer { name = "texture" });
            foreach (var pp in set.parts) foreach (var m in pp.materials) if (m && !plan.layers[0].materials.Contains(m)) plan.layers[0].materials.Add(m);
            // the charts: one per piece, then the rest of the model in flat groups (or one spot of plain colour)
            var charts = new List<FacePainterModel.Flat>();
            var taken = new HashSet<long>();
            foreach (var piece in set.pieces)
            {
                var faces = piece.faces.Where(f => f.x >= 0 && f.x < model.parts.Count && f.y >= 0 && f.y < model.parts[f.x].Count && taken.Add(((long)f.x << 32) | (uint)f.y)).ToList();
                if (faces.Count == 0) continue;
                charts.Add(model.LayFlat(faces, piece.layout));
            }
            bool colourOnly = set.bake.rest == FacePainterRest.OneColour; int restChart = -1;
            // the rest of the model keeps its own UV layout (so it looks exactly as before), in its own corner of the texture
            bool restUV = !colourOnly && model.parts.All(p => p.hasUV) && set.parts.SelectMany(q => q.materials).Where(m => m).Select(MainTex).Distinct().Count() <= 1; int fixedChart = -1;
            for (int pi = 0; pi < model.parts.Count; pi++)
            {
                var p = model.parts[pi]; var rest = new List<int>(); for (int f = 0; f < p.Count; f++) if (!taken.Contains(((long)pi << 32) | (uint)f)) rest.Add(f);
                if (rest.Count == 0) continue;
                if (colourOnly)
                {
                    if (restChart < 0) { restChart = charts.Count; charts.Add(new FacePainterModel.Flat { min = Vector2.zero, max = Vector2.zero }); }
                    foreach (int f in rest) charts[restChart].corners[new Vector2Int(pi, f)] = new[] { Vector2.zero, Vector2.zero, Vector2.zero };
                    continue;
                }
                if (restUV)
                {
                    if (fixedChart < 0) { fixedChart = charts.Count; charts.Add(new FacePainterModel.Flat()); }
                    foreach (int f in rest) charts[fixedChart].corners[new Vector2Int(pi, f)] = new[] { p.UV(f, 0), p.UV(f, 1), p.UV(f, 2) };
                    continue;
                }
                foreach (var g in model.FlatGroups(pi, rest, set.bake.restAngle)) charts.Add(model.LayFlat(g.Select(f => new Vector2Int(pi, f)).ToList(), FacePainterLayout.Flat));
            }
            if (fixedChart >= 0)
            {
                var ch = charts[fixedChart]; bool first = true;
                foreach (var c in ch.corners.Values) foreach (var q in c) { if (first) { ch.min = ch.max = q; first = false; } else { ch.min = Vector2.Min(ch.min, q); ch.max = Vector2.Max(ch.max, q); } }
            }
            // pack them
            int pad = Mathf.Max(1, set.bake.padding); bool anyPiece = charts.Count > (restChart >= 0 ? 1 : 0) + (fixedChart >= 0 ? 1 : 0);
            float fixedScale = 0;
            if (fixedChart >= 0) { var sz = charts[fixedChart].Size; fixedScale = size * (anyPiece ? 0.6f : 1f) / Mathf.Max(sz.x, sz.y) - (anyPiece ? 0 : (pad * 2 + 2f) / Mathf.Max(sz.x, sz.y)); }
            var place = Pack(charts, size, pad, restChart, fixedChart, fixedScale, out float scale);
            for (int ci = 0; ci < charts.Count; ci++)
            {
                var ch = charts[ci]; var at = place[ci]; float k = ci == fixedChart ? fixedScale : scale;
                foreach (var kv in ch.corners)
                {
                    int pi = kv.Key.x, f = kv.Key.y; plan.chart[pi][f] = ci;
                    for (int c = 0; c < 3; c++)
                    {
                        var q = ci == restChart ? at + Vector2.one * 2f : at + (kv.Value[c] - ch.min) * k;
                        plan.uv[pi][f * 3 + c] = q / size;
                    }
                }
            }
            return plan;
        }

        /// <summary>Puts the charts on the texture in rows, as big as fits. Returns each one's corner, in pixels. The
        /// colour spot (<paramref name="restChart"/>) or the rest of the model (<paramref name="fixedChart"/>, at its own
        /// size) goes first, in the corner.</summary>
        static Vector2[] Pack(List<FacePainterModel.Flat> charts, int size, int pad, int restChart, int fixedChart, float fixedScale, out float scale)
        {
            var order = Enumerable.Range(0, charts.Count).Where(i => i != restChart && i != fixedChart).OrderByDescending(i => charts[i].Size.y).ThenByDescending(i => charts[i].Size.x).ToList();
            var place = new Vector2[charts.Count]; int gap = pad * 2 + 1;
            float firstW = 0, firstH = 0;
            if (restChart >= 0) { firstW = firstH = 4 + gap; }
            if (fixedChart >= 0) { var sz = charts[fixedChart].Size; firstW = Mathf.Ceil(sz.x * fixedScale) + gap; firstH = Mathf.Ceil(sz.y * fixedScale) + gap; place[fixedChart] = new Vector2(pad + 0.5f, pad + 0.5f); }
            bool Fits(float s, bool write)
            {
                // beside the first one, then in rows under it
                float x = firstW, y = 0, row = firstH, rowEnd = size;
                foreach (int i in order)
                {
                    var c = charts[i]; float w = c.max.x - c.min.x, h = c.max.y - c.min.y;
                    float pw = Mathf.Ceil(w * s) + gap, ph = Mathf.Ceil(h * s) + gap;
                    if (pw > size || ph > size) return false;
                    if (x + pw > rowEnd) { x = 0; y += row; row = 0; }
                    if (y + ph > size) return false;
                    if (write) place[i] = new Vector2(x + pad + 0.5f, y + pad + 0.5f);
                    x += pw; row = Mathf.Max(row, ph);
                }
                return true;
            }
            float biggest = 1e-6f; foreach (int i in order) { var sz = charts[i].Size; biggest = Mathf.Max(biggest, Mathf.Max(sz.x, sz.y)); }
            float lo = 0, hi = Mathf.Max(1e-3f, (size - 2 * gap) / biggest);
            if (Fits(hi, false)) lo = hi;
            else for (int it = 0; it < 28; it++) { float mid = (lo + hi) * 0.5f; if (Fits(mid, false)) lo = mid; else hi = mid; }
            scale = lo * 0.999f; Fits(scale, true);
            if (restChart >= 0) place[restChart] = Vector2.zero;
            return place;
        }

        // ------------------------------------------------------------------ drawing it

        class Source { public FacePainterImage img; public Vector4 st = new Vector4(1, 1, 0, 0); public Color colour = Color.white; }

        static Source MaterialSource(Material m)
        {
            var s = new Source(); if (!m) return s;
            string main = m.HasProperty("_BaseMap") ? "_BaseMap" : m.HasProperty("_MainTex") ? "_MainTex" : null;
            Texture tex = main != null ? m.GetTexture(main) : null;
            if (tex is Texture2D t2) { s.img = FacePainterImage.Of(t2); var sc = m.GetTextureScale(main); var of = m.GetTextureOffset(main); s.st = new Vector4(sc.x, sc.y, of.x, of.y); }
            if (m.HasProperty("_BaseColor")) s.colour = m.GetColor("_BaseColor"); else if (m.HasProperty("_Color")) s.colour = m.GetColor("_Color");
            return s;
        }

        /// <summary>What the model looks like before any piece: worked out once and kept, since it doesn't change while
        /// pieces are placed.</summary>
        public class Base { public string key; public int size; public Color[] px; public bool[] done; public bool full; }

        static string BaseKey(FacePainterSet set, Plan plan, int size)
        {
            unchecked
            {
                int h = size; h = h * 31 + (int)set.bake.rest; h = h * 31 + set.bake.restColour.GetHashCode(); h = h * 31 + (plan.newUVs ? plan.key.GetHashCode() : 7);
                foreach (var p in set.parts) { h = h * 31 + (p.mesh ? p.mesh.GetHashCode() : 0); foreach (var m in p.materials) if (m) { h = h * 31 + m.GetHashCode(); var t = m.mainTexture as Texture2D; if (t) h = h * 31 + t.imageContentsHash.GetHashCode(); } }
                return h.ToString();
            }
        }

        public static Base MakeBase(FacePainterSet set, FacePainterModel model, Plan plan, int layer, int size, Base reuse)
        {
            var key = BaseKey(set, plan, size) + "/" + layer; if (reuse != null && reuse.key == key && reuse.size == size) return reuse;
            int N = size; var b = new Base { key = key, size = size, px = new Color[N * N], done = new bool[N * N] };
            var srcs = new Dictionary<(int, int), Source>();
            Source SourceOf(int part, int sub)
            {
                if (srcs.TryGetValue((part, sub), out var s)) return s;
                var mats = part < set.parts.Count ? set.parts[part].materials : null; Material m = mats != null && mats.Length > 0 ? mats[Mathf.Min(sub, mats.Length - 1)] : null;
                return srcs[(part, sub)] = MaterialSource(m);
            }
            if (set.bake.rest == FacePainterRest.OneColour && !plan.newUVs)
            {
                for (int i = 0; i < b.px.Length; i++) { b.px[i] = set.bake.restColour; b.done[i] = true; }
                b.full = true; return b;
            }
            // on the model's own UVs: the original texture itself, as it is (its material's colour on top)
            if (!plan.newUVs)
            {
                var L = plan.layers[layer]; var img = FacePainterImage.Of(L.tex); var tint = Color.white;
                if (L.material) { if (L.material.HasProperty("_BaseColor")) tint = L.material.GetColor("_BaseColor"); else if (L.material.HasProperty("_Color")) tint = L.material.GetColor("_Color"); }
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { int i = y * N + x; b.px[i] = img != null ? img.Sample(new Vector2((x + 0.5f) / N, (y + 0.5f) / N), FacePainterOutside.Repeat) : tint; b.done[i] = true; }
                b.full = true; return b;
            }
            for (int pi = 0; pi < model.parts.Count; pi++)
            {
                var p = model.parts[pi];
                for (int f = 0; f < p.Count; f++)
                {
                    Vector2 a = plan.uv[pi][f * 3] * N, bb = plan.uv[pi][f * 3 + 1] * N, c = plan.uv[pi][f * 3 + 2] * N;
                    if (set.bake.rest == FacePainterRest.OneColour) { Fill(b.px, b.done, N, a, bb, c, (w0, w1, w2) => set.bake.restColour, plan.newUVs); continue; }
                    var src = SourceOf(pi, p.sub[f]); Vector2 sa = p.UV(f, 0), sb = p.UV(f, 1), sc = p.UV(f, 2);
                    if (src.img == null) { var col = src.colour; Fill(b.px, b.done, N, a, bb, c, (w0, w1, w2) => col, plan.newUVs); continue; }
                    Vector2 T(Vector2 u) => new Vector2(u.x * src.st.x + src.st.z, u.y * src.st.y + src.st.w);
                    sa = T(sa); sb = T(sb); sc = T(sc);
                    Fill(b.px, b.done, N, a, bb, c, (w0, w1, w2) => src.img.Sample(sa * w0 + sb * w1 + sc * w2, FacePainterOutside.Repeat) * src.colour, plan.newUVs);
                }
            }
            Bleed(b.px, b.done, N, Mathf.Max(2, set.bake.padding + 1));
            return b;
        }

        /// <summary>Draws the texture: what the model looks like now (or one colour), then every piece from its picture on
        /// top.</summary>
        public static Color32[] Draw(FacePainterSet set, FacePainterModel model, Plan plan, int layer, int size, ref Base cache)
        {
            int N = size; cache = MakeBase(set, model, plan, layer, size, cache);
            var px = (Color[])cache.px.Clone(); var done = (bool[])cache.done.Clone();
            var owner = new Dictionary<long, FacePainterPiece>();
            foreach (var piece in set.pieces) foreach (var f in piece.faces) { long k = ((long)f.x << 32) | (uint)f.y; if (!owner.ContainsKey(k)) owner[k] = piece; }
            foreach (var piece in set.pieces)
            {
                if (piece.faces.Count == 0) continue;
                var img = FacePainterImage.Of(piece.picture);
                var flat = model.LayFlat(piece.faces, piece.layout);
                var uvs = img != null ? PieceUVs(piece, model, flat, img.Aspect) : null;
                foreach (var kv in flat.corners)
                {
                    int pi = kv.Key.x, f = kv.Key.y; if (owner[((long)pi << 32) | (uint)f] != piece || plan.layer[pi][f] != layer) continue;
                    Vector2 a = plan.uv[pi][f * 3] * N, b = plan.uv[pi][f * 3 + 1] * N, c = plan.uv[pi][f * 3 + 2] * N;
                    var tint = piece.tint;
                    if (img == null) { var col = new Color(0.85f, 0.85f, 0.85f) * tint; Fill(px, done, N, a, b, c, (w0, w1, w2) => col, plan.newUVs, true); continue; }
                    var uv3 = uvs[kv.Key]; Vector2 sa = uv3[0], sb = uv3[1], sc = uv3[2];
                    var outside = set.bake.outside;
                    Fill(px, done, N, a, b, c, (w0, w1, w2) => img.Sample(sa * w0 + sb * w1 + sc * w2, outside) * tint, plan.newUVs, true);
                }
            }
            if (!cache.full) Bleed(px, done, N, Mathf.Max(2, set.bake.padding + 1));
            var outp = new Color32[px.Length];
            for (int i = 0; i < px.Length; i++) { var q = px[i]; if (!done[i]) q = set.bake.rest == FacePainterRest.OneColour ? set.bake.restColour : new Color(0.5f, 0.5f, 0.5f, 1); q.a = 1; outp[i] = q; }
            return outp;
        }

        /// <summary>The textures that have at least one painted face (with new UVs: the one texture).</summary>
        public static List<int> PaintedLayers(FacePainterSet set, Plan plan)
        {
            if (plan.newUVs) return new List<int> { 0 };
            var got = new HashSet<int>();
            foreach (var p in set.pieces) foreach (var f in p.faces) if (f.x >= 0 && f.x < plan.layer.Length && f.y >= 0 && f.y < plan.layer[f.x].Length) got.Add(plan.layer[f.x][f.y]);
            return got.OrderBy(x => x).ToList();
        }

        /// <summary>A copy of one of the model's materials reading the new texture instead (everything else as it was).</summary>
        public static Material CopyWith(Material original, Texture2D tex, Material into = null)
        {
            Material m = into;
            if (!m) m = original ? new Material(original) : new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            else if (original) { m.shader = original.shader; m.CopyPropertiesFromMaterial(original); }
            foreach (var slot in new[] { "_BaseMap", "_MainTex" }) if (m.HasProperty(slot)) m.SetTexture(slot, tex);
            if (!MainTex(original)) foreach (var col in new[] { "_BaseColor", "_Color" }) if (m.HasProperty(col)) m.SetColor(col, Color.white); // (the colour is in the texture now)
            return m;
        }

        /// <summary>Fills a triangle of the texture (pixels whose middle is inside it, plus a thin rim so neighbours meet).</summary>
        static void Fill(Color[] px, bool[] done, int N, Vector2 a, Vector2 b, Vector2 c, Func<float, float, float, Color> colour, bool clampToTexture, bool over = false)
        {
            float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
            if (Mathf.Abs(area) < 1e-9f)
            {
                // a face with no size on the texture still gets its one pixel
                int x = Mathf.FloorToInt(a.x), y = Mathf.FloorToInt(a.y); x = ((x % N) + N) % N; y = ((y % N) + N) % N; int i = y * N + x; px[i] = colour(1, 0, 0); done[i] = true; return;
            }
            int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))) - 1, x1 = Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))) + 1;
            int y0 = Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))) - 1, y1 = Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))) + 1;
            if (x1 - x0 > N * 4 || y1 - y0 > N * 4) return;
            float rim = 0.75f / Mathf.Sqrt(Mathf.Abs(area)); // about a pixel past the edges, in barycentric terms
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float qx = x + 0.5f, qy = y + 0.5f;
                    float w1 = ((qx - a.x) * (c.y - a.y) - (c.x - a.x) * (qy - a.y)) / area, w2 = ((b.x - a.x) * (qy - a.y) - (qx - a.x) * (b.y - a.y)) / area, w0 = 1 - w1 - w2;
                    bool inside = w0 >= 0 && w1 >= 0 && w2 >= 0;
                    if (!inside && (w0 < -rim || w1 < -rim || w2 < -rim)) continue;
                    int xx = x, yy = y;
                    if (clampToTexture) { if (xx < 0 || yy < 0 || xx >= N || yy >= N) continue; }
                    else { xx = ((xx % N) + N) % N; yy = ((yy % N) + N) % N; }
                    int i = yy * N + xx;
                    if (!inside && done[i] && !over) continue; // (the rim never paints over a face; a piece's rim goes over what was there before)
                    float k0 = Mathf.Max(0, w0), k1 = Mathf.Max(0, w1), k2 = Mathf.Max(0, w2), sum = k0 + k1 + k2; if (sum <= 0) continue;
                    px[i] = colour(k0 / sum, k1 / sum, k2 / sum); if (inside) done[i] = true; else if (!done[i]) rimOnly.Add(i);
                }
            if (rimOnly.Count > 0) { foreach (int i in rimOnly) done[i] = true; rimOnly.Clear(); }
        }
        [ThreadStatic] static List<int> s_Rim; static List<int> rimOnly => s_Rim ?? (s_Rim = new List<int>());

        /// <summary>Spreads the edges of what was drawn outwards, so the texture's smaller copies (mipmaps) don't show
        /// seams.</summary>
        static void Bleed(Color[] px, bool[] done, int N, int steps)
        {
            var next = new List<int>(); var add = new List<Color>();
            for (int s = 0; s < steps; s++)
            {
                next.Clear(); add.Clear();
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        int i = y * N + x; if (done[i]) continue; Color sum = Color.clear; int n = 0;
                        if (x > 0 && done[i - 1]) { sum += px[i - 1]; n++; }
                        if (x < N - 1 && done[i + 1]) { sum += px[i + 1]; n++; }
                        if (y > 0 && done[i - N]) { sum += px[i - N]; n++; }
                        if (y < N - 1 && done[i + N]) { sum += px[i + N]; n++; }
                        if (n > 0) { next.Add(i); add.Add(sum / n); }
                    }
                if (next.Count == 0) break;
                for (int k = 0; k < next.Count; k++) { px[next[k]] = add[k]; done[next[k]] = true; }
            }
        }

        // ------------------------------------------------------------------ the model with the new UVs

        /// <summary>A copy of each part's mesh with the new UVs (one material for all of it).</summary>
        public static Mesh[] Meshes(FacePainterSet set, FacePainterModel model, Plan plan, Mesh[] into = null)
        {
            var result = new Mesh[model.parts.Count];
            for (int pi = 0; pi < model.parts.Count; pi++)
            {
                var src = set.parts[pi].mesh; if (!src) continue;
                var e = EditMesh.From(MeshSnapshot.Take(src));
                if (e.uv[0] == null) { e.uv[0] = new List<Vector4>(new Vector4[e.Count]); e.uvDims[0] = 2; }
                var o = EditMesh.LikeOf(e); o.uvDims[0] = 2; o.idx.Clear(); o.topo.Clear(); var tris = new List<int>(); o.idx.Add(tris); o.topo.Add(MeshTopology.Triangles);
                var made = new Dictionary<long, int>(); var p = model.parts[pi];
                for (int f = 0; f < p.Count; f++)
                {
                    int ch = plan.chart[pi][f];
                    for (int c = 0; c < 3; c++)
                    {
                        int v = p.t[f * 3 + c]; long k = ((long)v << 32) | (uint)ch;
                        if (!made.TryGetValue(k, out int nv)) { nv = o.Copy(e, v); var uv = plan.uv[pi][f * 3 + c]; o.uv[0][nv] = new Vector4(uv.x, uv.y, 0, 0); made[k] = nv; }
                        tris.Add(nv);
                    }
                }
                var keep = into != null && pi < into.Length ? into[pi] : null;
                var m = o.ToSnapshot().ToMesh(keep); m.name = src.name + " (painted)";
                if (o.tan != null && o.nrm != null) m.RecalculateTangents();
                result[pi] = m;
            }
            return result;
        }

        // ------------------------------------------------------------------ saving

        public static Texture2D ToTexture(Color32[] px, int size, bool pixelLook)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = pixelLook ? FilterMode.Point : FilterMode.Bilinear };
            t.SetPixels32(px); t.Apply(true); return t;
        }

        public static Texture2D SavePng(Color32[] px, int size, string path, bool pixelLook, bool repeat = false)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false, false); t.SetPixels32(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter imp)
            {
                imp.textureType = TextureImporterType.Default; imp.sRGBTexture = true; imp.alphaSource = TextureImporterAlphaSource.None;
                imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp; imp.filterMode = pixelLook ? FilterMode.Point : FilterMode.Bilinear; imp.mipmapEnabled = !pixelLook;
                imp.maxTextureSize = Mathf.Max(imp.maxTextureSize, Mathf.NextPowerOfTwo(size)); if (pixelLook) imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static Material MakeMaterial(FacePainterSet set, Texture2D tex, bool newUVs, Material into = null)
        {
            var from = set.parts.SelectMany(p => p.materials).FirstOrDefault(m => m && (m.HasProperty("_BaseMap") || m.HasProperty("_MainTex")));
            Material m = into;
            if (!m)
            {
                if (from) m = new Material(from);
                else { var sh = Shader.Find("Universal Render Pipeline/Lit"); m = new Material(sh ? sh : Shader.Find("Standard")); }
            }
            else if (from && m.shader != from.shader) m.shader = from.shader;
            foreach (var slot in new[] { "_BaseMap", "_MainTex" }) if (m.HasProperty(slot)) { m.SetTexture(slot, tex); m.SetTextureScale(slot, Vector2.one); m.SetTextureOffset(slot, Vector2.zero); }
            foreach (var col in new[] { "_BaseColor", "_Color" }) if (m.HasProperty(col)) m.SetColor(col, Color.white);
            if (newUVs)
            {
                // the old maps were made for the old UVs
                foreach (var slot in new[] { "_BumpMap", "_MetallicGlossMap", "_SpecGlossMap", "_OcclusionMap", "_ParallaxMap", "_EmissionMap", "_DetailMask", "_DetailAlbedoMap", "_DetailNormalMap" }) if (m.HasProperty(slot)) m.SetTexture(slot, null);
                foreach (var k in new[] { "_NORMALMAP", "_METALLICSPECGLOSSMAP", "_METALLICGLOSSMAP", "_SPECGLOSSMAP", "_OCCLUSIONMAP", "_PARALLAXMAP", "_DETAIL_MULX2", "_DETAIL_SCALED" }) m.DisableKeyword(k);
            }
            return m;
        }

        public static string Folder(string name) => "Assets/Face Painter/" + name;

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/'); EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static string Clean(string s)
        {
            s = (s ?? "").Trim(); foreach (var ch in Path.GetInvalidFileNameChars()) s = s.Replace(ch.ToString(), "");
            return s.Replace("/", "").Replace("\\", "");
        }

        /// <summary>Puts the baked meshes and materials on an object made of the same parts. On the model's own UVs only
        /// the materials that were painted are swapped (for their painted copies); with new UVs the whole model takes the
        /// new mesh and material.</summary>
        public static void PutOn(FacePainterSet set, GameObject target, Mesh[] meshes, Material mat, bool newUVs, Dictionary<Material, Material> map)
        {
            for (int pi = 0; pi < set.parts.Count; pi++)
            {
                var part = set.parts[pi]; var t = string.IsNullOrEmpty(part.path) ? target.transform : target.transform.Find(part.path); if (!t) continue;
                var mf = t.GetComponent<MeshFilter>(); var smr = t.GetComponent<SkinnedMeshRenderer>(); var rend = t.GetComponent<Renderer>();
                // (the new mesh, or the original back when this bake kept the model's own UVs)
                var mesh = newUVs ? (meshes != null && pi < meshes.Length ? meshes[pi] : null) : part.mesh;
                if (mesh)
                {
                    if (mf && mf.sharedMesh != mesh) { Undo.RecordObject(mf, "Face Painter: put it on"); mf.sharedMesh = mesh; }
                    if (smr && smr.sharedMesh != mesh) { Undo.RecordObject(smr, "Face Painter: put it on"); smr.sharedMesh = mesh; }
                }
                if (!rend) continue;
                Material[] want;
                if (newUVs) want = new[] { mat };
                else want = part.materials.Select(m => m && map != null && map.TryGetValue(m, out var to) ? to : m).ToArray();
                if (want.Length == 0 || want.SequenceEqual(rend.sharedMaterials)) continue;
                Undo.RecordObject(rend, "Face Painter: put it on"); rend.sharedMaterials = want;
            }
        }
    }
}
