using System;
using UnityEditor;
using UnityEngine;

namespace Leafo.Modern2DBlurs.EditorBranding
{
    // Editor-only. This header has no runtime dependencies and is safe to ship in each asset.
    public static class LeafoBrandHeader
    {
        const string SettingsGuid = "997fb673e9785db2b241ec5fed4b816f";
        const string MascotGuid = "30b983477ec150c99ecb36e77ec40b9b";
        const string DiscordGuid = "30e8bb8c40a55f088ddbbbc2282158e6";
        const string DefaultSite = "https://leafoassets.com/";
        const string DefaultDiscord = "https://discord.gg/bHNQtaFvPQ";

        static LeafoBrandHeaderSettings settings;
        static Texture2D panelTexture, portraitTexture, buttonTexture, buttonHoverTexture;
        static GUIStyle panelStyle, portraitStyle, buttonStyle, buttonHoverStyle;
        static GUIStyle titleStyle, titleCompactStyle, titleTinyStyle, studioStyle, studioCompactStyle, studioTinyStyle;
        static GUIStyle subtitleStyle, subtitleCompactStyle, helpStyle, discordStyle, discordCompactStyle, discordTinyStyle;

        internal static LeafoBrandHeaderSettings SettingsAsset
        {
            get
            {
                if (!settings)
                {
                    string path = AssetDatabase.GUIDToAssetPath(SettingsGuid);
                    if (!string.IsNullOrEmpty(path))
                        settings = AssetDatabase.LoadAssetAtPath<LeafoBrandHeaderSettings>(path);
                }
                return settings;
            }
        }

        static LeafoBrandHeader()
        {
            AssemblyReloadEvents.beforeAssemblyReload += ReleaseResources;
            EditorApplication.quitting += ReleaseResources;
        }

        public static void Draw(string product, bool compact = false)
        {
            EnsureStyles();
            var cfg = SettingsAsset;
            bool small = compact || (cfg && cfg.compactByDefault) || EditorGUIUtility.currentViewWidth < 555f;
            var area = GUILayoutUtility.GetRect(0f, small ? 64f : 86f, GUILayout.ExpandWidth(true));
            GUILayout.Space(3f);
            small = small || area.width < 555f;
            var layout = CalculateLayout(area, small);

            // Draw controls on every IMGUI event; otherwise button control IDs can shift.
            Paint(layout, product, cfg);

            string website = cfg && !string.IsNullOrWhiteSpace(cfg.websiteUrl) ? cfg.websiteUrl : DefaultSite;
            string discord = cfg && !string.IsNullOrWhiteSpace(cfg.discordUrl) ? cfg.discordUrl : DefaultDiscord;
            EditorGUIUtility.AddCursorRect(layout.Portrait, MouseCursor.Link);
            EditorGUIUtility.AddCursorRect(layout.Brand, MouseCursor.Link);
            EditorGUIUtility.AddCursorRect(layout.Support, MouseCursor.Link);

            // All three controls run on every GUI event to keep IMGUI control IDs stable.
            bool mascotClicked = GUI.Button(layout.Portrait, new GUIContent("", "Leafo Studios website"), GUIStyle.none);
            bool brandClicked = GUI.Button(layout.Brand, new GUIContent("", "Leafo Studios website"), GUIStyle.none);
            bool discordClicked = GUI.Button(layout.Support, new GUIContent("", "Leafo Studios Discord"), GUIStyle.none);
            if (mascotClicked || brandClicked) Application.OpenURL(website);
            if (discordClicked) Application.OpenURL(discord);
        }

        internal struct HeaderLayout
        {
            public Rect Area;
            public Rect Portrait;
            public Rect Brand;
            public Rect Support;
            public Rect Divider;
            public bool Compact;
        }

        // Separated from painting so widths can be checked without opening an Inspector.
        internal static HeaderLayout CalculateLayout(Rect area, bool compact)
        {
            float pad = compact ? (area.width < 300f ? 6f : 8f) : 9f;
            float portraitSize = compact ? (area.width < 300f ? 32f : 44f) : 66f;
            float rightWidth;
            if (!compact) rightWidth = Mathf.Clamp(area.width * 0.32f, 160f, 214f);
            else if (area.width < 300f) rightWidth = Mathf.Clamp(area.width * 0.33f, 78f, 91f);
            else rightWidth = Mathf.Clamp(area.width * 0.31f, 96f, 133f);

            float rightHeight = compact ? (area.width < 300f ? 38f : 47f) : 65f;
            float rightX = area.xMax - pad - rightWidth;
            var portrait = new Rect(area.x + pad, area.center.y - portraitSize * 0.5f, portraitSize, portraitSize);
            float brandX = portrait.xMax + (compact ? 7f : 12f);
            float brandRight = rightX - (compact ? 6f : 14f);
            return new HeaderLayout
            {
                Area = area,
                Portrait = portrait,
                Brand = new Rect(brandX, area.y + 4f, Mathf.Max(0f, brandRight - brandX), area.height - 8f),
                Support = new Rect(rightX, area.center.y - rightHeight * 0.5f, rightWidth, rightHeight),
                Divider = compact ? new Rect(0f, 0f, 0f, 0f) : new Rect(rightX - 12f, area.y + 13f, 1f, area.height - 26f),
                Compact = compact
            };
        }

        static void Paint(HeaderLayout l, string product, LeafoBrandHeaderSettings cfg)
        {
            Color oldColor = GUI.color;
            GUI.color = Color.white;
            try
            {
                GUI.Box(l.Area, GUIContent.none, panelStyle);
                GUI.Box(l.Portrait, GUIContent.none, portraitStyle);

                var mascot = cfg && cfg.mascot ? cfg.mascot : LoadTexture(MascotGuid);
                if (mascot)
                {
                    var imageRect = new Rect(l.Portrait.x + 2f, l.Portrait.y + 2f,
                        l.Portrait.width - 4f, l.Portrait.height - 4f);
                    GUI.DrawTexture(imageRect, mascot, ScaleMode.ScaleToFit, true);
                }

                if (!l.Compact)
                {
                    var lineColor = new Color(.33f, .41f, .45f);
                    EditorGUI.DrawRect(l.Divider, lineColor);
                    Label(l.Brand, 5f, 31f, "LEAFO", titleStyle);
                    Label(l.Brand, 37f, 13f, "S T U D I O S", studioStyle);
                    Label(l.Brand, 57f, 17f, product ?? "", subtitleStyle);
                }
                else
                {
                    bool tiny = l.Area.width < 300f;
                    Label(l.Brand, tiny ? 7f : 4f, 26f, "LEAFO", tiny ? titleTinyStyle : titleCompactStyle);
                    Label(l.Brand, tiny ? 30f : 26f, 12f, "S T U D I O S", tiny ? studioTinyStyle : studioCompactStyle);
                    // The full name remains available through the label tooltip.
                    if (l.Brand.width > 65f)
                    {
                        string subtitle = product ?? "";
                        if (subtitle.StartsWith("Modern 2D ", StringComparison.Ordinal))
                            subtitle = subtitle.Substring("Modern 2D ".Length);
                        GUI.Label(new Rect(l.Brand.x, l.Area.y + 43f, l.Brand.width, 14f),
                            new GUIContent(subtitle, product), subtitleCompactStyle);
                    }
                }

                // A visible hover underline makes the brand link discoverable.
                if (l.Brand.Contains(Event.current.mousePosition))
                {
                    EditorGUI.DrawRect(new Rect(l.Brand.x, l.Brand.y + (l.Compact ? 27f : 33f),
                        Mathf.Min(l.Brand.width, l.Compact ? 55f : 82f), 1.5f), new Color(.42f, .84f, .82f));
                }
                bool hover = l.Support.Contains(Event.current.mousePosition);
                GUI.Box(l.Support, GUIContent.none, hover ? buttonHoverStyle : buttonStyle);
                var discordIcon = cfg && cfg.discordIcon ? cfg.discordIcon : LoadTexture(DiscordGuid);
                bool tight = l.Compact && l.Support.width < 110f;
                float logoWidth = l.Compact ? (tight ? 18f : 25f) : 36f;
                float logoHeight = logoWidth * (400f / 528f); // Source Discord icon is not square.
                var logo = new Rect(l.Support.xMax - (tight ? 8f : l.Compact ? 9f : 12f) - logoWidth,
                    l.Support.center.y - logoHeight * 0.5f, logoWidth, logoHeight);
                if (discordIcon) GUI.DrawTexture(logo, discordIcon, ScaleMode.ScaleToFit, true);

                float left = l.Support.x + (tight ? 6f : l.Compact ? 8f : 12f);
                float available = Mathf.Max(0f, logo.x - left - (tight ? 3f : l.Compact ? 5f : 10f));
                if (l.Compact)
                    GUI.Label(new Rect(left, l.Support.center.y - 12f, available, 25f),
                        cfg && !string.IsNullOrWhiteSpace(cfg.discordLabel) ? cfg.discordLabel : "Discord",
                        tight ? discordTinyStyle : discordCompactStyle);
                else
                {
                    GUI.Label(new Rect(left, l.Support.y + 6f, available, 31f),
                        cfg && !string.IsNullOrWhiteSpace(cfg.supportLine) ? cfg.supportLine : "Need help or want a feature?",
                        helpStyle);
                    GUI.Label(new Rect(left, l.Support.y + 41f, available, 19f),
                        cfg && !string.IsNullOrWhiteSpace(cfg.discordLabel) ? cfg.discordLabel : "Discord",
                        discordStyle);
                }
            }
            finally { GUI.color = oldColor; }
        }

        static void Label(Rect brand, float top, float height, string value, GUIStyle style)
        {
            GUI.Label(new Rect(brand.x, brand.y - 4f + top, brand.width, height), value, style);
        }

        static Texture2D LoadTexture(string guid)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void EnsureStyles()
        {
            if (panelStyle != null) return;
            panelTexture = RoundBox(new Color(.115f, .141f, .157f), new Color(.18f, .235f, .255f), 6f);
            portraitTexture = RoundBox(new Color(.93f, .94f, .93f), new Color(.31f, .39f, .40f), 3f);
            buttonTexture = RoundBox(new Color(.275f, .323f, .69f), new Color(.37f, .42f, .77f), 5f);
            buttonHoverTexture = RoundBox(new Color(.34f, .38f, .79f), new Color(.47f, .52f, .89f), 5f);
            panelStyle = BoxStyle(panelTexture);
            portraitStyle = BoxStyle(portraitTexture);
            buttonStyle = BoxStyle(buttonTexture);
            buttonHoverStyle = BoxStyle(buttonHoverTexture);

            var ink = new Color(.96f, .974f, .98f);
            var mutedInk = new Color(.74f, .81f, .83f);
            titleStyle = TextStyle(24, FontStyle.Bold, ink);
            titleCompactStyle = TextStyle(18, FontStyle.Bold, ink);
            titleTinyStyle = TextStyle(15, FontStyle.Bold, ink);
            studioStyle = TextStyle(9, FontStyle.Bold, mutedInk);
            studioCompactStyle = TextStyle(8, FontStyle.Bold, mutedInk);
            studioTinyStyle = TextStyle(7, FontStyle.Bold, mutedInk);
            subtitleStyle = TextStyle(11, FontStyle.Normal, ink);
            subtitleCompactStyle = TextStyle(10, FontStyle.Normal, mutedInk);
            helpStyle = TextStyle(10, FontStyle.Bold, Color.white, true);
            discordStyle = TextStyle(14, FontStyle.Bold, Color.white);
            discordCompactStyle = TextStyle(12, FontStyle.Bold, Color.white);
            discordTinyStyle = TextStyle(10, FontStyle.Bold, Color.white);
        }

        static GUIStyle TextStyle(int size, FontStyle weight, Color color, bool wrap = false)
        {
            var style = new GUIStyle(EditorStyles.label)
            {
                fontSize = size,
                fontStyle = weight,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = wrap,
                clipping = TextClipping.Clip
            };
            style.normal.textColor = color;
            style.hover.textColor = color;
            return style;
        }

        static GUIStyle BoxStyle(Texture2D image)
        {
            var style = new GUIStyle(GUIStyle.none);
            style.normal.background = image;
            style.border = new RectOffset(12, 12, 12, 12);
            return style;
        }

        // 9-sliced rounded texture: corners retain their radius at any Inspector width.
        static Texture2D RoundBox(Color fill, Color outline, float radius)
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            float half = size * 0.5f;
            float inner = half - radius;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - half) - inner;
                    float qy = Mathf.Abs(y + 0.5f - half) - inner;
                    float outsideX = Mathf.Max(qx, 0f);
                    float outsideY = Mathf.Max(qy, 0f);
                    float distance = Mathf.Min(Mathf.Max(qx, qy), 0f)
                        + Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY) - radius;
                    Color pixel = Color.Lerp(fill, outline, Mathf.Clamp01(distance + 1.25f));
                    pixel.a *= Mathf.Clamp01(0.5f - distance);
                    texture.SetPixel(x, y, pixel);
                }
            texture.Apply(false, true);
            return texture;
        }

        static void ReleaseResources()
        {
            if (panelTexture) UnityEngine.Object.DestroyImmediate(panelTexture);
            if (portraitTexture) UnityEngine.Object.DestroyImmediate(portraitTexture);
            if (buttonTexture) UnityEngine.Object.DestroyImmediate(buttonTexture);
            if (buttonHoverTexture) UnityEngine.Object.DestroyImmediate(buttonHoverTexture);
            panelTexture = portraitTexture = buttonTexture = buttonHoverTexture = null;
            panelStyle = portraitStyle = buttonStyle = buttonHoverStyle = null;
            titleStyle = titleCompactStyle = titleTinyStyle = studioStyle = studioCompactStyle = studioTinyStyle = null;
            subtitleStyle = subtitleCompactStyle = helpStyle = discordStyle = discordCompactStyle = discordTinyStyle = null;
        }

        
        static void SelectSettings() => Selection.activeObject = SettingsAsset;
    }
}
