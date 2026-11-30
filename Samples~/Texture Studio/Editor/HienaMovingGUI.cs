using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HienaDev.DevTools
{
    /// <summary>The inspector for HienaDev/Moving materials: laid out like URP's Lit (surface, then the usual maps), then
    /// only the effects that are on, open. The effects that are off sit folded in one list, one click to switch any on.</summary>
    public class HienaMovingGUI : ShaderGUI
    {
        // each effect: its switch, and the settings it shows when it's on
        static readonly Dictionary<string, string[]> Settings = new Dictionary<string, string[]>
        {
            { "_SCROLL", new[] { "_Scroll", "_DetailMap", "_DetailMix" } }, { "_FLIPBOOK", new[] { "_Grid", "_FPS", "_FlipBlend" } }, { "_FLOW", new[] { "_FlowMap", "_FlowSpeed", "_FlowStrength" } },
            { "_PULSE", new[] { "_PulseSpeed", "_PulseMin" } }, { "_DISSOLVE", new[] { "_Dissolve", "_DissolveScale", "_DissolveEdge", "_DissolveEdgeColor", "_DissolveLoop" } },
            { "_HOLO", new[] { "_HoloColor", "_HoloLines", "_HoloSpeed", "_HoloFlicker" } }, { "_WIND", new[] { "_Wind" } }, { "_WAVES", new[] { "_Waves" } }, { "_RIM", new[] { "_RimColor", "_RimPower" } },
            { "_TOON", new[] { "_ToonSteps" } }, { "_HUE", new[] { "_HueSpeed" } }, { "_WOBBLE", new[] { "_Wobble", "_WobbleCrunch", "_WobbleWrap" } }, { "_BILLBOARD", new string[0] },
            { "_TURN", new[] { "_Turn", "_TurnSpeed", "_TurnScale", "_TurnSlide", "_TurnPivot", "_TurnRepeat", "_TurnTrail", "_TurnTrailFade", "_TurnTrailStrength", "_TurnTrailGlow" } },
            { "_FILL", new[] { "_Fill", "_FillMode", "_FillBackwards", "_FillSoft", "_FillEdgeColor", "_FillEmpty" } },
            { "_RADAR", new[] { "_RadarColor", "_RadarSpeed", "_RadarTrail", "_RadarLine", "_PingMap", "_PingColor", "_PingFade" } },
            { "_FLAG", new[] { "_Flag", "_FlagShade" } },
            { "_LAYERS", new[] { "_UseUp", "_UpMap", "_UpColor", "_UpAmount", "_UpOnlyAbove", "_UpFromY", "_UseHigh", "_HighMap", "_HighColor", "_HighY", "_UseLow", "_LowMap", "_LowColor", "_LowY", "_LayerBlend", "_LayerNoise", "_LayerNoiseSize" } },
        };
        static readonly string[] Surfaces = { "Solid", "Cut-out", "See-through", "Glow (add)" };
        static bool s_ShowOff;

        public override void OnGUI(MaterialEditor ed, MaterialProperty[] props)
        {
            var m = (Material)ed.target; MaterialProperty P(string n) => FindProperty(n, props, false);
            void Draw(string n, string label = null) { var p = P(n); if (p != null) ed.ShaderProperty(p, label ?? p.displayName); }
            var head = new GUIStyle(EditorStyles.boldLabel) { fontSize = 11 };

            // ---- surface
            EditorGUILayout.LabelField("SURFACE", head);
            int surf = Mathf.RoundToInt(m.GetFloat("_Surface")); EditorGUI.BeginChangeCheck(); surf = EditorGUILayout.Popup(new GUIContent("Drawn as", "Solid, cut-out (hard holes), see-through (transparent), or glow (adds light)"), surf, Surfaces);
            if (EditorGUI.EndChangeCheck()) foreach (Material t in ed.targets) { Undo.RecordObject(t, "Surface"); TextureStudioWindow.Blend(t, surf); }
            if (surf == 1) Draw("_Cutoff", "Cut-out at"); if (surf == 2) Draw("_DarkClear", "Black is see-through");
            bool both = m.GetFloat("_Cull") < 0.5f; EditorGUI.BeginChangeCheck(); both = EditorGUILayout.Toggle(new GUIContent("Both sides", "Seen from behind too (leaves, cloth, glass)"), both); if (EditorGUI.EndChangeCheck()) foreach (Material t in ed.targets) { Undo.RecordObject(t, "Sides"); t.SetFloat("_Cull", both ? 0 : 2); }
            Draw("_Unlit", "Unlit (ignores lights)");

            // ---- the usual maps, like URP's Lit
            EditorGUILayout.Space(4); EditorGUILayout.LabelField("MAPS", head);
            ed.TexturePropertySingleLine(new GUIContent("Colour", "The texture and its colour (alpha: see-through)"), P("_BaseMap"), P("_BaseColor"));
            ed.TextureScaleOffsetProperty(P("_BaseMap"));
            if (!m.IsKeywordEnabled("_UNLIT"))
            {
                ed.TexturePropertySingleLine(new GUIContent("Normal map", "Bumps for the light"), P("_BumpMap"), m.GetTexture("_BumpMap") ? P("_BumpScale") : null);
                ed.TexturePropertySingleLine(new GUIContent("Metallic", "Metallic in red, smoothness in alpha (like URP's Lit)"), P("_MetallicGlossMap"), m.GetTexture("_MetallicGlossMap") ? null : P("_Metallic"));
                Draw("_Smoothness", "Smoothness");
                ed.TexturePropertySingleLine(new GUIContent("Occlusion", "Dark creases (green channel)"), P("_OcclusionMap"), m.GetTexture("_OcclusionMap") ? P("_OcclusionStrength") : null);
            }
            bool emis = m.IsKeywordEnabled("_EMISSION") || m.IsKeywordEnabled("_PULSE"); EditorGUI.BeginChangeCheck(); emis = EditorGUILayout.Toggle(new GUIContent("Emission", "Gives light: the glow map times the glow colour (Pulse makes it beat)"), emis);
            if (EditorGUI.EndChangeCheck()) foreach (Material t in ed.targets) { Undo.RecordObject(t, "Emission"); Key(t, "_EMISSION", "_UseEmission", emis); if (emis && t.GetColor("_EmissionColor").maxColorComponent <= 0) t.SetColor("_EmissionColor", Color.white); }
            if (emis) { EditorGUI.indentLevel++; ed.TexturePropertyWithHDRColor(new GUIContent("Glow map", "White glows (empty: all of it)"), P("_EmissionMap"), P("_EmissionColor"), false); EditorGUI.indentLevel--; }

            // ---- the effects that are on, open
            EditorGUILayout.Space(6); EditorGUILayout.LabelField("EFFECTS", head); int on = 0;
            foreach (var f in TextureStudioWindow.ShFx)
            {
                if (f.kw == "_UNLIT" || !m.IsKeywordEnabled(f.kw)) continue; on++;
                var r = EditorGUILayout.GetControlRect(); EditorGUI.DrawRect(new Rect(r.x - 2, r.y, r.width + 4, r.height), new Color(0.3f, 0.75f, 1f, 0.12f));
                bool keep = EditorGUI.ToggleLeft(r, new GUIContent(f.name, f.tip), true, EditorStyles.boldLabel); if (!keep) { foreach (Material t in ed.targets) { Undo.RecordObject(t, "Effect"); Key(t, f.kw, f.prop, false); } GUIUtility.ExitGUI(); }
                if (Settings.TryGetValue(f.kw, out var list)) { EditorGUI.indentLevel++; foreach (var n in list) Draw(n); EditorGUI.indentLevel--; }
                EditorGUILayout.Space(2);
            }
            if (on == 0) EditorGUILayout.LabelField("None on.", EditorStyles.miniLabel);
            // ---- the ones that are off, folded away
            var off = TextureStudioWindow.ShFx.Where(f => f.kw != "_UNLIT" && !m.IsKeywordEnabled(f.kw)).ToList();
            s_ShowOff = EditorGUILayout.Foldout(s_ShowOff, "Add an effect (" + off.Count + ")", true);
            if (s_ShowOff) { EditorGUI.indentLevel++; foreach (var f in off) if (EditorGUILayout.ToggleLeft(new GUIContent(f.name, f.tip), false)) { foreach (Material t in ed.targets) { Undo.RecordObject(t, "Effect"); Key(t, f.kw, f.prop, true); } GUIUtility.ExitGUI(); } EditorGUI.indentLevel--; }

            EditorGUILayout.Space(6); ed.RenderQueueField(); ed.EnableInstancingField(); ed.DoubleSidedGIField();
            foreach (Material t in ed.targets) Sync(t);
        }

        static void Key(Material m, string kw, string prop, bool on) { if (on) m.EnableKeyword(kw); else m.DisableKeyword(kw); if (prop != null && m.HasProperty(prop)) m.SetFloat(prop, on ? 1 : 0); EditorUtility.SetDirty(m); }
        /// <summary>The map switches follow the maps: a normal map on turns normal mapping on, and so on.</summary>
        public static void Sync(Material m)
        {
            void K(string kw, bool on) { if (m.IsKeywordEnabled(kw) != on) { if (on) m.EnableKeyword(kw); else m.DisableKeyword(kw); EditorUtility.SetDirty(m); } }
            if (m.HasProperty("_BumpMap")) K("_NORMALMAP", m.GetTexture("_BumpMap")); if (m.HasProperty("_MetallicGlossMap")) K("_METALLICGLOSSMAP", m.GetTexture("_MetallicGlossMap"));
        }
        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            // coming from URP Lit / Unlit (or Standard): keep the texture, colour, maps and how it's drawn
            Texture main = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
            Color col = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white; float surface = material.HasProperty("_Surface") ? material.GetFloat("_Surface") : 0, clip = material.HasProperty("_AlphaClip") ? material.GetFloat("_AlphaClip") : 0;
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            if (main) material.SetTexture("_BaseMap", main); material.SetColor("_BaseColor", col);
            TextureStudioWindow.Blend(material, surface > 0.5f ? 2 : clip > 0.5f ? 1 : 0); Sync(material);
        }
    }
}
