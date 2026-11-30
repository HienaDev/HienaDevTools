using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HienaDev.DevTools
{
    /// <summary>The Wrap Plane's inspector, and the menus that add one in front of the selected object.</summary>
    [CustomEditor(typeof(WrapPlane)), CanEditMultipleObjects]
    public class WrapPlaneEditor : Editor
    {
        [MenuItem("GameObject/HienaDev/Wrap Plane on This", false, 20)]
        [MenuItem("Tools/HienaDev/Wrap Plane on Selected", false, 200)]
        static void Make(MenuCommand cmd)
        {
            var target = cmd.context as GameObject ? (GameObject)cmd.context : Selection.activeGameObject; if (!target) { EditorUtility.DisplayDialog("Wrap Plane", "Select the object to wrap onto first (the radar, the helmet...).", "OK"); return; }
            if (Selection.gameObjects.Length > 1 && cmd.context != null && cmd.context != Selection.gameObjects[0]) return; // the GameObject menu runs once per selected object
            var box = Box(target); var view = SceneView.lastActiveSceneView; var look = view ? (box.center - view.camera.transform.position).normalized : Vector3.forward; if (look.sqrMagnitude < 0.01f) look = Vector3.forward;
            float across = Mathf.Max(0.05f, Vector3.ProjectOnPlane(box.size, look).magnitude * 0.45f), depth = Mathf.Abs(Vector3.Dot(box.extents, new Vector3(Mathf.Abs(look.x), Mathf.Abs(look.y), Mathf.Abs(look.z))));
            var go = new GameObject("Wrap Plane"); Undo.RegisterCreatedObjectUndo(go, "Wrap Plane"); go.transform.SetParent(target.transform, false);
            go.transform.position = box.center - look * (depth + across * 0.1f); go.transform.rotation = Quaternion.LookRotation(look, view ? view.camera.transform.up : Vector3.up);
            var ls = go.transform.lossyScale; go.transform.localScale = new Vector3(go.transform.localScale.x / Mathf.Max(1e-4f, ls.x), go.transform.localScale.y / Mathf.Max(1e-4f, ls.y), go.transform.localScale.z / Mathf.Max(1e-4f, ls.z)); // even if the parent is squashed, the plane starts square
            var w = go.AddComponent<WrapPlane>(); w.target = target; var others = target.GetComponentsInChildren<WrapPlane>().Where(o => o != w).ToArray(); if (others.Length > 0) w.layer = others.Max(o => o.layer) + 1; // on top of the ones already there w.size = new Vector2(across, across); w.reach = depth * 2 + across * 0.2f; w.lift = Mathf.Max(0.001f, across * 0.008f);
            go.GetComponent<MeshRenderer>().sharedMaterial = DefaultMaterial(); w.Rebuild(); Selection.activeGameObject = go;
        }
        [MenuItem("GameObject/HienaDev/Wrap Plane on This", true)] [MenuItem("Tools/HienaDev/Wrap Plane on Selected", true)]
        static bool CanMake() => Selection.activeGameObject != null;

        static Bounds Box(GameObject g) { var rs = g.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.one); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
        static Material DefaultMaterial()
        {
            var rp = GraphicsSettings.currentRenderPipeline; if (rp && rp.defaultMaterial) return rp.defaultMaterial;
            return AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
        }

        public override void OnInspectorGUI()
        {
            var w = (WrapPlane)target;
            EditorGUILayout.HelpBox("Point the blue arrow at the curved part (move and turn this object like any other). Every point of the plane slides along the arrow until it touches the surface. The UVs stay a perfect 0 to 1 square, so any texture goes on straight.", MessageType.None);
            serializedObject.Update(); DrawPropertiesExcluding(serializedObject, "m_Script"); bool changed = serializedObject.ApplyModifiedProperties();
            if (changed) foreach (var t in targets) ((WrapPlane)t).Rebuild();
            if (w.VertexCount > 0) GUILayout.Label(w.HitCount + " of " + w.VertexCount + " points touch the surface" + (w.HitCount == 0 ? ": move it closer, turn it to face the object, or raise Reach" : ""), EditorStyles.miniLabel);
            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Wrap again", "Re-reads the object (after you change its mesh)"))) foreach (var t in targets) { var p = (WrapPlane)t; Undo.RecordObject(p, "Wrap"); p.Rebuild(); }
                if (GUILayout.Button(new GUIContent("Face the Scene camera", "Turns the plane to look the way the Scene view does, keeping its spot")) && SceneView.lastActiveSceneView) foreach (var t in targets) { var tr = ((WrapPlane)t).transform; Undo.RecordObject(tr, "Face camera"); var cam = SceneView.lastActiveSceneView.camera.transform; tr.rotation = Quaternion.LookRotation(cam.forward, cam.up); }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Fit to texture shape", "Makes the plane's width and height match the texture on its material, so it isn't squashed")))
                    foreach (var t in targets) { var p = (WrapPlane)t; var tex = p.GetComponent<MeshRenderer>().sharedMaterial ? p.GetComponent<MeshRenderer>().sharedMaterial.mainTexture : null; if (!tex) continue; Undo.RecordObject(p, "Fit"); p.size = new Vector2(p.size.x, p.size.x * tex.height / (float)tex.width); p.Rebuild(); }
                if (GUILayout.Button(new GUIContent("Save the mesh", "Saves the wrapped mesh as an asset, so prefabs and other scenes can use it. It keeps updating that asset while not frozen")))
                    foreach (var t in targets)
                    {
                        var p = (WrapPlane)t; if (!p.Mesh) continue; var path = EditorUtility.SaveFilePanelInProject("Save wrapped mesh", p.name + " mesh", "asset", "Where to save the mesh"); if (string.IsNullOrEmpty(path)) continue;
                        var copy = Instantiate(p.Mesh); copy.name = System.IO.Path.GetFileNameWithoutExtension(path); AssetDatabase.CreateAsset(copy, path); AssetDatabase.SaveAssets(); Undo.RecordObject(p, "Save mesh"); p.UseMesh(copy); EditorGUIUtility.PingObject(copy);
                    }
            }
        }
    }
}
