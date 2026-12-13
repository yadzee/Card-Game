#ifndef M2D_CAMERA_CANVAS_BLUR_INCLUDED
#define M2D_CAMERA_CANVAS_BLUR_INCLUDED
#include "BlurLens.hlsl"
float4 _M2DCanvasLook, _M2DCanvasForm;
float _M2DCanvasSource;
int _M2DCanvasExpectedCamera, _M2DCanvasActiveCamera;
float4 _M2DCanvasGrid;   // xy: virtual pixel-art grid, z: snap, w: lens algorithm
float4 _M2DCanvasLens;   // xy: viewport-normalized radius, zw: direction
float4 _M2DCanvasAim;    // xy: center, z: radius, w: reserved
Texture2D _CameraSortingLayerTexture;
SamplerState sampler_CameraSortingLayerTexture;
Texture2D _M2DCanvasEarlyBackground;
SamplerState sampler_M2DCanvasEarlyBackground;

bool M2DCanvasSourceValid()
{
    return _M2DCanvasSource < 2.5 && _M2DCanvasExpectedCamera != 0 && _M2DCanvasExpectedCamera == _M2DCanvasActiveCamera;
}

float3 M2DNative(float2 uv)
{
    return _CameraSortingLayerTexture.SampleLevel(sampler_CameraSortingLayerTexture, saturate(uv), 0).rgb;
}

float3 M2DSampleCanvasBackdrop(float2 uv)
{
    if (_M2DCanvasGrid.z > .5) uv = (floor(uv * _M2DCanvasGrid.xy) + .5) / _M2DCanvasGrid.xy;
    if (_M2DCanvasSource > 1.5) return _M2DCanvasEarlyBackground.SampleLevel(sampler_M2DCanvasEarlyBackground, saturate(uv), 0).rgb;
    float2 r = _M2DCanvasLens.xy;
    int q=(int)_M2DCanvasLook.x;
    if (_M2DCanvasAim.z < .001) return M2DNative(uv);
    int algo = (int)_M2DCanvasGrid.w;
    if (algo == 2 || algo == 3)
    {
        float2 offset = algo == 2 ? r * _M2DCanvasLens.zw : (_M2DCanvasAim.xy - uv) * (2 * max(r.x,r.y));
        float3 sum = 0;
        if (algo==3) offset *= M2DRadialAmount(uv-_M2DCanvasAim.xy,r.y/max(1e-9,r.x),_M2DCanvasForm.y);
        int taps = M2DTierCount(q, 5, 9, 17);
        [loop] for (int i=0;i<taps;++i)
        {
            float t=(float)i/(taps-1);
            sum+=M2DNative(uv+offset*(algo==2 ? 2*t-1 : t));
        }
        return sum/taps;
    }
    r *= M2DStretch(_M2DCanvasForm.x);
    if (algo == 4)
    {
        // Aperture samples are accumulated in linear light. Mirrored taps preserve the center.
        const float2 lens[8] = {float2(.21,0),float2(-.28,.25),float2(.05,-.49),float2(.36,.47),
            float2(-.66,-.12),float2(.64,-.41),float2(-.22,.84),float2(-.43,-.86)};
        float3 center = M2DNative(uv);
        float weight = M2DHighlight(center,_M2DCanvasLook,1,8);
        float3 sum = (float3)center*weight;
        int pairs = M2DTierCount(q, 4, 8, 16);
        float normalization = rsqrt((float)pairs);
        [loop] for (int k=0; k<pairs; k++)
        {
            float2 p;
            if (q == M2D_QUALITY_BALANCED) p = lens[k];
            else p = M2DSpiral[k] * normalization;
            p=M2DAperturePoint(p,_M2DCanvasLook.w);
            float3 a = M2DNative(uv+r*p), b = M2DNative(uv-r*p);
            float wa=M2DHighlight(a,_M2DCanvasLook,1,8), wb=M2DHighlight(b,_M2DCanvasLook,1,8);
            sum+=(float3)a*wa+(float3)b*wb; weight+=wa+wb;
        }
        return sum / weight;
    }
    // Native URP supplies a single sorting-layer snapshot. Gaussian is a 3x3
    // separable-weight gather. Kawase uses its axial/diagonal upfilter directly.
    float2 d = r * (algo == 0 ? .52 : .55);
    float3 cross = M2DNative(uv+float2(d.x,0))+M2DNative(uv-float2(d.x,0))
        + M2DNative(uv+float2(0,d.y))+M2DNative(uv-float2(0,d.y));
    if (q == M2D_QUALITY_PERFORMANCE) return (4*M2DNative(uv)+cross)/8;
    float3 near = 0;
    if (q == M2D_QUALITY_HIGH) near = M2DNative(uv+d*.4)+M2DNative(uv-d*.4)+M2DNative(uv+float2(d.x,-d.y)*.4)+M2DNative(uv-float2(d.x,-d.y)*.4);
    if (algo == 1) d *= .55;
    float3 diag = M2DNative(uv+d)+M2DNative(uv-d)+M2DNative(uv+float2(d.x,-d.y))+M2DNative(uv+float2(-d.x,d.y));
    if (q == M2D_QUALITY_HIGH) return algo==1 ? (cross+2*diag+near)/16 : (4*M2DNative(uv)+2*cross+diag+near)/20;
    if (algo == 1) return (cross + 2*diag)/12.0h;
    return (4*M2DNative(uv)+2*cross+diag)/16.0h;
}
#endif
