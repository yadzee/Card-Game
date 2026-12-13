Shader "UI/Leafo/Modern 2D Background Blur"
{
    Properties
    {
        [PerRendererData] _MainTex ("Alpha mask", 2D) = "white" {}
        [HideInInspector] _Color ("Graphic tint", Color) = (1,1,1,1)
        [HideInInspector] _ArtworkTex ("Filtered source sprite", 2D) = "white" {}
        [HideInInspector] _ArtworkMode ("Artwork mapping", Float) = 0
        [HideInInspector] _ArtworkRowX ("Atlas to sprite X", Vector) = (1,0,0,0)
        [HideInInspector] _ArtworkRowY ("Atlas to sprite Y", Vector) = (0,1,0,0)
        [HideInInspector] _M2DCanvasSource ("Canvas capture route", Float) = 0
        [HideInInspector] _M2DCanvasExpectedCamera ("Expected draw camera", Integer) = 0
        [HideInInspector] _PanelBackground ("Camera background", 2D) = "black" {}
        [HideInInspector] _PanelStyle ("Opacity, tint, noise, binding", Vector) = (1,0,0,0)
        [HideInInspector] _PanelTexel ("Pixel grid", Vector) = (1,1,1,1)
        [HideInInspector] _StencilComp ("Stencil comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil op", Float) = 0
        [HideInInspector] _StencilWriteMask ("Write mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Read mask", Float) = 255
        [HideInInspector] _ColorMask ("Color mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Alpha clipping", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "CameraCanvasBlur.hlsl"
            struct A { float4 vertex:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct V { float4 pos:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; float4 screen:TEXCOORD1; float4 clipData:TEXCOORD2; };
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_M2DBlurBackground); SAMPLER(sampler_M2DBlurBackground);
            TEXTURE2D(_PanelBackground); SAMPLER(sampler_PanelBackground);
            TEXTURE2D(_ArtworkTex); SAMPLER(sampler_ArtworkTex);
            float4 _ArtworkRowX, _ArtworkRowY;
            float _ArtworkMode, _UIVertexColorAlwaysGammaSpace;
            half4 _Color;
            float4 _M2DBlurTexelSize, _PanelTexel, _PanelStyle, _ClipRect;
            float _M2DBlurPixelArt, _UIMaskSoftnessX, _UIMaskSoftnessY;
            float3 M2DSampleRegion(float2 uv)
            {
                uv = saturate(uv);
                if (_M2DCanvasSource > .5)
                {
                    if (_M2DCanvasSource > 1.5)
                        return _M2DCanvasEarlyBackground.SampleLevel(sampler_M2DCanvasEarlyBackground, uv, 0).rgb;
                    return M2DNative(uv);
                }
                return SAMPLE_TEXTURE2D(_PanelBackground,sampler_PanelBackground,uv).rgb;
            }
            #include "RegionBlur.hlsl"
            V vert(A v)
            {
                V o; o.pos = TransformObjectToHClip(v.vertex.xyz);
                o.screen = ComputeScreenPos(o.pos);
                o.color = v.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                    if (_UIVertexColorAlwaysGammaSpace > .5) o.color.rgb = SRGBToLinear(o.color.rgb);
                #endif
                o.color *= _Color; o.uv = v.uv;
                float2 pixelSize = o.pos.w / abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));
                float4 r = clamp(_ClipRect,-2e10,2e10);
                o.clipData = float4(v.vertex.xy * 2 - r.xy - r.zw, .25 / (.25 * float2(_UIMaskSoftnessX,_UIMaskSoftnessY) + abs(pixelSize)));
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half visibility = i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                    half2 clipMask = saturate((_ClipRect.zw-_ClipRect.xy-abs(i.clipData.xy))*i.clipData.zw);
                    visibility *= clipMask.x*clipMask.y;
                #endif
                if (_ArtworkMode > .5)
                {
                    float3 original = float3(i.uv,1);
                    float2 mapped = float2(dot(_ArtworkRowX.xyz,original),dot(_ArtworkRowY.xyz,original));
                    if (_ArtworkMode > 1.5) mapped = frac(mapped);
                    half4 artwork = SAMPLE_TEXTURE2D(_ArtworkTex,sampler_ArtworkTex,mapped);
                    #ifdef UNITY_UI_ALPHACLIP
                        // Preserve the original stencil silhouette for masked children.
                        clip(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a*visibility - .001);
                    #endif
                    return half4(artwork.rgb*i.color.rgb,artwork.a*visibility);
                }
                half nativeAlpha = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a * visibility;
                #ifdef UNITY_UI_ALPHACLIP
                    clip(nativeAlpha - .001);
                #endif
                float2 screenUV = i.screen.xy/i.screen.w;
                half3 b;
                bool nativeCapture = _M2DCanvasSource > .5;
                bool available = nativeCapture
                    ? (_M2DCanvasSource < 2.5 && M2DCanvasSourceValid()) : _PanelStyle.w >= .5;
                if (!available)
                {
                    // A late capture can already contain this Image. Use the original
                    // artwork for an Image modifier and no colour for a standalone glass.
                    if (_ArtworkMode < -.5) return half4(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb*i.color.rgb,nativeAlpha);
                    return half4(0,0,0,0);
                }
                if (!nativeCapture && _PanelStyle.w > 1.5)
                    screenUV = (floor(screenUV*_PanelTexel.zw)+.5)*_PanelTexel.xy;
                b = M2DRegionFilter(screenUV);
                half a = nativeAlpha * _PanelStyle.x;
                half grain = frac(52.9829189*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))))-.5;
                return half4(lerp(b,i.color.rgb,_PanelStyle.y) + grain*_PanelStyle.z,a);
            }
            ENDHLSL
        }
    }
}
