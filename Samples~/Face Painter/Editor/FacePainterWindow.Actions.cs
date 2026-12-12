using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HienaDev.DevTools
{
    public partial class FacePainterWindow
    {
        // ================================================================ which model

        void UseSelection(bool quiet)
        {
            var g = Selection.activeObject as GameObject;
            if (g && HasMeshes(g)) SetTarget(g, true);
            else if (Selection.activeObject is FacePainterSet s) Load(s, null);
            else if (!quiet) ShowNotification(new GUIContent("Select a model first"));
        }

        /// <summary>Starts painting an object: opens its painting if it was painted before, else a new one.</summary>
        void SetTarget(GameObject g, bool ask)
        {
            if (!g || !HasMeshes(g)) return;
            var found = FindSetFor(g);
            if (found) { Load(found, g); return; }
            if (ask && m_Set && !EditorUtility.IsPersistent(m_Set) && m_Set.pieces.Count > 0 && !EditorUtility.DisplayDialog("Face Painter", "Start a new painting for " + g.name + "?\n\nThe painting open now isn't saved. Press Save first to keep it.", "Start a new one", "Cancel")) return;
            var set = CreateInstance<FacePainterSet>(); set.hideFlags = HideFlags.DontSave; set.name = g.name;
            set.parts = PartsOf(g);
            set.model = EditorUtility.IsPersistent(g) ? g : PrefabUtility.IsAnyPrefabInstanceRoot(g) ? PrefabUtility.GetCorrespondingObjectFromSource(g) : null;
            if (set.model && !EditorUtility.IsPersistent(set.model)) set.model = null;
            // (the model's own textures are pictures too, to copy parts of it onto other faces)
            foreach (var p in set.parts) foreach (var m in p.materials) if (m && m.mainTexture is Texture2D t && !set.pictures.Contains(t)) set.pictures.Add(t);
            m_Set = set; m_Target = g; m_Selected = -1; m_Pick.Clear(); m_Picture = null; m_Model = null; m_Plan = null; FreePreviewMeshes(); m_View?.Reset();
            Changed(true); Repaint();
        }

        static List<FacePainterPart> PartsOf(GameObject g)
        {
            var parts = new List<FacePainterPart>(); var root = g.transform.worldToLocalMatrix;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.GetComponent<MeshFilter>() ? r.GetComponent<MeshFilter>().sharedMesh : null;
                if (!mesh) continue;
                parts.Add(new FacePainterPart { path = r.transform == g.transform ? "" : AnimationUtility.CalculateTransformPath(r.transform, g.transform), mesh = mesh, materials = r.sharedMaterials, at = root * r.transform.localToWorldMatrix, skinned = r is SkinnedMeshRenderer });
            }
            return parts;
        }

        /// <summary>A painting made for this object before: it wears its baked mesh or material.</summary>
        static FacePainterSet FindSetFor(GameObject g)
        {
            var meshes = new HashSet<Mesh>(); var mats = new HashSet<Material>();
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { foreach (var m in r.sharedMaterials) if (m) mats.Add(m); var mf = r.GetComponent<MeshFilter>(); if (mf && mf.sharedMesh) meshes.Add(mf.sharedMesh); if (r is SkinnedMeshRenderer s && s.sharedMesh) meshes.Add(s.sharedMesh); }
            foreach (var guid in AssetDatabase.FindAssets("t:FacePainterSet"))
            {
                var set = AssetDatabase.LoadAssetAtPath<FacePainterSet>(AssetDatabase.GUIDToAssetPath(guid)); if (!set) continue;
                if (set.bakedMeshes.Any(m => m && meshes.Contains(m))) return set;
                if (((set.bakedMaterial && mats.Contains(set.bakedMaterial)) || set.bakedTo.Any(m => m && mats.Contains(m))) && set.parts.Count > 0 && set.parts.All(p => p.mesh && meshes.Contains(p.mesh))) return set;
            }
            return null;
        }

        void Load(FacePainterSet set, GameObject target)
        {
            if (!set) return;
            m_Set = set; m_Selected = -1; m_Pick.Clear(); m_Picture = set.pictures.FirstOrDefault(); m_Model = null; m_Plan = null; FreePreviewMeshes(); m_View?.Reset();
            m_Target = target ? target : set.model;
            Changed(true); Repaint();
        }

        void StartOver()
        {
            if (!m_Set) return;
            Undo.RecordObject(m_Set, "Face Painter: start over");
            m_Set.pieces.Clear(); m_Selected = -1; m_Pick.Clear(); Changed(true);
        }

        // ================================================================ saving and baking

        bool SaveSet()
        {
            if (!m_Set) return false;
            if (EditorUtility.IsPersistent(m_Set)) { EditorUtility.SetDirty(m_Set); AssetDatabase.SaveAssets(); ShowNotification(new GUIContent("Saved")); return true; }
            var name = FacePainterAsk.Ask("Save the painting", "A name for this painting (it gets its own folder in Assets/Face Painter)", m_Target ? m_Target.name + " painted" : "Painted", "Save");
            name = FacePainterBake.Clean(name); if (string.IsNullOrEmpty(name)) return false;
            var folder = FacePainterBake.Folder(name);
            if (AssetDatabase.IsValidFolder(folder) && AssetDatabase.LoadAssetAtPath<FacePainterSet>(folder + "/" + name + ".asset") && !EditorUtility.DisplayDialog("Face Painter", folder + " already has a painting called " + name + ". Replace it?", "Replace", "Cancel")) return false;
            FacePainterBake.EnsureFolder(folder);
            var path = folder + "/" + name + ".asset"; AssetDatabase.DeleteAsset(path);
            m_Set.hideFlags = HideFlags.None; m_Set.name = name;
            AssetDatabase.CreateAsset(m_Set, path); AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(m_Set); Repaint();
            return true;
        }

        void BakeNow(bool variations)
        {
            if (!m_Set || !SaveSet()) return;
            var model = Model(); if (model == null || model.parts.Count == 0) return;
            var path = AssetDatabase.GetAssetPath(m_Set); var folder = Path.GetDirectoryName(path).Replace('\\', '/'); var name = m_Set.name;
            try
            {
                EditorUtility.DisplayProgressBar("Face Painter", "Laying out the faces...", 0.1f);
                bool nu = NewUVs(); int atlas = FacePainterBake.SizeOf(m_Set);
                var plan = FacePainterBake.MakePlan(m_Set, model, nu, atlas);
                var painted = FacePainterBake.PaintedLayers(m_Set, plan);
                if (!nu && painted.Count == 0) { ShowNotification(new GUIContent("Nothing painted yet: click a face first")); return; }
                Mesh[] meshes = null; Material mat = null; var map = new Dictionary<Material, Material>(); Texture2D first = null;

                // one picture per texture with paint on it (with new UVs: one for all), then the materials that use it
                void BakeTextures(string suffix, Dictionary<Material, Material> into, bool keepInSet)
                {
                    foreach (int li in painted)
                    {
                        var L = plan.layers[li]; int size = nu ? atlas : L.Size(m_Set); FacePainterBake.Base bs = null;
                        EditorUtility.DisplayProgressBar("Face Painter", "Painting " + L.name + " (" + size + " x " + size + ")...", 0.3f);
                        var px = FacePainterBake.Draw(m_Set, model, plan, li, size, ref bs);
                        string texName = nu ? name + suffix + " texture" : name + suffix + " " + FacePainterBake.Clean(L.name);
                        var tex = FacePainterBake.SavePng(px, size, folder + "/" + texName + ".png", m_Set.bake.pixelLook, !nu);
                        if (!first) first = tex;
                        if (keepInSet) m_Set.bakedTextures.Add(tex);
                        if (nu)
                        {
                            var mp = folder + "/" + name + suffix + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(mp); bool made = !m;
                            m = FacePainterBake.MakeMaterial(m_Set, tex, true, m); if (made) AssetDatabase.CreateAsset(m, mp); else EditorUtility.SetDirty(m);
                            if (keepInSet) mat = m;
                            continue;
                        }
                        // (copies of your materials: the originals are never changed)
                        foreach (var orig in L.materials)
                        {
                            var mp = folder + "/" + name + suffix + " " + FacePainterBake.Clean(orig.name) + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(mp); bool made = !m;
                            m = FacePainterBake.CopyWith(orig, tex, m); if (made) AssetDatabase.CreateAsset(m, mp); else EditorUtility.SetDirty(m);
                            into[orig] = m;
                        }
                    }
                }

                m_Set.bakedTextures.Clear(); BakeTextures("", map, true);
                if (nu)
                {
                    EditorUtility.DisplayProgressBar("Face Painter", "Making the new UVs...", 0.7f);
                    var keep = model.parts.Select((p, i) => i < m_Set.bakedMeshes.Count && m_Set.bakedNewUVs ? m_Set.bakedMeshes[i] : null).ToArray();
                    meshes = FacePainterBake.Meshes(m_Set, model, plan, keep);
                    for (int i = 0; i < meshes.Length; i++)
                    {
                        if (!meshes[i]) continue;
                        if (EditorUtility.IsPersistent(meshes[i])) { EditorUtility.SetDirty(meshes[i]); continue; }
                        var mp = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + name + (meshes.Length > 1 ? " " + FacePainterBake.Clean(model.parts[i].name) : "") + " mesh.asset");
                        AssetDatabase.CreateAsset(meshes[i], mp);
                    }
                }
                m_Set.bakedTexture = first; m_Set.bakedMaterial = mat; m_Set.bakedNewUVs = nu; m_Set.bakedMeshes = meshes != null ? meshes.ToList() : new List<Mesh>();
                m_Set.bakedFrom = map.Keys.ToList(); m_Set.bakedTo = map.Values.ToList();
                EditorUtility.SetDirty(m_Set);

                if (variations)
                {
                    var rs = m_Set.random; var saved = m_Set.pieces.Select(p => p.Copy()).ToList();
                    for (int v = 1; v <= rs.variations; v++)
                    {
                        EditorUtility.DisplayProgressBar("Face Painter", "Random variation " + v + " of " + rs.variations + "...", 0.75f + 0.2f * v / rs.variations);
                        Shuffle(new System.Random(rs.seed * 7919 + v));
                        BakeTextures(" random " + v, new Dictionary<Material, Material>(), false);
                        m_Set.pieces.Clear(); m_Set.pieces.AddRange(saved.Select(p => p.Copy()));
                    }
                }
                AssetDatabase.SaveAssets();

                if (m_Set.bake.putOnObject)
                {
                    var target = m_Target ? m_Target : m_Set.model;
                    if (target && !EditorUtility.IsPersistent(target)) FacePainterBake.PutOn(m_Set, target, meshes, mat, nu, map);
                    else if (target)
                    {
                        // a model or prefab from the Project window: a new prefab wearing it, next to the texture
                        var inst = PrefabUtility.InstantiatePrefab(target) as GameObject; if (!inst) inst = Instantiate(target);
                        if (PrefabUtility.IsPartOfPrefabInstance(inst) && PrefabUtility.GetPrefabAssetType(target) == PrefabAssetType.Model) PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                        FacePainterBake.PutOn(m_Set, inst, meshes, mat, nu, map);
                        var pp = folder + "/" + name + ".prefab"; var made = PrefabUtility.SaveAsPrefabAsset(inst, pp); DestroyImmediate(inst);
                        if (made) EditorGUIUtility.PingObject(made);
                    }
                }
                if (first) EditorGUIUtility.PingObject(first);
                ShowNotification(new GUIContent((variations ? "Baked, plus " + m_Set.random.variations + " variations" : "Baked") + (m_Set.bake.putOnObject ? "" : " (new files only)")));
            }
            catch (Exception e) { Debug.LogException(e); ShowNotification(new GUIContent("Bake failed: see the Console")); }
            finally { EditorUtility.ClearProgressBar(); Changed(); Repaint(); }
        }

        // ================================================================ random

        /// <summary>New pictures and places for every piece that isn't kept.</summary>
        void Shuffle(System.Random rng)
        {
            var model = Model(); if (model == null) return; var rs = m_Set.random;
            foreach (var p in m_Set.pieces)
            {
                if (p.locked) continue;
                if (rs.pictures && m_Set.pictures.Count > 0) { var pics = m_Set.pictures.Where(t => t).ToList(); if (pics.Count > 0) p.picture = pics[rng.Next(pics.Count)]; }
                if (rs.spots) p.frame = RandomFrame(p, model.LayFlat(p.faces, p.layout), rng);
                if (rs.tint > 0) { var c = Color.HSVToRGB((float)rng.NextDouble(), 0.35f + 0.45f * (float)rng.NextDouble(), 0.75f + 0.25f * (float)rng.NextDouble()); p.tint = Color.Lerp(Color.white, c, rs.tint); }
                else p.tint = Color.white;
            }
        }

        FacePainterFrame RandomFrame(FacePainterPiece p, FacePainterModel.Flat flat, System.Random rng)
        {
            var rs = m_Set.random; var tex = p.picture; float aspect = tex && tex.height > 0 ? tex.width / (float)tex.height : 1f;
            if (rs.useKeptSpots) { var spots = m_Set.spots.Where(s => s.picture == tex).ToList(); if (spots.Count > 0) return spots[rng.Next(spots.Count)].frame.Copy(); }
            float ratio = flat.Size.x / flat.Size.y; float h = Mathf.Lerp(rs.sizeMin, rs.sizeMax, (float)rng.NextDouble()); float w = h * ratio;
            if (w > aspect) { float k = aspect / w; w *= k; h *= k; }
            float turn = rs.turn == FacePainterTurn.None ? 0 : rs.turn == FacePainterTurn.Quarters ? rng.Next(4) * 90f - 180f : (float)rng.NextDouble() * 360f - 180f;
            float a = turn * Mathf.Deg2Rad, ex = (Mathf.Abs(Mathf.Cos(a)) * w + Mathf.Abs(Mathf.Sin(a)) * h) * 0.5f, ey = (Mathf.Abs(Mathf.Sin(a)) * w + Mathf.Abs(Mathf.Cos(a)) * h) * 0.5f;
            float cx = ex * 2 < aspect ? Mathf.Lerp(ex, aspect - ex, (float)rng.NextDouble()) : aspect * 0.5f, cy = ey * 2 < 1 ? Mathf.Lerp(ey, 1 - ey, (float)rng.NextDouble()) : 0.5f;
            return new FacePainterFrame { centre = new Vector2(cx / aspect, cy), size = new Vector2(w, h), turn = turn, flip = p.frame != null && p.frame.flip };
        }

        /// <summary>Every face no piece of yours has: split into flat faces, each a random piece.</summary>
        void PaintEveryFace()
        {
            var model = Model(); if (model == null || m_Set.pictures.Count == 0) return;
            m_Set.pieces.RemoveAll(p => p.random); m_Selected = -1;
            var groups = new List<(int part, List<int> faces)>();
            for (int pi = 0; pi < model.parts.Count; pi++)
            {
                var free = Enumerable.Range(0, model.parts[pi].Count).Where(f => m_Set.PieceOf(pi, f) == null).ToList();
                foreach (var g in model.FlatGroups(pi, free, m_Set.random.angle, false)) groups.Add((pi, g));
            }
            if (groups.Count > 600 && !EditorUtility.DisplayDialog("Face Painter", "That's " + groups.Count + " pieces (the model is very curved for a Face bend of " + Mathf.RoundToInt(m_Set.random.angle) + "°). A bigger Face bend makes fewer, bigger pieces.\n\nMake them anyway?", "Make them", "Cancel")) { Changed(true); return; }
            var rng = new System.Random(m_Set.random.seed); int n = 0; var pics = m_Set.pictures.Where(t => t).ToList();
            foreach (var (part, faces) in groups)
            {
                var piece = new FacePainterPiece { name = "Random " + (++n), random = true, picture = pics[rng.Next(pics.Count)] };
                foreach (int f in faces) piece.Add(part, f);
                piece.frame = RandomFrame(piece, model.LayFlat(piece.faces, piece.layout), rng);
                if (m_Set.random.tint > 0) { var c = Color.HSVToRGB((float)rng.NextDouble(), 0.35f + 0.45f * (float)rng.NextDouble(), 0.75f + 0.25f * (float)rng.NextDouble()); piece.tint = Color.Lerp(Color.white, c, m_Set.random.tint); }
                m_Set.pieces.Add(piece);
            }
            Changed(true);
        }

        // ================================================================ what you were doing, kept for the next time the window opens

        [Serializable] class Session { public string asset = ""; public string json = ""; }
        static string SessionFile => Path.Combine(Directory.GetCurrentDirectory(), "Library", "HienaDevTools", "FacePainter.json");

        void KeepSession()
        {
            try
            {
                var s = new Session();
                if (m_Set) { if (EditorUtility.IsPersistent(m_Set)) s.asset = AssetDatabase.GetAssetPath(m_Set); else s.json = EditorJsonUtility.ToJson(m_Set); }
                Directory.CreateDirectory(Path.GetDirectoryName(SessionFile)); File.WriteAllText(SessionFile, JsonUtility.ToJson(s));
            }
            catch (Exception e) { Debug.LogWarning("[Face Painter] Couldn't keep what you were doing: " + e.Message); }
        }

        void RestoreSession()
        {
            try
            {
                if (!File.Exists(SessionFile)) return; var s = JsonUtility.FromJson<Session>(File.ReadAllText(SessionFile)); if (s == null) return;
                if (!string.IsNullOrEmpty(s.asset)) { var a = AssetDatabase.LoadAssetAtPath<FacePainterSet>(s.asset); if (a) { m_Set = a; return; } }
                if (!string.IsNullOrEmpty(s.json)) { var set = CreateInstance<FacePainterSet>(); set.hideFlags = HideFlags.DontSave; EditorJsonUtility.FromJsonOverwrite(s.json, set); if (set.parts.Count > 0) { m_Set = set; if (!m_Picture) m_Picture = set.pictures.FirstOrDefault(); } else DestroyImmediate(set); }
            }
            catch (Exception e) { Debug.LogWarning("[Face Painter] Couldn't go back to what you were doing: " + e.Message); }
        }
    }

    /// <summary>A small window that asks for a name. Returns null when cancelled.</summary>
    public class FacePainterAsk : EditorWindow
    {
        string m_Label, m_Value, m_Result, m_Ok; bool m_Focused;

        public static string Ask(string title, string label, string value, string ok = "Save")
        {
            var w = CreateInstance<FacePainterAsk>(); w.titleContent = new GUIContent(title); w.m_Label = label; w.m_Value = value; w.m_Ok = ok;
            w.minSize = w.maxSize = new Vector2(430, 120);
            var main = EditorGUIUtility.GetMainWindowPosition(); w.position = new Rect(main.center.x - 215, main.center.y - 80, 430, 120);
            w.ShowModalUtility();
            return w.m_Result;
        }

        void OnGUI()
        {
            EditorGUI.DrawRect(new Rect(0, 0, position.width, position.height), EditorGUIUtility.isProSkin ? new Color(0.17f, 0.18f, 0.215f) : new Color(0.83f, 0.84f, 0.87f));
            var e = Event.current; string name = FacePainterBake.Clean(m_Value); bool ok = name.Length > 0;
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && ok) { m_Result = name; e.Use(); Close(); return; }
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { e.Use(); Close(); return; }
            GUILayout.BeginArea(new Rect(16, 12, position.width - 32, position.height - 22));
            GUILayout.Label(m_Label, EditorStyles.boldLabel);
            GUI.SetNextControlName("name");
            m_Value = EditorGUILayout.TextField(m_Value, new GUIStyle(EditorStyles.textField) { fontSize = 15, fixedHeight = 26 }, GUILayout.Height(26));
            if (!m_Focused) { EditorGUI.FocusTextInControl("name"); m_Focused = true; }
            GUILayout.Space(10);
            GUILayout.BeginHorizontal(); GUILayout.FlexibleSpace();
            if (GUILayout.Button("Cancel", GUILayout.Width(80), GUILayout.Height(24))) Close();
            using (new EditorGUI.DisabledScope(!ok)) { var old = GUI.backgroundColor; GUI.backgroundColor = new Color(1f, 0.62f, 0.2f); if (GUILayout.Button(m_Ok, GUILayout.Width(100), GUILayout.Height(24))) { m_Result = name; Close(); } GUI.backgroundColor = old; }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
