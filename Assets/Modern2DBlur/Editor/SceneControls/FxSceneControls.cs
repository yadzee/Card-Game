using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;

[assembly: InternalsVisibleTo("Leafo.Modern2DBlurs.SceneControls.EditModeTests")]

namespace Leafo.Modern2DBlurs.SceneEditing
{
    // Each installed package registers just its own components. No assembly scanning or scene searches.
    [InitializeOnLoad]
    public static class FxSceneControls
    {
        const string Pref = "Leafo.Modern2DBlurs.SceneControls.Enabled";
        sealed class Binding
        {
            internal string label;
            internal Action<SerializedObject> fields;
            internal Action<Component> handles;
        }

        static readonly Dictionary<Type, Binding> bindings = new Dictionary<Type, Binding>();
        static readonly List<MonoBehaviour> candidates = new List<MonoBehaviour>(8);
        static readonly List<Component> effects = new List<Component>(4);
        static readonly List<string> names = new List<string>(4);
        static Component selected;
        static SpriteRenderer plain;
        static string[] choices = Array.Empty<string>();
        static bool enabled = EditorPrefs.GetBool(Pref, true);
        static bool dirty = true;
        static GameObject lastObject;
        static readonly List<UnityEngine.Object> editTargets = new List<UnityEngine.Object>();

        static FxSceneControls()
        {
            Selection.selectionChanged += Invalidate;
            Undo.undoRedoPerformed += Invalidate;
            EditorApplication.hierarchyChanged += Invalidate;
            SceneView.duringSceneGui += DuringScene;
        }

        public static void Register<T>(string label, Action<SerializedObject> fields, Action<T> handles = null) where T : MonoBehaviour
        {
            bindings[typeof(T)] = new Binding { label = label, fields = fields,
                handles = handles == null ? null : (Action<Component>)(c => handles((T)c)) };
            dirty = true;
        }

        static void Invalidate() { dirty = true; SceneView.RepaintAll(); }

        static GameObject Target()
        {
            var go = Selection.activeGameObject;
            foreach (var candidate in Selection.gameObjects)
                if (!candidate.scene.IsValid() || EditorUtility.IsPersistent(candidate) ||
                    (candidate.hideFlags & HideFlags.NotEditable) != 0) return null;
            return go && go.scene.IsValid() && !EditorUtility.IsPersistent(go) && (go.hideFlags & HideFlags.NotEditable) == 0 ? go : null;
        }

        internal static void Refresh(bool layout = false)
        {
            var go = Target();
            if (!dirty && go == lastObject && !layout) return;
            dirty = false;
            lastObject = go;
            effects.Clear();
            plain = null;
            if (go)
            {
                go.GetComponents(candidates);
                foreach (var c in candidates)
                    if (c && (c.hideFlags & HideFlags.NotEditable) == 0 && bindings.ContainsKey(c.GetType())) effects.Add(c);
                effects.RemoveAll(effect => !HasComponentOnAll(effect.GetType()));
                if (effects.Count == 0 && !(go.transform is RectTransform) && HasComponentOnAll(typeof(SpriteRenderer)))
                    go.TryGetComponent(out plain);
            }
            if (!selected || !effects.Contains(selected)) selected = effects.Count == 0 ? null : effects[0];
            bool renamed = choices.Length != effects.Count;
            names.Clear();
            for (int i = 0; i < effects.Count; i++)
            {
                string label = bindings[effects[i].GetType()].label;
                names.Add(label);
                if (!renamed && choices[i] != label) renamed = true;
            }
            if (renamed) choices = names.ToArray();
        }

        static bool HasComponentOnAll(Type type)
        {
            foreach (var go in Selection.gameObjects)
            {
                var component = go.GetComponent(type);
                if (!component || (component.hideFlags & HideFlags.NotEditable) != 0) return false;
            }
            return Selection.gameObjects.Length > 0;
        }

        internal static Component ActiveEffect { get { Refresh(); return selected; } }

        internal static void SelectEffect(int index)
        {
            if ((uint)index >= (uint)effects.Count) return;
            selected = effects[index];
            SceneView.RepaintAll();
        }

        internal static bool ShowPanel
        {
            get { if (!enabled) return false; Refresh(); return selected || (plain && plain.sprite); }
        }

        static void DuringScene(SceneView view)
        {
            if (!enabled || !view.drawGizmos || view != SceneView.lastActiveSceneView) return;
            Refresh(Event.current.type == EventType.Layout);
            if ((Event.current.alt || Tools.viewToolActive) && GUIUtility.hotControl == 0) return;
            if (Selection.gameObjects.Length > 1) return;
            if (selected) bindings[selected.GetType()].handles?.Invoke(selected);
        }

        // Existing Range drawers supply the same limits, precision and context menus as the Inspector.
        public static void Field(SerializedObject data, string path, string label)
        {
            EditorGUILayout.PropertyField(data.FindProperty(path), new GUIContent(label), false);
        }

        internal static void DrawPanel()
        {
            Refresh();
            bool artworkOnly = !selected;
            if (artworkOnly && (!plain || !plain.sprite)) return;
            int index = effects.IndexOf(selected);
            if (effects.Count > 1)
            {
                int next = EditorGUILayout.Popup(index, choices);
                if (next != index && next >= 0)
                {
                    SelectEffect(next); GUI.FocusControl(null);
                    GUIUtility.ExitGUI(); // The new component may have a different number of controls.
                }
            }
            else GUILayout.Label(artworkOnly ? "Sprite" : choices[0], EditorStyles.miniBoldLabel);

            float width = EditorGUIUtility.labelWidth;
            try
            {
                EditorGUIUtility.labelWidth = 106;
                editTargets.Clear();
                Type type = artworkOnly ? typeof(SpriteRenderer) : selected.GetType();
                foreach (var go in Selection.gameObjects)
                {
                    var component = go.GetComponent(type);
                    if (component) editTargets.Add(component);
                }
                if (editTargets.Count == 0) return;
                if (editTargets.Count > 1) GUILayout.Label(editTargets.Count + " selected objects", EditorStyles.miniLabel);
                using var data = new SerializedObject(editTargets.ToArray());
                data.Update();
                if (artworkOnly)
                {
                    var p = data.FindProperty("m_Color");
                    Color tint = p.colorValue;
                    EditorGUI.showMixedValue = p.hasMultipleDifferentValues;
                    EditorGUI.BeginChangeCheck();
                    float opacity = EditorGUILayout.Slider("Opacity", tint.a, 0f, 1f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        // Preserve every renderer's RGB when changing only their shared opacity.
                        foreach (var item in editTargets)
                        {
                            using var single = new SerializedObject(item);
                            single.Update();
                            var color = single.FindProperty("m_Color");
                            var value = color.colorValue; value.a = opacity; color.colorValue = value;
                            single.ApplyModifiedProperties();
                        }
                        data.Update();
                    }
                    EditorGUI.showMixedValue = false;

                }
                else bindings[selected.GetType()].fields(data);
                if (data.ApplyModifiedProperties())
                {
                    EditorApplication.QueuePlayerLoopUpdate();
                    SceneView.RepaintAll();
                }
            }
            finally { EditorGUIUtility.labelWidth = width; }
        }
    }

    [Overlay(typeof(SceneView), "Leafo.Modern2DBlurs.SceneControls", "Blur Controls", true,
        defaultDockZone = DockZone.RightColumn, defaultDockPosition = DockPosition.Bottom)]
    internal sealed class FxSelectionOverlay : IMGUIOverlay, ITransientOverlay
    {
        public bool visible => SceneView.lastActiveSceneView && SceneView.lastActiveSceneView.drawGizmos && FxSceneControls.ShowPanel;
        public override void OnGUI()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(264))) FxSceneControls.DrawPanel();
        }
    }
}
