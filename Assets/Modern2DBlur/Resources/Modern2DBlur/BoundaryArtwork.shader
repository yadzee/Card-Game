Shader "Hidden/Leafo/Modern 2D Blurs/Boundary artwork"
{
    Properties
    {
        _MainTex ("Artwork", 2D) = "white" {}
        _SplitAlpha ("Split alpha", 2D) = "white" {}
        _HasSplit ("Use split alpha", Float) = 0
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_SplitAlpha); SAMPLER(sampler_SplitAlpha);
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint; half _HasSplit;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            V Vert(A i)
            {
                V o; o.pos=TransformObjectToHClip(i.pos.xyz); o.uv=i.uv; o.color=i.color*_Tint; return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                if (_HasSplit>.5h) c.a=SAMPLE_TEXTURE2D(_SplitAlpha,sampler_SplitAlpha,i.uv).r;
                return c*i.color;
            }
            ENDHLSL
        }
    }
}
