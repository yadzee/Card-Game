Shader "Leafo/Modern 2D Background Blurs/Live Directional"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite", 2D) = "white" {}
        _BlurVector("Half shutter in source pixels",Vector) = (0,0,0,0)
        _Color("Tint",Color) = (1,1,1,1)
        _BlurGeometry("Expanded margins",Vector) = (0,0,0,0)
        _LiveQuality("Filter sample quality",Float) = 0
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "CanUseSpriteAtlas"="False" "DisableBatching"="True"}
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            Tags {"LightMode"="SRPDefaultUnlit"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_Leafo_linear_clamp);
            CBUFFER_START(UnityPerMaterial)
                float4 _BlurVector;
                float4 _BlurGeometry;
                float _LiveQuality;
                half4 _Color;
            CBUFFER_END
            struct Input { float3 p:POSITION; half4 tint:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 p:SV_POSITION; half4 tint:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Output Vert(Input v)
            {
                Output o = (Output)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                SetUpSpriteInstanceProperties();
                // This path is restricted to unpacked, full-rectangle sprites. Expand both
                // the quad and the virtual UV rectangle; never scale the original artwork.
                float2 side = step(0.5, v.uv) * 2.0 - 1.0;
                float3 p = v.p;
                p.xy += side * _BlurGeometry.xy;
                o.p = TransformObjectToHClip(UnityFlipSprite(p,unity_SpriteProps.xy));
                o.tint = v.tint * unity_SpriteColor * _Color;
                o.uv = v.uv + side * _BlurGeometry.zw;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                int steps = _LiveQuality > 1.5 ? 10 : (_LiveQuality > 0.5 ? 3 : 6);
                float2 delta = _BlurVector.xy * _BlurVector.zw / steps;
                half4 sum = 0;
                [loop] for (int k=-steps; k<=steps; k++)
                {
                    float2 uv = i.uv + k * delta;
                    // Samples outside the authored rect are transparent, not repeated
                    // edge texels. The enlarged quad gives the halo room to render.
                    float inside = step(0.0, uv.x) * step(uv.x, 1.0) *
                                   step(0.0, uv.y) * step(uv.y, 1.0);
                    half4 c = SAMPLE_TEXTURE2D(_MainTex,sampler_Leafo_linear_clamp,saturate(uv));
                    c.a *= inside;
                    c.rgb *= c.a;
                    sum += c * (steps+1-abs(k));
                }
                sum *= rcp((half)((steps+1)*(steps+1)));
                return half4(sum.rgb*i.tint.rgb*i.tint.a, sum.a*i.tint.a);
            }
            ENDHLSL
        }
    }
}
