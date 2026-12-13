using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D;
using UnityEngine.Rendering.Universal;

namespace Leafo.Modern2DBlurs
{
    // Keep the user material, lights, sorting groups, colour and mask interaction.
    // Restore the authored sprite before game logic or scene serialization resumes.
    internal static class SpriteBlurRenderScope
    {
        sealed class Binding
        {
            public SpriteRenderer renderer;
            public Sprite source, result;
            public uint textureRevision;
            public Texture2D atlas;
            public bool padded;
            public BlurAlgorithm algorithm;
            public float radius;
            public LensValues look;
            public Vector2 direction, center, size;
            public bool used;
        }
        static readonly List<ModernBlurSprite> sprites = new List<ModernBlurSprite>();
        static readonly List<ModernBlurLayers> layers = new List<ModernBlurLayers>();
        static readonly Dictionary<SpriteRenderer,Binding> bindings = new Dictionary<SpriteRenderer,Binding>();
        static readonly List<Binding> obsolete = new List<Binding>();
        static readonly HashSet<SpriteRenderer> claimed = new HashSet<SpriteRenderer>();
        static readonly List<BlurTilemapProxy> activeMaps = new List<BlurTilemapProxy>();
        static readonly HashSet<Renderer> claimedMaps = new HashSet<Renderer>();
        sealed class View
        {
            public Camera camera;
            public bool testFrustum;
            public readonly Plane[] planes = new Plane[6];
        }
        static readonly List<View> views = new List<View>();
        static int viewCount;
        static bool hooked;
        static int depth;
        // Optional probe in the separate test package. No stopwatch or per-sprite counters in normal use.
        internal static System.Action<int,double> SampleWork;
        static bool sampling;
        static long workStart, gatherTicks;
        static int applied;


        internal static void Register(ModernBlurSprite s) { if (!sprites.Contains(s)) sprites.Add(s); DirtyLayers(); Hook(); }
        internal static void Register(ModernBlurLayers l)
        {
            if (!layers.Contains(l)) { layers.Add(l); NotifyLayerRulesChanged(); }
            Hook();
        }
        internal static void Unregister(ModernBlurSprite s) { sprites.Remove(s); DirtyLayers(); CheckIdle(); }
        internal static void Unregister(ModernBlurLayers l)
        {
            if (layers.Remove(l)) NotifyLayerRulesChanged();
            CheckIdle();
        }
        static void DirtyLayers() { foreach (var l in layers) if (l) l.InvalidateScenery(); }
        // Rules, scope and membership changes invalidate renderer discovery.
        // The next gather uses current scene ownership and sorting.
        internal static void NotifyLayerRulesChanged() => DirtyLayers();
        internal static bool TryGetLayerSettings(SpriteRenderer sprite, out ModernBlurLayers manager, out float radius)
        {
            manager = null; radius = 0;
            if (!sprite || !ModernBlurLayers.TryGetSortingKey(sprite.gameObject, out int id, out int order)) return false;
            foreach (var layer in layers)
            {
                if (!layer || !layer.isActiveAndEnabled || layer.gameObject.scene != sprite.gameObject.scene ||
                    (layer.scope && !sprite.transform.IsChildOf(layer.scope))) continue;
                if (!layer.TryGetLayerRadius(id, order, out radius)) continue;
                manager = layer;
                return true;
            }
            return false;
        }

        static readonly List<ModernBlurSprite> materialUsers = new List<ModernBlurSprite>();
        internal static void TrackMaterial(ModernBlurSprite s) => materialUsers.Add(s);
        internal static void ClaimRetained(SpriteRenderer sr) { if (claimed.Add(sr) && sampling) applied++; }
        internal static void ClaimSharp(SpriteRenderer sr) => claimed.Add(sr);
        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            RenderPipelineManager.beginContextRendering += Begin;
            RenderPipelineManager.endContextRendering += End;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Unhook;
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaving += BeforeSceneSave;
            UnityEditor.EditorApplication.hierarchyChanged += NotifyLayerRulesChanged;
            UnityEditor.SceneManagement.PrefabStage.prefabSaving += BeforePrefabSave;
            UnityEditor.EditorApplication.playModeStateChanged += PlayState;
#endif
        }
        internal static void ReleasePresentations()
        {
            Restore();
        }
#if UNITY_EDITOR
        static void BeforeSceneSave(UnityEngine.SceneManagement.Scene _,string __) => ReleasePresentations();
        static void BeforePrefabSave(GameObject _) => ReleasePresentations();
        static void PlayState(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingEditMode || state == UnityEditor.PlayModeStateChange.ExitingPlayMode)
                ReleasePresentations();
        }
#endif
        static void CheckIdle()
        {
            if (sprites.Count == 0 && layers.Count == 0) Unhook();
        }
        static void Unhook()
        {
            if (!hooked) return;
            hooked = false;
            RenderPipelineManager.beginContextRendering -= Begin;
            RenderPipelineManager.endContextRendering -= End;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Unhook;
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaving -= BeforeSceneSave;
            UnityEditor.EditorApplication.hierarchyChanged -= NotifyLayerRulesChanged;
            UnityEditor.SceneManagement.PrefabStage.prefabSaving -= BeforePrefabSave;
            UnityEditor.EditorApplication.playModeStateChanged -= PlayState;
#endif
            ReleasePresentations();
            foreach (var b in bindings.Values) SpriteBlurCache.Release(b.result);
            bindings.Clear(); claimed.Clear();
            depth = 0;
        }
        static void Begin(ScriptableRenderContext context,List<Camera> cameras)
        {
            if (depth++ != 0) return;
            sampling = SampleWork != null;
            if (sampling) { applied = 0; workStart = System.Diagnostics.Stopwatch.GetTimestamp(); }
            claimed.Clear(); claimedMaps.Clear();
            foreach (var b in bindings.Values) b.used = false;
            try
            {
                foreach (var camera in cameras)
                {
                    // Only actual game/scene cameras may claim authoring sprite renderers.
                    // Inspector thumbnails, reflection probes and other preview cameras
                    // must not change the visible result in the Scene view.
                    if (!camera || (camera.cameraType != CameraType.Game &&
                        camera.cameraType != CameraType.SceneView)) continue;
                    AddView(camera);
                    if (camera.cameraType != CameraType.Game ||
                        !camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) ||
                        data.renderType != CameraRenderType.Base) continue;
                    var renderer = data.scriptableRenderer;
                    if (!(renderer is UniversalRenderer) && !CameraCanvasBlur.Is2D(renderer)) continue;
                    var stack = data.cameraStack;
                    if (stack != null)
                        foreach (var overlay in stack)
                            if (overlay && overlay.isActiveAndEnabled)
                                AddView(overlay, !camera.stereoEnabled && Mathf.Approximately(camera.aspect, overlay.aspect));
                }
                for (int i = 0; i < layers.Count; i++) if (layers[i])
                {
                    layers[i].PrepareScenery();
                }
                for (int i = 0; i < sprites.Count; i++) if (sprites[i]) sprites[i].Gather();
                for (int i = 0; i < layers.Count; i++) if (layers[i]) layers[i].Gather();
                obsolete.Clear();
                foreach (var b in bindings.Values) if (!b.used) obsolete.Add(b);
                foreach (var b in obsolete)
                {
                    bindings.Remove(b.renderer);
                    SpriteBlurCache.Release(b.result);
                }
                obsolete.Clear();
            }
            catch
            {
                Restore();
                depth = 0;
                throw;
            }
            finally
            {
                while (viewCount > 0) views[--viewCount].camera = null;
                if (sampling) gatherTicks = System.Diagnostics.Stopwatch.GetTimestamp() - workStart;
            }
        }

        static void AddView(Camera camera, bool matchingProjection = true)
        {
            if (!camera) return;
            bool testFrustum = matchingProjection && !camera.stereoEnabled;
            for (int i = 0; i < viewCount; i++)
            {
                if (views[i].camera != camera) continue;
                views[i].testFrustum &= testFrustum;
                return;
            }
            if (viewCount == views.Count) views.Add(new View());
            var view = views[viewCount++];
            view.camera = camera;
            // Single-eye frusta and overlays fitted to a different base aspect can underestimate coverage.
            view.testFrustum = testFrustum;
            if (testFrustum) GeometryUtility.CalculateFrustumPlanes(camera, view.planes);
        }

        static bool CanSee(SpriteRenderer sprite, int padding)
        {
            Bounds bounds = sprite.bounds;
            if (padding > 0)
            {
                var m = sprite.localToWorldMatrix;
                float margin = padding / sprite.sprite.pixelsPerUnit;
                bounds.extents += new Vector3(Mathf.Abs(m.m00) + Mathf.Abs(m.m01),
                    Mathf.Abs(m.m10) + Mathf.Abs(m.m11), Mathf.Abs(m.m20) + Mathf.Abs(m.m21)) * margin;
            }
            int layer = 1 << sprite.gameObject.layer;
            for (int i = 0; i < viewCount; i++)
            {
                var view = views[i];
                if ((view.camera.cullingMask & layer) == 0) continue;
                if (view.testFrustum && !GeometryUtility.TestPlanesAABB(view.planes, bounds)) continue;
#if UNITY_EDITOR
                if (!UnityEditor.SceneManagement.StageUtility.IsGameObjectRenderedByCamera(sprite.gameObject, view.camera)) continue;
#endif
                return true;
            }
            return false;
        }

        internal static void Apply(SpriteRenderer sr, BlurAlgorithm a, float r, Vector2 d, Vector2 c, BlurLook look = null)
        {
            if (!sr || !sr.enabled || sr.forceRenderingOff || !sr.gameObject.activeInHierarchy || claimed.Contains(sr)) return;
            Sprite source = SpriteBlurCache.Original(sr.sprite);
            if (!source || !source.texture || r < .125f) return;
            r = Mathf.Round(Mathf.Clamp(r,0,32)*4)*.25f;
            d = a == BlurAlgorithm.Directional && d.sqrMagnitude > .0001f ? d.normalized : Vector2.right;
            c = a == BlurAlgorithm.Radial ? new Vector2(Mathf.Clamp01(c.x),Mathf.Clamp01(c.y)) : Vector2.one*.5f;
            var atlas = source.texture;
            uint rev = atlas.updateCount;
            bool padded = sr.drawMode == SpriteDrawMode.Simple;
            var optics = new LensValues(look,a);
            if (!CanSee(sr, padded ? SpriteBlurCache.Padding(a, r, optics) : 0) || !claimed.Add(sr)) return;
            if (!bindings.TryGetValue(sr,out var b))
            {
                b = new Binding { renderer = sr };
                bindings.Add(sr,b);
            }
            b.used = true;

            if (!b.look.Equals(optics) || b.source != source || b.radius != r || b.algorithm != a || b.direction != d || b.center != c || b.textureRevision != rev || b.atlas != atlas || b.padded != padded)
            {
                SpriteBlurCache.Release(b.result);
                b.look = optics;
                b.source = source; b.algorithm = a; b.radius = r; b.direction = d; b.center = c; b.textureRevision = rev; b.atlas = atlas; b.padded = padded;
                // A generated full rectangle has no skin weights. Keep the authored
                // rig visible for animated bones; ordinary frame-swapped sprites are supported.
                bool skinned = source.HasVertexAttribute(VertexAttribute.BlendWeight);
                b.result = skinned ? null : SpriteBlurCache.Acquire(source,a,r,d,c,padded,optics);
            }
            if (b.result)
            {
                b.size = sr.size;
                sr.sprite = b.result;
                sr.size = b.size;
                if (sampling) applied++;
            }
        }
        internal static void ShowTilemap(BlurTilemapProxy proxy)
        {
            if (!proxy.Source || !claimedMaps.Add(proxy.Source)) return;
            activeMaps.Add(proxy);
            proxy.Show();
        }
        static void End(ScriptableRenderContext context,List<Camera> cameras)
        {
            if (depth <= 0 || --depth != 0) return;
            long t = sampling ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            Restore();
            if (sampling) SampleWork?.Invoke(applied, (gatherTicks + System.Diagnostics.Stopwatch.GetTimestamp() - t) * (1000d / System.Diagnostics.Stopwatch.Frequency));
        }
        static void Restore()
        {
            foreach (var sprite in materialUsers) if (sprite) sprite.RestoreMaterial();
            materialUsers.Clear();
            foreach (var proxy in activeMaps) proxy.Hide();
            activeMaps.Clear();
            foreach (var b in bindings.Values)
                if (b.renderer && b.result && b.renderer.sprite == b.result)
                {
                    b.renderer.sprite = b.source;
                    b.renderer.size = b.size;
                }
        }
    }
}
