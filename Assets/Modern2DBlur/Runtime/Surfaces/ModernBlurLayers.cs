using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

namespace Leafo.Modern2DBlurs
{
    [Serializable]
    public sealed class BlurLayerRule
    {
        public int sortingLayerId;
        [Tooltip("Limit this rule to an inclusive Order in Layer range. All orders match when disabled.")]
        public bool useOrderRange;
        public int minOrder;
        public int maxOrder;
        public bool Matches(int layerId,int order)
        {
            return layerId == sortingLayerId && (!useOrderRange ||
                (order >= Mathf.Min(minOrder,maxOrder) && order <= Mathf.Max(minOrder,maxOrder)));
        }
        [Range(0,1)] public float intensity = 1;
    }

    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("Leafo/Modern 2D Blurs/Modern Blur Layers")]
    public sealed class ModernBlurLayers : MonoBehaviour
    {
        public List<BlurLayerRule> layers = new List<BlurLayerRule>();
        public BlurLook look = new BlurLook();
        public BlurAlgorithm algorithm = BlurAlgorithm.Gaussian;
        [Range(0,32)] public float radius = 4;
        public Vector2 direction = Vector2.right;
        public Vector2 radialCenter = Vector2.one*.5f;
        [Tooltip("Optional hierarchy to search. Empty searches this component's scene.")]
        public Transform scope;
        [Tooltip("Include static TilemapRenderers. Maps containing animated cells retain their original rendering.")]
        public bool includeTilemaps = true;
        [Tooltip("How often to look for new or re-sorted renderers. Set to 0 to use Refresh Renderers manually.")]
        [Min(0)] public float refreshInterval = 1;

        // Legacy field: persistent renderer substitution has been removed.
        [HideInInspector] public bool cacheScenery;
        internal void InvalidateScenery() => scanPending = true;
        void OnValidate() { scanPending = true; SpriteBlurRenderScope.NotifyLayerRulesChanged(); }

        readonly List<SpriteRenderer> sprites = new List<SpriteRenderer>();
        readonly List<TilemapRenderer> maps = new List<TilemapRenderer>();
        readonly Dictionary<Renderer,SortingGroup[]> groups = new Dictionary<Renderer,SortingGroup[]>();
        readonly List<SortingGroup> groupChain = new List<SortingGroup>();
        readonly List<Renderer> children = new List<Renderer>();
        readonly List<GameObject> roots = new List<GameObject>();
        readonly Dictionary<TilemapRenderer,BlurTilemapProxy> proxies = new Dictionary<TilemapRenderer,BlurTilemapProxy>();
        readonly List<TilemapRenderer> removed = new List<TilemapRenderer>();
        readonly HashSet<TilemapRenderer> wanted = new HashSet<TilemapRenderer>();
        double nextScan;
        bool scanPending;
        Transform previousScope;

        void OnEnable()
        {
            scanPending = true;
            SpriteBlurRenderScope.Register(this);
        }
        void OnDisable()
        {
            SpriteBlurRenderScope.Unregister(this);
            foreach (var proxy in proxies.Values) proxy.Dispose();
            proxies.Clear(); maps.Clear(); sprites.Clear(); groups.Clear();
        }
        public void Refresh()
        {
            Scan();
            SpriteBlurRenderScope.NotifyLayerRulesChanged();
            foreach (var proxy in proxies.Values) proxy.Refresh();
        }
        void Scan()
        {
            sprites.Clear(); maps.Clear(); groups.Clear();
            if (scope) Scan(scope);
            else if (gameObject.scene.IsValid() && gameObject.scene.isLoaded)
            {
                roots.Clear();
                gameObject.scene.GetRootGameObjects(roots);
                foreach (var root in roots) Scan(root.transform);
                roots.Clear();
            }
            children.Clear(); groupChain.Clear();
            nextScan = Time.realtimeSinceStartupAsDouble + Mathf.Max(.1f, refreshInterval);
            previousScope = scope;
            scanPending = false;
        }

        void Scan(Transform root)
        {
            root.GetComponentsInChildren(true,children);
            foreach (var renderer in children)
            {
                if (!renderer || (renderer.gameObject.hideFlags & HideFlags.DontSave) != 0) continue;
                if (renderer is SpriteRenderer sr) sprites.Add(sr);
                else if (renderer is TilemapRenderer tm) maps.Add(tm);
                else continue;
                renderer.GetComponentsInParent(true,groupChain);
                groups.Add(renderer,groupChain.Count == 0 ? Array.Empty<SortingGroup>() : groupChain.ToArray());
            }
        }
        internal static SortingGroup EffectiveGroup(IReadOnlyList<SortingGroup> chain)
        {
            SortingGroup external = null;
            for (int i = 0; i < chain.Count; i++)
            {
                var group = chain[i];
                if (!group || !group.enabled) continue;
                external = group;
                if (group.sortAtRoot) break;
            }
            return external;
        }

        /// <summary>Returns the external sorting key used against objects outside this group.</summary>
        public static bool TryGetSortingKey(GameObject target,out int layerId,out int order)
        {
            layerId = order = 0;
            if (!target) return false;
            var renderer = target.GetComponent<Renderer>();
            if (!(renderer is SpriteRenderer) && !(renderer is TilemapRenderer) && !target.GetComponent<SortingGroup>()) return false;
            var group = EffectiveGroup(target.GetComponentsInParent<SortingGroup>(true));
            if (group) { layerId = group.sortingLayerID; order = group.sortingOrder; return true; }
            if (!renderer) return false;
            layerId = renderer.sortingLayerID; order = renderer.sortingOrder;
            return true;
        }
        bool FindRadius(Renderer target,out float value)
        {
            value = 0;
            if (!target || !target.enabled || !target.gameObject.activeInHierarchy || layers == null) return false;
            groups.TryGetValue(target,out var chain);
            var group = chain != null ? EffectiveGroup(chain) : null;
            int id = group ? group.sortingLayerID : target.sortingLayerID;
            int order = group ? group.sortingOrder : target.sortingOrder;
            return TryGetLayerRadius(id,order,out value);
        }
        /// <summary>Finds the first matching rule in its authored list order.</summary>
        public bool TryGetLayerRadius(int sortingLayerId,int sortingOrder,out float value)
        {
            value = 0;
            if (layers == null) return false;
            foreach (var rule in layers)
            {
                if (rule == null || !rule.Matches(sortingLayerId,sortingOrder)) continue;
                value = radius * Mathf.Clamp01(rule.intensity);
                return true;
            }
            return false;
        }
        void LateUpdate()
        {
            if ((layers == null || layers.Count == 0) && proxies.Count == 0) return;
            if (scanPending || previousScope != scope || (refreshInterval > 0 && Time.realtimeSinceStartupAsDouble >= nextScan))
                Scan();
            wanted.Clear();
            if (includeTilemaps)
            {
                foreach (var tm in maps)
                {
                    if (!FindRadius(tm,out float r) || r < .125f) continue;
                    wanted.Add(tm);
                    if (!proxies.TryGetValue(tm,out var proxy))
                    {
                        proxy = new BlurTilemapProxy(tm);
                        proxies.Add(tm,proxy);
                    }
                    proxy.Sync(algorithm,r,direction,radialCenter,look);
                }
            }
            removed.Clear();
            foreach (var tm in proxies.Keys) if (!wanted.Contains(tm)) removed.Add(tm);
            foreach (var tm in removed)
            {
                proxies[tm].Dispose();
                proxies.Remove(tm);
            }
        }
        internal void PrepareScenery()
        {
            if (scanPending || previousScope != scope) Scan();
        }
        internal void Gather()
        {
            if (layers == null || layers.Count == 0) return;
            foreach (var sr in sprites)
                if (FindRadius(sr,out float r)) SpriteBlurRenderScope.Apply(sr,algorithm,r,direction,radialCenter,look);
            foreach (var proxy in proxies.Values) SpriteBlurRenderScope.ShowTilemap(proxy);
        }
    }
}
