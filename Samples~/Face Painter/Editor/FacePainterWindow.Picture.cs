using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HienaDev.DevTools
{
    public partial class FacePainterWindow
    {
        [SerializeField] float m_PicZoom = 1f; [SerializeField] Vector2 m_PicPan;
        enum Grab { None, Move, Corner, EdgeX, EdgeY, Turn, Pan, Point }
        Grab m_Grab; Vector2 m_GrabUV; FacePainterFrame m_GrabFrame; Texture2D m_PicFor; Vector2Int m_GrabPoint;
        [SerializeField] bool m_EditPoints;                 // the picture's handles move single points, not the whole piece
        readonly FacePainterPiece m_Draft = new FacePainterPiece { name = "Picked faces" };

        // ================================================================ right: the picture, with the piece placed on it

        void PicturePanel(Rect r)
        {
            EditorGUI.DrawRect(r, Panel);
            var piece = Selected; bool draft = false;
            if (piece == null && m_Pick.Count > 0 && PickFrame() != null)
            {
                // picked faces, not painted yet: shown where they would go; dragging them paints them
                draft = true; piece = m_Draft; piece.faces = m_Pick; piece.Touched(); piece.frame = m_PickFrame; piece.pins.Clear();
                piece.picture = m_Picture ? m_Picture : m_Set.pictures.FirstOrDefault();
            }
            var tex = piece != null ? piece.picture : m_Picture;
            if (tex != m_PicFor) { m_PicFor = tex; m_PicZoom = 1; m_PicPan = Vector2.zero; }
            float fieldsH = piece != null && !draft ? 262 : 70;
            // header
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 8, r.width - 20, 24)); GUILayout.BeginHorizontal();
            if (draft) GUILayout.Label("PICKED FACES · NOT PAINTED YET", m_Head, GUILayout.Height(20));
            else if (piece != null)
            {
                EditorGUI.DrawRect(GUILayoutUtility.GetRect(10, 10, GUILayout.Width(10), GUILayout.Height(10)), PieceColour(m_Selected, 1));
                piece.name = EditorGUILayout.TextField(piece.name, new GUIStyle(EditorStyles.textField) { fontStyle = FontStyle.Bold }, GUILayout.Width(150));
                GUILayout.Label("on " + (tex ? tex.name : "no picture"), m_Hint, GUILayout.Height(20));
            }
            else GUILayout.Label(tex ? "PICTURE: " + tex.name.ToUpperInvariant() : "PICTURE", m_Head, GUILayout.Height(20));
            GUILayout.FlexibleSpace();
            if (piece != null && tex)
            {
                if (Pill("Whole", !m_EditPoints, "Drag to move the whole piece; the handles scale and turn it")) m_EditPoints = false;
                if (Pill("Points", m_EditPoints, "Drag single points of the faces to bend the picture exactly where you want it (double-click a point: back to where it was). Dragging between points still moves the whole piece")) m_EditPoints = true;
                if (!draft && piece.pins.Count > 0 && GUILayout.Button(new GUIContent("Reset points", "Puts every point you moved back"), EditorStyles.miniButton, GUILayout.Width(80))) { Undo.RecordObject(m_Set, "Face Painter: reset points"); piece.pins.Clear(); Changed(); }
                GUILayout.Space(6);
            }
            if (tex && GUILayout.Button(new GUIContent("Fit view", "Shows the whole picture"), EditorStyles.miniButton, GUILayout.Width(56))) { m_PicZoom = 1; m_PicPan = Vector2.zero; }
            GUILayout.EndHorizontal(); GUILayout.EndArea();

            var area = new Rect(r.x + 10, r.y + 36, r.width - 20, r.height - 36 - fieldsH);
            EditorGUI.DrawRect(area, new Color(0.06f, 0.065f, 0.08f));
            if (!tex)
            {
                GUI.Label(area, piece != null ? "This piece has no picture yet.\nClick one in the PICTURES list." : m_Set.pictures.Count == 0 ? "Add pictures on the left,\nthen click a face of the model." : "Click a face of the model to paint it\nwith this picture.", m_Empty);
            }
            else PictureArea(area, tex, piece, draft);

            var fields = new Rect(r.x + 10, area.yMax + 8, r.width - 20, fieldsH - 12);
            GUILayout.BeginArea(fields);
            if (draft) { GUILayout.Label("Drag them on the picture to place and paint them, or press Paint them (Enter) under the model. Click empty space on the model to forget them.", m_Hint, GUILayout.Width(fields.width)); }
            else if (piece != null) PieceFields(piece, tex, fields.width); else SpotsRow(tex, null, fields.width);
            GUILayout.EndArea();
        }

        void PictureArea(Rect area, Texture2D tex, FacePainterPiece piece, bool draft)
        {
            var e = Event.current; float aspect = tex.height > 0 ? tex.width / (float)tex.height : 1f;
            GUI.BeginClip(area);
            var local = new Rect(0, 0, area.width, area.height);
            // the picture, fitted, then zoomed and moved
            float fw = local.width - 24, fh = local.height - 24; float w = Mathf.Min(fw, fh * aspect), h = w / aspect;
            w *= m_PicZoom; h *= m_PicZoom;
            var img = new Rect(local.center.x - w / 2 + m_PicPan.x, local.center.y - h / 2 + m_PicPan.y, w, h);
            Vector2 S(Vector2 uv) => new Vector2(img.x + uv.x * img.width, img.yMax - uv.y * img.height);
            Vector2 U(Vector2 s) => new Vector2((s.x - img.x) / img.width, (img.yMax - s.y) / img.height);
            Vector2 H(Vector2 uv) => new Vector2(uv.x * aspect, uv.y);
            if (e.type == EventType.Repaint)
            {
                // (what repeats past the edges, faintly, when pieces reach past it)
                if (m_Set.bake.outside == FacePainterOutside.Repeat)
                    for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) if (x != 0 || y != 0) GUI.DrawTexture(new Rect(img.x + x * img.width, img.y + y * img.height, img.width, img.height), tex, ScaleMode.StretchToFill, true, 0, new Color(1, 1, 1, 0.18f), 0, 0);
                GUI.DrawTexture(img, tex, ScaleMode.StretchToFill);
                Handles.color = new Color(1, 1, 1, 0.25f); Handles.DrawAAPolyLine(1.5f, new Vector3[] { new Vector2(img.x, img.y), new Vector2(img.xMax, img.y), new Vector2(img.xMax, img.yMax), new Vector2(img.x, img.yMax), new Vector2(img.x, img.y) });
            }
            Vector2[] Corners(FacePainterFrame f) => new[] { S(FacePainterBake.FrameUV(f, new Vector2(-0.5f, -0.5f), aspect)), S(FacePainterBake.FrameUV(f, new Vector2(0.5f, -0.5f), aspect)), S(FacePainterBake.FrameUV(f, new Vector2(0.5f, 0.5f), aspect)), S(FacePainterBake.FrameUV(f, new Vector2(-0.5f, 0.5f), aspect)) };
            void Outline(Vector2[] c, Color col, float width) { Handles.color = col; Handles.DrawAAPolyLine(width, c[0], c[1], c[2], c[3], c[0]); }

            // kept spots and the other pieces on this picture
            if (e.type == EventType.Repaint)
            {
                foreach (var sp in m_Set.spots.Where(s => s.picture == tex)) { var c = Corners(sp.frame); Outline(c, new Color(0.45f, 0.8f, 1f, 0.7f), 2f); GUI.Label(new Rect(c[3].x + 3, c[3].y + 1, 120, 14), sp.name, new GUIStyle(m_Small) { normal = { textColor = new Color(0.55f, 0.85f, 1f) } }); }
                for (int i = 0; i < m_Set.pieces.Count; i++) { var p = m_Set.pieces[i]; if (p == piece || p.picture != tex) continue; Outline(Corners(p.frame), PieceColour(i, 0.45f), 1.5f); }
            }
            if (piece == null)
            {
                PictureViewMouse(local, img, e);
                GUI.EndClip(); return;
            }

            var model = Model(); var flat = model.LayFlat(piece.faces, piece.layout); var fr = piece.frame;
            var uvs = FacePainterBake.PieceUVs(piece, model, flat, aspect);
            bool Near(Vector2 a, float d) => (e.mousePosition - a).sqrMagnitude <= d * d;
            // every point of the piece, once (corners in the same place are one point)
            Dictionary<Vector2Int, Vector2> points = null;
            if (m_EditPoints && flat.corners.Count <= 3000)
            {
                points = new Dictionary<Vector2Int, Vector2>();
                foreach (var kv in uvs) { var part = model.parts[kv.Key.x]; for (int i = 0; i < 3; i++) points[new Vector2Int(kv.Key.x, part.Point(kv.Key.y, i))] = S(kv.Value[i]); }
            }
            var corners = Corners(fr); var mid = S(fr.centre);
            var topMid = (corners[2] + corners[3]) * 0.5f; var dir = (topMid - mid).normalized; if (dir.sqrMagnitude < 0.5f) dir = Vector2.down; var turnAt = topMid + dir * 22f;
            var edges = new[] { (corners[1] + corners[2]) * 0.5f, (corners[3] + corners[0]) * 0.5f, (corners[2] + corners[3]) * 0.5f, (corners[0] + corners[1]) * 0.5f }; // right, left (x), top, bottom (y)

            if (e.type == EventType.Repaint)
            {
                // the faces, as they lie on the picture
                if (flat.corners.Count <= 6000)
                {
                    var lines = new List<Vector3>(flat.corners.Count * 6);
                    foreach (var c in uvs.Values) { var a = S(c[0]); var b = S(c[1]); var d = S(c[2]); lines.Add(a); lines.Add(b); lines.Add(b); lines.Add(d); lines.Add(d); lines.Add(a); }
                    Handles.color = draft ? new Color(1f, 0.85f, 0.2f, 0.8f) : new Color(1, 1, 1, 0.55f); Handles.DrawLines(lines.ToArray());
                }
                Outline(corners, draft ? new Color(1f, 0.85f, 0.2f) : Accent, m_EditPoints ? 1.5f : 2.5f);
                Handles.color = Accent; Handles.DrawAAPolyLine(2f, topMid, turnAt);
                float ha = m_EditPoints && points != null ? 0.35f : 1f;   // (with points on, the frame's handles step back)
                foreach (var c in corners) EditorGUI.DrawRect(new Rect(c.x - 5, c.y - 5, 10, 10), new Color(Accent.r, Accent.g, Accent.b, ha));
                foreach (var c in edges) EditorGUI.DrawRect(new Rect(c.x - 4, c.y - 4, 8, 8), new Color(1, 1, 1, 0.9f * ha));
                Handles.color = Accent; Handles.DrawSolidDisc(turnAt, Vector3.forward, 6f);
                if (m_EditPoints && points != null)
                {
                    var pinned = new HashSet<Vector2Int>(piece.pins.Select(p => p.point));
                    foreach (var kv in points)
                    {
                        bool hot = Near(kv.Value, 7) || (m_Grab == Grab.Point && m_GrabPoint == kv.Key);
                        var col = pinned.Contains(kv.Key) ? new Color(0.3f, 0.85f, 1f) : Color.white; float rr = hot ? 6f : 4f;
                        EditorGUI.DrawRect(new Rect(kv.Value.x - rr - 1, kv.Value.y - rr - 1, rr * 2 + 2, rr * 2 + 2), new Color(0, 0, 0, 0.8f));
                        EditorGUI.DrawRect(new Rect(kv.Value.x - rr, kv.Value.y - rr, rr * 2, rr * 2), col);
                    }
                }
                else if (m_EditPoints) GUI.Label(new Rect(6, 6, 300, 16), "Too many points to move one by one", m_Small);
                                GUI.Label(new Rect(mid.x - 40, mid.y - 8, 80, 16), piece.faces.Count > 0 ? "" : "no faces", new GUIStyle(m_Small) { alignment = TextAnchor.MiddleCenter });
            }

            // the mouse: grab a handle, the piece or the view
            int id = GUIUtility.GetControlID("FacePainterPicture".GetHashCode(), FocusType.Passive);
            Vector2 FrameLocal(Vector2 uv) { var d = H(uv) - H(fr.centre); float a = -fr.turn * Mathf.Deg2Rad; return new Vector2(d.x * Mathf.Cos(a) - d.y * Mathf.Sin(a), d.x * Mathf.Sin(a) + d.y * Mathf.Cos(a)); }
            bool InFrame() { var q = FrameLocal(U(e.mousePosition)); return Mathf.Abs(q.x) <= fr.size.x * 0.5f && Mathf.Abs(q.y) <= fr.size.y * 0.5f; }
            if (e.type == EventType.Repaint)
            {
                if (points != null && points.Values.Any(q => Near(q, 8))) EditorGUIUtility.AddCursorRect(local, MouseCursor.MoveArrow);
                else if (Near(turnAt, 9)) EditorGUIUtility.AddCursorRect(local, MouseCursor.RotateArrow);
                else if (corners.Any(c => Near(c, 8))) EditorGUIUtility.AddCursorRect(local, MouseCursor.ScaleArrow);
                else if (edges.Take(2).Any(c => Near(c, 8)) || edges.Skip(2).Any(c => Near(c, 8))) EditorGUIUtility.AddCursorRect(local, MouseCursor.ResizeUpLeft);
                else if (InFrame()) EditorGUIUtility.AddCursorRect(local, MouseCursor.MoveArrow);
            }
            if (e.type == EventType.MouseDown && local.Contains(e.mousePosition))
            {
                m_GrabUV = U(e.mousePosition); m_GrabFrame = fr.Copy(); m_Grab = Grab.None;
                var hitPoint = new Vector2Int(-1, -1); float best = 8 * 8;
                if (points != null) foreach (var kv in points) { float d = (kv.Value - e.mousePosition).sqrMagnitude; if (d <= best) { best = d; hitPoint = kv.Key; } }
                if (e.button == 0 && !e.alt)
                {
                    if (hitPoint.x >= 0 && e.clickCount == 2 && !draft) { Undo.RecordObject(m_Set, "Face Painter: reset point"); piece.pins.RemoveAll(p => p.point == hitPoint); Changed(); e.Use(); GUI.EndClip(); Repaint(); return; }
                    if (hitPoint.x >= 0) { m_Grab = Grab.Point; m_GrabPoint = hitPoint; }
                    else if (Near(turnAt, 9)) m_Grab = Grab.Turn;
                    else if (corners.Any(c => Near(c, 8))) m_Grab = Grab.Corner;
                    else if (edges.Take(2).Any(c => Near(c, 8))) m_Grab = Grab.EdgeX;
                    else if (edges.Skip(2).Any(c => Near(c, 8))) m_Grab = Grab.EdgeY;
                    else if (InFrame()) m_Grab = Grab.Move;
                    else
                    {
                        // a click on another piece's frame chooses that piece; on a kept spot, puts this piece there
                        var uv = m_GrabUV;
                        var spot = m_Set.spots.LastOrDefault(s => s.picture == tex && InsideFrame(s.frame, uv, aspect));
                        int other = -1;
                        for (int i = m_Set.pieces.Count - 1; i >= 0; i--) { var op = m_Set.pieces[i]; if (op != piece && op.picture == tex && InsideFrame(op.frame, uv, aspect)) { other = i; break; } }
                        if (other >= 0) { m_Selected = other; m_OverlayDirty = true; e.Use(); GUI.EndClip(); Repaint(); return; }
                        if (spot != null && e.clickCount == 2) { Undo.RecordObject(m_Set, "Face Painter: use spot"); piece.frame = spot.frame.Copy(); Changed(); e.Use(); GUI.EndClip(); return; }
                        m_Grab = Grab.Pan;
                    }
                }
                else m_Grab = Grab.Pan;
                if (m_Grab != Grab.Pan && m_Grab != Grab.None)
                {
                    // the first drag on picked faces paints them (a piece is made right where they are)
                    if (draft) { PaintPick(fr); piece = Selected; draft = false; if (piece == null) { GUI.EndClip(); return; } }
                    else Undo.RecordObject(m_Set, "Face Painter: place piece");
                }
                GUIUtility.hotControl = id; e.Use();
            }
            else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id)
            {
                var uv = U(e.mousePosition); var g = m_GrabFrame; var c = H(g.centre);
                switch (m_Grab)
                {
                    case Grab.Pan: m_PicPan += e.delta; break;
                    case Grab.Move: fr.centre = g.centre + (uv - m_GrabUV); break;
                    case Grab.Point:
                        {
                            var q = FrameLocal(uv); var at = new Vector2(q.x / Mathf.Max(1e-5f, fr.size.x), q.y / Mathf.Max(1e-5f, fr.size.y)); if (fr.flip) at.x = -at.x;
                            var pin = piece.pins.FirstOrDefault(p => p.point == m_GrabPoint);
                            if (pin == null) piece.pins.Add(pin = new FacePainterPin { point = m_GrabPoint });
                            pin.at = at; break;
                        }
                    case Grab.Corner:
                        if (e.shift) { var q = Rot(H(uv) - c, -g.turn); fr.size = new Vector2(Mathf.Max(0.005f, Mathf.Abs(q.x) * 2), Mathf.Max(0.005f, Mathf.Abs(q.y) * 2)); }
                        else { float k = (H(uv) - c).magnitude / Mathf.Max(1e-5f, (H(m_GrabUV) - c).magnitude); fr.size = Vector2.Max(g.size * k, Vector2.one * 0.005f); }
                        break;
                    case Grab.EdgeX: { var q = Rot(H(uv) - c, -g.turn); fr.size.x = Mathf.Max(0.005f, Mathf.Abs(q.x) * 2); if (!e.shift) { } break; }
                    case Grab.EdgeY: { var q = Rot(H(uv) - c, -g.turn); fr.size.y = Mathf.Max(0.005f, Mathf.Abs(q.y) * 2); break; }
                    case Grab.Turn:
                        {
                            var a0 = H(m_GrabUV) - c; var a1 = H(uv) - c;
                            float t = g.turn + (Mathf.Atan2(a1.y, a1.x) - Mathf.Atan2(a0.y, a0.x)) * Mathf.Rad2Deg;
                            t = Mathf.Repeat(t + 180f, 360f) - 180f; if (e.shift) t = Mathf.Round(t / 15f) * 15f; fr.turn = t; break;
                        }
                }
                if (m_Grab != Grab.Pan) Changed();
                e.Use(); Repaint();
            }
            else if (e.type == EventType.MouseUp && GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; m_Grab = Grab.None; e.Use(); }
            else if (e.type == EventType.ScrollWheel && local.Contains(e.mousePosition)) Zoom(local, e);
            else if (e.type == EventType.MouseMove && points != null && local.Contains(e.mousePosition)) Repaint();
            GUI.EndClip();
        }

        void PictureViewMouse(Rect local, Rect img, Event e)
        {
            int id = GUIUtility.GetControlID("FacePainterPictureView".GetHashCode(), FocusType.Passive);
            if (e.type == EventType.MouseDown && local.Contains(e.mousePosition)) { GUIUtility.hotControl = id; e.Use(); }
            else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id) { m_PicPan += e.delta; e.Use(); Repaint(); }
            else if (e.type == EventType.MouseUp && GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
            else if (e.type == EventType.ScrollWheel && local.Contains(e.mousePosition)) Zoom(local, e);
        }

        void Zoom(Rect local, Event e)
        {
            float old = m_PicZoom; m_PicZoom = Mathf.Clamp(m_PicZoom * (e.delta.y > 0 ? 0.9f : 1.1f), 0.2f, 12f);
            // (zooms towards the mouse)
            var c = local.center + m_PicPan; m_PicPan += (c - e.mousePosition) * (m_PicZoom / old - 1f);
            e.Use(); Repaint();
        }

        static Vector2 Rot(Vector2 v, float deg) { float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a); return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c); }

        static bool InsideFrame(FacePainterFrame f, Vector2 uv, float aspect)
        {
            var d = new Vector2((uv.x - f.centre.x) * aspect, uv.y - f.centre.y); var q = Rot(d, -f.turn);
            return Mathf.Abs(q.x) <= f.size.x * 0.5f && Mathf.Abs(q.y) <= f.size.y * 0.5f;
        }

        // ---- under the picture: exact numbers and quick buttons
        void PieceFields(FacePainterPiece piece, Texture2D tex, float w)
        {
            var fr = piece.frame; float lw = EditorGUIUtility.labelWidth; EditorGUIUtility.labelWidth = 70;
            float aspect = tex && tex.height > 0 ? tex.width / (float)tex.height : 1f;
            GUILayout.BeginHorizontal(); bool was = GUI.changed; GUI.changed = false;
            if (GUILayout.Button(new GUIContent("Fit", "The whole piece inside the picture, as big as it goes, in its real shape"), m_Pill)) { FitPiece(piece, 1f, false); fr = piece.frame; }
            if (GUILayout.Button(new GUIContent("Whole picture", "The piece covers exactly the whole picture (stretched if their shapes differ): good for posters, labels, signs"), m_Pill)) { fr.centre = new Vector2(0.5f, 0.5f); fr.size = new Vector2(aspect, 1); fr.turn = 0; }
            if (GUILayout.Button(new GUIContent("Real shape", "Undoes any stretching: the piece gets its real width for its height"), m_Pill)) { var fl = Model().LayFlat(piece.faces, piece.layout); fr.size.x = fr.size.y * fl.Size.x / fl.Size.y; }
            if (GUILayout.Button(new GUIContent("Turn 90°", "Turns it a quarter"), m_Pill)) fr.turn = Mathf.Repeat(fr.turn + 90f + 180f, 360f) - 180f;
            if (GUILayout.Button(new GUIContent("Middle", "Back to the middle of the picture"), m_Pill)) fr.centre = new Vector2(0.5f, 0.5f);
            GUILayout.EndHorizontal();
            if (Event.current.type == EventType.Used || GUI.changed) GUI.changed = true; else GUI.changed = was;
            GUILayout.Space(4);
            fr.centre = EditorGUILayout.Vector2Field(new GUIContent("Middle", "Where the middle of the piece is on the picture (0..1 across, 0..1 up)"), fr.centre);
            fr.size = EditorGUILayout.Vector2Field(new GUIContent("Size", "How big the piece is, in picture heights (1 = as tall as the picture)"), fr.size); fr.size = Vector2.Max(fr.size, Vector2.one * 0.005f);
            fr.turn = EditorGUILayout.Slider(new GUIContent("Turn", "Degrees. Drag the round handle above the frame (Shift: steps of 15)"), fr.turn, -180, 180);
            GUILayout.BeginHorizontal();
            fr.flip = EditorGUILayout.ToggleLeft(new GUIContent("Mirror", "Flips the picture on this piece"), fr.flip, GUILayout.Width(70));
            piece.locked = EditorGUILayout.ToggleLeft(new GUIContent("Keep when shuffling", "Random > Shuffle leaves this piece as it is"), piece.locked, GUILayout.Width(140));
            GUILayout.EndHorizontal();
            piece.tint = EditorGUILayout.ColorField(new GUIContent("Tint", "Multiplies the picture's colours on this piece"), piece.tint);
            var lay = (FacePainterLayout)Popup(new GUIContent("Laid out", "Flat: the faces as seen from the front (best for flat or gently curved faces). Model's UVs: the faces in the shape they have on the model's own UVs (best for curved parts that were unwrapped well)"), (int)piece.layout, new[] { "Flat, as seen from the front", "The model's own UVs" });
            if (lay != piece.layout) { piece.layout = lay; FitPiece(piece, 0.7f, false); Changed(true); }
            EditorGUIUtility.labelWidth = lw;
            GUILayout.Space(4);
            SpotsRow(tex, piece, w);
        }

        /// <summary>The kept spots of a picture: click one to put the piece there.</summary>
        void SpotsRow(Texture2D tex, FacePainterPiece piece, float w)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("KEPT SPOTS", m_Head, GUILayout.Width(74), GUILayout.Height(20));
            if (piece != null && tex && GUILayout.Button(new GUIContent("+ Keep this spot", "Keeps where this piece is on the picture, to put other pieces there later (and for Random)"), EditorStyles.miniButton, GUILayout.Width(104)))
            {
                var t = tex; var f = piece.frame.Copy(); var nm = "Spot " + (m_Set.spots.Count(s => s.picture == t) + 1);
                EditorApplication.delayCall += () => { var got = FacePainterAsk.Ask("Keep this spot", "A name for this spot on " + t.name, nm, "Keep"); if (got == null) return; Undo.RecordObject(m_Set, "Face Painter: keep spot"); m_Set.spots.Add(new FacePainterSpot { name = got, picture = t, frame = f }); Changed(); Repaint(); };
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            var spots = m_Set.spots.Where(s => s.picture == tex).ToList();
            if (spots.Count == 0) { GUILayout.Label(piece != null ? "None on this picture yet. Place this piece somewhere good and press + Keep this spot." : "Spots you keep on this picture show here.", m_Hint, GUILayout.Width(w)); return; }
            float x = 0; GUILayout.BeginHorizontal();
            foreach (var s in spots)
            {
                var c = new GUIContent(s.name, piece != null ? "Click: put " + piece.name + " here (stretched to fill it). Right-click: rename or delete" : "Right-click: rename or delete");
                float bw = m_Pill.CalcSize(c).x; if (x + bw > w - 10 && x > 0) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); x = 0; }
                x += bw + 4;
                var rect = GUILayoutUtility.GetRect(c, m_Pill, GUILayout.Width(bw));
                var e = Event.current;
                if (e.type == EventType.MouseDown && e.button == 1 && rect.Contains(e.mousePosition))
                {
                    var sp = s; var menu = new GenericMenu();
                    menu.AddItem(new GUIContent("Rename..."), false, () => { var got = FacePainterAsk.Ask("Rename spot", "A new name", sp.name, "Rename"); if (got == null) return; Undo.RecordObject(m_Set, "Face Painter: rename spot"); sp.name = got; Repaint(); });
                    if (piece != null) menu.AddItem(new GUIContent("Move it to where " + piece.name + " is"), false, () => { Undo.RecordObject(m_Set, "Face Painter: move spot"); sp.frame = piece.frame.Copy(); Repaint(); });
                    menu.AddSeparator("");
                    menu.AddItem(new GUIContent("Delete"), false, () => { Undo.RecordObject(m_Set, "Face Painter: delete spot"); m_Set.spots.Remove(sp); Repaint(); });
                    menu.ShowAsContext(); e.Use();
                }
                var old = GUI.backgroundColor; GUI.backgroundColor = new Color(0.55f, 0.85f, 1f);
                if (GUI.Button(rect, c, m_Pill) && piece != null) { piece.frame = s.frame.Copy(); GUI.changed = true; }
                GUI.backgroundColor = old;
            }
            GUILayout.EndHorizontal();
        }
    }
}
