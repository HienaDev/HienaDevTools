// HienaDev Noise Library: example scene builder.
// Tools > HienaDev > Noise Library > Build Example Scene
// Puts every example Shader Graph (Examples/Shader Graphs) on a fitting object, each on
// its own pad with a sign, and saves Examples/Noise Examples.unity.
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
    public static class NoiseLibraryExamples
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

        static Material litMat;

        static Material Lit(Color c, string matDir, string name)
        {
            string path = matDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", c);
            m.color = c;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh Grid(string meshDir, string name, int res, float size)
        {
            string path = meshDir + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var n = new List<Vector3>(); var t = new List<Vector4>();
            var tri = new List<int>();
            for (int y = 0; y <= res; y++)
            for (int x = 0; x <= res; x++)
            {
                float fx = x / (float)res, fy = y / (float)res;
                v.Add(new Vector3((fx - 0.5f) * size, 0, (fy - 0.5f) * size));
                uv.Add(new Vector2(fx, fy));
                n.Add(Vector3.up);
                t.Add(new Vector4(1, 0, 0, -1));
            }
            for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                int i = y * (res + 1) + x;
                tri.AddRange(new[] { i, i + res + 1, i + 1, i + 1, i + res + 1, i + res + 2 });
            }
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetNormals(n); mesh.SetTangents(t); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(size, 20f, size)); // room for vertex displacement
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // Many crossed vertical quads (grass blades), UV y 0 at the root, 1 at the tip.
        static Mesh GrassPatch(string meshDir, int blades, float size, float height)
        {
            string path = meshDir + "/Grass Patch.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            var rnd = new System.Random(11);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var n = new List<Vector3>(); var tri = new List<int>();
            for (int i = 0; i < blades; i++)
            {
                var c = new Vector3(((float)rnd.NextDouble() - 0.5f) * size, 0, ((float)rnd.NextDouble() - 0.5f) * size);
                float a = (float)rnd.NextDouble() * Mathf.PI, h = height * (0.6f + 0.6f * (float)rnd.NextDouble()), w = 0.07f;
                var r = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * w;
                int b = v.Count;
                v.Add(c - r); v.Add(c + r); v.Add(c - r + Vector3.up * h); v.Add(c + r + Vector3.up * h);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1));
                for (int k = 0; k < 4; k++) n.Add(Vector3.up);
                tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
            mesh = new Mesh { name = "Grass Patch" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetNormals(n); mesh.SetTriangles(tri, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh.bounds = new Bounds(new Vector3(0, height, 0), new Vector3(size + 2f, height * 3f, size + 2f));
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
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

        static GameObject MeshObj(string name, Mesh mesh, Transform parent, Vector3 pos, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        // Turns on the depth texture for this camera only (URP), without a compile-time URP reference.
        static void RequireDepthTexture(GameObject cam)
        {
            var t = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (t == null) return;
            var data = cam.GetComponent(t) ?? cam.AddComponent(t);
            var prop = t.GetProperty("requiresDepthOption");
            if (prop != null) prop.SetValue(data, System.Enum.ToObject(prop.PropertyType, 1)); // CameraOverrideOption.On
        }

        [MenuItem(Menu + "Build Example Scene", priority = 2)]
        public static void Build()
        {
            string root = Root();
            if (root == null)
            {
                EditorUtility.DisplayDialog("Noise Library", "HienaNoise.hlsl was not found. Import the Noise Library sample first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string ex = root + "/Examples";
            string graphDir = ex + "/Shader Graphs";
            string matDir = ex + "/Materials";
            string meshDir = ex + "/Meshes";
            if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(ex, "Materials");
            if (!AssetDatabase.IsValidFolder(meshDir)) AssetDatabase.CreateFolder(ex, "Meshes");

            var mats = new Dictionary<string, Material>();
            var bad = new List<string>();
            foreach (string p in AssetDatabase.FindAssets("t:Shader", new[] { graphDir }).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".shadergraph")))
            {
                var sh = AssetDatabase.LoadAssetAtPath<Shader>(p);
                string name = Path.GetFileNameWithoutExtension(p);
                if (sh == null || ShaderUtil.ShaderHasError(sh)) bad.Add(name);
                string mp = matDir + "/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, mp); }
                else m.shader = sh;
                mats[name] = m;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.4f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.16f);

            var sun = new GameObject("Sun", typeof(Light));
            var l = sun.GetComponent<Light>();
            l.type = LightType.Directional; l.intensity = 1.2f; l.shadows = LightShadows.Soft;
            l.color = new Color(1f, 0.96f, 0.9f);
            sun.transform.rotation = Quaternion.Euler(45, -35, 0);

            var pad = Lit(new Color(0.18f, 0.18f, 0.2f), matDir, "Pad");
            var prop = Lit(new Color(0.55f, 0.55f, 0.58f), matDir, "Prop");
            var stem = Lit(new Color(0.9f, 0.86f, 0.75f), matDir, "Stem");
            var floor = Lit(new Color(0.1f, 0.1f, 0.11f), matDir, "Floor");

            var waterMesh = Grid(meshDir, "Grid 5m 120", 120, 5f);
            var terrainMesh = Grid(meshDir, "Grid 6m 160", 160, 6f);

            // name -> builder
            var stations = new List<(string name, System.Action<Transform, Material> make)>
            {
                ("Ground Fog", (t, m) => {
                    for (int i = 0; i < 6; i++) Prim(PrimitiveType.Cube, t, new Vector3(-1.6f + (i % 3) * 1.6f, 0.4f + (i * 0.37f % 0.6f), -1f + (i / 3) * 2f), new Vector3(0.6f, 0.8f + i * 0.15f, 0.6f), prop);
                    for (int i = 0; i < 4; i++) Prim(PrimitiveType.Quad, t, new Vector3(0, 0.15f + i * 0.3f, 0), new Vector3(5.5f, 5.5f, 1), m, Quaternion.Euler(90, 0, 0)).name = "Fog layer " + (i + 1);
                }),
                ("Lava", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 0.02f, 0), new Vector3(5, 5, 1), m, Quaternion.Euler(90, 0, 0))),
                ("Water", (t, m) => MeshObj("Water", waterMesh, t, new Vector3(0, 0.3f, 0), m)),
                ("Terrain", (t, m) => MeshObj("Terrain", terrainMesh, t, new Vector3(0, 0, 0), m)),
                ("Dissolve", (t, m) => Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.2f, 0), Vector3.one * 2f, m)),
                ("Marble", (t, m) => Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.2f, 0), Vector3.one * 2f, m)),
                ("Wood", (t, m) => Prim(PrimitiveType.Cube, t, new Vector3(0, 1f, 0), new Vector3(1.6f, 1.6f, 1.6f), m, Quaternion.Euler(0, 30, 0))),
                ("Cracked Mud", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 0.02f, 0), new Vector3(5, 5, 1), m, Quaternion.Euler(90, 0, 0))),
                ("Brick Wall", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 1.6f, 0.5f), new Vector3(4.5f, 3f, 1), m, Quaternion.Euler(0, 180, 0))),
                ("Hex Shield", (t, m) => {
                    Prim(PrimitiveType.Capsule, t, new Vector3(0, 1f, 0), Vector3.one, prop);
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.2f, 0), Vector3.one * 3f, m);
                }),
                ("Night Sky", (t, m) => Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.4f, 0), Vector3.one * 2.4f, m)),
                ("Rain Puddle", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 0.02f, 0), new Vector3(5, 5, 1), m, Quaternion.Euler(90, 0, 0))),
                ("PSX Dither Fade", (t, m) => Prim(PrimitiveType.Capsule, t, new Vector3(0, 1.1f, 0), Vector3.one, m)),
                ("Clouds", (t, m) => {
                    Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.6f, 0), new Vector3(0.3f, 0.6f, 0.3f), prop);
                    Prim(PrimitiveType.Quad, t, new Vector3(0, 2.6f, 0), new Vector3(5.5f, 5.5f, 1), m, Quaternion.Euler(90, 0, 0));
                }),
                ("Wobbly Mushroom", (t, m) => {
                    Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.6f, 0), new Vector3(0.5f, 0.6f, 0.5f), stem);
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.3f, 0), new Vector3(2.2f, 1.2f, 2.2f), m);
                }),
                ("Hologram", (t, m) => Prim(PrimitiveType.Capsule, t, new Vector3(0, 1.1f, 0), Vector3.one, m)),

                // ---- Tools set
                ("No-Tile Ground", (t, m) => {
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ex + "/Textures/Tiling Ground.png");
                    if (tex != null && m.HasProperty("_Texture")) { m.SetTexture("_Texture", tex); EditorUtility.SetDirty(m); }
                    Prim(PrimitiveType.Quad, t, new Vector3(0, 0.02f, 0), new Vector3(5, 5, 1), m, Quaternion.Euler(90, 0, 0));
                }),
                ("Snowy Rock", (t, m) => {
                    Prim(PrimitiveType.Sphere, t, new Vector3(-0.4f, 0.7f, 0.2f), new Vector3(2.6f, 1.8f, 2.2f), m, Quaternion.Euler(10, 20, -15));
                    Prim(PrimitiveType.Sphere, t, new Vector3(1.4f, 0.45f, -1f), new Vector3(1.4f, 1.1f, 1.3f), m, Quaternion.Euler(-20, 50, 10));
                    Prim(PrimitiveType.Cube, t, new Vector3(-1.5f, 0.5f, -1.4f), new Vector3(1.1f, 1.1f, 1.1f), m, Quaternion.Euler(25, 35, 15));
                }),
                ("Sunset Ramp", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 1.6f, 0.5f), new Vector3(4.5f, 3f, 1), m, Quaternion.Euler(0, 180, 0))),
                ("SDF Badge", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 1.7f, 0.5f), new Vector3(3.2f, 3.2f, 1), m, Quaternion.Euler(0, 180, 0))),
                ("Pebble Path", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 0.02f, 0), new Vector3(5, 5, 1), m, Quaternion.Euler(90, 0, 0))),
                ("Shoreline Foam", (t, m) => {
                    Prim(PrimitiveType.Cube, t, new Vector3(0, 0.15f, 0), new Vector3(5.6f, 0.3f, 5.6f), Lit(new Color(0.55f, 0.5f, 0.38f), matDir, "Sand"));
                    Prim(PrimitiveType.Sphere, t, new Vector3(-1f, 0.5f, 0.6f), new Vector3(1.6f, 1.2f, 1.4f), prop, Quaternion.Euler(0, 30, 0));
                    Prim(PrimitiveType.Sphere, t, new Vector3(1.3f, 0.4f, -0.8f), new Vector3(1.1f, 0.9f, 1.2f), prop);
                    Prim(PrimitiveType.Cube, t, new Vector3(0.6f, 0.3f, 1.5f), new Vector3(0.8f, 0.9f, 0.8f), prop, Quaternion.Euler(15, 40, 10));
                    Prim(PrimitiveType.Quad, t, new Vector3(0, 0.6f, 0), new Vector3(5.5f, 5.5f, 1), m, Quaternion.Euler(90, 0, 0)).name = "Water";
                }),
                ("Proximity Reveal", (t, m) => {
                    Prim(PrimitiveType.Quad, t, new Vector3(0, 0.02f, 0), new Vector3(5, 5, 1), m, Quaternion.Euler(90, 0, 0));
                    Prim(PrimitiveType.Cube, t, new Vector3(0, 0.75f, 0), new Vector3(1.5f, 1.5f, 1.5f), m);
                }),

                ("Snow Line", (t, m) => {
                    Prim(PrimitiveType.Cylinder, t, new Vector3(0, 1.4f, 0), new Vector3(1.2f, 1.4f, 1.2f), m);
                    Prim(PrimitiveType.Sphere, t, new Vector3(-1.4f, 0.5f, -0.8f), new Vector3(1.4f, 1.0f, 1.3f), m, Quaternion.Euler(10, 30, -10));
                    Prim(PrimitiveType.Sphere, t, new Vector3(1.5f, 0.4f, 0.6f), new Vector3(1.1f, 0.8f, 1.2f), m, Quaternion.Euler(-15, 60, 5));
                }),
                ("Toon Sky", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 1.6f, 0.5f), new Vector3(4.5f, 3f, 1), m, Quaternion.Euler(0, 180, 0))),
                ("SDF Signs", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 1.7f, 0.5f), new Vector3(3.2f, 3.2f, 1), m, Quaternion.Euler(0, 180, 0))),

                // ---- Shapes set
                ("Gear", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 1.7f, 0.5f), new Vector3(3.2f, 3.2f, 1), m, Quaternion.Euler(0, 180, 0))),
                ("Cooldown Ring", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 1.7f, 0.5f), new Vector3(3.2f, 3.2f, 1), m, Quaternion.Euler(0, 180, 0))),
                ("Embossed Emblem", (t, m) => {
                    Prim(PrimitiveType.Cube, t, new Vector3(0, 1.7f, 0.45f), new Vector3(3.6f, 3.6f, 0.15f), prop); // behind the quad (camera is at +Z)
                    Prim(PrimitiveType.Quad, t, new Vector3(0, 1.7f, 0.6f), new Vector3(3.4f, 3.4f, 1), m, Quaternion.Euler(0, 180, 0));
                }),
                ("Radar HUD", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 1.7f, 0.5f), new Vector3(3.2f, 3.2f, 1), m, Quaternion.Euler(0, 180, 0))),
                ("Kaleidoscope", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 1.7f, 0.5f), new Vector3(3.2f, 3.2f, 1), m, Quaternion.Euler(0, 180, 0))),

                // ---- Utility & Lighting set
                ("Toon Character", (t, m) => {
                    Prim(PrimitiveType.Capsule, t, new Vector3(0, 1f, 0), new Vector3(1f, 1f, 1f), m);
                    Prim(PrimitiveType.Sphere, t, new Vector3(0, 2.3f, 0), Vector3.one * 0.9f, m);
                    Prim(PrimitiveType.Sphere, t, new Vector3(1.6f, 0.5f, -0.6f), Vector3.one * 1f, m);
                    Prim(PrimitiveType.Cube, t, new Vector3(-1.6f, 0.5f, -0.4f), Vector3.one * 0.9f, m, Quaternion.Euler(0, 35, 0));
                }),
                ("Windy Grass", (t, m) => MeshObj("Grass", GrassPatch(meshDir, 900, 5.5f, 0.7f), t, Vector3.zero, m)),
                ("Billboard Sparkles", (t, m) => {
                    var rnd = new System.Random(3);
                    for (int i = 0; i < 14; i++)
                    {
                        var p = new Vector3((float)rnd.NextDouble() * 4.6f - 2.3f, 0.4f + (float)rnd.NextDouble() * 2.4f, (float)rnd.NextDouble() * 4.6f - 2.3f);
                        Prim(PrimitiveType.Quad, t, p, Vector3.one * (0.4f + (float)rnd.NextDouble() * 0.5f), m).name = "Sparkle";
                    }
                }),
                ("Conveyor and Fan", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 1.7f, 0.5f), new Vector3(3.2f, 3.2f, 1), m, Quaternion.Euler(0, 180, 0))),
                ("Retro Pixel Lava", (t, m) => Prim(PrimitiveType.Quad, t, new Vector3(0, 0.02f, 0), new Vector3(5, 5, 1), m, Quaternion.Euler(90, 0, 0))),
            };

            const int cols = 4;
            const float spacing = 8f;
            var world = new GameObject("Noise Examples").transform;
            int rows = (stations.Count + cols - 1) / cols;
            Prim(PrimitiveType.Plane, world, new Vector3(0, -0.01f, -spacing * (rows - 1) * 0.5f), new Vector3(cols * spacing / 10f + 1f, 1, rows * spacing / 10f + 1f), floor).name = "Floor";
            int idx = 0;
            foreach (var (name, make) in stations)
            {
                if (!mats.TryGetValue(name, out var mat)) { bad.Add(name + " (missing)"); continue; }
                int x = idx % cols, z = idx / cols;
                var st = new GameObject(name).transform;
                st.SetParent(world, false);
                st.localPosition = new Vector3((x - (cols - 1) * 0.5f) * spacing, 0, -z * spacing);
                Prim(PrimitiveType.Cube, st, new Vector3(0, -0.05f, 0), new Vector3(6f, 0.1f, 6f), pad).name = "Pad";
                make(st, mat);

                var label = new GameObject("Sign", typeof(TextMesh));
                label.transform.SetParent(st, false);
                label.transform.localPosition = new Vector3(0, 0.05f, 3.15f);
                label.transform.localRotation = Quaternion.Euler(60, 180, 0);
                var tm = label.GetComponent<TextMesh>();
                tm.text = name; tm.fontSize = 64; tm.characterSize = 0.06f;
                tm.anchor = TextAnchor.UpperCenter; tm.alignment = TextAlignment.Center; tm.color = Color.white;
                idx++;
            }

            var cam = new GameObject("Main Camera", typeof(Camera));
            cam.tag = "MainCamera";
            var c = cam.GetComponent<Camera>();
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0.12f, 0.13f, 0.15f);
            c.farClipPlane = 300f;
            // frame the whole grid: look at its centre from above and in front
            float depth = rows * spacing, width = cols * spacing;
            float dist = Mathf.Max(depth, width * 1.3f) * 1.2f;
            var centre = new Vector3(0, 0, -spacing * (rows - 1) * 0.5f);
            var rot = Quaternion.Euler(55, 180, 0);
            cam.transform.position = centre - rot * Vector3.forward * dist;
            RequireDepthTexture(cam); // Shoreline Foam reads the depth texture
            cam.transform.rotation = rot;
            c.fieldOfView = 55;

            AssetDatabase.SaveAssets();
            string scenePath = ex + "/Noise Examples.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[Noise Library] Example scene built: {idx} examples in {scenePath}" +
                      (bad.Count > 0 ? $". Problems: {string.Join(", ", bad)}" : ". No shader errors."));
        }
    }
}
#endif
