using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.U2D;

namespace Leafo.Modern2DBlurs
{
    // Unity's native FilteringSettings can split Sorting Layers but not Order in Layer.
    // Only the final, partially included layer uses this bounded artwork replay.
    internal static class BlurBoundaryReplay
    {
        sealed class Candidate
        {
            internal Renderer renderer;
            internal SortingGroup[] ancestry;
            internal SortNode[] keys;
            internal int count;
        }
        struct SortNode
        {
            internal int layer, order, id;
            internal float depth;
        }
        sealed class SpriteMesh
        {
            internal Mesh mesh;
            internal Texture texture;
            internal uint revision;
            internal double lastUsed;
        }
        struct DrawItem
        {
            internal Mesh mesh;
            internal Matrix4x4 matrix;
            internal Texture main, alpha;
            internal Color tint;
        }
        static readonly Dictionary<ModernBlurCamera,State> states = new Dictionary<ModernBlurCamera,State>();
        static readonly int Main = Shader.PropertyToID("_MainTex");
        static readonly int Alpha = Shader.PropertyToID("_SplitAlpha");
        static readonly int Split = Shader.PropertyToID("_HasSplit");
        static readonly int Tint = Shader.PropertyToID("_Tint");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static Material material;
        static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        public static void Release(ModernBlurCamera owner)
        {
            if (!owner || !states.TryGetValue(owner,out var s)) return;
            states.Remove(owner); s.Dispose();
            if (states.Count == 0) { BlurSurfaceMesh.Dispose(material); material = null; }
        }
        public static void Prepare(ModernBlurCamera owner,Camera camera)
        {
            if (!owner || !camera || !owner.canvasUseOrderCutoff) return;
            if (!states.TryGetValue(owner,out var s)) { s = new State(); states.Add(owner,s); }
            if (!material)
            {
                var shader = UnityEngine.Resources.Load<Shader>("Modern2DBlur/BoundaryArtwork");
                if (!shader || !shader.isSupported) return;
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            s.Prepare(owner,camera);
        }
        static void Set(in DrawItem item)
        {
            block.SetTexture(Main,item.main);
            block.SetTexture(Alpha,item.alpha ? item.alpha : Texture2D.whiteTexture);
            block.SetFloat(Split,item.alpha ? 1 : 0);
            block.SetColor(Tint,item.tint);
        }
        public static void Draw(RasterCommandBuffer cmd,ModernBlurCamera owner,Camera camera)
        {
            if (!material || !owner || !owner.canvasUseOrderCutoff || !states.TryGetValue(owner,out var s) || s.view != camera) return;
            foreach (var item in s.draws)
                if (item.mesh && item.main) { Set(item); cmd.DrawMesh(item.mesh,item.matrix,material,0,0,block); }
        }
        public static void Draw(CommandBuffer cmd,ModernBlurCamera owner,Camera camera)
        {
            if (!material || !owner || !owner.canvasUseOrderCutoff || !states.TryGetValue(owner,out var s) || s.view != camera) return;
            foreach (var item in s.draws)
                if (item.mesh && item.main) { Set(item); cmd.DrawMesh(item.mesh,item.matrix,material,0,0,block); }
        }

        sealed class State : IDisposable
        {
            internal Camera view;
            internal readonly List<DrawItem> draws = new List<DrawItem>();
            readonly List<Candidate> candidates = new List<Candidate>();
            readonly List<Candidate> visible = new List<Candidate>();
            readonly Dictionary<Sprite,SpriteMesh> meshCache = new Dictionary<Sprite,SpriteMesh>();
            readonly List<Sprite> expired = new List<Sprite>();
            readonly Dictionary<Tilemap,BlurBoundaryTiles> tileMeshes = new Dictionary<Tilemap,BlurBoundaryTiles>();
            readonly List<Tilemap> staleMaps = new List<Tilemap>();
            readonly List<SortingGroup> ancestry = new List<SortingGroup>();
            readonly Plane[] planes = new Plane[6];
            double nextSearch;
            int lastMask, lastRevision;
            TransparencySortMode mode;
            Vector3 position, axis;
            public State()
            {
                SceneManager.sceneLoaded += SceneLoaded; SceneManager.sceneUnloaded += SceneUnloaded;
            }
            void SceneLoaded(Scene unused,LoadSceneMode mode) => nextSearch = 0;
            void SceneUnloaded(Scene unused) => nextSearch = 0;
            public void Invalidate()
            {
                nextSearch = 0;
                foreach (var map in tileMeshes.Values) map.Invalidate();
            }
            void Scan(ModernBlurCamera owner,int mask,double now)
            {
                candidates.Clear();
                // Include the active display proxy for a tilemap blurred by ModernBlurLayers
                // via its original renderer, without admitting arbitrary hidden objects.
                var found = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None);
                foreach (var r in found)
                {
                    if (!(r is SpriteRenderer) && !(r is TilemapRenderer)) continue;
                    if ((r.gameObject.hideFlags & HideFlags.DontSave) != 0 || (mask & (1 << r.gameObject.layer)) == 0) continue;
#if UNITY_EDITOR
                    if (!Application.isPlaying &&
                        UnityEditor.SceneManagement.StageUtility.GetStageHandle(r.gameObject) !=
                        UnityEditor.SceneManagement.StageUtility.GetStageHandle(owner.gameObject)) continue;
#endif
                    r.GetComponentsInParent(true,ancestry);
                    candidates.Add(new Candidate {
                        renderer = r, ancestry = ancestry.Count == 0 ? Array.Empty<SortingGroup>() : ancestry.ToArray(),
                        keys = new SortNode[ancestry.Count + 1]
                    });
                }
                expired.Clear();
                foreach (var pair in meshCache)
                    if (!pair.Key || now-pair.Value.lastUsed > 2) expired.Add(pair.Key);
                foreach (var sprite in expired)
                { BlurSurfaceMesh.Dispose(meshCache[sprite].mesh); meshCache.Remove(sprite); }
                staleMaps.Clear();
                foreach (var pair in tileMeshes)
                    if (!pair.Key || now-pair.Value.LastUsed > 2) staleMaps.Add(pair.Key);
                foreach (var t in staleMaps) { tileMeshes[t].Dispose(); tileMeshes.Remove(t); }
                nextSearch = now+.5; lastMask = mask;
            }
            public void Prepare(ModernBlurCamera owner,Camera camera)
            {
                view = camera; draws.Clear(); visible.Clear();
                double now = Time.realtimeSinceStartupAsDouble;
                int mask = camera.cullingMask & owner.canvasBackgroundMask.value;
                if (lastRevision != owner.CacheRevision) { Invalidate(); lastRevision = owner.CacheRevision; }
                if (now >= nextSearch || mask != lastMask) Scan(owner,mask,now);
                GeometryUtility.CalculateFrustumPlanes(camera,planes);
                position = camera.transform.position;
                mode = camera.transparencySortMode;
                axis = camera.transparencySortAxis;
                if (mode == TransparencySortMode.Default) { mode = GraphicsSettings.transparencySortMode; axis = GraphicsSettings.transparencySortAxis; }
                if (mode == TransparencySortMode.Default) mode = camera.orthographic ? TransparencySortMode.Orthographic : TransparencySortMode.Perspective;
                if (mode != TransparencySortMode.CustomAxis) axis = camera.transform.forward;
                foreach (var c in candidates)
                {
                    Renderer r = c.renderer;
                    if (!r || !r.enabled || !r.gameObject.activeInHierarchy || (mask & (1 << r.gameObject.layer)) == 0) continue;
                    var display = r is TilemapRenderer tm ? BlurTilemapProxy.VisibleRenderer(tm) : r;
                    if (!display || display.forceRenderingOff || !GeometryUtility.TestPlanesAABB(planes,display.bounds)) continue;
                    var group = ModernBlurLayers.EffectiveGroup(c.ancestry);
                    if ((group ? group.sortingLayerID : r.sortingLayerID) != owner.canvasBackgroundLayerId ||
                        (group ? group.sortingOrder : r.sortingOrder) > owner.canvasBackgroundMaxOrder) continue;
                    var mat = r.sharedMaterial;
                    if (!mat || mat.renderQueue < 2501 || mat.renderQueue > 5000) continue;
                    c.count = 0;
                    bool inside = !group;
                    for (int i = c.ancestry.Length-1; i >= 0; i--)
                    {
                        var g = c.ancestry[i];
                        if (g == group) inside = true;
                        if (inside && g && g.isActiveAndEnabled) c.keys[c.count++] = Node(g.sortingLayerID,g.sortingOrder,g.transform.position,g.GetInstanceID());
                    }
                    Vector3 point = r is SpriteRenderer sr && sr.spriteSortPoint == SpriteSortPoint.Pivot ? r.transform.position : r.bounds.center;
                    c.keys[c.count++] = Node(r.sortingLayerID,r.sortingOrder,point,r.GetInstanceID());
                    visible.Add(c);
                }
                visible.Sort(Compare);
                foreach (var c in visible)
                {
                    var r = c.renderer;
                    Color tint = r.sharedMaterial.HasProperty(ColorId) ? r.sharedMaterial.GetColor(ColorId) : Color.white;
                    if (r is SpriteRenderer sr) AddSprite(sr,tint,now);
                    else if (r is TilemapRenderer tm)
                    {
                        var display = BlurTilemapProxy.VisibleRenderer(tm);
                        if (display.maskInteraction != SpriteMaskInteraction.None) continue;
                        var map = display.GetComponent<Tilemap>();
                        if (!map) continue;
                        if (!tileMeshes.TryGetValue(map,out var tiles))
                        { tiles = new BlurBoundaryTiles(map); tileMeshes.Add(map,tiles); }
                        tiles.Update(display,now);
                        foreach (var batch in tiles.parts)
                            draws.Add(new DrawItem { mesh = batch.mesh,main = batch.main,alpha=batch.alpha,
                                matrix=map.transform.localToWorldMatrix,tint=tint*map.color });
                    }
                }
            }
            SortNode Node(int id,int order,Vector3 point,int instance)
            {
                Vector3 delta = point-position;
                return new SortNode { layer = SortingLayer.GetLayerValueFromID(id),order = order,id = instance,
                    depth = mode == TransparencySortMode.Perspective ? delta.sqrMagnitude : Vector3.Dot(axis,delta) };
            }
            static int Compare(Candidate a,Candidate b)
            {
                int n = Mathf.Min(a.count,b.count);
                for (int i = 0; i < n; i++)
                {
                    var x=a.keys[i]; var y=b.keys[i];
                    if (x.id == y.id) continue;
                    int c = x.layer.CompareTo(y.layer); if (c != 0) return c;
                    c = x.order.CompareTo(y.order); if (c != 0) return c;
                    if (i==0) { c=y.depth.CompareTo(x.depth); if (c!=0) return c; }
                    return x.id.CompareTo(y.id);
                }
                return a.count.CompareTo(b.count);
            }
            void AddSprite(SpriteRenderer sr,Color tint,double now)
            {
                if (sr.drawMode != SpriteDrawMode.Simple || sr.maskInteraction != SpriteMaskInteraction.None) return;
                var sprite = sr.sprite;
                if (!sprite || !sprite.texture || sprite.HasVertexAttribute(VertexAttribute.BlendWeight)) return;
                if (!meshCache.TryGetValue(sprite,out var saved))
                { saved = new SpriteMesh(); meshCache.Add(sprite,saved); }
                var tex = sprite.texture;
                if (!saved.mesh || tex != saved.texture || tex.updateCount != saved.revision)
                {
                    BlurSurfaceMesh.Dispose(saved.mesh);
                    saved.mesh=BlurSurfaceMesh.Build(sprite);
                    var white = new Color32[saved.mesh.vertexCount];
                    for (int i = 0; i < white.Length; i++) white[i] = new Color32(255,255,255,255);
                    saved.mesh.colors32 = white;
                    saved.mesh.UploadMeshData(true);
                    saved.texture=tex; saved.revision=tex.updateCount;
                }
                saved.lastUsed = now;
                Vector2 size=sprite.rect.size/sprite.pixelsPerUnit;
                Vector2 origin=(sprite.rect.size*.5f-sprite.pivot)/sprite.pixelsPerUnit;
                var flip = new Vector3(sr.flipX ? -1 : 1,sr.flipY ? -1 : 1,1);
                var matrix = sr.localToWorldMatrix * Matrix4x4.Scale(flip) *
                    Matrix4x4.TRS(origin,Quaternion.identity,new Vector3(size.x,size.y,1));
                draws.Add(new DrawItem { mesh=saved.mesh,main=tex,alpha=sprite.associatedAlphaSplitTexture,
                    matrix=matrix,tint=tint*sr.color });
            }
            public void Dispose()
            {
                SceneManager.sceneLoaded -= SceneLoaded; SceneManager.sceneUnloaded -= SceneUnloaded;
                foreach (var e in meshCache.Values) BlurSurfaceMesh.Dispose(e.mesh);
                foreach (var t in tileMeshes.Values) t.Dispose();
                meshCache.Clear(); tileMeshes.Clear();
            }
        }
    }
}
