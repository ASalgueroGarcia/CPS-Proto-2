#ifndef PIT_INTERIOR_CLIP_INCLUDED
#define PIT_INTERIOR_CLIP_INCLUDED

int _PitCount;
float4 _PitBounds[8]; // x = minX, y = minz, z = maxX, w = maxZ

void PitClipAlpha_float(float3 posOS, float3 posWS, float floorY, out float alpha)
{
    if(posWS.y > floorY)
    {
        alpha = 0.0;
        return;
    }

    if(abs(posOS.y) > 0.49)
    {
        alpha = 1.0;
        return;
    }

    float3 outwardOS = abs(posOS.x) > abs(posOS.z)
        ? float3(sign(posOS.x), 0.0, 0.0)
        : float3(0.0, 0.0, sign(posOS.z));
    
    float3 outwardWS = TransformObjectToWorldDir(outwardOS);
    float2 probeXZ = posWS.xz + outwardWS.xz * 0.05;

    for(int i = 0; i < _PitCount && i < 8; i++)
    {
        float4 b = _PitBounds[i];
        if(probeXZ.x > b.x && probeXZ.x < b.z && probeXZ.y > b.y && probeXZ.y < b.w)
        {
            alpha = 0.0;
            return;
        }
    }

    alpha = 1.0;
}

void PitClipAlpha_half(half3 posOS, half3 posWS, half floorY, out half alpha)
{
    float a;
    PitClipAlpha_float(posOS, posWS, floorY, a);
    alpha = (half)a;
}

#endif