using System.Collections.Generic;
using UnityEngine;

namespace HienaDev.DevTools
{
    /// <summary>A flat plane with perfect 0-1 UVs that bends onto the surface of another object, like Blender's Shrinkwrap
    /// (project mode). Put it in front of a curved part (a radar screen, a helmet visor, a barrel label) with its blue arrow
    /// pointing at it: every vertex slides along that arrow until it touches the surface. The model itself isn't changed,
    /// so any texture can go on the plane and lands straight, with no stretching from the model's own UVs.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [AddComponentMenu("HienaDev/Wrap Plane")]
    public class WrapPlane : MonoBehaviour
    {
        public enum Missed { Hide, KeepFlat }

        [Tooltip("The object to wrap onto (its children too). Empty: the parent.")] public GameObject target;
        [Tooltip("Width and height of the flat plane, before wrapping")] public Vector2 size = new Vector2(1, 1);
        [Tooltip("How many squares along the longer side. More follows curves better")] [Range(2, 256)] public int resolution = 48;
        [Tooltip("How far in front of and behind the plane it looks for the surface")] [Min(0.001f)] public float reach = 0.5f;
        [Tooltip("How far it floats above the surface. Raise it if the object pokes through in lines (on flat-sided, low-poly curves)")] [Min(0)] public float lift = 0.005f;
        [Tooltip("Where there's no surface under a spot: leave a hole, or keep it flat there")] public Missed whereNothing = Missed.Hide;
        [Tooltip("Where the surface ends under the plane (the rim of a sphere), find the exact edge instead of a staircase of squares")] public bool smoothEdges = true;
        [Tooltip("Cut the plane where the surface jumps (the edge of a screen into its frame) instead of stretching across")] public bool tearAtSteps = true;
        [Tooltip("How big a jump counts as a step, in squares")] [Range(1, 20)] public float stepSize = 4;
        [Tooltip("Hits on the back of faces are ignored, so it sticks to the side facing the plane")] public bool frontFacesOnly = true;
        [Tooltip("Wrap Planes on the same object stack in this order: a higher layer sits on top of the lower ones where they overlap (lifted again by its own Lift), so they never cut into each other. It's also drawn after them")] [Range(0, 32)] public int layer;
        [Tooltip("On: sits on lower-layer Wrap Planes where they're under it. Off: goes straight onto the object (only Lift keeps them apart)")] public bool onLowerLayers = true;
        [Tooltip("Stop updating (it keeps its current shape)")] public bool frozen;
        /// <summary>Goes up every time it's wrapped again (so higher layers know to follow).</summary>
        [System.NonSerialized] public int Version;

        [SerializeField, HideInInspector] Mesh m_Mesh; [SerializeField, HideInInspector] int m_Owner;
        Bvh m_Bvh; int m_BvhKey; int m_LastKey;

        void OnEnable() { if (!Application.isPlaying) Rebuild(); }
        void OnValidate() { if (isActiveAndEnabled && !Application.isPlaying) m_LastKey = 0; }
        void Update()
        {
            if (Application.isPlaying || frozen) return;
            int key = StateKey(); if (key != m_LastKey) Rebuild();
        }

        GameObject Target => target ? target : transform.parent ? transform.parent.gameObject : null;
        /// <summary>Whether another Wrap Plane counts as surface for this one (a lower layer, with stacking on).</summary>
        bool Under(WrapPlane w) => w && w != this && onLowerLayers && w.layer < layer && w.isActiveAndEnabled;

        int StateKey()
        {
            unchecked
            {
                int h = transform.localToWorldMatrix.GetHashCode() * 31 + size.GetHashCode(); h = h * 31 + resolution; h = h * 31 + reach.GetHashCode(); h = h * 31 + lift.GetHashCode();
                h = h * 31 + (int)whereNothing; h = h * 31 + (tearAtSteps ? 1 : 0); h = h * 31 + stepSize.GetHashCode(); h = h * 31 + (frontFacesOnly ? 1 : 0) + (smoothEdges ? 2 : 0) + (onLowerLayers ? 4 : 0); h = h * 31 + layer; h = h * 31 + TargetKey(); return h;
            }
        }
        int TargetKey()
        {
            var t = Target; if (!t) return 0; unchecked { int h = t.GetHashCode(); foreach (var f in t.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh && f.transform != transform && !f.transform.IsChildOf(transform)) { h = h * 31 + f.sharedMesh.GetHashCode() * 7 + f.transform.localToWorldMatrix.GetHashCode(); var w = f.GetComponent<WrapPlane>(); if (w) h = h * 31 + (Under(w) ? w.Version + 1 : 0); } return h; }
        }

        /// <summary>Wraps the plane again now.</summary>
        public void Rebuild()
        {
            m_LastKey = StateKey(); var t = Target; int tk = TargetKey();
            if (m_Bvh == null || m_BvhKey != tk) { m_Bvh = t ? Bvh.From(t, transform, Under) : null; m_BvhKey = tk; }
            int nx, ny; float aspect = size.x / Mathf.Max(1e-4f, size.y); if (aspect >= 1) { nx = resolution; ny = Mathf.Max(1, Mathf.RoundToInt(resolution / aspect)); } else { ny = resolution; nx = Mathf.Max(1, Mathf.RoundToInt(resolution * aspect)); }
            int vx = nx + 1, vy = ny + 1; var verts = new Vector3[vx * vy]; var uvs = new Vector2[verts.Length]; var hit = new bool[verts.Length]; var depth = new float[verts.Length];
            var dir = transform.forward; var l2w = transform.localToWorldMatrix; var w2l = transform.worldToLocalMatrix; float back = reach;
            for (int y = 0; y < vy; y++) for (int x = 0; x < vx; x++)
                {
                    int i = y * vx + x; var uv = new Vector2(x / (float)nx, y / (float)ny); uvs[i] = uv; var local = new Vector3((uv.x - 0.5f) * size.x, (uv.y - 0.5f) * size.y, 0); verts[i] = local;
                    if (m_Bvh == null) continue; var o = l2w.MultiplyPoint3x4(local) - dir * back;
                    if (m_Bvh.Ray(o, dir, back + reach, frontFacesOnly, out float d, out Vector3 sn)) { var p = o + dir * d + sn * lift; verts[i] = w2l.MultiplyPoint3x4(p); hit[i] = true; depth[i] = d; }
                }
            if (smoothEdges && m_Bvh != null)
            {
                // a point that missed, next to one that hit: slide it back towards that one until it just touches the surface's edge
                var was = (bool[])hit.Clone();
                for (int y = 0; y < vy; y++) for (int x = 0; x < vx; x++)
                    {
                        int i = y * vx + x; if (was[i]) continue; int j = -1;
                        if (x > 0 && was[i - 1]) j = i - 1; else if (x < nx && was[i + 1]) j = i + 1; else if (y > 0 && was[i - vx]) j = i - vx; else if (y < ny && was[i + vx]) j = i + vx; if (j < 0) continue;
                        var pa = new Vector3((uvs[j].x - 0.5f) * size.x, (uvs[j].y - 0.5f) * size.y, 0); var pb = new Vector3((uvs[i].x - 0.5f) * size.x, (uvs[i].y - 0.5f) * size.y, 0); float lo = 0, hi = 1, best = depth[j]; var bestN = -dir;
                        for (int it = 0; it < 8; it++) { float mid = (lo + hi) * 0.5f; var o = l2w.MultiplyPoint3x4(Vector3.Lerp(pa, pb, mid)) - dir * back; if (m_Bvh.Ray(o, dir, back + reach, frontFacesOnly, out float d, out Vector3 sn) && Mathf.Abs(d - depth[j]) < Mathf.Max(size.x, size.y) * 0.25f) { lo = mid; best = d; bestN = sn; } else hi = mid; }
                        if (lo <= 0) continue; var o2 = l2w.MultiplyPoint3x4(Vector3.Lerp(pa, pb, lo)) - dir * back; verts[i] = w2l.MultiplyPoint3x4(o2 + dir * best + bestN * lift); hit[i] = true; depth[i] = best;
                    }
            }
            float cell = Mathf.Max(size.x / nx, size.y / ny), step = cell * stepSize; var tris = new List<int>(nx * ny * 6);
            bool Jump(int a, int b)
            {
                float da = depth[a], db = depth[b]; if (Mathf.Abs(da - db) <= step) return false;
                var mid = new Vector3(((uvs[a].x + uvs[b].x) * 0.5f - 0.5f) * size.x, ((uvs[a].y + uvs[b].y) * 0.5f - 0.5f) * size.y, 0); var o = l2w.MultiplyPoint3x4(mid) - dir * back;
                if (!m_Bvh.Ray(o, dir, back + reach, frontFacesOnly, out float dm, out _)) return true;
                return Mathf.Abs(dm - (da + db) * 0.5f) > Mathf.Abs(da - db) * 0.3f; // a smooth slope passes near the middle; a step lands near one side
            }
            bool Keep(int a, int b, int c)
            {
                if (whereNothing == Missed.Hide && !(hit[a] && hit[b] && hit[c])) return false;
                if (tearAtSteps && hit[a] && hit[b] && hit[c] && (Jump(a, b) || Jump(b, c) || Jump(c, a))) return false;
                return true;
            }
            for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++)
                {
                    int bl = y * vx + x, br = bl + 1, tl = bl + vx, tr = tl + 1; // seen from behind the plane (where its blue arrow starts), like a Quad
                    if (Keep(bl, tl, br)) { tris.Add(bl); tris.Add(tl); tris.Add(br); }
                    if (Keep(br, tl, tr)) { tris.Add(br); tris.Add(tl); tris.Add(tr); }
                }
            if (!m_Mesh || (m_Owner != GetHashCode() && !IsAsset(m_Mesh))) { m_Mesh = new Mesh { name = "Wrapped plane" }; m_Owner = GetHashCode(); } // a copy (Ctrl+D) gets its own mesh
            m_Mesh.Clear(); m_Mesh.indexFormat = verts.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            m_Mesh.vertices = verts; m_Mesh.uv = uvs; m_Mesh.triangles = tris.ToArray(); m_Mesh.RecalculateNormals(); m_Mesh.RecalculateTangents(); m_Mesh.RecalculateBounds();
            var mf = GetComponent<MeshFilter>(); if (mf.sharedMesh != m_Mesh) mf.sharedMesh = m_Mesh; var mr = GetComponent<MeshRenderer>(); if (mr.sortingOrder != layer) mr.sortingOrder = layer; Version++;
#if UNITY_EDITOR
            if (IsAsset(m_Mesh)) UnityEditor.EditorUtility.SetDirty(m_Mesh);
#endif
            HitCount = 0; foreach (var b in hit) if (b) HitCount++; VertexCount = verts.Length;
        }
        static bool IsAsset(Mesh m)
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.Contains(m);
#else
            return true;
#endif
        }
        /// <summary>(for the inspector) how many of the plane's points found the surface</summary>
        [System.NonSerialized] public int HitCount, VertexCount;
        /// <summary>The mesh it made (to save as an asset).</summary>
        public Mesh Mesh => m_Mesh;
        /// <summary>Use a saved copy from now on (so prefabs keep it).</summary>
        public void UseMesh(Mesh m) { m_Mesh = m; GetComponent<MeshFilter>().sharedMesh = m; }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix; Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f); Gizmos.DrawWireCube(Vector3.zero, new Vector3(size.x, size.y, 0));
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.35f); Gizmos.DrawWireCube(new Vector3(0, 0, 0), new Vector3(size.x, size.y, reach * 2));
            for (int i = 0; i < 5; i++) { var p = new Vector3((i % 3 - 1) * size.x * 0.4f, (i / 3 - 0.5f) * size.y * 0.5f, 0); if (i == 4) p = Vector3.zero; Gizmos.DrawLine(p, p + Vector3.forward * reach); }
        }

        // ------------------------------------------------------------------ ray hits on the target's triangles

        /// <summary>The target's triangles in world space, sorted into boxes inside boxes so a ray only tests the few it can hit.</summary>
        class Bvh
        {
            Vector3[] a, b, c; int[] order; readonly List<Node> nodes = new List<Node>();
            struct Node { public Bounds box; public int left, right, start, count; }

            public static Bvh From(GameObject root, Transform skip, System.Func<WrapPlane, bool> under)
            {
                var A = new List<Vector3>(); var B = new List<Vector3>(); var C = new List<Vector3>();
                void Add(Mesh m, Matrix4x4 l2w)
                {
                    if (!m || (Application.isPlaying && !m.isReadable)) return; var v = m.vertices;
                    for (int s = 0; s < m.subMeshCount; s++) { if (m.GetTopology(s) != MeshTopology.Triangles) continue; var t = m.GetTriangles(s); for (int k = 0; k + 2 < t.Length; k += 3) { A.Add(l2w.MultiplyPoint3x4(v[t[k]])); B.Add(l2w.MultiplyPoint3x4(v[t[k + 1]])); C.Add(l2w.MultiplyPoint3x4(v[t[k + 2]])); } }
                }
                foreach (var f in root.GetComponentsInChildren<MeshFilter>()) { if (f.transform == skip || f.transform.IsChildOf(skip)) continue; var wp = f.GetComponent<WrapPlane>(); if (wp && !under(wp)) continue; var r = f.GetComponent<MeshRenderer>(); if (r && !r.enabled) continue; Add(f.sharedMesh, f.transform.localToWorldMatrix); }
                foreach (var sk in root.GetComponentsInChildren<SkinnedMeshRenderer>()) { if (!sk.sharedMesh) continue; var baked = new Mesh(); sk.BakeMesh(baked, true); Add(baked, sk.transform.localToWorldMatrix); if (Application.isPlaying) Destroy(baked); else DestroyImmediate(baked); }
                if (A.Count == 0) return null;
                var h = new Bvh { a = A.ToArray(), b = B.ToArray(), c = C.ToArray() }; h.order = new int[h.a.Length]; for (int i = 0; i < h.order.Length; i++) h.order[i] = i; h.Build(0, h.order.Length); return h;
            }
            Vector3 Mid(int i) => (a[i] + b[i] + c[i]) / 3f;
            int Build(int start, int count)
            {
                var box = new Bounds(a[order[start]], Vector3.zero); for (int k = start; k < start + count; k++) { int i = order[k]; box.Encapsulate(a[i]); box.Encapsulate(b[i]); box.Encapsulate(c[i]); }
                box.Expand(1e-3f + box.size.magnitude * 1e-3f); // a little bigger, so rays that only graze a box still look inside
                int id = nodes.Count; nodes.Add(new Node { box = box, left = -1, right = -1, start = start, count = count });
                if (count <= 4) return id;
                var size = box.size; int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                var keys = new float[count]; for (int k = 0; k < count; k++) keys[k] = Mid(order[start + k])[axis]; var seg = new int[count]; System.Array.Copy(order, start, seg, 0, count); System.Array.Sort(keys, seg); System.Array.Copy(seg, 0, order, start, count);
                int half = count / 2; int l = Build(start, half), r = Build(start + half, count - half); var n = nodes[id]; n.left = l; n.right = r; n.count = 0; nodes[id] = n; return id;
            }
            public bool Ray(Vector3 o, Vector3 d, float max, bool front, out float dist, out Vector3 normal)
            {
                dist = max; bool any = false; normal = -d; var stack = new Stack<int>(); stack.Push(0); var ray = new Ray(o, d);
                while (stack.Count > 0)
                {
                    var n = nodes[stack.Pop()]; if (!n.box.IntersectRay(ray, out float enter) || enter > dist) { if (!n.box.Contains(o)) continue; }
                    if (n.count > 0) { for (int k = n.start; k < n.start + n.count; k++) { int i = order[k]; if (Tri(o, d, a[i], b[i], c[i], front, out float t) && t < dist) { dist = t; any = true; var fn = Vector3.Cross(b[i] - a[i], c[i] - a[i]).normalized; normal = Vector3.Dot(fn, d) > 0 ? -fn : fn; } } }
                    else { stack.Push(n.left); stack.Push(n.right); }
                }
                return any;
            }
            static bool Tri(Vector3 o, Vector3 d, Vector3 v0, Vector3 v1, Vector3 v2, bool front, out float t)
            {
                t = 0; var e1 = v1 - v0; var e2 = v2 - v0; var p = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-9f) return false; if (front && Vector3.Dot(Vector3.Cross(e1, e2), d) > 0) return false; // Unity's front faces turn clockwise: their normal points back at the ray
                // (a little slack, so rays exactly on an edge between two triangles still hit)
                float inv = 1 / det; var s = o - v0; float u = Vector3.Dot(s, p) * inv; const float e = 1e-4f; if (u < -e || u > 1 + e) return false; var q = Vector3.Cross(s, e1); float v = Vector3.Dot(d, q) * inv; if (v < -e || u + v > 1 + e) return false;
                t = Vector3.Dot(e2, q) * inv; return t > 0;
            }
        }
    }
}
