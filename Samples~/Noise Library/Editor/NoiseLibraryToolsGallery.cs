// HienaDev Noise Library: Tools & Shapes gallery builder.
// Tools > HienaDev > Noise Library > Build Tools & Shapes Gallery
// One small demo Shader Graph per Tools / Shapes node (Gallery/Tools Graphs), each on its own
// object with a label, so every node can be seen working on its own.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HienaDev.NoiseLibrary
{
    public static class NoiseLibraryToolsGallery
    {
        const string Menu = "Tools/HienaDev/Noise Library/";

        static string Root()
        {
            foreach (string g in AssetDatabase.FindAssets("HienaNoise"))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith("/HienaNoise.hlsl")) return Path.GetDirectoryName(p).Replace('\\', '/');
            }
            return null;
        }

        static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = rot ?? Quaternion.identity;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static void RequireDepthTexture(GameObject cam)
        {
            var t = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (t == null) return;
            var data = cam.GetComponent(t) ?? cam.AddComponent(t);
            var prop = t.GetProperty("requiresDepthOption");
            if (prop != null) prop.SetValue(data, System.Enum.ToObject(prop.PropertyType, 1));
        }

        [MenuItem(Menu + "Build Tools & Shapes Gallery", priority = 3)]
        public static void Build()
        {
            string root = Root();
            if (root == null)
            {
                EditorUtility.DisplayDialog("Noise Library", "HienaNoise.hlsl was not found. Import the Noise Library sample first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string gal = root + "/Gallery";
            string graphDir = gal + "/Tools Graphs";
            string matDir = gal + "/Tools Materials";
            if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(gal, "Tools Materials");

            var graphs = AssetDatabase.FindAssets("t:Shader", new[] { graphDir })
                .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".shadergraph")).OrderBy(p => p).ToList();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun", typeof(Light));
            var l = sun.GetComponent<Light>();
            l.type = LightType.Directional; l.intensity = 1.2f; l.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(40, 150, 0); // lights the side facing the camera
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.4f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.16f);

            var propMat = AssetDatabase.LoadAssetAtPath<Material>(matDir + "/Prop.mat");
            if (propMat == null)
            {
                propMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                propMat.SetColor("_BaseColor", new Color(0.55f, 0.55f, 0.58f));
                AssetDatabase.CreateAsset(propMat, matDir + "/Prop.mat");
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/Examples/Textures/Tiling Ground.png");

            const int cols = 7;
            const float cell = 3.4f;
            var world = new GameObject("Tools & Shapes Gallery").transform;
            var problems = new List<string>();
            for (int i = 0; i < graphs.Count; i++)
            {
                string path = graphs[i];
                string file = Path.GetFileNameWithoutExtension(path);
                string name = file.Length > 3 && char.IsDigit(file[0]) && file[2] == ' ' ? file.Substring(3) : file;
                var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (sh == null || ShaderUtil.ShaderHasError(sh)) problems.Add(name);
                string mp = matDir + "/" + name + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, mp); }
                else mat.shader = sh;
                if (tex != null && mat.HasProperty("_Texture")) mat.SetTexture("_Texture", tex);
                EditorUtility.SetDirty(mat);

                int x = i % cols, y = i / cols;
                var st = new GameObject(name).transform;
                st.SetParent(world, false);
                st.localPosition = new Vector3(((cols - 1) * 0.5f - x) * cell, -y * cell, 0); // camera looks down -Z: +X is on screen left
                var face = Quaternion.Euler(0, 180, 0); // the camera looks down -Z
                switch (name)
                {
                    case "Slope Mask":
                        Prim(PrimitiveType.Sphere, st, Vector3.zero, Vector3.one * 2.4f, mat);
                        break;
                    case "Bounds UVW":
                    case "Simple Wind":
                        Prim(PrimitiveType.Capsule, st, Vector3.zero, new Vector3(1.2f, 1.1f, 1.2f), mat);
                        break;
                    case "Matcap UV":
                    case "Camera Distance Fade":
                    case "Rim Light":
                    case "Main Light":
                    case "Toon Lighting":
                        Prim(PrimitiveType.Sphere, st, Vector3.zero, Vector3.one * 2.4f, mat);
                        break;
                    case "World-Scale UV":
                        Prim(PrimitiveType.Quad, st, new Vector3(-0.75f, 0, 0), new Vector3(1.2f, 2.8f, 1), mat, face);
                        Prim(PrimitiveType.Quad, st, new Vector3(0.65f, 0, 0), new Vector3(1.4f, 1.4f, 1), mat, face);
                        break;
                    case "Height Mask":
                        Prim(PrimitiveType.Capsule, st, Vector3.zero, new Vector3(1.4f, 1.2f, 1.4f), mat);
                        break;
                    case "Depth Fade":
                        Prim(PrimitiveType.Sphere, st, new Vector3(-0.5f, -0.3f, 0.2f), Vector3.one * 1.2f, propMat);
                        Prim(PrimitiveType.Cube, st, new Vector3(0.6f, 0.4f, 0.1f), Vector3.one * 0.8f, propMat, Quaternion.Euler(20, 30, 10));
                        Prim(PrimitiveType.Quad, st, Vector3.zero, new Vector3(2.8f, 2.8f, 1), mat, face).name = "Water";
                        break;
                    default:
                        Prim(PrimitiveType.Quad, st, Vector3.zero, new Vector3(2.8f, 2.8f, 1), mat, face);
                        break;
                }
                var label = new GameObject("Label", typeof(TextMesh));
                label.transform.SetParent(st, false);
                label.transform.localPosition = new Vector3(0, -1.45f, 0);
                label.transform.localRotation = face;
                var tm = label.GetComponent<TextMesh>();
                tm.text = name; tm.fontSize = 48; tm.characterSize = 0.05f;
                tm.anchor = TextAnchor.UpperCenter; tm.alignment = TextAlignment.Center; tm.color = Color.white;
            }

            int rows = (graphs.Count + cols - 1) / cols;
            var cam = new GameObject("Main Camera", typeof(Camera));
            cam.tag = "MainCamera";
            var c = cam.GetComponent<Camera>();
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0.12f, 0.12f, 0.13f);
            c.fieldOfView = 50;
            float h = rows * cell, w = cols * cell;
            cam.transform.position = new Vector3(0, -(rows - 1) * cell * 0.5f, Mathf.Max(h, w * 0.6f) * 1.15f);
            cam.transform.rotation = Quaternion.Euler(0, 180, 0);
            RequireDepthTexture(cam);

            AssetDatabase.SaveAssets();
            string scenePath = gal + "/Tools & Shapes Gallery.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[Noise Library] Tools & Shapes gallery built: {graphs.Count} nodes in {scenePath}" +
                      (problems.Count > 0 ? $". Shader errors in: {string.Join(", ", problems)}" : ". No shader errors."));
        }
    }
}
#endif
