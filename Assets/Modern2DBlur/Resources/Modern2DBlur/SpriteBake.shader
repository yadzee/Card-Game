Shader "Hidden/Leafo/Modern 2D Blurs/Sprite bake"
{
    Properties
    {
        _MainTex ("Sprite colour", 2D) = "white" {}
        _SplitAlpha ("Split alpha", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off ZTest Always ZWrite Off
        HLSLINCLUDE
        #pragma target 3.0
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        TEXTURE2D(_SplitAlpha); SAMPLER(sampler_SplitAlpha);
        struct BakeInput { float4 vertex : POSITION; float2 texcoord : TEXCOORD0; };
        struct BakeUV { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        BakeUV BlitVert(BakeInput v)
        {
            BakeUV o; o.pos = TransformObjectToHClip(v.vertex.xyz); o.uv = v.texcoord; return o;
        }
        #include "BlurLens.hlsl"
        float4 _M2DLook, _M2DLookForm;
        float4 _MainTex_TexelSize, _Filter;
        float4 _Center;
        float _HasSplit;
        BakeUV atlasVert(BakeInput v)
        {
            BakeUV o; o.pos = float4(v.vertex.xy * 2,0,1);
            #if UNITY_UV_STARTS_AT_TOP
            o.pos.y = -o.pos.y;
            #endif
            o.uv = v.texcoord.xy; return o;
        }
        float4 Extract(BakeUV i):SV_Target
        {
            float4 c = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
            if (_HasSplit>.5) c.a = SAMPLE_TEXTURE2D(_SplitAlpha,sampler_SplitAlpha,i.uv).r;
            return float4(c.rgb*c.a,c.a);
        }
        float4 RemapSecondary(BakeUV i):SV_Target { return SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv); }
        float4 Straight(BakeUV i):SV_Target
        {
            float4 c = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
            return float4(c.rgb/max(.00001h,c.a),c.a);
        }
        float4 Gaussian(BakeUV i):SV_Target
        {
            float r = max(.25,_Filter.x);
            float spacing = _M2DLook.x == M2D_QUALITY_PERFORMANCE ? 2 : (_M2DLook.x == M2D_QUALITY_HIGH ? .66 : 1);
            int taps = min(48,(int)ceil(r/spacing));
            float sigma = max(.35,r * .42);
            float4 sum = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
            float weights = 1;
            for (int k=1; k<=taps; k++)
            {
                float x = _M2DLook.x == M2D_QUALITY_BALANCED ? k : min(r, k * spacing);
                float weight = exp(-.5 * x*x / (sigma*sigma));
                float2 delta = _Filter.yz * M2DStretch(_M2DLookForm.x) * abs(_MainTex_TexelSize.xy) * x;
                sum += weight * (SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,i.uv-delta,0) + SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,i.uv+delta,0));
                weights += 2 * weight;
            }
            return sum / weights;
        }
        float4 Directional(BakeUV i):SV_Target
        {
            float4 sum = 0;
            float2 offset = _Filter.yz * _Filter.x * abs(_MainTex_TexelSize.xy);
            int steps = M2DTierCount(_M2DLook.x, 3, 6, 12);
            [loop] for (int k=-steps;k<=steps;k++) sum += SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,i.uv + ((float)k/steps)*offset,0);
            return sum / (2*steps+1);
        }
        float4 Radial(BakeUV i):SV_Target
        {
            float4 sum = 0;
            float2 offset = (i.uv-_Center.xy) * _Center.z * _Filter.x;
            float spriteHeight = _Center.w > 0 ? _Center.w : 1;
            float aspect = abs(_MainTex_TexelSize.y / _MainTex_TexelSize.x);
            offset *= M2DRadialAmount((i.uv - _Center.xy) / spriteHeight, aspect, _M2DLookForm.y);
            int steps = M2DTierCount(_M2DLook.x, 6, 12, 24);
            [loop] for (int k=0;k<=steps;k++) sum += SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,i.uv - offset*((float)k/steps),0);
            return sum / (steps+1);
        }
        float4 Bokeh(BakeUV i):SV_Target
        {
            float4 sum = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
            float weights = 1;
            int taps = M2DTierCount(_M2DLook.x, 12, 24, 48);
            float normalization = rsqrt((float)taps);
            [loop] for (int k=0;k<taps;k++)
            {
                float2 p = M2DSpiral[k] * normalization;
                p=M2DAperturePoint(p,_M2DLook.w)*M2DStretch(_M2DLookForm.x);
                float4 s = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,i.uv+p*_Filter.x*abs(_MainTex_TexelSize.xy),0);
                float weight = M2DHighlight(s.rgb,_M2DLook,1.5,64);
                sum += s*weight; weights += weight;
            }
            return sum / weights;
        }
        float4 Down(BakeUV i):SV_Target
        {
            float2 t = M2DStretch(_M2DLookForm.x) * abs(_MainTex_TexelSize.xy) * _Filter.w;
            return (4 * SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv) + SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+t) + SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv-t)
                    + SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(-t.x,t.y)) + SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(t.x,-t.y))) * .125;
        }
        float4 Up(BakeUV i):SV_Target
        {
            float2 t = M2DStretch(_M2DLookForm.x) * abs(_MainTex_TexelSize.xy) * _Filter.w * .5;
            if (_M2DLook.x == M2D_QUALITY_PERFORMANCE) return .25*(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+t)+SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv-t)+SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(-t.x,t.y))+SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(t.x,-t.y)));
            float4 c = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(2*t.x,0)) + SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv-float2(2*t.x,0))
                    + SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(0,2*t.y)) + SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv-float2(0,2*t.y));
            c += 2*(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+t) + SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv-t) + SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(-t.x,t.y)) + SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(t.x,-t.y)));
            if (_M2DLook.x == M2D_QUALITY_HIGH) return (c+SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(t.x,0))+SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv-float2(t.x,0))+SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(0,t.y))+SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv-float2(0,t.y)))/16;
            return c / 12;
        }
        ENDHLSL
        Pass
        {
            Name "Extract"
            HLSLPROGRAM
            #pragma vertex atlasVert
            #pragma fragment Extract
            ENDHLSL
        }
        Pass
        {
            Name "Gaussian"
            HLSLPROGRAM
            #pragma vertex BlitVert
            #pragma fragment Gaussian
            ENDHLSL
        }
        Pass
        {
            Name "Down"
            HLSLPROGRAM
            #pragma vertex BlitVert
            #pragma fragment Down
            ENDHLSL
        }
        Pass
        {
            Name "Up"
            HLSLPROGRAM
            #pragma vertex BlitVert
            #pragma fragment Up
            ENDHLSL
        }
        Pass
        {
            Name "Directional"
            HLSLPROGRAM
            #pragma vertex BlitVert
            #pragma fragment Directional
            ENDHLSL
        }
        Pass
        {
            Name "Radial"
            HLSLPROGRAM
            #pragma vertex BlitVert
            #pragma fragment Radial
            ENDHLSL
        }
        Pass
        {
            Name "Bokeh"
            HLSLPROGRAM
            #pragma vertex BlitVert
            #pragma fragment Bokeh
            ENDHLSL
        }
        Pass
        {
            Name "Straight"
            HLSLPROGRAM
            #pragma vertex BlitVert
            #pragma fragment Straight
            ENDHLSL
        }
        Pass
        {
            Name "Remap"
            HLSLPROGRAM
            #pragma vertex atlasVert
            #pragma fragment RemapSecondary
            ENDHLSL
        }

    }
}
