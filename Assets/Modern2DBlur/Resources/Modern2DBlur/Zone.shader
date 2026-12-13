Shader "Hidden/Leafo/Modern 2D Blurs/Local Glass"
{
    Properties
    {
        _MaskTex ("Mask", 2D) = "white" {}
        _MaskWeights ("Channel", Vector) = (0,0,0,1)
        _GlassTint ("Tint", Color) = (1,1,1,0)
        _GlassStyle ("Style", Vector) = (1,0,0,0)
        _GlassCutoff ("Cutoff", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ DEMO_ZONE_OUTLINE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
            TEXTURE2D(_M2DBlurBackground); SAMPLER(sampler_M2DBlurBackground);
            float4 _M2DBlurTexelSize; float _M2DBlurPixelArt;
            CBUFFER_START(UnityPerMaterial)
                half4 _GlassTint, _GlassStyle, _MaskWeights;
                half _GlassCutoff;
            CBUFFER_END
            float3 M2DSampleRegion(float2 uv)
            {
                uv = saturate(uv);
                if (_M2DBlurPixelArt > .5)
                    uv = (floor(uv * _M2DBlurTexelSize.zw) + .5) * _M2DBlurTexelSize.xy;
                return SAMPLE_TEXTURE2D(_M2DBlurBackground,sampler_M2DBlurBackground,uv).rgb;
            }
            #include "RegionBlur.hlsl"
            struct A { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float2 box : TEXCOORD1; float4 screen : TEXCOORD2; };
            V Vert(A v)
            {
                V o; o.position = TransformObjectToHClip(v.position.xyz);
                o.screen = ComputeScreenPos(o.position); o.uv = v.uv; o.box = v.position.xy * 2; return o;
            }
            half4 Frag(V v) : SV_Target
            {
                half mask = dot(SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, v.uv), _MaskWeights);
                #ifdef DEMO_ZONE_OUTLINE
                float2 dx = ddx(v.uv) * 2.0, dy = ddy(v.uv) * 2.0;
                float neighbor = min(
                    min(dot(SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, v.uv + dx), _MaskWeights),
                        dot(SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, v.uv - dx), _MaskWeights)),
                    min(dot(SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, v.uv + dy), _MaskWeights),
                        dot(SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, v.uv - dy), _MaskWeights)));
                #endif
                if (_GlassCutoff >= 0) mask = step(_GlassCutoff, mask) * step(.001h, mask);
                float edge = 1 - (_GlassStyle.w > .5 ? length(v.box) : max(abs(v.box.x),abs(v.box.y)));
                half alpha = mask * _GlassStyle.x * saturate(edge / max(.0001h,_GlassStyle.z));
                #ifdef DEMO_ZONE_OUTLINE
                float pixel = max(length(float2(ddx(edge), ddy(edge))), 1e-5);
                half outlineCoverage = max(1.0 - smoothstep(1.5, 2.5, edge / pixel),
                    saturate((mask - neighbor) * 2.0));
                alpha = max(alpha, outlineCoverage * mask * step(0, edge) * _GlassStyle.x);
                #endif
                clip(alpha - .0001h);
                float2 uv = v.screen.xy / v.screen.w;
                if (_M2DBlurPixelArt > .5) uv = (floor(uv * _M2DBlurTexelSize.zw) + .5) * _M2DBlurTexelSize.xy;
                half3 c = M2DRegionFilter(uv);
                half grain = frac(52.9829189 * frac(dot(floor(v.position.xy),float2(.06711056,.00583715)))) - .5h;
                c = lerp(c, _GlassTint.rgb, _GlassTint.a) + grain * _GlassStyle.y;
                #ifdef DEMO_ZONE_OUTLINE
                c = lerp(c, half3(.88, .94, 1), outlineCoverage * .9);
                #endif
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
}
