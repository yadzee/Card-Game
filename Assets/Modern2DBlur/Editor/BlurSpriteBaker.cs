using System;
using System.Collections.Generic;
using System.IO;
using Path = System.IO.Path;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D;

namespace Leafo.Modern2DBlurs.EditorTools
{
    internal static class BlurSpriteBaker
    {
        internal static void Draw(UnityEngine.Object[] targets)
        {
            using var body = BlurEditorUI.Body();
            bool anyBaked = false;
            bool allBaked = true;
            foreach (ModernBlurSprite effect in targets)
            {
                anyBaked |= effect.HasCachedSprite;
                allBaked &= effect.HasCachedSprite;
            }
            if (anyBaked)
                EditorGUILayout.HelpBox("Saved sprites are displayed directly. Restore the source before changing their blur.", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                using (new EditorGUI.DisabledScope(allBaked))
                    if (GUILayout.Button("Cache to Sprite (Scene Folder)"))
                    {
                        var renderers = new List<SpriteRenderer>(targets.Length);
                        foreach (ModernBlurSprite effect in targets) renderers.Add(effect.GetComponent<SpriteRenderer>());
                        BakeAll(renderers);
                        GUIUtility.ExitGUI();
                    }
                using (new EditorGUI.DisabledScope(!anyBaked))
                    if (GUILayout.Button("Restore Source Sprite"))
                    {
                        foreach (ModernBlurSprite effect in targets) Restore(effect);
                        BlurEditorUI.RepaintViews();
                    }
            }
        }

        [MenuItem("CONTEXT/SpriteRenderer/Modern Blur/Cache to Sprite (Scene Folder)")]
        static void ContextBake(MenuCommand command) => Bake((SpriteRenderer)command.context);

        [MenuItem("GameObject/Leafo/Modern Blur/Cache Selected to Sprites", false, 30)]
        static void BakeSelection()
        {
            var renderers = new List<SpriteRenderer>();
            foreach (var go in Selection.gameObjects)
                if (go.TryGetComponent<SpriteRenderer>(out var renderer)) renderers.Add(renderer);
            BakeAll(renderers);
        }

        internal static int BakeAll(IEnumerable<SpriteRenderer> renderers)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup(), count = 0;
            Undo.SetCurrentGroupName("Cache selected blur sprites");
            try
            {
                foreach (var renderer in renderers) if (Bake(renderer)) count++;
                return count;
            }
            finally { Undo.CollapseUndoOperations(group); }
        }
        [MenuItem("GameObject/Leafo/Modern Blur/Cache Selected to Sprites", true)]
        static bool CanBakeSelection() => !EditorApplication.isPlayingOrWillChangePlaymode && Selection.gameObjects.Length > 0;

        internal static void Restore(ModernBlurSprite effect)
        {
            if (!effect || !effect.HasCachedSprite) return;
            var renderer = effect.GetComponent<SpriteRenderer>();
            Undo.RecordObjects(new UnityEngine.Object[] { effect, renderer }, "Restore blur source");
            effect.RestoreCachedSprite();
            BlurSetup.Mark(effect); BlurSetup.Mark(renderer);
        }

        internal static bool Bake(SpriteRenderer renderer)
        {
            if (!renderer || EditorApplication.isPlayingOrWillChangePlaymode) return false;
            SpriteBlurRenderScope.ReleasePresentations();
            var effect = renderer.GetComponent<ModernBlurSprite>();
            if (effect && effect.HasCachedSprite) return true;
            string scenePath = renderer.gameObject.scene.path;
            if (string.IsNullOrEmpty(scenePath) || !scenePath.StartsWith("Assets/", StringComparison.Ordinal) ||
                EditorUtility.IsPersistent(renderer) ||
                UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(renderer.gameObject) != null)
            {
                Debug.LogWarning("Save this object in a scene under Assets before caching its sprite.", renderer);
                return false;
            }
            var source = ModernBlurSprite.SourceArtwork(renderer);
            if (!source || source.HasVertexAttribute(VertexAttribute.BlendWeight))
            {
                Debug.LogWarning("Cache to Sprite needs an unskinned source sprite.", renderer);
                return false;
            }
            var algorithm = BlurAlgorithm.Gaussian;
            float radius = 0;
            Vector2 direction = Vector2.right, center = Vector2.one * .5f;
            BlurLook look = null;
            if (effect && effect.enabled)
            {
                algorithm = effect.algorithm; radius = effect.radius;
                direction = effect.direction; center = effect.radialCenter; look = effect.look;
            }
            else
            {
                if (SpriteBlurRenderScope.TryGetLayerSettings(renderer, out var manager, out radius))
                {
                    algorithm = manager.algorithm; direction = manager.direction;
                    center = manager.radialCenter; look = manager.look;
                }
            }
            if (radius < .125f)
            {
                Debug.LogWarning("Add Modern Blur Sprite or a matching Modern Blur Layers rule with a radius above zero.", renderer);
                return false;
            }
            Sprite result = null;
            var writtenPaths = new List<string>();
            int group = -1;
            try
            {
                result = SpriteBlurCache.Acquire(source, algorithm, radius, direction, center,
                    renderer.drawMode == SpriteDrawMode.Simple, new LensValues(look, algorithm));
                if (!result) throw new InvalidOperationException("The sprite could not be filtered on this graphics device.");
                string folder = Path.GetDirectoryName(scenePath).Replace('\\', '/') + "/" + Path.GetFileNameWithoutExtension(scenePath) + "_BlurSprites";
                if (!AssetDatabase.IsValidFolder(folder))
                    AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
                string fileName = renderer.name;
                foreach (char c in Path.GetInvalidFileNameChars()) fileName = fileName.Replace(c, '_');
                fileName = fileName.Replace('/', '_').Replace('\\', '_').Replace(':', '_');
                string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + fileName + "_Blur.png");
                writtenPaths.Add(path);
                WriteTexture(result.texture, path, true, true, result.texture.filterMode);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = source.pixelsPerUnit;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = result.pivot / result.rect.size;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.spriteBorder = result.border;
                importer.filterMode = source.texture.filterMode;
                var secondary = new SecondarySpriteTexture[result.GetSecondaryTextureCount()];
                result.GetSecondaryTextures(secondary);
                for (int i = 0; i < secondary.Length; i++)
                {
                    if (!secondary[i].texture) continue;
                    string mapPath = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + fileName + "_Blur_Map" + i + ".png");
                    bool srgb = UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsSRGBFormat(secondary[i].texture.graphicsFormat);
                    writtenPaths.Add(mapPath);
                    WriteTexture(secondary[i].texture, mapPath, srgb, false, secondary[i].texture.filterMode);
                    secondary[i].texture = AssetDatabase.LoadAssetAtPath<Texture2D>(mapPath);
                }
                importer.secondarySpriteTextures = secondary;
                importer.SaveAndReimport();
                var saved = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (!saved) throw new InvalidOperationException("The saved texture was not imported as a sprite.");
                Undo.IncrementCurrentGroup();
                group = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Cache blur to sprite");
                if (!effect) effect = Undo.AddComponent<ModernBlurSprite>(renderer.gameObject);
                Undo.RecordObjects(new UnityEngine.Object[] { effect, renderer }, "Cache blur to sprite");
                effect.algorithm = algorithm; effect.radius = radius; effect.direction = direction;
                effect.radialCenter = center; effect.look = look?.Copy() ?? new BlurLook(); effect.enabled = true;
                effect.SetCachedSprite(source, saved);
                BlurSetup.Mark(effect); BlurSetup.Mark(renderer);
                Undo.CollapseUndoOperations(group);
                BlurEditorUI.RepaintViews();
                return true;
            }
            catch (Exception error)
            {
                if (group >= 0) Undo.RevertAllDownToGroup(group);
                foreach (string path in writtenPaths) AssetDatabase.DeleteAsset(path);
                Debug.LogError("Cache to Sprite failed: " + error.Message, renderer);
                return false;
            }
            finally { SpriteBlurCache.Release(result); }
        }

        static void WriteTexture(Texture2D texture, string path, bool srgb, bool colorTexture, FilterMode filter)
        {
            var previous = RenderTexture.active;
            bool previousWrite = GL.sRGBWrite;
            RenderTexture temporary = null;
            Texture2D readable = null;
            try
            {
                temporary = RenderTexture.GetTemporary(texture.width, texture.height, 0,
                    RenderTextureFormat.ARGB32, srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
                GL.sRGBWrite = srgb && QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(texture, temporary);
                RenderTexture.active = temporary;
                readable = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false, !srgb);
                readable.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                readable.Apply();
                File.WriteAllBytes(path, readable.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.sRGBTexture = srgb;
                importer.alphaIsTransparency = colorTexture;
                importer.filterMode = filter;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(texture.width, texture.height)), 32, 16384);
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            finally
            {
                RenderTexture.active = previous; GL.sRGBWrite = previousWrite;
                if (temporary) RenderTexture.ReleaseTemporary(temporary);
                if (readable) UnityEngine.Object.DestroyImmediate(readable);
            }
        }
    }
}
