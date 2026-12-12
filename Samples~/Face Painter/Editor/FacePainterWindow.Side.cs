using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HienaDev.DevTools
{
    public partial class FacePainterWindow
    {
        const int PicturePickerId = 913377;
        static readonly int[] Sizes = { 0, 256, 512, 1024, 2048, 4096 };
        static readonly string[] SizeNames = { "Same as the original", "256", "512", "1024", "2048", "4096" };

        // ================================================================ left: model, pictures, pieces, random, bake

        void SideColumn(Rect r)
        {
            EditorGUI.DrawRect(r, Panel);
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 8, r.width - 14, r.height - 12));
            m_SideScroll = GUILayout.BeginScrollView(m_SideScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            float w = r.width - 30;
            ModelSection(w); GUILayout.Space(12);
            PicturesSection(w); GUILayout.Space(12);
            PiecesSection(w); GUILayout.Space(12);
            RandomSection(w); GUILayout.Space(12);
            BakeSection(w); GUILayout.Space(16);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void Head(string text, float w) { GUILayout.Label(text, m_Head, GUILayout.Width(w)); }

        // ---- the model
        void ModelSection(float w)
        {
            Head("MODEL", w);
            GUILayout.BeginHorizontal(GUILayout.Width(w));
            var obj = m_Target ? m_Target : m_Set.model;
            var thumb = GUILayoutUtility.GetRect(52, 52, GUILayout.Width(52), GUILayout.Height(52)); EditorGUI.DrawRect(thumb, Ink(0.06f));
            var prev = obj ? AssetPreview.GetAssetPreview(obj.scene.IsValid() && PrefabUtility.GetCorrespondingObjectFromSource(obj) ? PrefabUtility.GetCorrespondingObjectFromSource(obj) : obj) : null;
            if (prev) GUI.DrawTexture(thumb, prev, ScaleMode.ScaleToFit); else if (AssetPreview.IsLoadingAssetPreviews()) Repaint();
            GUILayout.BeginVertical();
            GUILayout.Label(obj ? obj.name : "(the model isn't open)", m_Name, GUILayout.Width(w - 60));
            var model = Model();
            GUILayout.Label(model == null ? "" : m_Set.parts.Count + (m_Set.parts.Count == 1 ? " mesh, " : " meshes, ") + model.Triangles.ToString("N0") + " triangles", m_Hint, GUILayout.Width(w - 60));
            bool nu = NewUVs();
            GUILayout.Label(model == null ? "" : nu ? (m_Set.bake.uvs == FacePainterUVs.MakeNew ? "Bake makes new UVs" : "Bake makes new UVs: " + WhyNewUVs()) : "Bake paints over its own texture", new GUIStyle(m_Hint) { normal = { textColor = nu ? Accent : Ink(0.5f) } }, GUILayout.Width(w - 60));
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
            EditorGUI.BeginChangeCheck();
            var got = EditorGUILayout.ObjectField(GUIContent.none, m_Target, typeof(GameObject), true, GUILayout.Width(w)) as GameObject;
            if (EditorGUI.EndChangeCheck() && got != m_Target && got) { var g = got; EditorApplication.delayCall += () => SetTarget(g, true); }
            GUILayout.BeginHorizontal(GUILayout.Width(w));
            var sel = Selection.activeObject as GameObject;
            using (new EditorGUI.DisabledScope(!sel || !HasMeshes(sel) || sel == m_Target))
                if (GUILayout.Button(new GUIContent("Paint the selected", "Starts painting the object selected in the scene or Project window (opens its painting if it has one)"))) EditorApplication.delayCall += () => UseSelection(false);
            using (new EditorGUI.DisabledScope(!obj)) if (GUILayout.Button(new GUIContent("Show it", "Selects it in the scene or Project window"), GUILayout.Width(64))) { Selection.activeObject = obj; EditorGUIUtility.PingObject(obj); }
            GUILayout.EndHorizontal();
        }

        // ---- the pictures
        void PicturesSection(float w)
        {
            Head("PICTURES" + (m_Set.pictures.Count > 0 ? "  (" + m_Set.pictures.Count + ")" : ""), w);
            var area = GUILayoutUtility.GetRect(w, 10, GUILayout.Width(w), GUILayout.Height(0)); float top = area.y;
            const float tile = 58, gap = 6; int per = Mathf.Max(1, Mathf.FloorToInt((w + gap) / (tile + gap))); int n = m_Set.pictures.Count + 1; int rows = Mathf.CeilToInt(n / (float)per);
            var grid = GUILayoutUtility.GetRect(w, rows * (tile + gap), GUILayout.Width(w));
            var e = Event.current;
            for (int i = 0; i < n; i++)
            {
                var cell = new Rect(grid.x + (i % per) * (tile + gap), grid.y + (i / per) * (tile + gap), tile, tile);
                if (i == m_Set.pictures.Count)
                {
                    EditorGUI.DrawRect(cell, new Color(Accent.r, Accent.g, Accent.b, cell.Contains(e.mousePosition) ? 0.32f : 0.16f));
                    GUI.Label(cell, new GUIContent("+\nAdd", "Add a picture (or drop pictures here)"), new GUIStyle(m_Title) { alignment = TextAnchor.MiddleCenter, fontSize = 11 });
                    if (e.type == EventType.MouseDown && e.button == 0 && cell.Contains(e.mousePosition)) { EditorGUIUtility.ShowObjectPicker<Texture2D>(null, false, "", PicturePickerId); e.Use(); }
                    continue;
                }
                var t = m_Set.pictures[i]; bool on = t == m_Picture;
                EditorGUI.DrawRect(cell, on ? Accent : Ink(0.07f));
                var inner = new Rect(cell.x + 2, cell.y + 2, cell.width - 4, cell.height - 4); EditorGUI.DrawRect(inner, new Color(0, 0, 0, 0.35f));
                if (t) GUI.DrawTexture(inner, t, ScaleMode.ScaleToFit); else GUI.Label(inner, "missing", new GUIStyle(m_Hint) { alignment = TextAnchor.MiddleCenter });
                int uses = t ? m_Set.pieces.Count(p => p.picture == t) : 0;
                if (uses > 0) { var b = new Rect(cell.xMax - 20, cell.y + 3, 17, 14); EditorGUI.DrawRect(b, new Color(0, 0, 0, 0.7f)); GUI.Label(b, uses.ToString(), new GUIStyle(m_Small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } }); }
                GUI.Label(cell, new GUIContent("", t ? t.name + " (" + t.width + " x " + t.height + ")\n" + uses + (uses == 1 ? " piece uses it" : " pieces use it") + "\nClick: use it" + (Selected != null ? " on " + Selected.name : "") + ". Right-click: more" : ""));
                if (e.type == EventType.MouseDown && cell.Contains(e.mousePosition))
                {
                    if (e.button == 0) { m_Picture = t; var s = Selected; if (s != null && t && s.picture != t) { Undo.RecordObject(m_Set, "Face Painter: picture"); s.picture = t; Changed(); } e.Use(); }
                    else if (e.button == 1)
                    {
                        var menu = new GenericMenu(); var tt = t;
                        menu.AddItem(new GUIContent("Use it on every piece without a picture"), false, () => { Undo.RecordObject(m_Set, "Face Painter: picture"); foreach (var p in m_Set.pieces) if (!p.picture) p.picture = tt; Changed(); });
                        menu.AddItem(new GUIContent("Show in Project"), false, () => EditorGUIUtility.PingObject(tt));
                        menu.AddSeparator("");
                        menu.AddItem(new GUIContent("Remove from the list"), false, () => { Undo.RecordObject(m_Set, "Face Painter: remove picture"); m_Set.pictures.Remove(tt); foreach (var p in m_Set.pieces) if (p.picture == tt) p.picture = null; m_Set.spots.RemoveAll(sp => sp.picture == tt); if (m_Picture == tt) m_Picture = null; Changed(); });
                        menu.ShowAsContext(); e.Use();
                    }
                }
            }
            if (e.type == EventType.ExecuteCommand && EditorGUIUtility.GetObjectPickerControlID() == PicturePickerId && e.commandName == "ObjectSelectorClosed")
            {
                if (EditorGUIUtility.GetObjectPickerObject() is Texture2D got) { Undo.RecordObject(m_Set, "Face Painter: add picture"); AddPicture(got); m_Picture = got; var s = Selected; if (s != null && !s.picture) { s.picture = got; } Changed(); }
                e.Use();
            }
            var drop = new Rect(grid.x, top - 16, w, grid.yMax - top + 16);
            if ((e.type == EventType.DragUpdated || e.type == EventType.DragPerform) && drop.Contains(e.mousePosition))
            {
                var ts = DragAndDrop.objectReferences.OfType<Texture2D>().ToList();
                if (ts.Count > 0) { DragAndDrop.visualMode = DragAndDropVisualMode.Copy; if (e.type == EventType.DragPerform) { DragAndDrop.AcceptDrag(); Undo.RecordObject(m_Set, "Face Painter: add pictures"); foreach (var t in ts) AddPicture(t); if (!m_Picture) m_Picture = ts[0]; Changed(); } e.Use(); }
            }
            if (m_Set.pictures.Count == 0) GUILayout.Label("Add the pictures you want to paint with: drop them here, or press +.", m_Hint, GUILayout.Width(w));
            else GUILayout.Label(Selected != null ? "Click a picture to use it on " + Selected.name + "." : "Click a picture, then click a face of the model.", m_Hint, GUILayout.Width(w));
        }

        void AddPicture(Texture2D t) { if (t && !m_Set.pictures.Contains(t)) m_Set.pictures.Add(t); }

        // ---- the pieces
        void PiecesSection(float w)
        {
            int mine = m_Set.pieces.Count(p => !p.random), rnd = m_Set.pieces.Count - mine;
            Head("PIECES" + (m_Set.pieces.Count > 0 ? "  (" + m_Set.pieces.Count + ")" : ""), w);
            if (m_Set.pieces.Count == 0) { GUILayout.Label("None yet. Click a face of the model to make one.", m_Hint, GUILayout.Width(w)); return; }
            var e = Event.current; int del = -1; int selAtStart = m_Selected; bool showRandom = m_ShowRandomPieces;
            for (int i = 0; i < m_Set.pieces.Count; i++)
            {
                var p = m_Set.pieces[i]; if (p.random && !showRandom && i != selAtStart) continue;
                var row = GUILayoutUtility.GetRect(w, 28, GUILayout.Width(w)); bool on = i == m_Selected;
                EditorGUI.DrawRect(row, on ? PanelHi : row.Contains(e.mousePosition) ? Ink(0.04f) : Color.clear);
                if (on) EditorGUI.DrawRect(new Rect(row.x, row.y, 3, row.height), Accent);
                EditorGUI.DrawRect(new Rect(row.x + 7, row.y + 9, 10, 10), PieceColour(i, 1));
                var th = new Rect(row.x + 22, row.y + 3, 22, 22); EditorGUI.DrawRect(th, Ink(0.06f)); if (p.picture) GUI.DrawTexture(th, p.picture, ScaleMode.ScaleAndCrop);
                GUI.Label(new Rect(th.xMax + 6, row.y + 2, row.width - 130, 14), p.name, new GUIStyle(m_Small) { fontStyle = on ? FontStyle.Bold : FontStyle.Normal });
                GUI.Label(new Rect(th.xMax + 6, row.y + 14, row.width - 130, 12), p.faces.Count + (p.faces.Count == 1 ? " triangle" : " triangles") + (p.picture ? "" : ", no picture"), new GUIStyle(m_Hint) { wordWrap = false });
                var keep = new Rect(row.xMax - 62, row.y + 5, 38, 18);
                bool k = GUI.Toggle(keep, p.locked, new GUIContent("keep", "Kept as it is when shuffling"), EditorStyles.miniButton); if (k != p.locked) { p.locked = k; }
                if (GUI.Button(new Rect(row.xMax - 22, row.y + 5, 20, 18), new GUIContent("×", "Delete this piece (its faces go back to the rest of the model)"), EditorStyles.miniButton)) del = i;
                if (e.type == EventType.MouseDown && e.button == 0 && row.Contains(e.mousePosition) && !keep.Contains(e.mousePosition) && e.mousePosition.x < row.xMax - 24)
                {
                    m_Selected = on ? -1 : i; m_Pick.Clear(); if (!on && p.picture) m_Picture = p.picture; m_OverlayDirty = true;
                    if (e.clickCount == 2) LookAtPiece();
                    e.Use(); Repaint();
                }
            }
            if (del >= 0) { Undo.RecordObject(m_Set, "Face Painter: delete piece"); DeletePiece(del); }
            if (rnd > 0)
            {
                GUILayout.BeginHorizontal(GUILayout.Width(w));
                m_ShowRandomPieces = GUILayout.Toggle(m_ShowRandomPieces, new GUIContent(" Show the " + rnd + " random pieces", "Made by Paint every face randomly"), GUILayout.Width(w - 60));
                if (GUILayout.Button(new GUIContent("Clear", "Deletes the random pieces"), EditorStyles.miniButton, GUILayout.Width(52))) { Undo.RecordObject(m_Set, "Face Painter: clear random"); m_Set.pieces.RemoveAll(p => p.random); m_Selected = -1; Changed(true); }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(2);
            GUILayout.Label("Double-click a piece to look at it.", m_Hint, GUILayout.Width(w));
        }

        // ---- random
        void RandomSection(float w)
        {
            Head("RANDOM", w);
            var rs = m_Set.random; float lw = EditorGUIUtility.labelWidth; EditorGUIUtility.labelWidth = 108;
            rs.pictures = EditorGUILayout.ToggleLeft(new GUIContent("Random pictures", "Each piece takes a picture from the list"), rs.pictures, GUILayout.Width(w));
            rs.spots = EditorGUILayout.ToggleLeft(new GUIContent("Random places", "Each piece sits somewhere else on its picture"), rs.spots, GUILayout.Width(w));
            using (new EditorGUI.DisabledScope(!rs.spots)) rs.useKeptSpots = EditorGUILayout.ToggleLeft(new GUIContent("Use the kept spots", "When a picture has kept spots, a piece takes one of them"), rs.useKeptSpots, GUILayout.Width(w));
            rs.turn = (FacePainterTurn)Popup(new GUIContent("Turn", "How the pieces may be turned"), (int)rs.turn, new[] { "Never", "Quarter turns", "Any way" }, w);
            GUILayout.BeginHorizontal(GUILayout.Width(w)); EditorGUILayout.PrefixLabel(new GUIContent("Size", "How much of its picture a piece takes (in picture heights)")); EditorGUILayout.MinMaxSlider(ref rs.sizeMin, ref rs.sizeMax, 0.05f, 1.5f); GUILayout.EndHorizontal();
            rs.tint = EditorGUILayout.Slider(new GUIContent("Colour change", "0: pictures keep their colours; higher: each piece gets a random tint"), rs.tint, 0, 1, GUILayout.Width(w));
            GUILayout.BeginHorizontal(GUILayout.Width(w));
            rs.seed = EditorGUILayout.IntField(new GUIContent("Seed", "The same seed gives the same result"), rs.seed);
            if (GUILayout.Button(new GUIContent("⚄", "A new seed"), EditorStyles.miniButton, GUILayout.Width(26))) rs.seed = UnityEngine.Random.Range(1, 99999);
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
            GUILayout.BeginHorizontal(GUILayout.Width(w));
            using (new EditorGUI.DisabledScope(m_Set.pieces.Count == 0))
                if (GUILayout.Button(new GUIContent("Shuffle", "New random pictures and places for every piece that isn't kept"), GUILayout.Height(24))) { Undo.RecordObject(m_Set, "Face Painter: shuffle"); rs.seed++; Shuffle(new System.Random(rs.seed)); Changed(); }
            using (new EditorGUI.DisabledScope(m_Set.pictures.Count == 0))
                if (GUILayout.Button(new GUIContent("Paint every face", "Splits the faces no piece of yours has into flat faces and gives each a random picture and place"), GUILayout.Height(24))) { Undo.RecordObject(m_Set, "Face Painter: paint every face"); PaintEveryFace(); }
            GUILayout.EndHorizontal();
            rs.angle = EditorGUILayout.Slider(new GUIContent("Face bend", "Paint every face: how far a face may bend and still be one piece (degrees)"), rs.angle, 1, 60, GUILayout.Width(w));
            GUILayout.Space(4);
            GUILayout.BeginHorizontal(GUILayout.Width(w));
            rs.variations = Mathf.Clamp(EditorGUILayout.IntField(new GUIContent("Variations", "How many random textures Bake variations makes"), rs.variations), 1, 50);
            GUILayout.EndHorizontal();
            using (new EditorGUI.DisabledScope(m_Set.pieces.Count == 0))
                if (GUILayout.Button(new GUIContent("Bake " + rs.variations + " random variations", "Bakes the texture, then that many shuffled versions of it (same UVs, so any of them fits the model), each with its own material"), GUILayout.Width(w), GUILayout.Height(24))) EditorApplication.delayCall += () => BakeNow(true);
            EditorGUIUtility.labelWidth = lw;
        }

        // ---- bake
        void BakeSection(float w)
        {
            Head("BAKE", w);
            var b = m_Set.bake; float lw = EditorGUIUtility.labelWidth; EditorGUIUtility.labelWidth = 108;
            int si = System.Array.IndexOf(Sizes, b.size); if (si < 0) si = 0;
            si = Popup(new GUIContent("Texture size", "Width and height of the baked texture. Same as the original: as big as the model's own texture (" + FacePainterBake.SizeOf(m_Set) + ")"), si, SizeNames, w); b.size = Sizes[si];
            var uvs = (FacePainterUVs)Popup(new GUIContent("UVs", "Auto: paints on top of the model's own texture, on its own UVs (new ones only if it has none). Make new ones: every piece gets its own room on a new texture (and the model a new mesh); use it when a painted face has almost no room on the model's UVs"), (int)b.uvs, new[] { "Auto", "Keep the model's", "Make new ones" }, w);
            if (uvs != b.uvs) { b.uvs = uvs; Changed(true); }
            if (!NewUVs()) { var small = m_Set.pieces.FirstOrDefault(p => Model().TooSmallOnUVs(p.faces, FacePainterBake.SizeOf(m_Set))); if (small != null) GUILayout.Label(small.name + " has almost no room on the model's UVs, so it will look like one colour. Pick Make new ones to give it room.", new GUIStyle(m_Hint) { normal = { textColor = Accent } }, GUILayout.Width(w)); else if (!m_UVsOk) GUILayout.Label("Note: " + m_WhyUVs + ", so painting there shows in each place that uses it.", m_Hint, GUILayout.Width(w)); }
            b.rest = (FacePainterRest)Popup(new GUIContent("Rest of model", "Faces that aren't in a piece: as they look now (their own texture), or one colour"), (int)b.rest, new[] { "As it is now", "One colour" }, w);
            if (b.rest == FacePainterRest.OneColour) b.restColour = EditorGUILayout.ColorField(new GUIContent("Colour"), b.restColour, GUILayout.Width(w));
            b.outside = (FacePainterOutside)Popup(new GUIContent("Past the picture", "When a piece reaches past the edge of its picture: repeat the picture, mirror it, or stretch its edge pixels"), (int)b.outside, new[] { "Repeat", "Mirror", "Stretch the edge" }, w);
            b.padding = EditorGUILayout.IntSlider(new GUIContent("Edge padding", "Pixels of colour spread past each face, so no seams show from far away"), b.padding, 1, 16, GUILayout.Width(w));
            b.pixelLook = EditorGUILayout.ToggleLeft(new GUIContent("Crisp pixels (pixel art)", "No smoothing between pixels"), b.pixelLook, GUILayout.Width(w));
            b.putOnObject = EditorGUILayout.ToggleLeft(new GUIContent("Put it on the model", "Off (default): Bake only makes new files (texture, material, mesh), nothing in the scene or your materials changes. On: the model then uses the new material (and mesh); Ctrl+Z undoes it. A model from the Project window gets a new prefab instead"), b.putOnObject, GUILayout.Width(w));
            EditorGUIUtility.labelWidth = lw;
            GUILayout.Space(4);
            if (AccentButton("Bake texture", "Makes the texture (and new UVs when needed) and a material", GUILayout.Width(w), GUILayout.Height(28))) EditorApplication.delayCall += () => BakeNow(false);
            if (m_Set.bakedTexture)
            {
                GUILayout.BeginHorizontal(GUILayout.Width(w));
                GUILayout.Label("Last bake:", m_Hint, GUILayout.Width(56));
                if (GUILayout.Button(new GUIContent("texture", "Show it in the Project window"), EditorStyles.miniButton)) EditorGUIUtility.PingObject(m_Set.bakedTexture);
                var bm = m_Set.bakedMaterial ? m_Set.bakedMaterial : m_Set.bakedTo.FirstOrDefault(x => x);
                if (bm && GUILayout.Button(new GUIContent("material", "Show it in the Project window"), EditorStyles.miniButton)) EditorGUIUtility.PingObject(bm);
                if (m_Set.bakedMeshes.Count > 0 && m_Set.bakedMeshes[0] && GUILayout.Button(new GUIContent("mesh", "Show it in the Project window"), EditorStyles.miniButton)) EditorGUIUtility.PingObject(m_Set.bakedMeshes[0]);
                GUILayout.EndHorizontal();
            }
        }
    }
}
