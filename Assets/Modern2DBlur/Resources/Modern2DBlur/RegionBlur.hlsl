#ifndef LEAFO_REGION_BLUR_INCLUDED
#define LEAFO_REGION_BLUR_INCLUDED

float4 _M2DRegionLens;
float4 _M2DRegionDirection;
float4 _M2DRegionBokeh;
float4 _M2DRegionTexel;
float4 _M2DRegionGrid;

float3 M2DSampleRegion(float2 uv);

float3 M2DRegionSample(float2 uv)
{
    if (_M2DRegionGrid.z > .5)
        uv = (floor(saturate(uv) * _M2DRegionGrid.xy) + .5) / _M2DRegionGrid.xy;
    return M2DSampleRegion(uv);
}

float3 M2DRegionFilter(float2 uv)
{
    float radius = max(0, _M2DRegionLens.x);
    if (radius < .05) return M2DRegionSample(uv);

    int algorithm = (int)round(_M2DRegionLens.y);
    int quality = (int)round(_M2DRegionLens.z);
    float stretch = clamp(_M2DRegionLens.w, .25, 4.0);
    float2 stepUV = radius * _M2DRegionTexel.xy * float2(sqrt(stretch), rsqrt(stretch));
    float3 center = M2DRegionSample(uv);

    if (algorithm == 2 || algorithm == 3)
    {
        float2 delta = algorithm == 2 ? normalize(_M2DRegionDirection.xy + 1e-7) * stepUV
            : (uv - _M2DRegionDirection.zw) * radius * _M2DRegionTexel.y * 2;
        if (algorithm == 3)
        {
            float dist = distance(uv, _M2DRegionDirection.zw);
            delta *= smoothstep(_M2DRegionBokeh.w, _M2DRegionBokeh.w + .12, dist);
        }
        int taps = quality == 1 ? 5 : (quality == 2 ? 15 : 9);
        float3 sum = 0;
        [loop] for (int i = 0; i < taps; i++)
        {
            float t = (float)i / (taps - 1);
            sum += M2DRegionSample(uv + delta * (algorithm == 2 ? (2 * t - 1) : -t));
        }
        return sum / taps;
    }

    if (algorithm == 4)
    {
        const float2 points[8] = {
            float2(1,0), float2(.71,.71), float2(0,1), float2(-.71,.71),
            float2(-1,0), float2(-.71,-.71), float2(0,-1), float2(.71,-.71)
        };
        float threshold = max(0, _M2DRegionBokeh.x);
        float gain = max(0, _M2DRegionBokeh.y);
        float weight = 1 + min(16.0, max(0.0, dot(center,float3(.2126,.7152,.0722)) - threshold) * gain);
        float3 sum = center * weight;
        int taps = quality == 1 ? 4 : 8;
        [loop] for (int i = 0; i < taps; i++)
        {
            float2 p = points[quality == 1 ? i * 2 : i];
            if (_M2DRegionBokeh.z > .5) p *= 1.0 / max(abs(p.x) + abs(p.y) * .57735, .7);
            float3 c = M2DRegionSample(uv + p * stepUV);
            float w = 1 + min(16.0, max(0.0, dot(c,float3(.2126,.7152,.0722)) - threshold) * gain);
            sum += c * w;
            weight += w;
            if (quality == 2)
            {
                float3 inner = M2DRegionSample(uv - p * stepUV * .55);
                float innerW = 1 + min(16.0, max(0.0, dot(inner,float3(.2126,.7152,.0722)) - threshold) * gain);
                sum += inner * innerW;
                weight += innerW;
            }
        }
        return sum / max(.001, weight);
    }

    float2 r = stepUV * (algorithm == 1 ? .62 : .52);
    float3 axial = M2DRegionSample(uv + float2(r.x,0)) + M2DRegionSample(uv - float2(r.x,0))
        + M2DRegionSample(uv + float2(0,r.y)) + M2DRegionSample(uv - float2(0,r.y));
    if (quality == 1) return (4 * center + axial) * .125;
    float3 diag = M2DRegionSample(uv + r) + M2DRegionSample(uv - r)
        + M2DRegionSample(uv + float2(r.x,-r.y)) + M2DRegionSample(uv + float2(-r.x,r.y));
    if (quality == 2)
    {
        float2 inner = r * .5;
        float3 more = M2DRegionSample(uv + inner) + M2DRegionSample(uv - inner)
            + M2DRegionSample(uv + float2(inner.x,-inner.y)) + M2DRegionSample(uv + float2(-inner.x,inner.y));
        return algorithm == 1 ? (axial + 2 * diag + more) / 16.0
            : (4 * center + 2 * axial + diag + more) / 20.0;
    }
    return algorithm == 1 ? (axial + 2 * diag) / 12.0 : (4 * center + 2 * axial + diag) / 16.0;
}
#endif
