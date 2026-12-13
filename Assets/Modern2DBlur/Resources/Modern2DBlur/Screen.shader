Shader "Hidden/Leafo/Modern 2D Blurs/Screen"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #define USE_FULL_PRECISION_BLIT_TEXTURE
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "BlurLens.hlsl"
        float4 _M2DLook, _M2DLookForm;

        float4 _M2DSourceTexels;
        float4 _M2DStep;       // radius / logical camera dimensions scaled to active source UV, and camera direction
        float4 _M2DOptions;    // radial center in viewport units, global blend and diskOffset-upscale switch

        float2 Inside(float2 uv)
        {
            float2 halfTexel = _M2DSourceTexels.xy * 0.5;
            return clamp(uv, halfTexel, abs(_BlitScaleBias.xy) - halfTexel);
        }

        float4 Read(float2 uv)
        {
            return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, Inside(uv), 0);
        }

        float4 Copy(Varyings i) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            return Read(i.texcoord);
        }

        float4 Gaussian(float2 uv, float2 radius)
        {
            // A stretched five-fetch kernel leaves repeated silhouettes on thin geometry.
            // Keep its cheap path for small footprints; add Gaussian samples when texels separate.
            if (_M2DLook.x == M2D_QUALITY_HIGH)
            {
                float4 sum = Read(uv);
                float norm = 1;
                [unroll] for (int j=1; j<=12; ++j)
                {
                    float t = j / 12.0, w = exp(-4.5*t*t);
                    sum += (Read(uv+radius*t)+Read(uv-radius*t))*w; norm += 2*w;
                }
                return sum/norm;
            }
            if (_M2DLook.x != M2D_QUALITY_PERFORMANCE && (abs(_M2DLookForm.x) > .0001 || max(abs(radius.x) * _M2DSourceTexels.z, abs(radius.y) * _M2DSourceTexels.w) > 4.0))
            {
                float4 sum = Read(uv) * 0.14980486h;
                [unroll] for (int j = 1; j <= 8; ++j)
                {
                    const half weights[8] = { 0.13963348h, 0.11307864h, 0.07956076h, 0.04863452h, 0.02582960h, 0.01191840h, 0.00477799h, 0.00166418h };
                    float2 d = radius * (j / 8.0);
                    sum += (Read(uv - d) + Read(uv + d)) * weights[j - 1];
                }
                return sum;
            }
            float4 color = Read(uv) * 0.227027h;
            float2 inner = radius * (1.384615 / 3.230769);
            color += (Read(uv + inner) + Read(uv - inner)) * 0.316216h;
            color += (Read(uv + radius) + Read(uv - radius)) * 0.0702705h;
            return color;
        }

        float4 GaussianX(Varyings i) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            return Gaussian(i.texcoord, float2(_M2DStep.x * M2DStretch(_M2DLookForm.x).x, 0));
        }

        float4 GaussianY(Varyings i) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            return Gaussian(i.texcoord, float2(0, _M2DStep.y * M2DStretch(_M2DLookForm.x).y));
        }

        float4 KawaseDown(Varyings i) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float2 d = max(_M2DSourceTexels.xy * 0.5, _M2DStep.xy * 0.25) * M2DStretch(_M2DLookForm.x);
            float4 color = Read(i.texcoord) * 4;
            color += Read(i.texcoord + d) + Read(i.texcoord - d);
            d.y = -d.y;
            color += Read(i.texcoord + d) + Read(i.texcoord - d);
            return color * 0.125h;
        }

        float4 KawaseUp(Varyings i) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float2 d = max(_M2DSourceTexels.xy * 0.5, _M2DStep.xy * 0.25) * M2DStretch(_M2DLookForm.x);
            if (_M2DLook.x == M2D_QUALITY_PERFORMANCE)
                return (Read(i.texcoord+d)+Read(i.texcoord-d)+Read(i.texcoord+float2(d.x,-d.y))+Read(i.texcoord-float2(d.x,-d.y)))*.25;
            float2 h = float2(d.x * 2, 0);
            float2 v = float2(0, d.y * 2);
            float4 axial = Read(i.texcoord + h) + Read(i.texcoord - h) + Read(i.texcoord + v) + Read(i.texcoord - v);
            float4 diagonal = Read(i.texcoord + d) + Read(i.texcoord - d);
            d.y = -d.y;
            diagonal += Read(i.texcoord + d) + Read(i.texcoord - d);
            if (_M2DLook.x == M2D_QUALITY_HIGH)
                return (axial+2*diagonal+Read(i.texcoord+h*.4)+Read(i.texcoord-h*.4)+Read(i.texcoord+v*.4)+Read(i.texcoord-v*.4))/16;
            return (axial + 2 * diagonal) * (1.0 / 12.0);
        }

        float4 Directional(Varyings i) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float2 d = _M2DStep.xy * _M2DStep.zw;
            float4 color = Read(i.texcoord);
            float density = _M2DLook.x == M2D_QUALITY_HIGH ? .9 : .5;
            int minSteps = M2DTierCount(_M2DLook.x, 2, 3, 3);
            int maxSteps = M2DTierCount(_M2DLook.x, 6, 12, 24);
            int steps = clamp((int)ceil(length(d * _M2DSourceTexels.zw) * density), minSteps, maxSteps);
            [loop] for (int j = 1; j <= steps; ++j)
            {
                float2 offset = d * ((float)j / steps);
                color += Read(i.texcoord + offset) + Read(i.texcoord - offset);
            }
            return color / (1 + 2 * steps);
        }

        float4 Radial(Varyings i) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float2 center = _M2DOptions.xy;
            float2 ray = (center * abs(_BlitScaleBias.xy) - i.texcoord) * (2 * max(_M2DStep.x / _BlitScaleBias.x, _M2DStep.y / abs(_BlitScaleBias.y)));
            float4 color = 0;
            float2 viewStep = _M2DStep.xy / abs(_BlitScaleBias.xy);
            ray *= M2DRadialAmount(i.texcoord/abs(_BlitScaleBias.xy)-center,viewStep.y/max(1e-9,viewStep.x),_M2DLookForm.y);
            float density = _M2DLook.x == M2D_QUALITY_HIGH ? .9 : .5;
            int minSteps = M2DTierCount(_M2DLook.x, 2, 3, 3);
            int maxSteps = M2DTierCount(_M2DLook.x, 8, 16, 32);
            int steps = clamp((int)ceil(length(ray * _M2DSourceTexels.zw) * density), minSteps, maxSteps);
            [loop] for (int j = 0; j <= steps; ++j)
                color += Read(i.texcoord + ray * ((float)j / steps));
            return color / (steps + 1);
        }

        float LensWeight(float3 rgb)
        {
            return M2DHighlight(rgb,_M2DLook,1,8);
        }

        float4 Bokeh(Varyings i) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float4 c = Read(i.texcoord);
            float weight = LensWeight(c.rgb);
            float4 sum = (float4)c * weight;
            int pairs = M2DTierCount(_M2DLook.x, 6, 16, 32);
            float2 footprint = _M2DStep.xy * M2DStretch(_M2DLookForm.x);
            float normalization = rsqrt((float)pairs);
            [loop] for (int j = 0; j < pairs; ++j)
            {
                float2 offset = M2DAperturePoint(M2DSpiral[j] * normalization, _M2DLook.w) * footprint;
                float4 a = Read(i.texcoord + offset);
                float4 b = Read(i.texcoord - offset);
                float wa = LensWeight(a.rgb);
                float wb = LensWeight(b.rgb);
                sum += a * wa + b * wb;
                weight += wa + wb;
            }
            return (float4)(sum / weight);
        }

        float4 Composite(Varyings i) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float2 uv = Inside(i.texcoord);
            float3 color;
            if (_M2DOptions.w > 0.5)
                color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0).rgb;
            else
                color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
            float mix = _M2DOptions.z;
            if (_M2DLookForm.y > 0)
            {
                float2 viewStep = _M2DStep.xy / abs(_BlitScaleBias.xy);
                float aspect = viewStep.y / max(1e-9, viewStep.x);
                float2 delta = uv / abs(_BlitScaleBias.xy) - _M2DOptions.xy;
                mix *= M2DRadialAmount(delta, aspect, _M2DLookForm.y);
            }
            return float4(color, mix);
        }
        ENDHLSL

        Pass
        {
            Name "Copy"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Copy
            ENDHLSL
        }
        Pass
        {
            Name "GaussianX"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment GaussianX
            ENDHLSL
        }
        Pass
        {
            Name "GaussianY"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment GaussianY
            ENDHLSL
        }
        Pass
        {
            Name "KawaseDown"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment KawaseDown
            ENDHLSL
        }
        Pass
        {
            Name "KawaseUp"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment KawaseUp
            ENDHLSL
        }
        Pass
        {
            Name "Directional"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Directional
            ENDHLSL
        }
        Pass
        {
            Name "Radial"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Radial
            ENDHLSL
        }
        Pass
        {
            Name "Bokeh"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Bokeh
            ENDHLSL
        }
        Pass
        {
            Name "Composite"
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Composite
            ENDHLSL
        }
    }
    FallBack Off
}
