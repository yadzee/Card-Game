using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Leafo.Modern2DBlurs.EditorTools
{
    internal sealed class BlurDocumentation : EditorWindow
    {
        const string LastPage = "Leafo.Modern2DBlurs.Documentation.LastPage";
        const string GuideGuid = "1051ac3075982d54fc08039aa11e7bf0";
        const string LensesGuid = "26e60a17a2b8e86d3e2e3c62bd57e4d3";
        readonly List<Page> pages = new List<Page>();
        Texture2D lensComparison;
        bool triedLenses, triedScenes;
        Texture2D sceneComparison;
        string search = string.Empty;
        int selected;
        Vector2 navScroll, bodyScroll;
        GUIStyle titleStyle, bodyStyle;

        sealed class Page
        {
            internal string category, title, body;
        }

        [MenuItem(BlurSetup.Menu + "Documentation")]
        public static void Open()
        {
            var window = GetWindow<BlurDocumentation>("Blur Documentation");
            window.minSize = new Vector2(420, 310);
            window.Show();
        }

        internal static void OpenTopic(string heading)
        {
            Open();
            var window = GetWindow<BlurDocumentation>();
            string topic = heading switch
            {
                "Sprite and layer depth" => "Blur background sprites",
                "Local blur zones" => "Blur a world-space zone",
                "Frosted panel" => "Blur behind a UI panel",
                "Individual UI graphics" => "Blur an individual UI image",
                "Five lenses" => "Blur types",
                _ => heading
            };
            int index = window.pages.FindIndex(item => item.title == topic);
            if (index >= 0) { window.search = ""; window.Select(index); }
        }

        void OnEnable()
        {
            lensComparison = null;
            triedLenses = false;
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(AssetDatabase.GUIDToAssetPath(GuideGuid));
            pages.Clear();
            if (!asset) return;
            Page page = null;
            var body = new StringBuilder();
            foreach (string raw in asset.text.Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.StartsWith("[") && line.EndsWith("]") && line.Contains(" | "))
                {
                    if (page != null) page.body = body.ToString().Trim();
                    string[] parts = line.Substring(1, line.Length - 2).Split('|');
                    page = new Page { category = parts[0].Trim(), title = parts[1].Trim() };
                    pages.Add(page);
                    body.Length = 0;
                }
                else body.AppendLine(line);
            }
            if (page != null) page.body = body.ToString().Trim();
            string bookmark = EditorPrefs.GetString(LastPage + ".Title", "");
            selected = Mathf.Max(0, pages.FindIndex(item => item.title == bookmark));
        }

        void OnProjectChange()
        {
            OnEnable();
            Repaint();
        }

        bool Matches(Page page)
        {
            if (string.IsNullOrWhiteSpace(search)) return true;
            return page.title.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                || page.category.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                || page.body.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void Select(int i)
        {
            selected = i;
            bodyScroll = Vector2.zero;
            EditorPrefs.SetString(LastPage + ".Title", pages[i].title);
            GUI.FocusControl(null);
        }

        void OnGUI()
        {
            BlurEditorUI.Header("Modern 2D Background Blurs Documentation", "Search the articles below.");
            if (pages.Count == 0) { EditorGUILayout.HelpBox("Import Documentation/Documentation.txt with the asset.", MessageType.Warning); return; }
            titleStyle ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 19, wordWrap = true };
            bodyStyle ??= new GUIStyle(EditorStyles.wordWrappedLabel) { fontSize = 13, richText = false };
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Find", GUILayout.Width(27));
                search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
                if (GUILayout.Button("Clear", EditorStyles.toolbarButton, GUILayout.Width(42))) search = "";
            }
            bool compact = position.width < 620;
            using (new EditorGUILayout.VerticalScope())
            {
                if (compact)
                {
                    using (var scroll = new EditorGUILayout.ScrollViewScope(navScroll, GUILayout.Height(88)))
                    { navScroll = scroll.scrollPosition; DrawNavigation(); }
                    DrawPage();
                }
                else
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (var scroll = new EditorGUILayout.ScrollViewScope(navScroll, GUILayout.Width(Mathf.Clamp(position.width * .30f, 180, 250))))
                        { navScroll = scroll.scrollPosition; DrawNavigation(); }
                        DrawPage();
                    }
                }
            }
        }

        GUIStyle navLink, navCurrent;

        void DrawNavigation()
        {
            navLink ??= new GUIStyle(EditorStyles.linkLabel) { wordWrap = true, alignment = TextAnchor.MiddleLeft };
            navCurrent ??= new GUIStyle(EditorStyles.boldLabel) { wordWrap = true };
            string last = null;
            bool any = false;
            for (int i = 0; i < pages.Count; i++)
            {
                Page page = pages[i];
                if (!Matches(page)) continue;
                any = true;
                if (page.category != last) { GUILayout.Space(7); GUILayout.Label(page.category, EditorStyles.miniBoldLabel); }
                last = page.category;
                if (selected == i) GUILayout.Label(page.title, navCurrent);
                else if (GUILayout.Button(page.title, navLink)) Select(i);
            }
            if (!any) GUILayout.Label("No matching topic.", EditorStyles.miniLabel);
        }

        static void Figure(ref Texture2D texture,ref bool attempted,string guid)
        {
            if (!attempted)
            {
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid));
                attempted = true;
            }
            if (!texture) return;
            var rect = GUILayoutUtility.GetAspectRect(texture.width / (float)texture.height);
            GUI.DrawTexture(rect,texture,ScaleMode.ScaleToFit);
            GUILayout.Space(7);
        }

        void DrawPage()
        {
            if (!Matches(pages[selected]))
            {
                int match = pages.FindIndex(Matches);
                if (match < 0) { GUILayout.Label("No articles match this search.", EditorStyles.wordWrappedLabel); return; }
                selected = match;
                bodyScroll = Vector2.zero;
            }
            Page page = pages[selected];
            using (var scroll = new EditorGUILayout.ScrollViewScope(bodyScroll))
            {
                bodyScroll = scroll.scrollPosition;
                GUILayout.Space(9);
                GUILayout.Label(page.category, EditorStyles.miniBoldLabel);
                GUILayout.Label(page.title, titleStyle);
                GUILayout.Space(8);
                if (page.title == "Blur types") Figure(ref lensComparison,ref triedLenses,LensesGuid);
                DrawArticle(page.body);
                GUILayout.Space(12);
            }
        }
        GUIStyle subheadingStyle, codeStyle, relatedStyle;
        void DrawArticle(string content)
        {
            subheadingStyle ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, wordWrap = true };
            relatedStyle ??= new GUIStyle(EditorStyles.linkLabel) { wordWrap = true };
            StringBuilder code = null;
            foreach (string raw in content.Split('\n'))
            {
                var line = raw.TrimEnd();
                if (line.StartsWith("```", StringComparison.Ordinal))
                {
                    if (code == null) code = new StringBuilder();
                    else { DrawCode(code.ToString().TrimEnd()); code = null; }
                    continue;
                }
                if (code != null) { code.AppendLine(raw); continue; }
                if (string.IsNullOrWhiteSpace(line)) { GUILayout.Space(6); continue; }
                if (line.StartsWith("## "))
                {
                    GUILayout.Space(5);
                    GUILayout.Label(line.Substring(3), subheadingStyle);
                }
                else if (line.StartsWith("See also: ", StringComparison.Ordinal))
                {
                    string title = line.Substring("See also: ".Length).Trim();
                    int index = pages.FindIndex(item => item.title == title);
                    if (index >= 0)
                    {
                        if (GUILayout.Button(title, relatedStyle)) Select(index);
                    }
                    else GUILayout.Label(line, bodyStyle);
                }
                else GUILayout.Label(line, bodyStyle);
            }
            if (code != null) DrawCode(code.ToString().TrimEnd());
        }

        void DrawCode(string content)
        {
            codeStyle ??= new GUIStyle(EditorStyles.textArea) { wordWrap = true, richText = false };
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("C#", EditorStyles.miniBoldLabel);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Copy code", EditorStyles.miniButton, GUILayout.Width(80)))
                        GUIUtility.systemCopyBuffer = content;
                }
                float navigation = position.width < 620 ? 0 : Mathf.Clamp(position.width * .30f, 180, 250);
                float width = Mathf.Max(100, position.width - navigation - 60);
                float height = codeStyle.CalcHeight(new GUIContent(content), width);
                EditorGUILayout.SelectableLabel(content, codeStyle, GUILayout.Height(height));
            }
        }
    }
}
