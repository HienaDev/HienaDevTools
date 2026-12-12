using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HienaDev.DevTools
{
    /// <summary>
    /// Face Painter. Pick a model, add pictures, click faces of the model and place each one over a part of a picture
    /// (move, size, turn it). Every piece is kept, a picture can be used by many pieces and good spots on a picture can
    /// be kept and used again. Bake makes one texture for the model from all of it (and new UVs when the model's own
    /// can't hold it). Random paints and shuffles it for quick variations. Painted in the same style as the Cinematic
    /// Editor, the Audio Trimmer and Texture Studio.
    /// </summary>
    public partial class FacePainterWindow : EditorWindow
    {
        [SerializeField] FacePainterSet m_Set;
        [SerializeField] GameObject m_Target;
        [SerializeField] FacePainterPick m_PickHow = FacePainterPick.FlatFace;
        [SerializeField] float m_FlatAngle = 5f, m_SmoothAngle = 35f;
        [SerializeField] FacePainterView.Look m_Look = FacePainterView.Look.Result;
        [SerializeField] int m_Selected = -1;
        [SerializeField] Texture2D m_Picture;
        [SerializeField] float m_SideW = 290, m_PicW = 420;
        [SerializeField] bool m_ShowRandomPieces;

        FacePainterModel m_Model; string m_ModelKey; bool m_UVsOk; string m_WhyUVs = "";
        FacePainterView m_View;
        Mesh m_Overlay, m_HoverMesh; bool m_OverlayDirty = true;
        readonly List<Vector2Int> m_Pick = new List<Vector2Int>();   // faces looked at, not painted yet
        FacePainterFrame m_PickFrame; int m_PickFor = -1;          // where the picked faces would go on the picture
        Vector2Int m_HoverFace = new Vector2Int(-1, -1); List<int> m_HoverGroup;
        FacePainterBake.Plan m_Plan; Mesh[] m_PreviewMeshes; bool m_PreviewNewUVs;
        bool m_Dirty = true, m_Sharp; double m_ChangedAt;
        Vector2 m_SideScroll;

        // ---- look (the Cinematic Editor's palette)
        static readonly Color Accent = new Color(1f, 0.62f, 0.2f);
        static Color Bg => EditorGUIUtility.isProSkin ? new Color(0.12f, 0.125f, 0.15f) : new Color(0.72f, 0.73f, 0.76f);
        static Color Panel => EditorGUIUtility.isProSkin ? new Color(0.17f, 0.18f, 0.215f) : new Color(0.83f, 0.84f, 0.87f);
        static Color PanelHi => EditorGUIUtility.isProSkin ? new Color(0.22f, 0.235f, 0.28f) : new Color(0.9f, 0.9f, 0.93f);
        static Color Ink(float a) => EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, a) : new Color(0f, 0f, 0f, a);
        GUIStyle m_Head, m_Title, m_Big, m_Name, m_Hint, m_Empty, m_Pill, m_PillOn, m_Small; Texture2D m_PanelTex;

        [MenuItem("Tools/Face Painter", false, 162)]
        public static void Open() { var w = OpenWindow(); if (!w.m_Set) w.UseSelection(true); }
        static FacePainterWindow OpenWindow() { var w = GetWindow<FacePainterWindow>("Face Painter"); w.minSize = new Vector2(900, 560); return w; }
        [MenuItem("GameObject/HienaDev/Face Painter (paint this model)", false, 30)]
        static void OpenOnObject() { var w = OpenWindow(); w.UseSelection(false); }
        [MenuItem("Assets/Face Painter/Paint This Model", false, 1110)]
        static void OpenOnAsset() { var w = OpenWindow(); w.UseSelection(false); }
        [MenuItem("Assets/Face Painter/Paint This Model", true)]
        static bool CanOpenOnAsset() => Selection.activeObject is GameObject g && HasMeshes(g);
        [UnityEditor.Callbacks.OnOpenAsset]
#if UNITY_6000_6_OR_NEWER
        static bool OpenSet(EntityId id, int line) { if (!(EditorUtility.EntityIdToObject(id) is FacePainterSet s)) return false; OpenWindow().Load(s, null); return true; }
#else
        static bool OpenSet(int id, int line) { if (!(EditorUtility.InstanceIDToObject(id) is FacePainterSet s)) return false; OpenWindow().Load(s, null); return true; }
#endif

        static bool HasMeshes(GameObject g) => g && (g.GetComponentsInChildren<MeshFilter>(true).Any(f => f.sharedMesh) || g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s => s.sharedMesh));

        void OnEnable()
        {
            wantsMouseMove = true; Undo.undoRedoPerformed += OnUndo;
            if (!m_Set) RestoreSession();
            Changed(true);
        }
        void OnDisable()
        {
            KeepSession(); Undo.undoRedoPerformed -= OnUndo;
            m_View?.Dispose(); m_View = null;
            foreach (var o in new UnityEngine.Object[] { m_Overlay, m_HoverMesh, m_PanelTex, m_AtlasMat }) if (o) DestroyImmediate(o);
            foreach (var t in m_LayerTex.Values) if (t) DestroyImmediate(t); m_LayerTex.Clear(); foreach (var m in m_PreviewMats.Values) if (m) DestroyImmediate(m); m_PreviewMats.Clear(); m_Bases.Clear(); m_QuickBases.Clear();
            FreePreviewMeshes();
        }
        void OnLostFocus() => KeepSession();
        void OnUndo() { if (!m_Set) return; foreach (var p in m_Set.pieces) p.Touched(); if (m_Selected >= m_Set.pieces.Count) m_Selected = m_Set.pieces.Count - 1; Changed(true); Repaint(); }
        void FreePreviewMeshes() { if (m_PreviewMeshes != null) foreach (var m in m_PreviewMeshes) if (m) DestroyImmediate(m); m_PreviewMeshes = null; }

        FacePainterPiece Selected => m_Set && m_Selected >= 0 && m_Selected < m_Set.pieces.Count ? m_Set.pieces[m_Selected] : null;

        /// <summary>Something changed: the preview is drawn again (quickly now, sharp a moment later).</summary>
        void Changed(bool faces = false)
        {
            m_Dirty = true; m_Sharp = false; m_ChangedAt = EditorApplication.timeSinceStartup;
            if (faces) { m_OverlayDirty = true; m_HoverGroup = null; m_HoverFace = new Vector2Int(-1, -1); }
            if (m_Set && EditorUtility.IsPersistent(m_Set)) EditorUtility.SetDirty(m_Set);
        }

        void Update()
        {
            if (!m_Set) return;
            double idle = EditorApplication.timeSinceStartup - m_ChangedAt;
            if (m_Dirty && idle > 0.03) { Preview(false); m_Dirty = false; Repaint(); }
            else if (!m_Dirty && !m_Sharp && idle > 0.35) { Preview(true); m_Sharp = true; Repaint(); }
        }

        // ================================================================ the model

        FacePainterModel Model()
        {
            if (!m_Set) return null;
            var key = string.Join(",", m_Set.parts.Select(p => p.mesh ? p.mesh.GetHashCode() + ":" + p.mesh.vertexCount : "0"));
            if (m_Model == null || key != m_ModelKey)
            {
                m_Model = FacePainterModel.From(m_Set.parts); m_ModelKey = key; m_UVsOk = m_Model.UVsAreUsable(out m_WhyUVs);
                m_Plan = null; FreePreviewMeshes(); m_OverlayDirty = true;
            }
            return m_Model;
        }

        /// <summary>New UVs only when asked for, or when the model has none: by default the painting goes on top of the
        /// model's own texture, on its own UVs.</summary>
        bool NewUVs()
        {
            var m = Model(); if (m == null) return false;
            if (m_Set.bake.uvs == FacePainterUVs.MakeNew) return true;
            if (m_Set.bake.uvs == FacePainterUVs.KeepTheModels) return false;
            return m.parts.Any(p => !p.hasUV);
        }
        string WhyNewUVs() => "the model has no UVs";

        readonly Dictionary<int, Texture2D> m_LayerTex = new Dictionary<int, Texture2D>();
        readonly Dictionary<int, FacePainterBake.Base> m_Bases = new Dictionary<int, FacePainterBake.Base>(), m_QuickBases = new Dictionary<int, FacePainterBake.Base>();
        readonly Dictionary<Material, Material> m_PreviewMats = new Dictionary<Material, Material>(); Material m_AtlasMat; List<int> m_Painted = new List<int>();

        /// <summary>Draws the painting so far onto the preview textures (one for each of the model's textures that has
        /// paint on it; with new UVs, one for all).</summary>
        void Preview(bool sharp)
        {
            var model = Model(); if (model == null || model.parts.Count == 0) return;
            try
            {
                bool nu = NewUVs(); int planSize = Mathf.Min(1024, FacePainterBake.SizeOf(m_Set));
                var old = m_Plan; m_Plan = FacePainterBake.MakePlan(m_Set, model, nu, planSize, m_Plan);
                if (nu && (m_Plan != old || m_PreviewMeshes == null || !m_PreviewNewUVs))
                {
                    var made = FacePainterBake.Meshes(m_Set, model, m_Plan, m_PreviewMeshes);
                    foreach (var m in made) if (m) m.hideFlags = HideFlags.HideAndDontSave;
                    m_PreviewMeshes = made;
                }
                if (!nu && m_PreviewMeshes != null) FreePreviewMeshes();
                if (nu != m_PreviewNewUVs) { m_Bases.Clear(); m_QuickBases.Clear(); }
                m_PreviewNewUVs = nu;
                m_Painted = FacePainterBake.PaintedLayers(m_Set, m_Plan);
                foreach (int li in m_Painted)
                {
                    var L = m_Plan.layers[li]; int full = nu ? planSize : Mathf.Min(1024, L.Size(m_Set));
                    int size = sharp ? full : Mathf.Min(512, full);
                    var bases = sharp ? m_Bases : m_QuickBases; bases.TryGetValue(li, out var bs);
                    var px = FacePainterBake.Draw(m_Set, model, m_Plan, li, size, ref bs); bases[li] = bs;
                    m_LayerTex.TryGetValue(li, out var tex);
                    if (!tex || tex.width != size) { if (tex) DestroyImmediate(tex); tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { hideFlags = HideFlags.HideAndDontSave }; m_LayerTex[li] = tex; }
                    tex.wrapMode = nu ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; tex.filterMode = m_Set.bake.pixelLook ? FilterMode.Point : FilterMode.Bilinear;
                    tex.SetPixels32(px); tex.Apply(true);
                }
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>What each part of the model is drawn with in the preview.</summary>
        Material PreviewMaterial(int part, int sub)
        {
            var mats = part < m_Set.parts.Count ? m_Set.parts[part].materials : null;
            var orig = mats != null && mats.Length > 0 ? mats[Mathf.Min(sub, mats.Length - 1)] : null;
            if (m_Look == FacePainterView.Look.Original || m_Plan == null) return orig;
            if (m_PreviewNewUVs)
            {
                if (!m_LayerTex.TryGetValue(0, out var at) || !at) return orig;
                if (!m_AtlasMat) m_AtlasMat = FacePainterBake.MakeMaterial(m_Set, at, true); m_AtlasMat.hideFlags = HideFlags.HideAndDontSave;
                foreach (var slot in new[] { "_BaseMap", "_MainTex" }) if (m_AtlasMat.HasProperty(slot)) m_AtlasMat.SetTexture(slot, at);
                return m_AtlasMat;
            }
            if (!orig) return null;
            int li = m_Plan.layers.FindIndex(L => L.materials.Contains(orig));
            if (li < 0 || !m_Painted.Contains(li) || !m_LayerTex.TryGetValue(li, out var tex) || !tex) return orig;
            if (!m_PreviewMats.TryGetValue(orig, out var pm) || !pm) { pm = FacePainterBake.CopyWith(orig, tex); pm.hideFlags = HideFlags.HideAndDontSave; m_PreviewMats[orig] = pm; }
            foreach (var slot in new[] { "_BaseMap", "_MainTex" }) if (pm.HasProperty(slot)) pm.SetTexture(slot, tex);
            return pm;
        }

        void Overlay()
        {
            var model = Model(); if (model == null) return; m_OverlayDirty = false;
            var faces = new List<(Vector2Int, Color)>();
            for (int i = 0; i < m_Set.pieces.Count; i++)
            {
                var p = m_Set.pieces[i]; bool sel = i == m_Selected;
                if (m_Look != FacePainterView.Look.Pieces && !sel) continue;
                var c = sel && m_Look != FacePainterView.Look.Pieces ? new Color(Accent.r, Accent.g, Accent.b, 0.32f) : PieceColour(i, sel ? 0.9f : 0.6f);
                foreach (var f in p.faces) faces.Add((f, c));
            }
            var pick = new Color(1f, 0.85f, 0.2f, 0.5f); foreach (var f in m_Pick) faces.Add((f, pick));
            m_Overlay = FacePainterView.FacesMesh(model, faces, m_Overlay);
        }

        static Color PieceColour(int i, float a) { var c = Color.HSVToRGB((i * 0.618034f + 0.08f) % 1f, 0.6f, 1f); c.a = a; return c; }

        // ================================================================ styles

        void Styles()
        {
            if (m_Head != null && m_PanelTex) return;
            m_PanelTex = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave }; m_PanelTex.SetPixel(0, 0, Panel); m_PanelTex.Apply();
            m_Head = new GUIStyle(EditorStyles.boldLabel) { fontSize = 10, normal = { textColor = Ink(0.45f) } };
            m_Title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, normal = { textColor = Ink(0.9f) } };
            m_Big = new GUIStyle(EditorStyles.boldLabel) { fontSize = 16, normal = { textColor = Ink(0.92f) } };
            m_Name = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14, normal = { textColor = Ink(0.92f) }, clipping = TextClipping.Clip };
            m_Hint = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, normal = { textColor = Ink(0.5f) } };
            m_Small = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = Ink(0.75f) }, clipping = TextClipping.Clip };
            m_Empty = new GUIStyle(EditorStyles.label) { fontSize = 13, wordWrap = true, alignment = TextAnchor.MiddleCenter, normal = { textColor = Ink(0.55f) } };
            m_Pill = new GUIStyle(EditorStyles.miniButton) { fontSize = 11, fixedHeight = 22, padding = new RectOffset(9, 9, 2, 2) };
            m_PillOn = new GUIStyle(m_Pill) { fontStyle = FontStyle.Bold };
        }

        bool Pill(string text, bool on, string tip = "", float width = 0)
        {
            var old = GUI.backgroundColor; if (on) GUI.backgroundColor = Accent;
            bool click = width > 0 ? GUILayout.Button(new GUIContent(text, tip), on ? m_PillOn : m_Pill, GUILayout.Width(width)) : GUILayout.Button(new GUIContent(text, tip), on ? m_PillOn : m_Pill);
            GUI.backgroundColor = old; return click;
        }

        static int Popup(GUIContent label, int index, string[] names, float w) => EditorGUILayout.Popup(label, index, names.Select(n => new GUIContent(n)).ToArray(), GUILayout.Width(w));
        static int Popup(GUIContent label, int index, string[] names) => EditorGUILayout.Popup(label, index, names.Select(n => new GUIContent(n)).ToArray());

        bool AccentButton(string text, string tip, params GUILayoutOption[] o)
        {
            var old = GUI.backgroundColor; GUI.backgroundColor = Accent;
            bool click = GUILayout.Button(new GUIContent(text, tip), new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, fontSize = 12 }, o);
            GUI.backgroundColor = old; return click;
        }

        // ================================================================ frame

        void OnGUI()
        {
            Styles();
            var e = Event.current;
            if (e.type == EventType.MouseMove) Repaint();
            if (m_Set && e.type != EventType.Layout && e.type != EventType.Repaint && e.type != EventType.MouseMove) Undo.RecordObject(m_Set, "Face Painter");
            EditorGUI.DrawRect(new Rect(0, 0, position.width, position.height), Bg);
            const float barH = 46, gap = 6;
            TopBar(new Rect(0, 0, position.width, barH));
            var body = new Rect(0, barH, position.width, position.height - barH);
            if (!m_Set) { Welcome(body); return; }
            m_SideW = Mathf.Clamp(m_SideW, 230, 420); m_PicW = Mathf.Clamp(m_PicW, 300, Mathf.Max(300, body.width - m_SideW - 300));
            var side = new Rect(body.x + gap, body.y + gap, m_SideW, body.height - gap * 2);
            var pic = new Rect(body.xMax - gap - m_PicW, side.y, m_PicW, side.height);
            var view = new Rect(side.xMax + gap, side.y, pic.x - side.xMax - gap * 2, side.height);
            m_SideW = Splitter(1, new Rect(side.xMax, side.y, gap, side.height), m_SideW, 1);
            m_PicW = Splitter(2, new Rect(pic.x - gap, side.y, gap, side.height), m_PicW, -1);
            EditorGUI.BeginChangeCheck();
            SideColumn(side);
            PicturePanel(pic);
            if (EditorGUI.EndChangeCheck()) Changed();
            ModelPanel(view);
        }

        int m_DragSplit;
        float Splitter(int id, Rect r, float value, int sign)
        {
            EditorGUIUtility.AddCursorRect(r, MouseCursor.ResizeHorizontal); var e = Event.current;
            if (e.type == EventType.MouseDown && r.Contains(e.mousePosition)) { m_DragSplit = id; e.Use(); }
            if (m_DragSplit == id && e.type == EventType.MouseDrag) { value += e.delta.x * sign; e.Use(); Repaint(); }
            if (m_DragSplit == id && e.type == EventType.MouseUp) { m_DragSplit = 0; e.Use(); }
            return value;
        }

        void TopBar(Rect r)
        {
            EditorGUI.DrawRect(r, Panel); EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1, r.width, 1), Ink(0.06f));
            GUILayout.BeginArea(new Rect(r.x + 12, r.y + 10, r.width - 24, r.height - 12));
            GUILayout.BeginHorizontal();
            GUILayout.Label("Face Painter", m_Big, GUILayout.Width(118));
            if (m_Set)
            {
                GUILayout.Space(6);
                string nm = EditorUtility.IsPersistent(m_Set) ? m_Set.name : "not saved yet";
                GUILayout.Label(new GUIContent(nm, EditorUtility.IsPersistent(m_Set) ? AssetDatabase.GetAssetPath(m_Set) : "Save (or Bake) asks for a name"), new GUIStyle(m_Hint) { wordWrap = false, fontSize = 11, alignment = TextAnchor.MiddleLeft, normal = { textColor = EditorUtility.IsPersistent(m_Set) ? Accent : Ink(0.45f) } }, GUILayout.Height(24), GUILayout.MaxWidth(240));
            }
            GUILayout.FlexibleSpace();
            if (m_Set)
            {
                if (GUILayout.Button(new GUIContent("Start over", "A new, empty painting for the same model (Undo brings it back)"), GUILayout.Height(26), GUILayout.Width(78))) StartOver();
                if (GUILayout.Button(new GUIContent("↶ Undo", "Undo the last change (Ctrl+Z)"), GUILayout.Height(26), GUILayout.Width(70))) Undo.PerformUndo();
                if (GUILayout.Button(new GUIContent("Redo ↷", "Redo (Ctrl+Y)"), GUILayout.Height(26), GUILayout.Width(70))) Undo.PerformRedo();
                GUILayout.Space(8);
                if (GUILayout.Button(new GUIContent("Save", "Keeps the painting (pieces, pictures, spots) as an asset, to open again later. Asks for a name the first time"), GUILayout.Height(26), GUILayout.Width(60))) EditorApplication.delayCall += () => SaveSet();
                if (AccentButton("  Bake texture  ", "Makes the texture (and new UVs when needed) from every piece, plus a material, and puts them on the model", GUILayout.Height(26), GUILayout.Width(130))) EditorApplication.delayCall += () => BakeNow(false);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void Welcome(Rect body)
        {
            var c = new Rect(body.center.x - 230, body.center.y - 110, 460, 220); EditorGUI.DrawRect(c, Panel);
            GUILayout.BeginArea(new Rect(c.x + 20, c.y + 18, c.width - 40, c.height - 30));
            GUILayout.Label("Pick a model to paint", m_Name);
            GUILayout.Space(6);
            GUILayout.Label("Select an object in the scene (or a model or prefab in the Project window) and press the button, or drop it here. Then add pictures, click faces of the model and place each one on a picture. Bake makes one texture from all of it.", m_Hint);
            GUILayout.Space(12);
            using (new EditorGUI.DisabledScope(!(Selection.activeObject is GameObject g && HasMeshes(g))))
                if (AccentButton(Selection.activeObject is GameObject sg && HasMeshes(sg) ? "Paint " + sg.name : "Select a model first", "", GUILayout.Height(30))) UseSelection(false);
            GUILayout.EndArea();
            DropModel(body);
        }

        void DropModel(Rect r)
        {
            var e = Event.current;
            if ((e.type == EventType.DragUpdated || e.type == EventType.DragPerform) && r.Contains(e.mousePosition))
            {
                var g = DragAndDrop.objectReferences.OfType<GameObject>().FirstOrDefault(HasMeshes); var s = DragAndDrop.objectReferences.OfType<FacePainterSet>().FirstOrDefault();
                if (!g && !s) return;
                DragAndDrop.visualMode = DragAndDropVisualMode.Link;
                if (e.type == EventType.DragPerform) { DragAndDrop.AcceptDrag(); if (s) Load(s, null); else SetTarget(g, true); }
                e.Use();
            }
        }

        // ================================================================ the model view (middle)

        void ModelPanel(Rect r)
        {
            EditorGUI.DrawRect(r, Panel);
            // what a click picks, and how it looks
            var bar = new Rect(r.x + 8, r.y + 8, r.width - 16, 24);
            GUILayout.BeginArea(bar); GUILayout.BeginHorizontal();
            GUILayout.Label("A CLICK PICKS", m_Head, GUILayout.Width(84), GUILayout.Height(22));
            PickPill("Triangle", FacePainterPick.Triangle, "Only the triangle you click");
            PickPill("Flat face", FacePainterPick.FlatFace, "The flat face you click (a square is two triangles), up to the angle on the right");
            PickPill("Smooth area", FacePainterPick.SmoothArea, "Grows over the surface until it meets a sharp edge (the angle on the right)");
            PickPill("UV island", FacePainterPick.UVIsland, "The faces joined to it on the model's own UVs");
            PickPill("Connected", FacePainterPick.Connected, "Everything joined to it");
            PickPill("Whole part", FacePainterPick.WholePart, "The whole mesh it belongs to");
            if (m_PickHow == FacePainterPick.FlatFace || m_PickHow == FacePainterPick.SmoothArea)
            {
                GUILayout.Space(6);
                EditorGUI.BeginChangeCheck();
                if (m_PickHow == FacePainterPick.FlatFace) m_FlatAngle = GUILayout.HorizontalSlider(m_FlatAngle, 0.5f, 45f, GUILayout.Width(70), GUILayout.Height(22));
                else m_SmoothAngle = GUILayout.HorizontalSlider(m_SmoothAngle, 5f, 90f, GUILayout.Width(70), GUILayout.Height(22));
                if (EditorGUI.EndChangeCheck()) { m_HoverGroup = null; m_HoverFace = new Vector2Int(-1, -1); }
                GUILayout.Label(Mathf.RoundToInt(m_PickHow == FacePainterPick.FlatFace ? m_FlatAngle : m_SmoothAngle) + "°", m_Small, GUILayout.Width(28), GUILayout.Height(22));
            }
            GUILayout.EndHorizontal(); GUILayout.EndArea();

            var view = new Rect(r.x + 8, bar.yMax + 6, r.width - 16, r.height - (bar.yMax - r.y) - 40);
            var model = Model();
            if (m_View == null) m_View = new FacePainterView();
            var e = Event.current;
            // dropping a picture onto a face paints it
            if ((e.type == EventType.DragUpdated || e.type == EventType.DragPerform) && view.Contains(e.mousePosition))
            {
                var t = DragAndDrop.objectReferences.OfType<Texture2D>().FirstOrDefault();
                if (t && model != null)
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (e.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag(); AddPicture(t); m_Picture = t;
                        if (model.Hit(m_View.RayAt(view, e.mousePosition), out int dp, out int dt)) { var g = Group(dp, dt); var piece = NewPiece(dp, g); piece.picture = t; FitPiece(piece, 0.7f, false); }
                        Changed(true);
                    }
                    e.Use();
                }
            }
            if (model != null)
            {
                // hovering: which faces a click would pick
                if (e.type == EventType.MouseMove || (e.type == EventType.Repaint && m_HoverGroup == null))
                {
                    if (view.Contains(e.mousePosition) && model.Hit(m_View.RayAt(view, e.mousePosition), out int hp, out int ht))
                    {
                        if (m_HoverFace != new Vector2Int(hp, ht) || m_HoverGroup == null) { m_HoverFace = new Vector2Int(hp, ht); m_HoverGroup = Group(hp, ht); m_HoverMesh = FacePainterView.FacesMesh(model, m_HoverGroup.Select(f => (new Vector2Int(hp, f), Color.white)), m_HoverMesh); }
                    }
                    else if (m_HoverFace.x >= 0 || m_HoverGroup == null) { m_HoverFace = new Vector2Int(-1, -1); m_HoverGroup = new List<int>(); if (m_HoverMesh) m_HoverMesh.Clear(); }
                }
                if (e.type == EventType.KeyDown && m_Pick.Count > 0)
                {
                    if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { PaintPick(PickFrame()); e.Use(); }
                    else if (e.keyCode == KeyCode.Escape) { m_Pick.Clear(); m_OverlayDirty = true; e.Use(); Repaint(); }
                }
                var did = m_View.Mouse(view);
                if (did == FacePainterView.Did.Moved) { m_HoverGroup = null; Repaint(); }
                if (did == FacePainterView.Did.Clicked) Click(view, e.mousePosition, e.shift, e.control || e.command, m_View.Clicks >= 2);
                if (e.type == EventType.Repaint)
                {
                    if (m_OverlayDirty) Overlay();
                    bool inside = view.Contains(e.mousePosition) && m_HoverFace.x >= 0;
                    var hc = e.control || e.command ? new Color(1f, 0.3f, 0.3f, 0.45f) : e.shift ? new Color(0.35f, 1f, 0.45f, 0.4f) : new Color(1f, 1f, 1f, 0.28f);
                    var img = m_View.Render(view, model, m_Set, m_PreviewNewUVs && m_Look != FacePainterView.Look.Original ? m_PreviewMeshes : null, PreviewMaterial, m_Look, m_Overlay, inside ? m_HoverMesh : null, hc);
                    if (img) GUI.DrawTexture(view, img, ScaleMode.StretchToFill, false);
                    if (inside) EditorGUIUtility.AddCursorRect(view, MouseCursor.Link);
                }
            }
            else GUI.Label(view, "This model has no meshes.", m_Empty);

            // how it looks, and the keys
            var foot = new Rect(r.x + 8, view.yMax + 6, r.width - 16, 24);
            GUILayout.BeginArea(foot); GUILayout.BeginHorizontal();
            if (Pill("Result", m_Look == FacePainterView.Look.Result, "The painting as it will bake")) { m_Look = FacePainterView.Look.Result; m_OverlayDirty = true; }
            if (Pill("Original", m_Look == FacePainterView.Look.Original, "The model with its own materials")) { m_Look = FacePainterView.Look.Original; m_OverlayDirty = true; }
            if (Pill("Pieces", m_Look == FacePainterView.Look.Pieces, "Each piece in its own colour")) { m_Look = FacePainterView.Look.Pieces; m_OverlayDirty = true; }
            if (GUILayout.Button(new GUIContent("Reset view", "Back to the starting angle"), m_Pill, GUILayout.Width(80))) m_View.Reset();
            using (new EditorGUI.DisabledScope(Selected == null)) if (GUILayout.Button(new GUIContent("Look at piece", "Turns the view to face the chosen piece"), m_Pill, GUILayout.Width(92))) LookAtPiece();
            GUILayout.Space(8);
            if (m_Pick.Count > 0)
            {
                GUILayout.Label(m_Pick.Count + (m_Pick.Count == 1 ? " face picked" : " faces picked"), m_Small, GUILayout.Height(22));
                var pic = m_Picture ? m_Picture : m_Set.pictures.FirstOrDefault();
                if (AccentButton("Paint them", "Makes a new piece of these faces with " + (pic ? pic.name : "a picture") + " over them, where they sit on the picture on the right (Enter, or double-click a face, or drag them on the picture)", GUILayout.Width(90), GUILayout.Height(22))) PaintPick(PickFrame());
                if (GUILayout.Button(new GUIContent("Clear", "Forget the picked faces (Esc, or click empty space)"), m_Pill, GUILayout.Width(52))) { m_Pick.Clear(); m_OverlayDirty = true; }
                GUILayout.Label("Shift+click: pick more · Ctrl+click: drop some", new GUIStyle(m_Hint) { wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft }, GUILayout.Height(22));
            }
            else GUILayout.Label(Selected != null ? "Click: look at a face (nothing changes) · Shift+click: add to " + Selected.name + " · Ctrl+click: take away · click empty space: unselect" : "Click a face to pick it, then Paint (or double-click) · drag: turn · wheel: zoom · middle-drag: move", new GUIStyle(m_Hint) { wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft }, GUILayout.Height(22));
            GUILayout.EndHorizontal(); GUILayout.EndArea();
        }

        void PickPill(string text, FacePainterPick how, string tip)
        {
            if (Pill(text, m_PickHow == how, tip)) { m_PickHow = how; m_HoverGroup = null; m_HoverFace = new Vector2Int(-1, -1); }
        }

        List<int> Group(int part, int tri)
        {
            float a = m_PickHow == FacePainterPick.FlatFace ? m_FlatAngle : m_SmoothAngle;
            return Model().Grow(part, tri, m_PickHow, a);
        }

        /// <summary>Clicking only looks and picks: a free face becomes a "pick" (outlined, nothing painted yet) until you
        /// press Paint (or Enter, or double-click). A face of a piece selects that piece. Empty space unselects.</summary>
        void Click(Rect view, Vector2 mouse, bool add, bool takeAway, bool twice)
        {
            var model = Model(); if (model == null) return;
            if (!model.Hit(m_View.RayAt(view, mouse), out int part, out int tri))
            {
                if (!add && !takeAway) { m_Selected = -1; m_Pick.Clear(); m_OverlayDirty = true; }
                Repaint(); return;
            }
            var group = Group(part, tri).Select(f => new Vector2Int(part, f)).ToList(); var sel = Selected; var owner = m_Set.PieceOf(part, tri);
            if (takeAway)
            {
                if (m_Pick.Count > 0) { var gone = new HashSet<Vector2Int>(group); m_Pick.RemoveAll(gone.Contains); }
                else if (sel != null) { Undo.RecordObject(m_Set, "Face Painter: take faces away"); foreach (var f in group) sel.Remove(f.x, f.y); if (sel.faces.Count == 0) DeletePiece(m_Selected); Changed(true); }
            }
            else if (add && sel != null && m_Pick.Count == 0)
            {
                Undo.RecordObject(m_Set, "Face Painter: add faces"); foreach (var f in group) { Release(f.x, f.y, sel); sel.Add(f.x, f.y); } Changed(true);
            }
            else if (add) { m_Selected = -1; var have = new HashSet<Vector2Int>(m_Pick); foreach (var f in group) if (have.Add(f)) m_Pick.Add(f); }
            else if (owner != null) { m_Pick.Clear(); m_Selected = m_Set.pieces.IndexOf(owner); }
            else { m_Selected = -1; m_Pick.Clear(); m_Pick.AddRange(group); if (twice) PaintPick(PickFrame()); }
            m_OverlayDirty = true; m_HoverGroup = null; Repaint();
        }

        /// <summary>Turns the picked faces into a new piece, with the current picture over them.</summary>
        void PaintPick(FacePainterFrame frame = null)
        {
            if (m_Pick.Count == 0) return;
            Undo.RecordObject(m_Set, "Face Painter: new piece");
            var piece = new FacePainterPiece { name = NextPieceName(), picture = m_Picture ? m_Picture : m_Set.pictures.FirstOrDefault() };
            foreach (var f in m_Pick) Release(f.x, f.y, null);
            foreach (var f in m_Pick) piece.Add(f.x, f.y);
            m_Set.pieces.Add(piece); m_Selected = m_Set.pieces.Count - 1; m_Pick.Clear(); m_PickFrame = null; m_PickFor = -1;
            if (frame != null) piece.frame = frame; else FitPiece(piece, 0.7f, false);
            Changed(true);
        }

        /// <summary>Where the picked faces sit on the picture until they are painted (fitted again when the pick changes).</summary>
        FacePainterFrame PickFrame()
        {
            if (m_Pick.Count == 0) return null;
            int key = m_Pick.Count; unchecked { foreach (var f in m_Pick) key = key * 31 + f.x * 100003 + f.y; }
            if (m_PickFrame == null || key != m_PickFor)
            {
                var model = Model(); if (model == null) return null;
                var pic = m_Picture ? m_Picture : m_Set.pictures.FirstOrDefault(); float aspect = pic && pic.height > 0 ? pic.width / (float)pic.height : 1f;
                m_PickFrame = FacePainterBake.FitFrame(model.LayFlat(m_Pick, FacePainterLayout.Flat), aspect, 0.7f, false); m_PickFor = key;
            }
            return m_PickFrame;
        }

        string NextPieceName()
        {
            int n = 1; while (m_Set.pieces.Any(p => p.name == "Piece " + n)) n++; return "Piece " + n;
        }

        /// <summary>Takes a face away from every piece but <paramref name="keep"/> (a face belongs to one piece).</summary>
        void Release(int part, int tri, FacePainterPiece keep)
        {
            for (int i = m_Set.pieces.Count - 1; i >= 0; i--) { var p = m_Set.pieces[i]; if (p == keep || !p.Has(part, tri)) continue; p.Remove(part, tri); if (p.faces.Count == 0) DeletePiece(i); }
        }

        FacePainterPiece NewPiece(int part, List<int> group)
        {
            var piece = new FacePainterPiece { name = NextPieceName(), picture = m_Picture ? m_Picture : m_Set.pictures.FirstOrDefault() };
            foreach (int f in group) Release(part, f, null);
            foreach (int f in group) piece.Add(part, f);
            m_Set.pieces.Add(piece); m_Selected = m_Set.pieces.Count - 1; return piece;
        }

        void DeletePiece(int i)
        {
            if (i < 0 || i >= m_Set.pieces.Count) return; m_Set.pieces.RemoveAt(i);
            if (m_Selected == i) m_Selected = -1; else if (m_Selected > i) m_Selected--;
            Changed(true);
        }

        /// <summary>Puts a piece in the middle of its picture, in its real shape (fit: whole piece inside the picture;
        /// cover: the picture fills the piece).</summary>
        void FitPiece(FacePainterPiece piece, float fill, bool cover)
        {
            var model = Model(); if (model == null || piece == null) return; var flat = model.LayFlat(piece.faces, piece.layout);
            var img = piece.picture; float aspect = img && img.height > 0 ? img.width / (float)img.height : 1f;
            var keep = piece.frame; var f = FacePainterBake.FitFrame(flat, aspect, fill, cover); f.turn = 0; f.flip = keep.flip; piece.frame = f;
        }

        void LookAtPiece()
        {
            var p = Selected; var model = Model(); if (p == null || model == null) return; var n = Vector3.zero;
            foreach (var f in p.faces) if (f.x < model.parts.Count && f.y < model.parts[f.x].Count) n += model.parts[f.x].faceN[f.y] * model.parts[f.x].area[f.y];
            n = FacePainterModel.Unit(n, Vector3.zero); if (n != Vector3.zero) m_View.LookAt(n); Repaint();
        }
    }
}
