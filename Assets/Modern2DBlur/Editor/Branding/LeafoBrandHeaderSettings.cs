using UnityEngine;

namespace Leafo.Modern2DBlurs.EditorBranding
{
    /// <summary>Shared Inspector header configuration. This file is editor-only.</summary>
    public sealed class LeafoBrandHeaderSettings : ScriptableObject
    {
        public string websiteUrl = "https://leafoassets.com/";
        public string discordUrl = "https://discord.gg/bHNQtaFvPQ";
        public string supportLine = "Need help or want a feature?";
        public string discordLabel = "Discord";
        public Texture2D mascot;
        public Texture2D discordIcon;
        public Color accent = new Color(0f, .706f, .804f);
        public bool compactByDefault;
    }
}
