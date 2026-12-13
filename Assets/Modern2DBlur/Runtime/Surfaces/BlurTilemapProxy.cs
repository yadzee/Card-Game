using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Leafo.Modern2DBlurs
{
    // A display-only tilemap with the same Grid, renderer and per-cell transforms.
    // Nothing is written to the user's tiles, colliders, or TileBase assets.
    internal sealed class BlurTilemapProxy
    {
        sealed class Variant
        {
            public Tile tile;
            public Sprite lease;
            public int cells;
        }
        static readonly Dictionary<TilemapRenderer,TilemapRenderer> renderDisplays = new Dictionary<TilemapRenderer,TilemapRenderer>();
        internal static TilemapRenderer VisibleRenderer(TilemapRenderer source)
            => renderDisplays.TryGetValue(source,out var display) && display ? display : source;
        readonly TilemapRenderer original;
        readonly Tilemap map;
        readonly GameObject host;
        readonly Tilemap copy;
        readonly TilemapRenderer display;
        readonly Dictionary<Sprite,Variant> variants = new Dictionary<Sprite,Variant>();
        readonly Dictionary<Vector3Int,Sprite> cellSprites = new Dictionary<Vector3Int,Sprite>();
        readonly HashSet<Vector3Int> animated = new HashSet<Vector3Int>();
        readonly HashSet<Vector3Int> edited = new HashSet<Vector3Int>();
        readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        BlurAlgorithm algorithm;
        float radius = -1;
        LensValues look;
        Vector2 direction, center;
        bool shown, forceRebuild, missingVariant;
        internal TilemapRenderer Source => original;
        internal void Refresh() => forceRebuild = true;

        internal BlurTilemapProxy(TilemapRenderer renderer)
        {
            original = renderer;
            map = renderer.GetComponent<Tilemap>();
            host = new GameObject("Modern Blurs (tile display)") { hideFlags = HideFlags.HideAndDontSave };
            host.transform.SetParent(original.transform,false);
            copy = host.AddComponent<Tilemap>();
            display = host.AddComponent<TilemapRenderer>();
            display.forceRenderingOff = true;
            Tilemap.tilemapTileChanged += TileChanged;
            Tilemap.tilemapPositionsChanged += PositionsChanged;
        }
        void TileChanged(Tilemap changed, Tilemap.SyncTile[] tiles)
        {
            if (changed != map) return;
            foreach (var t in tiles) edited.Add(t.position);
        }
        void PositionsChanged(Tilemap changed, NativeArray<Vector3Int> positions)
        {
            if (changed != map) return;
            for (int i = 0; i < positions.Length; i++) edited.Add(positions[i]);
        }

        internal void Sync(BlurAlgorithm a,float r,Vector2 d,Vector2 c,BlurLook lens = null)
        {
            if (!original || !map || !display) return;
            host.layer = original.gameObject.layer;
            if (display.sharedMaterial != original.sharedMaterial) display.sharedMaterial = original.sharedMaterial;
            if (display.mode != original.mode) display.mode = original.mode;
            if (display.sortOrder != original.sortOrder) display.sortOrder = original.sortOrder;
            if (display.sortingLayerID != original.sortingLayerID) display.sortingLayerID = original.sortingLayerID;
            if (display.sortingOrder != original.sortingOrder) display.sortingOrder = original.sortingOrder;
            if (display.maskInteraction != original.maskInteraction) display.maskInteraction = original.maskInteraction;
            if (display.renderingLayerMask != original.renderingLayerMask) display.renderingLayerMask = original.renderingLayerMask;
            if (display.detectChunkCullingBounds != original.detectChunkCullingBounds)
                display.detectChunkCullingBounds = original.detectChunkCullingBounds;
            if (display.detectChunkCullingBounds == TilemapRenderer.DetectChunkCullingBounds.Manual
                && display.chunkCullingBounds != original.chunkCullingBounds) display.chunkCullingBounds = original.chunkCullingBounds;
            if (original.HasPropertyBlock())
            {
                original.GetPropertyBlock(properties);
                display.SetPropertyBlock(properties);
            }
            else if (display.HasPropertyBlock()) display.SetPropertyBlock(null);
            if (copy.tileAnchor != map.tileAnchor) copy.tileAnchor = map.tileAnchor;
            if (copy.orientation != map.orientation) copy.orientation = map.orientation;
            if (copy.orientation == Tilemap.Orientation.Custom && copy.orientationMatrix != map.orientationMatrix)
                copy.orientationMatrix = map.orientationMatrix;
            if (copy.color != map.color) copy.color = map.color;

            r = Mathf.Round(Mathf.Clamp(r,0,32)*4)*.25f;
            var optics = new LensValues(lens,a);
            if (!look.Equals(optics) || forceRebuild || radius != r || algorithm != a || direction != d || center != c)
            {
                look = optics;
                radius = r; algorithm = a; direction = d; center = c;
                forceRebuild = false;
                Rebuild();
            }
            else if (edited.Count > 0)
            {
                var changes = new TileChangeData[edited.Count];
                int i = 0;
                foreach (var position in edited) changes[i++] = GetCell(position);
                edited.Clear();
                copy.SetTiles(changes,true);
            }
            else return;
            // Removing a cell whose variant failed must not leave the whole map in fallback.
            missingVariant = false;
            foreach (var variant in variants.Values) missingVariant |= !variant.lease;
        }
        void Rebuild()
        {
            copy.ClearAllTiles();
            ReleaseTiles();
            edited.Clear(); animated.Clear(); missingVariant = false;
            BoundsInt bounds = map.cellBounds;
            if (bounds.size.x <= 0 || bounds.size.y <= 0 || bounds.size.z <= 0) return;
            Vector3Int end = bounds.max - Vector3Int.one;
            int count = map.GetTilesRangeCount(bounds.min,end);
            if (count == 0) return;
            var positions = new Vector3Int[count];
            var assets = new TileBase[count];
            count = map.GetTilesRangeNonAlloc(bounds.min,end,positions,assets);
            var changes = new TileChangeData[count];
            for (int i = 0; i < count; i++) changes[i] = GetCell(positions[i]);
            copy.SetTiles(changes,true);
        }
        TileChangeData GetCell(Vector3Int pos)
        {
            Sprite src = map.GetSprite(pos);
            if (src && map.GetAnimationFrameCount(pos) > 1) animated.Add(pos);
            else animated.Remove(pos);
            cellSprites.TryGetValue(pos,out Sprite previous);
            if (previous != src)
            {
                if (previous && variants.TryGetValue(previous,out var old) && --old.cells <= 0)
                {
                    SpriteBlurCache.Release(old.lease);
                    BlurSurfaceMesh.Dispose(old.tile);
                    variants.Remove(previous);
                }
                cellSprites.Remove(pos);
                if (src)
                {
                    if (!variants.TryGetValue(src,out var v))
                    {
                        v = new Variant { lease = SpriteBlurCache.Acquire(src,algorithm,radius,direction,center,false,look) };
                        v.tile = ScriptableObject.CreateInstance<Tile>();
                        v.tile.hideFlags = HideFlags.HideAndDontSave;
                        v.tile.sprite = v.lease ? v.lease : src;
                        v.tile.flags = TileFlags.None;
                        v.tile.colliderType = Tile.ColliderType.None;
                        variants.Add(src,v);
                        if (!v.lease) missingVariant = true;
                    }
                    v.cells++;
                    cellSprites[pos] = src;
                }
            }
            Tile tile = src ? variants[src].tile : null;
            return new TileChangeData(pos,tile,map.GetColor(pos),map.GetTransformMatrix(pos));
        }
        internal void Show()
        {
            // Mixed animated maps retain their original renderer and animation.
            if (!original || !display || !original.enabled || original.forceRenderingOff ||
                !original.gameObject.activeInHierarchy || cellSprites.Count == 0 || animated.Count != 0 || missingVariant)
                return;
            display.forceRenderingOff = false;
            original.forceRenderingOff = true;
            renderDisplays[original] = display;
            shown = true;
        }
        internal void Hide()
        {
            if (!shown) return;
            if (display) display.forceRenderingOff = true;
            if (!ReferenceEquals(original,null)) renderDisplays.Remove(original);
            if (original) original.forceRenderingOff = false;
            shown = false;
        }
        void ReleaseTiles()
        {
            foreach (var v in variants.Values)
            {
                SpriteBlurCache.Release(v.lease);
                BlurSurfaceMesh.Dispose(v.tile);
            }
            variants.Clear(); cellSprites.Clear();
        }
        internal void Dispose()
        {
            Tilemap.tilemapTileChanged -= TileChanged;
            Tilemap.tilemapPositionsChanged -= PositionsChanged;
            Hide();
            ReleaseTiles();
            BlurSurfaceMesh.Dispose(host);
        }
    }
}
