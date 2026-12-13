using UnityEngine;
using UnityEngine.UI;

namespace Leafo.Modern2DBlurs
{
    [ExecuteAlways, AddComponentMenu("Leafo/Modern 2D Blurs/Modern Blur Image")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ModernBlurImage : MaskableGraphic
    {
        public Sprite sprite;
        public bool preserveAspect = true;
        public BlurLook look = new BlurLook();
        public BlurAlgorithm algorithm = BlurAlgorithm.Gaussian;
        [Range(0,32), Tooltip("Radius in source sprite pixels.")] public float radius = 3;
        public Vector2 direction = Vector2.right;
        public Vector2 radialCenter = new Vector2(.5f,.5f);

        Sprite input, blurred, geometry;
        BlurAlgorithm lastAlgorithm;
        LensValues lastLook;
        float lastRadius = -1;
        uint textureRevision;
        Texture2D sourceAtlas;
        Vector2 lastDirection, lastCenter;
        Vector2[] positions, coordinates;
        ushort[] indices;

        public override Texture mainTexture => geometry ? geometry.texture : Texture2D.whiteTexture;

        protected override void OnEnable()
        {
            base.OnEnable();
            lastRadius = -1;
        }

        void LateUpdate()
        {
            var atlas = sprite ? sprite.texture : null;
            uint revision = atlas ? atlas.updateCount : 0;
            var optics = new LensValues(look,algorithm);
            if (lastLook.Equals(optics) && atlas == sourceAtlas && revision == textureRevision && sprite == input && lastRadius == radius && lastAlgorithm == algorithm &&
                lastDirection == direction && lastCenter == radialCenter) return;

            Sprite next = sprite && radius > .001f
                ? SpriteBlurCache.Acquire(sprite, algorithm, radius, direction, radialCenter,true,optics)
                : null;
            if (blurred) SpriteBlurCache.Release(blurred);
            blurred = next;
            input = sprite;
            lastRadius = radius;
            lastLook = optics;
            textureRevision = revision;
            sourceAtlas = atlas;
            lastAlgorithm = algorithm;
            lastDirection = direction;
            lastCenter = radialCenter;
            geometry = blurred ? blurred : input;
            positions = geometry ? geometry.vertices : null;
            coordinates = geometry ? geometry.uv : null;
            indices = geometry ? geometry.triangles : null;
            SetVerticesDirty();
            SetMaterialDirty();
        }

        protected override void OnDisable()
        {
            if (blurred) SpriteBlurCache.Release(blurred);
            blurred = geometry = input = null;
            positions = coordinates = null;
            indices = null;
            base.OnDisable();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!input || !geometry || positions == null) return;

            Rect rect = GetPixelAdjustedRect();
            Vector2 originalSize = input.rect.size;
            float sx = rect.width / originalSize.x;
            float sy = rect.height / originalSize.y;
            if (preserveAspect) sx = sy = Mathf.Min(sx, sy);
            Vector2 scale = new Vector2(sx, sy);
            Vector2 origin = rect.center + Vector2.Scale(input.pivot - originalSize * .5f, scale);
            Color32 vertexColor = color;
            for (int i = 0; i < positions.Length; i++)
            {
                Vector2 position = origin + Vector2.Scale(positions[i] * geometry.pixelsPerUnit, scale);
                vh.AddVert(position, vertexColor, coordinates[i]);
            }
            for (int i = 0; i < indices.Length; i += 3)
                vh.AddTriangle(indices[i], indices[i + 1], indices[i + 2]);
        }
    }
}
