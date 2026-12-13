using UnityEditor;
using UnityEngine;

namespace Leafo.Modern2DBlurs.EditorTools
{
    internal abstract class BlurSurfaceEditor : Editor
    {
        protected abstract string Heading { get; }
        protected abstract string Detail { get; }
        protected abstract void Controls();
        protected SerializedProperty Prop(string name) => serializedObject.FindProperty(name);
        protected void Field(string name) => EditorGUILayout.PropertyField(Prop(name),true);
        protected void Lens(bool artwork = true) => BlurEditorUI.Lens(serializedObject,"",artwork);
        protected virtual string Topic => "Blur background sprites";
        public override void OnInspectorGUI()
        {
            BlurEditorUI.Header(Heading, Detail);
            serializedObject.Update();
            bool cached = false;
            foreach (var selected in targets)
                if (selected is ModernBlurSprite sprite && sprite.HasCachedSprite) cached = true;
            using (new EditorGUI.DisabledScope(cached)) Controls();
            if (serializedObject.ApplyModifiedProperties())
            {
                foreach (var selected in targets)
                    if (selected is ModernBlurLayers manager) manager.Refresh();
                BlurEditorUI.RepaintViews();
            }
            if (target is ModernBlurSprite) BlurSpriteBaker.Draw(targets);
            EditorGUILayout.Space(4);
            BlurEditorUI.Guide(Topic);
        }
    }

    [CustomEditor(typeof(ModernBlurSprite)), CanEditMultipleObjects]
    internal sealed class BlurSpriteEditor : BlurSurfaceEditor
    {
        protected override string Heading => "Modern Blur Sprite";
        protected override string Detail => "Filter the sprite while keeping its sorting and material.";
        protected override string Topic => "Blur one sprite";
        protected override void Controls()
        {
            using (BlurEditorUI.Body())
            {
                Lens();
                if (Prop("algorithm").hasMultipleDifferentValues || Prop("algorithm").enumValueIndex == (int)BlurAlgorithm.Directional)
                {
                    EditorGUILayout.PropertyField(Prop("continuousDirectional"), new GUIContent("Smooth Motion Blur", "Draw a continuous directional streak without rebaking the texture. Requires an unpacked, Full Rect sprite."));
                    if (targets.Length == 1 && Prop("continuousDirectional").boolValue)
                    {
                        var renderer = ((ModernBlurSprite)target).GetComponent<SpriteRenderer>();
                        if (!ModernBlurSprite.SupportsLiveSprite(renderer))
                            EditorGUILayout.HelpBox("This sprite uses baked fallback. For smooth blur on a moving sprite, set Mesh Type to Full Rect, disable Sprite Atlas packing and use a full-texture sprite.", MessageType.Warning);
                    }
                }
            }
        }
    }

    [CustomEditor(typeof(ModernBlurLayers)), CanEditMultipleObjects]
    internal sealed class BlurLayersEditor : BlurSurfaceEditor
    {
        protected override string Heading => "Modern Blur Layers";
        protected override string Detail => "Assign blur strength by sorting layer and draw order.";
        protected override void Controls()
        {
            if (BlurEditorUI.Section("layers.target","Sorting layers and intensity")) LayerRules();
            if (BlurEditorUI.Section("layers.lens","Layer lens",true))
                using (BlurEditorUI.Body()) Lens();
            if (BlurEditorUI.Section("layers.discovery","Renderer discovery",false))
            {
                EditorGUILayout.PropertyField(Prop("scope"), new GUIContent("Search Within", "Optional parent containing the sprites to blur. Empty searches this scene."));
                EditorGUILayout.PropertyField(Prop("includeTilemaps"), new GUIContent("Include Tilemaps", "Blur supported static TilemapRenderer artwork too."));
                EditorGUILayout.PropertyField(Prop("refreshInterval"), new GUIContent("Rescan Every (seconds)", "Check for added or moved objects at this interval. Use 0 for manual refresh only."));
                if (GUILayout.Button("Refresh Renderers"))
                    foreach (ModernBlurLayers layer in targets) layer.Refresh();
            }
        }

        void LayerRules()
        {
            if (targets.Length != 1) { Field("layers"); return; }
            var rules = Prop("layers");
            if (rules.arraySize == 0) EditorGUILayout.HelpBox("Add a layer, then choose the orders to soften.",MessageType.Info);
            string overlap = null;
            for (int i = 0; i < rules.arraySize; i++)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    var rule = rules.GetArrayElementAtIndex(i);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Rule " + (i+1),EditorStyles.miniBoldLabel);
                        GUILayout.FlexibleSpace();
                        using (new EditorGUI.DisabledScope(i == 0))
                            if (GUILayout.Button(new GUIContent("↑","Earlier priority"),EditorStyles.miniButtonLeft,GUILayout.Width(26)))
                            { rules.MoveArrayElement(i,i-1); break; }
                        using (new EditorGUI.DisabledScope(i+1 == rules.arraySize))
                            if (GUILayout.Button(new GUIContent("↓","Later priority"),EditorStyles.miniButtonMid,GUILayout.Width(26)))
                            { rules.MoveArrayElement(i,i+1); break; }
                        if (GUILayout.Button(new GUIContent("−","Remove rule"),EditorStyles.miniButtonRight,GUILayout.Width(26)))
                        { rules.DeleteArrayElementAtIndex(i); break; }
                    }
                    EditorGUILayout.PropertyField(rule,GUIContent.none,true);
                    if (overlap == null)
                    {
                        var manager = (ModernBlurLayers)target;
                        if (manager.layers != null && i < manager.layers.Count && manager.layers[i] != null)
                            for (int j = 0; j < i; j++)
                                if (Overlaps(manager.layers[j],manager.layers[i]))
                                { overlap = $"Rules {j+1} and {i+1} overlap. The earlier rule supplies the intensity in their shared range."; break; }
                    }
                }
            }
            if (overlap != null) EditorGUILayout.HelpBox(overlap,MessageType.Info);
            if (!GUILayout.Button("Add rule…")) return;
            var menu = new GenericMenu();
            var selected = (ModernBlurLayers)target;
            foreach (var layer in SortingLayer.layers)
            {
                int id = layer.id;
                var any = new GUIContent(layer.name + "/All orders");
                if (selected.layers != null && selected.layers.Exists(r => r != null && r.sortingLayerId == id && !r.useOrderRange))
                    menu.AddDisabledItem(any);
                else menu.AddItem(any,false,() => BlurSetupActions.EnsureRule(selected,id,false,0,0));
                menu.AddItem(new GUIContent(layer.name + "/Order range"),false,() =>
                {
                    int order = 0;
                    while (selected && selected.layers != null && selected.layers.Exists(r => r != null && r.sortingLayerId == id && r.useOrderRange && r.minOrder == order && r.maxOrder == order)) order++;
                    BlurSetupActions.EnsureRule(selected,id,true,order,order);
                });
            }
            menu.ShowAsContext();
        }

        static bool Overlaps(BlurLayerRule a, BlurLayerRule b)
        {
            if (a == null || b == null || a.sortingLayerId != b.sortingLayerId) return false;
            if (!a.useOrderRange || !b.useOrderRange) return true;
            return Mathf.Min(a.minOrder,a.maxOrder) <= Mathf.Max(b.minOrder,b.maxOrder) &&
                Mathf.Min(b.minOrder,b.maxOrder) <= Mathf.Max(a.minOrder,a.maxOrder);
        }

    }

    [CustomEditor(typeof(ModernBlurZone)), CanEditMultipleObjects]
    internal sealed class BlurZoneEditor : BlurSurfaceEditor
    {
        readonly BlurSharedLensGUI lens = new BlurSharedLensGUI();
        protected override string Heading => "Modern Blur Zone";
        protected override string Detail => "Place a masked effect over the completed scene.";
        protected override string Topic => "Local blur zones";
        protected override void Controls()
        {
            if (BlurEditorUI.Section("zone.shape","Shape and mask",true))
            {
                using var card = BlurEditorUI.Body();
                Field("shape");
                var shape = Prop("shape");
                bool sprite = shape.enumValueIndex == (int)BlurZoneShape.SpriteMask;
                if (shape.hasMultipleDifferentValues || sprite)
                {
                    Field("spriteMask");
                    if (shape.hasMultipleDifferentValues || !Prop("spriteMask").objectReferenceValue) Field("maskSprite");
                }
                if (shape.hasMultipleDifferentValues || shape.enumValueIndex == (int)BlurZoneShape.TextureMask) { Field("maskTexture"); Field("maskChannel"); }
                if (shape.hasMultipleDifferentValues || !sprite || !Prop("spriteMask").objectReferenceValue) Field("size");
                Field("feather");
                EditorGUILayout.PropertyField(Prop("order"),new GUIContent("Zone draw order","Sorts this overlay against other zones after all scene sprites have rendered."));
            }
            if (targets.Length == 1)
            {
                var zone = (ModernBlurZone)target;
                if (zone.shape == BlurZoneShape.TextureMask && !zone.maskTexture)
                    EditorGUILayout.HelpBox("Assign a mask texture for this zone to appear.", MessageType.Info);
                if (zone.shape == BlurZoneShape.SpriteMask && !(zone.spriteMask ? zone.spriteMask.sprite : zone.maskSprite))
                    EditorGUILayout.HelpBox("Assign a sprite or a scene SpriteMask with a sprite.", MessageType.Info);
                lens.Draw(zone);
            }
            if (BlurEditorUI.Section("zone.lens","Blur",true))
                using (BlurEditorUI.Body())
                {
                    Lens(false);
                    Field("pixelArt");
                    if (Prop("pixelArt").boolValue || Prop("pixelArt").hasMultipleDifferentValues) Field("pixelHeight");
                }
            if (BlurEditorUI.Section("zone.appearance","Appearance",false))
                using (BlurEditorUI.Body()) { Field("opacity"); Field("tint"); Field("noise"); }
        }

    }

    [CustomEditor(typeof(ModernBlurPanel)), CanEditMultipleObjects]
    internal sealed class BlurPanelEditor : BlurSurfaceEditor
    {
        readonly BlurSharedLensGUI lens = new BlurSharedLensGUI();
        protected override string Heading => "Modern Blur Panel";
        protected override string Detail => "Keep panel contents sharp over the blurred scene.";
        protected override string Topic => "Frosted panel";
        protected override void Controls()
        {
            if (BlurEditorUI.Section("panel.lens","Blur",true))
                using (BlurEditorUI.Body())
                {
                    Lens(false);
                    Field("pixelArt");
                    if (Prop("pixelArt").boolValue || Prop("pixelArt").hasMultipleDifferentValues) Field("pixelHeight");
                }
            if (BlurEditorUI.Section("panel.glass","Panel appearance",true))
            {
                using var card = BlurEditorUI.Body();
                Field("sourceCamera"); Field("maskSprite"); Field("m_Color"); Field("tintStrength"); Field("opacity"); Field("noise");
            }
            var panel = (ModernBlurPanel)target;
            var canvas = panel.GetComponentInParent<Canvas>(true);
            if (targets.Length == 1 && canvas && canvas.renderMode == RenderMode.WorldSpace)
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Draw order", SortingLayer.IDToName(canvas.sortingLayerID) + "  /  " + canvas.sortingOrder);
                    if (GUILayout.Button("Select Canvas", EditorStyles.miniButton, GUILayout.Width(93)))
                        Selection.activeGameObject = canvas.gameObject;
                }
            if (targets.Length == 1) lens.Draw(panel, panel.sourceCamera);
            if (BlurEditorUI.Section("panel.ui","uGUI options", false))
            {
                Field("m_Maskable"); Field("m_RaycastTarget"); Field("m_RaycastPadding");
            }
        }
    }

    [CustomPropertyDrawer(typeof(BlurLayerRule))]
    internal sealed class BlurLayerRuleDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            var use = property.FindPropertyRelative("useOrderRange");
            int rows = use.boolValue || use.hasMultipleDifferentValues ? 4 : 3;
            return rows * EditorGUIUtility.singleLineHeight + (rows-1) * EditorGUIUtility.standardVerticalSpacing;
        }

        public override void OnGUI(Rect r, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(r, label, property);
            r.height = EditorGUIUtility.singleLineHeight;
            var id = property.FindPropertyRelative("sortingLayerId");
            var intensity = property.FindPropertyRelative("intensity");
            var layers = SortingLayer.layers;
            bool missing = !SortingLayer.IsValid(id.intValue);
            int count = layers.Length + (missing ? 1 : 0);
            var names = new string[count];
            var values = new int[count];
            for (int i = 0; i < layers.Length; i++)
            {
                names[i] = layers[i].name;
                values[i] = layers[i].id;
            }
            if (missing)
            {
                names[count - 1] = "Missing layer (" + id.intValue + ")";
                values[count - 1] = id.intValue;
            }
            EditorGUI.showMixedValue = id.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            int next = EditorGUI.IntPopup(r, "Sorting Layer", id.intValue, names, values);
            if (EditorGUI.EndChangeCheck()) id.intValue = next;
            EditorGUI.showMixedValue = false;
            r.y += r.height + EditorGUIUtility.standardVerticalSpacing;
            var range = property.FindPropertyRelative("useOrderRange");
            EditorGUI.PropertyField(r,range,new GUIContent("Use Order Range", "Only blur objects between the two Order in Layer values, inclusive."));
            r.y += r.height + EditorGUIUtility.standardVerticalSpacing;
            if (range.boolValue || range.hasMultipleDifferentValues)
            {
                var area = EditorGUI.PrefixLabel(r,new GUIContent("Order From / To", "Inclusive Order in Layer values. Used only when Use Order Range is enabled."));
                float gap = 8;
                float width = (area.width - gap) * .5f;
                EditorGUI.PropertyField(new Rect(area.x,area.y,width,area.height),property.FindPropertyRelative("minOrder"),GUIContent.none);
                EditorGUI.PropertyField(new Rect(area.x+width+gap,area.y,width,area.height),property.FindPropertyRelative("maxOrder"),GUIContent.none);
                r.y += r.height + EditorGUIUtility.standardVerticalSpacing;
            }
            EditorGUI.PropertyField(r,intensity,new GUIContent("Blur Strength", "0 leaves this layer sharp; 1 uses the full Blur Radius."));
            EditorGUI.EndProperty();
        }
    }
}
