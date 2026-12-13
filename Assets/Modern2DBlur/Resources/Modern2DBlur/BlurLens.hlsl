#ifndef M2D_BLUR_LENS_INCLUDED
#define M2D_BLUR_LENS_INCLUDED
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
// These values match the serialized BlurQuality enum.
static const int M2D_QUALITY_BALANCED = 0;
static const int M2D_QUALITY_PERFORMANCE = 1;
static const int M2D_QUALITY_HIGH = 2;

int M2DTierCount(float quality, int performance, int balanced, int high)
{
    if (quality == M2D_QUALITY_PERFORMANCE) return performance;
    if (quality == M2D_QUALITY_HIGH) return high;
    return balanced;
}

// Golden-angle disk sequence with sqrt(index + 0.5) pre-applied. The caller
// scales by 1/sqrt(sample count), keeping the entire aperture at every tier.
static const float2 M2DSpiral[48] = {
    float2(0.7071068, 0.0000000), float2(-0.9030888, 0.8273033), float2(0.1382322, -1.5750847),
    float2(1.1382849, 1.4846911), float2(-2.0888927, -0.3694957), float2(1.9787816, -1.2587389),
    float2(-0.6618637, 2.4621000), float2(-1.2622459, -2.4303776), float2(2.7385686, 1.0001209),
    float2(-2.8490243, 1.1760358), float2(1.3734180, -2.9349145), float2(1.0149210, 3.2357280),
    float2(-3.0589836, -1.7727435), float2(3.5885359, -0.7889295), float2(-2.1900276, 3.1150889),
    float2(-0.5059471, -3.9043588), float2(3.1060189, 2.6177560), float2(-4.1797278, 0.1728448),
    float2(3.0487906, -3.0339538), float2(-0.2039759, 4.4111669), float2(-2.9009340, -3.4762885),
    float2(4.5953998, 0.6183046), float2(-3.8936730, 2.7091162), float2(1.0639754, -4.7294774),
    float2(2.4609197, 4.2946332), float2(-4.8108627, -1.5347965), float2(4.6731409, -2.1591096),
    float2(-2.0245214, 4.8374904), float2(-1.8068407, -5.0234775), float2(4.8078093, 2.5268498),
    float2(-5.3402664, 1.4076770), float2(3.0354443, -4.7208133), float2(0.9655927, 5.6185079),
    float2(-4.5760624, -3.5439600), float2(5.8536154, -0.4849600), float2(-4.0460822, 4.3736962),
    float2(0.0294723, -6.0414511), float2(4.1144395, 4.5355691), float2(-6.1783589, -0.5726090),
    float2(5.0062985, -3.7996020), float2(-1.1390446, 6.2611962), float2(-3.4310715, -5.4523159),
    float2(6.2873610, 1.7231051), float2(-5.8678842, 3.0113012), float2(2.3188935, -6.2548168),
    float2(2.5432917, 6.2475329), float2(-6.1621113, -2.9203397), float2(6.5861064, -2.0305669)
};

// x stores sqrt(aspect)-1. This preserves aperture area and remains neutral
// in old materials / scripts that never set the optional lens uniforms.
float2 M2DStretch(float encoded)
{
    float sx = max(.5,1+encoded);
    return float2(sx,rcp(sx));
}
float M2DRadialAmount(float2 delta, float aspect, float core)
{
    if (core <= 0) return 1;
    float d = length(delta * float2(aspect,1));
    return smoothstep(core,core+max(.025,core*.3),d);
}
float2 M2DAperturePoint(float2 diskOffset, float hexagon)
{
    if (hexagon < .5) return diskOffset;
    float2 a = abs(diskOffset);
    float side = max(a.y,dot(a,float2(.8660254,.5)));
    return diskOffset * (.8660254 * length(diskOffset) / max(1e-6,side));
}
float M2DHighlight(float3 rgb, float4 look, float slope, float maxWeight)
{
    float energy = dot(rgb,float3(.2126,.7152,.0722));
    float hot = max(0,energy - look.y);
    #if defined(UNITY_COLORSPACE_GAMMA)
        // Threshold is always in linear luminance. Retain the original working-space
        // weight on gamma projects when every highlight is admitted (threshold zero).
        if (look.y > 0)
        {
            float linearEnergy=dot(SRGBToLinear(max(0,rgb)),float3(.2126,.7152,.0722));
            hot=max(0,energy)*saturate(1-look.y/max(1e-8,linearEnergy));
        }
    #endif
    // Limit the importance weight, never the scene color itself.
    return 1 + min(maxWeight,slope*hot) * max(0,1+look.z);
}
#endif
