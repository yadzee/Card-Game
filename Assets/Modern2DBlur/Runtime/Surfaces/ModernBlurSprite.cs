using UnityEngine;
using UnityEngine.U2D;

namespace Leafo.Modern2DBlurs
{
    [ExecuteAlways, RequireComponent(typeof(SpriteRenderer)), DisallowMultipleComponent]
    [AddComponentMenu("Leafo/Modern 2D Blurs/Modern Blur Sprite")]
    public sealed class ModernBlurSprite : MonoBehaviour
    {
        public BlurLook look = new BlurLook();
        public BlurAlgorithm algorithm = BlurAlgorithm.Gaussian;
        [Tooltip("How far the blur spreads outside the original artwork, measured in source sprite pixels.")]
        [Range(0,32)] public float radius = 3;
        public Vector2 direction = Vector2.right;
        public Vector2 radialCenter = Vector2.one*.5f;
        [Tooltip("Blur moving sprites without baking a new texture each frame. Works with an unpacked Full Rect sprite; the mesh expands to include the streak.")]
        public bool continuousDirectional;
        // Retained only so existing scenes and scripts deserialize without losing data.
        [HideInInspector] public bool cacheScenery;
        [SerializeField, HideInInspector] Sprite sourceSprite, cachedSprite;
        internal bool HasCachedSprite => cachedSprite && GetComponent<SpriteRenderer>().sprite == cachedSprite;
        internal Sprite CachedSource => sourceSprite;
        internal void SetCachedSprite(Sprite source, Sprite result)
        {
            sourceSprite = source; cachedSprite = result;
            var sr = GetComponent<SpriteRenderer>();
            Vector2 size = sr.size;
            sr.sprite = result;
            sr.size = size;
        }
        internal void RestoreCachedSprite()
        {
            var sr = GetComponent<SpriteRenderer>();
            if (sr.sprite == cachedSprite && sourceSprite)
            {
                Vector2 size = sr.size;
                sr.sprite = sourceSprite;
                sr.size = size;
            }
            sourceSprite = cachedSprite = null;
        }
        SpriteRenderer targetRenderer;
        Material shutter, savedMaterial;
        static readonly System.Collections.Generic.Dictionary<Material, Material> originalMaterials =
            new System.Collections.Generic.Dictionary<Material, Material>();
        bool materialBound;
        static readonly int VectorId = Shader.PropertyToID("_BlurVector");
        static readonly int GeometryId = Shader.PropertyToID("_BlurGeometry");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int QualityId = Shader.PropertyToID("_LiveQuality");
        Bounds originalBounds;
        bool boundsBound, defaultBounds;

        void OnEnable()
        {
            targetRenderer = GetComponent<SpriteRenderer>();
            // Instantiate can copy a renderer during its render-time substitution.
            // Resolve that temporary sprite immediately, before the original is released.
            var authored = SpriteBlurCache.Original(targetRenderer.sprite);
            if (targetRenderer.sprite != authored)
            {
                Vector2 size = targetRenderer.size;
                targetRenderer.sprite = authored;
                targetRenderer.size = size;
            }
            if (targetRenderer.sharedMaterial && originalMaterials.TryGetValue(targetRenderer.sharedMaterial, out var original))
                targetRenderer.sharedMaterial = original;
            SpriteBlurRenderScope.Register(this);
        }
        void OnDisable()
        {
            RestoreMaterial();
            SpriteBlurRenderScope.Unregister(this);
            if (shutter) originalMaterials.Remove(shutter);
            BlurSurfaceMesh.Dispose(shutter); shutter = null;
        }
        internal void RestoreMaterial()
        {
            if (!materialBound) return;
            if (targetRenderer)
            {
                if (targetRenderer.sharedMaterial == shutter) targetRenderer.sharedMaterial = savedMaterial;
                if (boundsBound)
                {
                    if (defaultBounds) targetRenderer.ResetLocalBounds();
                    else targetRenderer.localBounds = originalBounds;
                }
            }
            boundsBound = false;
            savedMaterial = null; materialBound = false;
        }
        /// <summary>Returns the original artwork of a preview or a saved baked sprite.</summary>
        public static Sprite SourceArtwork(SpriteRenderer renderer)
        {
            if (!renderer) return null;
            var effect = renderer.GetComponent<ModernBlurSprite>();
            return effect && effect.HasCachedSprite && effect.sourceSprite
                ? effect.sourceSprite : SpriteBlurCache.Original(renderer.sprite);
        }
        internal static bool SupportsLiveSprite(SpriteRenderer sr)
        {
            if (!sr || !sr.sprite || sr.drawMode != SpriteDrawMode.Simple) return false;
            var s = sr.sprite;
            if (!s.texture || s.packed || s.associatedAlphaSplitTexture) return false;
            if (s.rect.width != s.texture.width || s.rect.height != s.texture.height) return false;
            // The shader expands the four corners using the source UVs. Tight meshes,
            // trimmed atlases and custom outlines cannot use that mapping safely.
            if (s.vertices.Length != 4 || s.triangles.Length != 6) return false;
            var uv = s.uv;
            int corners = 0;
            for (int i = 0; i < uv.Length; i++)
            {
                bool left = Mathf.Abs(uv[i].x) < .0001f, right = Mathf.Abs(uv[i].x-1) < .0001f;
                bool bottom = Mathf.Abs(uv[i].y) < .0001f, top = Mathf.Abs(uv[i].y-1) < .0001f;
                if ((!left && !right) || (!bottom && !top)) return false;
                corners |= 1 << ((right ? 1 : 0) + (top ? 2 : 0));
            }
            return corners == 15;
        }

        internal void Gather()
        {
            var sr = targetRenderer;
            if (!sr || !sr.enabled || sr.forceRenderingOff) return;
            if (HasCachedSprite) { SpriteBlurRenderScope.ClaimRetained(sr); return; }
            // An explicitly sharp sprite still overrides a matching sorting-layer rule.
            if (radius < .125f) { SpriteBlurRenderScope.ClaimSharp(sr); return; }
            if (continuousDirectional && algorithm == BlurAlgorithm.Directional && radius > 0 && SupportsLiveSprite(sr))
            {
                if (!shutter)
                {
                    var shader = UnityEngine.Resources.Load<Shader>("Modern2DBlur/LiveDirectional");
                    if (shader && shader.isSupported) shutter = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                }
                if (shutter)
                {
                    var d = (direction.sqrMagnitude > .0001f ? direction.normalized : Vector2.right) * Mathf.Min(radius,32);
                    float px = Mathf.Ceil(Mathf.Abs(d.x)) + 2f;
                    float py = Mathf.Ceil(Mathf.Abs(d.y)) + 2f;
                    // Source pivot, PPU and transform are unchanged. The vertex shader
                    // expands the quad and UVs by equal distances in their own units.
                    shutter.SetVector(GeometryId, new Vector4(px / sr.sprite.pixelsPerUnit,
                        py / sr.sprite.pixelsPerUnit, px / sr.sprite.texture.width, py / sr.sprite.texture.height));
                    shutter.SetVector(VectorId,new Vector4(d.x,d.y,1f/sr.sprite.texture.width,1f/sr.sprite.texture.height));
                    shutter.SetFloat(QualityId, look != null ? (int)look.quality : 0);
                    // Culling happens before the vertex shader expands the quad.
                    // Temporarily enlarge CPU-side bounds, then restore them after render.
                    originalBounds = sr.localBounds;
                    Bounds natural = sr.sprite.bounds;
                    defaultBounds = (originalBounds.center - natural.center).sqrMagnitude < .000001f &&
                        (originalBounds.size - natural.size).sqrMagnitude < .000001f;
                    var paddedBounds = originalBounds;
                    paddedBounds.Expand(new Vector3(2*px/sr.sprite.pixelsPerUnit, 2*py/sr.sprite.pixelsPerUnit, 0));
                    sr.localBounds = paddedBounds;
                    boundsBound = true;
                    savedMaterial = sr.sharedMaterial;
                    originalMaterials[shutter] = savedMaterial;
                    shutter.SetColor(ColorId,savedMaterial && savedMaterial.HasProperty(ColorId) ? savedMaterial.GetColor(ColorId) : Color.white);
                    materialBound = true; sr.sharedMaterial = shutter;
                    SpriteBlurRenderScope.ClaimRetained(sr);
                    SpriteBlurRenderScope.TrackMaterial(this);
                    return;
                }
            }
            SpriteBlurRenderScope.Apply(sr,algorithm,radius,direction,radialCenter,look);
        }
    }
}
