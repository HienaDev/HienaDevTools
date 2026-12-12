using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HienaDev.DevTools
{
    /// <summary>The model in the Face Painter: lit, turned with the mouse, with the faces of the pieces (and the one under
    /// the mouse) coloured over it.</summary>
    public class FacePainterView : IDisposable
    {
        PreviewRenderUtility m_Pru; Material m_Lit, m_Plain, m_Over, m_Hover;
        Vector2 m_Turn = new Vector2(35, 18); float m_Near = 1f; Vector2 m_Pan; Matrix4x4 m_Fit = Matrix4x4.identity;
        Vector2 m_Down; bool m_Dragging; int m_Button = -1;

        void Ensure()
        {
            if (m_Pru != null) return;
            m_Pru = new PreviewRenderUtility(); m_Pru.camera.fieldOfView = 30; m_Pru.camera.nearClipPlane = 0.02f; m_Pru.camera.farClipPlane = 100;
            m_Pru.camera.clearFlags = CameraClearFlags.SolidColor; m_Pru.camera.backgroundColor = new Color(0.09f, 0.095f, 0.115f, 1);
            var sh = Shader.Find("Universal Render Pipeline/Lit"); if (!sh) sh = Shader.Find("Standard");
            m_Lit = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            m_Plain = new Material(sh) { hideFlags = HideFlags.HideAndDontSave }; m_Plain.color = new Color(0.62f, 0.62f, 0.64f);
            if (m_Plain.HasProperty("_Smoothness")) { m_Plain.SetFloat("_Smoothness", 0.15f); m_Lit.SetFloat("_Smoothness", 0.15f); }
            m_Over = Overlay(); m_Hover = Overlay();
        }

        static Material Overlay()
        {
            var m = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Back); m.SetInt("_ZWrite", 0); m.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
            m.SetFloat("_ZBias", -2f); return m;
        }

        public enum Look { Result, Original, Pieces }

        /// <summary>Draws the model. <paramref name="meshes"/>: the mesh to show for each part (the original or the one with
        /// new UVs); <paramref name="texture"/>: the painting so far.</summary>
        public Texture Render(Rect r, FacePainterModel model, FacePainterSet set, Mesh[] meshes, Func<int, int, Material> materialFor, Look look, Mesh overlay, Mesh hover, Color hoverColour)
        {
            Ensure(); if (model == null || r.width < 4 || r.height < 4) return null;
            var b = model.bounds; float k = 2f / Mathf.Max(0.0001f, b.size.magnitude / 1.4f);
            m_Fit = Matrix4x4.Scale(Vector3.one * k) * Matrix4x4.Translate(-b.center);
            m_Pru.BeginPreview(r, GUIStyle.none);
            var cam = m_Pru.camera; float dist = 4.2f / m_Near;
            var turn = Quaternion.Euler(Mathf.Clamp(m_Turn.y, -89, 89), m_Turn.x, 0);
            var pan = turn * new Vector3(m_Pan.x, m_Pan.y, 0);
            cam.transform.position = pan + turn * new Vector3(0, 0, -dist); cam.transform.rotation = turn;
            m_Pru.lights[0].intensity = 1.25f; m_Pru.lights[0].color = Color.white; m_Pru.lights[0].transform.rotation = Quaternion.Euler(40, m_Turn.x + 35f, 0);
            m_Pru.lights[1].intensity = 0.55f; m_Pru.lights[1].color = new Color(0.7f, 0.78f, 1f); m_Pru.lights[1].transform.rotation = Quaternion.Euler(330, m_Turn.x + 210f, 0);
            m_Pru.ambientColor = new Color(0.32f, 0.33f, 0.36f);
            for (int pi = 0; pi < model.parts.Count && pi < set.parts.Count; pi++)
            {
                var mesh = meshes != null && pi < meshes.Length && meshes[pi] ? meshes[pi] : set.parts[pi].mesh; if (!mesh) continue;
                var at = m_Fit * set.parts[pi].at;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    Material m = look == Look.Pieces ? m_Plain : materialFor?.Invoke(pi, s);
                    m_Pru.DrawMesh(mesh, at, m ? m : m_Plain, s);
                }
            }
            if (overlay) m_Pru.DrawMesh(overlay, m_Fit, m_Over, 0);
            if (hover) { m_Hover.color = hoverColour; m_Pru.DrawMesh(hover, m_Fit, m_Hover, 0); }
            m_Pru.Render(true, true);
            return m_Pru.EndPreview();
        }

        /// <summary>The ray under the mouse, in the model's space.</summary>
        public Ray RayAt(Rect r, Vector2 mouse)
        {
            Ensure(); var cam = m_Pru.camera;
            var p = new Vector3((mouse.x - r.x) / r.width * cam.pixelWidth, (1 - (mouse.y - r.y) / r.height) * cam.pixelHeight, 0);
            var ray = cam.ScreenPointToRay(p); var inv = m_Fit.inverse;
            return new Ray(inv.MultiplyPoint3x4(ray.origin), inv.MultiplyVector(ray.direction).normalized);
        }

        public enum Did { Nothing, Moved, Clicked }

        /// <summary>2 when the last click was a double-click.</summary>
        public int Clicks { get; private set; }

        /// <summary>Left-drag or right-drag turns, middle-drag (or Alt+drag) moves, the wheel comes closer. A left click
        /// without dragging is a click.</summary>
        public Did Mouse(Rect r)
        {
            var e = Event.current; int id = GUIUtility.GetControlID("FacePainterView".GetHashCode(), FocusType.Passive);
            switch (e.type)
            {
                case EventType.MouseDown when r.Contains(e.mousePosition):
                    GUIUtility.hotControl = id; m_Down = e.mousePosition; m_Dragging = false; m_Button = e.button; Clicks = e.clickCount; e.Use(); break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    if ((e.mousePosition - m_Down).magnitude > 4) m_Dragging = true;
                    if (m_Dragging)
                    {
                        if (m_Button == 2 || e.alt) m_Pan += new Vector2(-e.delta.x, e.delta.y) * 0.006f / m_Near;
                        else m_Turn += new Vector2(e.delta.x, e.delta.y) * 0.45f;
                        e.Use(); return Did.Moved;
                    }
                    e.Use(); break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0; e.Use();
                    if (!m_Dragging && m_Button == 0) return Did.Clicked;
                    break;
                case EventType.ScrollWheel when r.Contains(e.mousePosition):
                    m_Near = Mathf.Clamp(m_Near * (e.delta.y > 0 ? 0.9f : 1.1f), 0.3f, 12f); e.Use(); return Did.Moved;
            }
            return Did.Nothing;
        }

        public void Reset() { m_Turn = new Vector2(35, 18); m_Near = 1; m_Pan = Vector2.zero; }

        /// <summary>Turns the camera to look straight at a face (given by its outward direction, in the model's space).</summary>
        public void LookAt(Vector3 normal)
        {
            var n = m_Fit.MultiplyVector(normal).normalized; if (n.sqrMagnitude < 0.5f) return;
            var q = Quaternion.LookRotation(-n, Mathf.Abs(n.y) > 0.95f ? Vector3.forward : Vector3.up); var eu = q.eulerAngles;
            float x = eu.x > 180 ? eu.x - 360 : eu.x; m_Turn = new Vector2(eu.y, x); m_Pan = Vector2.zero;
        }

        /// <summary>A mesh of some faces of the model (in the model's space), each coloured, to lay over it.</summary>
        public static Mesh FacesMesh(FacePainterModel model, IEnumerable<(Vector2Int face, Color colour)> faces, Mesh into = null)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            foreach (var (f, col) in faces)
            {
                if (f.x < 0 || f.x >= model.parts.Count) continue; var p = model.parts[f.x]; if (f.y < 0 || f.y >= p.Count) continue;
                for (int i = 0; i < 3; i++) { t.Add(v.Count); v.Add(p.P(f.y, i)); c.Add(col); }
            }
            var m = into ? into : new Mesh { hideFlags = HideFlags.HideAndDontSave };
            m.Clear(); m.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }

        public void Dispose()
        {
            m_Pru?.Cleanup(); m_Pru = null;
            foreach (var m in new[] { m_Lit, m_Plain, m_Over, m_Hover }) if (m) UnityEngine.Object.DestroyImmediate(m);
        }
    }
}
