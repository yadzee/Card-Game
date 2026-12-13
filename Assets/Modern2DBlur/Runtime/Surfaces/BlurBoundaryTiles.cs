using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Leafo.Modern2DBlurs
{
    // Contiguous runs of the same atlas share a mesh. Preserve tile submission order when
    // textures alternate; grouping all equal textures globally would reorder overlaps.
    internal sealed class BlurBoundaryTiles : IDisposable
    {
        internal sealed class Part { internal Mesh mesh; internal Texture main,alpha; }
        internal readonly List<Part> parts = new List<Part>();
        internal double LastUsed { get; private set; }
        readonly Tilemap map;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> indices = new List<int>();
        readonly Dictionary<Sprite,Art> art = new Dictionary<Sprite,Art>();
        sealed class Art { internal Vector2[] vertices,uv; internal ushort[] triangles; }
        bool dirty = true;
        TilemapRenderer.SortOrder sort;
        Vector3 anchor, cellSize, cellGap;
        GridLayout.CellLayout layout;
        GridLayout.CellSwizzle swizzle;
        Matrix4x4 orientation;
        Texture activeMain,activeAlpha;
        public BlurBoundaryTiles(Tilemap map)
        {
            this.map = map;
            Tilemap.tilemapTileChanged += TilesChanged;
            Tilemap.tilemapPositionsChanged += PositionsChanged;
        }
        void TilesChanged(Tilemap target,Tilemap.SyncTile[] _) { if (target==map) dirty=true; }
        void PositionsChanged(Tilemap target,NativeArray<Vector3Int> _) { if (target==map) dirty=true; }
        internal void Invalidate() { dirty = true; }
        internal void Update(TilemapRenderer renderer,double now)
        {
            LastUsed = now;
            var grid=map.layoutGrid;
            var size=grid ? grid.cellSize : Vector3.one;
            var gap=grid ? grid.cellGap : Vector3.zero;
            var shape=grid ? grid.cellLayout : GridLayout.CellLayout.Rectangle;
            var sw=grid ? grid.cellSwizzle : GridLayout.CellSwizzle.XYZ;
            if (!dirty && sort==renderer.sortOrder && anchor==map.tileAnchor && orientation==map.orientationMatrix &&
                size==cellSize && gap==cellGap && shape==layout && sw==swizzle) return;
            sort=renderer.sortOrder; anchor=map.tileAnchor; orientation=map.orientationMatrix;
            cellSize=size; cellGap=gap; layout=shape; swizzle=sw;
            Clear();
            BoundsInt bounds=map.cellBounds;
            if (bounds.size.x<=0 || bounds.size.y<=0 || bounds.size.z<=0) { dirty=false; return; }
            Vector3Int end=bounds.max-Vector3Int.one;
            int n=map.GetTilesRangeCount(bounds.min,end);
            if (n>0)
            {
                var positions=new Vector3Int[n];
                var tiles=new TileBase[n];
                n=map.GetTilesRangeNonAlloc(bounds.min,end,positions,tiles);
                Array.Sort(positions,0,n,Comparer<Vector3Int>.Create(CompareCells));
                for (int i=0;i<n;i++) Append(positions[i]);
                Flush();
            }
            art.Clear(); dirty=false;
        }
        int CompareCells(Vector3Int a,Vector3Int b)
        {
            int z=a.z.CompareTo(b.z); if (z!=0) return z;
            int y = a.y.CompareTo(b.y);
            if (sort==TilemapRenderer.SortOrder.TopLeft || sort==TilemapRenderer.SortOrder.TopRight) y=-y;
            if (y!=0) return y;
            int x=a.x.CompareTo(b.x);
            return sort==TilemapRenderer.SortOrder.BottomRight || sort==TilemapRenderer.SortOrder.TopRight ? -x : x;
        }
        void Append(Vector3Int position)
        {
            var sprite=map.GetSprite(position);
            if (!sprite || !sprite.texture || map.GetAnimationFrameCount(position)>1) return;
            if (!art.TryGetValue(sprite,out var geometry))
            {
                geometry=new Art { vertices=sprite.vertices,uv=sprite.uv,triangles=sprite.triangles };
                art.Add(sprite,geometry);
            }
            var alpha=sprite.associatedAlphaSplitTexture;
            if (vertices.Count>0 && (activeMain!=sprite.texture || activeAlpha!=alpha || vertices.Count+geometry.vertices.Length>65534))
                Flush();
            activeMain=sprite.texture; activeAlpha=alpha;
            var matrix=Matrix4x4.Translate(map.GetCellCenterLocal(position))*orientation*map.GetTransformMatrix(position);
            Color32 color=map.GetColor(position);
            int start=vertices.Count;
            for (int i=0;i<geometry.vertices.Length;i++)
            {
                vertices.Add(matrix.MultiplyPoint3x4(geometry.vertices[i]));
                uvs.Add(geometry.uv[i]); colors.Add(color);
            }
            for (int i=0;i<geometry.triangles.Length;i++) indices.Add(start+geometry.triangles[i]);
        }
        void Flush()
        {
            if (vertices.Count==0) return;
            var mesh=new Mesh { name="Blur boundary tiles",hideFlags=HideFlags.HideAndDontSave };
            if (vertices.Count>65534) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices); mesh.SetUVs(0,uvs); mesh.SetColors(colors); mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
            parts.Add(new Part { mesh=mesh,main=activeMain,alpha=activeAlpha });
            vertices.Clear(); uvs.Clear(); colors.Clear(); indices.Clear();
        }
        void Clear()
        {
            foreach (var p in parts) BlurSurfaceMesh.Dispose(p.mesh);
            parts.Clear(); vertices.Clear(); uvs.Clear(); colors.Clear(); indices.Clear(); art.Clear();
            activeMain=activeAlpha=null;
        }
        public void Dispose()
        {
            Tilemap.tilemapTileChanged-=TilesChanged;
            Tilemap.tilemapPositionsChanged-=PositionsChanged;
            Clear();
        }
    }
}
