using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HienaDev.DevTools
{
    public enum FacePainterPick { Triangle, FlatFace, SmoothArea, Connected, UVIsland, WholePart }

    /// <summary>The model's triangles as plain numbers, in the model's own space, with who touches whom, so faces can be
    /// clicked, grown into groups and laid flat.</summary>
    public class FacePainterModel
    {
        public class Part
        {
            public Mesh mesh; public Matrix4x4 at; public string name;
            public Vector3[] v; public Vector2[] uv; public int[] t; public int[] sub; public bool hasUV;
            public Vector3[] faceN; public float[] area;   // per triangle, in model space
            public int[] weld;                            // vertex -> vertices in the same place
            public int[][] near;                          // triangle -> triangles sharing an edge (place)
            public int[][] nearUV;                        // triangle -> triangles sharing an edge (same vertices: same UVs)
            public int Count => t.Length / 3;
            public Vector3 P(int tri, int c) => v[t[tri * 3 + c]];
            public Vector2 UV(int tri, int c) => uv[t[tri * 3 + c]];
            /// <summary>The point a corner of a face is (corners in the same place are the same point).</summary>
            public int Point(int tri, int c) => weld[t[tri * 3 + c]];
        }

        public readonly List<Part> parts = new List<Part>();
        public Bounds bounds;
        public float worldArea, uvArea;   // all faces together (UV area in 0..1 squares)
        public int Triangles => parts.Sum(p => p.Count);

        public static FacePainterModel From(IList<FacePainterPart> src)
        {
            var m = new FacePainterModel(); bool first = true;
            foreach (var sp in src)
            {
                var p = new Part { mesh = sp.mesh, at = sp.at, name = sp.mesh ? sp.mesh.name : "(missing)" };
                if (!sp.mesh) { p.v = new Vector3[0]; p.uv = new Vector2[0]; p.t = new int[0]; p.sub = new int[0]; }
                else
                {
                    var mesh = sp.mesh; var local = mesh.vertices; p.v = new Vector3[local.Length];
                    for (int i = 0; i < local.Length; i++) p.v[i] = sp.at.MultiplyPoint3x4(local[i]);
                    p.hasUV = mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0);
                    p.uv = p.hasUV ? mesh.uv : new Vector2[local.Length];
                    var t = new List<int>(); var sub = new List<int>();
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                        var idx = mesh.GetTriangles(s); t.AddRange(idx); for (int i = 0; i < idx.Length / 3; i++) sub.Add(s);
                    }
                    p.t = t.ToArray(); p.sub = sub.ToArray();
                }
                p.faceN = new Vector3[p.Count]; p.area = new float[p.Count];
                for (int i = 0; i < p.Count; i++) { var c = Vector3.Cross(p.P(i, 1) - p.P(i, 0), p.P(i, 2) - p.P(i, 0)); p.area[i] = c.magnitude * 0.5f; p.faceN[i] = Unit(c, Vector3.up); }
                foreach (var q in p.v) { if (first) { m.bounds = new Bounds(q, Vector3.zero); first = false; } else m.bounds.Encapsulate(q); }
                m.parts.Add(p);
            }
            foreach (var p in m.parts) for (int f = 0; f < p.Count; f++) { m.worldArea += p.area[f]; if (p.hasUV) m.uvArea += UVArea(p, f); }
            float g = Mathf.Max(1e-9f, m.bounds.size.magnitude * 1e-5f);
            foreach (var p in m.parts) Connect(p, g);
            return m;
        }

        static void Connect(Part p, float g)
        {
            var same = new Dictionary<Vector3Int, int>(); p.weld = new int[p.v.Length];
            for (int i = 0; i < p.v.Length; i++) { var k = new Vector3Int(Mathf.RoundToInt(p.v[i].x / g), Mathf.RoundToInt(p.v[i].y / g), Mathf.RoundToInt(p.v[i].z / g)); if (!same.TryGetValue(k, out int q)) same[k] = q = i; p.weld[i] = q; }
            var byPlace = new Dictionary<long, List<int>>(); var byIndex = new Dictionary<long, List<int>>();
            long E(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            for (int f = 0; f < p.Count; f++)
                for (int e = 0; e < 3; e++)
                {
                    int a = p.t[f * 3 + e], b = p.t[f * 3 + (e + 1) % 3];
                    var k = E(p.weld[a], p.weld[b]); if (!byPlace.TryGetValue(k, out var l)) byPlace[k] = l = new List<int>(2); l.Add(f);
                    var k2 = E(a, b); if (!byIndex.TryGetValue(k2, out var l2)) byIndex[k2] = l2 = new List<int>(2); l2.Add(f);
                }
            var near = new List<int>[p.Count]; var nearUV = new List<int>[p.Count];
            for (int f = 0; f < p.Count; f++) { near[f] = new List<int>(3); nearUV[f] = new List<int>(3); }
            foreach (var l in byPlace.Values) for (int i = 0; i < l.Count; i++) for (int j = 0; j < l.Count; j++) if (i != j && !near[l[i]].Contains(l[j])) near[l[i]].Add(l[j]);
            foreach (var l in byIndex.Values) for (int i = 0; i < l.Count; i++) for (int j = 0; j < l.Count; j++) if (i != j && !nearUV[l[i]].Contains(l[j])) nearUV[l[i]].Add(l[j]);
            p.near = near.Select(x => x.ToArray()).ToArray(); p.nearUV = nearUV.Select(x => x.ToArray()).ToArray();
        }

        // ------------------------------------------------------------------ clicking

        /// <summary>The triangle under a ray given in model space.</summary>
        public bool Hit(Ray ray, out int part, out int tri)
        {
            part = tri = -1; float best = float.MaxValue;
            for (int pi = 0; pi < parts.Count; pi++)
            {
                var p = parts[pi]; var o = ray.origin; var d = ray.direction;
                for (int f = 0; f < p.Count; f++)
                {
                    Vector3 a = p.P(f, 0), e1 = p.P(f, 1) - a, e2 = p.P(f, 2) - a, q = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, q);
                    if (det == 0) continue; float inv = 1 / det; var s = o - a; float u = inv * Vector3.Dot(s, q); if (u < 0 || u > 1) continue;
                    var r = Vector3.Cross(s, e1); float w = inv * Vector3.Dot(d, r); if (w < 0 || u + w > 1) continue; float k = inv * Vector3.Dot(e2, r);
                    if (k <= 0 || k >= best) continue; best = k; part = pi; tri = f;
                }
            }
            return tri >= 0;
        }

        /// <summary>The faces a click on one triangle picks.</summary>
        public List<int> Grow(int part, int tri, FacePainterPick how, float angle, Func<int, bool> allowed = null)
        {
            var p = parts[part]; var got = new List<int>();
            if (how == FacePainterPick.Triangle) { got.Add(tri); return got; }
            if (how == FacePainterPick.WholePart) { for (int f = 0; f < p.Count; f++) if (allowed == null || allowed(f)) got.Add(f); return got; }
            float cos = Mathf.Cos(Mathf.Clamp(angle, 0.01f, 180f) * Mathf.Deg2Rad); var seed = p.faceN[tri];
            var seen = new HashSet<int> { tri }; var todo = new Stack<int>(); todo.Push(tri);
            var near = how == FacePainterPick.UVIsland ? p.nearUV : p.near;
            while (todo.Count > 0)
            {
                int f = todo.Pop(); got.Add(f);
                foreach (int g in near[f])
                {
                    if (seen.Contains(g)) continue;
                    if (allowed != null && !allowed(g)) continue;
                    if (how == FacePainterPick.FlatFace && Vector3.Dot(p.faceN[g], seed) < cos) continue;
                    if (how == FacePainterPick.SmoothArea && Vector3.Dot(p.faceN[g], p.faceN[f]) < cos) continue;
                    seen.Add(g); todo.Push(g);
                }
            }
            return got;
        }

        /// <summary>Splits faces into flat groups (each no more bent than <paramref name="angle"/> from where it started).</summary>
        public List<List<int>> FlatGroups(int part, IEnumerable<int> faces, float angle, bool sameSubmesh = true)
        {
            var p = parts[part]; var left = new HashSet<int>(faces); var groups = new List<List<int>>(); float cos = Mathf.Cos(angle * Mathf.Deg2Rad);
            foreach (int start in left.OrderBy(x => x).ToList())
            {
                if (!left.Contains(start)) continue;
                var g = new List<int>(); var todo = new Stack<int>(); todo.Push(start); left.Remove(start); var seed = p.faceN[start];
                while (todo.Count > 0)
                {
                    int f = todo.Pop(); g.Add(f);
                    foreach (int n in p.near[f]) if (left.Contains(n) && Vector3.Dot(p.faceN[n], seed) >= cos && (!sameSubmesh || p.sub[n] == p.sub[start])) { left.Remove(n); todo.Push(n); }
                }
                groups.Add(g);
            }
            return groups;
        }

        // ------------------------------------------------------------------ laying faces flat

        /// <summary>Faces laid flat: three points per face, and the box around them all.</summary>
        public class Flat
        {
            public readonly Dictionary<Vector2Int, Vector2[]> corners = new Dictionary<Vector2Int, Vector2[]>();
            public Vector2 min, max; public float worldArea, flatArea;
            public Vector2 Size => new Vector2(Mathf.Max(1e-6f, max.x - min.x), Mathf.Max(1e-6f, max.y - min.y));
            public Vector2 Mid => (min + max) * 0.5f;
        }

        /// <summary>Direction of <paramref name="v"/> with length 1. Unlike Vector3.normalized this also works for tiny
        /// vectors (models modelled in metres but imported 100 times too small have faces far below Unity's 1e-5 limit).</summary>
        public static Vector3 Unit(Vector3 v, Vector3 fallback)
        {
            double x = v.x, y = v.y, z = v.z, m = System.Math.Sqrt(x * x + y * y + z * z);
            return m > 0 && !double.IsInfinity(m) ? new Vector3((float)(x / m), (float)(y / m), (float)(z / m)) : fallback;
        }

        /// <summary>Lays faces flat: straight onto their average plane as seen from the front, or in the shape they have on
        /// the model's own UVs (scaled to the model's size).</summary>
        public Flat LayFlat(IList<Vector2Int> faces, FacePainterLayout how)
        {
            var r = new Flat(); if (faces.Count == 0) { r.min = Vector2.zero; r.max = Vector2.one; return r; }
            var valid = faces.Where(f => f.x >= 0 && f.x < parts.Count && f.y >= 0 && f.y < parts[f.x].Count).ToList();
            if (valid.Count == 0) { r.min = Vector2.zero; r.max = Vector2.one; return r; }
            Vector3 n = Vector3.zero, mid = Vector3.zero; float area = 0;
            foreach (var f in valid) { var p = parts[f.x]; n += p.faceN[f.y] * p.area[f.y]; area += p.area[f.y]; mid += (p.P(f.y, 0) + p.P(f.y, 1) + p.P(f.y, 2)) / 3f * p.area[f.y]; }
            mid /= Mathf.Max(1e-12f, area); r.worldArea = area;
            if (how == FacePainterLayout.ModelUVs && parts[valid[0].x].hasUV)
            {
                float uvArea = 0;
                foreach (var f in valid) { var p = parts[f.x]; Vector2 a = p.UV(f.y, 0), b = p.UV(f.y, 1), c = p.UV(f.y, 2); uvArea += Mathf.Abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) * 0.5f; }
                float k = uvArea > 1e-12f ? Mathf.Sqrt(area / uvArea) : 1f;
                foreach (var f in valid) { var p = parts[f.x]; r.corners[f] = new[] { p.UV(f.y, 0) * k, p.UV(f.y, 1) * k, p.UV(f.y, 2) * k }; }
            }
            else
            {
                n = Unit(n, parts[valid[0].x].faceN[valid[0].y]); if (n == Vector3.zero) n = Vector3.forward;
                var upish = Mathf.Abs(Vector3.Dot(n, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
                var right = Unit(Vector3.Cross(n, upish), Vector3.right); var up = Unit(Vector3.Cross(right, n), Vector3.up);
                foreach (var f in valid) { var p = parts[f.x]; var c = new Vector2[3]; for (int i = 0; i < 3; i++) { var d = p.P(f.y, i) - mid; c[i] = new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, up)); } r.corners[f] = c; }
            }
            bool first = true;
            foreach (var c in r.corners.Values) foreach (var q in c) { if (first) { r.min = r.max = q; first = false; } else { r.min = Vector2.Min(r.min, q); r.max = Vector2.Max(r.max, q); } }
            foreach (var c in r.corners.Values) r.flatArea += Mathf.Abs((c[1].x - c[0].x) * (c[2].y - c[0].y) - (c[2].x - c[0].x) * (c[1].y - c[0].y)) * 0.5f;
            return r;
        }

        // ------------------------------------------------------------------ the model's own UVs

        public static float UVArea(Part p, int f) { Vector2 a = p.UV(f, 0), b = p.UV(f, 1), c = p.UV(f, 2); return Mathf.Abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) * 0.5f; }

        /// <summary>True when some faces have far too little room on the model's own UVs to show a picture (many models
        /// give a face a tiny spot, or even a single point, of a colour palette texture).</summary>
        public bool TooSmallOnUVs(IList<Vector2Int> faces, int size)
        {
            if (faces.Count == 0 || uvArea <= 0 || worldArea <= 0) return false;
            float uv = 0, world = 0;
            foreach (var f in faces) { if (f.x < 0 || f.x >= parts.Count || f.y < 0 || f.y >= parts[f.x].Count) continue; var p = parts[f.x]; if (!p.hasUV) return true; uv += UVArea(p, f.y); world += p.area[f.y]; }
            if (world <= 0) return false;
            float pixels = uv * size * size, fair = uvArea / worldArea;
            return pixels < 24 * 24 || uv / world < fair * 0.2f;
        }

        /// <summary>True when the model's UVs give every face its own place on the texture (nothing on top of anything else,
        /// nothing outside 0..1), so a texture can be painted on them without making new ones.</summary>
        public bool UVsAreUsable(out string why)
        {
            why = "";
            if (parts.Any(p => !p.hasUV)) { why = "it has no UVs"; return false; }
            const int N = 256; var hit = new byte[N * N]; long overlap = 0, covered = 0;
            foreach (var p in parts)
                for (int f = 0; f < p.Count; f++)
                {
                    Vector2 a = p.UV(f, 0), b = p.UV(f, 1), c = p.UV(f, 2);
                    if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) < -0.01f || Mathf.Max(a.x, Mathf.Max(b.x, c.x)) > 1.01f || Mathf.Min(a.y, Mathf.Min(b.y, c.y)) < -0.01f || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) > 1.01f) { why = "its UVs go outside the texture (it repeats)"; return false; }
                    a *= N; b *= N; c *= N; float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y); if (Mathf.Abs(area) < 1e-6f) continue;
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)))), x1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), y1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                        {
                            float px = x + 0.5f, py = y + 0.5f; float w1 = ((px - a.x) * (c.y - a.y) - (c.x - a.x) * (py - a.y)) / area, w2 = ((b.x - a.x) * (py - a.y) - (px - a.x) * (b.y - a.y)) / area;
                            // (only well inside the triangle: edges shared by neighbours aren't overlaps)
                            if (w1 < 0.02f || w2 < 0.02f || 1 - w1 - w2 < 0.02f) continue;
                            int i = y * N + x; if (hit[i] > 0) overlap++; else covered++; if (hit[i] < 255) hit[i]++;
                        }
                }
            if (covered == 0) { why = "its UVs are empty"; return false; }
            if (overlap > covered * 0.01f) { why = "some faces share the same part of the texture"; return false; }
            return true;
        }
    }
}
