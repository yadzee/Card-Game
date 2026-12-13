using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Leafo.Modern2DBlurs
{
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(CanvasRenderer)), AddComponentMenu("Leafo/Modern 2D Blurs/Modern Blur Panel")]
    public sealed class ModernBlurPanel : MaskableGraphic
    {
        [Tooltip("The camera producing the scene backdrop. Defaults to the main camera.")]
        public Camera sourceCamera;
        public Sprite maskSprite;
        public BlurAlgorithm algorithm = BlurAlgorithm.Gaussian;
        [Range(0, 48)] public float radius = 8;
        public BlurLook look = new BlurLook();
        public Vector2 direction = Vector2.right;
        public Vector2 radialCenter = Vector2.one * .5f;
        [Tooltip("Snap the blur to a low-resolution grid.")] public bool pixelArt;
        [Range(16, 1080)] public int pixelHeight = 270;
        [Range(0,1)] public float opacity = 1;
        [Range(0,1)] public float tintStrength;
        [Range(0,.2f)] public float noise;

        static readonly List<ModernBlurPanel> panels = new List<ModernBlurPanel>();
        static readonly int Background = Shader.PropertyToID("_PanelBackground");
        static readonly int Params = Shader.PropertyToID("_PanelStyle");
        static readonly int Texel = Shader.PropertyToID("_PanelTexel");
        Material glass;
        RenderTexture lastBackground;
        Vector4 lastStyle;
        Vector2Int lastSize;
        Sprite lastMask;
        Camera lastSource;
        CameraCanvasSource lastRoute;
        BlurAlgorithm lastAlgorithm;
        float lastRadius;
        Vector2 lastDirection, lastCenter;
        LensValues lastLens;
        bool lastPixelArt;
        int lastPixelHeight;

        public static bool AnyActive => panels.Count != 0 || ModernBlurImageEffect.AnyGlassActive;
        public static bool WantsBackground(Camera camera) => WantsSurface(camera,false);
        public static bool WantsEarly(Camera camera) => WantsSurface(camera,true);
        static bool WantsSurface(Camera camera,bool early)
        {
            if (!camera) return false;
            if (ModernBlurImageEffect.WantsGlass(camera,early)) return true;
            foreach (var panel in panels)
            {
                if (panel.opacity <= 0 || panel.color.a <= 0 || !panel.canvas || !panel.canvas.isActiveAndEnabled) continue;
                var route = CameraCanvasBlur.GetSource(panel,panel.sourceCamera,out Camera source);
                if (source == camera && UsesRoute(route,early)) return true;
            }
            return false;
        }
        internal static bool UsesRoute(CameraCanvasSource route,bool early) =>
            early ? route == CameraCanvasSource.SortingLayer || route == CameraCanvasSource.ForwardEarly
                  : route == CameraCanvasSource.AfterScene;
        public override Texture mainTexture => maskSprite ? maskSprite.texture : Texture2D.whiteTexture;
        public override Material defaultMaterial
        {
            get
            {
                if (!glass)
                {
                    Shader shader = UnityEngine.Resources.Load<Shader>("Modern2DBlur/Panel");
                    if (shader) glass = new Material(shader) { name = "Blur panel", hideFlags = HideFlags.HideAndDontSave };
                }
                return glass ? glass : base.defaultMaterial;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (!panels.Contains(this)) panels.Add(this);
            Canvas.willRenderCanvases += Sync;
            ModernBlurRendererFeature.BackgroundAllocated += OnCameraReady;
            Sync();
        }
        protected override void OnDisable()
        {
            Canvas.willRenderCanvases -= Sync;
            ModernBlurRendererFeature.BackgroundAllocated -= OnCameraReady;
            panels.Remove(this);
            base.OnDisable();
            BlurSurfaceMesh.Dispose(glass);
            glass = null;
        }
        void OnCameraReady(Camera camera)
        {
            CameraCanvasBlur.GetSource(this,sourceCamera,out Camera source);
            if (camera == source) Sync();
        }
        void LateUpdate() => Sync();
#if UNITY_EDITOR
        protected override void OnValidate() { base.OnValidate(); SetMaterialDirty(); }
#endif
        void Sync()
        {
            var route = CameraCanvasBlur.GetSource(this,sourceCamera,out Camera source);
            RenderTexture rt = route == CameraCanvasSource.AfterScene && source
                ? ModernBlurRendererFeature.GetBackground(source) : null;
            Vector2Int size = rt ? new Vector2Int(rt.width, rt.height) : Vector2Int.zero;
            Vector4 style = new Vector4(Mathf.Clamp01(opacity), Mathf.Clamp01(tintStrength), Mathf.Max(0,noise),
                rt ? (rt.filterMode == FilterMode.Point ? 2 : 1) : -1);
            if (lastMask != maskSprite)
            {
                lastMask = maskSprite;
                SetVerticesDirty();
                SetMaterialDirty();
            }
            var lens = new LensValues(look,algorithm);
            bool lensChanged = lastAlgorithm != algorithm || lastRadius != radius ||
                lastDirection != direction || lastCenter != radialCenter || !lastLens.Equals(lens) ||
                lastPixelArt != pixelArt || lastPixelHeight != pixelHeight;
            if (rt == lastBackground && style == lastStyle && size == lastSize &&
                source == lastSource && route == lastRoute && !lensChanged) return;
            lastAlgorithm = algorithm; lastRadius = radius; lastDirection = direction;
            lastCenter = radialCenter; lastLens = lens;
            lastPixelArt = pixelArt; lastPixelHeight = pixelHeight;
            lastBackground = rt;
            lastSource = source; lastRoute = route;
            lastSize = size;
            lastStyle = style;
            SetMaterialDirty();
            // A camera can allocate its first RT after the Canvas rebuild for this frame.
            // Update the already-bound stencil variant too.
            if (glass && canvasRenderer.materialCount > 0)
                Configure(canvasRenderer.GetMaterial(0));
        }
        void Configure(Material m)
        {
            if (!m || !m.HasProperty(Params)) return;
            CameraCanvasBlur.Configure(m,lastRoute,lastSource);
            m.SetTexture(Background,lastBackground);
            m.SetVector(Params,lastStyle);
            Vector2Int sz = lastSize;
            int width = sz.x > 0 ? sz.x : (lastSource ? lastSource.pixelWidth : Screen.width);
            int height = sz.y > 0 ? sz.y : (lastSource ? lastSource.pixelHeight : Screen.height);
            BlurRegionLens.Set(m, algorithm, radius, look, direction, radialCenter, width, height, pixelArt, pixelHeight);
            if (sz.x > 0 && sz.y > 0) m.SetVector(Texel,new Vector4(1f/sz.x,1f/sz.y,sz.x,sz.y));
        }
        public override Material GetModifiedMaterial(Material baseMaterial)
        {
            var modified = base.GetModifiedMaterial(baseMaterial);
            if (baseMaterial == glass) Configure(modified);
            return modified;
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            Color32 vertexColor = color;
            if (!maskSprite)
            {
                vh.AddVert(new Vector3(rect.xMin,rect.yMin),vertexColor,Vector2.zero);
                vh.AddVert(new Vector3(rect.xMin,rect.yMax),vertexColor,Vector2.up);
                vh.AddVert(new Vector3(rect.xMax,rect.yMax),vertexColor,Vector2.one);
                vh.AddVert(new Vector3(rect.xMax,rect.yMin),vertexColor,Vector2.right);
                vh.AddTriangle(0,1,2); vh.AddTriangle(2,3,0);
                return;
            }
            var points = maskSprite.vertices;
            var uv = maskSprite.uv;
            var triangles = maskSprite.triangles;
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 px = points[i]*maskSprite.pixelsPerUnit + maskSprite.pivot;
                Vector2 position = rect.min + Vector2.Scale(rect.size,new Vector2(px.x/maskSprite.rect.width,px.y/maskSprite.rect.height));
                vh.AddVert(position, vertexColor, uv[i]);
            }
            for (int i = 0; i < triangles.Length; i += 3)
                vh.AddTriangle(triangles[i], triangles[i+1], triangles[i+2]);
        }
#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset(); raycastTarget = false;
        }
#endif
    }
}
