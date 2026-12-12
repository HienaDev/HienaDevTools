// HienaDev Noise Library: gallery scene builder.
// Tools > HienaDev > Noise Library > Build Gallery Scene
// Makes one material per preview graph and lays them out on quads (2D noises)
// and spheres (3D noises) with labels, so every noise can be seen at once.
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
    public static class NoiseLibraryGallery
    {
        const string Menu = "Tools/HienaDev/Noise Library/";

        static string LibraryRoot()
        {
            string[] hits = AssetDatabase.FindAssets("HienaNoise");
            foreach (string g in hits)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith("/HienaNoise.hlsl")) return Path.GetDirectoryName(p).Replace('\\', '/');
            }
            return null;
        }

        [MenuItem(Menu + "Build Gallery Scene", priority = 0)]
        public static void BuildGallery()
        {
            string root = LibraryRoot();
            if (root == null)
            {
                EditorUtility.DisplayDialog("Noise Library", "HienaNoise.hlsl was not found. Import the Noise Library sample first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string graphDir = root + "/Gallery/Shader Graphs";
            string matDir = root + "/Gallery/Materials";
            if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(root + "/Gallery", "Materials");

            var graphs = AssetDatabase.FindAssets("t:Shader", new[] { graphDir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".shadergraph"))
                .OrderBy(p => p)
                .ToList();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(Camera));
            cam.tag = "MainCamera";
            var c = cam.GetComponent<Camera>();
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0.12f, 0.12f, 0.13f);
            var light = new GameObject("Light", typeof(Light));
            light.GetComponent<Light>().type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50, -30, 0);

            var flat = graphs.Where(p => p.Contains(" 2D ")).ToList();
            var round = graphs.Where(p => !p.Contains(" 2D ")).ToList();
            const int cols = 6;
            var problems = new List<string>();

            void Place(List<string> list, PrimitiveType shape, float size, ref float top)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    string path = list[i];
                    var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                    string name = Path.GetFileNameWithoutExtension(path).Replace(" Preview", "");
                    if (shader == null || ShaderUtil.ShaderHasError(shader)) problems.Add(name);

                    string matPath = matDir + "/" + name + ".mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (mat == null)
                    {
                        mat = new Material(shader);
                        AssetDatabase.CreateAsset(mat, matPath);
                    }
                    else mat.shader = shader;

                    int x = i % cols, y = i / cols;
                    float cell = size * 1.5f;
                    var go = GameObject.CreatePrimitive(shape);
                    go.name = name;
                    Object.DestroyImmediate(go.GetComponent<Collider>());
                    go.transform.position = new Vector3((x - (cols - 1) * 0.5f) * cell, top - size * 0.5f - y * cell, 0);
                    go.transform.localScale = Vector3.one * size;
                    if (shape == PrimitiveType.Quad) go.transform.rotation = Quaternion.identity;
                    go.GetComponent<MeshRenderer>().sharedMaterial = mat;

                    var label = new GameObject("Label", typeof(TextMesh));
                    label.transform.SetParent(go.transform, false);
                    label.transform.localPosition = new Vector3(0, -0.64f, -0.55f);
                    label.transform.localScale = Vector3.one * 0.18f;
                    var tm = label.GetComponent<TextMesh>();
                    tm.text = name;
                    tm.characterSize = 0.08f;
                    tm.fontSize = 48;
                    tm.anchor = TextAnchor.UpperCenter;
                    tm.color = Color.white;
                }
                top -= ((list.Count + cols - 1) / cols) * size * 1.5f + size * 0.2f;
            }

            // 2D noises use UV0, so quad size only changes how big they look. 3D noises use world position
            // (Scale 1 = one cell per metre), so the spheres are big enough to show several cells.
            float top = 0f;
            Place(flat, PrimitiveType.Quad, 6f, ref top);
            Place(round, PrimitiveType.Sphere, 8f, ref top);

            float h = -top;
            float w = cols * 8f * 1.5f;
            cam.transform.position = new Vector3(0, -h * 0.5f, -Mathf.Max(h, w * 0.6f) * 1.15f);
            cam.transform.rotation = Quaternion.identity;
            c.fieldOfView = 50;

            AssetDatabase.SaveAssets();
            string scenePath = root + "/Gallery/Noise Gallery.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[Noise Library] Gallery built: {graphs.Count} noises in {scenePath}" +
                      (problems.Count > 0 ? $". Shader errors in: {string.Join(", ", problems)}" : ". No shader errors."));
        }

        [MenuItem(Menu + "Check Sub Graphs", priority = 1)]
        public static void Check()
        {
            string root = LibraryRoot();
            if (root == null) { Debug.LogError("[Noise Library] HienaNoise.hlsl not found."); return; }
            int ok = 0;
            var bad = new List<string>();
            foreach (string p in AssetDatabase.FindAssets("t:Shader", new[] { root + "/Gallery/Shader Graphs" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var s = AssetDatabase.LoadAssetAtPath<Shader>(p);
                if (s == null || ShaderUtil.ShaderHasError(s)) bad.Add(Path.GetFileName(p));
                else ok++;
            }
            if (bad.Count == 0) Debug.Log($"[Noise Library] {ok} preview graphs compile with no errors.");
            else Debug.LogError($"[Noise Library] {bad.Count} graphs have errors: {string.Join(", ", bad)} ({ok} fine).");
        }

        [MenuItem(Menu + "Open HienaNoise.hlsl", priority = 20)]
        public static void OpenHlsl()
        {
            string root = LibraryRoot();
            if (root != null) AssetDatabase.OpenAsset(AssetDatabase.LoadMainAssetAtPath(root + "/HienaNoise.hlsl"));
        }
    }
}
#endif
