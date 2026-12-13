using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Leafo.Modern2DBlurs
{
    public enum BlurZoneShape { Rectangle, Circle, SpriteMask, TextureMask }
    public enum BlurMaskChannel { Alpha, Red, Green, Blue, Luminance }

    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("Leafo/Modern 2D Blurs/Modern Blur Zone")]
    public sealed class ModernBlurZone : MonoBehaviour
    {
        public BlurAlgorithm algorithm = BlurAlgorithm.Gaussian;
        [Range(0, 48), Tooltip("Blur radius in screen pixels. This zone has its own filter.")]
        public float radius = 8;
        public BlurLook look = new BlurLook();
        public Vector2 direction = Vector2.right;
        public Vector2 radialCenter = Vector2.one * .5f;
        [Tooltip("Snap the blur to a low-resolution grid.")] public bool pixelArt;
        [Range(16, 1080)] public int pixelHeight = 270;
        public BlurZoneShape shape;
        public Vector2 size = new Vector2(4f, 3f);
        public Sprite maskSprite;
        [Tooltip("Optional scene Sprite Mask. Follows its sprite, transform, pivot and alpha cutoff.")]
        public SpriteMask spriteMask;
        public Texture2D maskTexture;
        [Tooltip("For a grayscale mask with no alpha channel, select Luminance.")] public BlurMaskChannel maskChannel;
        [Range(0, 1)] public float opacity = 1;
        [Tooltip("Tint alpha sets the tint strength.")] public Color tint = new Color(1f, 1f, 1f, 0f);
        [Range(0, .2f)] public float noise;
        [Range(0, 1)] public float feather = .06f;
        [Tooltip("Higher orders draw on top of lower orders.")] public int order;

        [SerializeField, HideInInspector] Material showcaseMaterial;
        Material DrawMaterial => showcaseMaterial ? showcaseMaterial : material;

        static readonly List<ModernBlurZone> active = new List<ModernBlurZone>();
        static readonly Plane[] planes = new Plane[6];
        static Material material;
        static Mesh rectangle;
        static readonly int MaskWeights = Shader.PropertyToID("_MaskWeights");
        static readonly int Mask = Shader.PropertyToID("_MaskTex");
        static readonly int Tint = Shader.PropertyToID("_GlassTint");
        static readonly int Style = Shader.PropertyToID("_GlassStyle");
        static readonly int Cutoff = Shader.PropertyToID("_GlassCutoff");
        MaterialPropertyBlock properties;
        Sprite lastSprite;
        Mesh maskMesh;

        public static bool AnyActive => active.Count != 0;
        static int Compare(ModernBlurZone a, ModernBlurZone b)
        {
            int c = a.order.CompareTo(b.order);
            return c != 0 ? c : a.GetInstanceID().CompareTo(b.GetInstanceID());
        }
        void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
            properties = new MaterialPropertyBlock();
        }
        void OnDisable()
        {
            active.Remove(this);
            BlurSurfaceMesh.Dispose(maskMesh);
            maskMesh = null;
            lastSprite = null;
            if (active.Count == 0)
            {
                BlurSurfaceMesh.Dispose(material);
                BlurSurfaceMesh.Dispose(rectangle);
                material = null;
                rectangle = null;
            }
        }

        Sprite ZoneSprite => spriteMask ? spriteMask.sprite : maskSprite;
        Matrix4x4 DrawMatrix()
        {
            if (shape == BlurZoneShape.SpriteMask && spriteMask && ZoneSprite)
            {
                Sprite s = ZoneSprite;
                Vector2 dims = s.rect.size / s.pixelsPerUnit;
                Vector2 offset = (s.rect.size * .5f - s.pivot) / s.pixelsPerUnit;
                return spriteMask.transform.localToWorldMatrix * Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(dims.x, dims.y, 1));
            }
            return transform.localToWorldMatrix * Matrix4x4.Scale(new Vector3(size.x, size.y, 1));
        }
        bool Visible(Camera camera)
        {
            if (!this || !isActiveAndEnabled || opacity <= 0 || (camera.cullingMask & (1 << gameObject.layer)) == 0)
                return false;
#if UNITY_EDITOR
            if (camera.cameraType == CameraType.SceneView &&
                !UnityEditor.SceneManagement.StageUtility.IsGameObjectRenderedByCamera(gameObject, camera))
                return false;
#endif
            if (shape == BlurZoneShape.SpriteMask && (!ZoneSprite || (spriteMask && (!spriteMask.enabled || !spriteMask.gameObject.activeInHierarchy)))) return false;
            if (shape == BlurZoneShape.TextureMask && !maskTexture) return false;
            Matrix4x4 matrix = DrawMatrix();
            Vector3 x = matrix.MultiplyVector(Vector3.right);
            Vector3 y = matrix.MultiplyVector(Vector3.up);
            Vector3 extent = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x), Mathf.Abs(x.y) + Mathf.Abs(y.y), Mathf.Abs(x.z) + Mathf.Abs(y.z));
            var bounds = new Bounds(matrix.MultiplyPoint3x4(Vector3.zero), extent + Vector3.one * .001f);
            return GeometryUtility.TestPlanesAABB(planes, bounds);
        }
        public static bool HasVisible(Camera camera)
        {
            if (!camera || active.Count == 0) return false;
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            for (int i = 0; i < active.Count; i++)
                if (active[i].Visible(camera)) return true;
            return false;
        }
        static bool Begin(Camera camera)
        {
            if (!camera || active.Count == 0) return false;
            if (!material)
            {
                Shader shader = UnityEngine.Resources.Load<Shader>("Modern2DBlur/Zone");
                if (!shader || !shader.isSupported) return false;
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (!rectangle)
            {
                rectangle = new Mesh { name = "Local blur quad", hideFlags = HideFlags.HideAndDontSave };
                rectangle.vertices = new[] { new Vector3(-.5f,-.5f), new Vector3(-.5f,.5f), new Vector3(.5f,.5f), new Vector3(.5f,-.5f) };
                rectangle.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
                rectangle.triangles = new[] { 0, 1, 2, 2, 3, 0 };
            }
            for (int i = 1; i < active.Count; i++)
            {
                if (Compare(active[i-1], active[i]) <= 0) continue;
                active.Sort(Compare);
                break;
            }
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            return true;
        }
        static Vector4 ChannelWeights(BlurMaskChannel channel)
        {
            switch (channel)
            {
                case BlurMaskChannel.Red: return new Vector4(1,0,0,0);
                case BlurMaskChannel.Green: return new Vector4(0,1,0,0);
                case BlurMaskChannel.Blue: return new Vector4(0,0,1,0);
                case BlurMaskChannel.Luminance: return new Vector4(.2126f,.7152f,.0722f,0);
                default: return new Vector4(0,0,0,1);
            }
        }
        Mesh Prepare(Camera camera)
        {
            Sprite s = shape == BlurZoneShape.SpriteMask ? ZoneSprite : null;
            if (s != lastSprite)
            {
                BlurSurfaceMesh.Dispose(maskMesh);
                maskMesh = s ? BlurSurfaceMesh.Build(s) : null;
                lastSprite = s;
            }
            Texture texture = shape == BlurZoneShape.TextureMask ? maskTexture : Texture2D.whiteTexture;
            properties.SetTexture(Mask, s ? s.texture : texture);
            properties.SetVector(MaskWeights, ChannelWeights(shape == BlurZoneShape.TextureMask ? maskChannel : BlurMaskChannel.Alpha));
            properties.SetColor(Tint, tint);
            properties.SetVector(Style, new Vector4(opacity, noise, feather, shape == BlurZoneShape.Circle ? 1 : 0));
            properties.SetFloat(Cutoff, s && spriteMask ? spriteMask.alphaCutoff : -1);
            var capture = ModernBlurRendererFeature.GetBackground(camera);
            BlurRegionLens.Set(properties, algorithm, radius, look, direction, radialCenter,
                capture ? capture.width : camera.pixelWidth, capture ? capture.height : camera.pixelHeight,
                pixelArt, pixelHeight);
            return s ? maskMesh : rectangle;
        }
        public static void Draw(CommandBuffer cmd, Camera camera)
        {
            if (!Begin(camera)) return;
            foreach (var z in active)
                if (z.Visible(camera)) cmd.DrawMesh(z.Prepare(camera), z.DrawMatrix(), z.DrawMaterial, 0, 0, z.properties);
        }
        public static void Draw(RasterCommandBuffer cmd, Camera camera)
        {
            if (!Begin(camera)) return;
            foreach (var z in active)
                if (z.Visible(camera)) cmd.DrawMesh(z.Prepare(camera), z.DrawMatrix(), z.DrawMaterial, 0, 0, z.properties);
        }
        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(.36f,.82f,1,.82f);
            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = DrawMatrix();
            if (shape == BlurZoneShape.Circle)
            {
                Vector3 prev = Vector3.right * .5f;
                for (int i = 1; i <= 48; i++)
                {
                    float angle = i * Mathf.PI / 24;
                    Vector3 next = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * .5f;
                    Gizmos.DrawLine(prev, next);
                    prev = next;
                }
            }
            else Gizmos.DrawWireCube(Vector3.zero, new Vector3(1,1,0));
            Gizmos.matrix = previous;
        }
    }
}
