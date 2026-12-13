using UnityEngine;

namespace Leafo.Modern2DBlurs
{
    internal static class BlurRegionLens
    {
        static readonly int Lens = Shader.PropertyToID("_M2DRegionLens");
        static readonly int Direction = Shader.PropertyToID("_M2DRegionDirection");
        static readonly int Bokeh = Shader.PropertyToID("_M2DRegionBokeh");
        static readonly int Texel = Shader.PropertyToID("_M2DRegionTexel");
        static readonly int Grid = Shader.PropertyToID("_M2DRegionGrid");

        static void Values(BlurAlgorithm algorithm, float radius, BlurLook look, Vector2 direction,
            Vector2 center, int width, int height, bool pixelArt, int pixelHeight,
            out Vector4 lens, out Vector4 aim, out Vector4 bokeh, out Vector4 texel, out Vector4 grid)
        {
            look ??= new BlurLook();
            lens = new Vector4(Mathf.Clamp(radius, 0, 48), (int)algorithm, (int)look.quality,
                Mathf.Clamp(look.stretch, .25f, 4));
            var d = direction.sqrMagnitude > .000001f ? direction.normalized : Vector2.right;
            aim = new Vector4(d.x, d.y, Mathf.Clamp01(center.x), Mathf.Clamp01(center.y));
            bokeh = new Vector4(Mathf.Max(0, look.bokehThreshold), Mathf.Clamp(look.bokehHighlightGain, 0, 8),
                look.aperture == BlurAperture.Hexagon ? 1 : 0, Mathf.Clamp(look.radialSharpCenter, 0, .75f));
            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            texel = new Vector4(1f / width, 1f / height, width, height);
            int gridHeight = Mathf.Clamp(pixelHeight, 16, height);
            int gridWidth = Mathf.Max(1, Mathf.RoundToInt(gridHeight * (float)width / height));
            grid = new Vector4(gridWidth, gridHeight, pixelArt ? 1 : 0, 0);
        }

        internal static void Set(Material material, BlurAlgorithm algorithm, float radius, BlurLook look,
            Vector2 direction, Vector2 center, int width, int height, bool pixelArt, int pixelHeight)
        {
            Values(algorithm, radius, look, direction, center, width, height, pixelArt, pixelHeight,
                out var lens, out var aim, out var bokeh, out var texel, out var grid);
            material.SetVector(Lens, lens);
            material.SetVector(Direction, aim);
            material.SetVector(Bokeh, bokeh);
            material.SetVector(Texel, texel);
            material.SetVector(Grid, grid);
        }

        internal static void Set(MaterialPropertyBlock properties, BlurAlgorithm algorithm, float radius, BlurLook look,
            Vector2 direction, Vector2 center, int width, int height, bool pixelArt, int pixelHeight)
        {
            Values(algorithm, radius, look, direction, center, width, height, pixelArt, pixelHeight,
                out var lens, out var aim, out var bokeh, out var texel, out var grid);
            properties.SetVector(Lens, lens);
            properties.SetVector(Direction, aim);
            properties.SetVector(Bokeh, bokeh);
            properties.SetVector(Texel, texel);
            properties.SetVector(Grid, grid);
        }
    }
}
